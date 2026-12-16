local data = require("scripts/client_data")

local models=require("scripts/hero_models")

local function bindSlots(host,character,slots,original,stroke)
    local function update(state,id)
        local item,visual=state.item,state.visual
        if state.id~=id then
            if state.actor then state.actor:removeFromParentAndCleanup(true); state.actor=nil end
            if state.plate then state.plate:removeFromParentAndCleanup(true); state.plate=nil end
            state.id=id
            if id then
                local ok,row=pcall(data.row,"hero","hero",id)
                if ok and row then
                    state.actor=models.create(host,row)
                    if state.actor then
                        models.place(state.actor,row,"lobby",0,0,1)
                        visual:addNode(state.actor,-4)
                    end
                    if row.name and row.name~="" then
                        local plate=host.loadLayout("UI_main_name2")
                        local label=plate:getUIByName("Label_name")
                        label:setText(row.name)
                        stroke(label,ccc3(0,0,0))
                        plate.root:setPosition(ccp(0,150))
                        plate.root:setAnchorPoint(ccp(0.5,0))
                        visual:addChild(plate.root,4)
                        state.plate=plate.root
                    end
                end
                if not state.actor and host.log then host.log("Town motion unavailable for template "..id) end
            end
        end
        item.fazhen:setVisible(not state.actor)
        if id then
            original.unLock(item)
            original.removePlusIcon(item)
        elseif character.level>=item.openLevel then
            original.unLock(item)
            original.plus(item)
        else
            original.removePlusIcon(item)
            original.lock(item)
            item.openlabel:setText("Mở Lv" .. item.openLevel)
        end
    end
    return function()
        local occupied={}
        if type(character.townHeroes)=="table" then
            for _,hero in ipairs(character.townHeroes) do
                if type(hero)=="table" and slots[hero.slot] and type(hero.templateId)=="number" then
                    occupied[hero.slot]=hero.templateId
                end
            end
        end
        for slot,state in pairs(slots) do update(state,occupied[slot]) end
    end
end

local function bind(host, layer, character, config, actor, hero, currentControls, notify)
    local stroke = function(label, color, size)
        local renderer = tolua.cast(label:getVirtualRenderer(), "CCLabelTTF")
        if renderer then renderer:enableStroke(color or ccc3(0,0,0), size or 1, true) end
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
    local nameLabel,slots=nil,{}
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
            visual:addNode(models.anchoredNpc(actor, hero.is_scale), -4)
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
            slots[index]={item=item,visual=visual}
        end
        hitArea:addTouchEventListener(function(_, event)
            if event ~= TOUCH_EVENT_ENDED then return end
            if index == 1 or (openLevel and character.level >= openLevel) then
                local controls = currentControls()
                if controls then controls.formation(index,true) end
            elseif openLevel then
                notify("Đội hình", "Ô này mở ở cấp " .. openLevel .. ".")
            end
        end)
    end
    local refresh=bindSlots(host,character,slots,original,stroke)
    refresh()
    return nameLabel,refresh
end

return {bind=bind,bindSlots=bindSlots,anchoredNpc=models.anchoredNpc}
