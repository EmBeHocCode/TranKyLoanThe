local data = require("scripts/client_data")

local function anchoredNpc(actor, isScale)
    -- EffectSprite:createMotionArmature treats every populated is_scale value
    -- as truthy, including a numeric zero returned by BaseDBReader_client.
    local factor = 640 / 720
    if isScale ~= nil and isScale ~= "" then factor = factor / 1.38 end
    actor:setScale(factor)
    local size = actor:getContentSize()
    local anchor = actor:getAnchorPoint()
    local width, height = size.width * factor, size.height * factor
    local npc = CCLayer:create()
    npc:ignoreAnchorPointForPosition(false)
    npc:setContentSize(CCSizeMake(width, height))
    npc:setAnchorPoint(anchor)
    actor:setPosition(ccp(width * anchor.x, height * anchor.y))
    npc:addChild(actor, 1)
    actor:getAnimation():play("STAND")
    return npc
end

local function bind(host, layer, character, config, actor, hero, currentControls, notify)
    local stroke = function(label, color)
        local renderer = tolua.cast(label:getVirtualRenderer(), "CCLabelTTF")
        if renderer then renderer:enableStroke(color, 1, true) end
    end
    g.resPathConst.PublicSource = "jsonUI/publicSource/"
    g.resPathConst.UiSource = "jsonUI/uiSource/"
    g.util = g.util or {}
    g.util.addLabelStroke = stroke
    package.preload["ui.UIEffectUtil"] = function() return require("scripts/ui/UIEffectUtil") end
    local original = require("scripts/game/modules/main/town/MainTownNpcItem")
    local unlockLevels = {}
    for _, encoded in ipairs(data.fields(config.battle_number_limit, ",")) do
        local values = data.fields(encoded, "|")
        if tonumber(values[2]) then unlockLevels[tonumber(values[2])] = tonumber(values[1]) end
    end

    local positions = data.fields(config.main_hero_location, ",")
    local nameLabel
    local function slot(index)
        local values = data.fields(positions[index], "|")
        local visual = Layout:create()
        visual:setPosition(ccp(tonumber(values[1]), tonumber(values[2])))
        visual:setScale(tonumber(values[3]))
        local hitArea = Layout:create()
        hitArea:setSize(CCSizeMake(150, 200))
        hitArea:setAnchorPoint(ccp(0.5, 0))
        hitArea:setTouchEnabled(true)
        visual:addChild(hitArea)
        layer:addWidget(visual)
        return visual, hitArea
    end

    for index = #positions, 1, -1 do
        local visual, hitArea = slot(index)
        local openLevel = unlockLevels[index]
        if index == 1 then
            visual:addNode(anchoredNpc(actor, hero.is_scale), -4)
            local namePlate = host.loadLayout("UI_main_name2")
            local label = namePlate:getUIByName("Label_name")
            nameLabel = label
            label:setText(character.uname)
            stroke(label, ccc3(0, 0, 0))
            namePlate.root:setPosition(ccp(0, 150))
            namePlate.root:setAnchorPoint(ccp(0.5, 0))
            visual:addChild(namePlate.root, 4)
        elseif openLevel then
            local item = setmetatable({openLevel = openLevel,
                addChild = function(_, widget, z)
                    if z then visual:addChild(widget, z) else visual:addChild(widget) end
                end}, {__index = original})
            original.initfazhen(item)
            if character.level >= openLevel then
                original.plus(item)
            else
                original.lock(item)
                item.openlabel:setText("Mở Lv" .. openLevel)
            end
        end
        hitArea:addTouchEventListener(function(_, event)
            if event ~= TOUCH_EVENT_ENDED then return end
            if index == 1 or (openLevel and character.level >= openLevel) then
                local controls = currentControls()
                if controls then controls.formation(index) end
            elseif openLevel then
                notify("Đội hình", "Ô này mở ở cấp " .. openLevel .. ".")
            end
        end)
    end
    return nameLabel
end

return {bind = bind, anchoredNpc = anchoredNpc}
