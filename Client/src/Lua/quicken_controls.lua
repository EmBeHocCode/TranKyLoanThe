local vi=require("scripts/vi_VN").speed
-- Bind the original speed panel and draggable shortcut to this Dev lobby only.
local controllers=require("scripts/controller")

-- lib.Class.new copies methods to the native Layout. Keep just those used by
-- BaseNumberImage, so its real plist, glyphs and kerning remain in charge.
local class={}
function class.new(source)
    local node=source.createInstance()
    for _,name in ipairs({"setText","setGap","_initMap","_clearAllImage","_getImagePath"}) do
        node[name]=source[name]
    end
    return node
end

local function bind(host,layer,profile,options,subpanel,hasChild,close)
    local config=options.config
    local values={quicken_begin_level=tonumber(config.quicken_begin_level),
        quicken_multiple_max=tonumber(config.quicken_multiple_max),quicken_gear_num=tonumber(config.quicken_gear_num)}
    local director=CCDirector:sharedDirector()
    local scheduler=director:getScheduler()
    scheduler:setTimeScale(1)
    local max,gears,gate=values.quicken_multiple_max,values.quicken_gear_num,values.quicken_begin_level
    if not gate or gate<0 or gate%1~=0 or not max or max<=1 or max>=math.huge or not gears
        or gears<1 or gears%1~=0 or not profile.uid or not options.serverId then return end
    local prefs=CCUserDefault:sharedUserDefault()
    local effect,manager,localData={}, {}, {}
    local env={mainData={userdata=profile},databaseManager={},layerManager={touchEffectLayer=effect},
        localDataManager=localData,moduleManager=manager,panelNameConst={quickenPanel="UI_head_quicken"},
        pid="tranky.offline."..options.serverId.."."..profile.uid..".",
        noteConst={NOTE_TIME_SCALE="note_time_scale",NOTE_TIME_SCALE_QUICK="note_time_scale_quick",
            NOTE_QUICK_OPEN="note_quick_open",NOTE_GAME_SPEED_CHANGE="note_game_speed_change"},
        numberImageConst={QUICKEN_NUM="quicken",QUICKEN_WINDOW_NUM="quicken_window"},
        soundConst=setmetatable({SOUND_SELECTED=65},{__index=g.soundConst}),
        resPathConst={GameImage="gameImage/",PublicSource="jsonUI/publicSource/"},
        config={designSize=director:getOpenGLView():getDesignResolutionSize()},
        touchPriorityManager={TIPSLAYER="TIPSLAYER",getPriorityByType=function() return -112 end},
        stringUtil={utfStrToTable=function(s)
            local symbols={}
            for glyph in s:gmatch("[xX%d]") do symbols[#symbols+1]=glyph end
            return symbols
        end}}
    local scaleKey=env.pid..env.noteConst.NOTE_TIME_SCALE
    function localData:getNumber(key)
        local value=tonumber(prefs:getStringForKey(key))
        if not value or value<1+(max-1)/gears or value>max then return end
        -- Ignore a stale value that is no longer on a configured gear.
        local count=(value-1)/((max-1)/gears)
        if math.abs(count-math.floor(count+0.5))<1e-7 then return value end
    end
    function localData:setNumber(key,value)
        prefs:setStringForKey(key,string.format("%.17g",value))
        prefs:flush()
    end
    local function enabled() return prefs:getBoolForKey(env.pid..env.noteConst.NOTE_QUICK_OPEN) end
    local live,settings,level
    local mod=controllers({["lib.Class"]=class},{g=env,CCPoint=ccp,CCSize=CCSizeMake,
        sendNotification=function()
            -- Starting at the first gear without first tapping +/- must survive relog.
            if live and enabled() then localData:setNumber(scaleKey,live.speedNum) end
        end})
    env.databaseManager.currentConfigReader=setmetatable({getConfig=function() return values end},
        {__index=mod("CurrentConfigReader")})
    env.baseNumberImage=mod("BaseNumberImage")
    local window,panel,user=mod("QuickWindow"),mod("QuickenPanel"),mod("UserSetItem")
    local function unlocked() return type(profile.level)=="number" and profile.level>=gate end
    function manager:checkHasOpenPanel() return hasChild() or host.loading.busy() end
    function manager.open(name)
        if name~="UI_head_quicken" or not unlocked() or manager:checkHasOpenPanel() then return end
        local view=subpanel(name)
        live=setmetatable({addWidget=function() end},{__index=panel})
        env.baseJsonUI={new=function(_,key) assert(key==name); return view end}
        view.onClose=function()
            live:dispose()
            live=nil
            window:show()
        end
        local ok,reason=pcall(function()
            live:initData()
            live:initLayout()
            view:getUIByName("Label_choose"):setText(vi.hide)
        end)
        if not ok then
            close()
            host.log("QuickenPanel: "..tostring(reason))
            options.notify(vi.title,vi.failed)
        end
    end
    local overlay=CCLayer:create()
    env.timerManager={
        addTimer=function(_,delay,fn)
            local timer={}
            timer.action=CCSequence:createWithTwoActions(CCDelayTime:create(delay),CCCallFunc:create(function()
                timer.action=nil
                fn()
            end))
            overlay:runAction(timer.action)
            return timer
        end,
        removeTimer=function(_,timer)
            if timer and timer.action then overlay:stopAction(timer.action); timer.action=nil end
        end}
    -- QuickWindow intentionally centres the idle badge on the upper edge,
    -- including after dragging. Preserve the native resting position.
    overlay:addChild(window:createWindow())
    window:addTouchEvent(overlay)
    layer:getParent():addChild(overlay,100)
    local function tick()
        if level==profile.level then return end
        level=profile.level
        if not unlocked() and live then close() end
        window:show()
        if settings then settings:quickenBtnShow() end
        scheduler:setTimeScale(unlocked() and enabled() and localData:getNumber(scaleKey) or 1)
    end
    tick()
    return {
        tick=tick,
        bindButton=function(button)
            settings=setmetatable({Button_quicken=button},{__index=user})
            settings:quickenBtnShow()
            return settings:createHeadEvent().Button_quicken
        end,
        releaseButton=function() settings=nil end,
        logout=function()
            effect.quicken:setVisible(false)
            scheduler:setTimeScale(1)
            host.restart(true)
        end,
    }
end

return bind
