local data = require("scripts/client_data")

local function lookup(db, tableName, id)
    local ok, record = pcall(data.row, db, tableName, id)
    if ok then return record end
    return {}
end

local function icon(node, name)
    if type(name) == "string" and name:match("^[%w_]+/[%w_.-]+$") then
        local path = "gameImage/icon/" .. name .. ".png"
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path) ~= path then
            node:loadTexture(path)
            return
        end
    end
    node:setVisible(false)
end

return function(host, controller, layout, open, close, notify, unavailable, current, sync, profile, config, jump)
    local popup
    local function dismiss()
        if not popup then return false end
        popup.root:removeFromParentAndCleanup(true)
        popup = nil
        return true
    end
    -- Keep the three baseline go() callbacks isolated from the network proxy.
    local routes=require("scripts/controller")(nil,{g={
        panelNameConst={bagGuidePanel="bagGuidePanel"},
        moduleManager={open=function(route,args)
            local stack=args.data
            local panel=stack.ownerPanel
            if popup or not current(panel) then return end
            if route~="bagGuidePanel" or args.type~="item" then unavailable(); return end
            local view
            local function active() return view~=nil and popup==view and current(panel) end
            local function message(text) notify("Nguồn mảnh",text) end
            local ok,result,refreshGuide=pcall(require("scripts/material_guide"),host,layout,controller,profile,args,
                {owned=stack.quantity,table=stack.sourceTable},active,dismiss,jump,message,unavailable)
            if not ok then
                host.log("Fragment guide: "..tostring(result))
                message("Chưa đọc được nguồn mảnh.")
                return
            end
            view,popup=result,result
            panel.root:addChild(view.root,100)
            refreshGuide()
        end},
    }})
    local function showSource(panel,kind,stack)
        local hero=kind=="hero"
        local name=hero and "BagSoulFragmentCell" or kind=="equipment" and "BagFragmentCell" or "BagItemFragmentCell"
        routes(name).go({_data={ownerPanel=panel,templateId=stack.templateId,quantity=stack.quantity,
            sourceTable=hero and "item_soul" or kind=="equipment" and "item_fragment" or "item_normal"}})
    end
    local function failure() notify("Túi", "Không đọc được tài sản từ máy chủ.") end
    local function read(done)
        host.request("beginAssetsRead", {}, "()Z", function(status)
            if status == "route_unavailable" then unavailable(); return end
            if status ~= "ok" then failure(); return end
            local raw = host.bridge("ownedAssets", {}, "()Ljava/lang/String;")
            local ok, value = pcall((cjson or require("cjson")).decode, raw)
            if not ok or type(value) ~= "table" or type(value.revision) ~= "string"
                or type(value.fragments) ~= "table" or type(value.equipment) ~= "table" then failure(); return end
            done(value)
        end, failure)
    end

    local function expand(panel, kind, refresh)
        if popup or not current(panel) then return end
        read(function(snapshot)
            if popup or not current(panel) then return end
            local quote
            if type(snapshot.bagQuotes)=="table" then
                for _, option in ipairs(snapshot.bagQuotes) do
                    if option.bag==kind then quote=option; break end
                end
            end
            if not quote or type(quote.policyRevision)~="string" or type(quote.purchases)~="number"
                or type(quote.limit)~="number" or type(quote.step)~="number" then
                notify("Mở rộng túi","Chưa xác minh sức chứa, số lần mua hoặc bảng giá."); return
            end
            if quote.purchases>=quote.limit then notify("Mở rộng túi","Đã đạt giới hạn mở rộng."); return end
            if type(quote.gold)~="number" then unavailable(); return end
            local dialog = layout("UI_current_buy")
            local module = controller("SpendGoldPanel")
            local function confirm()
                if popup~=dialog or not current(panel) then return end
                dismiss()
                host.request("beginExpandBag",{kind,quote.purchases,snapshot.revision,quote.policyRevision},
                    "(Ljava/lang/String;ILjava/lang/String;Ljava/lang/String;)Z",function(status)
                        if not current(panel) then return end
                        if status=="ok" then
                            if not sync() then failure(); return end
                            refresh()
                            return
                        end
                        local errors = {insufficient_gold="Không đủ nguyên bảo.",bag_limit="Đã đạt giới hạn mở rộng.",
                            catalog_changed="Bảng giá đã thay đổi.",bag_changed="Số lần mua đã thay đổi.",
                            stale_profile="Hồ sơ đã thay đổi.",capacity_unverified="Chưa xác minh sức chứa."}
                        notify("Mở rộng túi",errors[status] or "Máy chủ chưa xác nhận giao dịch.")
                        if status=="catalog_changed" or status=="bag_changed" or status=="stale_profile" then refresh() end
                    end,failure)
            end
            local function field(key) return dialog:getUIByName(key) end
            field("Label_title"):setText("Mở rộng túi")
            field("Label_content1"):setText(string.format("Dùng %d nguyên bảo để mở thêm %d ô %s?",
                quote.gold,quote.step,kind=="hero" and "võ tướng" or "trang bị"))
            field("Label_content2"):setText(string.format("Đã mở rộng %d/%d lần",quote.purchases,quote.limit))
            field("Button_cancel"):setTitleText("Hủy")
            field("Button_confirm"):setTitleText("Xác nhận")
            field("Panel_check_0"):setVisible(false)
            local handlers = setmetatable({close=dismiss,_sureBtnHandler=confirm},{__index=module})
            dialog:addEvent(handlers:_createEvents())
            dialog:addTouchBeginSoundMap(handlers:createTabSound())
            dialog.root:setTouchEnabled(true)
            popup=dialog
            panel.root:addChild(dialog.root,20)
        end)
    end

    local function compose(panel, snapshot, stack, target, refresh)
        local uid,tab=profile.uid,panel.soulRead
        local function active()
            return current(panel) and profile.uid==uid and panel.soulRead==tab
        end
        local function busy()
            return panel.composePending or (host.loading and host.loading.busy and host.loading.busy())
        end
        local function finish(ticket)
            if panel.composePending~=ticket then return false end
            panel.composePending=nil
            return active()
        end
        -- Never spend against the same quote after an uncertain response. If the
        -- bridge still owns the timed-out request the next tap is read-only.
        local function reconcile()
            panel.composeStale=snapshot
            if host.loading and host.loading.ready and not host.loading.ready() then
                notify("Ghép mảnh","Đang chờ máy chủ. Bấm lại để kiểm tra kết quả.")
                return
            end
            local ticket={}
            panel.composePending=ticket
            local function received(status)
                if not finish(ticket) then return end
                if status~="ok" or not sync() then
                    notify("Ghép mảnh","Chưa tải được kết quả. Bấm lại để kiểm tra.")
                    return
                end
                refresh()
            end
            host.request("beginProfileRead",{},"()Z",received,function() received(nil) end)
        end
        if not active() or popup or busy() then return end
        if panel.composeStale==snapshot then reconcile(); return end
        if not stack.ready or type(stack.required) ~= "number" or stack.required <= 0
            or type(snapshot.configRevision) ~= "string" then
            notify("Ghép mảnh", "Chưa xác minh định mức ghép hoặc sức chứa túi.")
            return
        end
        local sets=stack.sets
        if type(sets)~="string" or not sets:match("^%d+$") then
            notify("Ghép mảnh","Chưa có số lượng ghép từ máy chủ.")
            return
        end
        local maximum = math.min(tonumber(sets),controller("BagFragmentCompose").USEMAX)
        if maximum < 1 then notify("Ghép mảnh", "Chưa đủ mảnh."); return end
        if stack.kind~="item" and type(stack.freeSlots)~="number" then
            notify("Ghép mảnh","Chưa xác minh số ô trống.")
            return
        end
        if stack.freeSlots==0 then notify("Ghép mảnh","Túi đã đầy."); return end
        local function apply(count)
            if not active() or busy() then return end
            if panel.composeStale==snapshot then reconcile(); return end
            if type(stack.freeSlots)=="number" and count>stack.freeSlots then
                notify("Ghép mảnh","Túi chỉ còn "..stack.freeSlots.." ô trống.")
                return
            end
            local ticket={}
            panel.composePending=ticket
            local function received(status)
                if not finish(ticket) then return end
                if status=="ok" then
                    panel.composeStale=snapshot
                    if sync() then refresh() else reconcile() end
                    return
                end
                local errors={bag_full="Túi đã đầy.",insufficient_fragments="Chưa đủ mảnh.",
                    stale_profile="Hồ sơ đã thay đổi.",catalog_changed="Cấu hình đã thay đổi."}
                notify("Ghép mảnh",errors[status] or "Máy chủ chưa xác nhận giao dịch.")
                if status=="stale_profile" or not errors[status] then reconcile()
                elseif status~="bag_full" then
                    panel.composeStale=snapshot
                    refresh()
                end
            end
            host.request("beginCompose", {stack.templateId, count, snapshot.revision, snapshot.configRevision},
                "(IILjava/lang/String;Ljava/lang/String;)Z",received,function() received(nil) end)
        end
        if maximum == 1 then apply(1); return end
        local dialog = layout("UI_Bag_hecheng")
        local navigator = {page = 1}
        local module = controller("BagFragmentCompose")
        function navigator:getCurrentPage() return self.page end
        function navigator:setCurrentPage(n)
            self.page = math.max(1, math.min(n, maximum, module.USEMAX))
            dialog:getUIByName("Label_num"):setText(tostring(self.page))
        end
        local state = setmetatable({_callBack = apply, close = function()
            if popup==dialog then dismiss() end
        end, _pageNavigator = navigator}, {__index = module})
        dialog:getUIByName("Label_name"):setText(target.name or ("#" .. stack.targetId))
        dialog:getUIByName("Label_ownNum"):setText(sets)
        icon(dialog:getUIByName("Image_icon"), target.head_pic or target.small_pic)
        navigator:setCurrentPage(1)
        local events = state:createTabEvent()
        local confirm=events.Button_use
        events.Button_use=function(...)
            if popup==dialog and current(panel) then confirm(...) end
        end
        events.Button_reduce = function() navigator:setCurrentPage(navigator.page-1) end
        events.Button_add = function() navigator:setCurrentPage(navigator.page+1) end
        dialog:addEvent(events)
        dialog:addTouchBeginSoundMap(state:createTabSound())
        dialog.root:setTouchEnabled(true)
        dialog.root:addTouchEventListener(function(_,event) if event == TOUCH_EVENT_ENDED then state:close() end end)
        popup = dialog
        panel.root:addChild(dialog.root,20)
    end

    local function grid(list, rows, height, render)
        list:removeAllItems()
        list:setItemsMargin(5)
        local row
        for i, value in ipairs(rows) do
            local column = (i-1) % 2
            if column == 0 then
                row = Layout:create()
                row:setSize(CCSizeMake(928,height))
                list:pushBackCustomItem(row)
            end
            local cell = render(value)
            cell.root:setAnchorPoint(ccp(0,0))
            cell.root:setPosition(ccp(column*468,0))
            row:addChild(cell.root)
        end
        list:jumpToTop()
    end

    -- BaseBagProxy.sortSoulFragmentBagData only reads these HeroFragment
    -- methods. Neither partner slots nor union requirements are in OwnedAssets.
    local soulOrder={}
    function soulOrder:isComposeHero() return self.enough end
    function soulOrder:getFormationPos() return self.deployed end
    function soulOrder:getPartnerPos() return nil end
    function soulOrder:getJiBan() return nil end

    local function fragments(panel, list, kind, snapshot, refresh)
        local hero = kind == "hero"
        local values,point = {},false
        local ticket=panel.soulRead
        for _, stack in ipairs(snapshot.fragments) do
            if stack.kind == kind then
                local source=lookup("item",hero and "item_soul" or "item_fragment",stack.templateId)
                local target=lookup(hero and "hero" or "item",hero and "hero" or "item_arm",stack.targetId)
                local count=type(stack.required)=="number" and stack.required>0 and stack.required or nil
                local localCount=tonumber((hero and target or source).frag_count)
                local localTarget=tonumber(hero and source.composit_hero_id or source.composit_id)
                local matched=localTarget==stack.targetId and localCount and localCount>0
                local verified=matched and count==localCount
                if not count and matched then count=localCount end
                local entry={stack=stack,source=source,target=target,count=count,verified=verified}
                if hero then
                    -- Only a matched recipe may mark a stack as composable.
                    -- A full roster blocks the action, not BagData.checkSoulPoint.
                    if not matched or count~=localCount then entry.count=nil end
                    entry.enough=entry.count~=nil and tonumber(stack.quantity)>=entry.count
                    entry.deployed=localTarget==stack.targetId and stack.onFormation==true
                    entry.templateId=stack.templateId
                    entry.dbItem={quality=tonumber(source.quality) or 0}
                    -- The original comparator only compares num. Equal-width
                    -- decimal keys keep the Int64 ordering exact in LuaJIT.
                    local digits=tostring(stack.quantity)
                    entry.num=string.rep("0",math.max(0,19-#digits))..digits
                    setmetatable(entry,{__index=soulOrder})
                    point=point or entry.enough
                end
                values[#values+1]=entry
            end
        end
        if hero and #values>1 then
            local proxy=require("scripts/controller")({["core.BaseProxy"]={}},{g={}})("BaseBagProxy")
            proxy:sortSoulFragmentBagData(values)
        end
        if type(snapshot.configRevision) ~= "string" then notify("Túi", "Máy chủ chưa nạp danh mục mảnh.") end
        grid(list, values, hero and 133 or 135, function(entry)
            local stack,source,target=entry.stack,entry.source,entry.target
            local view = layout(hero and "UI_Bag_heroFragmentCell" or "UI_Bag_ArmFragmentCell")
            local function field(key) return view:getUIByName(key) end
            field("Label_name"):setText(source.name or ("#" .. stack.templateId))
            icon(field(hero and "Image_icon" or "Image_item"),source.small_pic or target.head_pic or target.small_pic)
            local count,verified=entry.count,entry.verified
            local qty = tonumber(stack.quantity)
            if hero then
                local status=field("Image_inTeam")
                status:setVisible(entry.deployed)
                if entry.deployed then status:loadTexture("gameImage/heroBag/yishangzhen.png") end
                local colours=controller("QualityColourConst")
                local quality=entry.dbItem.quality
                if colours.colourTable[quality] then field("Label_name"):setColor(ccc3(colours.getColourByQualityId(quality))) end
                g.util.addLabelStroke(field("Label_name"),ccc3(0,0,0))
                field("Label_numEnough"):setColor(ccc3(0xff,0xff,0xff))
                field("Label_num"):setColor(ccc3(0xbf,0xa2,0x75))
                field("Button_use"):enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
                if field("Button_use").setTitleOffsetY then field("Button_use"):setTitleOffsetY(1) end
            end
            local button = field(hero and "Button_use" or "Button_show")
            local cell = controller(hero and "BagSoulFragmentCell" or "BagFragmentCell")
            local state = setmetatable({
                bt_use=button, bt_show=button,
                lb_num=field(hero and "Label_numEnough" or "Label_num"),
                lb_notenough=field(hero and "Label_notEnough" or "Label_tips"),
                _data={num=qty,frag_count=count,dbItem={frag_count=count}},
            },{__index=cell})
            function state:addArmature()
                local ok = pcall(function()
                    host.armature(controller("BaseBagPanel").COMPOSEBUTTON)
                    cell.addArmature(self)
                end)
                if not ok then host.log("Bag composition effect unavailable") end
            end
            if count then
                state:composeStatus()
                -- Keep the exact server quantity even beyond Lua's integer precision.
                state.lb_num:setText(stack.quantity .. "/" .. count)
            else
                state.lb_num:setText(stack.quantity)
                state.lb_notenough:setVisible(false)
                button:setTitleText("Chưa hỗ trợ")
            end
            local function select()
                if not current(panel) or popup then return end
                if hero and (panel.soulRead~=ticket or not list:isVisible() or panel.dismissSale
                    or (panel.sweepActive and panel.sweepActive())) then return end
                if count and qty < count then showSource(panel,kind,stack); return end
                if not verified then notify("Ghép mảnh","Chưa xác minh định mức ghép với máy chủ."); return end
                compose(panel,snapshot,stack,target,refresh)
            end
            state.compose, state.go = select, select
            local events = state:createEvent()
            -- Route multi-compose through the local navigator, never the legacy network proxy.
            if not count or qty >= 2 * count then events[hero and "Button_use" or "Button_show"] = select end
            if count and qty>=count and not verified then button:setTitleText("Chưa hỗ trợ") end
            view:addEvent(events)
            view:addTouchBeginSoundMap(cell.createTabSound())
            return view
        end)
        return #values,point
    end

    local function souls(panel, list, reload, empty, updatePoint)
        local ticket={}
        panel.soulRead=ticket
        read(function(snapshot)
            if panel.soulRead~=ticket or not current(panel) or not list:isVisible() then return end
            local size,point=fragments(panel,list,"hero",snapshot,reload)
            if type(snapshot.configRevision)~="string" then return end
            if updatePoint then updatePoint(point) end
            if size==0 then empty() end
        end)
    end

    local equipment
    equipment = function(reopenFragments)
        read(function(snapshot)
            host.loading.switch(function()
                local panel = open("UI_Bag_ArmPanel")
                local function field(name) return panel:getUIByName(name) end
                local list, parts = field("ListView_show"), field("ListView_show1")
                local module = controller("BagArmPanel")
                local state = setmetatable({btnEquipment=field("Button_arm"), btnFragment=field("Button_armFragment"),
                    close=close, refinery=unavailable, openGrid=function() expand(panel,"equipment",equipment) end,
                    onButtonCompose=unavailable}, {__index=module})
                function state:updateGridStatus()
                    local inBag = 0
                    for _, entry in ipairs(snapshot.equipment) do
                        if type(entry.heroId) ~= "string" then inBag = inBag + 1 end
                    end
                    field("Label_limitNum1"):setText(tostring(inBag))
                    field("Label_limitNum2"):setText(type(snapshot.equipmentCapacity)=="number"
                        and ("/" .. snapshot.equipmentCapacity) or "")
                end
                function state:onBtnCallback()
                    local arm = self.tabButtons.currentBtn == self.btnEquipment
                    list:setVisible(arm)
                    parts:setVisible(not arm)
                    field("Panel_openGrid"):setVisible(arm)
                    field("Button_refinery"):setVisible(arm)
                    field("Button_addLimit"):setVisible(arm)
                    field("Button_sell"):setVisible(not arm)
                    local gate = data.fields(((config.arm_compose_multi_openLv or ""):gsub(",", "|")), "|")
                    local level, vip = tonumber(gate[1]), tonumber(gate[2])
                    local unlocked = (level and profile.level >= level) or (vip and profile.vip and profile.vip >= vip)
                    field("Button_compose"):setVisible(not arm and unlocked == true)
                end
                local actions = state:createTabEvent()
                actions.Button_joss = unavailable
                panel:addEvent(actions)
                panel:addTouchBeginSoundMap(state:createTabSound())
                state:initBtnInfo()
                if reopenFragments == true then state.tabButtons:setDefaultSelect(state.btnFragment) end
                state:onBtnCallback()
                grid(list,snapshot.equipment,135,function(entry)
                    local record = lookup("item","item_arm",entry.templateId)
                    local cell = layout("UI_Bag_ArmCell")
                    cell:getUIByName("Label_name"):setText(record.name or ("#" .. entry.templateId))
                    cell:getUIByName("Label_level"):setText(type(entry.level)=="number" and ("LV." .. entry.level) or "")
                    cell:getUIByName("Label_tips"):setVisible(type(entry.heroId)=="string")
                    local refinement=cell:getUIByName("Label_breakLevel")
                    local lv=tonumber(entry.refinementLevel) or 0
                    refinement:setVisible(lv>0)
                    if lv>0 then refinement:setText(string.format(lang("bag_advance"),lv)) end
                    cell:getUIByName("Panel_attribute"):setVisible(false)
                    local image=cell:getUIByName("Image_icon")
                    if not require("scripts/content_assets").load(image,record.resourceKey,"equipment") then
                        icon(image,record.small_pic)
                    end
                    cell:addEvent({Panel_87=function()
                        if popup or not current(panel) then return end
                        local info=layout("UI_armAndTreasure_main")
                        popup=info
                        require("scripts/equipment_detail").bind(host,layout,info,entry,record,snapshot,profile,{
                            active=function() return current(panel) and popup==info end,
                            dismiss=dismiss,unavailable=unavailable,
                            message=function(text) notify("Trang bị",text) end,
                            refresh=function()
                                if not sync() then failure(); return end
                                equipment(false)
                            end})
                        panel.root:addChild(info.root,10)
                    end})
                    return cell
                end)
                fragments(panel,parts,"equipment",snapshot,function() equipment(true) end)
            end, function() close(); failure() end)
        end)
    end

    local function normal(panel, entry, refresh, revision)
        if not current(panel) or popup then return end
        local required=tonumber(entry.dbItem.composite_number)
        if required and tonumber(entry.quantity)<required then showSource(panel,"item",entry); return end
        if entry.lotId then unavailable(); return end
        read(function(snapshot)
            if not current(panel) or popup then return end
            if not revision or revision~=snapshot.revision then
                notify("Ghép mảnh","Túi đã thay đổi. Đang tải lại.")
                refresh()
                return
            end
            for _, stack in ipairs(snapshot.fragments) do
                if stack.kind == "item" and stack.templateId == entry.templateId then
                    local target = stack.targetId
                    if target~=tonumber(entry.dbItem.composite_after) or required~=stack.required or stack.quantity~=entry.quantity then
                        notify("Ghép mảnh","Công thức hoặc số lượng mảnh chưa khớp với máy chủ.")
                        return
                    end
                    local tableName = target <= 20000 and "item_normal" or target <= 30000 and "item_direct"
                        or target <= 40000 and "item_randgift" or "item_godarm_gem"
                    compose(panel,snapshot,stack,lookup(tableName == "item_normal" and tableName or "item",tableName,target),refresh)
                    return
                end
            end
            notify("Ghép mảnh", "Chưa xác minh công thức vật phẩm này.")
        end)
    end
    return {souls=souls, equipment=equipment, normal=normal, dismiss=dismiss, expand=expand}
end
