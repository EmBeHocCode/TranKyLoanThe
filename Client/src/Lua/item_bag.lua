local vi=require("scripts/vi_VN").bag
local data = require("scripts/client_data")
local controllers = require("scripts/controller")
local tabMethods = require("scripts/ui/TabButtonList")

local timingErrors=vi.timingErrors

local function positive(value)
    if type(value)=="number" and value>0 then return value end
end

-- initBtnInfo overwrites UILang with six Chinese titles. Change text only:
-- tab 4 is hidden at the same coordinates as tab 5 in the original layout.
local function localizeTabs(state)
    local titles={lang("bag_button_item"),vi.box,vi.growth,lang("ui_2131"),vi.timed,lang("bag_button_fragment")}
    local sizes={24,26,19,19,23,26} -- 110 px tab artwork
    for i,title in ipairs(titles) do
        local button=state["btnItem"..i]
        button:setTitleText(title)
        button:setTitleFontSize(sizes[i])
    end
end

local function localizeQuality(option,colours)
    -- Keep any already localized custom names and the DB's original OR groups.
    local source=option.name
    if source=="全部" then option.name=lang("hero_btn_1")
    elseif source:find("橙",1,true) and #option.qualityIds>1 then
        option.name="≤ "..colours.getQualityNameById(5)
    elseif #option.qualityIds==1 and source:find("[\228-\233][\128-\191][\128-\191]") then
        option.name=colours.getQualityNameById(option.qualityIds[1]) or source
    end
    -- Account for the dropdown arrow and the 94 px cells, including Huyền Kim.
    local _,length=option.name:gsub("[^\128-\191]","")
    option.fontSize=length>=9 and 16 or length>=7 and 19 or 22
    option.headerSize=length>=9 and 13 or length>=7 and 16 or 19
end

local function groups(encoded)
    local result = {}
    for _, group in ipairs(data.fields(encoded or "", ",")) do
        local values = data.fields(group, "|")
        for i, value in ipairs(values) do values[i] = tonumber(value) or value end
        if #values >= 2 then result[#result + 1] = values end
    end
    return result
end

local function item(stack, types, colours)
    local routes = {item_normal = types.ITEM_TYPE_NORMAL, item_direct = types.ITEM_TYPE_DIRECT,
        item_randgift = types.ITEM_TYPE_RANDGIFT, item_godarm_gem = types.ITEM_TYPE_GODARM_GEM}
    assert(routes[stack.table] and type(stack.templateId) == "number")
    assert(type(stack.quantity) == "string" and stack.quantity:match("^[1-9]%d*$"))
    local db = stack.table == "item_normal" and "item_normal" or "item"
    local record = data.row(db, stack.table, stack.templateId)
    record.quality, record.type = tonumber(record.quality), tonumber(record.type)
    record.bag_type = groups(record.bag_type)
    local category = record.bag_type[1][1]
    assert(category >= 1 and category <= 6 and category % 1 == 0 and colours.colourTable[record.quality])
    assert(record.name and record.name ~= "")
    record.link_target_id = tonumber(record.link_target_id)
    record.time = positive(tonumber(record.time))
    if record.use_icon_text == "" then record.use_icon_text = nil end
    record.function_des = record.function_des or ""
    return {templateId = stack.templateId, dbItem = record, quantity = stack.quantity,useMax=stack.useMax,batch=stack.batch,
        choices=stack.choices,useBagIds=stack.useBagIds,useBlock=stack.useBlock,sale=stack.sale,
        lotId=type(stack.lotId)=="string" and stack.lotId or nil,
        acquired=positive(stack.acquiredAt),dailyLimit=positive(stack.dailyLimit),delayDays=positive(stack.delayDays),
        dailyRemaining=stack.dailyRemaining,
        tempItemType = routes[stack.table], text = {expire_time=positive(stack.expireTime)}}
end

local function icon(widget, record)
    if require("scripts/content_assets").load(widget,record.resourceKey,"bag") then return true end
    local key = record.small_pic or ""
    if key:match("^item/[%w_.-]+$") then
        local path = "gameImage/icon/" .. key .. ".png"
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path) ~= path then
            widget:loadTexture(path)
            return true
        end
    end
    widget:setVisible(false)
    return false
end

local function wardrobe(profile)
    local models=require("scripts/hero_models")
    assert(profile and profile.defaultAppearance)
    local look=assert(models.defaultFashion(data.row("hero","hero",profile.utid),profile.utid,profile))
    return assert(models.wardrobe(profile,look)),look.id
end

