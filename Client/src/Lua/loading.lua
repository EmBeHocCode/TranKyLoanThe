-- Cocos timings and animation names from DataLoading.lua and SwitchLoading.lua.
local function create(loadArmature, log)
    local director = CCDirector:sharedDirector()
    local active

    local function after(node, seconds, callback)
        node:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(seconds), CCCallFunc:create(callback)))
    end

    local function finish(operation)
        if active ~= operation then return end
        active = nil
        operation.layer:removeFromParentAndCleanup(true)
    end

    local function begin(kind)
        local scene = director:getRunningScene()
        if active or not scene then return nil end
        local layer = TouchGroup:create()
        local shield = Layout:create()
        shield:setSize(director:getOpenGLView():getDesignResolutionSize())
        shield:setTouchEnabled(true)
        layer:addWidget(shield)
        layer:setTouchPriority(-99999)
        scene:addChild(layer, 99999)
        local operation = {kind = kind, layer = layer, shield = shield}
        active = operation
        return operation
    end

    local function movementEnd(value)
        local event = tonumber(value)
        return event == 1 or event == 2
    end

    local function armature(name)
        loadArmature("common/" .. name)
        return (assert(CCArmature:create(name), name))
    end

    local function data(read, done, failed)
        local operation = begin("data")
        if not operation then return end
        -- Cocos actions use scaled time. Network polling, the spinner threshold
        -- and the timeout belong to elapsed wall time, even at maximum gear.
        local deadline=os.time()+15
        local function waitReal(seconds,callback)
            after(operation.layer, seconds*director:getScheduler():getTimeScale(), callback)
        end
        waitReal(0.7, function()
            if active ~= operation then return end
            local ok, visuals = pcall(armature, "shuaxindaiji")
            if not ok then log(tostring(visuals)); return end
            local size = operation.shield:getSize()
            visuals:setPosition(ccp(size.width / 2, size.height / 2))
            operation.shield:addNode(visuals)
            visuals:getAnimation():play("shuaxindaiji")
        end)

        local function poll()
            if active ~= operation then return end
            local ok, value = pcall(read)
            if ok and value == "pending" and os.time()<deadline then
                waitReal(0.05, poll)
                return
            end
            finish(operation)
            if ok and value ~= "pending" and value ~= nil then
                done(value)
            else
                if not ok then log(tostring(value)) end
                failed()
            end
        end
        waitReal(1 / 60, poll)
    end

    local function switch(work, failed)
        local operation = begin("switch")
        if not operation then return end

        local function run()
            if active ~= operation or operation.started then return end
            operation.started = true
            local ok, errorMessage = xpcall(work, debug.traceback)
            if not ok then
                finish(operation)
                log(tostring(errorMessage))
                if failed then failed() end
                return
            end
            local animation = operation.animation
            if not animation then finish(operation); return end
            animation:setMovementEventCallFunc(function(_, event)
                if movementEnd(event) then finish(operation) end
            end)
            animation:play("chuchangyunTX_kai", -1, -1, 1)
            after(operation.layer, 3, function() finish(operation) end)
        end

        local ok, cloud = pcall(armature, "chuchangyunTX")
        if not ok then
            log(tostring(cloud))
            after(operation.layer, 1 / 60, run)
            return
        end
        cloud:setScale(1.1)
        cloud:setPosition(ccp(568, 320))
        cloud:setVisible(false)
        operation.layer:addChild(cloud)
        local animation = cloud:getAnimation()
        operation.animation = animation
        pcall(function() animation:setSpeedScale(2.5) end)
        animation:setMovementEventCallFunc(function(_, event)
            if movementEnd(event) then run() end
        end)
        after(operation.layer, 0.12, function()
            cloud:setVisible(true)
            animation:play("chuchangyunTX_he", -1, -1, 1)
        end)
        after(operation.layer, 3, run)
    end

    local function main(loadLayout, prepare, work, failed)
        local operation = begin("main")
        if not operation then return end
        local ok, update = xpcall(function()
            operation.shield:setBackGroundColorType(LAYOUT_COLOR_SOLID)
            operation.shield:setBackGroundColor(ccc3(0, 0, 0))
            operation.shield:setBackGroundColorOpacity(230)
            local panel = loadLayout("UI_login_loading")
            operation.shield:addChild(panel.root)
            local indicator = panel:getUIByName("Label_rate")
            panel:getUIByName("Label_hint"):setText(lang("ui_867"))
            panel:getUIByName("Label_hint2"):setText(lang("ui_868"))
            local logo = ImageView:create()
            logo:setAnchorPoint(ccp(1, 1))
            logo:loadTexture("jsonUI/publicSource/icon/public_icon_loadinglogo.png")
            logo:setPosition(ccp(1136, 640))
            operation.shield:addChild(logo)
            local barArmature = armature("loadingjindutiaoTX")
            local lightArmature = armature("loadingjindutiaoTX_guangbiao")
            barArmature:getAnimation():play("loadingjindutiaoTX")
            lightArmature:getAnimation():play("loadingjindutiaoTX_guangbiao")
            lightArmature:setPosition(ccp(-10, 0))
            local bar, light, wrapper = Layout:create(), Layout:create(), Layout:create()
            bar:addNode(barArmature)
            light:addNode(lightArmature)
            local original = require("scripts/ui/progressBar/CustomProgressBar")
            local progress = setmetatable({addChild = function(_, child) wrapper:addChild(child) end}, {__index = original})
            original.ctor(progress, bar, light, 700, 25)
            wrapper:setPosition(ccp(-350, -13))
            panel:getUIByName("Image_progressBg"):addChild(wrapper)
            return function(percent)
                progress:setPercent(percent)
                indicator:setText(percent .. "%")
            end
        end, debug.traceback)
        if not ok then log(tostring(update)); update = function() end end
        update(0)

        local function step(action, done)
            local worked, problem = xpcall(action, debug.traceback)
            if not worked then
                finish(operation)
                log(tostring(problem))
                if failed then failed() end
            else
                done()
            end
        end
        after(operation.layer, 1 / 60, function()
            step(prepare, function()
                update(50)
                after(operation.layer, 1 / 60, function()
                    step(work, function()
                        update(100)
                        after(operation.layer, 1 / 60, function() finish(operation) end)
                    end)
                end)
            end)
        end)
    end

    local function replace(scene)
        if active and (active.kind == "switch" or active.kind == "main") then
            local layer = active.layer
            layer:retain()
            layer:removeFromParentAndCleanup(false)
            scene:addChild(layer, 99999)
            layer:release()
        end
        director:replaceScene(scene)
    end

    return {data = data, switch = switch, main = main, replace = replace, busy = function() return active ~= nil end}
end

return create
