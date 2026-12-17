-- Read-only DecomposeManager.openLinkById(BUTTON_REFINERY_HERO).
-- No server quote for protected heroes, returns or costs yet. The roster
-- proves ownership and deployment only, never permission to consume a hero.
local vi=require("scripts/vi_VN").heroRecycle
local describe=require("scripts/hero_view")
local tabs=require("scripts/ui/TabButtonList")

local function candidates(roster,profile,avatarPath)
    local rows,seen={},{}
    local json=cjson or package.loaded.cjson
    local function vacant(value)
        return value==nil or (json and value==json.null)
    end
    for _,hero in ipairs(roster.heroes) do
        assert(type(hero.id)=="string" and not seen[hero.id] and type(hero.isMain)=="boolean")
        seen[hero.id]=true
        -- HeroInfo.isOnFormation also checks partner and buddy positions.
        -- HeroEntry currently sends just slot. This is a view of reserves,
        -- not the authoritative set of heroes eligible for recycling.
        if not hero.isMain and vacant(hero.slot) and vacant(hero.partnerPos) and vacant(hero.buddyPos) then
            local name,path,_,quality=describe(hero,profile,avatarPath)
            assert(quality and path and tonumber(hero.level) and tonumber(hero.evolveStep))
            rows[#rows+1]={hero=hero,name=name,path=path,quality=quality}
        end
    end
    -- DecomposeProxy.sortHeroLower with an empty local selection.
    table.sort(rows,function(a,b)
        if a.quality~=b.quality then return a.quality<b.quality end
        if a.hero.evolveStep~=b.hero.evolveStep then return a.hero.evolveStep<b.hero.evolveStep end
        if a.hero.level~=b.hero.level then return a.hero.level<b.hero.level end
        return a.hero.templateId<b.hero.templateId
    end)
    return rows
end

return function(host,parent,layout,active,notify,profile,config,roster,avatarPath)
    local panel,picker
    local selector=require("scripts/lobby_menu")(profile)
    local function message(text) notify(vi.title,text) end
    local function dismiss()
        if picker then
            picker.root:removeFromParentAndCleanup(true)
            picker=nil
        elseif panel then
            panel.root:removeFromParentAndCleanup(true)
            panel=nil
        else return false end
        return true
    end
    local function guarded(fn)
        local ok,reason=pcall(fn)
        if not ok then
            host.log("Hero recycle: "..tostring(reason))
            message(vi.missing)
        end
    end
    local function render(count)
        local root=layout("UI_Decompose_MainPanel")
        local function current() return active() and panel==root and not picker end
        local function blocked() if current() then message(vi.blocked) end end
        local env=setmetatable({
            mainData={userdata=profile,openSwitchData={isAlreadyOpen=function(_,id)
                return selector.gate(id)==true
            end}},
            openSwitchConst=setmetatable({},{__index=function(_,name) return tonumber(name:match("^NODE_(%d+)$")) end}),
            baseJsonUI={new=function(_,name)
                local widget=layout(name)
                function widget:getSize() return self.root:getSize() end
                return widget
            end},
            resPathConst={PublicSource="jsonUI/publicSource/"}
        },{__index=g})
        local modules=require("scripts/controller")({["ui.TabButtonList"]={new=function()
            return setmetatable({_playTouchBeginSound=function() host.playEffect(5) end},{__index=tabs})
        end}},{g=env,CCSize=CCSizeMake,CCPoint=ccp})
        local main=modules("DecomposePanel")
        local heroTag=modules("DecomposeConst").BUTTON_REFINERY_HERO
        root:addEvent(main.createTabEvent({close=function() if current() then dismiss() end end}))
        root:addTouchBeginSoundMap(main.createTabSound())
        root:getUIByName("Image_word"):loadTexture("jsonUI/publicSource/word/public_word_wujianghuishou.png")
        env.richTextConst=modules("RichTextConst")
        env.richTextUtil=modules("RichTextUtil")
        local tip=main.createTipText({},lang("decompose_refinery_hero_tip"),lang("decompose_refinery_soul"),
            lang("decompose_tip_note").." ",lang("decompose_tip_res"))
        root:getUIByName("Panel_des"):addChild(tip)
        local cell=setmetatable({_callBack=blocked},{__index=modules("DecomposeButtonsCell")})
        function cell:addChild(widget) self.root=widget.root end
        function cell:getSize() return self.root:getSize() end
        function cell:setSize(size) self.root:setSize(size) end
        cell:init(heroTag)
        local banned={}
        for i,button in ipairs(cell.tabButtons.btnList) do
            local title=vi.tabs[i]
            button:setTitleText(title)
            local _,letters=title:gsub("[^\128-\191]","")
            button:setTitleFontSize(math.min(20,math.floor(216/letters)))
            if not button:isVisible() then button:setTouchEnabled(false)
            elseif button~=cell.bt_refinery_hero then banned[button]=blocked end
        end
        cell.tabButtons:setDefaultBan(banned)
        root:getUIByName("ListView_choose"):pushBackCustomItem(cell.root)

        local function showPicker()
            if not current() then return end
            local rows=candidates(roster,profile,avatarPath)
            if #rows==0 then message(vi.empty); return end
            local view=layout("UI_Decompose_RefinerySelectPanel")
            local function visible() return active() and panel==root and picker==view end
            local function close() if visible() then dismiss() end end
            local selectPanel=modules("RefinerySelectPanel")
            view:addEvent(selectPanel.createTabEvent({selectComplete=close}))
            view:addTouchBeginSoundMap(selectPanel.createTabSound())
            view:getUIByName("Button_confirm"):setTitleText(vi.close)
            view.root:setTouchEnabled(true)
            view.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then close() end end)
            local list=view:getUIByName("ListView_show")
            list:setDirection(1)
            list:setItemsMargin(2)
            local row
            local colours=modules("QualityColourConst")
            local base=modules("BaseItemIcon")
            for i,entry in ipairs(rows) do
                local column=(i-1)%2
                if column==0 then
                    row=Layout:create()
                    row:setSize(CCSizeMake(928,135))
                    list:pushBackCustomItem(row)
                end
                local item=layout("UI_Decompose_RefinerySelectCell")
                local function get(key) return item:getUIByName(key) end
                get("Image_nike"):setVisible(false)
                get("Image_down"):setVisible(false)
                get("Label_levelNum"):setText(string.format(vi.level,entry.hero.level))
                get("Label_break"):setText(vi.step)
                get("Label_breakNum"):setText(tostring(entry.hero.evolveStep))
                get("Label_name"):setText(entry.name)
                get("Label_name"):setColor(ccc3(colours.getColourByQualityId(entry.quality)))
                g.util.addLabelStroke(get("Label_name"),ccc3(0,0,0))
                local anchor=get("Image_item")
                local icon=setmetatable({},{__index=base})
                icon:ctor()
                icon:setItemInfo({dbItem={quality=entry.quality},small_pic=entry.path,
                    templateId=entry.hero.templateId,num=1},100)
                icon.lblIconNum:setVisible(false)
                icon.root:setPosition(ccp(anchor:getPosition()))
                icon.root:setTouchEnabled(false)
                item.root:addChild(icon.root)
                item.root:addTouchEventListener(function(_,event)
                    if visible() and event==TOUCH_EVENT_ENDED then message(vi.blocked) end
                end)
                item.root:setAnchorPoint(ccp(0,0))
                item.root:setPosition(ccp(column*468,0))
                row:addChild(item.root)
            end
            root.root:addChild(view.root,100)
            picker=view
        end
        local state=setmetatable({currentSelectedButton=heroTag,autoHandler=blocked,refinery=blocked,
            oneBtnRefinery=blocked,goShop=blocked,sell=blocked,goMore=blocked},{__index=modules("RefineryItemPanel")})
        function state:addChild(widget) self.root=widget.root end
        function state:setSize(size) self.root:setSize(size) end
        host.armature("decompose/baowuhecheng_languang_1")
        host.armature("decompose/baowuhecheng_fazhen_1")
        state:init()
        state:initBg()
        state.redImage:setVisible(false)
        state.bt_oneBtnRefinery:setVisible(false)
        state.bt_oneBtnRefinery:setTouchEnabled(false)
        state.bt_refineryConfirm:setTitleText(vi.confirm)
        state.bt_autoAdd:setTitleText(vi.auto)
        local slots=layout("UI_Decompose_Slot"..count)
        local slot=setmetatable({num=count,slotHandler=function() guarded(showPicker) end},{__index=modules("RefinerySlot")})
        for i=1,count do slot["img_addPlus"..i]=slots:getUIByName("Image_add"..i) end
        slots:addEvent(slot:createEventTable())
        slots:addTouchBeginSoundMap(slot:createTabSound())
        slot:plusAction()
        state.panel_slot:addChild(slots.root)
        root:getUIByName("Panel_common"):addChild(state.root)
        parent.root:addChild(root.root,100)
        panel=root
    end
    local function open()
        if panel or not active() then return end
        guarded(function()
            selector.refresh()
            local allowed,required=selector.gate(49)
            if allowed==false then message(string.format(vi.locked,required)); return end
            local threshold=tonumber(config.recover_ten_limit_lv)
            if not allowed or not threshold or threshold<1 then message(vi.missing); return end
            render(profile.level>=threshold and 10 or 5)
        end)
    end
    return open,dismiss,function() return panel~=nil end
end
