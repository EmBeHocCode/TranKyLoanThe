local vi=require("scripts/vi_VN").wallet
local data = require("scripts/client_data")
local hud = require("scripts/hud_status")
local frames = require("scripts/profile_frames")
local tabMethods = require("scripts/ui/TabButtonList")

local function text(panel, name, value)
    panel:getUIByName(name):setText(tostring(value))
end

local function hide(panel, names)
    for _, name in ipairs(names) do panel:getUIByName(name):setVisible(false) end
end

local function styleButton(button, size, title)
    if title then button:setTitleText(title) end
    button:setTitleFontSize(size)
    button:enableTitleStroke(ccc3(92, 51, 32), 1, true)
end

local function disableButton(button)
    button:setBright(true)
    button:setOpacity(150)
    button:setTouchEnabled(false)
end

local function detail(panel, labelKey, valueKey, value)
    local label = panel:getUIByName(labelKey)
    label:setAnchorPoint(ccp(0, 0.5))
    label:setPositionX(43)
    label:setFontSize(22)
    local content = panel:getUIByName(valueKey)
    content:setPositionX(114)
    content:setFontSize(22)
    content:setText(tostring(value))
    g.util.addLabelStroke(label, ccc3(38, 23, 23))
    g.util.addLabelStroke(content, ccc3(38, 23, 23))
end

local function renameCost(encoded, count)
    for _, tier in ipairs(data.fields(encoded or "", ",")) do
        local pair = data.fields(tier, "|")
        if tonumber(pair[1]) and count < tonumber(pair[1]) then return tonumber(pair[2]) end
    end
end

local function duration(seconds)
    return string.format("%02d:%02d:%02d", math.floor(seconds / 3600), math.floor(seconds / 60) % 60, seconds % 60)
end

