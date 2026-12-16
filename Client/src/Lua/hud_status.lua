local data = require("scripts/client_data")
local expReader = setmetatable({
    getRowById = function(_, id) return data.row("level_up_exp", "level_up_exp", id) end,
}, {__index = require("scripts/game/dbReader/LevelUpExpReader")})

local function experience(profile, hero)
    local id = tonumber(hero.exp_id) or expReader.HERO_CONFIG_ID
    local level = profile.level
    local required = expReader:getNextLevelNeedExpById(id, level)
    if required <= 0 then return 0, 0, 0 end
    local earned = profile.exp - expReader:getTotalExpByIdAndLevel(id, level)
    earned = math.max(0, math.min(required, earned))
    return earned / required * 100, earned, required
end

local function numberSprites(panel, prefix, value, x, gap, y)
    if value == nil then return end
    local asset = "gameImage/number/" .. prefix
    local cache = CCSpriteFrameCache:sharedSpriteFrameCache()
    cache:addSpriteFramesWithFile(asset .. ".plist")
    for digit in tostring(math.floor(value)):gmatch("%d") do
        local sprite = assert(CCSprite:createWithSpriteFrameName(prefix .. digit .. ".png"))
        sprite:setAnchorPoint(ccp(0, 0))
        sprite:setPosition(ccp(x, y or 0))
        panel:addNode(sprite)
        x = x + sprite:getContentSize().width + gap
    end
end

local function currency(value)
    if value >= 100000000 then return math.floor(value / 100000000) .. " Ức" end
    if value >= 100000 then return math.floor(value / 10000) .. " Vạn" end
    return tostring(value)
end

local function animatedCoin(host, widget, name, delay)
    host.armature("main/" .. name)
    local model = assert(CCArmature:create(name), name)
    widget:addNode(model)
    local animation = model:getAnimation()
    animation:setMovementEventCallFunc(function(_, event)
        if event ~= 1 and event ~= 2 then return end
        animation:stop()
        model:runAction(CCSequence:createWithTwoActions(
            CCDelayTime:create(delay), CCCallFunc:create(function() animation:playWithIndex(0) end)))
    end)
    animation:playWithIndex(0)
    return model
end

local function staminaText(profile)
    local limit = profile.execution_limit
    return limit and (profile.execution .. "/" .. limit) or tostring(profile.execution)
end

local function bind(host, head, resources, profile, hero, config)
    local stroke = g.util.addLabelStroke
    local outline = ccc3(0, 0, 0)
    for _, label in ipairs({"Label_name", "Label_level", "Label_exp_number"}) do
        stroke(head:getUIByName(label), outline)
    end
    -- Local accounts have no entitlement or computed combat power yet.
    numberSprites(head:getUIByName("Panel_vip"), "VIP", profile.vip or 0, 2, -3)
    numberSprites(head:getUIByName("Panel_battle"), "battle", profile.fc, 1, 0)

    local function refresh()
        local percent = experience(profile, hero)
        head:getUIByName("Label_level"):setText("Lv" .. profile.level)
        head:getUIByName("Label_exp_number"):setText(math.floor(percent) .. "%")
        head:getUIByName("ProgressBar_exp"):setPercent(percent)
        local limit
        for _, row in ipairs(data.fields(config.stamia_recover_limit or "", ",")) do
            local pair = data.fields(row, "|")
            if tonumber(pair[1]) and tonumber(pair[2]) then
                limit = tonumber(pair[2])
                if tonumber(pair[1]) >= profile.level then break end
            end
        end
        profile.execution_limit = limit
        head:getUIByName("Label_name"):setText(profile.uname)
        resources:getUIByName("Label_ti"):setText(staminaText(profile))
        resources:getUIByName("Label_silver"):setText(currency(profile.copper))
        resources:getUIByName("Label_gold"):setText(currency(profile.gold))
    end
    refresh()
    for _, key in ipairs({"Label_ti", "Label_silver", "Label_gold"}) do
        stroke(resources:getUIByName(key), outline)
    end
    local animations = {}
    for _, coin in ipairs({
        {"Image_silver", "jiemianTX_yinbi", 5}, {"Image_gold", "jiemianTX_yuanbao", 7},
    }) do
        local ok, problem = pcall(animatedCoin, host, resources:getUIByName(coin[1]), coin[2], coin[3])
        if ok then
            animations[#animations + 1] = problem
        else
            host.log("Lobby currency animation " .. coin[2] .. ": " .. tostring(problem))
        end
    end
    local function setEffectsHidden(hidden)
        for _, animation in ipairs(animations) do animation:setVisible(not hidden) end
    end
    setEffectsHidden(CCUserDefault:sharedUserDefault():getBoolForKey("tranky.offline.hud.effects.disabled"))
    return refresh, setEffectsHidden
end

return {bind = bind, experience = experience, numberSprites = numberSprites, staminaText = staminaText}
