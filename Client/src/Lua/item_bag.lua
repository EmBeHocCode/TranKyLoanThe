local data = require("scripts/client_data")
local controllers = require("scripts/controller")
local tabMethods = require("scripts/ui/TabButtonList")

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
    if record.use_icon_text == "" then record.use_icon_text = nil end
    record.function_des = record.function_des or ""
    return {templateId = stack.templateId, dbItem = record, quantity = stack.quantity,
        tempItemType = routes[stack.table], text = {}}
end

local function icon(widget, record)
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

local function render(host, open, layout, close, notify, unsupported, config, snapshot, assets, refresh)
    local current = setmetatable({
        mainData = {bagData = snapshot},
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
    local items, missing = {}, 0
    for _, stack in ipairs(snapshot.items) do
        local ok, row = pcall(item, stack, types, colours)
        if ok then items[#items + 1] = row else missing = missing + 1 end
    end
    local panel = open("UI_Bag_ItemPanel")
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
        _curBagType = 1, _curQualityIds = {0}, close = close, refinery = unsupported,
        onOneClickOpenBox = unsupported, _qualityAdapter = {getShowAllCell = function() return cells end},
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
                field("Label_num"):setText(entry.quantity .. (needed and ("/" .. needed) or ""))
                field("Label_tips"):setVisible(false)
                view:addEvent(part.createEvent({btCallBack = function()
                    if assets then assets.normal(panel, entry, refresh) else unsupported() end
                end}))
                view:addTouchBeginSoundMap(part.createTabSound())
            else
                local adapter = {lb_name = name, lb_info = field("Label_describe"), bt = field("Button_use"),
                    lb_time = field("Label_time"), lb_time_num = field("Label_time_num"), selected = unsupported,
                    addItemIcon = function() name:setText(record.name .. " ×" .. entry.quantity) end}
                cell.setData(adapter, entry, index)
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

return function(host, open, layout, close, notify, unsupported, config, assets)
    local function failed() notify("Túi", "Chưa thể đọc túi vật phẩm từ máy chủ.") end
    local function refresh()
        host.request("beginBagRead", {}, "()Z", function(status)
            if status == "route_unavailable" then unsupported(); return end
            if status ~= "ok" then failed(); return end
            local raw = host.bridge("itemBag", {}, "()Ljava/lang/String;")
            local ok, snapshot = pcall((cjson or require("cjson")).decode, raw)
            if not ok or type(snapshot) ~= "table" or type(snapshot.items) ~= "table" then failed(); return end
            host.loading.switch(function()
                render(host, open, layout, close, notify, unsupported, config, snapshot, assets, refresh)
            end, function() close(); failed() end)
        end, failed)
    end
    return refresh
end
