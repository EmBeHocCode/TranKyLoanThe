local describeHero = require("scripts/hero_view")
local controllers = require("scripts/controller")

local function bind(host, open, layout, closePanel, profile, avatarPath, notify, showHeroes, unavailable, syncProfile)
    local controller = controllers()
    local choice = controller("HeroChoosePanel")
    local item = controller("HeroChooseItem")
    local board, chooser
    local generation = 0

    local function decode(method)
        local payload = host.bridge(method, {}, "()Ljava/lang/String;")
        local ok, value = pcall((cjson or require("cjson")).decode, payload)
        if ok and type(value) == "table" then return value end
    end

    local function dismiss()
        if not chooser then return false end
        chooser.root:removeFromParentAndCleanup(true)
        chooser = nil
        return true
    end

    local function reset()
        dismiss()
        board = nil
        generation = generation + 1
    end

    local function message(value)
        notify("Đội hình", value)
    end

    local function readFailed()
        message("Không đọc được đội hình từ máy chủ cục bộ.")
    end

    local function changeFailed(status)
        local messages = {
            stale_profile = "Đội hình đã thay đổi. Đang tải lại dữ liệu.",
            formation_changed = "Đội hình đã thay đổi. Đang tải lại dữ liệu.",
            slot_locked = "Ô đội hình này còn khóa.",
            formation_duplicate_prototype = "Đội hình đã có cùng loại tướng.",
            unequip_required = "Cần tháo trang bị trước khi rút hoặc thay tướng.",
            discharge_level_limit = "Chưa đạt cấp rút tướng.",
        }
        message(messages[status] or "Máy chủ chưa xác nhận thay đổi đội hình.")
    end

    local function configure(snapshot, roster)
        if not snapshot or not roster or type(snapshot.revision) ~= "string"
            or type(snapshot.slots) ~= "table" or #snapshot.slots ~= 6 or type(roster.heroes) ~= "table" then
            return
        end
        local heroes = {}
        for _, hero in ipairs(roster.heroes) do
            if type(hero.id) ~= "string" or type(hero.templateId) ~= "number" or type(hero.level) ~= "number" then return end
            local name, portrait, prototype, quality, qualification = describeHero(hero, profile, avatarPath)
            heroes[hero.id] = {id = hero.id, name = name, portrait = portrait, prototype = prototype,
                level = hero.level, isMain = hero.isMain, quality = quality, evolve = hero.evolveStep,
                qualification = qualification}
        end
        for index, slot in ipairs(snapshot.slots) do
            if slot.slot ~= index or type(slot.unlocked) ~= "boolean" or type(slot.requiredLevel) ~= "number" then return end
            if type(slot.heroId) == "string" then
                local hero = heroes[slot.heroId]
                if not hero or hero.slot or (index == 1) ~= hero.isMain then return end
                hero.slot = index
            end
        end
        return heroes
    end

    local function selectCandidates(heroes, target, canReplace)
        local idle, deployed = {}, {}
        local prototypes = {}
        for _, entry in pairs(heroes) do
            if entry.slot and entry.prototype then prototypes[entry.prototype] = true end
        end
        local occupant = heroes[target.heroId]
        for _, entry in pairs(heroes) do
            if not entry.isMain and entry.id ~= target.heroId then
                if not entry.slot and (not occupant or canReplace) and
                    (not entry.prototype or not prototypes[entry.prototype]
                        or (occupant and occupant.prototype == entry.prototype)) then
                    idle[#idle + 1] = entry
                elseif occupant and entry.slot and entry.slot > 1
                    and (not entry.prototype or entry.prototype ~= occupant.prototype) then
                    deployed[#deployed + 1] = entry
                end
            end
        end
        -- HeroUtil.sortHeroInfo compares union count first. This client has no
        -- verified union projection, so only apply the available sort keys.
        local function compare(a, b)
            if (a.quality or 0) ~= (b.quality or 0) then return (a.quality or 0) > (b.quality or 0) end
            if (a.evolve or 0) ~= (b.evolve or 0) then return (a.evolve or 0) > (b.evolve or 0) end
            if a.level ~= b.level then return a.level > b.level end
            if #a.id ~= #b.id then return #a.id > #b.id end
            return a.id > b.id
        end
        table.sort(idle, compare)
        table.sort(deployed, compare)
        return idle, deployed
    end

    local load, render
    local function chooseHero(snapshot, slot, hero)
        local current = board
        local activeChooser = chooser
        local function finished(status)
            if board ~= current or chooser ~= activeChooser then return end
            local refresh = status == "ok" or status == "stale_profile" or status == "formation_changed"
            if status ~= "ok" then changeFailed(status) end
            if refresh then dismiss(); load(slot.slot, false) end
        end
        local proxy = {
            transHeroPos = function(_, target, source)
                host.request("beginSwapHeroes", {target, source, slot.heroId, hero.id, snapshot.revision},
                    "(IILjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z", finished, readFailed)
            end,
            sendSetHero2PositionRequest = function(_, target, id)
                local expected = type(slot.heroId) == "string" and slot.heroId or ""
                host.request("beginPlaceHero", {target, id, snapshot.revision, expected},
                    "(ILjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z", finished, readFailed)
            end,
        }
        choice.onItemButtonTouch({type = choice.TYPE_ON_FORMATION, pos = slot.slot, proxy = proxy},
            {hid = hero.id, formationPos = hero.slot}, {isOnFormation = function() return hero.slot ~= nil end})
    end

    local function showChooser(snapshot, slot, heroes)
        dismiss()
        local panel = layout("UI_heroFormation_choose")
        chooser = panel
        panel.root:setTouchEnabled(true)
        panel:getUIByName("Label_title"):setText("Chọn võ tướng")
        panel:addEvent({Panel_2 = dismiss})
        board.root:addChild(panel.root, 10)

        local list = panel:getUIByName("ListView_14")
        local function group(title, entries)
            local heading = layout("UI_heroFormation_armChooseItem_title")
            heading:getUIByName("Label_title"):setText(title)
            list:pushBackCustomItem(heading.root)

            local row
            for index, entry in ipairs(entries) do
                if index % 2 == 1 then
                    row = Layout:create()
                    row:setSize(CCSizeMake(930, 140))
                    list:pushBackCustomItem(row)
                end
                local cell = layout("UI_heroFormation_chooseItem")
                local column = (index - 1) % 2
                cell.root:setAnchorPoint(ccp(0, 0))
                cell.root:setPosition(ccp(column * 465, 0))
                cell:getUIByName("Label_name"):setText(entry.evolve and entry.evolve > 0
                    and (entry.name .. " +" .. entry.evolve) or entry.name)
                cell:getUIByName("Label_level"):setText("Lv." .. entry.level)
                for _, name in ipairs({"Label_bind", "Label_aura", "Label_upgrade_level"}) do
                    cell:getUIByName(name):setVisible(false)
                end
                local frame = cell:getUIByName("Image_frame")
                if entry.portrait then frame:loadTexture(entry.portrait) end
                frame:setTouchEnabled(true)
                local title = entry.slot and "Đổi ô" or (type(slot.heroId) == "string" and "Thay tướng" or "Ra trận")
                cell:getUIByName("Button_in"):setTitleText(title)
                cell:addEvent(item.createEventTable({
                    onButtonCallback = function() chooseHero(snapshot, slot, entry) end, onTouchIcon = unavailable}))
                cell:addTouchBeginSoundMap(item.createTabSound())
                row:addChild(cell.root)
            end
        end
        local idle, deployed = selectCandidates(heroes, slot, snapshot.canReplace == true)
        if #idle > 0 then group("Chưa ra trận", idle) end
        if #deployed > 0 then group("Đã ra trận", deployed) end
        if #idle + #deployed == 0 then
            group(type(slot.heroId) == "string" and "Chưa có tướng để đổi ô" or "Chưa có tướng để ra trận", {})
        end
    end

    local function detail(parent, hero, snapshot, slot, heroes)
        dismiss()
        local tabs = require("scripts/ui/TabButtonList")
        local environment = {priceTypeConst=controller("PriceTypeConst"),
            guideManager={nextStep=function() end}}
        local modules = controllers({["ui.TabButtonList"]={new=function()
            return setmetatable({_playTouchBeginSound=function() host.playEffect(5) end},{__index=tabs})
        end}}, {g=setmetatable(environment,{__index=g})})
        local base = modules("HeroDetailPanel")
        local panel = layout("UI_heroDetail_main")
        chooser = panel
        panel.root:setTouchEnabled(true)
        parent.root:addChild(panel.root,10)
        local function field(key) return panel:getUIByName(key) end
        field("Label_name"):setText(hero.name)
        field("Label_levelValue"):setText(tostring(hero.level))
        field("Label_ziZhiValue"):setText(tostring(hero.qualification or ""))
        field("Button_change"):setVisible(slot ~= nil and not hero.isMain)
        field("Button_takeOff"):setVisible(slot ~= nil and not hero.isMain)
        for _, key in ipairs({"Image_level_redpoint","Image_jinjie_redpoint","Image_jiangxing_redpoint",
            "Image_bg_star","Image_zhanli","Image_country","Image_career","Button_hero"}) do
            local node = host.findWidget(panel.root,key)
            if node then node:setVisible(false) end
        end
        local levelPanel
        local function checkLevel()
            if hero.isMain then unavailable(); return end
            host.request("beginLevelCheck",{hero.id},"(Ljava/lang/String;)Z",function(status)
                if chooser ~= panel then return end
                if status ~= "ok" then unavailable(); return end
                local result = decode("levelCheck")
                if not result or type(result.level) ~= "number" or type(result.limit) ~= "number" then
                    readFailed(); return
                end
                if not levelPanel then
                    levelPanel = layout("UI_heroDetail_levelUpBg")
                    local adapter = modules("HeroLvUpUIAdapter")
                    local events = adapter.createEventTable({onButtonAuto=unavailable,
                        onButtonLvUp=unavailable,onTouchSlot=unavailable})
                    levelPanel:addEvent(events)
                    levelPanel:addTouchBeginSoundMap(adapter.createTabSound())
                    panel.root:addChild(levelPanel.root)
                    levelPanel:getUIByName("ProgressBar_7"):setVisible(false)
                    for i=1,4 do
                        for _, key in ipairs({"Label_attrName","Label_attr","Label_attrAdd","Image_plus"}) do
                            levelPanel:getUIByName(key..i):setVisible(false)
                        end
                    end
                end
                levelPanel.root:setVisible(true)
                levelPanel:getUIByName("Label_level"):setText(result.level .. "/" .. result.limit)
                local known = type(result.expNeeded)=="number" and type(result.expHeld)=="number"
                levelPanel:getUIByName("Label_exp"):setText(known and
                    ("EXP vật phẩm " .. result.expHeld .. " / cần " .. result.expNeeded) or "Đã đạt giới hạn cấp")
            end,readFailed)
        end
        local state = {panel=panel, type=slot and base.TYPE_FORMATION or base.TYPE_DEFAULT,
            setTabBtnListVisible=function() end}
        function state:_tabBtnsHandler(page)
            if levelPanel then levelPanel.root:setVisible(false) end
            if page == base.PAGE_LEVELUP then checkLevel()
            elseif page ~= base.PAGE_INFO then unavailable() end
        end
        function state:onButtonChange()
            if slot and not hero.isMain then showChooser(snapshot,slot,heroes) end
        end
        function state:onButtonTakeOff()
            if not slot or hero.isMain then return end
            if type(snapshot.dischargeLevel) ~= "number" or type(profile.level) ~= "number" then unavailable(); return end
            if profile.level < snapshot.dischargeLevel then
                message("Rút tướng mở ở cấp " .. snapshot.dischargeLevel .. "."); return
            end
            host.request("beginRemoveHero",{slot.slot,hero.id,snapshot.revision},
                "(ILjava/lang/String;Ljava/lang/String;)Z",function(status)
                    if chooser ~= panel then return end
                    if status ~= "ok" then changeFailed(status) end
                    if status == "ok" or status == "stale_profile" or status == "formation_changed" then
                        dismiss(); load(slot.slot,false)
                    end
                end,readFailed)
        end
        local actions = base.createEventTable(state)
        for key in pairs(actions) do
            if key ~= "Button_change" and key ~= "Button_takeOff" then actions[key] = unavailable end
        end
        actions.Button_back = dismiss
        panel:addEvent(actions)
        panel:addTouchBeginSoundMap(base.createTabSound())
        base.initTabButtons(state,base.PAGE_INFO)
    end

    local function assignStarter(snapshot)
        local current = board
        host.request("beginSetFormation", {1, snapshot.revision}, "(ILjava/lang/String;)Z", function(status)
            if board ~= current then return end
            if status ~= "ok" then changeFailed(status) end
            if status == "ok" or status == "stale_profile" then load(1, false) end
        end, readFailed)
    end

    render = function(snapshot, heroes, selected, enterSlot)
        CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/heroFormation.plist")
        local panel = open("UI_heroFormation_main")
        board = panel
        local slots = layout("UI_heroFormation_mainItem")
        local callbacks = {}
        for index = 1, 11 do
            local badge = host.findWidget(slots.root, "Image_red" .. index)
            if badge then badge:setVisible(false) end
            slots:getUIByName("Image_select" .. index):setVisible(index == selected)
            local icon = slots:getUIByName("Image_slot" .. index)
            icon:setTouchEnabled(true)
            local slot = snapshot.slots[index]
            local hero = slot and heroes[slot.heroId]
            if hero and hero.portrait then icon:loadTexture(hero.portrait) end
            if slot and not slot.unlocked then
                local lock = layout("UI_heroFormation_unionLock")
                lock:getUIByName("Label_level"):setText("Mở Lv" .. slot.requiredLevel)
                lock.root:setTouchEnabled(false)
                lock.root:setAnchorPoint(ccp(0.5, 0.5))
                local size = icon:getSize()
                lock.root:setPosition(ccp(size.width / 2, size.height / 2))
                icon:addChild(lock.root)
            end
            callbacks["Image_slot" .. index] = function()
                if chooser then return end
                if not slot then unavailable()
                elseif not slot.unlocked then message("Ô này mở ở cấp " .. slot.requiredLevel .. ".")
                elseif index == 1 then
                    if hero then showHeroes() else assignStarter(snapshot) end
                elseif hero then detail(board,hero,snapshot,slot,heroes)
                else showChooser(snapshot, slot, heroes) end
            end
        end
        slots:getUIByName("Image_red"):setVisible(false)
        slots:addEvent(callbacks)
        panel:getUIByName("ListView_hero"):pushBackCustomItem(slots.root)
        panel:addEvent({Button_exit = closePanel, Button_lineUp = function()
            if not chooser then
                message("Bố trận và trận pháp chưa có phần xử lý trên máy chủ cục bộ.")
            end
        end})
        if enterSlot and selected and selected > 1 then
            local slot = snapshot.slots[selected]
            if slot and slot.unlocked then showChooser(snapshot,slot,heroes)
            elseif slot then callbacks["Image_slot" .. selected]() end
        end
    end

    load = function(selected, enterSlot)
        local requested = generation
        host.request("beginFormationRead", {}, "()Z", function(status)
            if requested ~= generation then return end
            if status ~= "ok" then readFailed(); return end
            local snapshot, roster = decode("formationBoard"), decode("roster")
            if syncProfile and not syncProfile() then readFailed(); return end
            local heroes = configure(snapshot, roster)
            if not heroes then readFailed(); return end
            local function show()
                if requested == generation then render(snapshot, heroes, selected or 1, enterSlot) end
            end
            if not board and host.loading then host.loading.switch(show, readFailed) else show() end
        end, readFailed)
    end

    return {open = function(slot) load(slot, slot ~= nil) end, dismiss = dismiss, reset = reset,
        inspect = function(parent,hero)
            local name, _, _, _, qualification = describeHero(hero,profile,avatarPath)
            detail(parent,{id=hero.id,name=name,level=hero.level,isMain=hero.isMain,qualification=qualification})
        end}
end

return bind
