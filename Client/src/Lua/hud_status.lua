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

local function digits(value)
    if type(value) == "string" then
        if not value:match("^%d+$") or #value > 19 then return end
        return value:match("^0*(%d+)$")
    end
    if type(value) == "number" and value >= 0 and value <= 9007199254740991 and value == math.floor(value) then
        return string.format("%.0f", value)
    end
end

local function numberSprites(panel, prefix, value, x, gap, y)
    local text = digits(value)
    if not text then return end
    local sprites = {}
    local asset = "gameImage/number/" .. prefix
    local cache = CCSpriteFrameCache:sharedSpriteFrameCache()
    cache:addSpriteFramesWithFile(asset .. ".plist")
    for digit in text:gmatch("%d") do
        local sprite = assert(CCSprite:createWithSpriteFrameName(prefix .. digit .. ".png"))
        sprite:setAnchorPoint(ccp(0, 0))
        sprite:setPosition(ccp(x, y or 0))
        panel:addNode(sprite)
        sprites[#sprites+1] = sprite
        x = x + sprite:getContentSize().width + gap
    end
    return sprites
end

local function bindDigits(panel, prefix, x, gap, y)
    local shown, sprites
    return function(value)
        local text = digits(value)
        if shown == text then return end
        if sprites then
            for _, sprite in ipairs(sprites) do sprite:removeFromParentAndCleanup(true) end
        end
        shown, sprites = text, numberSprites(panel, prefix, text, x, gap, y)
    end
end

local function currency(value, full)
    -- MainMoneyInfoItem localizes Util.convertNumToShortStr. Strip the
    -- low digits directly so decimal Int64 snapshots never round across a tier.
    local text = digits(value)
    if not text then return "" end
    if full then return text end
    if #text >= 9 then return text:sub(1, -9) .. " Ức" end
    if #text >= 6 then return text:sub(1, -5) .. " Vạn" end
    return text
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

-- A visual clock only. Balances always come back from the server.
local function recovery(profile, now)
    local interval, limit = profile.execution_interval, profile.execution_limit
    if not profile.execution_revision or not interval or interval <= 0 or not limit or
        not profile.execution_tick or not profile.execution_server_time or not profile.execution_observed_at or
        profile.execution >= limit then return end
    local elapsed = profile.execution_server_time - profile.execution_tick +
        math.max(0, now - profile.execution_observed_at)
    return math.max(0, interval * (limit - profile.execution) - elapsed), elapsed >= interval
end

local function staminaText(profile)
    local limit = profile.execution_limit
    return limit and (profile.execution .. "/" .. limit) or tostring(profile.execution)
end

local function bindPower(background, powerPanel, vipIcon, vipPanel, vipX, vipY)
    local vip = bindDigits(vipPanel, "VIP", vipX, -3, vipY)
    local battle = bindDigits(powerPanel, "battle", 1, 0)
    local pending = Label:create()
    pending:setAnchorPoint(ccp(0, 0.5))
    pending:setPosition(ccp(powerPanel:getPositionX(), powerPanel:getPositionY()+powerPanel:getSize().height/2))
    pending:setFontSize(18)
    pending:setText(require("scripts/vi_VN").town.pendingPower)
    pending:setTouchEnabled(false)
    g.util.addLabelStroke(pending,ccc3(0,0,0))
    background:addChild(pending)
    return function(profile)
        -- Missing values and an explicit zero have different meanings.
        vipIcon:setVisible(digits(profile.vip)~=nil)
        pending:setVisible(digits(profile.fc)==nil)
        vip(profile.vip)
        -- Only a server team total belongs here. Per-hero components are incomplete.
        battle(profile.fc)
    end
end

local function bind(host, head, resources, profile, hero, config)
    local stroke = g.util.addLabelStroke
    local outline = ccc3(0, 0, 0)
    for _, label in ipairs({"Label_name", "Label_level", "Label_exp_number"}) do
        stroke(head:getUIByName(label), outline)
    end
    local updatePower=bindPower(head:getUIByName("Image_bg"),head:getUIByName("Panel_battle"),
        head:getUIByName("Image_vip"),head:getUIByName("Panel_vip"),2)
    local function refresh()
        updatePower(profile)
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
        if not profile.execution_revision then profile.execution_limit = limit end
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

return {bind = bind, bindPower = bindPower, experience = experience, numberSprites = numberSprites, staminaText = staminaText, currency = currency, recovery = recovery}
