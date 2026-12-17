local describeHero = require("scripts/hero_view")
local controllers = require("scripts/controller")
local models = require("scripts/hero_models")
local visibility = require("scripts/hero_visibility")

-- Template icons only. Skill replacements from gifts, star soul and joint
-- skills need the active battle snapshot, not a guess based on player level.
local function defaultSkills(host,hero,record,state,modules)
    local data=require("scripts/client_data")
    local files=CCFileUtils:sharedFileUtils()
    local function iconPath(name)
        assert(type(name)=="string" and name:match("^[%w_%-]+/[%w_%-]+$"),"invalid icon "..tostring(name))
        local path="gameImage/icon/"..name..".png"
        assert(files:fullPathForFilename(path)~=path,path)
        return path
    end
    local function paint(index,id,draw)
        if not id then return end
        local ok,node,path=pcall(draw,id)
        if ok then
            -- The localized Image_skill1/2/3 captions stay above the artwork.
            state["skill_slot"..index]:addChild(node,-1)
        else
            path="missing "..tostring(node)
        end
        if host.log then host.log("Formation template "..hero.templateId.." icon "..index.." id "..id.." "..path) end
    end
    local function skill(id)
        local row=data.row("skill","skill",id)
        assert(tonumber(row.id)==id and tonumber(row.type)==(id==tonumber(record.com_atk) and 2 or 1),"skill mismatch")
        local path=iconPath(row.icon)
        local reader={getRowById=function(_,key) assert(key==id);return row end}
        local base=controllers(nil,{CCSize=CCSizeMake,g={databaseManager={skillReader=reader},
            resPathConst={Icon="gameImage/icon/"}}})("BaseSkillIcon")
        local node=Layout:create()
        local icon=setmetatable({addChild=function(_,child) node:addChild(child) end,
            setSize=function(_,size) node:setSize(size) end},{__index=base})
        icon:init()
        icon:setSkillId(id,60)
        return node,path
    end
    local function treasure(id)
        local kind=id>100000 and id<=180000 and "item_arm" or id>180000 and id<=200000 and "item_treasure"
            or id>300000 and id<=400000 and "item_jewel"
        local row=data.row("item",assert(kind,"unknown treasure type"),id)
        assert(tonumber(row.id)==id,"treasure mismatch")
        local path=iconPath(row.small_pic)
        local quality=tonumber(row.quality)
        local base=modules("BaseItemIcon")
        assert(base.ColorMap[quality],"unknown treasure quality")
        local badge=setmetatable({},{__index=base})
        badge:ctor()
        badge:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=id,num=1},50)
        badge.iconQuality:setVisible(false)
        badge.lblIconNum:setVisible(false)
        badge.root:setPosition(ccp(-25,-25))
        -- No confirmed awakened slot 7 in this client. Never light the bonus.
        badge.icon:setOpacity(150)
        return badge.root,path
    end
    local arm=tonumber((record.awake_arm or ""):match("^(%d+)"))
    if arm and arm>0 then
        state.skill_slot1:setPositionX(55)
        state.skill_slot2:setPositionX(129)
        paint(3,arm,treasure)
    end
    if files:fullPathForFilename("database/skill.db")~="database/skill.db" then
        paint(1,tonumber(record.com_atk),skill)
        paint(2,tonumber(record.angry_atk),skill)
    end
end

