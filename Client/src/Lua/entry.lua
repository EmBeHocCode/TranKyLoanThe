local activity = "vn/trankyloan/the/offline/nativeui/LoginActivity"
local bridge = CCLuaJavaBridge.callStaticMethod
local effects = {}
-- Keep the packaged fallback for all unchanged scripts after a data overlay.
CCFileUtils:sharedFileUtils():addSearchPath("")
local data = require("scripts/client_data")
local loadedArmatures = {}

local function loadArmature(path)
    if loadedArmatures[path] then return end
    local root = "ArmatureRes/" .. path
    CCArmatureDataManager:sharedArmatureDataManager():addArmatureFileInfo(
        root .. ".pvr.ccz", root .. ".plist", root .. ".xml")
    loadedArmatures[path] = true
end

local function log(message)
    bridge(activity, "log", {message}, "(Ljava/lang/String;)V")
end

local function playEffect(id)
    local effect = effects[id]
    if effect and not CCUserDefault:sharedUserDefault():getBoolForKey("tranky.offline.effects.disabled") then
        local handle = SimpleAudioEngine:sharedEngine():playEffect(effect.path, effect.loop)
        if not effect.started then
            log("Original login sound ID " .. id .. " playback handle: " .. tostring(handle))
            effect.started = true
        end
    end
end

-- setBright only changes widget state. Locked artwork and inactive paths
-- need the baseline renderer shader, including scale-nine and child nodes.
local shaderUtil
local function shade(_,widget,mode,depth,light)
    if not shaderUtil then
        local view=CCEGLView:sharedOpenGLView()
        local config={screenSize=view:getFrameSize(),designSize=view:getDesignResolutionSize()}
        shaderUtil=require("scripts/controller")(nil,{g={config=config}})("Util")
    end
    shaderUtil:shader(widget,mode,depth,light)
end

local function onClick(widget, handler, sound)
    widget:addTouchEventListener(function(_, event)
        -- A menu can collapse or be replaced between touch begin and end.
        local parent=widget
        while parent do
            if not parent:isVisible() then return end
            parent=parent:getParent()
        end
        if event == TOUCH_EVENT_BEGAN and sound then
            playEffect(sound())
        elseif event == TOUCH_EVENT_ENDED then
            handler()
        end
    end)
end

local widgetTypes = {Button = "Button", Label = "Label", Image = "ImageView", Panel = "Layout", ListView = "ListView",
    ProgressBar = "LoadingBar", CheckBox = "CheckBox", Slider = "Slider",
    ScrollView = "ScrollView", AtlasLabel = "LabelAtlas", BitmapLabel = "LabelBMFont",
    TextField = "TextField", PagetView = "PageView"}

local function findWidget(root, key)
    local widget = UIHelper:seekWidgetByName(root, key)
    local widgetType = widgetTypes[key:match("^([^_]+)_")]
    if widget and widgetType then return tolua.cast(widget, widgetType) end
    return widget
end

local function localize(root, labels)
    for key, value in pairs(labels) do
        local widget = findWidget(root, key)
        if widget then
            if key:match("^Button_") then widget:setTitleText(value) end
            if key:match("^Label_") then widget:setText(value) end
        end
    end
end

local function loadLayout(name)
    local root = assert(GUIReader:shareReader():widgetFromJsonFile("jsonUI/" .. name .. ".json"), name)
    return {
        root = root,
        sounds = {},
        setTouchEnabled = function(_,enabled) root:setTouchEnabled(enabled) end,
        -- Lua assert returns all arguments. A trailing key would become a
        -- native zOrder when a controller passes this call as its final argument.
        getUIByName = function(_, key)
            return (assert(findWidget(root, key), key))
        end,
        addEvent = function(self, handlers)
            for key, handler in pairs(handlers) do
                onClick(self:getUIByName(key), handler, function()
                    return self.sounds[key] or (key:match("^Button_") and 2)
                end)
            end
        end,
        addTouchBeginSoundMap = function(self, sounds) self.sounds = sounds end,
    }
end

local function startBackground(background)
    local model = "spineRes/effect/Loading11"
    local cache = spine.SpineLuaAnimation
    cache:setSkeletonDataToCache(model, model .. ".json", model .. ".atlas", 1)
    local character = assert(cache:createFromCache(model), model)
    character:setAnimation(0, "LIHUI", true)
    local anchor = background:getUIByName("Panel_fixedBg")
    anchor:addNode(character, 4)
    log("Original Spine animation Loading11/LIHUI started")
    local effect = "ArmatureRes/common/Loading11_effect"
    CCArmatureDataManager:sharedArmatureDataManager():addArmatureFileInfo(
        effect .. ".pvr.ccz", effect .. ".plist", effect .. ".xml")
    local armature = assert(CCArmature:create("Loading11_effect"))
    armature:getAnimation():play("Loading11_effect")
    armature:setAnchorPoint(ccp(0.5, 0.5))
    anchor:addNode(armature, 5)
    log("Original Cocos background effect Loading11_effect started")
end

