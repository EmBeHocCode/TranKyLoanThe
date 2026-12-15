local data = require("scripts/client_data")

local function bind(host, layer, menu, profile, avatarPath, notify, armature, design, edgeOffset, profileOptions)
    local defaults = CCUserDefault:sharedUserDefault()
    local openPanel

    local function close()
        if openPanel then
            openPanel.root:removeFromParentAndCleanup(true)
            openPanel = nil
        end
    end

    local function layout(name)
        local panel = host.loadLayout(name)
        if host.labels[name] then host.localize(panel.root, host.labels[name]()) end
        return panel
    end

    local function open(name)
        close()
        local panel = layout(name)
        openPanel = panel
        panel.root:setTouchEnabled(true)
        layer:addWidget(panel.root)
        return panel
    end

    local function text(panel, name, value)
        panel:getUIByName(name):setText(tostring(value))
    end

    local function unavailable()
        notify("Chức năng", "Mục này chưa có dữ liệu chơi offline.")
    end

    local function empty(panel, keys, title)
        local function showEmpty() notify(title, "Hồ sơ này chưa có vật phẩm phù hợp.") end
        local callbacks = {}
        for _, key in ipairs(keys) do callbacks[key] = showEmpty end
        panel:addEvent(callbacks)
    end

    local function showHeroes(roster)
        local panel = open("UI_Bag_heroPanel")
        local people = panel:getUIByName("ListView_show")
        local fragments = panel:getUIByName("ListView_show2")
        local visibleCount = 0
        for _, hero in ipairs(roster.heroes) do
            if hero.isMain then
                local cell = layout("UI_Bag_heroCell")
                cell:getUIByName("Image_icon"):loadTexture(avatarPath)
                text(cell, "Label_name", profile.uname)
                text(cell, "Label_level", hero.level)
                cell:getUIByName("Panel_talent"):setVisible(false)
                cell:addEvent({Panel_2 = function() notify(profile.uname, "Nhân vật chính · Lv" .. hero.level) end})
                people:pushBackCustomItem(cell.root)
                visibleCount = visibleCount + 1
            end
        end
        local function tab(isHero)
            people:setVisible(isHero)
            fragments:setVisible(not isHero)
            text(panel, "Label_limitNum1", isHero and visibleCount or 0)
            text(panel, "Label_limitNum2", "")
        end
        tab(true)
        panel:addEvent({Button_back = close, Button_hero = function() tab(true) end,
            Button_heroFragment = function() tab(false) end, Button_addLimit = unavailable})
        empty(panel, {"Button_sweep", "Button_sell", "Button_refinery"}, "Võ tướng")
        host.log("Local Dev roster loaded from server, entries " .. visibleCount)
    end

    local function heroes()
        local function unavailableRoster()
            notify("Võ tướng", "Không đọc được danh sách tướng từ máy chủ.")
        end
        host.request("beginRosterRead", {}, "()Z", function(status)
            if status ~= "ok" then unavailableRoster(); return end
            local payload = host.bridge("roster", {}, "()Ljava/lang/String;")
            local ok, roster = pcall((cjson or require("cjson")).decode, payload)
            if not ok or type(roster) ~= "table" or type(roster.heroes) ~= "table" then
                unavailableRoster()
                return
            end
            showHeroes(roster)
        end, unavailableRoster)
    end

    local function formation()
        CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/heroFormation.plist")
        local panel = open("UI_heroFormation_main")
        local slots = layout("UI_heroFormation_mainItem")
        local icon = slots:getUIByName("Image_slot1")
        local function updateSlot()
            for index = 1, 11 do
                local selected = host.findWidget(slots.root, "Image_select" .. index)
                local badge = host.findWidget(slots.root, "Image_red" .. index)
                if selected then selected:setVisible(index == tonumber(profile.formation_slot)) end
                if badge then badge:setVisible(false) end
            end
            if tonumber(profile.formation_slot) == 1 then icon:loadTexture(avatarPath) end
        end
        updateSlot()
        slots:getUIByName("Image_red"):setVisible(false)
        icon:setTouchEnabled(true)
        slots:addEvent({Image_slot1 = heroes})
        panel:getUIByName("ListView_hero"):pushBackCustomItem(slots.root)
        local function assignStarter()
            host.request("beginSetFormation", {1}, "(I)Z", function(status)
                if status ~= "ok" then
                    notify("Đội hình", "Máy chủ chưa lưu đội hình: " .. tostring(status))
                    return
                end
                local latest = profileOptions.read()
                profile.formation_slot, profile.revision = latest.formation_slot, latest.revision
                if openPanel == panel then updateSlot() end
                host.log("Local Dev formation saved by server")
                notify("Đội hình", "Đã lưu nhân vật chính vào ô đầu.")
            end, function() notify("Đội hình", "Không kết nối được máy chủ cục bộ.") end)
        end
        panel:addEvent({Button_exit = close, Button_lineUp = assignStarter})
        host.log("Local Dev formation loaded, revision " .. tostring(profile.revision))
    end

    local function equipment()
        local panel = open("UI_Bag_ArmPanel")
        local function tab(arm)
            panel:getUIByName("ListView_show"):setVisible(arm)
            panel:getUIByName("ListView_show1"):setVisible(not arm)
        end
        tab(true)
        text(panel, "Label_limitNum1", 0)
        text(panel, "Label_limitNum2", "")
        panel:addEvent({Button_exit = close, Button_arm = function() tab(true) end,
            Button_armFragment = function() tab(false) end, Button_addLimit = unavailable})
        empty(panel, {"Button_compose", "Button_sell", "Button_refinery", "Button_joss"}, "Trang bị")
        host.log("Original equipment bag opened for the starter profile")
    end

    local function campaign()
        local panel = open("UI_cuplicate_choose")
        local chapter = data.row("copy", "copy", 1001)
        text(panel, "Label_name", chapter.name or "Phó bản")
        text(panel, "Label_jindu", "0/10")
        panel:getUIByName("ProgressBar_jindu"):setPercent(0)
        panel:addEvent({Button_back = close, Button_normal = function()
            notify(chapter.name or "Phó bản thường", "Chưa nối logic trận và phần thưởng cho chương này.")
        end, Button_elite = unavailable, Button_daily = unavailable, Button_relax = unavailable,
            Button_pillCopy = unavailable, Button_jointSkillCopy = unavailable, Button_darkGoldCopy = unavailable,
            Button_statueCopy = unavailable, Button_danmu = unavailable})
        host.log("Original campaign selector opened using chapter 1001")
    end

    local function mail()
        local panel = open("UI_Mail")
        local list = panel:getUIByName("ListView_mail")
        local tabs = {"Button_all", "Button_system", "Button_battle", "Button_intimate"}
        local selected = "Button_all"
        local actions = {Button_back = close}
        local function changeTab(key)
            selected = key
            list:removeAllItems()
            for _, name in ipairs(tabs) do
                local filename = name == selected and "public_button_table_selected.png" or "public_button_table.png"
                panel:getUIByName(name):loadTextureNormal("jsonUI/publicSource/button/" .. filename)
            end
        end
        for _, key in ipairs(tabs) do
            panel:getUIByName(key):setTitleOffsetPosition(ccp(2, 5))
            actions[key] = function() changeTab(key) end
        end
        panel:addEvent(actions)
        changeTab(selected)
    end

    local function guideIntro()
        local gate = data.row("smallGame", "smallgame", 1)
        if tonumber(gate.newplayer) ~= 1 then return end
        local config = data.row("smallGame", "smallgame_config", 1)
        package.preload["game.modules.smallGame.enterView.EnterViewProxy"] = function() return {} end
        local original = require("scripts/game/modules/smallGame/enterView/EnterViewMainPanel")
        local panel = open("UI_gofood_intro")
        local key = "tranky.offline.guide.cartoon." .. profile.uid
        local positions = {}
        for index = 1, 4 do
            local pair = data.fields(config["manga_situation" .. index], ",")
            positions["manga_situation" .. index] = {}
            for side = 1, 2 do
                local values = data.fields(pair[side], "|")
                positions["manga_situation" .. index][side] = {tonumber(values[1]), tonumber(values[2])}
            end
        end
        local animation = setmetatable({
            isPlayAct = defaults:getBoolForKey(key) and 1 or 0,
            smallGameConfig = {positions}, Button_back = panel:getUIByName("Button_back"),
            setPlayActState = function(_, state) defaults:setBoolForKey(key, state == 1); defaults:flush() end,
        }, {__index = original})
        for index = 1, 4 do animation["Image_comic" .. index] = panel:getUIByName("Image_comic" .. index) end
        g.guideManager = {register = function() end, unregister = function() end}

        local function stages()
            local selector = open("UI_gofood_chose")
            local list = selector:getUIByName("ListView_item")
            local stage = layout("UI_gofood_chosecell")
            text(stage, "Label_name", gate.name)
            text(stage, "Label_limit", gate.des)
            stage:getUIByName("Image_lock"):setVisible(false)
            stage:getUIByName("Button_start"):setVisible(true)
            stage:addEvent({Button_start = function()
                notify(gate.name, "Phần chơi mini game đang được nối. Tiến độ tân thủ vẫn được giữ.")
            end})
            list:pushBackCustomItem(stage.root)
            selector.root:addTouchEventListener(function(_, event)
                if event == TOUCH_EVENT_ENDED then close() end
            end)
            host.log("Original tutorial stage selector opened")
        end
        panel:addEvent({Button_back = close, Button_more = function() notify(gate.name, gate.des) end, Button_start = stages})
        original.initCartoonPos(animation)
        host.log("Original tutorial introduction opened for incomplete guide")
    end

    local profileMenu = require("scripts/profile_controls")(host, layer, layout, profile, profileOptions)

    local function transition(openFeature)
        return function()
            host.loading.switch(openFeature, function() notify("Tải giao diện", "Chưa thể mở màn hình này.") end)
        end
    end
    local feature = {zhenrong = transition(formation), wujiang = heroes, bigbeibao = equipment,
        fuben = transition(campaign), youjian = mail}
    local function entries(group)
        local row = data.row("function_button", "function_button", group)
        local result = {}
        for index = 1, tonumber(row.button_number) do
            local entry = data.fields(row["button_" .. index], ",")
            if group == 4 or (tonumber(entry[7]) or 1) <= profile.level then result[#result + 1] = entry end
        end
        return result
    end

    local function button(entry, destination, x, y)
        local icon = entry[1]
        local click = feature[entry[3]] or unavailable
        local node = tonumber(entry[4])
        local locked
        if node and node > 0 then
            local ok, requirement = pcall(data.row, "function_node", "function_node", node)
            if ok and (tonumber(requirement.require_lv) or 0) > profile.level then
                locked = "Mở ở cấp " .. requirement.require_lv .. "."
            else
                locked = "Hồ sơ offline chưa có dữ liệu mở tính năng này."
            end
        end
        local widget
        local animated = icon:find("|", 1, true)
        if animated then
            local effect = data.fields(icon, "|")
            armature("main/" .. effect[1])
            widget = Layout:create()
            local size = entry[3] == "fuben" and 130 or 88
            widget:setSize(CCSizeMake(size, size))
            local model = assert(CCArmature:create(effect[1]))
            model:setPosition(ccp(tonumber(effect[7]), tonumber(effect[8])))
            model:setAnchorPoint(ccp(0, 0))
            if tonumber(effect[9]) then model:setScale(tonumber(effect[9])) end
            widget:addNode(model)
            if not locked then
                local animation = model:getAnimation()
                local speed, delay = tonumber(effect[6]) or 0, tonumber(effect[5]) or 0
                if speed > 0 then animation:setSpeedScale(speed) end
                if delay > 0 then
                    animation:setMovementEventCallFunc(function(_, event)
                        if event ~= 1 and event ~= 2 then return end
                        animation:stop()
                        model:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(delay),
                            CCCallFunc:create(function() animation:playWithIndex(0) end)))
                    end)
                end
                animation:playWithIndex(0)
            end
            local word = ImageView:create()
            word:loadTexture("jsonUI/uiSource/main/word/" .. effect[2])
            word:setAnchorPoint(ccp(0, 0))
            word:setPosition(ccp(tonumber(effect[3]), tonumber(effect[4])))
            widget:addChild(word)
        else
            widget = Button:create()
            local filename = "jsonUI/publicSource/main_button/" .. icon
            widget:loadTextures(filename, filename, "")
            widget:setScale(0.8)
        end
        widget:setPosition(ccp(x, y))
        widget:setAnchorPoint(ccp(0.5, 0))
        widget:setTouchEnabled(true)
        widget:addTouchEventListener(function(_, event)
            if event == TOUCH_EVENT_BEGAN then
                host.playEffect(tonumber(entry[5]))
                if not animated and not locked then widget:setScale(0.7) end
            elseif event == TOUCH_EVENT_ENDED or event == TOUCH_EVENT_CANCELED then
                if not animated then widget:setScale(0.8) end
                if event == TOUCH_EVENT_ENDED then
                    if locked then notify("Tính năng", locked) else click() end
                end
            end
        end)
        destination:addChild(widget)
    end

    local bar = menu:getUIByName("Image_btnBg")
    for i, entry in ipairs(entries(1)) do button(entry, bar, 50 + 95 * (i - 1), 10) end
    for i, entry in ipairs(entries(6)) do button(entry, bar, 1090 - 95 * (i - 1), 10) end
    for i, entry in ipairs(entries(4)) do
        button(entry, bar, 50, 400 + 2 * edgeOffset - 95 * (i - 1))
    end
    local more = menu:getUIByName("Image_buttonBg")
    local extra = entries(5)
    local rows = math.ceil(#extra / 8)
    more:setSize(CCSizeMake(100 * math.min(#extra, 8) + 50, 20 + rows * 110))
    for i, entry in ipairs(extra) do
        button(entry, more, 70 + 100 * ((i - 1) % 8), 40 + rows * 100 - math.ceil(i / 8) * 110)
    end
    local plus = menu:getUIByName("Image_plus")
    plus:setScale(0.8)
    local outside = menu:getUIByName("Panel_mask")
    outside:setSize(design)
    outside:setPositionY(outside:getPositionY() + edgeOffset)
    local moreOpen = false
    local function displayMore(visible)
        moreOpen = visible
        outside:setTouchEnabled(visible)
        if visible then more:setVisible(true) end
        plus:stopAllActions()
        more:stopAllActions()
        plus:runAction(CCRotateTo:create(0.1, visible and 45 or 0))
        if visible then
            more:setScaleX(0.01)
            more:runAction(CCScaleTo:create(0.1, 1, 1))
        else
            more:runAction(CCSequence:createWithTwoActions(CCScaleTo:create(0.1, 0.01, 1),
                CCCallFunc:create(function() more:setVisible(false) end)))
        end
    end
    outside:setTouchEnabled(false)
    menu:addEvent({
        Panel_more = function() displayMore(not moreOpen) end,
        Panel_mask = function() displayMore(false) end,
        Button_chat = unavailable,
    })

    -- Both nodes are present in MainScene. ActivityMenu hides the expansion
    -- control for an empty activity list, and NewMoreBtn starts hidden.
    local activity = layout("UI_main_flex")
    activity.root:setPosition(ccp(1050, 330 + edgeOffset))
    activity.root:setVisible(false)
    layer:addWidget(activity.root)
    local timedGift = layout("UI_main_more")
    timedGift.root:setVisible(false)
    layer:addWidget(timedGift.root)

    return {close = function()
            if profileMenu.close() then return true end
            if openPanel then close(); return true end
            if moreOpen then displayMore(false); return true end
        end,
        profile = function() close(); profileMenu.show() end,
        stamina = profileMenu.stamina, tickProfile = profileMenu.tick,
        formation = feature.zhenrong, equipment = equipment, unavailable = unavailable,
        resumeGuide = function()
            local ok, problem = xpcall(guideIntro, debug.traceback)
            if not ok then close(); host.log("Tutorial introduction: " .. tostring(problem)) end
        end}
end

return bind
