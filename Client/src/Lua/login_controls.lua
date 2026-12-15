local function bind(options)
    local background = options.background
    local layout = options.loadLayout
    local onClick = options.onClick
    local defaults = CCUserDefault:sharedUserDefault()
    local serverName = "Máy chủ cục bộ"
    local selected = defaults:getBoolForKey("tranky.local.server.selected")
    local consent = defaults:getBoolForKey("tranky.local.consent.v1")
    local modal

    local function close()
        if modal then
            modal.root:removeFromParentAndCleanup(true)
            modal = nil
        end
    end

    local function open(name)
        close()
        modal = layout(name)
        modal.root:setTouchEnabled(true)
        options.layer:addWidget(modal.root)
        return modal
    end

    local function message(title, lines)
        local panel = open("UI_login_connectHintPanel")
        panel.root:setPosition(ccp(0, -64))
        panel:getUIByName("Label_show4"):setText(title)
        local keys = {"Label_show", "Label_show2", "Label_show3"}
        for index, key in ipairs(keys) do
            panel:getUIByName(key):setText(lines[index] or "")
        end
        panel:getUIByName("Label_num"):setText("")
        panel:getUIByName("Button_confirm"):setTitleText("Đóng")
        panel:addEvent({Button_confirm = close})
        options.log("Opened local information: " .. title)
    end

    local function refreshSelection()
        background:getUIByName("Label_serverName"):setText(selected and serverName or "Chọn máy chủ")
    end

    local function chooseServer()
        selected = true
        defaults:setBoolForKey("tranky.local.server.selected", true)
        defaults:flush()
        refreshSelection()
        options.log("Local server selected")
        close()
    end

    local function showServers()
        local panel = open("UI_login_serverPanel_new")
        local list = panel:getUIByName("ListView_loginedServerList")
        local groups = panel:getUIByName("ListView_loginedServerList_left")
        local heading = panel:getUIByName("Label_4")
        local mine = panel:getUIByName("Button_server_mine")
        local returning = panel:getUIByName("Button_server_back")
        options.findWidget(mine, "Label_serverNum"):setText("Đã chọn")
        options.findWidget(returning, "Label_serverNum"):setText("Trở về")
        local group = layout("UI_login_serverListItem_new")
        group:getUIByName("Label_serverNum"):setText("Offline")
        groups:pushBackCustomItem(group.root)
        local groupButton = group:getUIByName("Button_server")
        local function selectTab(button, isActive)
            local skin = isActive and "public_button_rank_select.png" or "public_button_rank.png"
            button:loadTextureNormal("jsonUI/publicSource/button/" .. skin)
        end

        local function refresh(tab)
            list:removeAllItems()
            selectTab(mine, tab == "mine")
            selectTab(returning, tab == "returning")
            selectTab(groupButton, tab == "all")
            if tab == "returning" then
                heading:setText("Chưa có máy chủ trở về")
                return
            end
            if tab == "mine" and not selected then
                heading:setText("Chưa chọn máy chủ")
                return
            end
            heading:setText(tab == "mine" and "Máy chủ đã chọn" or "Chọn máy chủ")
            local item = layout("UI_login_serverItem_new")
            item:getUIByName("Label_serverName"):setText(serverName)
            item:addEvent({Button_server = chooseServer})
            list:pushBackCustomItem(item.root)
        end

        group:addEvent({Button_server = function() refresh("all") end})
        panel:addEvent({
            Button_server_mine = function() refresh("mine") end,
            Button_server_back = function() refresh("returning") end,
        })
        onClick(panel.root, close)
        refresh("all")
        options.log("Original server chooser loaded")
    end

    local function rules()
        message("Điều khoản bản offline", {
            "Chỉ dùng tài khoản thử do em tạo cho máy chủ cục bộ.",
            "Nhân vật và đội hình thử lưu trên máy chủ C# tại máy tính.",
        })
    end

    local function verifyAssets()
        local ok, count = options.bridge(options.activity, "checkBundledAssets", {}, "()I")
        local summary = "Có lỗi khi kiểm tra gói tài nguyên."
        if ok and count > 0 then summary = "Đã kiểm tra " .. count .. " tệp tài nguyên trong APK." end
        message("Kiểm tra tài nguyên", {summary, "Hồ sơ trên máy chủ được giữ nguyên."})
    end

    refreshSelection()
    background:getUIByName("Image_yes"):setVisible(consent)
    background:getUIByName("Button_QAserver"):setVisible(false)
    background:addEvent({
        Image_server = showServers,
        Button_changeAccount = options.showForm,
        Button_removeRes = verifyAssets,
        Button_agreement = rules,
        Image_xieyi = rules,
        Image_yinsi = function()
            message("Bảo vệ riêng tư", {"Tài khoản thử lưu trong SQLite trên máy chủ cục bộ.",
                "Server lưu mật khẩu đã băm. Client giữ phiên đăng nhập trong bộ nhớ."})
        end,
        Image_children_protect = function()
            message("Bảo vệ trẻ em", {"Hãy chơi cùng sự hướng dẫn của người giám hộ."})
        end,
        Button_children = function()
            message("Chú ý độ tuổi", {"Giao diện gốc hiển thị khuyến nghị 12+."})
        end,
        Panel_yuming = function()
            message("Thông tin xuất bản", {"Mã công bố nằm ở phía trên màn hình gốc."})
        end,
        Image_yes_bg = function()
            consent = not consent
            defaults:setBoolForKey("tranky.local.consent.v1", consent)
            defaults:flush()
            background:getUIByName("Image_yes"):setVisible(consent)
        end,
        Button_start = function()
            if not options.session() then
                options.showForm()
            elseif not selected then
                showServers()
            elseif not consent then
                message("Điều khoản bản offline", {"Đánh dấu đồng ý ở dưới màn hình để đi tiếp."})
            else
                options.log("Local entry checks passed")
                options.enterGame(function()
                    message("Vào Game", {"Chưa thể mở nhân vật offline."})
                end)
            end
        end,
    })
    background:addTouchBeginSoundMap({Button_start = 29})
    return refreshSelection
end

return bind