local function soundForId(tableName, id)
    local values = data.row("sound", tableName, id)
    local track = (values.resource or ""):match("^([A-Za-z0-9_.-]+)")
    if not track or track == "empty" then return nil end
    if not track:match("%.mp3$") then track = track .. ".mp3" end
    return {path = "sound/" .. track, loop = values.is_loop == "1", delay = tonumber(values.delay_time)}
end

local function playMusic(id)
    if CCUserDefault:sharedUserDefault():getBoolForKey("tranky.offline.music.disabled") then return end
    local packaged = require("scripts/login_sounds")
    local audio = SimpleAudioEngine:sharedEngine()
    local ok, music = pcall(soundForId, "music", id)
    if ok and music then
        log("Original music ID " .. id .. ": " .. music.path)
        if packaged[music.path] then
            audio:playBackgroundMusic(music.path, music.loop)
            log("Original music is playing: " .. tostring(audio:isBackgroundMusicPlaying()))
        end
    end
end

local function startSound(scene)
    local packaged = require("scripts/login_sounds")
    playMusic(120000)
    for _, id in ipairs({2, 4, 5, 27, 28, 29, 39, 58, 62, 63, 64, 65, 70, 71, 72, 77, 99, 1000018, 1000019}) do
        local found, effect = pcall(soundForId, "sound", id)
        if found and effect then
            log("Original login sound ID " .. id .. ": " .. effect.path)
            if packaged[effect.path] then effects[id] = effect end
        end
    end
    if effects[99] and effects[99].delay and effects[99].delay > 0 then
        local nextSound = CCCallFunc:create(function() playEffect(99) end)
        scene:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(effects[99].delay / 1000), nextSound))
    else
        playEffect(99)
    end
end

