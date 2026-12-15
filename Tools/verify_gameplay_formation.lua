-- Synthetic server fixtures and mock widgets validate routing, not Cocos rendering.
local function widget()
    local node = {children = {}}
    function node:addChild(child) self.children[#self.children + 1] = child end
    function node:pushBackCustomItem(child) self:addChild(child) end
    function node:setText(value) self.text = value end
    function node:setTitleText(value) self.text = value end
    function node:setVisible(value) self.visible = value end
    function node:setTouchEnabled(value) self.touch = value end
    function node:loadTexture(value) self.portrait = value end
    function node:removeFromParentAndCleanup() self.removed = true end
    function node:getSize() return {width = 100, height = 100} end
    function node:setPosition() end
    function node:setAnchorPoint() end
    function node:setSize() end
    return node
end

Layout = {create = widget}
ccp = function(x, y) return {x = x, y = y} end
CCSizeMake = function(w, h) return {width = w, height = h} end
CCSpriteFrameCache = {sharedSpriteFrameCache = function()
    return {addSpriteFramesWithFile = function(_, path) assert(path:find("heroFormation.plist", 1, true)) end}
end}
cjson = {decode = function(value) return value end}
package.preload["scripts/client_data"] = function()
    return {row = function(_, _, id) return {name = "Fixture " .. id, init_quality = id} end}
end

local opened, notices, requests = {}, {}, {}
local function layout(name)
    assert(layouts[name], name)
    local panel = {root = widget(), widgets = {}}
    function panel:getUIByName(key)
        assert(layouts[name][key], name .. "/" .. key)
        self.widgets[key] = self.widgets[key] or widget()
        return self.widgets[key]
    end
    function panel:addEvent(callbacks)
        for key in pairs(callbacks) do self:getUIByName(key) end
        self.events = callbacks
    end
    opened[name] = panel
    return panel
end

local empty = newproxy(false)
local function slots(thirdLocked, firstHero, secondHero, thirdHero, canReplace)
    local result = {revision = "42", slots = {}, canReplace = canReplace}
    local ids = {firstHero, secondHero, thirdHero}
    for index, level in ipairs({1, 1, 2, 16, 24, 28}) do
        result.slots[index] = {slot = index, requiredLevel = level, heroId = ids[index] or empty,
            unlocked = index < 3 or (index == 3 and not thirdLocked)}
    end
    return result
end

local payload = {
    roster = {heroes = {
        {id = "1", templateId = 1, level = 10, isMain = true, prototypeId = 1},
        {id = "9007199254740993", templateId = 795, level = 6, isMain = false, prototypeId = 795},
        {id = "9007199254740995", templateId = 800, level = 3, isMain = false, prototypeId = 800},
    }},
    formationBoard = slots(true),
}
local failure, unavailable = nil, false
local host = {
    findWidget = function() return nil end,
    bridge = function(name) return payload[name] end,
    request = function(method, arguments, signature, done)
        requests[#requests + 1] = {method, arguments, signature}
        if method == "beginFormationRead" then done("ok") else done(failure or "ok") end
    end,
}
local controls
controls = require("scripts/formation_controls")(host,
    function(name) controls.reset(); return layout(name) end,
    layout, function() controls.reset() end, {uname = "Local"}, "avatar.png",
    function(_, message) notices[#notices + 1] = message end, function() end,
    function() unavailable = true end)

local function slot(index)
    opened.UI_heroFormation_mainItem.events["Image_slot" .. index]()
end

controls.open()
assert(requests[1][1] == "beginFormationRead")
slot(3)
assert(notices[#notices]:find("cấp 2", 1, true))
slot(7)
assert(unavailable)
slot(1)
assert(requests[2][1] == "beginSetFormation" and requests[2][2][2] == "42")

local first, second = "9007199254740993", "9007199254740995"
controls.open(2)
local chooser = opened.UI_heroFormation_choose
assert(chooser:getUIByName("ListView_14").children[2])
opened.UI_heroFormation_chooseItem.events.Button_in()
assert(requests[#requests - 1][1] == "beginPlaceHero")
assert(requests[#requests - 1][2][2] == first and requests[#requests - 1][2][4] == "")
assert(chooser.root.removed)

payload.formationBoard = slots(false, "1", first, second)
controls.open(2)
failure = "stale_profile"
opened.UI_heroFormation_chooseItem.events.Button_in()
local swap = requests[#requests - 1]
assert(swap[1] == "beginSwapHeroes" and swap[2][1] == 2 and swap[2][2] == 3)
assert(swap[2][3] == first and swap[2][4] == second and swap[2][5] == "42")
assert(requests[#requests][1] == "beginFormationRead")
assert(notices[#notices]:find("tải lại", 1, true))

payload.formationBoard = slots(false, "1", first, nil, true)
controls.open(2)
failure = "formation_duplicate_prototype"
opened.UI_heroFormation_chooseItem.events.Button_in()
assert(requests[#requests][1] == "beginPlaceHero" and requests[#requests][2][4] == first)
assert(notices[#notices]:find("cùng loại tướng", 1, true))
assert(controls.dismiss() and not controls.dismiss())

controls.open(2)
payload.formationBoard = slots(false, "1", first, nil, false)
controls.open(2)
assert(#opened.UI_heroFormation_choose:getUIByName("ListView_14").children == 1)
assert(controls.dismiss())

payload.formationBoard = slots(false, "1", "99")
controls.open()
assert(notices[#notices]:find("Không đọc được", 1, true))
