local data = require("scripts/client_data")
local tabMethods = require("scripts/ui/TabButtonList")
local tabs = {"Button_avatarbox_vip", "Button_avatarbox_topking", "Button_avatarbox_topking_0"}
local none = {id = 0, avatar_box_name = "Không dùng khung", avatar_box_des = "Hiển thị ảnh đại diện mặc định."}
local columns, columnWidth, cellHeight, rowGap = 4, 160, 140, -5

local function frameRow(id)
    if not id or id == 0 then return none end
    local ok, frame = pcall(data.row, "avatar_box", "avatar_box", id)
    if not ok then return none end
    frame.id = id
    return frame
end

local function drawPortrait(parent, avatarPath, quality, size)
    quality = tonumber(quality)
    local margin = 0
    if quality and quality >= 1 and quality <= 6 then
        local border = CCSprite:create("gameImage/frame/frame_" .. quality .. ".png")
        if border then
            border:setScale(size / border:getContentSize().width)
            parent:addNode(border)
            margin = 8
        end
    end
    local face = assert(CCSprite:create(avatarPath), avatarPath)
    face:setScale((size - margin) / math.max(1, face:getContentSize().width))
    parent:addNode(face, 1)
end

local function draw(host, parent, frame, x, y, size)
    local name = frame.avatar_box_source
    if not name or not name:match("^[A-Za-z0-9_-]+$") then return end
    local kind = tonumber(frame.avatar_box_type)
    local fileUtils = CCFileUtils:sharedFileUtils()
    if kind == 0 then
        local path = "jsonUI/publicSource/avatar_box/" .. name .. ".png"
        if fileUtils:fullPathForFilename(path) == path then return end
        local image = CCSprite:create(path)
        if not image then return end
        image:setPosition(ccp(x, y))
        image:setScale(size / 120)
        parent:addNode(image, 2)
        return image
    end
    local texture = "ArmatureRes/common/" .. name .. ".pvr.ccz"
    if kind == 1 and fileUtils:fullPathForFilename(texture) ~= texture then
        host.armature("common/" .. name)
        local effect = CCArmature:create(name)
        if not effect then return end
        effect:setPosition(ccp(x, y))
        effect:setScale(size / 120)
        parent:addNode(effect, 2)
        effect:getAnimation():playWithIndex(0)
        return effect
    end
end

local function available(frame, profile, server)
    if frame.id == 0 then return true end
    if server then
        for _, id in ipairs(profile.owned_frames or {}) do
            if id == frame.id then return true end
        end
        return false
    end
    local vip = tonumber((frame.avatar_box_limit or ""):match("^%d+"))
    return tonumber(frame.avatar_box_class) == 1 and vip ~= nil and (profile.vip or 0) >= vip
end

