-- Adapter for the native hero and formation controllers. Permission to show a
-- button never implies permission to consume an item or perform a transaction.
local data=require("scripts/client_data")
local visibility={}
local function row(db,name,id)
    local ok,result=pcall(data.row,db,name,id)
    return ok and result or {}
end
local function off() return false end
local function nonempty(value) return value~=nil and value~="" end
local function visible(node,value)
    node:setVisible(value==true)
    node:setTouchEnabled(value==true)
end
local ranks={{"Gold","gold",121},{"DarkGold","darkGold",136},{"PurpleGold","purpleGold",156},
    {"ColorGold","colorGold",187},{"TrayGold","trayGold",217},{"GildGold","gildGold",245},{"IronGold","ironGold",275}}

function visibility.bind(profile,hero,record)
    local menu=require("scripts/lobby_menu")(profile)
    menu.refresh()
    local cfg=row("current_config","current_config",1)
    local function open(_,id) return menu.gate(id)==true end
    local function ahead() return profile.level+(tonumber(cfg.button_show_pre_level) or 3) end
    local function threshold(_,id)
        local n=row("function_node","function_node",id)
        return {require_lv=tonumber(n.require_lv) or math.huge}
    end
    local function preview(id) return ahead()>=threshold(nil,id).require_lv end
    local user={level=profile.level,getButtonShowPreLevel=ahead,isOpenHeroAwake=function()
        return profile.awake_close~=true and tonumber(profile.awake_close)~=1
            and profile.level>=(tonumber(cfg.awake_open_lv) or math.huge)
    end}
    local env={mainData={userdata=user,openSwitchData={isAlreadyOpen=open},
        heroDressData={dress_new={}},jointSkillData={getJointSkillItem=function() end}},
        databaseManager={openSwitchReader={getRowById=threshold}},
        openSwitchConst=setmetatable({},{__index=function(_,key) return tonumber(key:match("^NODE_(%d+)$")) end})}
    local policy={ins=function(self) return self end,upgrade_limit={},isHeroCanUpgrade=off,
        isCanAwake=off,checkOpenWash=off}
    for q=5,9 do
        local limit=cfg["upgrade_limit"..math.min(q-4,4)]
        if nonempty(limit) then policy.upgrade_limit[q]=limit end
    end
    local info
    if hero then
        local r={prototype=tonumber(record.prototype),id=hero.templateId,
            init_quality=tonumber(record.init_quality) or 0,hero_upgrade_ids=record.hero_upgrade_ids or "",
            hero_awake_open=tonumber(record.hero_awake_open),hero_dress_open=tonumber(record.hero_dress_open),
            heroStory_dress_open=tonumber(record.heroStory_dress_open),dress_id={},
            heroSkin_dress_open=tonumber(record.heroSkin_dress_open),
            jointskill_open=tonumber(record.jointskill_open),
            hero_destiny_ids=nonempty(record.hero_destiny_ids) and record.hero_destiny_ids or nil}
        for id in tostring(record.dress_id or ""):gmatch("%d+") do
            r.dress_id[#r.dress_id+1]=tonumber(id)
        end
        info={quality=hero.quality or r.init_quality,isProtagonist=hero.isMain,record=r,htid=hero.templateId,
            formationPos=hero.slot,isAwakeMax=off,isCanProgress=function() return nonempty(record.progress_id) end,
            isCanUpPill=function() return nonempty(record.pill_cost_id) and
                hero.level>=(tonumber(cfg.pill_open_level) or math.huge) end}
        for _,rank in ipairs(ranks) do
            local suffix,key,node=unpack(rank)
            info["isCanUp"..suffix]=function()
                return open(nil,node) and tonumber(record["hero_"..key.."_open"])==1
            end
            -- No verified material or gift receipt means no notification.
            policy["isCanUp"..suffix]=off
            policy["isCanTo"..suffix]=off
            policy["is"..suffix.."GiftRedPoint"]=off
        end
    end
    return {env=env,policy=policy,info=info,open=open,preview=preview,gate=menu.gate,record=record}
end

function visibility.detail(panel,state,base,context,actions,current,unavailable)
    local function field(k) return panel:getUIByName(k) end
    for _,key in ipairs({"left","right","groupRed"}) do visible(field("Button_"..key),false) end
    for _,name in ipairs({"awake","storyDress","breach","pill","jointskill","dress"}) do
        field("Image_"..name.."Red"):setVisible(false)
    end
    local function bind(key,name) state[key]=field(name) end
    for key,name in pairs({awake="awake",pill="pill",dress="dress",story_dress="storyDress",jointSkill="jointskill",
        herobreach="herobreach",group="group",zhankai="zhankai",groupRed="groupRed"}) do
        bind("button_"..key,"Button_"..name)
    end
    for _,key in ipairs({"zhankai","dressRed","breachRed","jointSkillRed"}) do
        bind("image_"..key,"Image_"..(key=="jointSkillRed" and "jointskillRed" or key))
    end
    local children={}
    for _,rank in ipairs(ranks) do
        local suffix,key=unpack(rank)
        local widget=key=="gildGold" and "gilding" or key
        bind("button_"..key,"Button_"..widget)
        bind("image_"..key.."Red","Image_"..widget.."Red")
        state["updateButton"..suffix]=base["updateButton"..suffix]
        children["Button_"..widget]=state["button_"..key]
    end
    local function touches()
        for _,key in ipairs({"awake","pill","dress","story_dress","jointSkill","herobreach"}) do
            local button=state["button_"..key]
            button:setTouchEnabled(button:isVisible())
        end
        local expanded=state.image_zhankai:isVisible()
        for _,button in pairs(children) do button:setTouchEnabled(expanded and button:isVisible()) end
        state.button_zhankai:setTouchEnabled(expanded)
        state.button_group:setTouchEnabled(state.button_group:isVisible())
    end
    function state:refreshMenu(page)
        self.currentAdapterPage=page
        base.updateSomeButtons(self)
        base.updateButtonJointSkill(self)
        base.updateButtonBreach(self)
        base.updateButtonGroup(self)
        touches()
    end
    function state:onButtonOpenGorup()
        if current() and self.button_group:isVisible() then base.onButtonOpenGorup(self); touches() end
    end
    function state:onButtonCloseGorup()
        if current() and self.image_zhankai:isVisible() then base.onButtonCloseGorup(self); touches() end
    end
    for key,button in pairs(children) do
        actions[key]=function()
            if current() and state.image_zhankai:isVisible() and button:isVisible() then unavailable() end
        end
    end
    return function()
        if not state.image_zhankai:isVisible() then return false end
        state:onButtonCloseGorup()
        return true
    end
end

function visibility.position(view,context,modules,actions,active,unavailable,message,layout,attach,dismiss,openFashion)
    local function field(k) return view:getUIByName(k) end
    local info,env=context.info,context.env
    local group=modules("HeroArmSlotGroup")
    group.fixLayout({jsonUI=view})
    local original=modules("FormationDetailView")
    local state={heroInfo=info,ui=view,is_show_panel_spirit=false,is_show_panel_yanwu=false}
    for _,key in ipairs({"equip","train","morale","soulSkill"}) do
        state["button_"..key]=field("Button_"..key)
    end
    for _,key in ipairs({"levelUp","progress","awake"}) do state["image_arrow_"..key]=field("Image_arrow_"..key) end
    original.clearRemindArrow(state)
    original.updateButtonTrain(state)
    original.updateButtonEquip(state)
    original.updateButtonMorale(state)
    original.updateButtonSoulSkill(state)
    for _,key in ipairs({"fashionRed","heroSkinRed","spiritRed","moraleRed","yanwuRed","fushenRed",
        "moraleBg","pill","equip_xuanzhong","train_xuanzhong","2"}) do field("Image_"..key):setVisible(false) end
    field("Label_jobname"):setVisible(false)
    for i=1,4 do field("Image_slot_arrow"..i):setVisible(false) end
    for name,id in pairs({brochure=117,bingfu=128,bingshu=155,jobskill=163,hunshi=213,hunyu=235}) do
        local show=context.open(nil,id)
        local key="Image_"..name.."_slot1"
        field("Panel_"..name):setVisible(show)
        field(key):setTouchEnabled(show)
        field(key.."_red"):setVisible(false)
        if show then actions[key]=unavailable end
    end
    local fashion=field("Button_fashionChange")
    state.button_heroSkin=field("Button_heroSkin")
    -- Red points require the server's ownership snapshot.
    state.updateFashionRed=off
    env.mainData.heroSkinData={isOpen=function()
        return context.open(nil,246) and env.mainData.userdata.level>=
            (tonumber(row("skin","heroSkin_config",1).open_func) or math.huge)
    end}
    original.updateButtonFashionChange(state)
    fashion:setTouchEnabled(fashion:isVisible())
    state.button_heroSkin:setTouchEnabled(state.button_heroSkin:isVisible())
    if not context.open(nil,139) then fashion:setPositionX(state.button_morale:getPositionX()) end
    visible(field("Button_fushen"),context.preview(273))
    actions.Button_heroSkin=function()
        if active() and state.button_heroSkin:isVisible() then message("Chưa đồng bộ quyền sở hữu Trân Phẩm.") end
    end
    for _,key in ipairs({"hero","spine"}) do visible(field("Button_"..key),info and nonempty(context.record.lh_id)) end
    for _,key in ipairs({"yanwu","spirit","equip_spirit"}) do visible(field("Button_"..key),false) end
    for _,key in ipairs({"equip","train","morale","soulSkill"}) do
        local button=state["button_"..key]
        button:setTouchEnabled(button:isVisible())
    end
    local function unsupported(node)
        local open,level=context.gate(node)
        if open==false then message("Mở ở cấp "..level..".") else unavailable() end
    end
    actions.Button_fashionChange=function()
        if not active() or not fashion:isVisible() then return end
        local open,level=context.gate(67)
        if open and info and info.isProtagonist and openFashion then openFashion()
        elseif open then message("Chưa đồng bộ danh sách Thời Trang sở hữu.")
        elseif open==false then message("Mở ở cấp "..level..".")
        else message("Chưa xác minh được điều kiện mở Thời Trang.") end
    end
    actions.Button_fushen=function() if active() and field("Button_fushen"):isVisible() then unsupported(273) end end
    local function popup(kind,options)
        local train=kind=="train"
        local page=layout("UI_heroFormation_hero3_"..kind.."_cell")
        local base=modules(train and "FormationDetailViewTrainPanel" or "FormationDetailViewEquipPanel")
        local child=setmetatable({heroInfo=info,panel=page,button_index=0,pos_x_list={}},{__index=base})
        local events={}
        if train then
            local buttons={{"starsoul","starSoul",108},{"herobreach","herobreach"},{"awake","awake"},
                {"pill","pill"},{"spirit","spirit",68},{"yanwu","yanwu",195}}
            for i,entry in ipairs(buttons) do
                local key,name,node=unpack(entry)
                local button=page:getUIByName("Button_"..name)
                child["button_"..key]=button
                child.pos_x_list[i]=button:getPositionX()
                events["Button_"..name]=function()
                    if not button:isVisible() then return end
                    if node then unsupported(node) else unavailable() end
                end
            end
            for _,key in ipairs({"breach","awake","pill","spirit","yanwu"}) do
                child["image_"..key.."Red"]=page:getUIByName("Image_"..key.."Red")
                child["image_"..key.."Red"]:setVisible(false)
            end
            child:updateButtonStarsoul()
            child:updateButtonBreach()
            child:updateButtonAwake()
            child:updateButtonPill()
            child:updateButtonSpirit()
            child:updateButtonYanwu()
            for _,entry in ipairs(buttons) do
                local button=child["button_"..entry[1]]
                button:setTouchEnabled(button:isVisible())
            end
            -- The stock controller keeps the parent entry at level 1 even
            -- when all six children are hidden. Never mount an empty overlay.
            if child.button_index==0 then
                options.callback_close()
                message("Tướng này chưa có mục Bồi Dưỡng khả dụng.")
                return
            end
        else
            page:getUIByName("Image_armMasterRed"):setVisible(false)
            child.callback_armMaster=function() unsupported(44) end
            child.callback_addArms=function() unsupported(3) end
            child.callback_strength=child.callback_addArms
            events=child:createEventTable()
        end
        page:addEvent(events)
        page:addTouchBeginSoundMap(child:createTabSound())
        page.onDismiss=options.callback_close
        page.root:setTouchEnabled(true)
        page.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED then dismiss(page) end
        end)
        attach(page)
    end
    state.image_equip_xuanzhong=field("Image_equip_xuanzhong")
    state.image_train_xuanzhong=field("Image_train_xuanzhong")
    env.panelNameConst={formationDetailViewTrainPanel="train",formationDetailViewEquipPanel="equip"}
    env.moduleManager={open=popup}
    actions.Button_train=function() if active() and info then original.onButtonTrain(state) end end
    actions.Button_equip=function() if active() and info then original.onButtonEquip(state) end end
end
return visibility
