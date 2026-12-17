local vi=require("scripts/vi_VN").wallet
local data = require("scripts/client_data")
local serverId = 1
local creationNames = {
    [0] = {"An", "Linh", "Nguyệt", "Vân", "Yến", "Lam"},
    [1] = {"Minh", "Phong", "Dương", "Kiên", "Sơn", "Khải"},
}

local function sceneWithLayer()
    local scene = CCScene:create()
    local layer = TouchGroup:create()
    scene:addChild(layer)
    return scene, layer
end

local function atlas(name, requiredFrame)
    local frames = CCSpriteFrameCache:sharedSpriteFrameCache()
    frames:addSpriteFramesWithFile("jsonUI/uiSourcePkg/" .. name .. ".plist")
    assert(frames:spriteFrameByName(requiredFrame), "Original sprite frame missing: " .. requiredFrame)
end

local function spineNode(folder, jsonName, atlasName)
    local root = "spineRes/" .. folder .. "/"
    local id = root .. jsonName .. ":" .. atlasName
    local cache = spine.SpineLuaAnimation
    if not cache:hasSkeletonData(id) then
        cache:setSkeletonDataToCache(id, root .. jsonName .. ".json", root .. atlasName .. ".atlas", 1)
    end
    assert(cache:hasSkeletonData(id), "Original Spine skeleton missing: " .. id)
    return (assert(cache:createFromCache(id), id))
end

local function protagonist(template)
    local row = data.row("spine", "spine", 1000000 + template)
    local visual = spineNode("hero", row.json, row.atlas)
    local scale = data.fields(row.scale, ",")
    local x = assert(tonumber(scale[1]), "Missing protagonist horizontal scale")
    local y = assert(tonumber(scale[2]), "Missing protagonist vertical scale")
    visual:setScaleX(x)
    visual:setScaleY(y)
    return visual
end

