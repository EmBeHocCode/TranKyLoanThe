-- Read-only DecomposeManager.openLinkById(BUTTON_REFINERY_HERO).
-- No server quote for protected heroes, returns or costs yet. The roster
-- proves ownership and deployment only, never permission to consume a hero.
local vi=require("scripts/vi_VN").heroRecycle
local describe=require("scripts/hero_view")
local tabs=require("scripts/ui/TabButtonList")
local data=require("scripts/client_data")

-- OpenSwitchData.copyChangeHandler unlocks node 51 on a clear. Verify the
-- 4199 forward and reverse links before requesting any campaign progress.
local function treasureChapter()
    local node=data.row("function_node","function_node",51)
    if tonumber(node.id)~=51 or tonumber(node.require_strongh_id)~=100510
        or tonumber(node.require_lv) or tonumber(node.require_mission_id) or tonumber(node.vip) then return end
    local stage=data.row("copy","strongh",100510)
    if tonumber(stage.id)~=100510 or tonumber(stage.at_copy_id)~=1005 then return end
    local chapter=data.row("copy","copy",1005)
    if tonumber(chapter.id)==1005 and tonumber(chapter.copy_type)==1
        and tonumber(chapter.strongh_number)==10 and tonumber(chapter.strongh_10)==100510 then
        return chapter
    end
end

local function treasureCleared(view,chapter,revision,level)
    if type(view)~="table" or view.status~="ok" then return nil,"campaign_read" end
    if view.revision~=revision or view.level~=level then return nil,"profile_mismatch" end
    if type(view.configRevision)~="string" or #view.configRevision~=64
        or not view.configRevision:match("^%x+$") then return nil,"catalog_revision" end
    if type(view.chapters)~="table" then return nil,"chapter_list" end
    local found
    for _,entry in ipairs(view.chapters) do
        if entry.id==1005 then
            if found then return nil,"duplicate_chapter" end
            found=entry
        end
    end
    if not found then return nil,"missing_chapter" end
    if found.kind~=1 or type(found.open)~="boolean" or type(found.stages)~="table"
        or #found.stages~=10 or type(found.passed)~="number" or found.passed%1~=0
        or found.passed<0 or found.passed>10 then return nil,"chapter_state" end
    -- CampaignService.Evaluate includes locked chapters. A missing peak
    -- force can yield null, which is deliberately distinct from false.
    if not found.open and found.passed~=0 then return nil,"closed_progress" end
    for i=1,10 do
        local expected=tonumber(chapter["strongh_"..i])
        local stage=found.stages[i]
        if not expected or type(stage)~="table" or stage.id~=expected then return nil,"stage_order" end
        if type(stage.open)~="boolean" or (not found.open and stage.open)
            or (i<=found.passed and not stage.open) then return nil,"stage_state" end
    end
    -- The first not-yet-cleared stage can already be visible.
    return found.open and found.passed==10
end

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