local function bind(host, layout, panel, profile, serverId, avatarPath, quality, notify, onSave, read, isOpen)
    local list = panel:getUIByName("ListView_avatar_box")
    local image = panel:getUIByName("Image_gamer_head")
    local artwork = panel:getUIByName("Image_gamer_avatarBox")
    artwork:setVisible(false)
    drawPortrait(image, avatarPath, quality, 100)
    panel:getUIByName("Label_gamer_name"):setText(profile.uname)
    g.util.addLabelStroke(panel:getUIByName("Label_title"), ccc3(79, 32, 0))
    for _, key in ipairs({"Button_use", "Button_get"}) do
        panel:getUIByName(key):enableTitleStroke(ccc3(130, 36, 15), 1, true)
    end
    local preview, selected, category, cells
    local tab = setmetatable({_playTouchBeginSound = function() host.playEffect(2) end}, {__index = tabMethods})
    tab:setButtonTitleColorAndStroke(ccc3(191, 162, 117), ccc3(38, 23, 23),
        ccc3(255, 255, 255), ccc3(92, 51, 32))
    local groups = {{}, {}, {}}
    for _, id in ipairs(data.ids("avatar_box", "avatar_box")) do
        local frame = frameRow(id)
        local group = groups[tonumber(frame.avatar_box_class)]
        if group then group[#group + 1] = frame end
    end

    local function select(frame)
        selected = frame
        if preview then preview:removeFromParentAndCleanup(true) end
        preview = draw(host, image, frame, 0, 0, 100)
        panel:getUIByName("Label_avatarbox_name"):setText(frame.avatar_box_name)
        panel:getUIByName("Label_avatarbox_des"):setText(frame.avatar_box_des)
        local usable = available(frame, profile, host.serverProfile)
        panel:getUIByName("Button_use"):setVisible(usable and frame.id ~= profile.head_frame)
        panel:getUIByName("Button_get"):setVisible(not usable)
        for _, cell in ipairs(cells) do
            cell.panel:getUIByName("Image_avatarBox_choose"):setVisible(cell.frame.id == frame.id)
            cell.panel:getUIByName("Label_inuse"):setVisible(cell.frame.id == profile.head_frame)
        end
    end

    local function showTab(index)
        category = index
        cells = {}
        list:removeAllItems()
        list:setItemsMargin(rowGap)
        panel:getUIByName("Label_des"):setVisible(index == 2)
        local initial = none
        local row
        local function add(frame)
            local column = #cells % columns
            if column == 0 then
                row = Layout:create()
                row:setSize(CCSizeMake(columns * columnWidth, cellHeight))
                list:pushBackCustomItem(row)
            end
            local cell = layout("UI_head_avatarBox_item")
            local icon = cell:getUIByName("Image_avatarBox")
            icon:setVisible(false)
            local name = frame.avatar_box_source
            if tonumber(frame.avatar_box_type) == 0 and name and name:match("^[A-Za-z0-9_-]+$") then
                local path = "jsonUI/publicSource/avatar_box/" .. name .. ".png"
                if CCFileUtils:sharedFileUtils():fullPathForFilename(path) ~= path then
                    icon:loadTexture(path)
                    icon:setScale(100 / 120)
                    icon:setVisible(true)
                end
            elseif tonumber(frame.avatar_box_type) == 1 then
                draw(host, cell:getUIByName("Image_avatarBox_bg"), frame, 0, 0, 100)
            end
            cell:getUIByName("Image_lock"):setVisible(not available(frame, profile, host.serverProfile))
            cell:getUIByName("Label_nothing"):setVisible(frame.id == 0 and profile.head_frame ~= 0)
            cell:getUIByName("Image_avatarBox_choose"):setZOrder(1)
            cell:addEvent({Image_avatarBox_bg = function() select(frame) end})
            cell:getUIByName("Image_avatarBox_bg"):setTouchEnabled(true)
            cell.root:setPosition(ccp(column * columnWidth, 0))
            row:addChild(cell.root)
            cells[#cells + 1] = {panel = cell, frame = frame}
            if frame.id == profile.head_frame then initial = frame end
        end
        add(none)
        for _, frame in ipairs(groups[index]) do add(frame) end
        local current = panel:getUIByName(tabs[index])
        tab:setDefaultSelect(current)
        current:setTouchEnabled(true)
        select(initial)
        list:jumpToTop()
    end
    local controller = require("scripts/controller")()("ChangeHeadFramePanel")
    local function failed()
        notify("Khung avatar", "Chưa xác nhận được khung trên máy chủ.")
    end
    local function save(_, id, done)
        if not available(selected, profile, host.serverProfile) or id ~= selected.id then return end
        if not host.serverProfile then
            if host.bridge("setHeadFrame", {serverId, id}, "(II)Ljava/lang/String;") ~= "ok" then failed(); return end
            profile.head_frame = id
            done()
            return
        end
        local function accept(status)
            if status ~= "ok" then failed(); return end
            local ok, fresh = pcall(read)
            if not ok or fresh.status ~= "ok" or fresh.uid ~= profile.uid or type(fresh.owned_frames) ~= "table" then
                failed()
                return
            end
            for key, value in pairs(fresh) do profile[key] = value end
            if isOpen() then done() else onSave() end
        end
        host.request("beginSetHeadFrame", {id}, "(I)Z", function(status)
            if status == "stale_profile" or status == "frame_unavailable" then
                notify("Khung avatar", "Hồ sơ thay đổi hoặc khung chưa mở. Đang tải lại.")
                host.request("beginProfileRead", {}, "()Z", accept, failed)
            else accept(status) end
        end, failed)
    end
    local state = setmetatable({
        proxy = {getNowFrameId = function() return selected.id end, setUserHeadFrameId = save},
        toGetTouchEvent = function()
            notify("Khung avatar", selected.avatar_box_des .. "\nChưa hỗ trợ nhận khung từ máy chủ.")
        end,
        refreshInfo = onSave,
        refreshList = function(self)
            showTab(category)
            self.headFrameInfoList = {}
            for i, cell in ipairs(cells) do self.headFrameInfoList[i] = cell.frame end
        end,
        listViewAdapter = {selectedIndex = function(_, i) select(cells[i].frame) end},
    }, {__index = controller})
    local handlers = state:createTabEvent()
    panel:addTouchBeginSoundMap(state:createTabSound())
    local tabButtons = {}
    for index, name in ipairs(tabs) do
        local button = panel:getUIByName(name)
        button:setTitleFontSize(24)
        tabButtons[button] = function()
            if index ~= category then showTab(index) else button:setTouchEnabled(true) end
        end
    end
    tab:setButtons(tabButtons)
    panel:addEvent(handlers)
    local equipped = frameRow(profile.head_frame)
    showTab(tonumber(equipped.avatar_box_class) or 1)
end

return {bind = bind, draw = draw, portrait = drawPortrait, row = frameRow, available = available}
