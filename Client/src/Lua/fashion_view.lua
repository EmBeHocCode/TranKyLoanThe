-- Preview never changes ownership. Only a confirmed visual selection reloads
-- the lobby model, portrait and formation from the same server profile.
local data=require("scripts/client_data")
local models=require("scripts/hero_models")
local attributes=require("scripts/hero_attributes")

local function pairsOfNumbers(value)
    local result={}
    if value and value~="" then
        for _,pair in ipairs(data.fields(value,",")) do
            local key,n=pair:match("^(%d+)|([%-%.%d]+)$")
            result[#result+1]={assert(tonumber(key)),assert(tonumber(n))}
        end
    end
    return result
end

local function catalog(sex)
    local rows={}
    local reader={getAllIds=function() return data.ids("fashion","fashion") end}
    function reader:getRowById(id)
        if rows[id] then return rows[id] end
        local row=data.row("fashion","fashion",id)
        local result={id=id,quality=assert(tonumber(row.quality)),is_infinite=assert(tonumber(row.is_infinite)),
            is_strength=tonumber(row.is_strength),model=data.fields(row.model,","),icon=data.fields(row.icon,","),is_scale=row.is_scale,
            strength_gift=pairsOfNumbers(row.strength_gift),
            base_attr=pairsOfNumbers(row.base_attr),grow_attr=pairsOfNumbers(row.grow_attr),
            lihui_id=data.fields(row.lihui_id,","),default_sound=data.fields(row.default_sound or "",","),
            name_art=row.name_art and row.name_art:match("^fashion/[%w_-]+$"),name=row.name}
        assert(result.icon[sex]:match("^fashion/[%w_-]+$") and result.model[sex]:match("^[%w_-]+$"))
        result.bright_book_icon={}
        if row.bright_book_icon and row.bright_book_icon~="" then
            for index,key in ipairs(data.fields(row.bright_book_icon,",")) do
                if key~="" then
                    assert(key:match("^[%w_-]+/[%w_-]+$"))
                    result.bright_book_icon[index]=key
                end
            end
        end
        local title=row.name_art_effect
        if title and title:match("^[%w_-]+$") then
            local path="ArmatureRes/common/"..title..".xmlb"
            if CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
                result.name_art_effect=title
                result.title_scale=assert(tonumber(row.title_scale))
            end
        end
        rows[id]=result
        return result
    end
    return reader
end

return function(host,layout,profile,context,current,close,message,refreshAppearance,parent,syncProfile)
    if not profile.defaultAppearance or not context.info or not context.info.isProtagonist
        or context.gate(67)~=true then return end
    local cfg=data.row("current_config","current_config",1)
    local look=assert(models.defaultFashion(context.record,context.info.htid,profile,cfg))
    local defaults={}
    for _,value in ipairs(data.fields(cfg.default_fashion_ids,",")) do defaults[assert(tonumber(value))]=true end
    assert(defaults[look.id])
    local user={sex=look.sex,utid=profile.utid,default_fashion_id=look.id,default_fashion_ids=defaults,
        dress_id=look.id,dress_info={[look.id]=1},dress_new={},dress_expire={}}
    local rights=models.wardrobe(profile,look)
    if profile.wardrobe and not rights then
        message("Dữ liệu Thời Trang khác phiên bản. Chỉ có thể xem thử.")
    end
    if rights then
        user.dress_id,user.attr_dress_id=rights.visual,rights.attr
        user.dress_info,user.dress_expire=rights.levels,rights.expiry
        if host.log then host.log("Wardrobe confirmed "..rights.visual.."/"..rights.attr..
            " strength limit "..profile.wardrobe.strengthLimit.." revision "..rights.revision:sub(1,8)) end
    end
    local reader=catalog(look.sex)
    local session,bookPanel,bookChanged,giftPanel,strengthPanel
    if rights and rights.bookEffects and context.gate(186)==true and type(profile.wardrobe.brightBook)=="table" then
        local ok,value=pcall(function()
            return require("scripts/bright_book").bind(host,layout,user,reader,
                profile.wardrobe.brightBook,context.gate,assert(profile.uid),rights.bookEffects)
        end)
        if ok then session=value
        elseif host.log then host.log("Bright Book sync failed: "..tostring(value)) end
    end
    local env={databaseManager={fashionReader=reader,heroReader={getRowById=function() return {sex=look.sex} end},
        currentConfigReader={getConfig=function() return cfg end}},
        mainData={userdata=user,fashionBrightBookData=session and session.book or {getSlotIsActivateById=function() return false end}},
        config={qualityEffectOpen=false},resPathConst={Frame="gameImage/frame/"},
        baseJsonUI={new=function(_,name) return layout(name) end}}
    env.assetManager={loadRes=function(_,path) host.armature(path) end}
    env.colorConst={color_52f91e=0x52f91e,getRGB=function(value)
        return math.floor(value/65536)%256,math.floor(value/256)%256,value%256 end}
    env.databaseManager.herogiftReader={getRowById=function(_,id)
        local row=data.row("herogift","herogift",id)
        assert(tonumber(row.id)==id and row.name and row.des)
        return row
    end}
    local effects=require("scripts/ui/UIEffectUtil")
    local modules=require("scripts/controller")({["ui.UIEffectUtil"]={playArmature=function(_,name,...)
        host.armature("common/"..name)
        return effects:playArmature(name,...)
    end}},
        {g=env,CCSize=CCSizeMake,CCPoint=ccp})
    local base,cell,proxyBase=modules("FashionPanel"),modules("FashionItem"),modules("FashionProxy")
    env.databaseManager.affixReader=attributes.reader(modules)
    local proxy=setmetatable({},{__index=proxyBase})
    proxy:init()
    local panel=layout("UI_fashion_main")
    local function field(key) return panel:getUIByName(key) end
    local function show(key,value)
        local button=field(key)
        button:setVisible(value)
        button:setTouchEnabled(value)
    end
    local function unsupported()
        if current(panel) then message("Thao tác này chưa được hỗ trợ trong Thời Trang.") end
    end
    local state=setmetatable({panel=panel,proxy=proxy,hero_isLihui=false},{__index=base})
    function state:close() close(panel) end
    local function currentBook(child) return current(panel) and bookPanel==child end
    local function dismissBook()
        if bookPanel then
            local root=bookPanel.root
            bookPanel=nil
            root:removeFromParentAndCleanup(true)
        end
    end
    local function closeBook(child)
        if not currentBook(child) then return end
        dismissBook()
        if bookChanged then
            -- The underlying team and its attribute panels use the previous revision.
            if refreshAppearance() then return end
            close(panel)
            return message("Hãy mở lại Đội Hình để đồng bộ Minh Giám.")
        end
        panel.root:setVisible(true)
        state:refreshBrightBookRP()
    end
    local function closeGift()
        if not giftPanel then return end
        local root=giftPanel.root
        giftPanel=nil
        root:removeFromParentAndCleanup(true)
    end
    local function closeStrength()
        if not strengthPanel then return end
        local child=strengthPanel
        strengthPanel=nil
        child.root:removeFromParentAndCleanup(true)
        child.release()
        panel.root:setVisible(true)
    end
    panel.back=function()
        if panel.pending then return end
        if strengthPanel then return closeStrength() end
        if giftPanel then return closeGift() end
        if bookPanel then return bookPanel.back() end
        state:close()
    end
    panel.onDismiss=function()
        closeStrength()
        closeGift()
        dismissBook()
        state:removeHeroSound(); state:removeHeroView(); state:removeTime()
    end
    state.onButtonCard=unsupported
    -- ConfigData initializes hero_show_lihui to true. FashionPanel's toggle
    -- is local to this panel and must never equip a preview or change stats.
    env.mainData.configData=models.displayConfig(profile)
    function state:onButtonQiehuan()
        if not current(panel) or panel.pending or bookPanel or not self.current_id then return end
        if self.hero_isLihui and not require("scripts/hero_visuals").models[reader:getRowById(self.current_id).model[user.sex]] then
            return message("Bộ này chưa đủ khung hình nhân vật nhỏ.")
        end
        base.onButtonQiehuan(self)
    end
    function state:onButtonEquipLooks()
        if not current(panel) or panel.pending or not rights or not refreshAppearance then return end
        local id=self.current_id
        if not user.dress_info[id] or id==user.dress_id or context.gate(67)~=true then return end
        local raw=data.row("fashion","fashion",id)
        local head=data.fields(raw.head_pic or "",",")[look.sex]
        if not require("scripts/hero_visuals").models[reader:getRowById(id).model[look.sex]]
            or not require("scripts/hero_portraits")[head] then
            message("Bộ này chưa đủ mô hình và ảnh đại diện để mặc.")
            return
        end
        local function failed()
            if not current(panel) then return end
            panel.pending=nil
            message("Chưa xác nhận thay đổi. Hãy mở lại Đội Hình để đồng bộ.")
        end
        panel.pending=true
        host.request("beginSetFashionVisual",{id,rights.revision},"(ILjava/lang/String;)Z",function(status)
            if not current(panel) then return end
            if status=="ok" then
                if not refreshAppearance() then failed() end
            else failed() end
        end,failed)
    end
    function state:onButtonEquipAttr()
        if current(panel) and rights and user.dress_info[self.current_id] and self.current_id~=user.attr_dress_id then message("Chưa đồng bộ Minh Giám và thuộc tính chiến đấu. Chưa đổi bộ thuộc tính.") end
    end
    function state:onButtonHuoqu()
        if not current(panel) or user.dress_info[self.current_id] then return end
        local outfit=reader:getRowById(self.current_id)
        local route=outfit.is_infinite==0 and "Cỗ Máy Thời Gian" or "Hoạt Động"
        message(outfit.name.." · Chỉ xem thử. Chưa đồng bộ "..route..".")
    end
    -- Run the original level, ownership and worn-slot checks first. The
    -- server checks the price again inside the same transaction as the debit.
    env.openSwitchConst={NODE_67=67}
    env.mainData.openSwitchData={isAlreadyOpen=function(_,node) return context.gate(node)==true end}
    env.alertSuspend={showAlert=function(_,text) if current(panel) then message(text) end end}
    local function strengthActive(child)
        return child and current(panel) and strengthPanel==child and not panel.pending and not host.loading.busy()
    end
    local function submitStrength(child,q)
        if not strengthActive(child) or context.gate(67)~=true then return end
        panel.pending=true
        local function failed()
            if not current(panel) or strengthPanel~=child then return end
            panel.pending=nil
            closeStrength()
            message("Chưa xác nhận cường hóa. Hãy mở lại Đội Hình để đồng bộ.")
        end
        host.request("beginFashionStrength",{q.fashionId,q.level,q.revision,q.configRevision},
            "(IILjava/lang/String;Ljava/lang/String;)Z",function(status)
                if not current(panel) or strengthPanel~=child then return end
                if status~="ok" then return failed() end
                local ok=pcall(function()
                    assert(syncProfile() and tonumber(profile.revision)==tonumber(q.revision)+1)
                    local updated=assert(models.wardrobe(profile,look))
                    assert(updated.levels[q.fashionId]==q.level+1)
                    assert(tonumber(profile.copper)==tonumber(q.copper)-tonumber(q.cost))
                end)
                if not ok then return failed() end
                panel.pending=nil
                closeStrength()
                if not refreshAppearance() then
                    close(panel)
                    return message("Server đã lưu cấp mới. Hãy mở lại Đội Hình để đồng bộ.")
                end
                message("Thời Trang đã lên cấp "..(q.level+1)..".")
            end,failed)
    end
    local function openStrength(id)
        if panel.pending or strengthPanel or host.loading.busy() or not syncProfile or not refreshAppearance then return end
        panel.pending=true
        local function failed()
            if not current(panel) then return end
            panel.pending=nil
            message("Chưa đọc được chi phí cường hóa của bộ này. Không trừ vật liệu.")
        end
        host.request("beginFashionCost",{id},"(I)Z",function(status)
            if not current(panel) then return end
            if status~="ok" or state.current_id~=id then return failed() end
            local ok,child=pcall(function()
                local q=(cjson or require("cjson")).decode(host.bridge("fashionQuote",{},"()Ljava/lang/String;"))
                assert(q.fashionId==id)
                return require("scripts/fashion_strength").open(host,layout,modules,env,user,reader,profile,q,
                    strengthActive,closeStrength,submitStrength,message)
            end)
            if not ok then
                host.log("Fashion strength unavailable: "..tostring(child))
                return failed()
            end
            panel.pending=nil
            strengthPanel=child
            parent:addChild(child.root,21)
            state:removeHeroSound()
            panel.root:setVisible(false)
        end,failed)
    end
    local function openGift(args)
        local gifts=reader:getRowById(args.id).strength_gift
        if #gifts==0 then return message("Bộ này không có thiên phú cường hóa.") end
        local view=setmetatable({id=args.id,level=args.level or 0},{__index=modules("FashionGiftPanel")})
        function view:addWidget(child) self.root=child.root end
        function view:_creatLabelName(color,text)
            local name=modules("FashionGiftPanel")._creatLabelName(self,color,text)
            local width=name:getVirtualRenderer():getContentSize().width
            if width>108 then name:setScale(108/width) end
            return name
        end
        -- Only the controller's level hint uses rich text. Keep its localized
        -- string and measure it with the same Cocos rich text renderer.
        function view:_creatLabelDes(markup)
            local label=RichText:create()
            if markup~="" then
                local text=assert(markup:match("^<><tp=1,c=ffc85c,fs=22,>(.*)@|$"))
                label:pushBackElement(RichElementText:create(0,ccc3(255,200,92),255,text,"FZYHK--GBK1-0.ttf",22))
            end
            label:setSize(CCSizeMake(385,0))
            label:ignoreContentAdaptWithSize(false)
            label:formatText()
            label:setAnchorPoint(ccp(0,0))
            return label
        end
        view:initLayout()
        view.root:setTouchEnabled(true)
        view.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and current(panel) and giftPanel==view then closeGift() end
        end)
        panel.root:addChild(view.root,50)
        giftPanel=view
        host.log("Fashion gifts "..args.id.." rows "..#gifts.." level "..view.level)
    end
    env.panelNameConst={fashionStrengthPanel="fashionStrengthPanel",fashionGiftPanel="fashionGiftPanel"}
    env.moduleManager={open=function(name,args)
        if name=="fashionGiftPanel" then
            local ok,err=pcall(openGift,args)
            if not ok then
                host.log("Fashion gifts unavailable: "..tostring(err))
                message("Chưa đọc được thiên phú của bộ này.")
            end
            return
        end
        if name=="fashionStrengthPanel" and current(panel) then return openStrength(args) end
        if name=="bagGuidePanel" and strengthActive(strengthPanel) then
            return message(args.type=="res" and "Không đủ bạc để cường hóa." or "Không đủ đá cường hóa Thời Trang.")
        end
        unsupported()
    end}
    function state:onButtonStrength()
        if not current(panel) or panel.pending or not user.dress_info[self.current_id] then return end
        if not rights then return unsupported() end
        return base.onButtonStrength(self)
    end
    function state:onButtonReborn()
        local id=self.current_id
        if not current(panel) or panel.pending or not user.dress_info[id] then return end
        if not rights then return unsupported() end
        if id==user.dress_id or id==user.attr_dress_id or user.dress_info[id]<=1 then
            return base.onButtonReborn(self)
        end
        message("Chưa xác minh hoàn trả khi trùng sinh. Không trừ vật liệu.")
    end
    local function changeBook(page,target,outfit,source)
        if not bookPanel or not currentBook(bookPanel) or panel.pending or not syncProfile
            or context.gate(186)~=true or context.gate(67)~=true or host.loading.busy() then return end
        local previous=bookPanel
        local lines=session.book:getLineActivateNumByBookId(page)
        local tab=session.proxy.isShowAttrPanel and 1 or 2
        local show=session.proxy.isShowEquipped
        local revision=assert(tonumber(profile.revision))
        panel.pending=true
        previous.pending=true
        local function failed()
            if not currentBook(previous) then return end
            panel.pending,previous.pending=nil,nil
            message("Chưa xác nhận đổi ô. Hãy mở lại Đội Hình để đồng bộ.","Minh Giám")
        end
        host.request("beginBookChange",{page,target,outfit,source,tostring(revision),rights.bookEffects.revision},
            "(IIIILjava/lang/String;Ljava/lang/String;)Z",function(status)
                if not currentBook(previous) then return end
                if status~="ok" then return failed() end
                bookChanged=true
                local ok,problem=pcall(function()
                    assert(syncProfile() and tonumber(profile.revision)==revision+1)
                    rights=assert(models.wardrobe(profile,look))
                    user.dress_info,user.dress_expire=rights.levels,rights.expiry
                    session=require("scripts/bright_book").bind(host,layout,user,reader,
                        profile.wardrobe.brightBook,context.gate,profile.uid,assert(rights.bookEffects))
                    session.proxy.isShowEquipped=show
                    env.mainData.fashionBrightBookData=session.book
                end)
                if not ok then
                    host.log("Bright Book refresh failed: "..tostring(problem))
                    failed()
                    return closeBook(previous)
                end
                panel.pending=nil
                dismissBook()
                state:onBrightBook(page,tab,lines)
                if not bookPanel then refreshAppearance() end
            end,failed)
    end
    function state:onBrightBook(page,tab,lines)
        if not current(panel) or panel.pending or bookPanel or context.gate(186)~=true then return end
        local function alert(text) message(text,"Minh Giám") end
        if not session then return alert("Chưa đồng bộ các ô Minh Giám. Hãy mở lại Đội Hình.") end
        local ok,child=pcall(require("scripts/bright_book").open,host,layout,user,session,
            currentBook,closeBook,alert,changeBook,tonumber(page),tab,lines)
        if not ok then
            if host.log then host.log("Bright Book open failed: "..tostring(child)) end
            return alert("Không thể hiển thị Minh Giám.")
        end
        parent:addChild(child.root,21)
        bookPanel=child
        self:removeHeroSound()
        panel.root:setVisible(false)
        session.markSeen()
    end
    function state:onPanelTouch()
        if current(panel) and not panel.pending and not giftPanel and not bookPanel and self.current_id then
            return base.onPanelTouch(self)
        end
    end
    for _,key in ipairs({"equip","equip_attr","equip_looks","huoqu","qiehuan","book","bright_book","strength","reborn"}) do
        state["button_"..key]=field("Button_"..key)
    end
    for _,key in ipairs({"name","bgRight","red","timeBg"}) do state["image_"..key]=field("Image_"..key) end
    for i=1,4 do
        for _,key in ipairs({"attrName","attr","stengthName","strengthAttr"}) do
            state["label_"..key..i]=field("Label_"..key..i)
        end
    end
    state.panel_have=field("Panel_have")
    state.panel_location=field("Panel_location")
    if session then state:refreshBrightBookRP() else state.image_red:setVisible(false) end
    show("Button_bright_book",context.gate(186)==true)
    state:initButtonQiehuan()
    state.button_huoqu:setTitleText("Cách nhận")
    local events=state:createEventTable()
    events.Button_equip=unsupported
    panel:addEvent(events)
    panel:addTouchBeginSoundMap(state:createTabSound())
    local list=field("ListView_item")
    state.listView={pushBackCustomItem=function(_,item) list:pushBackCustomItem(item.root) end}
    function cell:new()
        local item=setmetatable({proxy=proxy},{__index=self})
        function item:addChild(child)
            self.root=child.root
            self.root:setSize(CCSizeMake(125,115))
        end
        function item:onTouch()
            if current(panel) then cell.onTouch(self) end
        end
        function item:setRecord(row)
            env.config.qualityEffectOpen=not CCUserDefault:sharedUserDefault():getBoolForKey("hide_quality_effect")
                and require("scripts/bright_book").frameEffect(row.quality)~=nil
            cell.setRecord(self,row)
        end
        item:initLayout()
        return item
    end
    -- Reuse the stock sort, selection, expiry badge, stat labels and list callbacks.
    -- Keep the model and title empty for missing assets, never reuse the last preview.
    function state:removeHeroSound()
        if self.soundId then SimpleAudioEngine:sharedEngine():stopEffect(self.soundId); self.soundId=nil end
    end
    function state:playHeroSound(raw)
        local id=tonumber(raw)
        if not id or CCUserDefault:sharedUserDefault():getBoolForKey("tranky.offline.effects.disabled") then return end
        local ok,sound=pcall(data.row,"sound","sound",id)
        local key=ok and sound and (sound.resource or ""):match("^(AUDIO_[%w_-]+)$")
        if not key then return end
        local path="sound/"..key..".mp3"
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)==path then return end
        self.soundId=SimpleAudioEngine:sharedEngine():playEffect(path,false)
        if host.log then host.log("Fashion voice "..id.." handle "..tostring(self.soundId)) end
    end
    function state:removeHeroView()
        base.removeHeroView(self)
        if self.portraitKey then
            models.releaseStanding(self.portraitKey)
            self.portraitKey=nil
        end
    end
    function state:addLihuiSprite()
        local id=tonumber(reader:getRowById(self.current_id).lihui_id[user.sex])
        local ok,root,key=pcall(models.standing,id,host.log)
        if not ok then
            if host.log then host.log("Fashion standing unavailable "..tostring(id).." "..tostring(root)) end
            self.hero_isLihui=false
            self.button_qiehuan:loadTextureNormal("jsonUI/publicSource/button/public_button_lihui.png")
            self.loadingPortrait=true
            self:addArmature()
            self.loadingPortrait=nil
            if current(panel) then message("Chưa nạp được tranh đứng của bộ này.") end
            return
        end
        self.armature,self.portraitKey=root,key
        self.panel_location:addChild(root)
        root:setPosition(ccp(0,0))
        if host.log then host.log("Fashion LIHUI "..self.current_id.." id "..id) end
    end
    function state:addArmature()
        local outfit=reader:getRowById(self.current_id)
        local motion=outfit.model[look.sex]
        if not require("scripts/hero_visuals").models[motion] then
            if not self.loadingPortrait then
                self.hero_isLihui=true
                self.button_qiehuan:loadTextureNormal("jsonUI/publicSource/button/public_button_xiaoren.png")
                self:addLihuiSprite()
            end
            if current(panel) then message("Chưa xác minh khung hình nhỏ của "..outfit.name..".") end
            return
        end
        host.armature("hero/"..motion)
        self.armature=models.anchoredNpc(assert(CCArmature:create(motion)),outfit.is_scale)
        self.armature:setPosition(ccp(0,25))
        self.armature:setScale(1.38)
        self.panel_location:addNode(self.armature)
        if host.log then host.log("Fashion STAND "..self.current_id.." motion "..motion) end
    end
    -- The scene owns one clock. Closing the panel removes the countdown with
    -- the node. Server time decides expiry even if the device clock is changed.
    function state:initTimer()
        local expiry=user.dress_expire[self.current_id]
        if not expiry then return end
        local left=math.max(0,expiry-profile.wardrobe.serverTime-math.max(0,os.time()-profile.wardrobe.observedAt))
        field("Label_timeNum"):setText(string.format("%d ngày %02d:%02d:%02d",
            math.floor(left/86400),math.floor(left/3600)%24,math.floor(left/60)%60,left%60))
    end
    function state:update()
        base.update(self)
        local selected=self.current_id
        local owned=user.dress_info[selected]~=nil
        show("Button_equip_attr",rights~=nil and owned and selected~=user.attr_dress_id)
        show("Button_equip_looks",rights~=nil and owned and selected~=user.dress_id)
        show("Button_huoqu",not owned)
        for _,key in ipairs({"strength","reborn","equip"}) do
            local button=self["button_"..key]
            button:setTouchEnabled(owned and button:isVisible())
        end
        for i=1,4 do
            attributes.fitLabel(self["label_attrName"..i],self["label_attr"..i])
            attributes.fitLabel(self["label_stengthName"..i],self["label_strengthAttr"..i])
        end
        if host.log then host.log("Fashion preview "..selected.." default "..look.id) end
    end
    state:initFashionItem()
    if rights and next(rights.expiry) then
        panel.root:runAction(CCRepeatForever:create(CCSequence:createWithTwoActions(CCDelayTime:create(1),
            CCCallFunc:create(function() if current(panel) then state:initTimer() end end))))
    end
    state:onSelectItem(user.dress_id)
    return panel
end