local function bind(host, open, layout, closePanel, profile, avatarPath, notify, unavailable, syncProfile, jump, refreshAppearance)
    local controller = controllers()
    local choice = controller("HeroChoosePanel")
    local item = controller("HeroChooseItem")
    local board, chooser, sourceGuide
    local generation = 0

    local function decode(method)
        local payload = host.bridge(method, {}, "()Ljava/lang/String;")
        local ok, value = pcall((cjson or require("cjson")).decode, payload)
        if ok and type(value) == "table" then return value end
    end

    local function closeGuide()
        if not sourceGuide then return false end
        if sourceGuide.onDismiss then sourceGuide.onDismiss() end
        sourceGuide.root:removeFromParentAndCleanup(true)
        sourceGuide=sourceGuide.parentGuide
        return true
    end
    local function dismiss()
        while closeGuide() do end
        if not chooser then return false end
        if chooser.onDismiss then chooser.onDismiss() end
        chooser.root:removeFromParentAndCleanup(true)
        chooser = nil
        return true
    end

    local function reset()
        dismiss()
        if board and board.position and board.position.releaseLook then board.position.releaseLook() end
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
            catalog_changed = "Điều kiện mở ô đã thay đổi. Đang tải lại đội hình.",
            formation_changed = "Đội hình đã thay đổi. Đang tải lại dữ liệu.",
            slot_locked = "Ô đội hình này còn khóa.",
            formation_duplicate_prototype = "Đội hình đã có cùng loại tướng.",
            unequip_required = "Cần tháo trang bị trước khi rút hoặc thay tướng.",
            bag_full = "Không đủ chỗ trong túi để nhận lại trang bị.",
            capacity_unverified = "Chưa xác minh được sức chứa túi trang bị.",
            equipment_locked = "Chưa đạt cấp mở trang bị.",
            equipment_slot_occupied = "Ô này đã có trang bị.",
            equipment_not_allowed = "Chưa xác minh được loại trang bị này.",
            stale_equipment = "Trang bị đã thay đổi. Đang tải lại dữ liệu.",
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
            if heroes[hero.id] or (hero.isMain and profile.utid and profile.utid~=hero.templateId) then return end
            -- The legacy read path obtains the board and roster separately.
            -- A previous equipment or union calculation cannot describe a new board.
            if type(hero.attributes)=="table" and hero.attributes.ownerRevision~=snapshot.revision then return end
            if type(hero.slot)=="number" then
                local assigned=snapshot.slots[hero.slot]
                if not assigned or assigned.heroId~=hero.id then return end
            end
            local name, portrait, prototype, quality, qualification, resourceKey = describeHero(hero, profile, avatarPath)
            heroes[hero.id] = {id = hero.id, name = name, portrait = portrait, prototype = prototype,
                level = hero.level, isMain = hero.isMain, quality = quality, evolve = hero.evolveStep,
                qualification = qualification,templateId=hero.templateId,attributes=hero.attributes,resourceKey=resourceKey}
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

    local selectCandidates=require("scripts/formation_candidates")
    local detail
    local load, render
    local function chooseHero(snapshot, slot, hero)
        if host.loading and host.loading.busy and host.loading.busy() then return end
        local current = board
        local activeChooser = chooser
        local request={}
        activeChooser.pending=request
        local function accept()
            if board~=current or chooser~=activeChooser or activeChooser.pending~=request then return false end
            activeChooser.pending=nil
            return true
        end
        local function failed() if accept() then readFailed() end end
        local function finished(status)
            if not accept() then return end
            local refresh = status == "ok" or status == "stale_profile" or status == "formation_changed"
                or status=="catalog_changed"
            if status ~= "ok" then changeFailed(status) end
            if refresh then dismiss(); load(slot.slot, false) end
        end
        local proxy = {
            transHeroPos = function(_, target, source)
                host.request("beginSwapHeroes", {target, source, slot.heroId, hero.id, snapshot.revision},
                    "(IILjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z", finished, failed)
            end,
            sendSetHero2PositionRequest = function(_, target, id)
                local expected = type(slot.heroId) == "string" and slot.heroId or ""
                host.request("beginPlaceHero", {target, id, snapshot.revision, expected},
                    "(ILjava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z", finished, failed)
            end,
        }
        choice.onItemButtonTouch({type = choice.TYPE_ON_FORMATION, pos = slot.slot, proxy = proxy},
            {hid = hero.id, formationPos = hero.slot}, {isOnFormation = function() return hero.slot ~= nil end})
    end

    local function showChooser(snapshot, slot, heroes, starter, deploy)
        dismiss()
        local panel = layout("UI_heroFormation_choose")
        chooser = panel
        panel.root:setTouchEnabled(true)
        panel:getUIByName("Label_title"):setText(starter and "Chọn chủ tướng" or "Chọn võ tướng")
        local function active() return chooser==panel and not sourceGuide and not panel.pending end
        panel:addEvent({Panel_2 = function() if active() then dismiss() end end})
        board.root:addChild(panel.root, 10)

        local list = panel:getUIByName("ListView_14")
        local idle,deployed,scores,complete
        if starter then
            idle,deployed,scores,complete={starter},{},{},true
        else
            idle,deployed,scores,complete=selectCandidates(heroes,slot,snapshot.canReplace==true)
        end
        if not complete then message("Thiếu dữ liệu duyên. Đang xếp theo phẩm chất, tiến cấp và cấp tướng.") end
        local badgeEnv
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
                cell:getUIByName("Label_level"):setText("LV." .. entry.level)
                local count=scores[entry]
                local hint=cell:getUIByName("Label_bind")
                hint:setVisible(true)
                hint:setText(count and count>0 and string.format(lang("heroFormation_7"),count) or " ")
                for _, name in ipairs({"Label_aura", "Label_upgrade_level"}) do
                    cell:getUIByName(name):setVisible(false)
                end
                local frame = cell:getUIByName("Image_frame")
                -- Image_frame is a bottom-left anchored hit target. Loading a
                -- full portrait directly into it expands the target over Label_name.
                local size = controller("ItemIconSizeTypeConst").ITEM_ICON_TYPE_100
                frame:ignoreContentAdaptWithSize(false)
                frame:setSize(CCSizeMake(size,size))
                local head=entry.portrait and entry.portrait:match("^gameImage/icon/(.+)%.png$")
                local colours=controller("QualityColourConst")
                if entry.quality and colours.colourTable[entry.quality] then
                    cell:getUIByName("Label_name"):setColor(ccc3(colours.getColourByQualityId(entry.quality)))
                end
                if head and entry.quality and controller("BaseHeroIcon").ColorMap[entry.quality] then
                    if not badgeEnv then
                        badgeEnv=setmetatable({},{__index=g})
                        local modules=controllers(nil,{g=badgeEnv,CCSize=CCSizeMake,CCPoint=ccp})
                        require("scripts/union_icons").bind(modules,badgeEnv)
                    end
                    local badge=badgeEnv.makeBadge()
                    badge:setRecord({init_quality=entry.quality,head_pic=head},size)
                    if entry.resourceKey then require("scripts/content_assets").style(badge.icon,entry.resourceKey,"formation") end
                    frame:addChild(badge.root)
                elseif entry.portrait and not require("scripts/content_assets").load(frame,entry.resourceKey,"formation") then
                    frame:loadTexture(entry.portrait)
                end
                frame:setTouchEnabled(true)
                local title = entry.slot and "Đổi ô" or (type(slot.heroId) == "string" and "Thay tướng" or "Ra trận")
                cell:getUIByName("Button_in"):setTitleText(title)
                cell:addEvent(item.createEventTable({
                    onButtonCallback = function()
                        if not active() then return end
                        if starter then deploy(panel) else chooseHero(snapshot,slot,entry) end
                    end,
                    onTouchIcon = function()
                        if active() then detail(panel,entry,snapshot,nil,heroes,nil,true) end
                    end}))
                cell:addTouchBeginSoundMap(item.createTabSound())
                row:addChild(cell.root)
            end
        end
        if #idle > 0 then group("Chưa ra trận", idle) end
        if #deployed > 0 then group("Đã ra trận", deployed) end
        if #idle + #deployed == 0 then
            group(type(slot.heroId) == "string" and "Chưa có tướng để đổi ô" or "Chưa có tướng để ra trận", {})
        end
    end

    local inspect
    detail=function(parent, hero, snapshot, slot, heroes, refreshRoster, infoOnly, roster, requestedPage)
        if not infoOnly then dismiss() end
        local tabs = require("scripts/ui/TabButtonList")
        local data = require("scripts/client_data")
        local ok, record = pcall(data.row,"hero","hero",hero.templateId)
        if not ok or not record then record={} end
        local context=visibility.bind(profile,hero,record)
        local environment = {priceTypeConst=controller("PriceTypeConst"),openSwitchConst=context.env.openSwitchConst,
            resPathConst=setmetatable({GameImage="gameImage/"},{__index=g.resPathConst}),
            itemIconSizeTypeConst=controller("ItemIconSizeTypeConst"),
            mainData=context.env.mainData,guideManager={nextStep=function() end}}
        -- No verified upgrade_level in the local profile yet. Keep wash locked.
        local policy = context.policy
        local modules = controllers({["game.modules.hero.HeroProxy"]=policy,
            -- The guide loads its own controller with local chapter and shop
            -- bindings in material_guide. Never instantiate its network proxies
            -- while importing HeroDetailPanel's adapter map.
            ["game.modules.heroFormation.component.HeroGuideUIAdapter"]=require("scripts/material_guide"),
            ["game.modules.heroFormation.AttrCalculateUtil"]={getAttr=function(_,info,id) return info:getAttr(id) end},
            ["ui.TabButtonList"]={new=function()
            return setmetatable({_playTouchBeginSound=function() host.playEffect(5) end},{__index=tabs})
        end}}, {g=setmetatable(environment,{__index=g}),CCSize=CCSizeMake,CCPoint=ccp})
        local base = modules("HeroDetailPanel")
        local bound,attributes=pcall(require("scripts/hero_attributes").bind,hero,record,modules,environment,layout)
        if not bound then attributes=nil end
        local panel = layout("UI_heroDetail_main")
        if infoOnly then sourceGuide=panel else chooser=panel end
        panel.root:setTouchEnabled(true)
        parent.root:addChild(panel.root,10)
        local function field(key) return panel:getUIByName(key) end
        local name=field("Label_name")
        name:setText(hero.name..((hero.evolve or 0)>0 and (" +"..hero.evolve) or ""))
        local quality=hero.quality or tonumber(record.init_quality)
        local colored,r,green,b=pcall(modules("QualityColourConst").getColourByQualityId,quality)
        if colored then name:setColor(ccc3(r,green,b)) end
        models.badges(base,panel,record)
        local portraitId=tonumber(record.lh_id) and profile.uid and
            models.displayConfig(profile):getConfig("hero_show_lihui") and
            models.standingId(record,hero.isMain and hero.templateId,profile)
        local drawn,model,key=false
        if portraitId then drawn,model,key=pcall(models.standing,portraitId,host.log) end
        if drawn then
            field("Panel_hero"):addChild(model)
            model:setPosition(ccp(177,-48))
            model:setScale(0.85)
            panel.onDismiss=function()
                model:removeFromParentAndCleanup(true)
                models.releaseStanding(key)
            end
            if host.log then host.log("Detail LIHUI "..portraitId) end
        else
            model=models.create(host,record,hero.isMain and hero.templateId,profile)
            if model then
                models.place(model,record,"detail",165,12,1.25)
                field("Panel_hero"):addNode(model)
                if host.log then host.log("Detail STAND "..hero.templateId) end
            end
        end
        field("Label_levelValue"):setText(tostring(hero.level))
        field("Label_ziZhiValue"):setText(tostring(hero.qualification or ""))
        -- HeroDetailPanel.setHid and setStroke reserve room for the icon.
        for _,key in ipairs({"Button_change","Button_takeOff"}) do
            local button=field(key)
            local enabled=slot ~= nil and not hero.isMain
            button:setVisible(enabled)
            button:setTouchEnabled(enabled)
            button:enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
            button:setTitleOffsetPosition(ccp(15,0))
        end
        for _, key in ipairs({"Image_level_redpoint","Image_jinjie_redpoint","Image_jiangxing_redpoint",
            "Image_bg_star","Image_zhanli","Button_hero"}) do
            local node = host.findWidget(panel.root,key)
            if node then node:setVisible(false) end
        end
        local levelPanel,levelRequest,materialNodes=nil,0,{}
        local sources,levelIds={},{}
        environment.panelNameConst={bagGuidePanel="bagGuidePanel"}
        local function showGuide(route,args,stock)
            if route~="bagGuidePanel" or not stock or args.type~=stock.kind then unavailable(); return end
            local current
            local function active() return current~=nil and sourceGuide==current end
            local ok,view,refreshGuide=pcall(require("scripts/material_guide"),host,layout,modules,profile,args,stock,
                active,closeGuide,jump,function(text) notify(require("scripts/vi_VN").bag.sources,text) end,unavailable)
            if not ok then
                host.log("Material guide: "..tostring(view))
                message("Chưa đọc được thông tin nguồn nguyên liệu.")
                return
            end
            if infoOnly then view.parentGuide=panel end
            current,sourceGuide=view,view
            panel.root:addChild(view.root,100)
            refreshGuide()
        end
        environment.moduleManager={open=function(route,args)
            if chooser~=panel or sourceGuide then return end
            showGuide(route,args,args and sources[args.data])
        end}
        local readingTreasure,treasureRevision
        -- A template or a partial roster cannot establish an active aura.
        local function deployedHeroes()
            local revision=type(hero.attributes)=="table" and hero.attributes.ownerRevision
            if type(revision)~="string" or not revision:match("^%d+$")
                or (snapshot and snapshot.revision~=revision) then return end
            local entries,seen={},{}
            for _,entry in pairs(roster or heroes or {}) do
                if type(entry.slot)=="number" then
                    if type(entry.id)~="string" or seen[entry.id] or type(entry.attributes)~="table"
                        or entry.attributes.ownerRevision~=revision then return end
                    seen[entry.id]=true
                    entries[#entries+1]=entry
                end
            end
            if seen[hero.id] then return entries end
        end
        environment.awakeGuide={playEffectByID=host.playEffect,formationHeroes=deployedHeroes(),open=function(route,args,kind)
            local request,scene,uid=levelRequest,generation,profile.uid
            local function visible()
                return request==levelRequest and scene==generation and profile.uid==uid and ((infoOnly and sourceGuide==panel)
                    or (not infoOnly and chooser==panel and not sourceGuide))
            end
            if readingTreasure or not visible() then return end
            if host.loading and host.loading.busy and host.loading.busy() then return end
            local revision=treasureRevision or (snapshot and snapshot.revision)
                or (type(hero.attributes)=="table" and hero.attributes.ownerRevision)
            local function failed(reason)
                readingTreasure=false
                if not visible() then return end
                if host.log then host.log("Treasure guide: "..reason) end
                message("Túi và đội hình chưa đồng bộ. Hãy mở lại đội hình.")
            end
            local function present(inventory)
                readingTreasure=false
                if not visible() then return end
                -- The equipment snapshot covers arms only. An absent jewel or
                -- treasure is not proof of a zero balance in its own bag.
                if kind=="item_treasure" or kind=="item_jewel" then
                    return showGuide(route,args,{kind="item",table=kind,unknownBalance=true})
                end
                local count=0
                for _,gear in ipairs(inventory.equipment) do
                    if gear.templateId==args.data and type(gear.heroId)~="string" then count=count+1 end
                end
                showGuide(route,args,{kind="item",table=kind,owned=tostring(count)})
            end
            local function received(inventory)
                if not visible() then readingTreasure=false; return end
                if not inventory or type(inventory.revision)~="string" or not inventory.revision:match("^%d+$")
                    or type(inventory.equipment)~="table" then return failed("invalid inventory") end
                if revision==inventory.revision then return present(inventory) end
                -- A profile tick can advance the character revision while the
                -- hero bag stays open. Pair the inventory with ONE fresh,
                -- authenticated formation snapshot, without retrying a write
                -- or replacing the detail panel's combat/level snapshots.
                if snapshot or not roster or not uid or not syncProfile then return failed("revision mismatch") end
                host.request("beginFormationRead",{},"()Z",function(status)
                    if not visible() then readingTreasure=false; return end
                    if status~="ok" then return failed("formation read") end
                    local board,team=decode("formationBoard"),decode("roster")
                    if not board or board.revision~=inventory.revision then return failed("revision changed again") end
                    local ok,entries=pcall(configure,board,team)
                    local current=ok and entries and entries[hero.id]
                    if not current or current.templateId~=hero.templateId or current.isMain~=hero.isMain
                        or current.level~=hero.level or current.evolve~=hero.evolve
                        or current.slot~=(type(hero.slot)=="number" and hero.slot or nil) then
                        return failed("hero changed")
                    end
                    if not syncProfile() or not visible() or tostring(profile.revision)~=board.revision then
                        return failed("profile changed")
                    end
                    treasureRevision=board.revision
                    if host.log then host.log("Treasure guide: roster synchronized") end
                    present(inventory)
                end,function() failed("formation unavailable") end)
            end
            if snapshot and snapshot.inventory then received(snapshot.inventory); return end
            -- The roster has no inventory snapshot. Ignore late reads after a
            -- tab, hero or screen change instead of adding a popup to stale UI.
            readingTreasure=true
            host.request("beginAssetsRead",{},"()Z",function(status)
                received(status=="ok" and decode("ownedAssets"))
            end,function() failed("inventory unavailable") end)
        end}
        local levelQuote,levelPending
        local vi=require("scripts/vi_VN").heroEvolution
        local function refreshDetail(page)
            if chooser~=panel then return end
            dismiss()
            -- A POST can commit even if the follow-up profile read was lost.
            -- Refresh from the authoritative snapshot before opening a new quote.
            if slot then load(slot.slot,false,hero.id)
            elseif refreshRoster then refreshRoster(false,hero.id,page) end
        end
        local function submitLevel(mode)
            if levelPending or chooser~=panel or sourceGuide or not levelPanel or not levelPanel.root:isVisible() then return end
            if host.loading and host.loading.busy and host.loading.busy() then message(vi.busy); return end
            if not levelQuote then message("Chưa có dữ liệu tăng cấp hợp lệ. Hãy mở lại tab."); return end
            if levelQuote.reason=="level_limit" then message("Tướng đã đạt giới hạn cấp."); return end
            if levelQuote.reason=="item_limit" then message("Chưa đủ vật phẩm EXP."); return end
            if not levelQuote.authorized or not levelQuote.authorized[mode] then
                message("Chưa có định mức EXP đã xác minh cho thao tác này."); return
            end
            local quote=levelQuote
            levelPending=quote
            local function finish(code)
                if levelPending~=quote then return end
                levelPending=nil
                if chooser~=panel then return end
                levelQuote=nil
                if code=="ok" then refreshDetail(base.PAGE_LEVELUP); return end
                if not code or code=="server_unavailable" then
                    refreshDetail(base.PAGE_LEVELUP)
                    message(vi.levelUncertain)
                    return
                end
                if code=="catalog_changed" or code=="stale_profile" or code=="level_payment_unavailable" then
                    message("Dữ liệu đã thay đổi. Hãy mở lại thông tin tướng.")
                else message("Chưa xác nhận tăng cấp. Hãy thử lại.") end
            end
            host.request("beginLevelUp",{hero.id,mode,quote.revision,quote.configRevision,quote.authorized[mode]},
                "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;I)Z",finish,finish)
        end
        local function validateOffers(result)
            if result.eligible~=true or type(result.offers)~="table" or #result.offers==0 then return end
            assert(result.heroId==hero.id and result.templateId==hero.templateId and result.level==hero.level)
            assert(result.revision:match("^%d+$") and #result.configRevision==64)
            if type(hero.attributes)=="table" then assert(hero.attributes.ownerRevision==result.revision) end
            local curve=assert(tonumber(record.exp_id))
            local reader=setmetatable({getRowById=function(_,id)
                return data.row("level_up_exp","level_up_exp",id)
            end},{__index=require("scripts/game/dbReader/LevelUpExpReader")})
            assert(reader:getNextLevelNeedExpById(curve,hero.level)==result.levelExp)
            local total=reader:getTotalExpByIdAndLevel(curve,hero.level)+result.currentExp
            local stock,allowed={},{}
            for _,item in ipairs(result.materials) do stock[tostring(item.templateId)]=item end
            for _,offer in ipairs(result.offers) do
                local target=offer.targetLevel
                assert(target>hero.level and target<=result.limit and target==math.floor(target))
                assert(not allowed[offer.mode] and (offer.mode=="auto" or
                    (offer.mode=="single" and target==hero.level+1)))
                local supplied=0
                for id,count in pairs(offer.itemCost) do
                    local stack=assert(stock[id])
                    assert(count>0 and count==math.floor(count) and count<=tonumber(stack.quantity))
                    supplied=supplied+count*stack.unitExp
                end
                assert(supplied>0 and total+supplied==offer.totalExp and offer.totalExp<=9007199254740991)
                local threshold=reader:getTotalExpByIdAndLevel(curve,target)
                if offer.grantedExp~=nil then assert(offer.grantedExp==supplied) end
                if offer.totalExp~=threshold then
                    assert(offer.grantedExp==supplied and target<result.limit)
                    assert(offer.totalExp>threshold and offer.totalExp<threshold+reader:getNextLevelNeedExpById(curve,target))
                end
                assert(reader:getLevelByTotalExp(offer.totalExp,hero.level,curve)==target)
                local index=offer.costIndex
                assert(index==nil or type(index)=="number" and index>=0 and index<=2147483647 and index==math.floor(index))
                allowed[offer.mode]=index or -1
            end
            result.authorized=allowed
        end
        local function displayMaterials(items,stock)
            assert(stock or type(items)=="table" and #items==4)
            local config=data.row("current_config","current_config",1)
            local order=data.fields((config.exp_item:gsub(",","|")),"|")
            assert(#order==4)
            local byId,quantities,exact={},{},{}
            for _,item in ipairs(items or {}) do
                assert(not byId[item.templateId] and type(item.quantity)=="string" and item.quantity:match("^%d+$"))
                byId[item.templateId]=item
                quantities[item.templateId]=tonumber(item.quantity)
            end
            local adapter={itemIcon={},itemPlus={}}
            environment.mainData.bagData={getNumByTempId=function(_,id) return quantities[id] end}
            for index,raw in ipairs(order) do
                local id=tonumber(raw)
                if stock then
                    local amount=data.material(stock,hero,id,false)
                    byId[id]={templateId=id,table=assert(data.itemTable(id)),quantity=amount.held,owned=amount.owned}
                    quantities[id]=tonumber(amount.held)
                end
                local stack=assert(byId[id])
                byId[id]=nil
                local kind=stack.table
                assert(kind=="item_normal" or kind=="item_direct" or kind=="item_randgift" or kind=="item_godarm_gem")
                local row=data.row(kind=="item_normal" and kind or "item",kind,id)
                assert((stock or tonumber(row.hero_provide_exp)==stack.unitExp) and row.small_pic:match("^item/[%w_.-]+$"))
                local path="gameImage/icon/"..row.small_pic..".png"
                local quality=tonumber(row.quality)
                assert(modules("BaseItemIcon").ColorMap[quality] and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
                local icon=setmetatable({},{__index=modules("HeroLvUpItemIcon")})
                icon:ctor()
                -- Like HeroLvUpUIAdapter.initItem, use the runtime size constant.
                -- When TYPE_77 is absent BaseItemIcon keeps its own default.
                icon:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=id,num=quantities[id]},
                    environment.itemIconSizeTypeConst.ITEM_ICON_TYPE_77)
                adapter.itemIcon[id],adapter.itemPlus[id]=icon,levelPanel:getUIByName("Image_plus"..index)
                levelPanel:getUIByName("Image_exp"..index):addChild(icon.root)
                exact[id]=stack.quantity
                materialNodes[index]=icon.root
                levelIds[index]=id
                sources[id]={kind="item",table=stack.table,owned=stack.owned or stack.quantity}
            end
            modules("HeroLvUpUIAdapter").onBagChange(adapter)
            for id,quantity in pairs(exact) do
                -- Keep the exact 64-bit count after the baseline opacity check.
                adapter.itemIcon[id].lblIconNum:setText(quantity)
            end
        end
        local function clearMaterials()
            for _,node in ipairs(materialNodes) do node:removeFromParentAndCleanup(true) end
            materialNodes={}
            for i=1,4 do levelPanel:getUIByName("Image_plus"..i):setVisible(false) end
        end
        local function checkLevel()
            if hero.isMain then unavailable(); return end
            local current=levelRequest
            host.request("beginLevelCheck",{hero.id},"(Ljava/lang/String;)Z",function(status)
                if chooser ~= panel or current~=levelRequest then return end
                local readOnly=status=="materials_only"
                if status ~= "ok" and not readOnly then unavailable(); return end
                local result = decode("levelCheck")
                if not result or result.heroId~=hero.id or result.templateId~=hero.templateId or result.level~=hero.level
                    or (type(hero.attributes)=="table" and hero.attributes.ownerRevision~=result.revision)
                    or (not readOnly and type(result.limit) ~= "number") then
                    readFailed(); return
                end
                if not levelPanel then
                    levelPanel = layout("UI_heroDetail_levelUpBg")
                    local adapter = modules("HeroLvUpUIAdapter")
                    local events = adapter.createEventTable({onButtonAuto=function() submitLevel("auto") end,
                        onButtonLvUp=function(_,n) if n==1 then submitLevel("single") end end,
                        onTouchSlot=function(_,i)
                            if not levelIds[i] then unavailable(); return end
                            adapter.onTouchSlot({itemList=levelIds},i)
                        end})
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
                clearMaterials()
                for i=1,4 do
                    for _,prefix in ipairs({"Label_attrName","Label_attr","Label_attrAdd"}) do
                        levelPanel:getUIByName(prefix..i):setVisible(false)
                    end
                end
                result.authorized=nil
                if not pcall(displayMaterials,result.materials,readOnly and result or nil) then
                    sources,levelIds={},{}
                    clearMaterials()
                    message("Chưa khớp dữ liệu vật phẩm EXP giữa máy chủ và client.")
                elseif readOnly then
                    levelQuote=nil
                elseif not pcall(validateOffers,result) then
                    message("Định mức EXP chưa khớp với client.")
                else
                    levelQuote=result
                end
                -- HeroLvUpUIAdapter.updateValue uses progress within this level, not EXP held in the bag.
                levelPanel:getUIByName("Label_level"):setText(tostring(result.level))
                local known = not readOnly and type(result.currentExp)=="number" and type(result.levelExp)=="number" and result.levelExp>0
                local bar = levelPanel:getUIByName("ProgressBar_7")
                bar:setVisible(known)
                if known then
                    bar:setPercent(result.currentExp/result.levelExp*100)
                    if attributes and type(hero.attributes)=="table" and hero.attributes.ownerRevision==result.revision then
                        pcall(attributes.level,levelPanel,result)
                    end
                end
                levelPanel:getUIByName("Label_exp"):setText(readOnly and "Chưa có định mức EXP" or known and (result.currentExp .. "/" .. result.levelExp)
                    or (result.reason=="level_limit" and "Đã đạt giới hạn cấp" or "Chưa có dữ liệu EXP"))
            end,readFailed)
        end
        local state = {panel=panel, type=slot and base.TYPE_FORMATION or base.TYPE_DEFAULT,
            is_show_only_page_info=infoOnly,
            button_evaluate=field("Button_evaluate"),setTabBtnListVisible=base.setTabBtnListVisible,
            heroInfo=context.info}
        local progressPage,infoPage,auxPage
        function state:_tabBtnsHandler(page)
            if levelPending or (progressPage and progressPage.back()) then return end
            if infoOnly then
                if sourceGuide~=panel or page~=base.PAGE_INFO then return end
            elseif chooser~=panel then return
            else closeGuide() end
            self:refreshMenu(page)
            self.button_evaluate:setTouchEnabled(self.button_evaluate:isVisible() and page~=base.PAGE_EVALUATE)
            sources,levelIds={},{}
            levelRequest=levelRequest+1
            levelQuote=nil
            if infoPage then infoPage.root:setVisible(page==base.PAGE_INFO) end
            if levelPanel then levelPanel.root:setVisible(false) end
            if progressPage then progressPage.root:removeFromParentAndCleanup(true); progressPage=nil end
            if auxPage then auxPage.root:removeFromParentAndCleanup(true); auxPage=nil end
            if page == base.PAGE_LEVELUP then checkLevel()
            elseif page==base.PAGE_GUIDE and not hero.isMain then
                local request=levelRequest
                local function active() return chooser==panel and request==levelRequest end
                local success,view,refresh=pcall(require("scripts/material_guide"),host,layout,modules,profile,
                    {type="hero",data=hero.templateId,inlineHero=true},{table="hero"},
                    active,dismiss,jump,message,unavailable)
                if success then
                    auxPage=view
                    panel.root:addChild(view.root)
                    refresh()
                else
                    host.log("Hero sources: "..tostring(view))
                    message(require("scripts/vi_VN").heroGuideMissing)
                end
            elseif page==base.PAGE_EVALUATE and not infoOnly and state.button_evaluate:isVisible() then
                local request=levelRequest
                local function active() return chooser==panel and request==levelRequest end
                auxPage=require("scripts/hero_evaluate").open(layout,panel,context.info,modules,profile,active,message)
            elseif page==base.PAGE_DENSITY then
                auxPage=require("scripts/hero_star").open(layout,panel,hero,record,modules,profile,unavailable,message,avatarPath)
            elseif page == base.PAGE_PROGRESS then
                local request=levelRequest
                local function active() return chooser==panel and request==levelRequest end
                progressPage=require("scripts/hero_evolution").open(host,layout,panel,hero,record,
                    modules,environment,decode,active,function() refreshDetail(base.PAGE_PROGRESS) end,
                    function(value) notify(vi.heading,value) end,unavailable,attributes,sources)
            elseif page == base.PAGE_INFO then
                if not infoPage and attributes then
                    local success,result=pcall(attributes.open,panel)
                    if success then infoPage=result end
                end
                if not infoPage then message("Chưa có dữ liệu thuộc tính khớp với tướng này.") end
            else unavailable() end
        end
        function state:onButtonChange()
            if chooser~=panel or levelPending or (progressPage and progressPage.back()) then return end
            if slot and not hero.isMain then showChooser(snapshot,slot,heroes) end
        end
        function state:onButtonTakeOff()
            if chooser~=panel or levelPending or (progressPage and progressPage.back()) then return end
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
            if key ~= "Button_change" and key ~= "Button_takeOff" and key~="Button_group" and key~="Button_zhankai" then actions[key] = unavailable end
        end
        local collapse=visibility.detail(panel,state,base,context,actions,function()
            return chooser==panel or sourceGuide==panel
        end,unavailable)
        actions.Button_back = function()
            if levelPending or (progressPage and progressPage.back()) then return end
            if collapse() then return end
            if infoOnly then
                if sourceGuide==panel then closeGuide() end
            elseif chooser==panel then dismiss() end
        end
        -- BagSoulCell supplies the ordered instance IDs, never template IDs.
        -- Formation and read-only selectors do not supply a queue.
        if roster then
            local ids,entries={},{}
            for _,entry in ipairs(roster) do
                if not entry.id or entries[entry.id] then entries={}; break end
                ids[#ids+1],entries[entry.id]=entry.id,entry
            end
            if entries[hero.id] then
                local queue=setmetatable({},{__index=modules("CircularQueue")})
                queue:init(ids,hero.id)
                state.queue=queue
                function state:touchChangeHero()
                    local target=entries[self.queue.currentItem.value]
                    if target and target.id~=hero.id then
                        inspect(parent,target,refreshRoster,roster,self.currentAdapterPage)
                    end
                end
                local function move(handler)
                    if chooser==panel and not sourceGuide and not levelPending
                        and not (progressPage and progressPage.back()) then handler(state) end
                end
                for _,key in ipairs({"Button_left","Button_right"}) do
                    field(key):setVisible(true)
                    field(key):setTouchEnabled(true)
                end
                actions.Button_left=function() move(base.onTouchLeft) end
                actions.Button_right=function() move(base.onTouchRight) end
            end
        end
        panel.back=actions.Button_back
        panel:addEvent(actions)
        panel:addTouchBeginSoundMap(base.createTabSound())
        base.initTabButtons(state,base.PAGE_INFO)
        local page=base.PAGE_INFO
        if requestedPage==base.PAGE_EVALUATE and state.button_evaluate:isVisible() then
            page=requestedPage
            state.tabButtons:setDefaultSelect(state.button_evaluate)
        elseif requestedPage and state.btnList[requestedPage] and state.btnList[requestedPage]:isVisible() then
            page=requestedPage
            base.changeTabButtonsDefaultSelect(state,page)
        end
        state:_tabBtnsHandler(page)
    end

    -- Keep the original formation view, selector, slot order and touch dispatch.
    -- Only the ordinary arm types have a local inventory and a checked gate.
    local function showPosition(parent, snapshot, slot, heroes, slots)
        local hero = heroes[slot.heroId]
        if not slot.unlocked then return end
        if parent.position then
            if parent.position.releaseLook then parent.position.releaseLook() end
            parent.position.root:removeFromParentAndCleanup(true)
        end
        local view = layout("UI_heroFormation_hero3")
        parent.position = view
        parent.root:addChild(view.root,1)
        for i=1,6 do slots:getUIByName("Image_select"..i):setVisible(i==slot.slot) end
        view:getUIByName("Label_heroName"):setText(hero and hero.name or "")
        local function active() return board==parent and parent.position==view end
        local function submit(item,equip,source,previous)
            local dialog = chooser
            if not dialog or not active() then return end
            local method = "beginChangeEquipment"
            local args = {slot.slot,hero.id,item.id,snapshot.revision,item.revision,equip}
            local signature = "(ILjava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;I"
            if source or previous then
                method = "beginMoveEquipment"
                args[6],args[7],args[8] = source or 0,previous and previous.id or "",previous and previous.revision or ""
                signature = signature .. "Ljava/lang/String;Ljava/lang/String;"
            end
            host.request(method,args,signature..")Z",function(status)
                    if not active() or chooser~=dialog then return end
                    if status~="ok" then changeFailed(status) end
                    if status=="ok" or status=="stale_profile" or status=="stale_equipment" or status=="formation_changed" then
                        dismiss(); load(slot.slot,false,hero.id)
                    end
                end,readFailed)
        end
        local inventory=snapshot.inventory
        local ok,record=pcall(function() return hero and require("scripts/client_data").row("hero","hero",hero.templateId) end)
        local context=visibility.bind(profile,hero,ok and record or {})
        local function allowed(_,node,tips)
            if node~=3 or not tips then
                local isOpen,level=context.gate(node)
                if tips and not isOpen then
                    if level then message("Mở ở cấp "..level..".") else unavailable() end
                end
                return isOpen==true
            end
            if not inventory or type(inventory.equipmentLevel)~="number" then unavailable(); return false end
            if profile.level < inventory.equipmentLevel then
                message("Trang bị mở ở cấp "..inventory.equipmentLevel.."."); return false
            end
            return true
        end
        local env=context.env
        env.mainData.openSwitchData.isAlreadyOpen=allowed
        env.mainData.heroFormationData={position={[slot.slot]=hero and hero.id}}
        local noReminder={ins=function(self) return self end,checkRedPoint=function() return false end}
        local effects=setmetatable({}, {__index=function(_,key)
            return require("scripts/ui/UIEffectUtil")[key]
        end})
        local modules = controllers({["ui.UIEffectUtil"]=effects,["game.modules.hero.HeroProxy"]=context.policy,
            ["game.modules.heroPill.main.HeroPillProxy"]=noReminder,
            ["game.modules.heroFormation.FormationUtil"]={getPositionSpiritRpState=function() return false end}},{
            g=setmetatable(env,{__index=g}),AudioEngine={playEffectByID=host.playEffect}})
        local group = modules("HeroArmSlotGroup")
        local original = modules("FormationDetailView")
        if hero then
            local ok,right=pcall(require("scripts/formation_unions"),view,hero,heroes,snapshot,layout,
                function() return active() and not chooser end,
                function(dialog) chooser=dialog end,dismiss,unavailable,message,
                function(dialog,make)
                    if chooser~=dialog or sourceGuide or not active() then return end
                    local mounted
                    local function current() return mounted~=nil and active() and chooser==dialog and sourceGuide==mounted end
                    local function back() if current() then closeGuide() end end
                    local prepared,child,start=pcall(make,current,back,host,profile,jump)
                    if not prepared then unavailable(); return end
                    mounted,sourceGuide=child,child
                    dialog.root:addChild(child.root,30)
                    if start then start() end
                end)
            if not ok then message("Chưa đọc được thông tin duyên tướng.")
            elseif right and type(record)=="table" then
                local painted,why=pcall(defaultSkills,host,hero,record,right,modules)
                if not painted and host.log then host.log("Formation skill icons: "..tostring(why)) end
            end
        end
        local function metadata(row)
            local ok, record = pcall(require("scripts/client_data").row,"item","item_arm",row.templateId)
            return ok and record or {}
        end
        local selectArm
        local function showWorn(item)
            local info = layout("UI_armAndTreasure_main")
            chooser=info
            require("scripts/equipment_detail").bind(host,layout,info,item,metadata(item),inventory,profile,{
                owner=hero.name,active=function() return active() and chooser==info end,
                dismiss=dismiss,message=message,unavailable=unavailable,
                refresh=function() load(slot.slot,false,hero.id) end,
                takeOff=function() if active() and chooser==info then submit(item,0) end end,
                change=function() if active() and chooser==info then selectArm(nil,item.position,item) end end})
            parent.root:addChild(info.root,10)
        end
        selectArm = function(_,kind,previous)
            local bag,worn={},{}
            for _, row in ipairs(inventory.equipment) do
                if not previous and row.heroId==hero.id and row.position==kind then showWorn(row); return end
                if row.equipType==kind then
                    if type(row.heroId)~="string" then bag[#bag+1]=row
                    elseif row.heroId~=hero.id and row.position==kind and heroes[row.heroId] and heroes[row.heroId].slot then
                        worn[#worn+1]=row
                    end
                end
            end
            if #bag+#worn==0 then message("Chưa có trang bị phù hợp đã xác minh."); return end
            if previous then dismiss() end
            local select = layout("UI_heroFormation_armChoose")
            local list = select:getUIByName("ListView_10")
            local base = modules("ArmSelectItem")
            local function addCell(gear,line,i)
                local cell=layout("UI_heroFormation_armChooseItem")
                cell.root:setAnchorPoint(ccp(0,0))
                cell.root:setPosition(ccp(((i-1)%2)*468,0))
                local record=metadata(gear)
                cell:getUIByName("Label_name"):setText(record.name or ("#"..gear.templateId))
                cell:getUIByName("Label_level"):setText(type(gear.level)=="number" and ("Lv."..gear.level) or "")
                for _,key in ipairs({"Label_progress","Label_union"}) do cell:getUIByName(key):setVisible(false) end
                local owner=heroes[gear.heroId]
                cell:getUIByName("Label_hero"):setText(owner and string.format(lang("arm_28"),owner.name) or " ")
                cell:getUIByName("Button_equip"):setTitleText(lang(owner and "arm_30" or "arm_31"))
                local state = setmetatable({arm={type=kind,dbItem=record,formationPos=owner and owner.slot},formationPos=slot.slot,
                    _nextGuideStep=function() end,onTouchIcon=unavailable,
                    proxy={sendAddArmingRequest=function() submit(gear,1,nil,previous) end,
                        sendTransferArmingRequset=function(_,source) submit(gear,1,source,previous) end}}, {__index=base})
                cell:addEvent(state:createEventTable())
                if not pcall(require("scripts/hero_attributes").armLabels,modules,env,state,cell,gear,record) then
                    cell:getUIByName("Label_union"):setText("Chưa khớp chỉ số")
                    cell:getUIByName("Label_union"):setVisible(true)
                end
                cell:addTouchBeginSoundMap(state:createTabSound())
                line:addChild(cell.root)
            end
            local function section(title,rows)
                local heading=layout("UI_heroFormation_armChooseItem_title")
                heading:getUIByName("Label_title"):setText(lang(title))
                list:pushBackCustomItem(heading.root)
                local line
                for i,gear in ipairs(rows) do
                    if i%2==1 then
                        line=Layout:create()
                        line:setSize(CCSizeMake(936,140))
                        list:pushBackCustomItem(line)
                    end
                    addCell(gear,line,i)
                end
            end
            local selector = setmetatable({checkBox=select:getUIByName("CheckBox_12"),
                getArms=function() return {bag=bag,worn=worn} end,getBagArms=function() return {bag=bag} end,
                listView={resetData=function(_,rows)
                    list:removeAllItems()
                    section("arm_32",rows.bag)
                    if rows.worn then section("arm_34",rows.worn) end
                end}}, {__index=modules("ArmSelectPanel")})
            local actions=selector:createEventTable()
            actions.Panel_2=dismiss
            select:addEvent(actions)
            selector.checkBox:setSelectedState(false)
            selector.listView:resetData(selector:getArms())
            chooser=select
            select.root:setTouchEnabled(true)
            parent.root:addChild(select.root,10)
        end
        local actions = original.createEventTable({})
        for key in pairs(actions) do actions[key]=unavailable end
        actions.Panel_touch=function()
            if not active() or chooser then return end
            if hero then detail(parent,hero,snapshot,slot,heroes)
            else showChooser(snapshot,slot,heroes) end
        end
        local touch=view:getUIByName("Panel_touch")
        touch:setTouchEnabled(true)
        local model
        if hero then
            model=ok and models.create(host,record,hero.isMain and hero.templateId,profile)
            if model then models.place(model,record,"formation",160,-80,1.38) end
        else
            -- The baseline empty-slot sketch is a packed frame, not a loose PNG.
            model=CCSprite:createWithSpriteFrameName("heroFormation_sketch.png")
            if model then
                model:setAnchorPoint(ccp(0,0))
                model:setPosition(ccp(-35,-80))
            end
        end
        if model then
            touch:addNode(model)
            -- The original gesture reads the armature position and snaps back
            -- before navigating. Never send a formation mutation on swipe.
            local scene={listView=parent:getUIByName("ListView_hero"),
                moveListView=modules("FormationScene").moveListView}
            local proxy={}
            function proxy:isbattleNumOpen(index)
                local target=snapshot.slots[index]
                return active() and not chooser and target and target.unlocked and (index~=1 or heroes[target.heroId]~=nil)
            end
            function scene:setIndex(index)
                showPosition(parent,snapshot,snapshot.slots[index],heroes,slots)
            end
            local gesture=setmetatable({panel_hero=touch,armature=model,armature_x=model:getPositionX(),
                currentPosition=slot.slot,proxy=proxy,formationScene=scene,ui=view,
                onTouchPanelHero=actions.Panel_touch}, {__index=original})
            function gesture:moveEndPlayUIEffect()
                -- setIndex replaces this view, so animate the new widgets only.
                local nextView=parent.position
                if board~=parent or not nextView or nextView==view or not nextView.gesture then return end
                local target=nextView.gesture
                local animation=setmetatable({}, {__index=modules("FormationDetailViewUIEffectUtil")})
                animation:regUI(nextView)
                target.formationDetailViewUIEffectUtil=animation
                original.moveEndPlayUIEffect(target)
            end
            view.gesture=gesture
            actions.Panel_touch=nil
            original.addEventPanelHero(gesture)
        end
        visibility.position(view,context,modules,actions,function() return active() and not chooser end,
            unavailable,message,layout,function(child)
                chooser=child
                parent.root:addChild(child.root,20)
            end,function(child) if active() and chooser==child then dismiss() end end,function()
                if not active() or chooser or not hero or not hero.isMain then return end
                local function current(child) return active() and chooser==child end
                local function close(child) if current(child) then dismiss() end end
                local ok,child=pcall(function()
                    return require("scripts/fashion_view")(host,layout,profile,context,current,close,
                        function(text,title) notify(title or "Thời Trang",text) end,refreshAppearance,parent.root,syncProfile)
                end)
                if not ok or not child then
                    if host.log then host.log("Fashion panel unavailable: "..tostring(child)) end
                    message("Chưa đọc được dữ liệu Thời Trang của chủ tướng.")
                    return
                end
                chooser=child
                parent.root:addChild(child.root,20)
            end)
        for i=1,9 do
            local key="Image_slot"..i
            local exposed=i<=6 or i==7 and context.preview(55) or i==8 and context.preview(74)
                or i==9 and context.open(nil,94)
            view:getUIByName(key):setTouchEnabled(exposed)
            view:getUIByName("Image_slot_red"..i):setVisible(false)
            actions[key]=function()
                if exposed and active() and not chooser then
                    if not hero then unavailable(); return end
                    if i>4 then
                        local node=({[5]=56,[6]=56,[7]=55,[8]=74,[9]=94})[i]
                        if allowed(nil,node,true) then unavailable() end
                    else group.onTouchSlot({currentPosition=slot.slot,showArmView=selectArm},i) end
                end
            end
        end
        -- Bind the stock switch to the same armature that receives the
        -- formation swipe. Swap only after the next visual is ready.
        local gesture=view.gesture
        if gesture and hero and ok and tonumber(record.lh_id) and profile.uid then
            local id=models.standingId(record,hero.isMain and hero.templateId,profile)
            local config=models.displayConfig(profile)
            local mode=config:getConfig("hero_show_lihui")
            local pref={getConfig=function() return mode end,setConfig=function(_,_,value) mode=value end}
            env.mainData.configData=pref
            gesture.heroInfo={record={lh_id=id}}
            gesture.button_hero=view:getUIByName("Button_hero")
            gesture.button_lihuiPreview=view:getUIByName("Button_spine")
            function gesture:removeHeroView() end -- defer removal until a replacement loads
            function view.releaseLook()
                if gesture.armature then
                    gesture.armature:removeFromParentAndCleanup(true)
                    gesture.armature=nil
                end
                models.releaseStanding(gesture.portraitKey)
                gesture.portraitKey=nil
            end
            function gesture:addLihuiSprite()
                local loaded,root,key=pcall(models.standing,id,host.log)
                if not loaded then
                    mode=false
                    if host.log then host.log("Formation standing unavailable "..tostring(id)) end
                    return
                end
                view.releaseLook()
                self.armature,self.armature_x,self.portraitKey=root,172,key
                root:setPosition(ccp(172,-100))
                touch:addChild(root)
                if host.log then host.log("Formation LIHUI "..id) end
            end
            function gesture:addArmature()
                local small=models.create(host,record,hero.isMain and hero.templateId,profile)
                if not small then mode=true;return end
                view.releaseLook()
                self.armature,self.armature_x=small,160
                models.place(small,record,"formation",160,-80,1.38)
                touch:addNode(small)
                if host.log then host.log("Formation STAND "..hero.templateId) end
            end
            if mode then gesture:addLihuiSprite() end
            original.updateButtonHero(gesture)
            actions.Button_hero=function()
                if not active() or chooser or not gesture.button_hero:isVisible() or gesture.can_touch_panle_hero==false then return end
                local old=mode
                original.onButtonHero(gesture)
                if mode~=old then config:setConfig("hero_show_lihui",mode)
                else message("Chưa nạp được dạng hiển thị còn lại của tướng này.") end
            end
        end
        view:addEvent(actions)
        view:addTouchBeginSoundMap(original.createTabSound())
        if hero and inventory then
            for _, item in ipairs(inventory.equipment) do
                if item.heroId==hero.id and group.arm2Slot[item.position] then
                    local record=metadata(item)
                    local name=record.small_pic
                    if type(name)=="string" and name:match("^[%w_]+/[%w_.-]+$") then
                        local path="gameImage/icon/"..name..".png"
                        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
                            local widget=view:getUIByName("Image_slot"..group.arm2Slot[item.position])
                            if not require("scripts/content_assets").load(widget,record.resourceKey,"formation") then
                                widget:loadTexture(path)
                            end
                        end
                    end
                end
            end
        end
    end

    local function assignStarter(snapshot, selection)
        local current = board
        if not current or current.savingMain or (host.loading and host.loading.busy and host.loading.busy()) then return end
        current.savingMain=true
        if selection then selection.pending=true end
        local function finish(status)
            if board~=current then return end
            current.savingMain=nil
            if selection and chooser~=selection then return end
            if selection then selection.pending=nil end
            local refresh=status=="ok" or status=="stale_profile" or status=="formation_changed" or status=="catalog_changed"
            if not status then readFailed() elseif status~="ok" then changeFailed(status) end
            if refresh then
                if selection then dismiss() end
                load(1,selection and status=="ok" and "lineup" or false)
            end
        end
        host.request("beginSetFormation", {1, snapshot.revision}, "(ILjava/lang/String;)Z", finish, function() finish(nil) end)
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
            if hero and hero.portrait and not require("scripts/content_assets").load(icon,hero.resourceKey,"formation") then
                icon:loadTexture(hero.portrait)
            end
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
                elseif hero then showPosition(panel,snapshot,slot,heroes,slots)
                elseif index == 1 then assignStarter(snapshot)
                else showChooser(snapshot, slot, heroes) end
            end
        end
        slots:getUIByName("Image_red"):setVisible(false)
        slots:addEvent(callbacks)
        panel:getUIByName("ListView_hero"):pushBackCustomItem(slots.root)
        local function showLineup()
            if board~=panel or chooser then return end
            local function current(child) return board==panel and chooser==child end
            local function leave(reload)
                dismiss()
                if reload then load(selected,false) end
            end
            local ok,child=pcall(require("scripts/battle_lineup"),host,layout,profile,snapshot,heroes,
                current,leave,message,unavailable)
            if not ok then
                if host.log then host.log("Lineup: "..tostring(child)) end
                message("Không đọc được bố trận. Hãy tải lại đội hình.")
                return
            end
            chooser=child
            panel.root:addChild(child.root,20)
        end
        panel:addEvent({Button_exit = function() if not chooser then closePanel() end end, Button_lineUp = function()
            if board~=panel or chooser or panel.savingMain then return end
            local first=snapshot.slots[1]
            if not heroes[first.heroId] then
                if not first.unlocked then return callbacks.Image_slot1() end
                local starter
                for _,candidate in pairs(heroes) do
                    if candidate.isMain and not candidate.slot then
                        if starter then return readFailed() end
                        starter=candidate
                    end
                end
                if not starter then return readFailed() end
                -- Dev shortcut. Only an explicit choice commits the starter.
                return showChooser(snapshot,first,heroes,starter,function(selection)
                    assignStarter(snapshot,selection)
                end)
            end
            -- A previous snapshot may predate a server restart with the
            -- reviewed placement schedule. Re-read once on an explicit open.
            if type(snapshot.lineup)~="table" then load(selected,"lineup") else showLineup() end
        end})
        panel:addTouchBeginSoundMap(controller("FormationScene").createTabSound())
        local reopen=enterSlot=="lineup"
        if enterSlot and not reopen and selected and selected > 1 then
            local slot = snapshot.slots[selected]
            if slot and slot.unlocked and enterSlot=="town" and heroes[slot.heroId] then
                showPosition(panel,snapshot,slot,heroes,slots)
            elseif slot and slot.unlocked then showChooser(snapshot,slot,heroes)
            elseif slot then callbacks["Image_slot" .. selected]() end
        elseif snapshot.slots[selected] and heroes[snapshot.slots[selected].heroId] then
            showPosition(panel,snapshot,snapshot.slots[selected],heroes,slots)
        end
        if reopen then
            if not heroes[snapshot.slots[1].heroId] then readFailed()
            else showLineup() end
        end
    end

    load = function(selected, enterSlot, selectedHeroId)
        local requested = generation
        host.request("beginFormationRead", {}, "()Z", function(status)
            if requested ~= generation then return end
            if status ~= "ok" then readFailed(); return end
            local snapshot, roster = decode("formationBoard"), decode("roster")
            if syncProfile and not syncProfile() then readFailed(); return end
            local heroes = configure(snapshot, roster)
            if not heroes then readFailed(); return end
            local function show()
                if requested ~= generation then return end
                -- Another update can move or remove the selected hero while a POST is in flight.
                if selectedHeroId then
                    local hero=heroes[selectedHeroId]
                    selected=hero and hero.slot
                    if not selected or not snapshot.slots[selected].unlocked then
                        render(snapshot,heroes,0,false)
                        message(require("scripts/vi_VN").heroNoLongerDeployed)
                        return
                    end
                end
                render(snapshot, heroes, selected or 1, enterSlot)
            end
            local function mount()
                if requested ~= generation then return end
                if not board and host.loading then host.loading.switch(show, readFailed) else show() end
            end
            -- Finish both reads before starting the scene transition, which owns the loading overlay.
            if type(snapshot.dischargeLevel) ~= "number" then mount(); return end
            snapshot.inventory=nil
            host.request("beginAssetsRead",{},"()Z",function(status)
                if requested~=generation then return end
                local inventory = status=="ok" and decode("ownedAssets")
                if inventory and inventory.revision==snapshot.revision and type(inventory.equipment)=="table" then
                    snapshot.inventory=inventory
                else
                    message("Túi và đội hình chưa đồng bộ. Hãy mở lại đội hình.")
                end
                mount()
            end,mount)
        end, readFailed)
    end

    -- CopyInfo opens FormationPanel directly. Keep its draft separate from
    -- FormationScene and invalidate the calling snapshot after a save.
    local function campaignLineup(parent,visible,finished)
        if not visible() or chooser then return end
        local requested=generation
        local function valid() return requested==generation and visible() end
        local function failed() if valid() then finished(false); readFailed() end end
        host.request("beginFormationRead",{}, "()Z",function(status)
            if not valid() then return end
            if status~="ok" or chooser then failed(); return end
            local snapshot,roster=decode("formationBoard"),decode("roster")
            if syncProfile and not syncProfile() then failed(); return end
            local heroes=configure(snapshot,roster)
            if not heroes then failed(); return end
            local function current(child) return valid() and child==chooser end
            local function leave(changed,savedFrom)
                if not valid() then return end
                dismiss()
                finished(changed,savedFrom)
            end
            local ok,child=pcall(require("scripts/battle_lineup"),host,layout,profile,snapshot,heroes,
                current,leave,message,unavailable)
            if not ok then failed(); return end
            chooser=child
            parent.root:addChild(child.root,110)
        end,failed)
    end

    inspect=function(parent,hero,refreshRoster,roster,page)
        local name, _, _, _, qualification = describeHero(hero,profile,avatarPath)
        detail(parent,{id=hero.id,name=name,level=hero.level,isMain=hero.isMain,qualification=qualification,
            templateId=hero.templateId,evolve=hero.evolveStep,attributes=hero.attributes,slot=hero.slot},
            nil,nil,nil,refreshRoster,false,roster,page)
    end
    return {campaignLineup=campaignLineup,open = function(slot,fromTown) load(slot, fromTown and "town" or slot ~= nil) end, dismiss = function()
            if closeGuide() then return true end
            if chooser and chooser.back then chooser.back(); return true end
            return dismiss()
        end, reset = reset,
        inspect=inspect}
end

return bind
