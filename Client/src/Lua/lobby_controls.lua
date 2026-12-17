local data = require("scripts/client_data")
local describeHero = require("scripts/hero_view")

local function bind(host, layer, menu, profile, avatarPath, notify, armature, design, edgeOffset, profileOptions)
    local defaults = CCUserDefault:sharedUserDefault()
    local openPanel
    local formation, assets, heroes, heroShop
    local tabMethods = require("scripts/ui/TabButtonList")
    local controller = require("scripts/controller")({["ui.TabButtonList"] = {new = function()
        return setmetatable({_playTouchBeginSound = function() host.playEffect(5) end}, {__index = tabMethods})
    end}}, {g = setmetatable({
        menuConst = {MAIN_MENU_BIG_BAG = "bigbeibao", MAIN_MENU_CHOUKA = "chouka",
            MAIN_MENU_KUAFUZHENGBA = "kuafuzhengba"},
        resPathConst = {PublicSource = "jsonUI/publicSource/"},
    }, {__index = g})})
    local mainMenu = controller("MainMenu")
    local bagPopup
    local recruitPopup
    local crossPopup
    local tips
    local outside = menu:getUIByName("Panel_mask")
    local more = menu:getUIByName("Image_buttonBg")
    local moreOpen, rotating, displayMore = false, false, nil
    local menuGeneration = 0

    local function closeRecruit(animate)
        local popup = recruitPopup
        if not popup then return false end
        if animate and popup.closing then return true end
        popup.closing = true
        local bg = popup.simg_bg
        bg:stopAllActions()
        local function remove()
            if recruitPopup ~= popup then return end
            recruitPopup = nil
            bg:removeFromParentAndCleanup(true)
            popup.mask:removeFromParentAndCleanup(true)
        end
        -- The baseline close path constructs fresh SDK-dependent menu buttons.
        -- Dispose only the nodes this adapter owns, with the same exit transition.
        if animate then
            bg:runAction(CCSequence:createWithTwoActions(CCScaleBy:create(popup.duration, 0.1, 1),
                CCCallFunc:create(remove)))
        else remove() end
        return true
    end

    local function closeBag()
        if not bagPopup then return false end
        if bagPopup.isPalyBag then
            bagPopup.simg_bg:stopAllActions()
            bagPopup.isPalyBag = false
        end
        mainMenu.closeBagSecondaryList(bagPopup)
        bagPopup = nil
        outside:setTouchEnabled(false)
        return true
    end

    local function closeCross()
        local popup = crossPopup
        if not popup then return false end
        crossPopup = nil
        if popup.img_bg then popup.img_bg:removeFromParentAndCleanup(true) end
        if popup.mask then popup.mask:removeFromParentAndCleanup(true) end
        return true
    end

    local function dismissSecondary()
        if tips and tips.close() then return true end
        if closeCross() or closeRecruit(true) or closeBag() then return true end
        if moreOpen then displayMore(false); return true end
        return false
    end

    local function close()
        if tips then tips.close() end
        closeCross()
        closeRecruit()
        closeBag()
        if moreOpen then displayMore(false) end
        if heroShop then heroShop.dismiss(true) end
        if assets then assets.dismiss() end
        if formation then formation.reset() end
        if openPanel then
            if openPanel.dismissReward then openPanel.dismissReward() end
            openPanel.root:removeFromParentAndCleanup(true)
            openPanel = nil
            if profileOptions.refreshTown then profileOptions.refreshTown() end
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

    local refreshMenu
    local refreshProfile=profileOptions.refresh
    profileOptions.refresh=function()
        refreshProfile()
        if refreshMenu then refreshMenu() end
        if tips then tips.tick() end
    end

    local function sync()
        local ok, value = pcall(profileOptions.read)
        if not ok or value.status ~= "ok" or value.uid ~= profile.uid then return false end
        -- A missing schedule must invalidate old open nodes, even at the same level.
        -- The town scene owns its motion, portrait, name list and hit boxes.
        -- A different protagonist needs a fresh scene, never a mixed snapshot.
        if profile.utid and value.utid~=profile.utid then return false end
        if profile.defaultAppearance and value.defaultAppearance==nil then return false end
        if value.defaultAppearance~=nil then
            local ok,look=pcall(function()
                local row=require("scripts/client_data").row("hero","hero",value.utid)
                return require("scripts/hero_models").defaultFashion(row,value.utid,value)
            end)
            if not ok or not look then return false end
        end
        if profile.wardrobe and not value.wardrobe then return false end
        if profile.wardrobe and value.wardrobe.serverTime==profile.wardrobe.serverTime then
            value.wardrobe.observedAt=profile.wardrobe.observedAt
        end
        profile.wardrobe=value.wardrobe
        profile.defaultAppearance=value.defaultAppearance
        profile.levelUnlocks=value.levelUnlocks
        -- Snapshots may omit a previously available team total. Never retain it.
        if value.execution_server_time==profile.execution_server_time and profile.execution_observed_at then
            value.execution_observed_at=profile.execution_observed_at
        end
        profile.execution_revision=value.execution_revision
        profile.execution_server_time=value.execution_server_time
        profile.execution_observed_at=value.execution_observed_at
        profile.fc=value.fc
        for key, field in pairs(value) do profile[key] = field end
        -- Optional properties are absent from pairs() when a new snapshot
        -- revokes them. The two fields have independent server contracts.
        profile.vip=type(value.vip)=="number" and value.vip or nil
        profile.rebelReminder=type(value.rebelReminder)=="table" and value.rebelReminder or nil
        profileOptions.refresh()
        return true
    end

    local feature
    local function jump(key)
        if not feature or not feature[key] then unavailable(); return false end
        feature[key]()
        return true
    end
    assets = require("scripts/owned_assets")(host, controller, layout, open, close, notify, unavailable,
        function(panel) return panel == openPanel end, sync, profile, profileOptions.config, jump)

    heroShop=require("scripts/hero_shop")(host,layout,profile,notify,function() return openPanel end,sync)
    local function showHeroes(roster,reopenFragments)
        local panel = open("UI_Bag_heroPanel")
        panel.heroRoster=roster
        local soul = controller("BagSoulPanel")
        local colours = controller("QualityColourConst")
        local people = panel:getUIByName("ListView_show")
        local fragments = panel:getUIByName("ListView_show2")
        local function onTab(list)
            return openPanel==panel and list:isVisible()
        end
        local bag = controller("BagConsts")
        local columns = bag.ROW_HAS_NUM
        local emptyView
        local row
        people:setItemsMargin(5)
        for index, hero in ipairs(roster.heroes) do
            local column = (index - 1) % columns
            if column == 0 then
                row = Layout:create()
                row:setSize(CCSizeMake(columns * 460 + (columns - 1) * 8, 133))
                people:pushBackCustomItem(row)
            end
            local name, portrait, _, _, _, resourceKey = describeHero(hero, profile, avatarPath)
            local cell = layout("UI_Bag_heroCell")
            local icon=cell:getUIByName("Image_icon")
            if portrait and not require("scripts/content_assets").load(icon,resourceKey,"roster") then
                icon:loadTexture(portrait)
            end
            local step = tonumber(hero.evolveStep) or 0
            text(cell, "Label_name", step > 0 and (name .. "+" .. step) or name)
            text(cell, "Label_level", hero.level)
            local ok, record = pcall(data.row, "hero", "hero", hero.templateId)
            local qualification = ok and tonumber(record.qualification)
            cell:getUIByName("Panel_talent"):setVisible(qualification ~= nil)
            if qualification then text(cell, "Label_talentNum", qualification) end
            local quality = ok and tonumber(record.init_quality)
            if quality and colours.colourTable[quality] then
                cell:getUIByName("Label_name"):setColor(ccc3(colours.getColourByQualityId(quality)))
            end
            local status = cell:getUIByName("Image_inTeam")
            status:setVisible(type(hero.slot) == "number")
            if type(hero.slot) == "number" then status:loadTexture("gameImage/heroBag/yishangzhen.png") end
            -- The 4199 cell has no Image_grow target for the legacy event.
            cell:addEvent({Panel_2 = function()
                if onTab(people) and not (panel.recycleActive and panel.recycleActive()) then
                    formation.inspect(panel,hero,heroes,roster.heroes)
                end
            end})
            cell.root:setAnchorPoint(ccp(0, 0))
            cell.root:setPosition(ccp(column * 468, 0))
            row:addChild(cell.root)
        end
        local tabs = setmetatable({btnSoul = panel:getUIByName("Button_hero"),
            btnSoulFragment = panel:getUIByName("Button_heroFragment")}, {__index = soul})
        local bagData={}
        local pointController=require("scripts/controller")(nil,{g={
            resPathConst={PublicSource="jsonUI/publicSource/"},mainData={bagData=bagData}},CCPoint=ccp})
        local pointState={btnSoulFragment=tabs.btnSoulFragment,
            createRedIcon=pointController("BaseBagPanel").createRedIcon}
        local function setPoint(value)
            if openPanel~=panel or type(value)~="boolean" then return end
            function bagData:checkSoulPoint() return value end
            pointController("BagSoulPanel").updateRedPoint(pointState)
        end
        local labelCount=panel:getUIByName("Label_limitNum1")
        for _,name in ipairs({"Label_limit","Label_limitNum1","Label_limitNum2"}) do
            g.util.addLabelStroke(panel:getUIByName(name),ccc3(0,0,0))
        end
        function tabs:updateGridStatus()
            text(panel, "Label_limitNum1", #roster.heroes)
            text(panel, "Label_limitNum2", type(roster.heroCapacity)=="number" and ("/"..roster.heroCapacity) or "")
            if type(roster.heroCapacity)=="number" then
                labelCount:setColor(#roster.heroes<roster.heroCapacity and ccc3(0x42,0xcd,0x46) or ccc3(0xdc,0x37,0x37))
            end
        end
        local function sweepOpen()
            local level=tonumber(profileOptions.config.hero_sweep_all_openLv)
            return level~=nil and profile.level>=level
        end
        local function enable(node,shown)
            node:setVisible(shown)
            node:setTouchEnabled(shown)
        end
        function tabs:onBtnCallback()
            if openPanel~=panel then return end
            if heroShop.active() then return end
            if panel.dismissRecycle then while panel.dismissRecycle() do end end
            if panel.dismissSale then panel.dismissSale(true) end
            if panel.dismissSweep then panel.dismissSweep(true) end
            if emptyView then emptyView.root:removeFromParentAndCleanup(true); emptyView=nil end
            local isHero = self.tabButtons.currentBtn == self.btnSoul
            enable(people,isHero)
            enable(fragments,not isHero)
            enable(panel:getUIByName("Panel_openGrid"),isHero)
            enable(panel:getUIByName("Button_refinery"),isHero)
            enable(panel:getUIByName("Button_addLimit"),isHero)
            enable(panel:getUIByName("Button_sell"),not isHero)
            enable(panel:getUIByName("Button_sweep"),not isHero and sweepOpen())
            local function showEmpty(list,tag)
                emptyView=assets.emptyBag(panel,tag,function(view)
                    return emptyView==view and onTab(list) and not panel.dismissSale
                        and not (panel.sweepActive and panel.sweepActive())
                        and not (panel.recycleActive and panel.recycleActive())
                end)
            end
            if isHero and #roster.heroes==0 then
                showEmpty(people,bag.BUTTONSOUL)
            elseif not isHero then
                assets.souls(panel,fragments,function()
                    if openPanel==panel then heroes(onTab(fragments)) end
                end,function()
                    showEmpty(fragments,bag.BUTTONSOULFRAGMENT)
                end,setPoint)
            end
        end
        tabs:initBtnInfo()
        if reopenFragments then tabs.tabButtons:setDefaultSelect(tabs.btnSoulFragment) end
        tabs:onBtnCallback()
        local function canSweep() return not panel.dismissSale and onTab(fragments) and sweepOpen() end
        local function sweep()
            if not canSweep() then return end
            if not panel.openSweep then
                panel.openSweep,panel.dismissSweep,panel.sweepActive=
                    require("scripts/hero_fragment_sweep")(host,panel,layout,canSweep,notify,profile)
            end
            panel.openSweep()
        end
        local actions = soul.createTabEvent({refinery = unavailable, onButtonSweep = sweep,
            openGrid=function() if onTab(people) then assets.expand(panel,"hero",heroes) end end})
        actions.Button_refinery=function()
            if not onTab(people) then return end
            if not panel.openRecycle then
                panel.openRecycle,panel.dismissRecycle,panel.recycleActive=require("scripts/hero_recycle")(
                    host,panel,layout,function() return onTab(people) end,notify,profile,profileOptions.config,roster,avatarPath,heroShop)
            end
            panel.openRecycle()
        end
        actions.Button_sell=function()
            local function active() return onTab(fragments) and not (panel.sweepActive and panel.sweepActive()) end
            if active() then require("scripts/item_sales").openFragments(host,panel,layout,active,notify) end
        end
        -- The tutorial service is not mounted in gameplay. Do not advance it on close.
        actions.Button_back = function()
            if openPanel~=panel then return end
            if panel.dismissRecycle and panel.dismissRecycle() then return end
            if panel.dismissSale and panel.dismissSale() then return end
            if not (panel.dismissSweep and panel.dismissSweep()) then close() end
        end
        panel:addEvent(actions)
        panel:addTouchBeginSoundMap(soul.createTabSound())
        host.log("Local Dev roster loaded from server, entries " .. #roster.heroes)
    end

    heroes = function(reopenFragments)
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
            local function failed() close(); unavailableRoster() end
            if reopenFragments==true then
                -- A compose refresh stays on this screen. Calling beginAssetsRead
                -- under the scene switch would be dropped by entry.request.
                local shown,reason=pcall(showHeroes,roster,true)
                if not shown then host.log(tostring(reason)); failed() end
            else
                host.loading.switch(function() showHeroes(roster,false) end,failed)
            end
        end, unavailableRoster)
    end

    formation = require("scripts/formation_controls")(
        host, open, layout, close, profile, avatarPath, notify, unavailable, sync, jump,
        function()
            if not sync() then return false end
            close()
            profileOptions.refreshAppearance(profile,true)
            return true
        end)

    local equipment = assets.equipment

    local campaignFormation
    local function campaign()
        require("scripts/campaign").open(host,layout,open,close,function(panel) return openPanel==panel end,
            profile,notify,unavailable,sync,nil,campaignFormation)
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

    local selector=require("scripts/lobby_menu")(profile)
    local items = require("scripts/item_bag")(host, open, layout, close, notify, unavailable, profileOptions.config, assets,
        function(panel) return panel==openPanel end,sync,profile,jump,selector.gate,selector.entries,heroShop)
    feature = {beibao = items, zhenrong = formation.open, wujiang = heroes, zhuangbeibeibao = equipment,
        fuben = campaign, youjian = mail}
    feature.huodong = require("scripts/growth_rewards")(host,open,layout,close,
        function(panel) return panel==openPanel end,sync,notify,profile)
    local entries=selector.entries

    local toggleBag, toggleRecruit, openCross
    local function button(entry, destination, x, y, popup)
        local generation = menuGeneration
        local icon = entry[1]
        local widget
        local click = feature[entry[3]] or unavailable
        if entry[3] == "bigbeibao" then click = function() toggleBag(widget) end end
        if entry[3] == "kuafuzhengba" then click = function() openCross(widget) end end
        if entry[3] == "chouka" then
            click = function()
                if selector.secondary(entry) then toggleRecruit(destination, widget)
                else feature.jiuguan() end
            end
        end
        local node = tonumber(entry[4])
        local locked
        if node and node > 0 then
            local allowed,level=selector.gate(node)
            if allowed==false then
                locked="Mở ở cấp " .. level .. "."
            elseif not allowed then
                locked="Chưa xác minh điều kiện mở tính năng này trên máy chủ."
            end
        end
        if entry[3]=="zhenrong" then
            campaignFormation=function(parent,visible,finished)
                if locked then
                    if finished then finished(false) end
                    notify("Tính năng",locked)
                elseif parent then formation.campaignLineup(parent,visible,finished)
                else click() end
            end
        end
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
            if popup and popup==crossPopup then
                -- ActivityMenuBtn.playEffectBtnByState(nil) shows the first pose.
                -- A level unlock alone does not mean the cross-server event is live.
                local animation=model:getAnimation()
                animation:playWithIndex(0)
                animation:stop()
            elseif not locked then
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
            -- The tower uses numeric selector 21, not a loose word texture.
            if not effect[2]:match("^%d+$") then
                local word = ImageView:create()
                word:loadTexture("jsonUI/uiSource/main/word/" .. effect[2])
                word:setAnchorPoint(ccp(0, 0))
                word:setPosition(ccp(tonumber(effect[3]), tonumber(effect[4])))
                widget:addChild(word)
            end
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
            -- A queued release can outlive its gate snapshot or its parent menu.
            if generation ~= menuGeneration then return end
            if popup and ((recruitPopup ~= popup and bagPopup ~= popup and crossPopup ~= popup)
                or popup.closing or popup.isPalyMotion or popup.isPalyBag) then return end
            if not animated and (event == TOUCH_EVENT_ENDED or event == TOUCH_EVENT_CANCELED) then
                widget:setScale(0.8)
            end
            if destination == more and (not moreOpen or rotating) then return end
            local parent = widget
            while parent do
                if parent:isVisible() == false then return end
                parent = parent:getParent()
            end
            if host.loading and host.loading.busy and host.loading.busy() then return end
            -- The activity row and left rail can sit above the native mask.
            if not popup and destination ~= more and (moreOpen or bagPopup or recruitPopup or crossPopup
                or (tips and tips.isOpen())) then
                if event == TOUCH_EVENT_ENDED then dismissSecondary() end
                return
            end
            if event == TOUCH_EVENT_BEGAN then
                host.playEffect(tonumber(entry[5]))
                if not animated and not locked then widget:setScale(0.7) end
            elseif event == TOUCH_EVENT_ENDED then
                if locked then notify("Tính năng", locked) else
                    if popup and popup == bagPopup then closeBag()
                    elseif popup and popup == crossPopup then closeCross()
                    elseif popup then closeRecruit()
                    elseif destination == more then displayMore(false) end
                    click()
                end
            end
        end)
        destination:addChild(widget)
        return widget
    end

    feature.jiuguan = require("scripts/recruitment")(host,notify)
    feature.tongtianta = function()
        local text=require("scripts/vi_VN").tower
        notify(text.title,text.unavailable)
    end
    openCross = function(widget)
        local ok,choices = pcall(entries,11)
        if not ok or #choices==0 then
            notify("Tranh Bá Liên Server", "Chưa có dữ liệu hoạt động liên server đã xác minh cho cấp này.")
            return
        end
        local popup = {proxy={getTopList11=function() return choices end}}
        crossPopup = popup
        function popup:addChild(child) menu.root:addChild(child) end
        function popup:setMenuOutSideClose()
            self.mask = Layout:create()
            self.mask:setSize(design)
            self.mask:setPosition(ccp(0,edgeOffset))
            self.mask:setTouchEnabled(true)
            self.mask:addTouchEventListener(function(_,event)
                if event==TOUCH_EVENT_ENDED and crossPopup==self then closeCross() end
            end)
            self:addChild(self.mask)
        end
        function popup:addTopBtn2(entry,position,buttons,parent)
            buttons[#buttons+1]=button(entry,parent,position.x,position.y,self)
        end
        local mounted = pcall(function()
            controller("SecondaryPageLayout").openKuafuSecondaryList(popup,{kuafuzhengba=widget})
        end)
        if not mounted then
            closeCross()
            host.log("Cross-server menu unavailable")
            notify("Tranh Bá Liên Server", "Chưa nạp được giao diện liên server.")
        end
    end
    feature.hongjiang = function()
        notify("Rút tướng đỏ", "Chưa hỗ trợ rút tướng đỏ.")
    end
    toggleRecruit = function(parent, widget)
        if recruitPopup then
            if not recruitPopup.isPalyMotion then closeRecruit(true) end
            return
        end
        closeBag()
        local choices = entries(10)
        if #choices == 0 then return unavailable() end
        local popup = {duration=0.1,menuTab={chouka=widget}}
        recruitPopup = popup
        function popup:addChild(child) parent:addChild(child) end
        function popup:setMenuOutSideClose()
            self.mask = Layout:create()
            self.mask:setSize(design)
            self.mask:setPosition(ccp(0,edgeOffset))
            self.mask:setTouchEnabled(true)
            self.mask:addTouchEventListener(function(_,event)
                if event==TOUCH_EVENT_ENDED and recruitPopup==self then closeRecruit(true) end
            end)
            parent:addChild(self.mask)
        end
        function popup:initSecondaryBtns()
            self.simg_bg:setSize(CCSizeMake(#choices*105+35,110))
            for i,entry in ipairs(choices) do
                button(entry,self.simg_bg,68+105*(i-1),10,self)
            end
        end
        -- No verified red-point snapshot is available.
        function popup:setJRpState() end
        controller("FuncMenu").openSecondary(popup)
    end

    toggleBag = function(widget)
        closeRecruit()
        if closeBag() then return end
        local choices = entries(7)
        if #choices == 0 then return end
        bagPopup = {
            -- MainMenu attaches the bubble to UI_main_bottom, above Panel_mask.
            duration = 0.1, panel = menu.root, menuTab = {bigbeibao = widget},
            initEquipBtns = function(self)
                local rows = math.ceil(#choices / 9)
                self.simg_bg:setSize(CCSizeMake(math.min(#choices, 9) * 90 + 30, 20 + 110 * rows))
                for i, entry in ipairs(choices) do
                    button(entry, self.simg_bg, 90 * ((i - 1) % 9) + 60, 50 + rows * 90 - math.ceil(i / 9) * 100, self)
                end
            end,
        }
        mainMenu.openBagSecondaryList(bagPopup)
        outside:setTouchEnabled(true)
    end

    local bar = menu:getUIByName("Image_btnBg")
    local plus = menu:getUIByName("Image_plus")
    plus:setScale(0.8)
    outside:setSize(design)
    outside:setPositionY(outside:getPositionY() + edgeOffset)
    displayMore = function(visible)
        moreOpen = visible
        rotating = true
        outside:setTouchEnabled(visible)
        if visible then more:setVisible(true) end
        plus:stopAllActions()
        more:stopAllActions()
        plus:runAction(CCRotateTo:create(0.1, visible and 45 or 0))
        if visible then more:setScaleX(0.01) end
        more:runAction(CCSequence:createWithTwoActions(CCScaleTo:create(0.1, visible and 1 or 0.01, 1),
            CCCallFunc:create(function()
                if not visible then more:setVisible(false) end
                rotating = false
            end)))
    end
    outside:setTouchEnabled(false)
    more:setVisible(false)
    menu:addEvent({
        Panel_more = function()
            if rotating or (tips and tips.close()) or closeCross() or closeRecruit(true) or closeBag() then return end
            host.playEffect(moreOpen and 71 or 70)
            displayMore(not moreOpen)
        end,
        Panel_mask = dismissSecondary,
        Button_chat = function() if not dismissSecondary() then unavailable() end end,
    })

    -- Only replace buttons created by this adapter. Keep the layout, overlays
    -- and original ActivityMenu geometry alive across a profile refresh.
    local menuLevel,menuMatched,buttons=nil,nil,{}
    local function addButton(...)
        buttons[#buttons+1]=button(...)
    end
    refreshMenu=function()
        local matched,changed=selector.refresh()
        if menuLevel==profile.level and menuMatched==matched and not changed then return end
        if tips then tips.close() end
        closeCross()
        closeRecruit()
        closeBag()
        if moreOpen then displayMore(false) end
        menuGeneration = menuGeneration + 1
        campaignFormation=nil
        for _,node in ipairs(buttons) do node:removeFromParentAndCleanup(true) end
        buttons={}
        mainMenu.initRightBtn({proxy=selector.proxy,initMenuBtn=function(_,entry,position)
            addButton(entry,bar,position.x,position.y)
        end})
        for i, entry in ipairs(entries(4)) do
            addButton(entry, bar, 50, 400 + 2 * edgeOffset - 95 * (i - 1))
        end
        local extra = entries(5)
        local rows = math.ceil(#extra / 8)
        more:setSize(CCSizeMake(100 * math.min(#extra, 8) + 50, 20 + rows * 110))
        for i, entry in ipairs(extra) do
            addButton(entry, more, 70 + 100 * ((i - 1) % 8), 40 + rows * 100 - math.ceil(i / 8) * 110)
        end
        -- Use the original top-row algorithm. Conditional event buttons need
        -- independent activity state and cannot be inferred from the level alone.
        local top = {}
        for _, entry in ipairs(entries(2)) do
            -- On Android the cross-server parent only needs its display level.
            if entry[3]~="shouchong" and entry[3]~="xianshihuodong" and entry[3]~="neizhiliulanqi"
                and (entry[3]~="kuafuzhengba" or entry[7]) then
                top[#top+1]=entry
            end
        end
        controller("ActivityMenu").initTopBtnList({
            proxy={getTopList=function() return top end},
            addTopBtn=function(_,entry,position)
                addButton(entry,menu.root,position.x,position.y+2*edgeOffset)
            end,
        })
        menuLevel,menuMatched=profile.level,matched
    end
    refreshMenu()
    -- Both nodes are present in MainScene. ActivityMenu hides the expansion
    -- control for an empty activity list, and NewMoreBtn starts hidden.
    local activity = layout("UI_main_flex")
    activity.root:setPosition(ccp(1050, 330 + edgeOffset))
    activity.root:setVisible(false)
    layer:addWidget(activity.root)
    local timedGift = layout("UI_main_more")
    timedGift.root:setVisible(false)
    layer:addWidget(timedGift.root)
    if host.serverProfile and profileOptions.tipsSession then
        local reason
        tips,reason=require("scripts/lobby_tips")(host,layer,profile,selector,{
            design=design,edgeOffset=edgeOffset,notify=notify,dismissSecondary=dismissSecondary,
            session=profileOptions.tipsSession})
        if not tips then host.log("Town tips unavailable: "..tostring(reason)) end
    end

    local checkingExpiry,nextExpiryCheck=false,0
    local hud=require("scripts/hud_status")
    local checkingExecution,nextRecoveryCheck=false,0
    local function tick()
        profileMenu.tick()
        local reminderDue=tips and tips.tick()
        if host.serverProfile and not checkingExecution and not checkingExpiry and not host.loading.busy()
            and os.time()>=nextRecoveryCheck then
            local _,due=hud.recovery(profile,os.time())
            if due or reminderDue then
                checkingExecution=true
                local function retry()
                    checkingExecution=false
                    nextRecoveryCheck=os.time()+5
                end
                -- GET profile settles the wallet in the same transaction as the snapshot.
                host.request("beginProfileRead",{},"()Z",function(status)
                    if status~="ok" or not sync() then retry(); return end
                    checkingExecution=false
                    -- A cached snapshot can still precede the transition.
                    nextRecoveryCheck=os.time()+(reminderDue and 5 or 1)
                    profileMenu.tick()
                    host.log("Execution snapshot refreshed from server")
                end,retry)
                return
            end
        end
        local w=profile.wardrobe
        if checkingExpiry or not w or not w.observedAt or os.time()<nextExpiryCheck or
            not host.serverProfile or host.loading.busy() then return end
        local estimated=w.serverTime+math.max(0,os.time()-w.observedAt)
        for _,entry in ipairs(w.owned) do
            if type(entry.expiresAt)=="number" and estimated>entry.expiresAt then
                checkingExpiry=true
                local function failed()
                    checkingExpiry=false
                    nextExpiryCheck=os.time()+5
                end
                host.request("beginProfileRead",{},"()Z",function(status)
                    if status~="ok" or not sync() then failed(); return end
                    checkingExpiry=false
                    for _,right in ipairs(profile.wardrobe.owned) do
                        if right.fashionId==entry.fashionId then return end
                    end
                    close()
                    profileOptions.refreshAppearance(profile,false)
                end,failed)
                return
            end
        end
    end

    return {close = function()
            if tips and tips.close() then return true end
            if closeCross() or closeRecruit(true) then return true end
            if heroShop.dismiss() then return true end
            if openPanel and openPanel.dismissReward and openPanel.dismissReward() then return true end
            if assets.dismiss() then return true end
            if profileMenu.close() then return true end
            if formation.dismiss() then return true end
            if openPanel and openPanel.dismissRecycle and openPanel.dismissRecycle() then return true end
            if openPanel and openPanel.dismissSale and openPanel.dismissSale() then return true end
            if openPanel and openPanel.dismissSweep and openPanel.dismissSweep() then return true end
            if openPanel and openPanel.dismissChapter and openPanel.dismissChapter() then return true end
            if openPanel then close(); return true end
            if closeBag() then return true end
            if moreOpen then displayMore(false); return true end
        end,
        profile = function() close(); profileMenu.show() end,
        stamina = profileMenu.stamina, tickProfile = tick,
        formation = feature.zhenrong, equipment = equipment, unavailable = unavailable,
        resumeGuide = function()
            local ok, problem = xpcall(guideIntro, debug.traceback)
            if not ok then close(); host.log("Tutorial introduction: " .. tostring(problem)) end
        end}
end

return bind
