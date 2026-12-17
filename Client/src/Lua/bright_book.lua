-- Native drag callbacks select a change. Only the verified server profile supplies
-- placements, lines and talents. No local grants or speculative settlement.
local data=require("scripts/client_data")
local attributes=require("scripts/hero_attributes")
local function list(raw,separator)
    local result={}
    if raw and raw~="" then
        for _,v in ipairs(data.fields(raw,separator or ",")) do
            result[#result+1]=assert(tonumber(v))
        end
    end
    return result
end
local function tuples(raw)
    local result={}
    if raw and raw~="" then
        for _,v in ipairs(data.fields(raw,",")) do result[#result+1]=list(v,"|") end
    end
    return result
end
local function reader(name,db)
    local cache={}
    local function row(_,id)
        if cache[id] then return cache[id] end
        local item=data.row(db or "brightBook",name,id)
        assert(tonumber(item.id)==id,name)
        item.id=id
        for _,key in ipairs({"quality","book_id","type","scale","gift2_num","low_quality","gift_type"}) do
            item[key]=tonumber(item[key])
        end
        for _,key in ipairs({"grid","num_grid","offset","line_link_square","attr_sort"}) do
            item[key]=list(item[key])
        end
        for _,key in ipairs({"gift_id","dresshero_gift","attri_ids","attack_init","anger_init"}) do
            item[key]=tuples(item[key])
        end
        if name=="bright_book_map" then
            item.attr=list(item.attr)
            if item.slot_bg=="" then item.slot_bg=nil end
        elseif name=="bright_book_attr" then item.attr=tuples(item.attr) end
        cache[id]=item
        return item
    end
    local ids
    local function all()
        ids=ids or data.ids(db or "brightBook",name)
        return ids
    end
    return {getAllIds=all,getRowById=row,getIdsByConditionStr=function(self,condition)
        local book=assert(tonumber(condition:match('^book_id == "(%d+)"$')))
        local result={}
        for _,id in ipairs(all()) do
            if row(self,id).book_id==book then result[#result+1]=id end
        end
        return result
    end}
end

local function instance(class,initial)
    return setmetatable(initial or {},{__index=class})
end

local frameNames={[9]="frame_9",[10]="frame_10",[11]="frame_11",[12]="frame_12",[13]="xuanjinzhuangbeiTX_kuang"}
local function frameEffect(quality)
    local name=frameNames[quality]
    if not name then return end
    for _,ext in ipairs({"xmlb","plistb","pvr.ccz"}) do
        local path="ArmatureRes/common/"..name.."."..ext
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)==path then return end
    end
    return name
end

-- The baseline BagCell scales the effect immediately. Missing optional clips
-- must keep the original quality frame and icon without calling nil:setScale().
local function bagRecord(self,record,sex,original)
    if not frameNames[record.quality] or frameEffect(record.quality) then return original(self,record) end
    self.record=record
    self.image_frame:loadTexture("gameImage/frame/frame_"..record.quality..".png")
    self.icon=ImageView:create()
    self.icon:loadTexture("gameImage/icon/"..record.icon[sex]..".png")
    self.icon:setAnchorPoint(ccp(0,0))
    self.icon:ignoreContentAdaptWithSize(false)
    self.icon:setSize(CCSizeMake(68,68))
    self.icon:setTouchEnabled(false)
    self.image_frame:addChild(self.icon)
end

local function bind(host,layout,user,fashion,placements,gate,uid,effects)
    local db={fashionReader=fashion,fashionBrightBookMapReader=reader("bright_book_map"),
        fashionBrightBookAttrReader=reader("bright_book_attr"),fashionBrightBookGiftReader=reader("bright_book_gift"),
        fashionBrightBookTabReader=reader("bright_book_tab"),herogiftReader=reader("herogift","herogift")}
    local defaults=CCUserDefault:sharedUserDefault()
    local seen="tranky.local.fashionBrightBookRp."..uid
    local env={databaseManager=db,pid=uid,openSwitchConst={NODE_186=186},
        colorConst={color_52f91e=0x52f91e,getRGB=function(value)
            return math.floor(value/65536)%256,math.floor(value/256)%256,value%256 end},
        mainData={userdata=user,openSwitchData={isAlreadyOpen=function(_,id) return gate(id)==true end},
            configData={getConfig=function() return defaults:getBoolForKey(seen) end}},baseJsonUI={new=function(_,name) return layout(name) end},
        resPathConst={Icon="gameImage/icon/",Frame="gameImage/frame/"},soundConst={SOUND_UI_NORMAL_TABBUTTON=5},
        stringUtil={utfStrLen=function(s) return select(2,s:gsub("[^\128-\191]","")) end},
        util={shader=host.shade}}
    local effect=require("scripts/ui/UIEffectUtil")
    local clips={playArmature=function(_,name,...)
        local path="ArmatureRes/common/"..name..".xmlb"
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)==path then return end
        host.armature("common/"..name)
        return effect:playArmature(name,...)
    end}
    local modules=require("scripts/controller")({["ui.UIEffectUtil"]=clips,["core.BaseProxy"]={ctor=function() end},
        ["ui.BaseListViewCell"]={setData=function(self,value,index) self.data,self.index=value,index end}},
        {g=env,CCSize=CCSizeMake,CCPoint=ccp,AudioEngine={playEffectByID=host.playEffect}})
    db.affixReader=attributes.reader(modules)
    env.qualityColourConst={getQualityNameById=tostring}
    env.alertSuspend={showAlert=function(_,text) env.alert(text) end}
    local proxy=instance(modules("FashionBrightBookProxy"))
    proxy:ctor()
    modules("FashionBrightBookProxy").ins=function() return proxy end
    for _,key in ipairs({"SlotDTO","LineDTO","BagItemDTO","GiftDTO"}) do
        local class=modules(key)
        function class:new() return instance(self,{proxy=proxy}) end
    end
    local bag=modules("FashionBrightBookBagCell")
    local original=bag.setRecord
    function bag:setRecord(record) return bagRecord(self,record,user.sex,original) end
    local book=instance(modules("FashionBrightBookData"),{slotData={},attrMap={}})
    env.mainData.fashionBrightBookData=book
    local pages,used={},{}
    for index,tab in ipairs(proxy:getTabList()) do
        assert(index==tab.id)
        pages[index]={}
    end
    local maps=db.fashionBrightBookMapReader
    for _,id in ipairs(maps:getAllIds()) do
        local row=maps:getRowById(id)
        if row.type==1 then pages[row.book_id][id]=0 end
    end
    for k in pairs(placements) do
        assert(type(k)=="number" and k>0 and k<=#placements and k==math.floor(k))
    end
    for _,placement in ipairs(placements) do
        local page,slot,id=placement.bookId,placement.slotId,placement.fashionId
        assert(pages[page] and pages[page][slot]==0 and not used[id] and user.dress_info[id])
        local outfit=fashion:getRowById(id)
        assert(not user.dress_expire[id] and outfit.is_infinite==1 and outfit.quality==maps:getRowById(slot).quality and id~=user.attr_dress_id)
        pages[page][slot],used[id]=id,true
    end
    for page,values in ipairs(pages) do
        book:initSlotData(page,values)
        book:initLineDataById(page)
    end
    book:resetActivateLineNum()
    book:resetAllAttrMap()
    -- Check the original controller's computed state before exposing the panel.
    -- A missing or stale projection is never interpreted as an empty book.
    assert(#effects.lines==#pages and effects.gifts==book.giftActivateNum)
    assert(effects.attackDescription==book:getBrightBookAttackBuff() and
        effects.angerDescription==book:getBrightBookAngerBuff())
    for i=1,#pages do
        assert(effects.lines[i]==book:getLineActivateNumByBookId(i))
        for key in pairs(book.attrMap[i]) do
            assert(book:getAttr(key)==effects.affixes[tostring(key)])
        end
    end
    for key,value in pairs(effects.affixes) do
        assert(book:getAttr(assert(tonumber(key)))==value)
    end
    if host.log then host.log("Bright Book verified "..effects.revision:sub(1,8)..
        " pages "..#pages.." gifts "..effects.gifts.." placements "..#placements) end
    return {modules=modules,proxy=proxy,book=book,placements=placements,db=db,env=env,
        markSeen=function() defaults:setBoolForKey(seen,true);defaults:flush() end}
end

local function fit(widget,width)
    local size=widget:getVirtualRenderer():getContentSize()
    if size.width>width then widget:setScale(width/size.width) end
end

-- Run the stock unlock predicate against the newly verified snapshot. Reads,
-- selector changes, retries and line losses must never replay an unlock.
local function unlocks(session,page,before)
    local result={}
    local proxy,env=session.proxy,session.env
    if not before or before>=session.book:getLineActivateNumByBookId(page) then return result end
    proxy.curActivateLine=before
    proxy.curUnlockGiftList={}
    for i,entry in ipairs(proxy:getGiftInfoByTabId(page)) do
        proxy.curUnlockGiftList[i]={getData=function() return entry end}
    end
    env.panelNameConst={fashionBrightUnlockGiftPanel="fashionBrightUnlockGiftPanel"}
    env.moduleManager={open=function(name,data)
        assert(name=="fashionBrightUnlockGiftPanel" and data.book_id==page)
        result[#result+1]=data
    end}
    proxy:chackUnLockGift(page)
    return result
end

local function open(host,layout,user,session,current,close,message,change,startPage,startTab,before)
    local modules,proxy,placements=session.modules,session.proxy,session.placements
    local panel=layout("UI_bright_book_bg")
    panel.root:setTouchEnabled(true)
    local function field(k) return panel:getUIByName(k) end
    local state=instance(modules("FashionBrightBookPanel"),{proxy=proxy,panel=panel,
        panel_attr=field("Panel_att"),panel_bag=field("Panel_bag"),panel_page=field("Panel_page"),
        panel_bg_effect=field("Panel_bg_effect"),image_page_bg=field("Image_page_bg")})
    local popup,tabIndex,tabItems=nil,1,{}
    local function active() return current(panel) and not popup and not panel.pending end
    local function guard(fn)
        return function(...)
            if not active() then return end
            local ok,err=pcall(fn,...)
            if not ok then
                host.log("Bright Book callback failed: "..tostring(err))
                close(panel)
                message("Không thể đồng bộ trang Minh Giám.")
            end
        end
    end
    local function cell(kind)
        local c=instance(modules("FashionBrightBook"..kind),{proxy=proxy})
        function c:addChild(child)
            if self.root then self.root:addChild(child) else self.root=child.root end
        end
        function c:setSize(value) self.root:setSize(value) end
        c:initLayout()
        return c
    end
    panel:addTouchBeginSoundMap(state:createTabSound())
    local tip=cell("AttrTip")
    field("Panel_tips_position"):addChild(tip.root)
    tip.root:setVisible(false)
    local function tips(rec)
        tip.root:stopAllActions()
        tip:setData(rec)
        local point=state.panel_page:convertToWorldSpace(ccp(rec.grid[1],rec.grid[2]))
        tip.root:setPosition(field("Panel_tips_position"):convertToNodeSpace(point))
        tip.root:setVisible(true)
        tip.root:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(5),
            CCCallFunc:create(function() if current(panel) then tip.root:setVisible(false) end end)))
    end
    local function renderInfo()
        local attrs=field("ListView_attr_show")
        attrs:removeAllItems()
        for index,entry in ipairs(proxy:getAttrInfoByTabId(tabIndex)) do
            local c=cell("AttrInfoCell")
            c:setData(entry,index)
            c.label_name:setText("Toàn đội "..session.db.affixReader:getAffixNameById(entry[1]))
            attributes.fitLabel(c.label_name,c.label_num)
            fit(c.label_name,180)
            attrs:pushBackCustomItem(c.root)
        end
        local gifts=field("ListView_gift_show")
        gifts:removeAllItems()
        for index,entry in ipairs(proxy:getGiftInfoByTabId(tabIndex)) do
            local c=cell("GiftInfoCell")
            local container=Layout:create()
            container:addChild(c.root)
            c.panel.setPositionY=function(_,y) c.root:setPositionY(y) end
            c:setData({getData=function() return entry end},index)
            -- Keep the controller's unlock predicate. Measure the localized
            -- text at the actual layout width instead of counting CJK glyphs.
            local source=entry.type==1 and session.db.herogiftReader or session.db.fashionBrightBookGiftReader
            local desc=assert(source:getRowById(entry.gift_id[2]).des)
            if not c.isActivate then
                local extra=entry.gift2_num>0 and (" và "..entry.gift2_num.." thiên phú") or ""
                desc="(Kích hoạt "..entry.gift_id[1].." đường"..extra..") "..desc
            end
            local width=c.label_des:getSize().width
            local text=CCLabelTTF:create(desc,"FZDHTJW--GB1-0",19,CCSizeMake(width,0),
                kCCTextAlignmentLeft,kCCVerticalTextAlignmentTop)
            local height=math.max(30,math.ceil(text:getContentSize().height)+14)
            c.label_des:setText(desc)
            c.label_des:setSize(CCSizeMake(width,height))
            c.root:setPositionY(height-30)
            container:setSize(CCSizeMake(gifts:getSize().width,height))
            fit(c.label_name,79)
            gifts:pushBackCustomItem(container)
        end
    end
    local function checkIcon(path)
        local icon="gameImage/icon/"..path..".png"
        assert(CCFileUtils:sharedFileUtils():fullPathForFilename(icon)~=icon,"Missing outfit icon")
    end
    -- Keep the stock bag/slot gestures and drop policy. Transform both corners
    -- through the panel so scaling, offsets and the letterbox are accounted for.
    local drag=modules("DragManager")
    drag:ctor()
    function drag:ins() return self end
    local bagList=field("ListView_bag_show")
    state.bag_listViewAdapter={setTouchMovedEnabled=function(_,enabled)
        bagList:setTouchEnabled(enabled and not proxy.isShowAttrPanel)
    end}
    session.env.alert=function() message("Bộ này đang được dùng. Hãy tháo trước khi đổi ô.") end
    function proxy:equipDress(page,target,id) change(page,target,id,0) end
    function proxy:unloadDress(page,target) change(page,target,0,0) end
    function proxy:exchangeDress(page,target,source) change(page,target,0,source) end
    local function register(ui,widget,id)
        local slot=instance(modules("FashionBrightBookDragSlot"),{ui=ui,widget=widget,proxy=proxy})
        slot:setIndex(tabIndex,id)
        drag:regSlot(slot)
    end
    function state:creatDragTemp(dto)
        local temp=cell("DragSlotItem")
        temp:setData(dto)
        temp.root:setSize(CCSizeMake(142,142))
        temp.root:setAnchorPoint(ccp(0,0))
        temp.root:setScale(0.9)
        function temp:getPosition() return self.root:getPosition() end
        function temp:removeFromParentAndCleanup(value) self.root:removeFromParentAndCleanup(value) end
        return temp
    end
    function drag:addItem(item)
        self:removeItem()
        self._item,self._itemW,self._itemH=item,142,142
        panel.root:addChild(item.root,100)
        for _,slot in ipairs(self._slotList) do
            local w=slot.widget
            local size=w:getSize()
            local a=panel.root:convertToNodeSpace(w:convertToWorldSpace(ccp(0,0)))
            local b=panel.root:convertToNodeSpace(w:convertToWorldSpace(ccp(size.width,size.height)))
            slot.rect={a.x,a.y,b.x,b.y}
        end
    end
    function drag:moveItem(pos)
        if self._item then self._item.root:setPosition(panel.root:convertToNodeSpace(pos)) end
    end
    function state:showAttrTips(dto) tips(dto) end
    local touching
    local function listen(ui,widget,handler)
        widget:setTouchEnabled(true)
        widget:addTouchEventListener(guard(function(sender,event)
            if event==TOUCH_EVENT_BEGAN and not touching then touching=ui end
            if touching~=ui then return end
            handler(sender,event)
            if event==TOUCH_EVENT_ENDED or event==TOUCH_EVENT_CANCELED then
                touching=nil
                drag:removeItem()
                drag:setSourceUI(nil)
                state.bag_listViewAdapter:setTouchMovedEnabled(true)
            end
        end))
    end
    local function renderBag()
        local bag=field("ListView_bag_show")
        bag:removeAllItems()
        local row
        for i,dto in ipairs(proxy:bagListByTabId(tabIndex)) do
            if (i-1)%4==0 then
                row=Layout:create()
                row:setSize(CCSizeMake(350,87))
                bag:pushBackCustomItem(row)
            end
            local item=cell("BagCell")
            checkIcon(dto.fashionRecord.icon[user.sex])
            item:setData(dto,i)
            function item:convertToNodeSpace(p) return self.Panel_touch:convertToNodeSpace(p) end
            function item:convertToWorldSpace(p) return self.Panel_touch:convertToWorldSpace(p) end
            function item:getTouchStartPos() return self.Panel_touch:getTouchStartPos() end
            function item:getTouchMovePos() return self.Panel_touch:getTouchMovePos() end
            listen(item,item.Panel_touch,function(_,event)
                if not proxy.isShowAttrPanel then state:bagCellTouchCallBack(item,event) end
            end)
            item.root:setPosition(ccp((i-1)%4*87,0))
            row:addChild(item.root)
        end
    end
    local function selectPage(index)
        local tab=assert(proxy:getTabList()[index])
        if touching then return end
        drag:clearSlotList()
        state.tabId,tabIndex=index,index
        for j,c in ipairs(tabItems) do c.img_choose:setVisible(index==j) end
        tip.root:setVisible(false)
        state:removeArmature()
        state:addArmature(tab)
        state.panel_page:removeAllChildrenWithCleanup(true)
        local lines=proxy:getLineById(index)
        for number,line in ipairs(lines) do
            local c=cell("LineCell")
            c:setData(line,number)
            c:showTipsFun(guard(function() tips(line) end))
            c.convertToWorldSpace=function(self,v) return self.root:convertToWorldSpace(v) end
            c.root:setPosition(ccp(line.grid[1],line.grid[2]))
            state.panel_page:addChild(c.root)
        end
        local count=0
        for _,slot in pairs(proxy:getSlotById(index)) do
            local c=cell("SlotItem")
            c.qualityEffectList=proxy.qualityEffectList
            function c:addItem(info)
                local item=cell("DragSlotItem")
                checkIcon(info.fashionRecord.bright_book_icon[user.sex] or info.fashionRecord.icon[user.sex])
                item:setData(info)
                item.root:setSize(CCSizeMake(142,142))
                self.panel_icon:addChild(item.root)
            end
            c:setData(slot)
            c.root:setScale(slot.scale or 1)
            c.root:setPosition(ccp(slot.grid[1],slot.grid[2]))
            function c:convertToWorldSpace(point) return self.root:convertToWorldSpace(point) end
            local check=c.chackQualityByData
            function c:chackQualityByData(dto)
                if check(self,dto,false) then return true end
                message("Ô này cần Thời Trang phẩm "..self.data.quality..".")
                return false
            end
            local touch=c.panel_touch
            c.panel_touch={addTouchEventListener=function(_,fn) listen(c,touch,fn) end}
            state:_addSlotEventFunc(c)
            c.panel_touch=touch
            register(c,touch,slot.id)
            state.panel_page:addChild(c.root)
            count=count+1
        end
        register(state.panel_bag,state.panel_bag,99999)
        renderInfo()
        renderBag()
        host.log("Bright Book page "..index.." slots "..count.." lines "..#lines.." placed "..#placements)
    end
    local pages=field("ListView_tab")
    for i,tab in ipairs(proxy:getTabList()) do
        local c=instance(modules("FashionBrightBookListItem"),{proxy=proxy})
        function c:addChild(child) self.root=child.root end
        c.cellSelectedBySelf=guard(function() if tabIndex~=i then selectPage(i) end end)
        c:initLayout()
        c:setData(tab,i)
        fit(c.label_name,119)
        c.panel:getUIByName("Image_red"):setVisible(false)
        c.root:setSize(CCSizeMake(128,128))
        pages:pushBackCustomItem(c.root)
        tabItems[i]=c
    end
    local selector=instance(require("scripts/ui/TabButtonList"),{_playTouchBeginSound=function() host.playEffect(5) end})
    local info,bag=field("Button_info_btn"),field("Button_gift_btn")
    selector:setButtonTitleColorAndStroke(ccc3(0xff,0xc8,0x5c),ccc3(0x26,0x17,0x17),ccc3(255,255,255),ccc3(0x5c,0x33,0x20))
    local function switch(index)
        tip.root:setVisible(false)
        state:tabCallback(index)
        state.panel_attr:setTouchEnabled(index==1)
        state.panel_bag:setTouchEnabled(index==2)
        bagList:setTouchEnabled(index==2)
        host.log("Bright Book tab "..index)
    end
    selector:setButtons({[info]=guard(function() switch(1) end),[bag]=guard(function() switch(2) end)})
    selector:setDefaultSelect(startTab==2 and bag or info)
    local check=field("CheckBox_tips_btn")
    check:setSelectedState(not proxy.isShowEquipped)
    check:addEventListenerCheckBox(guard(function(_,event)
        if proxy.isShowAttrPanel or touching then
            check:setSelectedState(not proxy.isShowEquipped)
            return
        end
        proxy.isShowEquipped=event~=CHECKBOX_STATE_EVENT_SELECTED
        renderBag()
        host.log("Bright Book show equipped "..tostring(proxy.isShowEquipped))
    end))
    local notices={}
    local function nextUnlock()
        if #notices==0 then return end
        local view=instance(modules("FashionBrightUnlockGiftPanel"),{data=table.remove(notices,1)})
        function view:addChild(child) self.root=child.root end
        view:initLayout()
        view:setData(view.data)
        fit(view.label_name,120)
        view.root:setTouchEnabled(true)
        view.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and current(panel) and popup==view then panel.back() end
        end)
        panel.root:addChild(view.root,50)
        popup=view
    end
    function panel.back()
        if panel.pending or touching then return end
        if popup then
            popup.root:removeFromParentAndCleanup(true)
            popup=nil
            nextUnlock()
            return
        end
        close(panel)
    end
    panel:addEvent({Button_back=guard(panel.back),Button_state=guard(function()
        local ok,result=pcall(require("scripts/introduction"),host,layout,panel.root,92,
            function() return current(panel) end,
            function(child) if popup==child then panel.back() end end)
        if ok then popup=result else
            host.log("Bright Book guide unavailable: "..tostring(result))
            message("Chưa đọc được hướng dẫn Minh Giám.")
        end
    end),Button_check=guard(function()
        if touching then return end
        -- The stock preview opens even when the active gift list is empty.
        -- Capture interior touches so scrolling or a tap in the frame never
        -- triggers the outside-close handler or falls through to a slot.
        local preview=layout("UI_bright_book_gift_all")
        local listView=preview:getUIByName("ListView_gift_all_show")
        preview:getUIByName("Image_bg_1"):setTouchEnabled(true)
        local adapter={}
        function adapter:resetData(gifts)
            for i,entry in ipairs(gifts) do
                checkIcon(entry.icon)
                local c=cell("PreviewCell")
                c:setData(entry,i)
                listView:pushBackCustomItem(c.root)
            end
        end
        modules("FashionBrightBookPreviewPanel").setData({proxy=proxy,_listViewAdapter=adapter,tabId=tabIndex})
        preview.root:setTouchEnabled(true)
        preview.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and current(panel) and popup==preview then panel.back() end
        end)
        panel.root:addChild(preview.root,50)
        popup=preview
    end)})
    for _,key in ipairs({"Label_info_tex","Label_gift_tex"}) do
        local label=field(key)
        label:ignoreContentAdaptWithSize(true)
        fit(label,info:getSize().width-8)
    end
    switch(startTab==2 and 2 or 1)
    selectPage(startPage or 1)
    if before then notices=unlocks(session,tabIndex,before);nextUnlock() end
    return panel
end

return {bind=bind,open=open,frameEffect=frameEffect,unlocks=unlocks,bagRecord=bagRecord}
