-- Developer-only Cocos layout browser. It does not run scene controllers.
local entries = require("scripts/ui_preview_index")
local fileUtils = CCFileUtils:sharedFileUtils()
fileUtils:addSearchPath("res")
fileUtils:addSearchPath("res/jsonUI")

local director = CCDirector:sharedDirector()
director:getOpenGLView():setDesignResolutionSize(1136, 640, kResolutionShowAll)
local scene = CCScene:create()
local font = "FZDHTJW--GB1-0.ttf"
local artLayer
local controls
local page = 1
local perPage = 15
local visibleEntries = entries
local status = CCLabelTTF:create("", font, 18)
status:setPosition(ccp(568, 26))
scene:addChild(status, 3)

local function label(text, x, y, size)
    local node = CCLabelTTF:create(text, font, size)
    node:setPosition(ccp(x, y))
    scene:addChild(node, 3)
    return node
end

local function button(menu, text, x, y, action)
    local title = CCLabelTTF:create(text, font, 20)
    local item = CCMenuItemLabel:create(title)
    item:setPosition(ccp(x, y))
    item:registerScriptTapHandler(action)
    menu:addChild(item)
end

local function newMenu()
    if controls then controls:removeFromParentAndCleanup(true) end
    controls = CCMenu:create()
    controls:setPosition(ccp(0, 0))
    scene:addChild(controls, 4)
    return controls
end

local list
local function show(entry)
    if not entry[2] then
        status:setString("Chưa đủ phụ thuộc (" .. entry[3] .. ") · " .. entry[1])
        return
    end
    local layout = entry[1]:gsub("%.pb$", ".json")
    local ok, widget = pcall(function()
        return GUIReader:shareReader():widgetFromJsonFile(layout)
    end)
    if not ok or not widget then
        status:setString("Cocos chưa mở được · " .. entry[1])
        return
    end

    artLayer = TouchGroup:create()
    widget:setAnchorPoint(ccp(0, 0))
    widget:setScale(0.84)
    widget:setPosition(ccp(91, 49))
    artLayer:addWidget(widget)
    artLayer:setTouchEnabled(false)
    scene:addChild(artLayer, 1)
    local menu = newMenu()
    button(menu, "Danh sách", 98, 606, function()
        artLayer:removeFromParentAndCleanup(true)
        artLayer = nil
        list()
    end)
    status:setString("UI preview · " .. entry[1])
end

local search = CCEditBox:create(CCSizeMake(480, 34),
    CCScale9Sprite:create("jsonUI/publicSource/bg/public_bg_inputBg.png"))
search:setPosition(ccp(568, 586))
search:setFont(font, 18)
search:setPlaceHolder("Tên layout hoặc thư mục")
search:setMaxLength(96)
scene:addChild(search, 3)

list = function()
    search:setVisible(true)
    local pages = math.max(1, math.ceil(#visibleEntries / perPage))
    local menu = newMenu()
    status:setString(string.format("Trang %d/%d · %d layout · ? = thiếu phụ thuộc", page, pages, #visibleEntries))
    button(menu, "<", 50, 26, function() if page > 1 then page = page - 1; list() end end)
    button(menu, ">", 1086, 26, function() if page < pages then page = page + 1; list() end end)
    button(menu, "Tìm", 845, 586, function()
        local value = search:getText():lower()
        visibleEntries = {}
        for _, entry in ipairs(entries) do
            if value == "" or entry[1]:lower():find(value, 1, true) then
                visibleEntries[#visibleEntries + 1] = entry
            end
        end
        page = 1
        list()
    end)
    for i = 1, perPage do
        local entry = visibleEntries[(page - 1) * perPage + i]
        if entry then
            local name = entry[1]:gsub("^jsonUI/", ""):gsub("%.pb$", "")
            button(menu, (entry[2] and "" or "? ") .. name, 568, 546 - (i-1)*33, function()
                if entry[2] then search:setVisible(false) end
                show(entry)
                if not artLayer then search:setVisible(true) end
            end)
        end
    end
end

for _, atlas in ipairs(require("scripts/ui_preview_atlases")) do
    CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile(atlas)
end
label("Xem giao diện 1.4.4199", 568, 622, 23)
list()
if director:getRunningScene() then director:replaceScene(scene) else director:runWithScene(scene) end
