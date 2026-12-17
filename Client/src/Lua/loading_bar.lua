-- The updater runs before the login panel installs its BaseUI adapter.
local function loadProgress()
    local name = "scripts/ui/progressBar/CustomProgressBar"
    local previous = _G.seeall
    if not previous then
        _G.seeall = function()
            return function(module) module.super = {ctor = function() end} end
        end
    end
    local ok, base = pcall(require, name)
    _G.seeall = previous
    if not ok then
        package.loaded[name] = nil
        error(base)
    end
    return base
end

local function mount(parent, armature, log)
    local function animated()
        local base = loadProgress()
        local function effect(name, offset)
            local node = armature(name)
            node:getAnimation():play(name)
            node:setPosition(ccp(offset, 0))
            local layer = Layout:create()
            layer:addNode(node)
            return layer
        end
        local wrapper = Layout:create()
        local bar = setmetatable({addChild = function(_, child) wrapper:addChild(child) end}, {__index = base})
        base.ctor(bar, effect("loadingjindutiaoTX", 0), effect("loadingjindutiaoTX_guangbiao", -10), 700, 25)
        wrapper:setPosition(ccp(-350, -13))
        parent:addChild(wrapper)
        return function(percent) bar:setPercent(percent) end
    end
    local ok, draw = pcall(animated)
    if ok then return draw end
    log("Loading bar fallback: " .. tostring(draw))
    local fill = Layout:create()
    fill:setBackGroundColorType(LAYOUT_COLOR_SOLID)
    fill:setBackGroundColor(ccc3(255, 187, 48))
    fill:setPosition(ccp(-345, -8))
    parent:addChild(fill)
    return function(percent) fill:setSize(CCSizeMake(690 * percent / 100, 16)) end
end

-- Interpolate only as far as a completed step or the most recent byte count.
-- Actions are owned by the scene/layer, so leaving it cancels pending ticks.
local function animate(owner, first, last, seconds, draw, done)
    local actions = CCArray:create()
    local count = math.max(1, math.floor(seconds * 60))
    for i = 1, count do
        local value = i == count and last or first + (last - first) * i / count
        actions:addObject(CCDelayTime:create(seconds / count))
        actions:addObject(CCCallFunc:create(function() draw(value) end))
    end
    actions:addObject(CCDelayTime:create(0.04))
    actions:addObject(CCCallFunc:create(done))
    owner:runAction(CCSequence:create(actions))
end

return {mount = mount, animate = animate}