local function bind(host, layer, layout, profile, options)
    local serverId, config = options.serverId, options.config
    local notify, refresh = options.notify, options.refresh
    local defaults = CCUserDefault:sharedUserDefault()
    local frame, active, child, stats, nameLabel, refreshPortrait, quicken
    profile.rename_count = profile.rename_count or 0
    profile.head_frame = profile.head_frame or 0

    local function close()
        if child then
            if child.onClose then child.onClose() end
            child.root:removeFromParentAndCleanup(true)
            child = nil
            return true
        end
        if frame then
            if quicken then quicken.releaseButton() end
            frame.root:removeFromParentAndCleanup(true)
            frame, active, stats, nameLabel, refreshPortrait = nil, nil, nil, nil, nil
            return true
        end
    end

    local function mount(name, closeOutside)
        local panel = layout(name)
        local design = CCEGLView:sharedOpenGLView():getDesignResolutionSize()
        panel.root:setSize(design)
        local shade = CCLayerColor:create(ccc4(0, 0, 0, 180), design.width, design.height)
        panel.root:addNode(shade, -1)
        panel.root:setTouchEnabled(true)
        panel:getUIByName("Image_bg"):setTouchEnabled(true)
        panel.root:addTouchEventListener(function(_, event)
            if event == TOUCH_EVENT_ENDED then closeOutside() end
        end)
        local hint = ImageView:create()
        hint:loadTexture("jsonUI/publicSource/word/public_word_kongbai.png")
        hint:setAnchorPoint(ccp(0.5, 0))
        hint:setPosition(ccp(design.width / 2, 5))
        hint:runAction(CCRepeatForever:create(CCSequence:createWithTwoActions(
            CCFadeOut:create(1.5), CCFadeIn:create(1.5))))
        panel.root:addChild(hint, 5)
        layer:addWidget(panel.root)
        return panel
    end

    local function subpanel(name)
        if child then close() end
        child = mount(name, close)
        return child
    end

    local function tick()
        local now = os.time()
        local interval,limit = tonumber(config.stamia_recovertime),profile.execution_limit
        local last = profile.execution_tick or 0
        local canRecover = limit and interval and interval > 0 and profile.execution < limit
        if not host.serverProfile and canRecover and (last == 0 or last > now or now - last >= interval) then
            if now ~= profile.last_recovery_check then
                profile.last_recovery_check = now
                local response = host.bridge("recoverExecution", {serverId, limit, interval},
                    "(III)Ljava/lang/String;")
                local execution, recovered = (response or ""):match("^(%d+)|(%d+)$")
                if execution then
                    local changed = tonumber(execution) ~= profile.execution
                    profile.execution, profile.execution_tick = tonumber(execution), tonumber(recovered)
                    if changed then refresh() end
                end
            end
        end
        if not stats then return end
        stats.updatePower(profile)
        local full = limit and profile.execution >= limit
        local remaining = hud.recovery(profile, now)
        if not host.serverProfile and canRecover and last > 0 then
            remaining = math.max(0, interval * (limit - profile.execution) - (now - profile.execution_tick))
        end
        local ticking = remaining ~= nil
        stats.power:setText(hud.staminaText(profile))
        stats.full:setVisible(full == true)
        stats.timer:setVisible(ticking)
        stats.description:setVisible(ticking)
        if ticking then stats.timer:setText(duration(remaining)) end
    end

    local function stamina()
        if host.loading.busy() then return end
        local panel = subpanel("UI_Shop_Buy")
        text(panel,"Label_title",vi.title)
        text(panel,"Label_name",vi.pill)
        text(panel,"Label_own",vi.owned)
        text(panel,"Label_ownNum","—")
        text(panel,"Label_todayNum",vi.unavailable)
        hide(panel,{"Image_icon","Image_gold","Label_cost","Label_costNum","Label_num","Image_numBg",
            "Button_confirm","Button_add","Button_add10","Button_reduce","Button_reduce10","Button_min","Button_max"})
        -- public_button_quxiao already contains the cancel caption.
        local cancel=panel:getUIByName("Button_cancel")
        cancel:setPositionX(panel:getUIByName("Image_bg"):getPositionX())
        panel:addEvent({Button_cancel=close})
        local ok,pill=pcall(data.row,"item","item_direct",22102)
        if not ok or not pill or not pill.name or not pill.small_pic then return end
        text(panel,"Label_name",pill.name)
        local path="gameImage/icon/"..pill.small_pic..".png"
        if pill.small_pic:match("^item/[%w_-]+$") and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
            local icon=panel:getUIByName("Image_icon")
            local box=icon:getSize()
            icon:loadTexture(path)
            local size=icon:getSize()
            icon:setScale(math.min(1,box.width/math.max(1,size.width),box.height/math.max(1,size.height)))
            icon:setVisible(true)
        end
        if not host.serverProfile then return end
        host.request("beginStaminaRead",{},"()Z",function(status)
            if child~=panel or status~="ok" then return end
            local raw=host.bridge("itemBag",{},"()Ljava/lang/String;")
            local valid,bag=pcall((cjson or require("cjson")).decode,raw)
            if not valid or type(bag)~="table" or type(bag.items)~="table" then return end
            local count=0
            for _,item in ipairs(bag.items) do
                if item.templateId==22102 then
                    local n=tonumber(item.quantity)
                    if not n or n<0 or n%1~=0 or n>9007199254740991-count then return end
                    count=count+n
                end
            end
            text(panel,"Label_ownNum",string.format("%.0f",count))
            text(panel,"Label_todayNum",vi.noPrice)
            local offer=bag.executionOffer
            if type(offer)~="table" or offer.shopId~=8 or offer.wareId~=1 or offer.templateId~=22102
                or offer.quantity~=1 or offer.currencyType~=2 or offer.purchaseSupported~=false
                or type(offer.revision)~="string" or #offer.revision~=64 or not offer.revision:match("^%x+$")
                or type(offer.minimumLevel)~="number" or type(offer.baseGold)~="number" then return end
            local found,ware=pcall(data.row,"shop","gold_ware",offer.wareId)
            if not found or not ware or ware.item_id_num~="4|22102|1"
                or ware.item_price~="2|"..offer.baseGold or ware.ware_limit~="1|"..offer.minimumLevel then return end
            -- This verified catalog entry has no purchase state or remaining quota.
            text(panel,"Label_cost",vi.base)
            text(panel,"Label_costNum",offer.baseGold)
            local label,coin,amount=panel:getUIByName("Label_cost"),panel:getUIByName("Image_gold"),panel:getUIByName("Label_costNum")
            local half=coin:getSize().width/2
            label:setAnchorPoint(ccp(1,0.5))
            label:setPositionX(coin:getPositionX()-half-8)
            amount:setPositionX(coin:getPositionX()+half+8)
            for _,key in ipairs({"Label_cost","Label_costNum","Image_gold"}) do
                panel:getUIByName(key):setVisible(true)
            end
            text(panel,"Label_todayNum",profile.level<offer.minimumLevel and vi.gate:format(offer.minimumLevel) or vi.shop)
        end,function() end)
    end

    local function rename()
        local panel = subpanel("UI_head_changeName")
        local cost = renameCost(config.name_change_cost, profile.rename_count)
        text(panel, "Label_gold", cost or "—")
        local box = assert(CCEditBox:create(CCSizeMake(200, 50),
            CCScale9Sprite:create("jsonUI/publicSource/bg/public_bg_inputBg.png")))
        box:setPosition(ccp(510, 355))
        box:setText(profile.uname)
        box:setPlaceHolder("Nhập tên mới")
        box:setFont("FZY4JW--GB1-0.ttf", 24)
        box:setFontColor(ccc3(255, 255, 255))
        box:setMaxLength(15)
        box:setInputMode(kEditBoxInputModeSingleLine)
        box:setReturnType(kKeyboardReturnTypeSend)
        box:setTouchPriority(-128)
        panel.root:addNode(box)
        local errors = {
            invalid_char = "Tên chỉ gồm chữ, số, dấu gạch dưới hoặc gạch nối.",
            input_length_over = "Tên nhân vật tối đa 6 ký tự.",
            same_name = "Tên mới trùng tên hiện tại.",
            name_used = "Tên này đã được dùng trên máy chủ Offline.",
            insufficient_gold = "Không đủ nguyên bảo để đổi tên.",
            stale_profile = "Hồ sơ đã thay đổi. Hãy đóng rồi mở lại mục đổi tên.",
            rename_limit = "Không còn lượt đổi tên theo cấu hình.",
            rename_policy_unavailable = "Máy chủ chưa nạp cấu hình phí đổi tên.",
        }
        local function onSaved(result)
            if result ~= "ok" then
                notify("Đổi tên", errors[result] or "Chưa lưu được tên. Em thử lại.")
                return
            end
            local saved = options.read()
            if saved.status == "ok" then
                profile.uname, profile.rename_count, profile.gold = saved.uname, saved.rename_count, saved.gold
                profile.revision = saved.revision
                if nameLabel then nameLabel:setText(profile.uname) end
                refresh()
            end
            close()
        end
        panel:addEvent({
            Button_random = function()
                local suggestions = options.names
                local index = math.random(#suggestions)
                if suggestions[index] == profile.uname then index = index % #suggestions + 1 end
                box:setText(suggestions[index])
            end,
            Button_confirm = function()
                if not cost then
                    notify("Đổi tên", "Không còn lượt đổi tên theo cấu hình.")
                    return
                end
                if host.serverProfile then
                    host.request("beginRenameCharacter", {box:getText()}, "(Ljava/lang/String;)Z", onSaved,
                        function() notify("Đổi tên", "Không đọc được phản hồi từ máy chủ.") end)
                    return
                end
                local result = host.bridge("renameCharacter", {serverId, box:getText(), profile.rename_count, cost},
                    "(ILjava/lang/String;II)Ljava/lang/String;")
                onSaved(result)
            end,
        })
        panel:addTouchBeginSoundMap({Button_random = 27})
    end

    local function changeFrame()
        local panel = subpanel("UI_head_avatarBox")
        frames.bind(host, layout, panel, profile, serverId, options.avatarPath, options.hero.init_quality, notify, function()
            refresh()
            if refreshPortrait then refreshPortrait() end
        end, options.read, function() return child == panel end)
    end

    local function changeTab(name)
        if quicken then quicken.releaseButton() end
        if active then active.root:removeFromParentAndCleanup(true) end
        stats, nameLabel, refreshPortrait = nil, nil, nil
        active = layout(name)
        active.root:setPosition(ccp(-645 / 2, -490 / 2))
        frame:getUIByName("Image_bg"):addChild(active.root)
        return active
    end

    local function personal()
        local panel = changeTab("UI_head_formation")
        nameLabel = panel:getUIByName("Label_name")
        nameLabel:setText(profile.uname)
        local percent, progress, total = hud.experience(profile, options.hero)
        text(panel, "Label_level", "LV." .. profile.level)
        text(panel, "Label_exp", total > 0 and (progress .. "/" .. total) or "0%")
        panel:getUIByName("ProgressBar_exp"):setPercent(percent)
        g.util.addLabelStroke(nameLabel, ccc3(52, 52, 52))
        g.util.addLabelStroke(panel:getUIByName("Label_exp"), ccc3(31, 34, 34))
        styleButton(panel:getUIByName("Button_changeHead"), 24)
        local portrait = panel:getUIByName("Image_headFrame")
        portrait:ignoreContentAdaptWithSize(false)
        portrait:setSize(CCSizeMake(100, 100))
        frames.portrait(portrait, options.avatarPath, options.hero.init_quality, 100)
        local applied
        refreshPortrait = function()
            if applied then applied:removeFromParentAndCleanup(true) end
            applied = frames.draw(host, portrait, frames.row(profile.head_frame), 0, 0, 100)
        end
        refreshPortrait()
        local updatePower=hud.bindPower(panel:getUIByName("Image_battleBg"),panel:getUIByName("Panel_battle_number"),
            panel:getUIByName("Image_vip"),panel.root,113,343)
        for _, row in ipairs({
            {"Label_power_naili", "Label_allPower_naili", "Label_allPowerTime_naili", "Label_max_naili", "Button_add_naili"},
            {"Label_power_rebel", "Label_allPower_rebel", "Label_allPowerTime_rebel", "Label_max_rebel", "Button_add_rebel"},
        }) do
            text(panel, row[1], "—")
            hide(panel, {row[2], row[3], row[4]})
            disableButton(panel:getUIByName(row[5]))
        end
        stats = {
            updatePower = updatePower,
            power = panel:getUIByName("Label_power"), full = panel:getUIByName("Label_max_tili"),
            timer = panel:getUIByName("Label_allPowerTime"), description = panel:getUIByName("Label_allPower"),
        }
        tick()
        panel:addEvent({Button_changeName = rename, Button_changeHead = changeFrame, Button_add = stamina})
    end

    local function toggle(parent, layoutName, key, x, y, apply, activeWhenDisabled)
        local control = layout(layoutName)
        control.root:setPosition(ccp(x, y))
        parent:addChild(control.root)
        local function update()
            local disabled = defaults:getBoolForKey(key)
            local active = disabled == (activeWhenDisabled == true)
            control:getUIByName("Image_set_left"):setVisible(not active)
            control:getUIByName("Image_set_right"):setVisible(active)
            control:getUIByName("Image_open"):setVisible(active)
            control:getUIByName("Image_close"):setVisible(not active)
        end
        update()
        control:addEvent({Panel_touch = function()
            local disabled = not defaults:getBoolForKey(key)
            defaults:setBoolForKey(key, disabled)
            defaults:flush()
            apply(disabled)
            update()
        end})
    end

    local function displaySettings()
        local panel = subpanel("UI_head_display_setting")
        text(panel, "Label_changeHead", "Thiết lập hiển thị")
        text(panel, "Label_mainEffect_off", "Ẩn hiệu ứng HUD")
        panel:getUIByName("Label_mainEffect_off"):setPosition(ccp(590, 320))
        hide(panel, {"Label_battleEffect_off", "Label_fps", "Panel_fps"})
        toggle(panel.root, "UI_head_display_setting_setButton", "tranky.offline.hud.effects.disabled",
            600, 300, options.setHudEffectsHidden, true)
    end

    local function settings()
        local panel = changeTab("UI_head_settings")
        detail(panel, "Label_server", "Label_sever_name", "Offline (v1.4.4199)")
        detail(panel, "Label_id", "Label_id_number", "UID " .. profile.uid)
        local audio = SimpleAudioEngine:sharedEngine()
        toggle(panel.root, "UI_head_setButton", "tranky.offline.music.disabled", 145, 415, function(disabled)
            if disabled then audio:stopBackgroundMusic() else host.playMusic(options.musicId) end
        end)
        toggle(panel.root, "UI_head_setButton", "tranky.offline.effects.disabled", 460, 415, function(disabled)
            if disabled then audio:stopAllEffects() end
        end)
        hide(panel, {"Button_user_center", "Button_user_tieba", "Button_cancel",
            "Button_yonghuxieyi", "Button_yinsixieyi", "Label_push", "Label_ui_effect"})
        for _, button in ipairs({
            {"Button_quanxian", "Thiết lập quyền hạn", 23},
            {"Button_GM", "Liên hệ CSKH", 26},
            {"Button_real", "Xác nhận tên thật", 25},
        }) do
            local widget = panel:getUIByName(button[1])
            styleButton(widget, button[3], button[2])
            disableButton(widget)
        end
        local speed=panel:getUIByName("Button_quicken")
        styleButton(speed,24,"Trợ thủ tăng tốc")
        speed:setVisible(false)
        local openSpeed=quicken and quicken.bindButton(speed)
        styleButton(panel:getUIByName("Button_display"), 26, "Hiển thị")
        styleButton(panel:getUIByName("Button_notice"), 26)
        styleButton(panel:getUIByName("Button_clean"), 26, "Kiểm tra")
        styleButton(panel:getUIByName("Button_out"), 26)
        panel:addEvent({
            Button_out = quicken and quicken.logout or function() host.restart(true) end,
            Button_quicken = openSpeed,
            Button_clean = host.checkAssets,
            Button_display = displaySettings,
            Button_notice = function() notify("Thông báo", "Hồ sơ và số dư được lưu trên máy chủ thử nghiệm.") end,
        })
    end

    local function show()
        if frame then return end
        frame = mount("UI_head_bg", close)
        local tab = setmetatable({
            _playTouchBeginSound = function() host.playEffect(2) end,
        }, {__index = tabMethods})
        local info = frame:getUIByName("Button_information")
        local settingsButton = frame:getUIByName("Button_settings")
        local transfer = frame:getUIByName("Button_settings_transfer")
        styleButton(info, 26)
        styleButton(settingsButton, 24)
        styleButton(transfer, 24)
        tab:setButtonTitleColorAndStroke(ccc3(191, 162, 117), ccc3(38, 23, 23),
            ccc3(255, 255, 255), ccc3(92, 51, 32))
        local function showTransferStatus()
            local message = profile.level < 60 and "Mở ở cấp 60." or "Tính năng này chưa được nối trong bản Offline."
            notify("Đổi giới tính", message)
        end
        tab:setButtons({
            [info] = function() personal(); info:setTouchEnabled(true) end,
            [settingsButton] = function() settings(); settingsButton:setTouchEnabled(true) end,
            [transfer] = showTransferStatus,
        })
        tab:setDefaultSelect(info)
        info:setTouchEnabled(true)
        tab:setDefaultBan({[transfer] = showTransferStatus})
        personal()
        local body = frame:getUIByName("Image_bg")
        body:setTouchEnabled(false)
        body:setScale(0.2)
        body:setOpacity(0)
        local actions = CCArray:create()
        actions:addObject(CCSpawn:createWithTwoActions(CCScaleTo:create(0.04, 1.05), CCFadeIn:create(0.04)))
        actions:addObject(CCScaleTo:create(0.05, 1))
        actions:addObject(CCCallFunc:create(function() body:setTouchEnabled(true) end))
        body:runAction(CCSequence:create(actions))
        host.log("Original character information opened")
    end

    local ok,bound=pcall(function()
        return require("scripts/quicken_controls")(host,layer,profile,options,subpanel,
            function() return child~=nil end,close)
    end)
    if ok then quicken=bound else host.log("QuickWindow: "..tostring(bound)) end
    return {show = show, stamina = stamina, close = close, tick = function()
        if quicken then quicken.tick() end
        tick()
    end}
end

return bind