-- Scale the rendered text only. The button's background and touch bounds stay
-- at the dimensions supplied by UI_emptyBag_Cell.
local function fitBagLabel(label,background,padding)
    local renderer=label.getVirtualRenderer and label:getVirtualRenderer()
    local width=(renderer and renderer:getContentSize() or label:getSize()).width*label:getScaleX()
    local edge=background:getPositionX()+(1-background:getAnchorPoint().x)*background:getSize().width
    local anchor=label:getAnchorPoint().x
    local room=edge-padding-label:getPositionX()
    if room>0 and anchor<1 and width*(1-anchor)>room then
        label:setScale(label:getScaleX()*room/(width*(1-anchor)))
    end
    label:setTouchEnabled(false)
end

-- Empty bags use bag.link, not the item-specific drop or crafting lists.
-- The original cell dispatches only the first link ID and handles no purchase.
local function emptySources(host,layout,view,info,valid,notify,session,heroFragments,linkedChapter)
    if not info.link or info.link=="" or info.link=="0" then return end
    local ids=data.fields(info.link:gsub("|",","),",")
    local env={
        util={shader=host.shade},soundConst=g.soundConst,resPathConst={Icon="gameImage/icon/"},
        databaseManager={linkConfigDBReader={}},linkTargetManager={},shopManager={},
    }
    local mod=controllers(nil,{g=env,CCSize=CCSizeMake,AudioEngine={playEffectByID=host.playEffect}})
    local kind,targets=mod("LinkGuideConst"),mod("LinkTargetTypeConst")
    local base,cell=mod("BagEmptyPanel"),mod("BagEmptyCell")
    env.linkGuideConst=kind
    local routes={
        [targets.TARGET_TYPE_COPY]="fuben",[targets.TARGET_TYPE_FORMATION]="zhenrong",
        [targets.TARGET_TYPE_EQUIP_BAG]="zhuangbeibeibao",[targets.TARGET_TYPE_HERO_BAG]="wujiang",
        [targets.TARGET_TYPE_ACTIVITY]="huodong",[targets.TARGET_TYPE_MAIL]="youjian",
        [targets.TARGET_TYPE_RAFFLE]="jiuguan",
    }
    local function explain(message) notify(vi.sources,message) end
    local function check(raw)
        if not raw or raw=="" or raw=="0" or raw==0 then return true end
        local id=tonumber(raw)
        -- LinkDto.initSpecialFun also requires the event state for node 120.
        if id and id>0 and id~=120 and session.gate then
            local allowed,level=session.gate(id)
            if allowed==true then return true end
            if allowed==false and level then explain(vi.locked:format(level)); return false end
        end
        explain(vi.unknown)
        return false
    end
    local function follow(link)
        if not check(link.function_node) then return end
        if link.link_type==kind.LINK_SHOP then
            if heroFragments and session.heroShop and session.heroShop.accepts(link.link_id[1]) then
                return session.heroShop.open(link.link_id[1],valid)
            end
            local shop=data.row("shop","shop_config",link.link_id[1])
            if check(shop.function_node_id) then explain(vi.shop:format(link.name)) end
            return
        end
        local target=targets.TARGET_TYPE_IDS[link.link_id[1]]
        -- BagEmptyCell dispatches _linkTypeCopy directly, independent of the
        -- lobby's chapter selector. Honor the source node checked above.
        if link.link_type==kind.LINK_FUNCTION and target==targets.TARGET_TYPE_COPY and linkedChapter then
            return linkedChapter()
        end
        local route=routes[target]
        if not route or not session.jump or not session.entries then
            return explain(vi.unavailable:format(link.name))
        end
        -- Match the same visible menu entries as the lobby at tap time.
        -- A missing source gate alone never unlocks a hidden destination.
        for _,group in ipairs({1,2,4,5,7,10}) do
            for _,entry in ipairs(session.entries(group)) do
                if entry[3]==route and entry[4]~=nil then
                    if check(entry[4]) then return session.jump(route) end
                    return
                end
            end
        end
        explain(vi.menu:format(link.name))
    end
    local requested
    -- Run the route after selected() restores the touch shader. Synchronous
    -- navigation may immediately release the whole bag, including this cell.
    function env.linkTargetManager:linkById(id) requested=id end
    function env.shopManager:openShopById(id) requested=id end
    function env.databaseManager.linkConfigDBReader:getRowById(id)
        local row=data.row("link_config","link_config",id)
        local ids=data.fields((row.link_id or ""):gsub("|",","),",")
        local target=assert(tonumber(ids[1]:match("^%d+$") or ""))
        assert(row.name and row.name~="" and target>0)
        if heroFragments and host.log then
            host.log(string.format("Hero fragment source: link=%d type=%d target=%d gate=%d",
                id,tonumber(row.link_type),target,tonumber(row.function_node) or 0))
        end
        return {name=row.name,icon=row.icon,function_node=row.function_node,
            link_type=assert(tonumber(row.link_type)),link_id={target}}
    end
    function cell:new(options)
        local item=layout("UI_emptyBag_Cell")
        local root=item.root
        local model=setmetatable({_linkId=options.data,img_icon=item:getUIByName("Image_icon"),
            img_bg=item:getUIByName("Image_goBg"),lb_info=item:getUIByName("Label_label"),
            addChild=function(_,child) root:addChild(child) end},{__index=cell})
        local function icon(self)
            local key=self.linkDb.icon
            if key and key:match("^[%w_/-]+$") then
                local path=env.resPathConst.Icon..key..".png"
                if CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
                    return (self.linkDb.link_type==kind.LINK_SHOP and cell.setShopIcon or cell.setFunctionIcon)(self)
                end
            end
            if host.log then host.log("Bag source missing icon for link "..self._linkId) end
        end
        model.setShopIcon,model.setFunctionIcon=icon,icon
        local ok=pcall(cell.setData,model)
        if not ok then
            model.img_icon:setVisible(false)
            model.lb_info:setText(vi.empty)
        end
        fitBagLabel(model.lb_info,model.img_bg,12)
        root:setTouchEnabled(true)
        root:addTouchEventListener(function(sender,event)
            if not valid() then return end
            if not ok then
                if event==TOUCH_EVENT_ENDED then explain(vi.invalid) end
                return
            end
            requested=nil
            cell.selected(model,sender,event)
            if event~=TOUCH_EVENT_ENDED then return end
            if requested~=model.linkDb.link_id[1] then return explain(vi.unsupported) end
            if not pcall(follow,model.linkDb) then explain(vi.route) end
        end)
        return root
    end
    local links={}
    for _,raw in ipairs(ids) do
        assert(raw:match("^[1-9]%d*$"))
        links[#links+1]=tonumber(raw)
    end
    base.setGuide({panel_go=view:getUIByName("Panel_go")},links)
end

local function render(host, open, layout, close, notify, unsupported, config, snapshot, assets, reload, active, sync,session,profile,previous)
    local current = setmetatable({
        mainData = {bagData = snapshot},
        resPathConst={PublicSource="jsonUI/publicSource/"},
        soundConst=setmetatable({SOUND_BAG_OPEN_GRID_BTN=64},{__index=g.soundConst}),
        util = {performWithDelay = function(_, node, fn, delay)
            -- Expiry follows server seconds even with the speed control enabled.
            if CCDirector then delay=delay*CCDirector:sharedDirector():getScheduler():getTimeScale() end
            node:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(delay), CCCallFunc:create(fn)))
        end},
    }, {__index = g})
    local tabs = {new = function()
        return setmetatable({_playTouchBeginSound = function() host.playEffect(5) end}, {__index = tabMethods})
    end}
    local controller = controllers({
        ["ui.TabButtonList"] = tabs,
        ["ui.BaseListViewCell"] = {setData = function(self, value, index) self.data, self.index = value, index end},
    }, {g = current})
    local colours, types = controller("QualityColourConst"), controller("ItemConsts")
    current.qualityColourConst, current.itemConsts = colours, types
    local bag, cell, quality = controller("BagItemPanel"), controller("BagItemCell"), controller("BagItemQualityCell")
    local motion, constants = controller("MotionManager"), controller("BagConsts")
    local started=os.time()
    current.timeManager={getServerTime=function() return snapshot.serverTime+math.max(0,os.time()-started) end}
    current.timeUtil=controller("TimeUtil")
    -- Attach each countdown to its own label. Cocos removes the action with the cell.
    current.timerManager={
        addTimer=function(_,interval,tick,done,count,target)
            local timer={}
            local function step()
                if timer.cancelled or not target._lbl or tolua.isnull(target._lbl) then return end
                tick(target)
                count=count-1
                if count<=0 then done(target) else current.util:performWithDelay(target._lbl,step,interval) end
            end
            current.util:performWithDelay(target._lbl,step,interval)
            return timer
        end,
        removeTimer=function(_,timer) if type(timer)=="table" then timer.cancelled=true end end,
    }
    local items, missing = {}, 0
    for _, stack in ipairs(snapshot.items) do
        local ok, row = pcall(item, stack, types, colours)
        if ok then items[#items + 1] = row else missing = missing + 1 end
    end
    local panel = open("UI_Bag_ItemPanel")
    local popup,pending,state
    -- The lobby back handler pops one nested dialog per press.
    function panel.dismissReward()
        if pending then return true end
        if not popup then return false end
        if popup.dismiss then popup.dismiss() end
        return true
    end
    local warned=previous and previous.iconWarning or false
    -- A server read rebuilds the widgets. Keep the original panel selection
    -- for that refresh only, never across closing and reopening the bag.
    local function refresh()
        if active and not active(panel) then return end
        reload({tab=state._curBagType,quality=table.concat(state._curQualityIds,","),
            expanded=state.imgQualityListBg:isVisible(),iconWarning=warned})
    end
    -- Let the original selected() own single/batch/choice dispatch. Bind only
    -- the local routes and the HTTP command, never initialise the RPC proxy.
    local proxyMethods=controller("BagItemProxy")
    current.mainData.userdata={level=snapshot.level}
    current.bagConsts=constants
    current.alertSuspend={showAlert=function(_,message)
        local level=message:match("^大于(%d+)级不可使用$")
        if level then message=vi.maxLevel:format(level)
        elseif message=="道具已过期，无法使用" then message=timingErrors.item_expired
        elseif message:find("您今日本物品使用次数已达",1,true) then message=timingErrors.item_daily_limit
        elseif message:match("可以使用$") then message=timingErrors.item_delayed end
        notify(vi.title,message)
    end}
    current.panelNameConst={baseItemBatchUsePanel="UI_Bag_ItemUsePanel",bagItemChoosePanel="UI_Bag_ItemChoose"}
    snapshot.daily_use={}
    local function dispatch(entry,gates,choice,submit,dismiss)
        local record=entry.dbItem
        local selected,params
        current.moduleManager={open=function(name,value) selected,params=name,value end,
            close=function(name) if name==current.panelNameConst.baseItemBatchUsePanel then dismiss() end end}
        local dbItem={choose=choice and record.choose or "",use_bag_ids=gates,
            level=positive(tonumber(record.level)),user_level_max=positive(tonumber(record.user_level_max)),
            daily_limit=entry.dailyLimit,delay_day=entry.delayDays,limit_use=positive(tonumber(record.limit_use))}
        if entry.dailyLimit then
            if type(entry.dailyRemaining)~="number" or not dbItem.limit_use then unsupported(); return end
            snapshot.daily_use[entry.templateId]=entry.dailyLimit-entry.dailyRemaining
        end
        if (dbItem.level or dbItem.user_level_max) and type(snapshot.level)~="number" then unsupported(); return end
        if not choice and (tonumber(entry.quantity)>1 and not dbItem.limit_use)~=entry.batch then unsupported(); return end
        snapshot.bagIsFullByBagTb=function() return entry.useBlock=="bag_full" or entry.useBlock=="capacity_unverified" end
        local proxy={checkIsExpire=proxyMethods.checkIsExpire,calcuUseMax=function() return entry.useMax end,
            useGoods=function(_,_,n,_,_,callback) submit(n,nil,callback) end}
        local route=setmetatable({proxy=proxy,_data={dbItem=dbItem,id=entry.lotId or entry.templateId,
            num=tonumber(entry.quantity),time=entry.acquired,text=entry.text,
            templateId=entry.templateId,tempItemType=entry.tempItemType}},{__index=cell})
        route:selected()
        return selected,params
    end
    local function use(entry)
        if pending or popup then return end
        local record,max=entry.dbItem,entry.useMax
        if entry.tempItemType~=types.ITEM_TYPE_DIRECT or not active or not active(panel) or not sync then unsupported(); return end
        local choice=record.choose and record.choose~="" and record.choose~="0"
        local blocked=type(max)~="number" or max%1~=0 or max<0 or max>tonumber(entry.quantity)
            or type(entry.batch)~="boolean" or type(snapshot.revision)~="string"
            or type(snapshot.useRevision)~="string" or #snapshot.useRevision~=64
        if not choice and (blocked or max>99999 or type(entry.choices)=="table") then unsupported(); return end
        local gates=type(entry.useBagIds)=="table" and entry.useBagIds or {}
        local raw=record.use_bag_ids or ""
        local ids=raw~="" and raw~="0" and data.fields(raw:gsub("|",","),",") or {}
        if #ids~=#gates then blocked=true end
        for i,key in ipairs(ids) do if tonumber(key)~=gates[i] then blocked=true end end
        if blocked and not choice then unsupported(); return end
        if entry.useBlock=="bag_full" then notify("Túi","Túi không đủ chỗ."); return end
        if entry.useBlock=="capacity_unverified" then notify("Túi","Chưa xác minh sức chứa túi."); return end
        if timingErrors[entry.useBlock] then
            notify("Túi",timingErrors[entry.useBlock])
            if entry.useBlock=="item_delayed" or entry.useBlock=="item_daily_limit" then refresh() end
            return
        end
        if positive(tonumber(record.daily_limit))~=entry.dailyLimit or positive(tonumber(record.delay_day))~=entry.delayDays
            or (entry.dailyLimit and (entry.batch or choice or max>1))
            or ((entry.delayDays or entry.text.expire_time or entry.acquired) and
                (not entry.lotId or not entry.acquired or type(snapshot.serverTime)~="number"))
            or (record.time and not entry.text.expire_time) then unsupported(); return end
        for _,key in ipairs({"link_target_id","new_year_id",
            "use_max_type","require_ids"}) do
            local value=record[key]
            if value and value~="" and value~="0" and value~=0 then unsupported(); return end
        end
        if max==0 then notify("Túi","Cấp hiện tại chưa phù hợp để dùng vật phẩm."); return end
        -- Fixed boxes have no Choices array. Only handle the single, permanent
        -- outfit tuple. The server still checks the policy revision and ownership.
        local fixed
        if not choice and type(record.reward)=="string" then
            local kind,id=record.reward:match("^(%d+)|([1-9]%d*)|1$")
            if tonumber(kind)==controller("PriceTypeConst").FASHION then fixed=tonumber(id) end
        end
        local input
        local function dismiss()
            if input then input:unregisterScriptEditBoxHandler(); input=nil end
            if popup then popup.root:removeFromParentAndCleanup(true); popup=nil end
        end
        local function submit(count,index,accepted)
            if pending or not active(panel) or count<1 or count>max or count%1~=0 then return end
            if choice and (blocked or type(index)~="number" or index%1~=0 or index<0 or index>=#entry.choices) then return end
            local prize=choice and entry.choices[index+1]
            local outfit=fixed or (prize and prize.type==controller("PriceTypeConst").FASHION and prize.templateId)
            if outfit then
                local ok,rights=pcall(wardrobe,profile)
                if not ok or count~=1 or tostring(profile.revision)~=snapshot.revision then
                    return notify("Túi","Cần đồng bộ Thời Trang trước khi nhận một bộ.")
                end
                if rights.levels[outfit] then return notify(vi.title,vi.owned) end
            end
            pending=true
            local function failed()
                pending=false
                if active(panel) then notify("Túi","Chưa xác nhận được việc sử dụng vật phẩm.") end
            end
            local args={entry.templateId,count,snapshot.revision,snapshot.useRevision}
            if choice then table.insert(args,3,index) end
            local method=choice and "beginUseChoice" or "beginUseDirect"
            local signature=choice and "(IIILjava/lang/String;Ljava/lang/String;)Z" or "(IILjava/lang/String;Ljava/lang/String;)Z"
            if entry.lotId then
                if not choice then table.insert(args,3,-1) end
                args[#args+1]=entry.lotId
                method,signature="beginUseLot","(IIILjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z"
            end
            host.request(method,args,signature,function(status)
                    pending=false
                    if status=="ok" and not sync() then
                        if not active(panel) then return end
                        dismiss()
                        notify(vi.title,outfit and "Cần tải lại hồ sơ để kiểm tra quyền sở hữu Thời Trang." or vi.resync)
                        return refresh()
                    end
                    if not active(panel) then return end
                    if status=="ok" and outfit then
                        -- The same profile table backs Formation and Wardrobe. Never
                        -- create a local grant, or resubmit after an incomplete reload.
                        local ok,rights,default=pcall(wardrobe,profile)
                        if not ok or not tonumber(snapshot.revision) or tonumber(profile.revision)~=tonumber(snapshot.revision)+1
                            or rights.levels[outfit]~=1 or rights.expiry[outfit] or outfit==default then
                            dismiss()
                            notify("Túi","Cần tải lại hồ sơ để kiểm tra quyền sở hữu Thời Trang.")
                            return refresh()
                        end
                    end
                    if status=="ok" and accepted then accepted() end
                    if status~="ok" then
                        local errors={item_limit="Không đủ vật phẩm.",direct_use_locked="Chưa đủ điều kiện sử dụng.",
                            bag_full="Túi không đủ chỗ.",capacity_unverified="Chưa xác minh sức chứa túi.",
                            invalid_choice="Lựa chọn không hợp lệ.",
                            fashion_already_owned=vi.chooseOther,
                            fashion_single_only=vi.single,
                            stale_profile="Túi đã thay đổi.",catalog_changed="Cấu hình vật phẩm đã thay đổi.",
                            balance_limit="Số dư sau khi dùng vượt giới hạn.",direct_use_unverified="Chưa xác minh phần thưởng."}
                        notify("Túi",timingErrors[status] or errors[status] or "Máy chủ chưa xác nhận giao dịch.")
                        if not timingErrors[status] and status~="stale_profile" and status~="catalog_changed" and status~="item_limit" then return end
                    end
                    dismiss()
                    refresh()
                end,failed)
        end
        local route,params=dispatch(entry,gates,choice,submit,dismiss)
        if not route then return end
        if route~=(choice and "UI_Bag_ItemChoose" or "UI_Bag_ItemUsePanel") then unsupported(); return end
        local dialog=layout(route)
        local model,limit
        if choice then
            local ok
            ok,model,limit=pcall(require("scripts/item_choice").bind,dialog,entry,max,layout,host,
                function(n,index) if popup==dialog then submit(n,index) end end,notify,blocked,profile,snapshot.revision)
            if not ok then notify("Túi","Chưa đọc được cấu hình chọn thưởng."); return end
        else
            limit=fixed and 1 or params.calcuUseMax()
            model=setmetatable({_max_num=limit,use_max=limit,
                _callBack=function(n) if popup==dialog then params.cb(n) end end},{__index=controller("BaseItemBatchUsePanel")})
            local name=dialog:getUIByName("Label_name")
            name:setText(record.name)
            name:setColor(ccc3(colours.getColourByQualityId(record.quality)))
            dialog:getUIByName("Label_ownNum"):setText(entry.quantity)
            icon(dialog:getUIByName("Image_icon"),record)
        end
        local nav={page=1,limit=limit}
        model._pageNavigator=nav
        function nav:regPageInfo(n) self.limit=math.min(n,limit) end
        function nav:getCurrentPage() return self.page end
        function nav:setCurrentPage(n)
            self.page=math.max(1,math.min(math.floor(n),self.limit))
            dialog:getUIByName("Label_num"):setText(tostring(self.page))
        end
        nav:setCurrentPage(1)
        model.panel,model.lb_nums,model.inputBgImg=dialog,dialog:getUIByName("Label_num"),dialog:getUIByName("Image_numBg")
        model.bt=dialog:getUIByName(choice and "Button_confirm" or "Button_use")
        model.bt_use=model.bt
        for i,key in ipairs({"Button_add10","Button_reduce10","Button_add50","Button_reduce50","Button_reduce","Button_add"}) do
            model["bt_"..i]=dialog:getUIByName(key)
        end
        model.bt:enableTitleStroke(ccc3(92,51,32),1,true)
        model.getTouchPriority=function() return -128 end
        if CCEditBox and CCScale9Sprite then
            model.useInputBox=true
            local ok=pcall(model.initTouchBox,model)
            input=model.mainInputField
            if not ok then
                if input then input:removeFromParentAndCleanup(true); input=nil end
                model.useInputBox=false
                notify("Túi","Không mở được bàn phím. Có thể dùng nút tăng giảm số lượng.")
            end
        end
        local events=model:createTabEvent()
        events.Image_bg=function()
            if input and model.openKeyboard then
                input:onExit()
                dialog.root:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(1),CCCallFunc:create(function()
                    if input and popup==dialog then input:onEnter() end
                end)))
            end
        end
        events.Button_add=function() nav:setCurrentPage(nav.page+1) end
        events.Button_reduce=function() nav:setCurrentPage(nav.page-1) end
        dialog:addEvent(events)
        dialog:addTouchBeginSoundMap(model:createTabSound())
        dialog.root:setTouchEnabled(true)
        dialog.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and not pending and popup==dialog then dismiss() end
        end)
        dialog.dismiss=dismiss
        popup=dialog
        panel.root:addChild(dialog.root,20)
    end
    local function get(name) return panel:getUIByName(name) end
    local list, qualityList = get("ListView_show"), get("ListView_quality_show")
    list:setItemsMargin(5)
    qualityList:setItemsMargin(8)
    get("Panel_item_show"):setVisible(true)
    get("Panel_quality_selection"):setVisible(true)
    get("Image_selection_bg"):setTouchEnabled(true)
    local cells, visible = {}, {}
    state = setmetatable({
        btnItem = get("Button_item"), btnOneClick = get("Button_oneClick_enable"),
        imgQualityListBg = get("Image_quality_bg"), lbQualityFilter = get("Label_quality"),
        _curBagType = 1, _curQualityIds = {0}, close = close,
        refinery = function()
            if popup or pending or not active or not active(panel) then return end
            popup=require("scripts/item_sales").open(host,panel,layout,snapshot,items,icon,
                function() return active(panel) end,function() popup=nil end,notify,sync,refresh)
        end,
        onOneClickOpenBox = function()
            if popup or pending then return end
            if type(snapshot.boxPreview)~="table" or not active then unsupported(); return end
            if #snapshot.boxPreview==0 then notify("Túi","Chưa có rương đủ điều kiện mở nhanh."); return end
            if not active(panel) then return end
            local function submit(selection)
                if pending or not active(panel) then return end
                pending=true
                local function finished(status)
                    pending=false
                    if not active(panel) then return end
                    if status=="ok" then
                        if not sync() then notify("Túi","Đã mở rương. Cần tải lại hồ sơ.") end
                    else notify(vi.title,vi.openErrors[status] or vi.openUnknown) end
                    refresh()
                end
                host.request("beginOpenBoxes",{selection,snapshot.revision,snapshot.useRevision},
                    "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z",finished,function() finished("offline") end)
            end
            local ok,dialog=pcall(require("scripts/item_boxes").open,panel,layout,snapshot,items,session,bag,
                function() return active(panel) and not pending end,function() popup=nil end,submit)
            if ok then popup=dialog else notify("Túi","Chưa xác minh được danh sách rương hoặc biểu tượng.") end
        end, _qualityAdapter = {getShowAllCell = function() return cells end},
        proxy = {getItemTbByBagType = function(_, key) assert(key == constants.BAG_ITEM); return items end},
    }, {__index = bag})
    for i = 1, 6 do state["btnItem" .. i] = get("Button_item" .. i) end
    state.btnOneClick:setVisible(false)
    state.imgQualityListBg:setVisible(true)
    function state:emptyStatus(hasItems)
        if self.empty then self.empty.root:removeFromParentAndCleanup(true); self.empty = nil end
        if hasItems or missing > 0 then return end
        self.empty=session.emptyBag(panel,constants.BUTTONITEM,function(view)
            return self.empty==view and not popup and not pending
        end)
    end
    function state:update_Items()
        list:removeAllItems()
        visible = {}
        local row
        for index, entry in ipairs(self:updateData()) do
            local column = (index - 1) % constants.ROW_HAS_NUM
            if column == 0 then
                row = Layout:create()
                row:setSize(CCSizeMake(926, 145))
                list:pushBackCustomItem(row)
            end
            local record = entry.dbItem
            local fragment = record.type == types.NORMAL_FRAGMENT
            local view = layout(fragment and "UI_Bag_ArmFragmentCell" or "UI_Bag_ItemCell")
            local function field(key) return view:getUIByName(key) end
            local name = field("Label_name")
            if fragment then
                local part = controller("BagItemFragmentCell")
                name:setText(record.name)
                name:setColor(ccc3(colours.getColourByQualityId(record.quality)))
                local needed = tonumber(record.composite_number)
                if needed and needed>0 then
                    local cell=setmetatable({bt_show=field("Button_show"),lb_num=field("Label_num"),
                        lb_notenough=field("Label_tips"),_data={num=tonumber(entry.quantity),
                            dbItem={composite_number=needed}}},{__index=part})
                    function cell:addArmature()
                        if not pcall(function()
                            host.armature(controller("BaseBagPanel").COMPOSEBUTTON)
                            part.addArmature(self)
                        end) then host.log("Bag composition effect unavailable") end
                    end
                    cell:composeStatus()
                    if entry.lotId and tonumber(entry.quantity)>=needed then
                        cell:removeArmature()
                        cell.bt_show:setTitleText(vi.notSupported)
                        cell.bt_show:setTitleFontSize(18)
                    end
                else
                    field("Button_show"):setTitleText(vi.notSupported)
                    field("Button_show"):setTitleFontSize(18)
                    field("Label_tips"):setVisible(false)
                end
                field("Label_num"):setText(entry.quantity .. (needed and ("/" .. needed) or ""))
                view:addEvent(part.createEvent({btCallBack = function()
                    if assets and needed and needed>0 then assets.normal(panel, entry, refresh, snapshot.revision) else unsupported() end
                end}))
                view:addTouchBeginSoundMap(part.createTabSound())
            else
                local adapter = {lb_name = name, lb_info = field("Label_describe"), bt = field("Button_use"),
                    lb_time = field("Label_time"), lb_time_num = field("Label_time_num"), selected = function() use(entry) end,
                    addItemIcon = function() name:setText(record.name .. " ×" .. entry.quantity) end}
                if entry.text.expire_time then
                    local timer=setmetatable({},{__index=controller("LessTimeLabelAdapter")})
                    timer:ctor()
                    timer:regInfo(adapter.lb_time_num,function(self,seconds)
                        if seconds<=0 then return vi.expired end
                        return cell._lessTimerChangeFunc1(self,seconds)
                    end,adapter,cell._lessTimerComplete1,adapter)
                    adapter.time_LblAdapter=timer
                end
                cell.setData(adapter, entry, index)
                -- The second, duration-only branch hides both absolute-expiry labels.
                if entry.text.expire_time then
                    adapter.lb_time:setVisible(true)
                    adapter.lb_time_num:setVisible(true)
                    if entry.text.expire_time<=current.timeManager:getServerTime() then
                        adapter.lb_time_num:setText(vi.expired)
                    end
                end
                view:addEvent(cell.createTabEvent(adapter))
                view:addTouchBeginSoundMap(cell.createTabSound())
            end
            if not icon(field(fragment and "Image_item" or "Image_icon"), record) and not warned then
                notify("Túi", "Thiếu biểu tượng cho một số vật phẩm.")
                warned = true
            end
            view.root:setAnchorPoint(ccp(0, 0))
            view.root:setPosition(ccp(467 * column, 0))
            row:addChild(view.root)
            visible[#visible + 1] = view.root
        end
        list:jumpToTop()
    end
    function state:_startMotion() motion:showItemsByStep(visible, nil, 0.03) end
    local actions = state:createTabEvent()
    actions.Button_pilianghecheng = unsupported
    panel:addEvent(actions)
    panel:addTouchBeginSoundMap(state:createTabSound())
    state:initBtnInfo()
    localizeTabs(state)
    function state:onQualitySelected(option)
        self.lbQualityFilter:setFontSize(option.headerSize)
        bag.onQualitySelected(self,option)
    end
    local selectedQuality
    if previous then
        state._curBagType=previous.tab
        state.tabButtons:setDefaultSelect(state["btnItem"..previous.tab])
        state.btnOneClick:setVisible(previous.tab==2)
        state.imgQualityListBg:setVisible(previous.expanded)
    end
    for _, values in ipairs(groups(config.bag_quality_type)) do
        local option = {name = tostring(values[1]), qualityIds = {}}
        for i = 2, #values do
            if colours.colourTable[values[i]] then table.insert(option.qualityIds, values[i]) end
        end
        if #option.qualityIds > 0 then
            localizeQuality(option,colours)
            local view = layout("UI_Bag_ItemPanel_quality")
            view.root:setTouchEnabled(false)
            view:getUIByName("Panel_27"):setTouchEnabled(false)
            view:getUIByName("Panel_touch"):setTouchEnabled(true)
            local q = setmetatable({lb_quality = view:getUIByName("Label_quality"),
                imgXuanzhong = view:getUIByName("Image_xuanzhong"),
                cellSelectedBySelf = function() state:onQualitySelected(option) end}, {__index = quality})
            q.lb_quality:setFontSize(option.fontSize)
            q:setData(option)
            if previous and previous.quality==table.concat(option.qualityIds,",") then selectedQuality=option end
            q:setSelected(option.qualityIds[1] == 0)
            if option.qualityIds[1] == 0 then
                state.lbQualityFilter:setFontSize(option.headerSize)
                state.lbQualityFilter:setText(option.name)
            end
            view:addEvent(q:createTabEvent())
            view:addTouchBeginSoundMap(q:createTabSound())
            qualityList:pushBackCustomItem(view.root)
            cells[#cells + 1] = q
        end
    end
    if #cells == 0 then notify("Túi", "Chưa đọc được bộ lọc phẩm chất.") end
    if missing > 0 then notify("Túi", "Chưa đọc được cấu hình của " .. missing .. " loại vật phẩm.") end
    if selectedQuality then state:onQualitySelected(selectedQuality) else state:update_Items() end
    state:_startMotion()
end

return function(host, open, layout, close, notify, unsupported, config, assets, active, sync,profile,jump,gate,entries,heroShop,openLinked)
    local session={jump=jump,gate=gate,entries=entries,heroShop=heroShop}
    -- BaseBagPanel.emptyStatus uses the selected bag tag for both the
    -- description and navigation links, including the hero fragments tab.
    function session.emptyBag(panel,tag,visible)
        local ok,info=pcall(data.row,"bag","bag",tag)
        if not ok or not info.des then notify("Túi","Không đọc được cấu hình túi trống."); return end
        local view=layout("UI_emptyBag_Bg")
        local heroFragments=tag==controllers()("BagConsts").BUTTONSOULFRAGMENT
        local description=view:getUIByName("Label_info")
        description:setText(heroFragments and vi.emptyHeroFragments or info.des)
        fitBagLabel(description,view:getUIByName("Image_bg"),12)
        local function live() return active and active(panel) and visible(view) end
        local function linkedChapter() openLinked(panel,live) end
        local loaded,reason=pcall(emptySources,host,layout,view,info,function()
            return live() and not panel.dismissChapter and (not host.loading.busy or not host.loading.busy())
        end,notify,session,heroFragments,heroFragments and openLinked and linkedChapter or nil)
        if not loaded then
            if host.log then host.log("BagEmptyPanel: "..tostring(reason)) end
            notify("Túi",vi.missing)
        end
        view.root:setPosition(ccp(150,180))
        panel.root:addChild(view.root)
        return view
    end
    if assets then assets.emptyBag=session.emptyBag end
    local function failed() notify("Túi", "Chưa thể đọc túi vật phẩm từ máy chủ.") end
    local function refresh(previous)
        host.request("beginBagRead", {}, "()Z", function(status)
            if status == "route_unavailable" then unsupported(); return end
            if status ~= "ok" then failed(); return end
            local raw = host.bridge("itemBag", {}, "()Ljava/lang/String;")
            local ok, snapshot = pcall((cjson or require("cjson")).decode, raw)
            if not ok or type(snapshot) ~= "table" or type(snapshot.items) ~= "table" then failed(); return end
            host.loading.switch(function()
                render(host, open, layout, close, notify, unsupported, config, snapshot, assets, refresh,active,sync,session,profile,previous)
            end, function() close(); failed() end)
        end, failed)
    end
    return function() refresh() end
end