local function flow(host)
    local armature = host.armature
    local show = host.loading.replace
    -- Rebuilding the town for a wardrobe change is not a new login.
    local tipsSession = {}
    local function message(layer, title, description, onClose)
        local panel = host.loadLayout("UI_login_connectHintPanel")
        panel.root:setPosition(ccp(0, -64))
        panel.root:setTouchEnabled(true)
        panel:getUIByName("Label_show4"):setText(title)
        panel:getUIByName("Label_show"):setText(description)
        for _, key in ipairs({"Label_show2", "Label_show3", "Label_num"}) do
            panel:getUIByName(key):setText("")
        end
        panel:getUIByName("Button_confirm"):setTitleText(require("scripts/vi_VN").town.close)
        local function dismiss()
            if not panel then return end
            local root=panel.root
            panel=nil
            if onClose then onClose() end
            root:removeFromParentAndCleanup(true)
        end
        panel:addEvent({Button_confirm = dismiss})
        layer:addWidget(panel.root)
        return dismiss
    end

    local function profile()
        local response = host.bridge("character", {serverId}, "(I)Ljava/lang/String;")
        local json = cjson or require("cjson")
        assert(response, "Could not read the server profile")
        local value = json.decode(response)
        assert(value.status == "ok" or value.status == "missing", value.status)
        if type(value.vip)~="number" then value.vip=nil end
        if type(value.rebelReminder)~="table" then value.rebelReminder=nil end
        if type(value.execution_server_time)=="number" then value.execution_observed_at=os.time() end
        if type(value.wardrobe)=="table" then value.wardrobe.observedAt=os.time() end
        return value
    end

    local function townBackground(layer)
        local morning = data.row("common", "mainTown_scene", 1)
        local evening = data.row("common", "mainTown_scene", 2)
        local time = tonumber(os.date("%H%M%S"))
        local config = time < tonumber(morning.start_time) and time < tonumber(evening.start_time)
            and morning or evening
        local images = data.fields(config.bg_image, ",")
        local root = Layout:create()
        root:setPosition(ccp(568, 320))
        for index, name in ipairs(images) do
            local image = ImageView:create()
            image:loadTexture("jsonUI/publicSource/big/" .. name)
            image:setAnchorPoint(ccp(index == 1 and 1 or 0, 0.5))
            root:addChild(image)
        end
        for index = 1, 5 do
            local decoration = data.fields(config["afterScene_" .. index] or "", ",")
            if decoration[1] == "1" and decoration[2] and decoration[2]:match("^big/big_bg_main2?%.png$") then
                local image = ImageView:create()
                image:loadTexture("jsonUI/publicSource/" .. decoration[2]:gsub("%.png$", ".pvr.ccz"))
                root:addChild(image)
            end
        end
        layer:addWidget(root)
        return tonumber(config.back_music)
    end

    local function prepareLobby()
        atlas("UI_main", "main_headBg.png")
    end

    local function openLobby(character,refreshLook)
        local scene, layer = sceneWithLayer()
        local design = CCEGLView:sharedOpenGLView():getDesignResolutionSize()
        local edgeOffset = (math.max(640, design.height) - 640) / 2
        local music = townBackground(layer)
        local current = data.row("current_config", "current_config", 1)
        local hero = data.row("hero", "hero", character.utid)
        local outfit = assert(require("scripts/hero_models").activeFashion(hero,character.utid,character,current),
            "Default appearance and character catalog differ")
        local appearance = outfit.model
        assert(require("scripts/hero_visuals").models[appearance], "Missing verified protagonist motion")
        armature("hero/" .. appearance)
        local actor = assert(CCArmature:create(appearance), "Missing default character: " .. appearance)
        local controls
        -- The dialog belongs to this scene. Back must not reach the panel below it.
        local dismissNotice
        local function notify(title, status)
            if dismissNotice then dismissNotice() end
            dismissNotice=message(layer,title,status,function() dismissNotice=nil end)
        end
        local townName,renderTown,displayConfig = require("scripts/town_formation").bind(host, layer, character, current, actor, hero,
            function() return controls end, notify)
        local head = host.loadLayout("UI_main_head")
        head.root:setPosition(ccp(0, 515 + edgeOffset))
        local iconPath = "gameImage/icon/" .. outfit.head .. ".png"
        local portrait = assert(CCSprite:create(iconPath), iconPath)
        portrait:setAnchorPoint(ccp(0, 0))
        portrait:setPosition(ccp(-5, -5))
        portrait:setScale(99 / 120)
        local quality = tonumber(hero.init_quality)
        if quality and quality >= 1 and quality <= 6 then
            local frame = ImageView:create()
            frame:setAnchorPoint(ccp(0, 0))
            frame:loadTexture("gameImage/frame/frame_" .. quality .. ".png")
            frame:setScale(1.2)
            portrait:addChild(frame, -1)
        end
        local headSlot = head:getUIByName("Panel_head")
        headSlot:addNode(portrait)
        layer:addWidget(head.root)

        local resources = host.loadLayout("UI_main_resource")
        resources.root:setPosition(ccp(585, 595 + edgeOffset))
        layer:addWidget(resources.root)
        local updateStatus, setHudEffectsHidden = require("scripts/hud_status").bind(
            host, head, resources, character, hero, current)
        local frameAssets = require("scripts/profile_frames")
        local appliedFrame, appliedId
        local large
        local switch=head:getUIByName("Button_change")
        local prefs={getConfig=function() return large end,
            setConfig=function(_,key,value) displayConfig:setConfig(key,value);large=value end}
        local userInfo,refreshTown
        local modules=require("scripts/controller")(nil,{g={mainData={configData=prefs},noteConst={NOTE_USER_HERO_CHANGE=true}},
            sendNotification=function() refreshTown(true) end})
        userInfo=setmetatable({button_change=switch},{__index=modules("MainUserInfo")})
        refreshTown=function(tapped)
            large=renderTown()
            userInfo:updateButtonChangeHero()
            if tapped then
                if large~=displayConfig:getConfig("hero_show_lihui") then
                    displayConfig:setConfig("hero_show_lihui",large)
                    notify("Hiển thị","Chưa nạp được tranh đứng của đội hình.")
                end
                host.log("Town switch "..(large and "LIHUI" or "STAND"))
            end
        end
        local function refreshProfile()
            updateStatus()
            townName:setText(character.uname)
            refreshTown()
            local id = character.head_frame or 0
            if id ~= appliedId then
                if appliedFrame then appliedFrame:removeFromParentAndCleanup(true) end
                appliedFrame = frameAssets.draw(host, headSlot, frameAssets.row(id), 45, 45, 100)
                appliedId = id
            end
        end
        refreshProfile()

        local menu = host.loadLayout("UI_main_bottom")
        menu:getUIByName("Image_buttonBg"):setVisible(false)
        menu.root:setPositionY(menu.root:getPositionY() - edgeOffset)
        layer:addWidget(menu.root)
        host.checkAssets = function()
            local count = host.bridge("checkBundledAssets", {}, "()I")
            notify("Kiểm tra tài nguyên", count and count > 0 and ("Đã kiểm tra " .. count .. " tệp trong APK.")
                or "Có lỗi khi kiểm tra gói tài nguyên.")
        end
        controls = require("scripts/lobby_controls")(
            host, layer, menu, character, iconPath, notify, armature, design, edgeOffset, {
                serverId = serverId, config = current, hero = hero, musicId = music, avatarPath = iconPath,
                notify = notify, read = profile, refresh = refreshProfile, names = creationNames[outfit.sex == 1 and 1 or 0],
                setHudEffectsHidden = setHudEffectsHidden, refreshTown=refreshTown, tipsSession=tipsSession,
                refreshAppearance = function(nextProfile,returnToTeam) openLobby(nextProfile,returnToTeam) end,
            })
        head:addEvent({Panel_touch = controls.profile, Button_change = function()
            if not host.loading.busy() then userInfo:onButtonChangeHero() end
        end})
        -- MainMoneyInfoItem routes these taps to buyCoinPanel and vipPanel.
        -- No purchase or recharge endpoint is available on the local server.
        local function showBalance(title, field, reason)
            if host.loading.busy() then return end
            local amount = require("scripts/hud_status").currency(character[field], true)
            if amount == "" then notify(title, vi.missing); return end
            notify(title, vi.balance:format(amount,reason))
        end
        resources:addEvent({Image_bg1 = controls.stamina,
            Image_bg2 = function() showBalance(vi.silver, "copper", vi.exchange) end,
            Image_bg3 = function() showBalance(vi.gold, "gold", vi.recharge) end})
        resources:addTouchBeginSoundMap({Image_bg1 = 64, Image_bg2 = 64, Image_bg3 = 64})

        local back = CCLayer:create()
        back:registerScriptKeypadHandler(function(key)
            if key ~= "backClicked" or host.loading.busy() then return end
            if dismissNotice then dismissNotice(); return end
            if not controls.close() then host.restart() end
        end)
        back:setKeypadEnabled(true)
        scene:addChild(back)
        controls.tickProfile()
        scene:runAction(CCRepeatForever:create(CCSequence:createWithTwoActions(
            CCDelayTime:create(1), CCCallFunc:create(controls.tickProfile))))
        show(scene)
        if music then host.playMusic(music) end
        -- Enter the lobby directly. Never advance the tutorial as a side effect.
        if refreshLook then controls.formation() end
        host.log("Local Dev lobby loaded from server profile")
        host.log("Original town protagonist: " .. appearance .. "; portrait: " .. iconPath)
    end

    local function openSavedCharacter()
        local character = profile()
        assert(character.status == "ok", "Creation completed without a character UID")
        prepareLobby()
        openLobby(character)
    end

    local function openCreation()
        atlas("UI_createUser", "createUser_boy.png")
        local scene, layer = sceneWithLayer()

        -- Keep the original scene's layout, edit box, selection events and
        -- submit callback. Substitute local services for its game-server proxies.
        local loginProxy = require("game.modules.login.LoginProxy")
        loginProxy.getUserBeforLogin = openSavedCharacter
        local createModule = "game.modules.createUser.CreateUserProxy"
        package.preload[createModule] = function()
            return {ins = function(self) return self end, manNames = {}, womanNames = {}}
        end
        local createProxy = require(createModule)
        function createProxy:getRandomName(gender, done)
            local choices = {}
            for _, name in ipairs(creationNames[gender]) do choices[#choices + 1] = {name = name} end
            for index = #choices, 2, -1 do
                local swap = math.random(index)
                choices[index], choices[swap] = choices[swap], choices[index]
            end
            if gender == 1 then self.manNames = choices else self.womanNames = choices end
            done()
        end
        function createProxy:createUser(template, name, done)
            host.request("beginCreateCharacter", {template, name}, "(ILjava/lang/String;)Z", function(status)
                host.log("Local Dev character request: " .. tostring(status))
                if status == "created" then
                    host.loading.switch(done, function()
                        message(layer, "Vào Game", "Nhân vật đã lưu trên máy chủ. Hãy vào lại để tải sảnh.")
                    end)
                else
                    local keys = {invalid_char = "createUser_str1", name_used = "createUser_str3", input_length_over = "createUser_2"}
                    g.alertSuspend:showAlert(keys[status] and lang(keys[status]) or "Máy chủ chưa lưu được nhân vật.")
                end
            end, function() g.alertSuspend:showAlert("Không kết nối được máy chủ cục bộ.") end)
        end
        package.preload["game.sprite.spineSprite.HeroSpineSprite"] = function() return {} end
        package.preload["game.sprite.spineSprite.EffectSpineSprite"] = function() return {} end
        package.preload["ui.UIEffectUtil"] = function() return require("scripts/ui/UIEffectUtil") end
        g.assetManager = {addSpriteFrameByName = function() end, loadRes = function(_, path) armature(path) end}
        g.isNewPlayer = true
        g.loginHash = {}
        g.resPathConst.PublicSource = "jsonUI/publicSource/"
        g.guideUIManager = {hideFirstFightUI = function() end}
        g.stat = {sendStat = function() end}
        g.pointConst = {}
        g.soundConst.SOUND_CREATEUSER_DICE = 27
        g.soundConst.SOUND_CREATEUSER_GENDER = 28
        g.soundConst.SOUND_LOGIN_LOGIN = 29
        g.stringUtil = {utfStrLen = function(value) local _, length = value:gsub("[^\128-\193]", ""); return length end}
        g.alertSuspend = {showAlert = function(_, text) message(layer, "Tạo nhân vật", text) end}
        local original = require("scripts/game/modules/createUser/CreateUserScene")
        local creation = setmetatable({
            sceneReady = function() end,
            addWidget = function(_, layout) layer:addWidget(layout.root) end,
        }, {__index = original})
        function creation:initBgEffect()
            local effect = spineNode("effect", "xuanjiangchangjing", "xuanjiangchangjing")
            self.Panel_effect:addNode(effect)
            effect:setAnimation(0, "CHANGJING", true)
        end
        function creation:setHeroImage()
            if self.visual then self.visual:removeFromParentAndCleanup(true) end
            if self.armature2 and not tolua.isnull(self.armature2) and self.armature2:getParent() then
                self.armature2:removeFromParentAndCleanup(true)
            end
            self.armature2 = nil
            local visual = protagonist(self.utid)
            self.visual = visual
            self.Panel_position:addNode(visual)
            local track = visual:setAnimation(0, "ENTRY", false)
            visual:setLuaCompleteListener(track, function() visual:setAnimation(0, "STAND", true) end)
            if self.utid == 1 then self:createBoyTX() else self:createGirlTX() end
            host.playEffect(self.utid == 1 and 1000018 or 1000019)
            host.log("Original protagonist selected: " .. self.utid)
        end
        original.ctor(creation)
        show(scene)
        host.log("Original Cocos character creation loaded")
    end

    local function openPrologue()
        local scene, layer = sceneWithLayer()
        package.preload["ui.LabelTyperDecorate"] = function()
            local typer = require("scripts/ui/LabelTyperDecorate")
            typer.new = function(self)
                local instance = setmetatable({}, {__index = self})
                self.ctor(instance)
                return instance
            end
            typer._startTyper = typer.playTimerAction
            return typer
        end
        string.gfind = string.gfind or string.gmatch
        g.timerManager = {removeTimer = function() end}
        local original = require("scripts/game/modules/story/specialText/StorySpecialTextPanel")
        local panel = setmetatable({
            setBlackBg = function() end,
            addWidget = function(_, layout) layer:addWidget(layout.root) end,
        }, {__index = original})
        local introduction = data.row("dialog", "story_battle", 3)
        local finished = false
        original.ctor(panel, nil, {
            dto = {text = assert(introduction.content):gsub("\\n", "\n"), endDelay = 0},
            cb = function()
                if finished then return end
                finished = true
                local ok, problem = xpcall(openCreation, debug.traceback)
                if not ok then
                    host.log(tostring(problem))
                    message(layer, "Tạo nhân vật", "Chưa thể nạp trọn màn tạo nhân vật gốc.")
                end
            end,
        })
        show(scene)
        host.log("Original prologue story_battle/3 loaded")
    end

    return {enter = function(failed)
        if host.loading.busy() then return end
        host.request("beginProfileRead", {}, "()Z", function(status)
            if status ~= "ok" then failed(); return end
            local ok, character = xpcall(profile, debug.traceback)
            if not ok then host.log(tostring(character)); failed(); return end
            tipsSession = {}
            if character.status == "missing" then
                host.loading.switch(openPrologue, failed)
            else
                host.loading.main(host.loadLayout, prepareLobby, function() openLobby(character) end, failed)
            end
        end, failed)
    end}
end

return flow