return function(host,parent,layout,active,notify,profile,config,roster,avatarPath,heroShop)
    local panel,picker,pending,cleared
    local selector=require("scripts/lobby_menu")(profile)
    local levelGate=selector.gate
    local function matches(ticket)
        return ticket.uid==profile.uid and ticket.revision==tostring(profile.revision) and ticket.level==profile.level
    end
    function selector.gate(id)
        if id~=51 then return levelGate(id) end
        return cleared~=nil and matches(cleared) and levelGate(49)==true
    end
    local function message(text) notify(vi.title,text) end
    local function dismiss()
        if pending then
            pending=nil
        elseif panel and panel.dismissSale then
            -- Back dismisses one layer (filter/confirmation, then preview).
            -- Tab changes retire the parent first. Force disposal in that
            -- case because the sale modal rejects inactive callbacks.
            panel.dismissSale(not panel.saleActive())
        elseif picker then
            picker.root:removeFromParentAndCleanup(true)
            picker=nil
        elseif panel then
            panel.root:removeFromParentAndCleanup(true)
            panel,cleared=nil,nil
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
        local function present() return active() and panel==root and not picker end
        local function current() return present() and not root.dismissSale end
        local function sellFragments()
            if not current() then return end
            selector.refresh()
            local allowed,required=selector.gate(49)
            if allowed~=true then
                message(allowed==false and string.format(vi.locked,required) or vi.missing)
                return
            end
            local level,unlocks=profile.level,profile.levelUnlocks
            root.saleActive=function()
                if not present() then return false end
                if level~=profile.level or unlocks~=profile.levelUnlocks then
                    level,unlocks=profile.level,profile.levelUnlocks
                    selector.refresh()
                    allowed=selector.gate(49)
                end
                return allowed==true
            end
            -- Mount the existing read-only fragment flow above this panel.
            -- Its pending read owns root.dismissSale until cancelled or closed.
            require("scripts/item_sales").openFragments(host,root,layout,root.saleActive,notify)
        end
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
        local tip=main.createTipText({},unpack(vi.tip))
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
        local function quickMenu()
            if not current() then return end
            guarded(function()
                local view
                local function visible() return panel==root and active() and view~=nil and picker==view end
                local function closeMenu() if visible() then dismiss() end end
                local function choose(tag,name)
                    if not current() then return end
                    if tag==heroTag and name=="Button_hero" and cell.bt_refinery_hero:isVisible() then
                        root:getUIByName("ListView_choose"):jumpToPercentHorizontal(0)
                        cell.tabButtons:setDefaultSelect(cell.bt_refinery_hero)
                    else blocked() end
                end
                view=require("scripts/hero_recycle_menu")(host,layout,root.root,profile,selector,config,
                    visible,notify,closeMenu,choose)
                picker=view
            end)
        end
        local state=setmetatable({currentSelectedButton=heroTag,autoHandler=blocked,refinery=blocked,
            oneBtnRefinery=blocked,sell=sellFragments,goMore=quickMenu},{__index=modules("RefineryItemPanel")})
        if heroShop then
            env.shopConst=modules("ShopConst")
            env.shopManager={openShopById=function(_,id)
                if current() and heroShop.accepts(id) then return heroShop.open(id,current) end
                blocked()
            end}
        else state.goShop=blocked end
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
        if panel or pending or not active() then return end
        guarded(function()
            selector.refresh()
            local allowed,required=selector.gate(49)
            if allowed==false then message(string.format(vi.locked,required)); return end
            local threshold=tonumber(config.recover_ten_limit_lv)
            if not allowed or not threshold or threshold<1 then message(vi.missing); return end
            local count=profile.level>=threshold and 10 or 5
            cleared=nil
            local ticket={uid=profile.uid,revision=tostring(profile.revision),level=profile.level}
            local ok,chapter=pcall(treasureChapter)
            if not ok or not chapter or not tostring(ticket.uid):match("^[1-9]%d*$")
                or not ticket.revision:match("^[1-9]%d*$") then
                if host.log then host.log("Hero recycle gate 51: missing chapter link or profile") end
                return render(count)
            end
            pending=ticket
            local function finish(view)
                if pending~=ticket then return end
                pending=nil
                if not active() or not matches(ticket) then return end
                guarded(function()
                    selector.refresh()
                    if selector.gate(49)~=true then message(vi.missing); return end
                    local valid,passed,reason=pcall(treasureCleared,view,chapter,ticket.revision,ticket.level)
                    if valid and passed then cleared=ticket end
                    if host.log then
                        -- Only fixed diagnostic codes, never a raw Lua error or response.
                        local gate=cleared and "open" or (valid and passed==false and "locked"
                            or "unverified reason="..(valid and reason or "malformed_view"))
                        host.log("Hero recycle gate 51: "..gate)
                    end
                    render(count)
                end)
            end
            -- A failed campaign read must not lock the unrelated hero tab.
            if not pcall(function() require("scripts/campaign").read(host,finish) end) then finish(nil) end
        end)
    end
    return open,dismiss,function() return panel~=nil or pending~=nil end
end