local function openLogin(logout)
    CCDirector:sharedDirector():getScheduler():setTimeScale(1)
    local revision = TRAN_KY_DEV_ROOT and TRAN_KY_DEV_ROOT:match("/rev%-(%x+)$")
    log(revision and ("Starting Lua with DEV " .. revision:sub(1, 8)) or "Lua login entry reached")
    local fileUtils = CCFileUtils:sharedFileUtils()
    if TRAN_KY_DEV_ROOT then
        fileUtils:removeSearchPath("")
        fileUtils:addSearchPath(TRAN_KY_DEV_ROOT .. "/res")
        fileUtils:addSearchPath(TRAN_KY_DEV_ROOT .. "/res/jsonUI")
    end
    fileUtils:addSearchPath("scripts")
    fileUtils:addSearchPath("res")
    fileUtils:addSearchPath("res/jsonUI")
    local directoryOk, catalogDir = bridge(activity, "catalogDirectory", {}, "()Ljava/lang/String;")
    if directoryOk and catalogDir and catalogDir ~= "" then
        local ok, reason = pcall(function() require("scripts/feature_catalog_export")(revision, catalogDir) end)
        if not ok then log("Gameplay config projection: " .. tostring(reason)) end
    end
    if revision then
        local exported, problem = pcall(function() require("scripts/feature_catalog_export")(revision) end)
        if not exported then log("Feature catalog: " .. tostring(problem)) end
    end
    local director = CCDirector:sharedDirector()
    local view = director:getOpenGLView()
    local frame = view:getFrameSize()
    local height = frame.height * 1136 / frame.width
    if height > 768 then
        view:setDesignResolutionSize(1136, 768, kResolutionShowAll)
    else
        view:setDesignResolutionSize(1136, 640, kResolutionShowAll)
    end
    local scene = CCScene:create()
    local layer = TouchGroup:create()
    scene:addChild(layer)
    local loading = require("scripts/loading")(loadArmature, log)
    local background = loadLayout("UI_login_main")
    layer:addWidget(background.root)

    local properties = require("scripts/i18n/zh_CN/Properties")
    lang = properties.get
    local labels = require("scripts/ui/UILang")
    localize(background.root, labels.UI_login_main())

    -- Supply the shell expected by the original login panel. Its initComp still
    -- creates both edit boxes and wires both buttons to self:submitAuth.
    local panelBase = {ctor = function() end}
    seeall = function()
        return function(module) module.super = panelBase end
    end
    package.preload["game.modules.login.LoginProxy"] = function()
        return {ins = function(self) return self end}
    end
    g = {
        baseJsonUI = {new = function(_, name) return loadLayout(name) end},
        resPathConst = {UI_CHAT = "jsonUI/uiSource/chat/"},
        soundConst = {SOUND_UI_NORMAL_CLICK = 2, SOUND_UI_NORMAL_BACK = 4,
            SOUND_UI_NORMAL_TABBUTTON = 5, SOUND_REFINERY_BTN = 63},
    }
    local originalPanel = require("scripts/game/modules/login/LoginLoginPanel")
    local panel = setmetatable({
        addWidget = function(_, layout) layer:addWidget(layout.root) end,
        getTouchPriority = function() return -128 end,
    }, {__index = originalPanel})
    local session
    local refreshSelection
    local retryResume
    local vi=require("scripts/vi_VN").login
    local function showForm(text)
        session = nil
        panel.idInputField:setText("")
        panel.passwardInputField:setText("")
        panel.panel:getUIByName("Label_info"):setText(text or vi.prompt)
        panel.panel.root:setVisible(true)
        log("Local account form opened")
    end
    local function signOut()
        if loading.busy() then return end
        retryResume=nil
        local ok=bridge(activity, "signOut", {}, "()V")
        showForm(not ok and vi.storage or nil)
    end
    local function authResult(self, username, result)
        local messages = {
            invalid_username = vi.username,
            invalid_password_length = vi.password,
            invalid_credentials = vi.credentials,
            device_storage_error = vi.storage,
            username_taken = vi.taken,
            storage_error = vi.accountError,
            server_unavailable = vi.unavailable,
        }
        log("Local authentication result: " .. tostring(result))
        if result == "registered" then
            self.passwardInputField:setText("")
            self.panel:getUIByName("Label_info"):setText(vi.registered)
        elseif result == "signed_in" then
            session = true
            retryResume=nil
            self.idInputField:setText("")
            self.passwardInputField:setText("")
            self.panel.root:setVisible(false)
            if refreshSelection then refreshSelection() end
        else
            self.panel:getUIByName("Label_info"):setText(messages[result] or messages.storage_error)
        end
    end

    function panel:submitAuth(register)
        if loading.busy() then return end
        local username = self.idInputField:getText():match("^%s*(.-)%s*$")
        local password = self.passwardInputField:getText()
        if retryResume then
            if not register and username=="" and password=="" then retryResume(); return end
            signOut()
        end
        if not loading.ready() then authResult(self, username, "server_unavailable"); return end
        local ok, started = bridge(activity, "beginAuthentication", {username, password, register},
            "(Ljava/lang/String;Ljava/lang/String;Z)Z")
        if not ok or not started then authResult(self, username, "storage_error"); return end
        loading.data(function()
            local read, result = bridge(activity, "pollAuthentication", {}, "()Ljava/lang/String;")
            if read then return result end
        end, function(result) authResult(self, username, result) end,
            function() authResult(self, username, "storage_error") end)
    end

    originalPanel.ctor(panel)
    localize(panel.panel.root, labels.UI_login_login())
    panel.panel.root:setVisible(false)
    local updateOk,updateInfo=bridge(activity,"dataUpdateStatus",{},"()Ljava/lang/String;")
    local overlay=updateOk and type(updateInfo)=="string" and updateInfo:match("/rev%-(%x+)$")
    local buildLabel=revision and ("DEV " .. revision:sub(1, 8)) or "1.4.4199 · LOCAL DEV"
    if overlay then
        buildLabel="DEV · "..overlay:sub(1,8)
        log("Loaded signed gameplay data "..overlay:sub(1,12))
    end
    background:getUIByName("Label_version"):setText(buildLabel)
    if revision then log("Applied development revision " .. revision:sub(1, 12)) end
    local function request(method, arguments, signature, done, failed)
        if loading.busy() then return end
        if not loading.ready() then failed(); return end
        local ok, started = bridge(activity, method, arguments, signature)
        if not ok or not started then failed(); return end
        loading.data(function()
            local read, value = bridge(activity, "pollAuthentication", {}, "()Ljava/lang/String;")
            if read then return value end
        end, done, failed)
    end
    local characters = require("scripts/character_flow")({
        loadLayout = loadLayout, log = log, findWidget = findWidget,
        armature = loadArmature, loading = loading, shade = shade,
        playEffect = playEffect, playMusic = playMusic, localize = localize, labels = labels,
        bridge = function(method, arguments, signature)
            local success, value = bridge(activity, method, arguments, signature)
            if success then return value end
        end,
        request = request, serverProfile = true, restart = openLogin,
    })
    refreshSelection = require("scripts/login_controls")({
        background = background, layer = layer, loadLayout = loadLayout, onClick = onClick,
        findWidget = findWidget, showForm = function() showForm() end, signOut = signOut,
        session = function() return session end,
        log = log, activity = activity, bridge = bridge, enterGame = characters.enter,
    })
    if director:getRunningScene() then director:replaceScene(scene) else director:runWithScene(scene) end
    log("Original Cocos login panel and edit boxes loaded")
    local animated, animationError = pcall(startBackground, background)
    if not animated then log("Background animation: " .. tostring(animationError)) end
    startSound(scene)
    local function resume()
        if loading.busy() then return end
        panel.panel.root:setVisible(false)
        local function retry()
            bridge(activity,"cancelResumeSession",{},"()V")
            retryResume=resume
            showForm(vi.resumeFailed)
        end
        request("beginResumeSession",{},"()Z",function(status)
            log("Device session: "..tostring(status))
            if status=="signed_in" then authResult(panel,nil,status)
            elseif status=="no_device" then showForm()
            elseif status=="device_revoked" then showForm(vi.revoked)
            elseif status=="device_unreadable" then showForm(vi.unreadable)
            else retry() end
        end,retry)
    end
    -- loading.data attaches to the running scene, after the transition.
    if logout==true then signOut()
    else scene:runAction(CCCallFunc:create(resume)) end
end

local ok, problem = xpcall(openLogin, debug.traceback)
if not ok then
    log(tostring(problem))
    error(problem)
end
