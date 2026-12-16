local data = require("scripts/client_data")
local controllers = require("scripts/controller")
local tabMethods = require("scripts/ui/TabButtonList")

local timingErrors={item_expired="Vật phẩm đã hết hạn.",item_daily_limit="Đã hết lượt dùng hôm nay.",
    item_delayed="Chưa đến ngày sử dụng.",item_time_unverified="Chưa xác minh ngày nhận vật phẩm."}

local function positive(value)
    if type(value)=="number" and value>0 then return value end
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

local function render(host, open, layout, close, notify, unsupported, config, snapshot, assets, refresh, active, sync,session)
    local current = setmetatable({
        mainData = {bagData = snapshot},
        resPathConst={PublicSource="jsonUI/publicSource/"},
        soundConst=setmetatable({SOUND_BAG_OPEN_GRID_BTN=64},{__index=g.soundConst}),
        util = {performWithDelay = function(_, node, fn, delay)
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
    local popup,pending
    -- Let the original selected() own single/batch/choice dispatch. Bind only
    -- the local routes and the HTTP command, never initialise the RPC proxy.
    local proxyMethods=controller("BagItemProxy")
    current.mainData.userdata={level=snapshot.level}
    current.bagConsts=constants
    current.alertSuspend={showAlert=function(_,message) notify("Túi",message) end}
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
        local input
        local function dismiss()
            if input then input:unregisterScriptEditBoxHandler(); input=nil end
            if popup then popup.root:removeFromParentAndCleanup(true); popup=nil end
        end
        local function submit(count,index,accepted)
            if pending or not active(panel) or count<1 or count>max or count%1~=0 then return end
            if choice and (blocked or type(index)~="number" or index%1~=0 or index<0 or index>=#entry.choices) then return end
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
                    if status=="ok" and not sync() then failed(); return end
                    if not active(panel) then return end
                    if status=="ok" and accepted then accepted() end
                    if status~="ok" then
                        local errors={item_limit="Không đủ vật phẩm.",direct_use_locked="Chưa đủ điều kiện sử dụng.",
                            bag_full="Túi không đủ chỗ.",capacity_unverified="Chưa xác minh sức chứa túi.",
                            invalid_choice="Lựa chọn không hợp lệ.",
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
                function(n,index) if popup==dialog then submit(n,index) end end,notify,blocked)
            if not ok then notify("Túi","Chưa đọc được cấu hình chọn thưởng."); return end
        else
            limit=params.calcuUseMax()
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
    local state = setmetatable({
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
                    else notify("Túi","Chưa xác nhận mở rương. Đang tải lại túi.") end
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
        local ok, info = pcall(data.row, "bag", "bag", constants.BUTTONITEM)
        if not ok or not info.des then notify("Túi", "Không đọc được cấu hình túi trống."); return end
        self.empty = layout("UI_emptyBag_Bg")
        self.empty:getUIByName("Label_info"):setText(info.des)
        self.empty.root:setPosition(ccp(150, 180))
        panel.root:addChild(self.empty.root)
    end
    local warned = false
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
                        cell.bt_show:setTitleText("Chưa hỗ trợ")
                    end
                else
                    field("Button_show"):setTitleText("Chưa hỗ trợ")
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
                    timer:regInfo(adapter.lb_time_num,cell._lessTimerChangeFunc1,adapter,cell._lessTimerComplete1,adapter)
                    adapter.time_LblAdapter=timer
                end
                cell.setData(adapter, entry, index)
                -- The second, duration-only branch hides both absolute-expiry labels.
                if entry.text.expire_time then
                    adapter.lb_time:setVisible(true)
                    adapter.lb_time_num:setVisible(true)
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
    for _, values in ipairs(groups(config.bag_quality_type)) do
        local option = {name = tostring(values[1]), qualityIds = {}}
        for i = 2, #values do
            if colours.colourTable[values[i]] then table.insert(option.qualityIds, values[i]) end
        end
        if #option.qualityIds > 0 then
            local view = layout("UI_Bag_ItemPanel_quality")
            view.root:setTouchEnabled(false)
            view:getUIByName("Panel_touch"):setTouchEnabled(true)
            local q = setmetatable({lb_quality = view:getUIByName("Label_quality"),
                imgXuanzhong = view:getUIByName("Image_xuanzhong"),
                cellSelectedBySelf = function() state:onQualitySelected(option) end}, {__index = quality})
            q:setData(option)
            q:setSelected(option.qualityIds[1] == 0)
            if option.qualityIds[1] == 0 then state.lbQualityFilter:setText(option.name) end
            view:addEvent(q:createTabEvent())
            view:addTouchBeginSoundMap(q:createTabSound())
            qualityList:pushBackCustomItem(view.root)
            cells[#cells + 1] = q
        end
    end
    if #cells == 0 then notify("Túi", "Chưa đọc được bộ lọc phẩm chất.") end
    if missing > 0 then notify("Túi", "Chưa đọc được cấu hình của " .. missing .. " loại vật phẩm.") end
    state:update_Items()
    state:_startMotion()
end

return function(host, open, layout, close, notify, unsupported, config, assets, active, sync)
    local session={}
    local function failed() notify("Túi", "Chưa thể đọc túi vật phẩm từ máy chủ.") end
    local function refresh()
        host.request("beginBagRead", {}, "()Z", function(status)
            if status == "route_unavailable" then unsupported(); return end
            if status ~= "ok" then failed(); return end
            local raw = host.bridge("itemBag", {}, "()Ljava/lang/String;")
            local ok, snapshot = pcall((cjson or require("cjson")).decode, raw)
            if not ok or type(snapshot) ~= "table" or type(snapshot.items) ~= "table" then failed(); return end
            host.loading.switch(function()
                render(host, open, layout, close, notify, unsupported, config, snapshot, assets, refresh,active,sync,session)
            end, function() close(); failed() end)
        end, failed)
    end
    return refresh
end
