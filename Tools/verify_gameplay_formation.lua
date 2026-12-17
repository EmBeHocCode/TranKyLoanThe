-- Synthetic server fixtures and mock widgets validate routing, not Cocos rendering.
local function widget()
    local node = {children = {}}
    function node:addChild(child) self.children[#self.children + 1] = child end
    function node:pushBackCustomItem(child) self:addChild(child) end
    function node:setText(value) self.text = value end
    function node:setPercent(value) self.percent = value end
    function node:setOpacity(value) self.opacity=value end
    function node:ignoreContentAdaptWithSize(value) self.ignoreSize=value end
    function node:setSelectedState(value) self.selected=value end
    function node:getSelectedState() return self.selected end
    function node:setTitleText(value) self.text = value end
    function node:setTitleOffsetPosition(point) self.titleOffset=point end
    function node:getTitleText() return self.text end
    function node:getPosition() return self:getPositionX(), self:getPositionY() end
    function node:setVisible(value) self.visible = value end
    function node:isVisible() return self.visible end
    function node:setTag(value) self.tag = value end
    function node:setColor(value) self.color = value end
    function node:setTitleColor() end
    function node:setBright() end
    function node:setScale(v) self.sx,self.sy=v,v end
    function node:getScaleX() return self.sx or 1 end
    function node:getScaleY() return self.sy or 1 end
    function node:setScaleX(v) self.sx=v end
    function node:setScaleY(v) self.sy=v end
    function node:getAnchorPoint() return self.anchor or ccp(0,0) end
    function node:setZOrder() end
    function node:setTitleFontSize(size) self.fontSize=size end
    function node:setFontSize(size) self.fontSize=size end
    function node:setFontName(font) self.font=font end
    function node:setTextAreaSize(area) self.area=area end
    function node:setTextHorizontalAlignment() end
    function node:getScale() return 1 end
    function node:loadTextureNormal(path) self.normal=path end
    function node:enableTitleStroke() end
    function node:addTouchEventListener(fn) self.click = fn end
    function node:jumpToTop() end
    function node:setItemsMargin() end
    function node:removeAllItems() self.children = {} end
    function node:addEventListenerScrollView(cb) self.scroll=cb end
    function node:jumpToPercentHorizontal(f) self.percent=f end
    function node:jumpToPercentBothDirection(p) self.jump=p end
    function node:setInnerContainerSize(size) self.inner=size end
    function node:getInnerContainerSize() return self.inner or {width=341*#self.children} end
    function node:removeAllChildrenWithCleanup() self.children={} end
    function node:getParent() return self.parent end
    function node:removeAllNodes() self.children={} end
    function node:setTextureRect(rect) self.rect=rect end
    function node:setFlipX(value) self.flip=value end
    function node:getInnerContainer() return self end
    function node:runAction(action) action() end
    function node:stopAllActions() self.stopped=true end
    function node:addNode(child) self:addChild(child) end
    function node:getContentSize() return self:getSize() end
    function node:getVirtualRenderer() return self end
    function node:setTouchEnabled(value) self.touch = value end
    function node:loadTexture(value) self.portrait = value end
    function node:removeFromParentAndCleanup() self.removed = true end
    function node:getSize() return {width = 100, height = 100} end
    function node:setPosition(point) self.position = point end
    function node:setPositionY(y) self.y = y end
    function node:setPositionX(x) self.x = x; if self.position then self.position.x=x end end
    function node:getPositionX() return self.position and self.position.x or 0 end
    function node:getPositionY() return self.position and self.position.y or self.y or 0 end
    function node:loadTextures(path) self.path = path end
    function node:setCapInsets() end
    function node:setScale9Enabled() end
    function node:setAnchorPoint(v) self.anchor=v end
    function node:setSize(size) self.size = size end
    return node
end

Layout = {create = widget}
ccp = function(x, y) return {x = x, y = y} end
CCSizeMake = function(w, h) return {width = w, height = h} end
CCSpriteFrameCache = {sharedSpriteFrameCache = function()
    return {addSpriteFramesWithFile = function(_, path)
        assert(path:find("heroFormation.plist",1,true) or path:find("UI_activity.plist",1,true) or
            path:find("bigvip.plist",1,true) or path:find("VIP.plist",1,true) or path:find("UI_cuplicate.plist",1,true))
    end}
end}
cjson = {decode = function(value) return value end}
local data = require("scripts/client_data")
local nativeRow=data.row
do
    local oldManager,oldTolua=CConfigurationManager,tolua
    local function array(...)
        local values={...}
        return {count=function() return #values end,objectAtIndex=function(_,i)
            return {getCString=function() return assert(values[i+1]) end}
        end}
    end
    local header="is_oppose_debuff,phase_coef\\~0,array"
    local tbl={getColumnName=function() return array("id","type","babeltime") end,
        getRowById=function(_,id)
            if id=="0" then return array("0","",header) end
            return array("11","3","0,4000\\~6000")
        end}
    tolua={cast=function(value) return value end}
    CConfigurationManager={sharedConfigurationManager=function() return {getTable=function() return tbl end} end}
    local handlers={}
    local row=nativeRow("skill","skill",11,handlers)
    assert(row.phase_coef=="4000,6000" and row.is_oppose_debuff=="0" and handlers.is_oppose_debuff=="0")
    assert(handlers.type=="" and handlers.phase_coef=="array" and not row.handlers)
    header="is_oppose_debuff,phase_coef\\~0"
    handlers={}
    nativeRow("skill","skill",11,handlers)
    assert(not handlers.is_oppose_debuff)
    CConfigurationManager,tolua=oldManager,oldTolua
end
do
    local manifest=require("scripts/content_manifest")
    local assets=require("scripts/content_assets")
    local node=widget()
    function node:setTextureRect(rect) self.rect=rect end
    local oldRect=CCRectMake
    CCRectMake=function(...) return {...} end
    local display={crop={1,2,20,10},size={30,20},anchor={0.5,1},offset={4,5},scale=2}
    for i=1,2 do
        assert(assets.apply(node,display,120,120))
        assert(node.position.x==4 and node.position.y==5 and node.rect[3]==20 and node.anchor.y==1)
        assert(node.sx==3 and node.sy==3)
    end
    display.aspect="stretch"
    assets.apply(node,display,120,120)
    assert(node.sx==3 and node.sy==4)
    CCRectMake=oldRect
    for _,entry in ipairs(manifest.templates) do
        local tableName=({item="item_normal",hero="hero",equipment="item_arm"})[entry.kind]
        local db=entry.kind=="equipment" and "item" or tableName
        local record=data.row(db,tableName,entry.templateId)
        assert(record.resourceKey==entry.key and record.name==entry.name)
        record.name="changed"
        assert(data.row(db,tableName,entry.templateId).name==entry.name)
        assert(assets.load(node,entry.key,"formation") and node.portrait==entry.path)
        assert(not assets.load(node,nil,"bag"))
        assert(node.sx==1 and node.sy==1 and node.position.x==0 and node.position.y==0)
        if entry.kind=="hero" then
            local name,icon,prototype=require("scripts/hero_view")({templateId=entry.templateId})
            assert(name==entry.name and icon==entry.path and prototype==entry.prototypeId)
        end
    end
end
data.row = function(_, _, id) return {name = "Fixture " .. id, init_quality = id} end
g = {soundConst = {SOUND_UI_NORMAL_CLICK = 2}, util = {addLabelStroke = function() end}}
lang = function(key) return key end
seeall = function() return function() end end
ccc3 = function(r, g, b) return {r,g,b} end
CCSprite = {create = widget,createWithSpriteFrameName=widget}
Label = {create=widget}
RichElementText={create=function(_,_,_,_,text) return {text=assert(text)} end}
RichElementCustomNode={create=function(_,_,_,_,node) return assert(node) end}
RichText={create=function()
    local view=widget()
    function view:pushBackElement(element) self:addChild(assert(element)) end
    function view:formatText() self.formatted=true end
    function view:getTextHeight() assert(self.formatted); return 24 end
    return view
end}
CCFileUtils = {sharedFileUtils = function() return {fullPathForFilename = function(_, path) return "/" .. path end} end}
CCSequence = {createWithTwoActions = function(_, _, cb) return cb end}
CCRepeatForever = {create = function(_,tick) return function() tick(); tick() end end}
CCDelayTime = {create = function() return 0 end}
CCCallFunc = {create = function(_, cb) return cb end}

local opened, notices, requests = {}, {}, {}
local function layout(name)
    assert(layouts[name], name)
    local panel = {root = widget(), widgets = {}}
    panel.root.widgets=panel.widgets
    function panel:getUIByName(key)
        assert(layouts[name][key], name .. "/" .. key)
        self.widgets[key] = self.widgets[key] or widget()
        return self.widgets[key]
    end
    function panel:addEvent(callbacks)
        for key in pairs(callbacks) do self:getUIByName(key) end
        self.events = callbacks
    end
    function panel:addTouchBeginSoundMap(sounds) self.sounds = sounds end
    opened[name] = panel
    return panel
end

do
    local oldRow,oldLayer,oldArmature=data.row,CCLayer,CCArmature
    local models=require("scripts/hero_models")
    local town=require("scripts/town_formation")
    local created=0
    CCLayer={create=function()
        local layer=widget()
        function layer:ignoreAnchorPointForPosition() end
        function layer:setContentSize(s) self.size=s end
        return layer
    end}
    local expected
    CCArmature={create=function(_,key)
        assert(key=="nanzhu" or key=="nvzhu" or key==expected)
        created=created+1
        local actor=widget()
        function actor:getAnimation() return {play=function(_,clip) assert(clip=="STAND") end} end
        return actor
    end}
    local host={armature=function(key)
        assert(key=="hero/nanzhu" or key=="hero/nvzhu" or (expected and key=="hero/"..expected))
    end,loadLayout=layout}
    data.row=function(db,_,id)
        if db=="current_config" then return {male_hero_protagonist="1,13",female_hero_protagonist="2,14",default_fashion_map="2|1,6|6"} end
        if db=="fashion" then return {model="nanzhu,nvzhu",head_pic="hero/man,hero/woman"} end
        return {name="Test"..id,motion_id=({[7]="nanzhu",[8]="nvzhu"})[id]}
    end
    local profile={level=1,townHeroes={}}
    local original={
        plus=function(item)
            if item.plusIcon then return end
            item.plusIcon=widget()
            item.artwork=widget()
            function item.plusIcon:getVirtualRenderer() return item.artwork end
        end,unLock=function(item) item.lockIcon=nil end,
        removePlusIcon=function(item) item.plusIcon=nil end,
        lock=function(item) item.lockIcon=true; item.openlabel=widget() end}
    local slot={item={fazhen=widget(),openLevel=2},visual=widget()}
    local refresh=town.bindSlots(host,profile,{[3]=slot},original,function() end)
    refresh()
    assert(slot.item.lockIcon and not slot.item.plusIcon)
    profile.level=2
    refresh()
    assert(not slot.item.lockIcon and slot.item.plusIcon)
    profile.townHeroes={{slot=3,templateId=7}}
    refresh()
    local actor,plate=slot.actor,slot.plate
    assert(actor and not slot.item.fazhen.visible and not slot.item.plusIcon and created==1)
    assert(plate.widgets.Label_name.text=="Test7" and plate.position.y==150)
    refresh()
    assert(slot.actor==actor and created==1)
    profile.townHeroes[1].templateId=8
    refresh()
    assert(actor.removed and plate.removed and created==2)
    profile.townHeroes[1].templateId=9
    refresh()
    assert(not slot.actor and not slot.item.plusIcon and slot.plate.widgets.Label_name.text=="Test9")
    profile.townHeroes={}
    refresh()
    assert(not slot.plate and slot.item.plusIcon and slot.item.fazhen.visible)
    assert(models.create(host,{init_quality="2",sex=1},1) and created==3)
    -- Synthetic paired rows exercise the real reader. IDs are not sex indices.
    local upgraded={init_quality="6",sex="2"}
    local expectedLook={templateId=14,initialQuality=6,sex=2,fashionId=6,revision=string.rep("a",64)}
    local owner={utid=14,defaultAppearance=expectedLook}
    local look=assert(models.defaultFashion(upgraded,14,owner))
    assert(look.head=="hero/woman" and look.model=="nvzhu" and look.id==6)
    do
        local visuals=require("scripts/hero_visuals")
        local previous=visuals.wardrobeRevision
        visuals.wardrobeRevision=string.rep("e",64)
        local right={fashionId=8,level=1,expiresAt=50,visual=true,attribute=false}
        local w={revision=visuals.wardrobeRevision,serverTime=50,visualId=8,attributeId=6,
            strengthLimit=4,owned={right}}
        owner.wardrobe=w
        local state=assert(models.wardrobe(owner,look))
        assert(state.levels[6]==1 and state.levels[8]==1 and state.visual==8 and state.attr==6)
        local oldBook=visuals.brightBookRevision
        visuals.brightBookRevision=string.rep("b",64)
        assert(not state.bookEffects)
        w.brightBookEffects={revision=string.rep("c",64)}
        assert(not models.wardrobe(owner,look).bookEffects)
        w.brightBookEffects.revision=visuals.brightBookRevision
        assert(models.wardrobe(owner,look).bookEffects==w.brightBookEffects)
        visuals.brightBookRevision=oldBook
        w.serverTime=51
        assert(not models.wardrobe(owner,look))
        w.serverTime=49
        w.attributeId=8
        assert(not models.wardrobe(owner,look))
        right.attribute=true
        assert(models.wardrobe(owner,look).attr==8)
        w.owned[2]=right
        assert(not models.wardrobe(owner,look))
        w.owned[2]=nil
        w.revision=string.rep("a",64)
        assert(not models.wardrobe(owner,look))
        owner.wardrobe=nil
        visuals.wardrobeRevision=previous
    end
    assert(models.defaultFashion({init_quality="6",sex=1},13).head=="hero/man")
    assert(not models.defaultFashion(upgraded,13) and not models.defaultFashion({init_quality=6},14))
    assert(not models.defaultFashion(upgraded,15) and not models.defaultFashion(upgraded,13,owner))
    assert(not models.defaultFashion({init_quality=8},14))
    for key,value in pairs({templateId=13,initialQuality=2,sex=1,fashionId=1,revision=string.rep("z",64)}) do
        local old=expectedLook[key]
        expectedLook[key]=value
        assert(not models.defaultFashion(upgraded,14,owner),key)
        expectedLook[key]=old
    end
    local invalid=data.row("current_config")
    invalid.default_fashion_map="6|1,6|6"
    assert(not models.defaultFashion(upgraded,14,nil,invalid))
    invalid.default_fashion_map="6|6"
    invalid.female_hero_protagonist="2,13"
    assert(not models.defaultFashion(upgraded,14,nil,invalid))
    assert(not models.create(host,{motion_id="../unknown"}) and created==3)
    data.row=nativeRow
    for _,entry in ipairs(require("scripts/content_manifest").templates) do
        if entry.motionKey then
            expected=entry.motionKey
            local record=nativeRow("hero","hero",entry.templateId)
            assert(record.motion_id==expected)
            local saved=entry.modelDisplay
            entry.modelDisplay={lobby={offset={1,2}},detail={scale=0.8},formation={size={60,40},aspect="fit"}}
            profile.townHeroes={{slot=3,templateId=entry.templateId}}
            refresh()
            assert(slot.actor and slot.actor.position.x==1 and slot.actor.position.y==2)
            local detail=assert(models.create(host,record))
            models.place(detail,record,"detail",165,12,1.25)
            assert(detail.sx==1 and detail.sy==1 and detail.position.x==165 and detail.position.y==12)
            local formation=assert(models.create(host,record))
            models.place(formation,record,"formation",160,-80,1.38)
            assert(formation.sx==0.4 and formation.sy==0.4 and formation.position.y==-80)
            profile.townHeroes={}
            refresh()
            assert(not slot.actor and not slot.plate)
            entry.modelDisplay=saved
        end
    end
    data.row,CCLayer,CCArmature=oldRow,oldLayer,oldArmature
end

local empty = newproxy(false)
local function slots(thirdLocked, firstHero, secondHero, thirdHero, canReplace)
    local result = {revision = "42", slots = {}, canReplace = canReplace}
    local ids = {firstHero, secondHero, thirdHero}
    for index, level in ipairs({1, 1, 2, 16, 24, 28}) do
        result.slots[index] = {slot = index, requiredLevel = level, heroId = ids[index] or empty,
            unlocked = index < 3 or (index == 3 and not thirdLocked)}
    end
    return result
end

local payload = {
    roster = {heroes = {
        {id = "1", templateId = 1, level = 10, isMain = true, prototypeId = 1},
        {id = "9007199254740993", templateId = 795, level = 6, isMain = false, prototypeId = 795},
        {id = "9007199254740995", templateId = 800, level = 3, isMain = false, prototypeId = 800},
    }},
    formationBoard = slots(true),
}
local failure, unavailable = nil, false
local host = {
    shade = function(_,node,mode,depth)
        assert(mode==0 or mode==1)
        node.shaderMode,node.shaderDepth=mode,depth
    end,
    findWidget = function() return nil end,
    bridge = function(name) return payload[name] end,
    request = function(method, arguments, signature, done)
        requests[#requests + 1] = {method, arguments, signature}
        if method == "beginFormationRead" then done("ok") else done(failure or "ok") end
    end,
}
local controls
local boardProfile={uname="Local",level=2}
controls = require("scripts/formation_controls")(host,
    function(name) controls.reset(); return layout(name) end,
    layout, function() controls.reset() end, boardProfile, "avatar.png",
    function(_, message) notices[#notices + 1] = message end,
    function() unavailable = true end)

local function slot(index)
    opened.UI_heroFormation_mainItem.events["Image_slot" .. index]()
end

controls.open()
assert(requests[1][1] == "beginFormationRead")
slot(3)
assert(notices[#notices]:find("cấp 2", 1, true))
slot(7)
assert(unavailable)
slot(1)
assert(requests[2][1] == "beginSetFormation" and requests[2][2][2] == "42")

-- Starter shortcut is a Dev overlay feature. Preserve packaged-only APK checks.
if starterShortcut then
    local oldRequest,oldImage,oldRow=host.request,ImageView,data.row
    ImageView=Layout
    local before=#requests
    local function openChoice()
        opened.UI_heroFormation_main.events.Button_lineUp()
        local panel=opened.UI_heroFormation_choose
        assert(panel and not panel.root.removed)
        assert(panel:getUIByName("Label_title").text=="Chọn chủ tướng")
        local cell=opened.UI_heroFormation_chooseItem
        assert(cell:getUIByName("Label_name").text=="Local")
        assert(#panel:getUIByName("ListView_14").children==2)
        local frame=cell:getUIByName("Image_frame")
        assert(frame.ignoreSize==false and frame.size.width==100 and frame.size.height==100)
        return panel,cell.events.Button_in
    end
    local panel,deploy=openChoice()
    assert(controls.dismiss() and panel.root.removed)
    deploy()
    assert(#requests==before)
    local first=payload.formationBoard.slots[1]
    first.unlocked=false
    opened.UI_heroFormation_main.events.Button_lineUp()
    assert(notices[#notices]:find("cấp 1",1,true) and #requests==before)
    first.unlocked=true
    local main=table.remove(payload.roster.heroes,1)
    controls.open()
    before=#requests
    opened.UI_heroFormation_main.events.Button_lineUp()
    assert(notices[#notices]:find("Không đọc được đội hình",1,true) and #requests==before)
    table.insert(payload.roster.heroes,1,main)
    controls.open()
    local callback,posted
    host.request=function(method,args,sig,done,failed)
        if method~="beginSetFormation" then return oldRequest(method,args,sig,done,failed) end
        assert(args[1]==1 and args[2]=="42" and sig=="(ILjava/lang/String;)Z")
        posted=(posted or 0)+1
        callback=done
    end
    panel,deploy=openChoice()
    deploy(); deploy()
    assert(posted==1)
    callback("stale_profile")
    assert(panel.root.removed and requests[#requests][1]=="beginFormationRead")
    panel,deploy=openChoice()
    deploy()
    controls.reset()
    before=#requests
    callback("ok")
    assert(#requests==before and panel.root.removed)
    controls.open()
    panel,deploy=openChoice()
    deploy()
    payload.formationBoard=slots(true,"1")
    local oldLineup=opened.UI_lineUp_main
    callback("ok")
    assert(panel.root.removed and opened.UI_lineUp_main~=oldLineup)
    assert(requests[#requests][1]=="beginFormationRead" and posted==3)
    opened.UI_lineUp_main.events.Button_back()
    payload.formationBoard=slots(true)
    host.request,ImageView,data.row=oldRequest,oldImage,oldRow
    controls.open()
    print("Starter shortcut: cancel, lock, missing main, duplicate input, stale, reset and confirmed re-read passed")
end

local first, second = "9007199254740993", "9007199254740995"
controls.open(2,true)
local chooser = opened.UI_heroFormation_choose
assert(chooser:getUIByName("ListView_14").children[2])
opened.UI_heroFormation_chooseItem.events.Button_in()
assert(requests[#requests - 1][1] == "beginPlaceHero")
assert(requests[#requests - 1][2][2] == first and requests[#requests - 1][2][4] == "")
assert(chooser.root.removed)

payload.formationBoard = slots(false, "1", first, second)
controls.open(2,true)
assert(opened.UI_heroFormation_hero3:getUIByName("Label_heroName").text=="Fixture 795")
controls.open(2)
failure = "stale_profile"
opened.UI_heroFormation_chooseItem.events.Button_in()
local swap = requests[#requests - 1]
assert(swap[1] == "beginSwapHeroes" and swap[2][1] == 2 and swap[2][2] == 3)
assert(swap[2][3] == first and swap[2][4] == second and swap[2][5] == "42")
assert(requests[#requests][1] == "beginFormationRead")
assert(notices[#notices]:find("tải lại", 1, true))

payload.formationBoard = slots(false, "1", first, nil, true)
controls.open(2)
failure = "formation_duplicate_prototype"
opened.UI_heroFormation_chooseItem.events.Button_in()
assert(requests[#requests][1] == "beginPlaceHero" and requests[#requests][2][4] == first)
assert(notices[#notices]:find("cùng loại tướng", 1, true))
assert(controls.dismiss() and not controls.dismiss())

controls.open(2)
payload.formationBoard = slots(false, "1", first, nil, false)
controls.open(2)
assert(#opened.UI_heroFormation_choose:getUIByName("ListView_14").children == 1)
assert(controls.dismiss())

payload.formationBoard = slots(false, "1", "99")
controls.open()
assert(notices[#notices]:find("Không đọc được", 1, true))

-- Drive the packaged FormationDetailView gesture and effect controllers. The
-- Cocos action scheduler is simulated. No gesture may issue a server mutation.
do
    local oldRow,oldLayer,oldArmature,oldSprite,oldTolua=data.row,CCLayer,CCArmature,CCSprite,tolua
    local oldEffects=package.loaded["scripts/ui/UIEffectUtil"]
    local oldSound,oldLoad=host.playEffect,host.armature
    local taps,transitions,release=0,0,nil
    local function animate() transitions=transitions+1 end
    package.loaded["scripts/ui/UIEffectUtil"]={playMoveToThenBack=animate,playFadeIn=animate,
        playFadeInAndMoveTo=animate,playMoveTo=animate,
        delayDoCallback=function(_,_,frames,fn) assert(frames==55); release=fn end}
    TOUCH_EVENT_BEGAN,TOUCH_EVENT_MOVED,TOUCH_EVENT_ENDED=0,1,2
    tolua={cast=function(v) return v end}
    CCLayer={create=function()
        local n=widget()
        function n:ignoreAnchorPointForPosition() end
        function n:setContentSize(s) self.size=s end
        return n
    end}
    CCArmature={create=function()
        local n=widget()
        function n:getAnimation() return {play=function(_,name) assert(name=="STAND") end} end
        return n
    end}
    CCSprite={createWithSpriteFrameName=function(_,name)
        assert(name=="heroFormation_sketch.png")
        return widget()
    end}
    host.playEffect=function(id) assert(id==58); taps=taps+1 end
    host.armature=function(name) assert(name=="hero/nanzhu") end
    data.row=function(db,_,id)
        if db=="current_config" then return {male_hero_protagonist="1,13",female_hero_protagonist="2,14",default_fashion_map="2|1,6|6"} end
        if db=="fashion" then return {model="nanzhu,nvzhu",head_pic="hero/man,hero/woman"} end
        return {name="Swipe"..id,motion_id="nanzhu",init_quality="2",sex=1}
    end
    payload.formationBoard=slots(false,"1",first)
    controls.open(2,true)
    local calls=#requests
    local function current() return opened.UI_heroFormation_hero3 end
    local function swipe(dx)
        local panel=current():getUIByName("Panel_touch")
        local start=current()
        local model=start.gesture.armature
        local x=model:getPositionX()
        local pos=0
        function panel:getTouchMovePos() return ccp(pos,0) end
        panel.click(panel,0)
        panel.click(panel,1)
        pos=dx
        panel.click(panel,1)
        assert(model:getPositionX()==x+math.max(-150,math.min(150,dx)))
        panel.click(panel,2)
        assert(model:getPositionX()==x and #requests==calls)
    end
    local original=current()
    swipe(-130)
    assert(current()==original and not release)
    swipe(-190)
    assert(original.root.removed and current().gesture.currentPosition==3 and transitions==14)
    local emptyView=current()
    local touch=emptyView:getUIByName("Panel_touch")
    touch.click(touch,0)
    assert(taps==2 and emptyView.gesture.can_touch_panle_hero==false)
    release()
    swipe(-160)
    assert(current()==emptyView and not controls.dismiss())
    swipe(9)
    assert(controls.dismiss() and #requests==calls)
    swipe(131)
    assert(current().gesture.currentPosition==2 and transitions==28)
    release()
    swipe(150)
    assert(current().gesture.currentPosition==1)
    release()
    swipe(151)
    assert(current().gesture.currentPosition==1 and #requests==calls)
    local list=opened.UI_heroFormation_main:getUIByName("ListView_hero")
    local scroll={}
    function list:jumpToBottom() scroll[#scroll+1]="bottom" end
    function list:jumpToTop() scroll[#scroll+1]="top" end
    for i=4,6 do payload.formationBoard.slots[i].unlocked=true end
    for i=2,6 do
        swipe(-131)
        assert(current().gesture.currentPosition==i)
        assert(scroll[i-1]==(i<5 and "top" or "bottom"))
        release()
    end
    swipe(-151)
    assert(#scroll==5 and current().gesture.currentPosition==6)
    swipe(10)
    assert(not controls.dismiss() and #requests==calls)
    do
        local scene=opened.UI_heroFormation_main
        local savedSound=host.playEffect
        host.playEffect=function(id) assert(id==60 or id==61) end
        host.log=function(text) error(text) end
        local function show()
            local previous=opened.UI_lineUp_main
            scene.events.Button_lineUp()
            scene=opened.UI_heroFormation_main
            assert(opened.UI_lineUp_main~=previous,notices[#notices])
            return opened.UI_lineUp_main
        end
        local missing=show()
        assert(missing:getUIByName("Label_open_level_limit").text:find("Chưa có điều kiện",1,true))
        missing.events.Button_back()
        assert(missing.root.removed and #requests==calls+1 and requests[#requests][1]=="beginFormationRead")
        calls=#requests
        local origin,returned={root=widget()},nil
        controls.campaignLineup(origin,function() return true end,function(changed) returned=changed end)
        local child=opened.UI_lineUp_main
        assert(child~=missing and origin.root.children[1]==child.root)
        child.events.Button_back()
        assert(returned==false and child.root.removed and #requests==calls+1)
        calls=#requests
        local rules={configRevision=string.rep("c",64),cells={}}
        for i,pos in ipairs({3,6,9,2,5,8}) do
            rules.cells[i]={position=pos,requiredLevel=i<=3 and 1 or 10}
        end
        local stale=scene
        payload.formationBoard=slots(false,"1",first)
        payload.formationBoard.lineup=rules
        local ui=show()
        assert(scene~=stale and #requests==calls+1 and requests[#requests][1]=="beginFormationRead")
        calls=#requests
        local function frame(pos) return ui:getUIByName("Panel_frame"..pos) end
        assert(ui:getUIByName("Label_open_level_limit").text:find("đề xuất",1,true))
        assert(#frame(3).children==1 and #frame(6).children==1 and #frame(9).children==0)
        assert(#frame(2).children==1 and not ui:getUIByName("Image_frame2").visible)
        local function move(from,to)
            local n=frame(from).children[#frame(from).children]
            function n:getParent() return frame(from) end
            function n:getTouchStartPos() return ccp(0,0) end
            function n:convertToNodeSpace(p) return p end
            function n:convertToWorldSpace() return ccp(200*from,0) end
            function n:getTouchMovePos() return ccp(200*to,0) end
            function ui.root:convertToNodeSpace(p) return p end
            for _,pos in ipairs({3,6,9,2,5,8}) do
                frame(pos).convertToWorldSpace=function() return ccp(200*pos,0) end
            end
            n.click(n,0)
            local floating=ui.root.children[#ui.root.children].children[1]
            assert(floating.children[1].opacity==170 and floating.sx==1.15*1.1)
            n.click(n,1)
            assert(ui:getUIByName("Image_frame"..to).visible==(to>2 and to%3==0))
            n.click(n,2)
        end
        move(3,2)
        move(3,6)
        move(6,9)
        assert(#requests==calls)
        local handler=host.request
        local done
        host.request=function(method,args,_,finish)
            assert(method=="beginArrange" and not done)
            assert(args[1]==first..",0,1,0,0,0" and args[2]=="42" and args[3]==rules.configRevision)
            done=finish
        end
        local prevLoading=host.loading
        host.loading={busy=function() return true end}
        ui.events.Button_back()
        assert(not done and not ui.root.removed)
        host.loading=prevLoading
        assert(controls.dismiss())
        ui.events.Button_back()
        assert(done and not ui.root.removed)
        host.request=handler
        rules.cells[1].heroId,rules.cells[3].heroId=first,"1"
        done("ok")
        assert(ui.root.removed and requests[#requests][1]=="beginFormationRead")
        scene=opened.UI_heroFormation_main
        local prior=#requests
        ui=show()
        assert(not ui:getUIByName("Label_open_level_limit").visible)
        assert(#frame(3).children==1 and #frame(6).children==0 and #frame(9).children==1)
        done("ok")
        ui.events.Button_back()
        assert(ui.root.removed and prior==#requests)
        local beforeRow=data.row
        boardProfile.levelUnlocks={level=2,revision=require("scripts/content_manifest").unlockRevision,open={110}}
        data.row=function(db,...)
            if db=="function_node" then return {require_lv="2"} end
            return beforeRow(db,...)
        end
        ui=show()
        assert(ui:getUIByName("Panel_book").visible and not ui:getUIByName("Image_bg").visible)
        ui.events.Button_equip()
        assert(#requests==prior)
        ui.events.Button_back()
        boardProfile.levelUnlocks=nil
        data.row=beforeRow
        host.playEffect,host.log=savedSound,nil
        payload.formationBoard.lineup=nil
    end
    controls.reset()
    package.loaded["scripts/ui/UIEffectUtil"]=oldEffects
    host.playEffect,host.armature=oldSound,oldLoad
    data.row,CCLayer,CCArmature,CCSprite,tolua=oldRow,oldLayer,oldArmature,oldSprite,oldTolua
end

-- Actual controller bodies must not publish module symbols or resolve SDK proxies.
local controllers = require("scripts/controller")
local one, two = controllers(), controllers()
assert(one("HeroChoosePanel") ~= two("HeroChoosePanel") and _G.TYPE_ON_FORMATION == nil)
assert(not pcall(function() one("HeroChoosePanel").FormationProxy:ins() end))
assert(one("MainMenu").openBagSecondaryList and one("BagSoulPanel").createTabEvent)
assert(one("BagSoulCell").setData and one("BagEmptyPanel").setData)

failure = nil
host.loading = {switch = function(fn) fn() end}
local function notify(title, value) notices[#notices+1] = value; notices.title=title end
local frames = require("scripts/profile_frames")
local profile = {uname = "Fixture", uid = 13, owned_frames = {8}, head_frame = 0, vip = 99}
assert(not frames.available({id=7, avatar_box_class=1, avatar_box_limit="1"}, profile, true))
assert(frames.available({id=8}, profile, true) and frames.available({id=0}, profile, true))
data.ids = function() return {7, 8} end
data.row = function(_, _, id) return {avatar_box_class="1", avatar_box_name=tostring(id), avatar_box_des="Test"} end
host.serverProfile = true
local saved, active = 0, true
local framePanel = layout("UI_head_avatarBox")
frames.bind(host, layout, framePanel, profile, 1, "face", 1, notify, function() saved = saved+1 end,
    function() return {uid=13, status="ok", head_frame=8, owned_frames={8}, revision=2} end,
    function() return active end)
opened.UI_head_avatarBox_item.events.Image_avatarBox_bg()
failure = "server_unavailable"
framePanel.events.Button_use()
assert(profile.head_frame == 0 and saved == 0)
failure = nil
framePanel.events.Button_use()
assert(requests[#requests][1] == "beginSetHeadFrame" and requests[#requests][2][1] == 8)
assert(profile.head_frame == 8 and saved == 1 and profile.revision == 2)

data.row = function(db, kind, id)
    if db=="function_node" and id==4 then return {require_lv="1"} end
    if db=="activity" then assert(id==2); return {name="Growth",icon="activity/icon"} end
    if db=="avatar_box" then return {avatar_box_class="3",avatar_box_type="0",avatar_box_source="test_frame"} end
    if db=="priceicon" then return {quality="2"} end
    if db == "bag" then assert(id == 4); return {des="Empty fixture"} end
    if id == 10001 then assert(db == "item_normal"); return {name="A",quality="2",bag_type="1|0",small_pic="item/a"} end
    if id == 10002 then return {name="B",type="12",quality="3",bag_type="6|0",composite_number="9",
        composite_after="10001",small_pic="item/b",link="3"} end
    if id == 20001 then assert(db=="item" and kind=="item_direct"); return {name="C",quality="3",bag_type="2|1"} end
    error("unknown fixture")
end
payload.itemBag = {items={
    {templateId=10001, quantity="9007199254740993", table="item_normal"},
    {templateId=10002, quantity="4", table="item_normal"},
    {templateId=20001, quantity="2", table="item_direct"},
}}
local unsupported = 0
local openItems = require("scripts/item_bag")(host, layout, layout, function() end, notify,
    function() unsupported=unsupported+1 end, {bag_quality_type="All|0,Blue|3"})
openItems()
local bag = opened.UI_Bag_ItemPanel
assert(opened.UI_Bag_ItemCell:getUIByName("Label_name").text == "A ×9007199254740993")
bag.events.Image_selection_bg()
assert(not bag:getUIByName("Image_quality_bg").visible)
opened.UI_Bag_ItemPanel_quality.events.Panel_touch()
assert(#bag:getUIByName("ListView_show").children == 0 and opened.UI_emptyBag_Bg)
local function tab(i)
    local button = bag:getUIByName("Button_item" .. i)
    button.click(button, 2)
end
tab(2)
assert(bag:getUIByName("Button_oneClick_enable").visible)
assert(opened.UI_Bag_ItemCell:getUIByName("Label_name").text == "C ×2")
opened.UI_Bag_ItemCell.events.Button_use()
bag.events.Button_oneClick_enable()
tab(6)
assert(opened.UI_Bag_ArmFragmentCell:getUIByName("Label_num").text == "4/9")
opened.UI_Bag_ArmFragmentCell.events.Button_show()
assert(unsupported == 3 and requests[#requests][1] == "beginBagRead")
failure = "route_unavailable"
openItems()
assert(unsupported == 4 and opened.UI_Bag_ItemPanel == bag)

-- Empty bag sources use the original reversed order, icon size and callbacks.
do
    local oldRow,oldBag,oldFailure,oldImage,oldSound=data.row,payload.itemBag,failure,ImageView,host.playEffect
    local oldBegan,oldEnded=TOUCH_EVENT_BEGAN,TOUCH_EVENT_ENDED
    TOUCH_EVENT_BEGAN,TOUCH_EVENT_ENDED=0,2
    local allow,visible,jumped=true,true,{}
    failure=nil
    ImageView=Layout
    host.playEffect=function(id) assert(id==2) end
    payload.itemBag={items={}}
    data.row=function(db,_,id)
        if db=="bag" then assert(id==4); return {des="Empty",link="91,92,93"} end
        if db=="link_config" then
            if id==91 then return {name="Map",icon="map/one",link_type="3",link_id="1",function_node="4"} end
            if id==92 then return {name="Shop",icon="shop/two",link_type="2",link_id="7"} end
            if id==93 then return {name="Team",icon="hero/three",link_type="3",link_id="44"} end
        end
        if db=="shop" then assert(id==7); return {function_node_id="6"} end
        error("unexpected row")
    end
    local function gate(id)
        if id==6 then return false,30 end
        if id==4 or id==8 then return allow,12 end
        error("wrong gate")
    end
    local function entries(group)
        return visible and group==1 and {{"x",0,"fuben",0},{"y",0,"zhenrong",8}} or {}
    end
    local show=require("scripts/item_bag")(host,layout,layout,function() end,notify,error,
        {bag_quality_type="All|0"},nil,function(p) return p==opened.UI_Bag_ItemPanel end,nil,{},
        function(route) jumped[#jumped+1]=route; return true end,gate,entries)
    show()
    local rows=opened.UI_emptyBag_Bg:getUIByName("Panel_go").children
    assert(#rows==3 and rows[1].widgets.Label_label.text=="Team>>" and rows[3].widgets.Label_label.text=="Map>>")
    assert(rows[2].children[1].portrait=="gameImage/icon/shop/two.png" and rows[2].children[1].size.width==80)
    assert(rows[1].y==0 and rows[2].y==140 and rows[3].y==280)
    rows[3].click(rows[3],0); assert(rows[3].widgets.Image_goBg.sx==1.1)
    rows[3].click(rows[3],2); assert(jumped[1]=="fuben" and rows[3].widgets.Image_goBg.sx==1)
    rows[1].click(rows[1],2); assert(jumped[2]=="zhenrong")
    rows[2].click(rows[2],2); assert(notices[#notices]:find("30",1,true))
    allow=false; rows[3].click(rows[3],2); assert(notices[#notices]:find("12",1,true))
    allow=nil; rows[1].click(rows[1],2); assert(notices[#notices]:find("xác minh",1,true))
    allow,visible=true,false; rows[1].click(rows[1],2)
    visible=true; show(); rows[3].click(rows[3],2)
    assert(#jumped==2)
    data.row,payload.itemBag,failure,ImageView,host.playEffect=oldRow,oldBag,oldFailure,oldImage,oldSound
    TOUCH_EVENT_BEGAN,TOUCH_EVENT_ENDED=oldBegan,oldEnded
end

-- Original tab/filter text is assigned after UILang. Exercise both the list
-- and the active caption without translating IDs or changing the item subset.
do
    local nativeLang,previousFailure=lang,failure
    local words={hero_btn_1="Tất cả",bag_button_item="Đạo Cụ",bag_button_fragment="Mảnh",
        ui_2131="Hoạt động",orange="Cam",red="Đỏ",golden="Kim",darkGold="Ám Kim",purpleGold="Tử Kim",
        colorGold="Thái Kim",trayGold="Bàn Kim",gildGold="Lưu Kim",ironGold="Huyền Kim"}
    lang=function(key) return words[key] or nativeLang(key) end
    failure=nil
    local config={bag_quality_type="全部|0,≤橙|5|4|3|2|1,红|6,金|7,暗金|8,紫金|9,彩金|10,槃金|11,鎏金|12,玄金|13"}
    local filters={}
    local function wrap(name)
        local view=layout(name)
        if name=="UI_Bag_ItemPanel_quality" then filters[#filters+1]=view end
        return view
    end
    require("scripts/item_bag")(host,layout,wrap,function() end,notify,error,config)()
    local panel=opened.UI_Bag_ItemPanel
    for i,title in ipairs({"Đạo Cụ","Rương","Bồi dưỡng","Hoạt động","Hạn giờ","Mảnh"}) do
        assert(panel:getUIByName("Button_item"..i).text==title)
    end
    local header=panel:getUIByName("Label_quality")
    assert(header.text=="Tất cả" and #filters==10)
    for i,title in ipairs({"Tất cả","≤ Cam","Đỏ","Kim","Ám Kim","Tử Kim","Thái Kim","Bàn Kim","Lưu Kim","Huyền Kim"}) do
        local label=filters[i]:getUIByName("Label_quality")
        assert(label.text==title)
        filters[i].events.Panel_touch()
        assert(header.text==title and header.color[1]==label.color[1] and header.color[2]==label.color[2]
            and header.color[3]==label.color[3] and filters[i]:getUIByName("Image_xuanzhong").visible)
        assert(#panel:getUIByName("ListView_show").children==(i<=2 and 1 or 0))
    end
    assert(header.fontSize==13 and filters[10]:getUIByName("Label_quality").fontSize==16)
    lang,failure=nativeLang,previousFailure
end

do
    failure=nil
    local initial=payload.itemBag
    local sale=require("scripts/item_sales")
    local previousBuy=opened.UI_current_buy
    local input={ids=function(db) return db=="item_normal" and {10001,10002} or {20001,20002} end,
        row=function(db,_,id)
            if db=="current_config" then return {sell_item_limit="2"} end
            if id==20002 then return {sell="1",refinery_reward="2|0|99"} end
            if id==10002 then return {sell="0",refinery_reward="1|0|2"} end
            return {sell="1",refinery_reward=id==10001 and "1|0|7" or "1|0|5"}
        end}
    local prices=sale.project(input)
    assert(#prices.items==2 and prices.limit==2 and prices.items[2].unitPrice==5)
    local synced=0
    local show=require("scripts/item_bag")(host,layout,layout,function() end,notify,
        function() error("unexpected unsupported sale") end,{bag_quality_type="All|0"},nil,
        function(p) return p==opened.UI_Bag_ItemPanel end,function() synced=synced+1;return true end)
    payload.itemBag={revision="123",items={
        {templateId=10001,quantity="3",table="item_normal",sale=prices.items[1]},
        {templateId=20001,quantity="4",table="item_direct",sale=prices.items[2]},
        {templateId=10001,quantity="8",lotId="99",table="item_normal",sale=prices.items[1]}}}
    show()
    opened.UI_Bag_ItemPanel.events.Button_sale()
    assert(not opened.UI_Bag_fragmentSellPanel and notices[#notices]:find("bảng giá",1,true))
    payload.itemBag.saleRevision=string.rep("d",64)
    payload.itemBag.saleLimit=prices.limit
    show()
    opened.UI_Bag_ItemPanel.events.Button_sale()
    local sales=opened.UI_Bag_fragmentSellPanel
    local cell=opened.UI_Bag_SellCell
    local before=#requests
    sales.events.Button_sell()
    assert(#requests==before and tonumber(sales:getUIByName("Label_num").text)==0)
    cell.events.Panel_36()
    assert(tonumber(sales:getUIByName("Label_priceNum").text)==20)
    cell.events.Panel_36()
    assert(tonumber(sales:getUIByName("Label_priceNum").text)==0)
    sales.events.Button_choose()
    local filter=opened.UI_Bag_ChoosePanel
    filter.events.Image_chooseBg1()
    filter.events.Button_confirm()
    assert(filter.root.removed and cell:getUIByName("Image_choose").visible)
    sales.events.Button_sell()
    local confirm=opened.UI_current_buy
    assert(confirm:getUIByName("Label_content1").text:find("20",1,true))
    confirm.events.Button_cancel()
    assert(#requests==before and confirm.root.removed)
    sales.events.Button_sell()
    confirm=opened.UI_current_buy
    confirm.events.Button_confirm()
    confirm.events.Button_confirm()
    local req=requests[before+1]
    assert(req[1]=="beginSellItems" and req[2][1]=="20001:4" and req[2][2]=="123")
    assert(req[2][3]==payload.itemBag.saleRevision and #requests==before+2 and synced==1)
    assert(requests[#requests][1]=="beginBagRead")
    assert(confirm.root.removed)
    opened.UI_current_buy=previousBuy
    payload.itemBag=initial
end

do
    local oldBag,oldRow=payload.itemBag,data.row
    local oldView,oldPoint,oldRect=ImageView,CCPoint,CCRect
    ImageView,CCPoint,CCRect=Layout,ccp,function(...) return {...} end
    local flag="2|1"
    data.row=function(db,kind,id)
        if db=="current_config" then return {open_num_limit="2"} end
        if id==20001 then return {name="Box",quality="3",bag_type=flag,small_pic="item/test"} end
        if id==20002 then return {name="Box2",quality="4",bag_type="2|1,3|0",small_pic="item/test2"} end
        if id==20003 then return {name="Box3",quality="4",bag_type="2|10"} end
        return oldRow(db,kind,id)
    end
    local observed=require("scripts/item_boxes").project({row=data.row,ids=function() return {20003,20002,20001} end})
    assert(observed.limit==2 and table.concat(observed.templateIds,",")=="20001,20002")
    local snapshot={revision="99",useRevision=string.rep("f",64),level=1,boxLimit=2,
        boxPreview={{templateId=20001,quantity=3},{templateId=20002,quantity=1}},
        items={{templateId=20001,quantity="3",table="item_direct",batch=true,useMax=3},
            {templateId=20002,quantity="1",table="item_direct",batch=false,useMax=1}}}
    payload.itemBag=snapshot
    local synced=0
    local function bind()
        return require("scripts/item_bag")(host,layout,layout,function() end,notify,error,
            {bag_quality_type="All|0"},nil,function(p) return p==opened.UI_Bag_ItemPanel end,
            function() synced=synced+1; return true end)
    end
    local show=bind()
    local function click()
        local ui=opened.UI_Bag_ItemPanel
        local button=ui:getUIByName("Button_item2")
        button.click(button,2)
        ui.events.Button_oneClick_enable()
        return opened.UI_Bag_ItemPanel_oneClick_Tips
    end
    flag="2|0"
    show()
    local before=#requests
    assert(not click() and #requests==before)
    flag="2|1"
    show()
    before=#requests
    local boxModule=require("scripts/item_boxes")
    local openBox,reason=boxModule.open
    boxModule.open=function(...)
        local ok,result=pcall(openBox,...)
        if not ok then reason=result; error(result) end
        return result
    end
    local dialog=assert(click(),reason or notices[#notices])
    boxModule.open=openBox
    assert(#dialog:getUIByName("ListView_rankReward").children[1].children==2)
    dialog.events.Image_checkboxBg()
    assert(dialog:getUIByName("Image_check").visible)
    dialog.events.Button_qvxiao()
    dialog.events.Button_queding()
    assert(dialog.root.removed and #requests==before)
    dialog=click()
    assert(not dialog:getUIByName("Image_check").visible)
    dialog.events.Image_checkboxBg()
    dialog.events.Button_queding()
    local sent=requests[#requests-1]
    assert(sent[1]=="beginOpenBoxes" and sent[2][1]=="20001:3,20002:1" and sent[2][2]=="99")
    assert(sent[2][3]==snapshot.useRevision and synced==1 and dialog.root.removed)
    click()
    assert(synced==2)
    bind()()
    dialog=click()
    assert(not dialog.root.removed and synced==2)
    failure="box_preview_changed"
    dialog.events.Button_queding()
    assert(synced==2 and requests[#requests][1]=="beginBagRead")
    failure=nil
    payload.itemBag,data.row=oldBag,oldRow
    ImageView,CCPoint,CCRect=oldView,oldPoint,oldRect
end

do
    failure=nil
    TOUCH_EVENT_ENDED=2
    local initial=payload.itemBag
    local direct={templateId=20001,quantity="14",table="item_direct",useMax=14,batch=true}
    payload.itemBag={revision="77",level=3,useRevision=string.rep("a",64),items={direct}}
    local synced=0
    local show=require("scripts/item_bag")(host,layout,layout,function() end,notify,error,
        {bag_quality_type="All|0"},nil,function(p) return p==opened.UI_Bag_ItemPanel end,
        function() synced=synced+1; return true end)
    local function selectDirect()
        local b=opened.UI_Bag_ItemPanel:getUIByName("Button_item2")
        b.click(b,2)
        opened.UI_Bag_ItemCell.events.Button_use()
        return opened.UI_Bag_ItemUsePanel
    end
    show()
    local dialog=selectDirect()
    dialog.events.Button_add10()
    assert(dialog:getUIByName("Label_num").text=="11")
    dialog.events.Button_add50()
    assert(dialog:getUIByName("Label_num").text=="14")
    dialog.events.Button_reduce50()
    dialog.events.Button_reduce()
    assert(dialog:getUIByName("Label_num").text=="1")
    local count=#requests
    dialog.root.click(dialog.root,2)
    dialog.events.Button_use()
    assert(dialog.root.removed and #requests==count)
    dialog=selectDirect()
    dialog.events.Button_add()
    failure="direct_use_locked"
    dialog.events.Button_use()
    assert(synced==0 and not dialog.root.removed)
    failure=nil
    dialog.events.Button_use()
    local req=requests[#requests-1]
    assert(req[1]=="beginUseDirect" and req[2][1]==20001 and req[2][2]==2 and req[2][3]=="77")
    assert(req[2][4]==payload.itemBag.useRevision and synced==1 and dialog.root.removed)
    direct.quantity,direct.useMax,direct.batch="1",1,false
    show()
    selectDirect()
    assert(requests[#requests-1][2][2]==1 and synced==2)
    local previous=data.row
    local choose="4|10001|3,2|0|7"
    data.row=function(db,kind,id)
        if db=="current_config" then return {bag_inputLimit="5"} end
        if db=="priceicon" then return {name="Gold",quality="2"} end
        if id==20001 then return {name="Box",quality="3",bag_type="2|1",choose=choose,select_max_num="2",use_bag_ids="1|2"} end
        return previous(db,kind,id)
    end
    local cells={}
    local function wrap(name)
        local view=layout(name)
        if name=="UI_Bag_ItemChooseCell" then cells[#cells+1]=view end
        return view
    end
    local oldEffect=host.playEffect
    host.playEffect=function(id) assert(id==65) end
    ImageView,CCPoint,CCRect=Layout,ccp,function(...) return {...} end
    local edit
    CCScale9Sprite=Layout
    CCEditBox={create=function()
        edit=widget()
        for _,method in ipairs({"setFont","setMaxLength","setInputMode","setReturnType","setTouchPriority"}) do
            edit[method]=function() end
        end
        function edit:getText() return self.text end
        function edit:registerScriptEditBoxHandler(fn) self.handler=fn end
        function edit:unregisterScriptEditBoxHandler() self.handler=nil end
        return edit
    end}
    direct.quantity,direct.useMax,direct.useBagIds="8",2,{1,2}
    direct.choices={{type=4,templateId=10001,amount=3},{type=2,templateId=0,amount=7}}
    show=require("scripts/item_bag")(host,layout,wrap,function() end,notify,error,
        {bag_quality_type="All|0"},nil,function(p) return p==opened.UI_Bag_ItemPanel end,
        function() synced=synced+1; return true end)
    direct.useBlock="bag_full"
    show()
    selectDirect()
    assert(#cells==0 and notices[#notices]:find("đủ chỗ",1,true))
    direct.useBlock=nil
    show()
    selectDirect()
    local panel=assert(opened.UI_Bag_ItemChoose)
    assert(#cells==2 and cells[1]:getUIByName("Label_item").text=="A" and cells[2]:getUIByName("Label_item").text=="Gold")
    local function selectCell(i)
        local button=cells[i]:getUIByName("Image_chooseBg")
        button.click(button,2)
    end
    local before=#requests
    panel.events.Button_confirm()
    assert(#requests==before)
    selectCell(1)
    assert(cells[1]:getUIByName("Image_choose").visible)
    panel.events.Button_add50()
    selectCell(2)
    assert(not cells[1]:getUIByName("Image_choose").visible and cells[2]:getUIByName("Image_choose").visible)
    assert(panel:getUIByName("Label_num").text=="1")
    selectCell(2)
    panel.events.Button_confirm()
    assert(#requests==before)
    selectCell(2)
    edit.handler(edit,"began")
    edit:setText("55")
    edit.handler(edit,"changed")
    edit.handler(edit,"ended")
    assert(panel:getUIByName("Label_num").text=="2")
    failure="bag_full"
    panel.events.Button_confirm()
    assert(not panel.root.removed and synced==2)
    failure=nil
    panel.events.Button_confirm()
    local chosen=requests[#requests-1]
    assert(chosen[1]=="beginUseChoice" and chosen[2][1]==20001 and chosen[2][2]==2 and chosen[2][3]==1)
    assert(chosen[2][4]=="77" and synced==3 and panel.root.removed and not edit.handler)
    choose="2|0|7,4|10001|3"
    show()
    selectDirect()
    before=#requests
    selectCell(3)
    opened.UI_Bag_ItemChoose.events.Button_confirm()
    assert(#requests==before and synced==3)
    data.row,host.playEffect=previous,oldEffect
    local savedTolua,savedTime=tolua,os.time
    tolua={type=function() return "Label" end,isnull=function() return false end}
    os.time=function() return 99 end
    data.row=function(db,kind,id)
        local r=previous(db,kind,id)
        if id==20001 then r.daily_limit,r.limit_use="1","1" end
        return r
    end
    direct.choices,direct.useBagIds,direct.useMax,direct.dailyLimit=nil,nil,1,1
    direct.dailyRemaining=1
    direct.lotId,direct.acquiredAt,direct.expireTime="9007199254740993",88,101
    payload.itemBag.serverTime=99
    direct.useBlock="item_daily_limit"
    show()
    selectDirect()
    assert(notices[#notices]:find("hôm nay",1,true) and synced==3)
    direct.useBlock=nil
    show()
    local beforeRefresh=payload.itemBag.daily_use
    selectDirect()
    local timed=requests[#requests-1]
    assert(timed[1]=="beginUseLot" and timed[2][3]==-1 and timed[2][6]==direct.lotId and synced==4)
    local itemCell=opened.UI_Bag_ItemCell
    assert(itemCell:getUIByName("Label_time").visible and itemCell:getUIByName("Label_time_num").text==require("scripts/vi_VN").bag.expired)
    assert(beforeRefresh[20001]==1 and beforeRefresh~=payload.itemBag.daily_use)
    direct.expireTime=98
    show()
    before=#requests
    selectDirect()
    assert(#requests==before and synced==4)
    data.row,tolua,os.time=previous,savedTolua,savedTime
    CCEditBox,CCScale9Sprite=nil,nil
    payload.itemBag=initial
end

-- Synthetic widgets and server responses. No ownership exists outside this test.
do
    local oldRow,oldView,oldTouch,oldFiles=data.row,ImageView,TOUCH_EVENT_ENDED,CCFileUtils
    local visuals=require("scripts/hero_visuals")
    local saved=visuals.wardrobeRevision
    local profile={revision=77,utid=14,defaultAppearance={templateId=14,initialQuality=6,sex=2,
        fashionId=6,revision=string.rep("a",64)},wardrobe={revision=string.rep("e",64),serverTime=50,
        visualId=8,attributeId=6,strengthLimit=4,owned={{fashionId=8,level=1,visual=true,attribute=false}}}}
    visuals.wardrobeRevision=profile.wardrobe.revision
    ImageView,TOUCH_EVENT_ENDED=Layout,2
    local absent
    CCFileUtils={sharedFileUtils=function() return {fullPathForFilename=function(_,path)
        return path==absent and path or "/"..path
    end} end}
    local options,fixed="26|8|1,26|9|1",nil
    data.row=function(db,kind,id)
        if db=="current_config" then return {male_hero_protagonist="1,13",female_hero_protagonist="2,14",
            default_fashion_map="2|1,6|6",bag_inputLimit="5"} end
        if db=="hero" then return {init_quality="6",sex=id==14 and "2" or "1"} end
        if db=="fashion" then return {id=id,model="nanzhu,nvzhu",head_pic="hero/man,hero/woman",
            icon="fashion/m"..id..",fashion/f"..id,quality="13",name="F"..id} end
        if id==20001 then return {name="Box",quality="3",bag_type="2|1",choose=options,reward=fixed} end
        return oldRow(db,kind,id)
    end
    local entry={templateId=20001,quantity="3",table="item_direct",useMax=3,batch=true,
        choices={{type=26,templateId=8,amount=1},{type=26,templateId=9,amount=1}}}
    local snapshot={revision="77",level=3,useRevision=string.rep("a",64),items={entry}}
    local cells,sent,notices={}, {}, {}
    local function wrap(name)
        local view=layout(name)
        if name=="UI_Bag_ItemChooseCell" then cells[#cells+1]=view end
        return view
    end
    local response,reload="ok",false
    local host={bridge=function() return snapshot end,playEffect=function() end,
        loading={switch=function(cb) cb() end},request=function(method,args,_,done)
            if method=="beginBagRead" then return done("ok") end
            assert(method==(fixed and "beginUseDirect" or "beginUseChoice"))
            sent[#sent+1]=args
            done(response)
        end}
    local function sync()
        if not reload then return false end
        profile.revision=profile.revision+1
        local owned=profile.wardrobe.owned
        owned[#owned+1]={fashionId=fixed and 10 or 9,level=1,visual=false,attribute=false}
        snapshot.revision=tostring(profile.revision)
        entry.useMax=entry.useMax-1
        entry.quantity,entry.batch=tostring(entry.useMax),entry.useMax>1
        return true
    end
    local show=require("scripts/item_bag")(host,layout,wrap,function() end,
        function(_,s) notices[#notices+1]=s end,error,{bag_quality_type="All|0,Blue|3"},nil,
        function(p) return p==opened.UI_Bag_ItemPanel end,sync,profile)
    local function use()
        cells={}
        show()
        local b=opened.UI_Bag_ItemPanel:getUIByName("Button_item2")
        b.click(b,2)
        opened.UI_Bag_ItemPanel_quality.events.Panel_touch()
        opened.UI_Bag_ItemPanel.events.Image_selection_bg()
        opened.UI_Bag_ItemCell.events.Button_use()
    end
    local function open()
        use()
        assert(#cells==2,notices[#notices])
        return opened.UI_Bag_ItemChoose
    end
    local function choose(i)
        local b=cells[i]:getUIByName("Image_chooseBg")
        if b.touch then b.click(b,2) end
        opened.UI_Bag_ItemChoose.events.Button_confirm()
    end
    local panel=open()
    local badge=cells[1].root.children
    assert(badge[1].children[1].portrait=="gameImage/frame/frame_13.png")
    assert(badge[1].children[2].portrait=="gameImage/icon/fashion/f8.png" and badge[1].size.width==100)
    assert(badge[2].visible and not cells[2].root.children[2].visible)
    assert(cells[2]:getUIByName("Label_item").text=="F9")
    panel.events.Button_add50()
    assert(panel:getUIByName("Label_num").text=="1")
    choose(1)
    assert(#sent==0 and not panel.root.removed)
    response="fashion_already_owned"
    choose(2)
    assert(#sent==1 and sent[1][1]==20001 and sent[1][2]==1 and sent[1][3]==1 and sent[1][4]=="77")
    assert(not profile.wardrobe.owned[2] and not panel.root.removed)
    response="ok"
    panel.events.Button_confirm()
    assert(panel.root.removed and #sent==2 and not profile.wardrobe.owned[2])
    options="26|9|1,26|8|1"
    open(); choose(1)
    options="26|8|1,26|9|1"
    profile.revision=78
    open(); choose(2)
    profile.revision=77
    absent="gameImage/icon/fashion/f9.png"
    open(); choose(2)
    absent="gameImage/frame/frame_13.png"
    open(); choose(2)
    absent=nil
    profile.wardrobe.visualId=9
    open(); choose(2)
    assert(#sent==2)
    profile.wardrobe.visualId=8
    profile.utid,profile.defaultAppearance.templateId,profile.defaultAppearance.sex=13,13,1
    reload=true
    panel=open()
    assert(cells[2].root.children[1].children[2].portrait=="gameImage/icon/fashion/m9.png")
    choose(2)
    assert(#sent==3 and panel.root.removed and profile.revision==78)
    local after=opened.UI_Bag_ItemPanel
    assert(after:getUIByName("Button_oneClick_enable").visible and not after:getUIByName("Button_item2").touch)
    assert(after:getUIByName("Label_quality").text=="Blue" and not after:getUIByName("Image_quality_bg").visible)
    assert(#after:getUIByName("ListView_show").children==1)
    local models=require("scripts/hero_models")
    local look=models.defaultFashion(data.row("hero","hero",13),13,profile)
    local rights=models.wardrobe(profile,look)
    assert(rights.levels[9]==1 and not rights.expiry[9] and rights.visual==8 and rights.attr==6)
    open(); choose(2)
    assert(cells[2].root.children[2].visible and #sent==3)
    options,entry.choices,fixed=nil,nil,"26|10|1"
    use()
    local direct=opened.UI_Bag_ItemUsePanel
    direct.events.Button_add50()
    assert(direct:getUIByName("Label_num").text=="1")
    direct.events.Button_use()
    assert(#sent==4 and sent[4][2]==1 and sent[4][3]=="78" and direct.root.removed)
    assert(profile.wardrobe.owned[3].fashionId==10 and profile.revision==79)
    use()
    assert(#sent==4 and notices[#notices]:find("Đã sở hữu",1,true))
    visuals.wardrobeRevision=saved
    data.row,ImageView,TOUCH_EVENT_ENDED,CCFileUtils=oldRow,oldView,oldTouch,oldFiles
end

-- MainMoneyInfoItem uses the original short-number converter for both balances.
do
    local currency=require("scripts/hud_status").currency
    local util=require("scripts/controller")(nil,{IS_SERVER=true,g={config={}}})("Util")
    for _,amount in ipairs({0,9999,10000,99999,100000,109999,110000,99999999,100000000,199999999,200000000}) do
        local expected=util.convertNumToShortStr(amount):gsub("亿"," Ức"):gsub("万"," Vạn")
        assert(currency(amount)==expected and currency(tostring(amount))==expected)
        assert(currency(amount,true)==tostring(amount))
    end
    assert(currency("9999999999999999")=="99999999 Ức")
    assert(currency("9999999999999999",true)=="9999999999999999")
    assert(currency(nil)=="" and currency(empty)=="" and currency(-1)=="" and currency("1e9")=="")
end

-- Mount the gameplay lobby with the same config shape and synthetic rows.
failure = nil
CCUserDefault = {sharedUserDefault = function() return {} end}
CCPoint, CCRect = ccp, function(...) return {...} end
Button, ImageView = Layout, Layout
CCArray = {create = function()
    return {addObject = function(self, value) table.insert(self, value) end}
end}
CCSequence.create = function(_, actions) return function() for _, action in ipairs(actions) do action() end end end
CCScaleTo = {create = function() return function() end end}
CCFadeOut = CCScaleTo
TOUCH_EVENT_BEGAN, TOUCH_EVENT_ENDED, TOUCH_EVENT_CANCELED = 0, 2, 3
host.playEffect, host.log = function() end, function() end
local effectPath, effectPlayed
host.armature=function(path) effectPath=path end
CCArmature={create=function(_,key)
    local obj=widget()
    function obj:getAnimation()
        return {play=function(_,name,_,_,loop) assert(name==key and loop==1); effectPlayed=name end}
    end
    return obj
end}
host.loadLayout, host.labels = layout, {}
local realProfileControls=package.preload["scripts/profile_controls"]
package.preload["scripts/profile_controls"] = function()
    return function() return {close = function() return false end} end
end
local readItem = data.row
local oldIds=data.ids
data.ids=function(db,kind,condition)
    if db=="copy" and kind=="copy" then return {11} end
    if kind=="item_normal" and condition=='type = "10"' then return {10201,10202,10203,10204} end
    return oldIds(db,kind,condition)
end
data.row = function(db, kind, id)
    if db=="hero_interface" then return {tri_attr_base="2|3|6"} end
    if db=="link_config" then
        if id==9 then error("missing guide link") end
        return {link_type=id==7 and "7" or id==10 and "2" or "3",link_id="17",function_node=id==5 and "55" or "4",
            icon="lead/fuben",link_des="Source "..id,name="Route "..id}
    end
    if db=="function_node" and id==55 then return {require_lv="80"} end
    if db=="shop" and kind=="shop_config" then return {function_node_id="55"} end
    if db=="copy" and kind=="strongh" then return {at_copy_id=id==6 and "12" or "11",
        default_limit="3",daily_limit="17",name="Stage "..id,strongh_head="copy/copy_1"} end
    if db=="copy_small" and kind=="copy_elite" and id==12 then return {name="Elite",copy_type="2"} end
    if kind=="item_soul" then return {name="Soul",quality="3",composit_hero_id="795",link="3"} end
    if kind=="item_fragment" then return {name="Fragment",quality="4",composit_id="113001",
        frag_count="4",small_pic="ArmSmall/arm",link="3"} end
    if db=="copy" or db=="heroLegend" then return {name="Chapter "..id,copy_type="1"} end
    if db=="level_up_exp" then
        if id==3 then
            local row={}
            for i=0,11 do row["exp_"..i]="10" end
            return row
        end
        assert(id==1)
        return {exp_0="0",exp_1="10",exp_2="10",exp_3="10",exp_4="10",exp_5="10",exp_6="10",exp_7="2",exp_8="20"}
    end
    if db=="affix" then return {display_name="Attribute "..id,type=id==11 and "2" or "1"} end
    if db=="hero_union" then
        if id==23 then
            local key=next(require("scripts/hero_portraits")):match("^hero/(.+)$")
            return {name="Union 23",type="4",condition_ids="795|804",condition_name="Test condition",
                group_user_id="795",condition_num="2",condition_icon=key.."|"..key.."|"..key,
                icon_quality="3|3|4",icon_tag="0|0|0",des="Condition"}
        end
        return {name="Union "..id,type=id==21 and "2" or "1",des="Linked [name]",des_name="Hero",
            use_ids=id==21 and "113001" or "795|800",arrange_piority="1"}
    end
    if kind=="item_arm" then return {name="Arm",base_ids="11|250,1|8",grow_ids="1|2",type="2",
        des="Fixture equipment",en_id="1",strength_gift="8|1002,2|1001,5|1003",
        quality="4",item_class="16",if_progress="1",progress_exp_id="3",progress_add="4|3",advanced_gift="1|1003"} end
    if kind=="level_limit" then return {item_enhance_lv_factor="12500|1|10",
        item_progress_lv_factor="5000|1|12",red_arm_progress_lv="0|1,35|2,45|5"} end
    if kind=="item_normal" and id>=10201 and id<=10204 then return {quality="3",small_pic="item/exp"..id,
        progress_exp=tostring(({2,5,10,20})[id-10200])} end
    if kind=="herogift" then assert(id==1003); return {name="Next",des="Fixture"} end
    if kind=="equip_lv_up" then assert(id==1); return {en_lv_3="2|9",en_lv_4="3|4",en_lv_5="5"} end
    if db=="hero_progress" then
        assert(id==701)
        return {progress_item_cost="10010|2",progress_new_item_id="10012|1",progress_hero_cost="800|1",
            progress_copper_cost="10",progress_new_hero_id="",require_hero_lv="5",require_red_upgrade_level="",
            require_gold_rank="",require_awake_rank=""}
    end
    if db == "hero" then return {name = "Hero " .. id, qualification="9", init_quality="3",
        union_arm_id=id==795 and "1|21" or "",union_hero_id=id==795 and "22|23" or "",
        hero_ids=tostring(id),is_show="1",
        country=id==795 and "2" or "",career=id==795 and "3" or "999",
        exp_id="1",frag_count="5",
        show_base_attr="1|4|5|9",base_attrs="1|100,4|20,5|10,9|30",
        head_pic=next(require("scripts/hero_portraits")),prototype=tostring(id),progress_id=id==795 and "701" or ""} end
    if db == "current_config" then return {exp_item="10014|10010|10015|10012"} end
    if db=="item_normal" and id>=10010 and id<=10015 then
        return {quality="3",small_pic="item/exp"..id,hero_provide_exp="2",name="EXP "..id,
            link="5|3|7|9|10",strongh_link="6,2",hero_legend_link="8"}
    end
    if db ~= "function_button" then return readItem(db, kind, id) end
    if id == 1 then return {button_number="2",button_1="hero.png,1,wujiang,0,31,0,1",
        button_2="bag.png,1,bigbeibao,0,32,0,1"} end
    if id==2 then return {button_number="3",button_1="conditional.png,0,neizhiliulanqi,0,2,0,1",
        button_2="activity_activity.png,50,huodong,4,40,20|50,1",button_3="late.png,0,other,0,0,0,99"} end
    if id == 7 then return {button_number="2",button_1="item.png,1,beibao,0,33,0,1",
        button_2="locked.png,1,other,0,1,0,99"} end
    return {button_number="0"}
end
profile.level = 1
do
    local previous=data.row
    local rev=require("scripts/content_manifest").unlockRevision
    local p={level=79,levelUnlocks={level=79,revision=rev,open={4,17}}}
    data.row=function(db,kind,id)
        if db=="function_node" and id==133 then return {require_lv="80"} end
        if db=="function_node" and id==20 then return {require_strongh_id="100105"} end
        if db=="function_button" and id==1 then
            return {button_number="3",button_1="a.png,0,tianming,20,1,0,1",
                button_2="b.png,0,huangcheng,133,1,0,80",button_3="c.png,0,juntuanliebiao,17,1,0,1"}
        end
        if db=="function_button" and id==13 then
            return {button_number="1",button_1="d.png,0,gonghui,17,1,0,1"}
        end
        return previous(db,kind,id)
    end
    local selector=require("scripts/lobby_menu")(p)
    assert(selector.refresh() and selector.gate(4) and selector.gate(20)==nil)
    local left=selector.entries(1)
    assert(#left==2 and left[1][3]=="tianming" and left[2][3]=="gonghui")
    assert(selector.gate(133)==false)
    p.level=80
    assert(not selector.refresh() and selector.gate(133)==nil)
    p.levelUnlocks={level=80,revision=rev,open={4,17,133}}
    assert(selector.refresh() and selector.gate(133))
    left=selector.entries(1)
    assert(#left==2 and left[1][3]=="huangcheng" and left[2][3]=="gonghui")
    p.levelUnlocks.revision="stale"
    assert(not selector.refresh() and selector.gate(4)==nil and selector.entries(1)[1][3]=="tianming")
    data.row=previous
end
do
    local previous=data.row
    data.row=nativeRow
    local factory={}
    local env={priceIconFactory=factory,resPathConst={Frame="gameImage/frame/"},
               util={addLabelStroke=function() end,dealNumToWanStr=tostring}}
    local mod=require("scripts/controller")(nil,{g=env,CCSize=CCSizeMake})
    env.priceTypeConst=mod("PriceTypeConst")
    local render=require("scripts/reward_icon")
    for _,entry in ipairs(require("scripts/content_manifest").templates) do
        local saved=entry.display
        entry.display={reward={offset={3,5}},roster={scale=0.75},equipment={scale=0.8}}
        local prize={type=entry.kind=="hero" and 5 or 4,templateId=entry.templateId,amount=3}
        local node,name,quality=render(factory,mod("PriceIcon"),prize,1)
        entry.display=nil
        local plain=render(factory,mod("PriceIcon"),prize,1)
        assert(name==entry.name and quality==entry.quality and #node.children==3)
        assert(node.children[2].portrait==entry.path and node.children[3].text=="3")
        assert(node.children[2]:getPositionX()==plain.children[2]:getPositionX()+3)
        assert(node.children[2]:getPositionY()==plain.children[2]:getPositionY()+5)
        assert(node.children[1].portrait=="gameImage/frame/frame_"..quality..".png")
        assert(node.children[1].sx==plain.children[1].sx and node.children[3].position.x==plain.children[3].position.x)
        entry.display=saved
    end
    data.row=previous
end
do
    local defaults=CCUserDefault.sharedUserDefault
    CCUserDefault.sharedUserDefault=function() return {getBoolForKey=function() return false end} end
    local head,resources=layout("UI_main_head"),layout("UI_main_resource")
    local p={uname="Fixture",level=1,exp=0,execution=100,gold=5,copper=0}
    local refresh=require("scripts/hud_status").bind({armature=function() error("no render") end,log=function() end},
        head,resources,p,{exp_id="1"},{stamia_recover_limit="1|100,3|120,8|160"})
    assert(head.widgets.Label_level.text=="Lv1" and resources.widgets.Label_ti.text=="100/100")
    p.level,p.exp,p.execution=2,13,95
    refresh()
    assert(head.widgets.Label_level.text=="Lv2" and head.widgets.Label_exp_number.text=="30%")
    assert(head.widgets.ProgressBar_exp.percent==30 and resources.widgets.Label_ti.text=="95/120")
    local recovery=require("scripts/hud_status").recovery
    assert(recovery(p,10)==nil)
    p.execution_revision,p.execution_interval,p.execution_limit="pinned",360,150
    p.execution_observed_at,p.execution_tick,p.execution_server_time=90,4000,4300
    refresh()
    assert(resources.widgets.Label_ti.text=="95/150")
    for frame=1,100 do
        local left,due=recovery(p,149)
        assert(left==55*360-359 and not due)
    end
    local left,due=recovery(p,150)
    assert(left==54*360 and due and p.execution==95)
    p.execution=151
    assert(recovery(p,151)==nil)
    p.exp=19
    refresh()
    assert(head.widgets.Label_exp_number.text=="90%" and #head.widgets.Panel_vip.children==0)
    CCUserDefault.sharedUserDefault=defaults
end
payload.roster.heroCapacity=5
payload.ownedAssets = {revision="42", configRevision=string.rep("b",64), equipmentCapacity=2,
    equipment={{id=first,templateId=113001,level=empty,heroId=empty}},
    fragments={{templateId=50001,quantity="12",required=5,targetId=795,kind="hero",ready=true,onFormation=true,sets="2",freeSlots=2},
        {templateId=3113001,quantity="3",required=empty,targetId=113001,kind="equipment",ready=false,freeSlots=1},
        {templateId=10002,quantity="9",required=9,targetId=10001,kind="item",ready=true,sets="1"}}}
local refreshes = 0
local menu = layout("UI_main_bottom")
local options = {config={bag_quality_type="All|0",hero_sweep_all_openLv="2",
        arm_compose_multi_openLv="30|100"},read=function() return {uid=13,status="ok"} end,
        refresh=function() refreshes=refreshes+1 end}
local lobby = require("scripts/lobby_controls")(host, {addWidget = function() end}, menu, profile,
    "face", notify, nil, {}, 0, options)
local buttons = menu:getUIByName("Image_btnBg").children
local function press(button) button.click(button, TOUCH_EVENT_ENDED) end
do
    local previous,oldRotate=data.row,CCRotateTo
    data.row=function(db,kind,id)
        if db=="function_button" and id==5 then
            return {button_number="2",button_1="extra.png,1,other,0,2,0,1",
                button_2="late.png,1,other2,0,2,0,99"}
        end
        return previous(db,kind,id)
    end
    local rotation
    CCRotateTo={create=function(_,duration,angle)
        assert(duration==0.1)
        return function() rotation=angle end
    end}
    local panel=layout("UI_main_bottom")
    local opts={config=options.config,read=options.read,refresh=function() end}
    local p=setmetatable({level=1},{__index=profile})
    local count,alerts=#requests,0
    local hud=require("scripts/lobby_controls")(host,{addWidget=function() end},panel,p,
        "face",function() alerts=alerts+1 end,nil,CCSizeMake(1136,640),12,opts)
    local mask,more=panel.widgets.Panel_mask,panel.widgets.Image_buttonBg
    local bar,root=panel.widgets.Image_btnBg.children,panel.root.children
    local first=more.children[1]
    assert(not mask.touch and not more.visible and #more.children==1)
    press(first)
    press(bar[2])
    local bag=root[#root]
    assert(mask.touch and #bag.children==1 and not more.visible)
    panel.events.Panel_more()
    assert(bag.removed and not mask.touch and not more.visible)
    press(bag.children[1])
    press(bar[2])
    panel.events.Panel_mask()
    assert(root[#root].removed and not mask.touch and #requests==count)
    local finish
    function more:runAction(action) finish=action end
    panel.events.Panel_more()
    assert(mask.touch and more.visible and rotation==45)
    press(first)
    panel.events.Panel_more()
    assert(rotation==45 and alerts==0)
    finish()
    press(first)
    assert(alerts==1 and not mask.touch and rotation==0)
    press(first)
    finish()
    assert(not more.visible and alerts==1)
    panel.events.Panel_more()
    finish()
    p.level=230
    opts.refresh()
    finish()
    assert(first.removed and not more.visible and not mask.touch and #more.children==3)
    panel.events.Panel_more()
    finish()
    press(first)
    assert(alerts==1 and mask.touch and hud.close())
    finish()
    press(bar[#bar])
    assert(mask.touch and #root[#root].children==2 and hud.close())
    assert(not mask.touch and not hud.close() and #requests==count)
    data.row,CCRotateTo,opened.UI_main_bottom=previous,oldRotate,menu
end
do
    local previous,oldScale=data.row,CCScaleBy
    local count=#requests
    local function tap(node) node.click(node, TOUCH_EVENT_ENDED) end
    local transitions={}
    CCScaleBy={create=function(_,seconds,x,y)
        assert(seconds==0.1 and y==1)
        transitions[#transitions+1]=x
        return function() end
    end}
    data.row=function(db,kind,id)
        if db=="raffle" then return {name="Pool "..id} end
        if db=="function_node" and id==83 then return {require_lv="50"} end
        if db=="function_button" and id==4 then
            return {button_number="1",button_1="function_card2.png,42,chouka,0,34,20|40,50"}
        end
        if db=="function_button" and id==10 then
            return {button_number="2",button_1="function_card.png,42,jiuguan,0,34,20|60,1",
                button_2="function_redHero.png,109,hongjiang,83,2,20|60,50"}
        end
        return previous(db,kind,id)
    end
    local p=setmetatable({level=49,levelUnlocks={level=49,open={4},
        revision=require("scripts/content_manifest").unlockRevision}},{__index=profile})
    local panel=layout("UI_main_bottom")
    local opts={config=options.config,read=options.read,refresh=function() end}
    local hud=require("scripts/lobby_controls")(host,{addWidget=function() end},panel,p,
        "face",notify,nil,CCSizeMake(1136,640),12,opts)
    local bar=panel:getUIByName("Image_btnBg").children
    local function draw()
        for i=#bar,1,-1 do
            if not bar[i].removed and bar[i].path and bar[i].path:find("function_card2.png",1,true) then
                return bar[i]
            end
        end
        error("missing draw button")
    end
    local n=#bar
    failure="recruitment_unverified"
    tap(draw())
    assert(#bar==n and notices[#notices]:find("Chưa xác minh cấu hình",1,true))
    assert(#requests==count+1 and requests[#requests][1]=="beginRecruitmentRead")
    failure=nil
    p.level,p.levelUnlocks.level=50,50
    opts.refresh()
    tap(draw())
    local mask,bg=bar[#bar-1],bar[#bar]
    assert(mask.touch and mask.size.width==1136 and bg.portrait:find("public_bg_gengduotanchu.png",1,true))
    assert(bg:getPositionX()==100 and bg:getPositionY()==394 and bg.size.width==245 and bg.size.height==110)
    assert(#bg.children==2 and bg.children[1]:getPositionX()==68 and bg.children[2]:getPositionX()==173)
    assert(bg.children[2]:getPositionY()==10 and transitions[1]==100)
    tap(bg.children[2])
    assert(notices[#notices]:find("Chưa xác minh",1,true) and not bg.removed)
    tap(mask)
    assert(bg.removed and mask.removed and transitions[2]==0.1)
    tap(draw())
    local stale=bar[#bar]
    p.levelUnlocks.open={4,83}
    opts.refresh()
    assert(stale.removed)
    n=#notices
    tap(stale.children[1])
    assert(#notices==n)
    tap(draw())
    tap(bar[#bar].children[2])
    assert(bar[#bar].removed and notices[#notices]:find("tướng đỏ",1,true))
    tap(draw())
    assert(hud.close() and bar[#bar].removed and not hud.close())
    tap(draw())
    tap(draw())
    assert(bar[#bar].removed)
    local one={poolId=1,status="read_only",counterRevision="9007199254740993",
        display={freeRemaining=2,cooldownLeft=0,recoveryLeft=0,freeAvailable=true}}
    local two={poolId=2,status="counter_unverified"}
    payload.takeRecruitment={revision="45",configRevision=string.rep("c",64),
        drawSupported=false,pools={two,one}}
    tap(draw())
    tap(bar[#bar].children[1])
    assert(bar[#bar].removed and notices[#notices]=="Pool 1: 2 lượt miễn phí\nPool 2: chưa có bộ đếm")
    local function read(text)
        tap(draw())
        tap(bar[#bar].children[1])
        assert(notices[#notices]:find(text,1,true),notices[#notices])
    end
    one.display.freeAvailable=false
    read("Không đọc được")
    one.display.cooldownLeft=9
    two.status="clock_mismatch"
    read("chờ 9 giây\nPool 2: sai thời gian")
    one.display.freeRemaining,one.display.recoveryLeft=0,13
    two.status="catalog_changed"
    read("hồi sau 13 giây\nPool 2: cấu hình đã đổi")
    one.display.recoveryLeft=0
    read("hết lượt miễn phí")
    two.poolId=1
    read("Không đọc được")
    two.poolId=2
    payload.takeRecruitment.drawSupported=true
    read("Không đọc được")
    failure="invalid_session"
    read("Phiên đã hết hạn")
    failure="server_unavailable"
    read("Không đọc được")
    failure,payload.takeRecruitment=nil,nil
    for i=count+1,#requests do
        assert(requests[i][1]=="beginRecruitmentRead" and #requests[i][2]==0 and requests[i][3]=="()Z")
    end
    data.row,CCScaleBy=previous,oldScale
    opened.UI_main_bottom=menu
end
do
    local previous=data.row
    for _,entry in ipairs(require("scripts/content_manifest").templates) do
        local saved=entry.display
        entry.display={bag={scale=0.55},roster={scale=0.75},equipment={scale=0.8}}
        data.row=function(db,kind,id)
            if id==entry.templateId then return nativeRow(db,kind,id) end
            return previous(db,kind,id)
        end
        if entry.kind=="hero" then
            local last=payload.roster.heroes[3]
            local prior=last.templateId
            last.templateId=entry.templateId
            press(buttons[1])
            local image=opened.UI_Bag_heroCell:getUIByName("Image_icon")
            assert(image.sx==0.75 and image.portrait==entry.path)
            assert(lobby.close())
            last.templateId=prior
        elseif entry.kind=="equipment" then
            local arm=payload.ownedAssets.equipment[1]
            local prior=arm.templateId
            arm.templateId=entry.templateId
            lobby.equipment()
            local image=opened.UI_Bag_ArmCell:getUIByName("Image_icon")
            assert(image.sx==0.8 and image.portrait==entry.path)
            assert(lobby.close())
            arm.templateId=prior
        end
        data.row=previous
        entry.display=saved
    end
end
press(buttons[1])
local rosterPanel = opened.UI_Bag_heroPanel
local rows = rosterPanel:getUIByName("ListView_show").children
assert(#rows == 2 and #rows[1].children == 2 and #rows[2].children == 1)
assert(rows[1].size.width == 928 and rows[1].children[2].position.x == 468)
assert(rosterPanel:getUIByName("Label_limitNum2").text=="/5")
do
    -- Open the last cell, wrap through the protagonist and check a stale arrow.
    opened.UI_Bag_heroCell.events.Panel_2()
    local last=assert(opened.UI_heroDetail_main)
    assert(last:getUIByName("Button_right").touch and last:getUIByName("Label_levelValue").text=="3")
    last.events.Button_right()
    local main=opened.UI_heroDetail_main
    assert(main~=last and last.root.removed and main:getUIByName("Label_levelValue").text=="10")
    last.events.Button_left()
    assert(opened.UI_heroDetail_main==main)
    main.events.Button_right()
    local other=opened.UI_heroDetail_main
    assert(other:getUIByName("Label_levelValue").text=="6")
    press(other:getUIByName("Button_huoqutujing"))
    assert(opened.UI_Bag_heroGuidePanel and not opened.UI_Bag_heroGuidePanel.root.removed)
    press(other:getUIByName("Button_information"))
    assert(opened.UI_Bag_heroGuidePanel.root.removed)
    other.events.Button_left()
    local first=opened.UI_heroDetail_main
    assert(first:getUIByName("Label_levelValue").text=="10" and opened.UI_Bag_heroGuidePanel.root.removed)
    first.events.Button_back()
    assert(first.root.removed and not rosterPanel.root.removed)
end
rosterPanel.events.Button_addLimit()
assert(not opened.UI_current_buy and notices[#notices]:find("Chưa xác minh",1,true))
local heroQuote={bag="hero",step=2,purchases=1,limit=2,gold=5,policyRevision=string.rep("a",64)}
payload.ownedAssets.bagQuotes={heroQuote,{bag="equipment",step=3,purchases=0,limit=1,gold=8,
    policyRevision=string.rep("c",64)}}
rosterPanel.events.Button_addLimit()
local buy=opened.UI_current_buy
assert(buy:getUIByName("Label_content1").text:find("5 nguyên bảo",1,true))
local beforeCancel=#requests
buy.events.Button_cancel()
buy.events.Button_confirm()
assert(buy.root.removed and #requests==beforeCancel)
rosterPanel.events.Button_addLimit()
failure="insufficient_gold"
opened.UI_current_buy.events.Button_confirm()
local denied=requests[#requests]
assert(denied[1]=="beginExpandBag" and denied[2][1]=="hero" and denied[2][2]==1 and denied[2][3]=="42")
assert(denied[2][4]==heroQuote.policyRevision and refreshes==0 and notices[#notices]:find("Không đủ",1,true))
failure=nil
heroQuote.purchases=2
rosterPanel.events.Button_addLimit()
assert(notices[#notices]:find("giới hạn",1,true))
press(rosterPanel:getUIByName("Button_heroFragment"))
assert(not rosterPanel:getUIByName("Button_sweep").visible and rosterPanel:getUIByName("ListView_show2").visible)
local fragment = opened.UI_Bag_heroFragmentCell
assert(fragment:getUIByName("Label_numEnough").text=="12/5")
assert(fragment:getUIByName("Image_inTeam").visible and
    fragment:getUIByName("Image_inTeam").portrait=="gameImage/heroBag/yishangzhen.png")
assert(effectPath=="bag/hechenganniuTX" and effectPlayed=="hechenganniuTX")
assert(fragment:getUIByName("Button_use").fontSize==24 and #fragment:getUIByName("Button_use").children==1)
do
    local n=#requests
    local stack=payload.ownedAssets.fragments[1]
    stack.freeSlots=1
    fragment.events.Button_use()
    local choose=opened.UI_Bag_hecheng
    choose.events.Button_add()
    choose.events.Button_use()
    assert(#requests==n and choose.root.removed and notices[#notices]:find("1 ô",1,true))
    stack.freeSlots=0
    fragment.events.Button_use()
    assert(#requests==n and opened.UI_Bag_hecheng==choose and notices[#notices]:find("đã đầy",1,true))
    stack.freeSlots=2
    fragment.events.Button_use()
    choose.events.Button_use()
    assert(#requests==n and not opened.UI_Bag_hecheng.root.removed and lobby.close())
end
fragment.events.Button_use()
local dialog = opened.UI_Bag_hecheng
dialog.events.Button_add10()
assert(dialog:getUIByName("Label_num").text=="2")
failure="bag_full"
dialog.events.Button_use()
assert(dialog.root.removed and requests[#requests][1]=="beginCompose" and refreshes==0)
assert(notices[#notices]:find("đã đầy",1,true))
failure=nil
fragment.events.Button_use()
dialog=opened.UI_Bag_hecheng
dialog.events.Button_add()
dialog.events.Button_use()
local mutation=requests[#requests-2]
assert(requests[#requests-1][1]=="beginRosterRead" and requests[#requests][1]=="beginAssetsRead")
assert(mutation[1]=="beginCompose" and mutation[2][1]==50001 and mutation[2][2]==2)
assert(mutation[2][3]=="42" and mutation[2][4]==payload.ownedAssets.configRevision and refreshes==1)
do
    local oldRequest,oldReady=host.request,host.loading.ready
    local stack=payload.ownedAssets.fragments[1]
    local oldSets=stack.sets
    stack.sets="1"
    local posts,reads,late,failed,ready=0,0,nil,nil,false
    host.loading.ready=function() return ready end
    host.request=function(method,args,sig,done,fail)
        if method=="beginCompose" then
            posts=posts+1
            late,failed=done,fail
        elseif method=="beginProfileRead" then
            reads=reads+1
            if reads==1 then fail() else done("ok") end
        else oldRequest(method,args,sig,done,fail) end
    end
    local tap=opened.UI_Bag_heroFragmentCell.events.Button_use
    local n=#requests
    tap(); tap()
    assert(posts==1 and reads==0)
    failed(); late("ok"); tap()
    assert(posts==1 and reads==0 and #requests==n and refreshes==1)
    ready=true
    tap()
    assert(posts==1 and reads==1 and #requests==n)
    tap(); late("ok"); tap()
    assert(posts==1 and reads==2 and refreshes==2 and #requests==n+2)
    assert(requests[n+1][1]=="beginRosterRead" and requests[n+2][1]=="beginAssetsRead")
    tap=opened.UI_Bag_heroFragmentCell.events.Button_use
    tap()
    local uid=profile.uid
    profile.uid=uid+1
    late("ok")
    profile.uid=uid
    assert(posts==2 and reads==2 and refreshes==2)
    tap(); late("stale_profile"); late("ok")
    assert(posts==3 and reads==3 and refreshes==3 and #requests==n+4)
    stack.sets=oldSets
    host.request,host.loading.ready=oldRequest,oldReady
end
rosterPanel=opened.UI_Bag_heroPanel
assert(rosterPanel:getUIByName("ListView_show2").visible)
press(rosterPanel:getUIByName("Button_hero"))
assert(rosterPanel:getUIByName("ListView_show").visible)
do
    local stack=payload.ownedAssets.fragments[1]
    stack.quantity,stack.required="2",empty
    press(rosterPanel:getUIByName("Button_heroFragment"))
    local cell=opened.UI_Bag_heroFragmentCell
    local n=#requests
    cell.events.Button_use()
    local view=assert(opened.UI_guide_panel)
    assert(view:getUIByName("Label_ownNum").text=="2/5" and not view:getUIByName("Image_icon").visible)
    assert(lobby.close() and view.root.removed and not rosterPanel.root.removed and #requests==n)
    stack.quantity,stack.required="12",5
end
rosterPanel.events.Button_back()
do
    -- The roster order may change between a debit and the next snapshot.
    -- A lost POST response still requires a fresh read, never a second POST.
    local saved,previous,request=payload.roster,payload.evolutionQuote,host.request
    for _,outcome in ipairs({"ok","server_unavailable","timeout"}) do
        payload.roster=saved
        press(buttons[1])
        opened.UI_Bag_heroCell.events.Panel_2()
        opened.UI_heroDetail_main.events.Button_right()
        opened.UI_heroDetail_main.events.Button_right()
        local old=opened.UI_heroDetail_main
        assert(old:getUIByName("Label_levelValue").text=="6")
        payload.evolutionQuote={revision="42",configRevision=string.rep("e",64),ruleId=701,templateId=795,
            newTemplateId=795,step=1,copper=10,requiredLevel=5,eligible=true,materials={
                {slot=1,templateId=10010,table="item_normal",held="4",required=2},
                {slot=2,templateId=800,table="hero",held="1",owned="5",required=1},
                {slot=3,templateId=10012,table="item_normal",held="1",required=1}}}
        press(old:getUIByName("Button_jinJie"))
        local page=opened.UI_heroDetail_progress
        local posts,reads=0,0
        host.request=function(method,args,sig,done,failed)
            if method=="beginEvolveHero" then
                assert(args[1]==first and args[2]==701)
                posts=posts+1
                if outcome=="timeout" then failed() else done(outcome) end
                done("ok")
                return
            end
            assert(method=="beginFormationRead",method)
            reads=reads+1
            payload.roster={heroes={{id=first,templateId=795,level=6,evolveStep=1,prototypeId=795},
                saved.heroes[1],{id=second,templateId=795,level=3,prototypeId=795}}}
            done("ok")
        end
        page.events.Button_progress()
        page.events.Button_progress()
        host.request=request
        assert(posts==1 and reads==1 and old.root.removed)
        local current=opened.UI_heroDetail_main
        assert(current~=old and current:getUIByName("Label_name").text=="Hero 795 +1")
        assert(opened.UI_heroDetail_progress~=page and opened.UI_heroDetail_progress:getUIByName("Label_levelBefore").text=="1")
        assert(lobby.close() and current.root.removed)
        opened.UI_Bag_heroPanel.events.Button_back()
    end
    payload.roster,payload.evolutionQuote=saved,previous
end
payload.itemBag.revision="42"
press(buttons[2])
local popup = menu.root.children[#menu.root.children]
assert(#popup.children == 1 and popup.position.y == 90)
press(popup.children[1])
assert(popup.removed and requests[#requests][1] == "beginBagRead")
assert(opened.UI_Bag_ItemPanel ~= bag)
press(opened.UI_Bag_ItemPanel:getUIByName("Button_item6"))
do
    local n=#requests
    local cell=opened.UI_Bag_ArmFragmentCell
    assert(cell:getUIByName("Button_show").text==lang("zyl_bag_9"))
    cell.events.Button_show()
    local view=opened.UI_guide_panel
    assert(view:getUIByName("Label_ownNum").text=="4" and #requests==n and lobby.close())
    assert(lobby.close())
    cell.events.Button_show()
    assert(view.root.removed and opened.UI_guide_panel==view)
    payload.itemBag.items[2].quantity="9"
    payload.itemBag.revision="41"
    press(buttons[2])
    press(menu.root.children[#menu.root.children].children[1])
    press(opened.UI_Bag_ItemPanel:getUIByName("Button_item6"))
    opened.UI_Bag_ArmFragmentCell.events.Button_show()
    assert(requests[#requests][1]=="beginBagRead" and notices[#notices]:find("đã thay đổi",1,true))
    payload.itemBag.revision="42"
    assert(lobby.close())
    press(buttons[2])
    press(menu.root.children[#menu.root.children].children[1])
    press(opened.UI_Bag_ItemPanel:getUIByName("Button_item6"))
end
opened.UI_Bag_ArmFragmentCell.events.Button_show()
assert(requests[#requests-1][1]=="beginCompose" and requests[#requests-1][2][1]==10002)
assert(lobby.close())
lobby.equipment()
local equipment=opened.UI_Bag_ArmPanel
do
    opened.UI_Bag_ArmCell.events.Panel_87()
    local window=opened.UI_armAndTreasure_main
    assert(not window:getUIByName("Button_discharge").visible)
    assert(opened.UI_Tips_ArmDesCell:getUIByName("Label_des").text=="Fixture equipment")
    local count=#requests
    press(window:getUIByName("Button_label1"))
    assert(#requests==count)
    window.events.Button_back()
    assert(window.root.removed)
end
assert(equipment:getUIByName("Label_limitNum2").text=="/2")
equipment.events.Button_addLimit()
payload.ownedAssets.equipmentCapacity=5
local oldRefreshes=refreshes
opened.UI_current_buy.events.Button_confirm()
assert(requests[#requests-1][1]=="beginExpandBag" and requests[#requests-1][2][1]=="equipment")
assert(refreshes==oldRefreshes+1)
equipment=opened.UI_Bag_ArmPanel
assert(equipment:getUIByName("Label_limitNum2").text=="/5")
press(equipment:getUIByName("Button_armFragment"))
assert(equipment:getUIByName("ListView_show1").visible and not equipment:getUIByName("Button_compose").visible)
local count=#requests
opened.UI_Bag_ArmFragmentCell.events.Button_show()
assert(#requests==count and opened.UI_guide_panel:getUIByName("Label_ownNum").text=="3/4")
assert(lobby.close() and not equipment.root.removed)
equipment.events.Button_exit()
local part=payload.ownedAssets.fragments[2]
part.required,part.ready=4,true
lobby.equipment()
equipment=opened.UI_Bag_ArmPanel
press(equipment:getUIByName("Button_armFragment"))
local gearCell=opened.UI_Bag_ArmFragmentCell
assert(gearCell:getUIByName("Label_tips").visible and gearCell:getUIByName("Button_show").fontSize==28)
count=#requests
gearCell.events.Button_show()
assert(#requests==count and not opened.UI_guide_panel.root.removed and lobby.close())
equipment.events.Button_exit()
part.quantity,part.sets="4","1"
lobby.equipment()
equipment=opened.UI_Bag_ArmPanel
press(equipment:getUIByName("Button_armFragment"))
gearCell=opened.UI_Bag_ArmFragmentCell
assert(not gearCell:getUIByName("Label_tips").visible and #gearCell:getUIByName("Button_show").children==1)
gearCell.events.Button_show()
assert(requests[#requests-1][1]=="beginCompose" and requests[#requests-1][2][2]==1)
assert(lobby.close())
payload.formationBoard=slots(false,"1",first,nil,true)
payload.formationBoard.dischargeLevel=30
payload.roster.heroes[2].attributes={ownerRevision="42",evolutionRevision=string.rep("e",64),
    previewRuleId=701,scope="hero_arm_and_strength_gifts",activeUnionIds={21,22},evaluatedUnionIds={21,22,23},values={}}
for i,id in ipairs({1,4,5,9,2,3,6}) do
    payload.roster.heroes[2].attributes.values[i]={key=id,current=138+i,growth=2.5,preview=142.25+i}
end
payload.ownedAssets.equipmentLevel=7
do
    local oldLang,read=lang,data.row
    lang=function(key) return key=="heroFormation_7" and "Links +%s" or oldLang(key) end
    local roster=payload.roster.heroes
    roster[4]={id="9007199254740996",templateId=900,prototypeId=804,level=90,isMain=false}
    local invalid=false
    data.row=function(db,kind,id)
        local row=read(db,kind,id)
        if db=="hero" and id==900 then
            row.init_quality="5"
            if invalid then row.union_hero_id="23|23" end
        end
        return row
    end
    controls.open(3)
    local selection=opened.UI_heroFormation_choose
    local cells=selection:getUIByName("ListView_14").children[2].children
    -- 795+800 ordinary and 795+804 threshold. Both count by prototype.
    assert(cells[1].widgets.Label_name.text=="Hero 900" and cells[1].widgets.Label_bind.text=="Links +1")
    assert(cells[2].widgets.Label_bind.text=="Links +1")
    local cell=opened.UI_heroFormation_chooseItem
    local before=#requests
    cell.events.Image_frame()
    local only=opened.UI_heroDetail_main
    assert(only:getUIByName("Label_name").text=="Hero 800")
    for _,key in ipairs({"Button_change","Button_takeOff","Button_levelUp","Button_evaluate","Button_jinJie"}) do
        assert(not only:getUIByName(key).visible,key)
    end
    cell.events.Button_in()
    selection.events.Panel_2()
    assert(not selection.root.removed and not only.root.removed and #requests==before)
    only.events.Button_back()
    assert(only.root.removed and not selection.root.removed and #requests==before)
    roster[4].prototypeId=899
    controls.open(3)
    cells=opened.UI_heroFormation_choose:getUIByName("ListView_14").children[2].children
    assert(cells[1].widgets.Label_name.text=="Hero 800" and cells[2].widgets.Label_bind.text==" ")
    cell.events.Button_in()
    assert(#requests==before+2)
    invalid=true
    controls.open(3)
    cells=opened.UI_heroFormation_choose:getUIByName("ListView_14").children[2].children
    assert(cells[1].widgets.Label_name.text=="Hero 900" and notices[#notices]:find("Thiếu dữ liệu duyên",1,true))
    invalid=false
    controls.open(2)
    cells=opened.UI_heroFormation_choose:getUIByName("ListView_14").children[2].children
    assert(cells[2].widgets.Label_bind.text==" ") -- replaced owner no longer contributes
    local submit,callbacks=host.request,{}
    host.request=function(method,args,_,done,failed)
        assert(method=="beginPlaceHero" and args[2]==second and args[4]==first)
        callbacks[#callbacks+1]={done,failed}
    end
    local buttons=opened.UI_heroFormation_chooseItem.events
    buttons.Button_in()
    buttons.Button_in()
    buttons.Image_frame()
    assert(#callbacks==1 and opened.UI_heroDetail_main==only)
    callbacks[1][2]()
    buttons.Button_in()
    callbacks[1][1]("ok")
    buttons.Button_in()
    assert(#callbacks==2)
    callbacks[2][1]("formation_duplicate_prototype")
    buttons.Button_in()
    host.request=submit
    local prior=#requests
    callbacks[3][1]("catalog_changed")
    assert(requests[prior+1][1]=="beginFormationRead" and notices[#notices]:find("Điều kiện mở ô",1,true))
    controls.reset()
    roster[4],lang,data.row=nil,oldLang,read
end
local arm=payload.ownedAssets.equipment[1]
arm.revision,arm.equipType="3",2
arm.level,arm.baseAttributes=3,{["1"]=12,["11"]=250}
payload.levelCheck={heroId=first,templateId=795,level=6,limit=30,expNeeded=7,expHeld=8,currentExp=3,levelExp=10}
payload.levelCheck.revision,payload.levelCheck.configRevision="42",string.rep("b",64)
payload.levelCheck.materials={}
for i,id in ipairs({10010,10012,10014,10015}) do
    payload.levelCheck.materials[i]={templateId=id,table="item_normal",unitExp=2,quantity=i==1 and "4" or "0"}
end
lobby.formation()
opened.UI_heroFormation_hero3.events.Panel_touch()
assert(not opened.UI_heroDetail_main:getUIByName("Image_country").visible)
assert(not opened.UI_heroDetail_main:getUIByName("Image_career").visible)
assert(not opened.UI_heroDetail_main:getUIByName("Button_levelUp").visible)
assert(not opened.UI_heroDetail_main:getUIByName("Button_takeOff").visible)
assert(opened.UI_heroDetail_attr:getUIByName("Label_title").text=="Mẫu")
assert(opened.UI_heroDetail_attr:getUIByName("Label_title").visible and not opened.UI_heroDetail_attr:getUIByName("Image_title").visible)
assert(opened.UI_heroDetail_attr:getUIByName("Label_attr1").text==100)
assert(lobby.close())
slot(2)
local position=opened.UI_heroFormation_hero3
do
    for _,key in ipairs({"Panel_brochure","Panel_bingfu","Panel_bingshu","Panel_jobskill",
        "Panel_hunshi","Panel_hunyu","Button_morale","Button_soulSkill","Button_fushen",
        "Image_arrow_levelUp","Image_arrow_progress","Image_arrow_awake","Image_slot_arrow1"}) do
        assert(position:getUIByName(key).visible==false,key)
    end
    assert(not position:getUIByName("Image_brochure_slot1").touch)
    position.events.Button_equip()
    local equipment=opened.UI_heroFormation_hero3_equip_cell
    assert(equipment and not equipment:getUIByName("Image_armMasterRed").visible)
    assert(position:getUIByName("Image_equip_xuanzhong").visible)
    assert(lobby.close() and equipment.root.removed)
    assert(not position:getUIByName("Image_equip_xuanzhong").visible)
    position.events.Button_train()
    local train=opened.UI_heroFormation_hero3_train_cell
    assert(train and train:getUIByName("Button_starSoul").visible==false)
    assert(not train:getUIByName("Button_starSoul").touch)
    assert(not position:getUIByName("Image_train_xuanzhong").visible)
    assert(notices[#notices]:find("Bồi Dưỡng",1,true))
    position.events.Button_equip()
    assert(lobby.close() and opened.UI_heroFormation_hero3_equip_cell.root.removed)
end
position.events.Image_slot1()
assert(notices[#notices]:find("cấp 7",1,true))
profile.level=7
position.events.Image_slot1()
do
    local cell=opened.UI_heroFormation_armChooseItem
    local labels=assert(cell:getUIByName("Image_bg").children[1],cell:getUIByName("Label_union").text)
    assert(labels.children[1].children[1].text=="Attribute 11:" and labels.children[1].children[2].text=="2.5%")
    assert(labels.children[2].children[2].text==12)
end
opened.UI_heroFormation_armChooseItem.events.Button_equip()
local wear=requests[#requests-2]
assert(wear[1]=="beginChangeEquipment" and wear[2][1]==2 and wear[2][2]==first and wear[2][3]==arm.id)
assert(wear[2][4]=="42" and wear[2][5]=="3" and wear[2][6]==1)
arm.heroId,arm.position,arm.revision=first,2,"4"
do
    arm.refinementLevel,arm.refinementTotalExp=0,"0"
    payload.ownedAssets.refinementUnlock=35
    opened.UI_heroFormation_hero3.events.Image_slot1()
    local window=opened.UI_armAndTreasure_main
    local tab=window:getUIByName("Button_label2")
    assert(window:getUIByName("Label_gradeNum").text=="16")
    local count=#requests
    press(tab)
    assert(#requests==count and notices[#notices]:find("35",1,true))
    profile.level=35
    local quote={equipmentId=arm.id,equipmentRevision="4",revision="42",templateId=arm.templateId,
        configRevision=string.rep("c",194),level=0,limit=12,currentExp=0,levelExp=10,manual=true,singleLevel=35,
        multiVip=0,materials={},offers={{steps=1,materials={["10201"]=5},affordable=true},
            {steps=10,materials={["10204"]=5},affordable=true}}}
    for i,n in ipairs({2,5,10,20}) do
        quote.materials[i]={templateId=10200+i,unitExp=n,quantity=i==2 and "1" or "5"}
    end
    payload.refinementQuote=quote
    failure="refinement_unverified"
    press(tab)
    local page=assert(opened.UI_armAndTreasure_strength_0,notices[#notices])
    assert(page:getUIByName("Label_level").text=="0/12" and page:getUIByName("Label_exp").text=="0/10")
    page.events.Button_refine_one()
    assert(#requests==count+1)
    failure=nil
    press(window:getUIByName("Button_label3"))
    press(tab)
    page=opened.UI_armAndTreasure_strength_0
    assert(page:getUIByName("Label_add4").text=="+20" and page:getUIByName("Label_talent").text:find("Next"))
    assert(opened.UI_armAtt_cell:getUIByName("Label_add_att").text=="+3")
    local icon=page:getUIByName("Image_cost2").children[1]
    count=#requests
    local hold=page:getUIByName("Image_cost1").children[1]
    hold.click(hold,TOUCH_EVENT_BEGAN)
    assert(page:getUIByName("Label_exp").text=="6/10")
    hold.click(hold,TOUCH_EVENT_CANCELED)
    assert(page:getUIByName("Label_exp").text=="0/10" and #requests==count)
    quote.multiVip=2
    page.events.Button_refine_five()
    assert(#requests==count and notices[#notices]:find("VIP",1,true))
    quote.multiVip=0
    quote.singleLevel=40
    page.events.Button_refine_one()
    assert(#requests==count and notices[#notices]:find("Chưa đạt cấp",1,true))
    quote.singleLevel=35
    icon.click(icon,TOUCH_EVENT_BEGAN)
    icon.click(icon,TOUCH_EVENT_CANCELED)
    assert(#requests==count)
    failure="insufficient_materials"
    icon.click(icon,TOUCH_EVENT_BEGAN)
    press(icon)
    local sent=requests[#requests]
    assert(sent[1]=="beginRefine" and sent[2][3]==0 and sent[2][4]==10202 and sent[2][5]==1)
    assert(sent[2][1]==arm.id and sent[2][2]=="4" and sent[2][6]=="42" and sent[2][7]==quote.configRevision)
    assert(notices[#notices]:find("Không đủ",1,true))
    page.events.Button_refine_five()
    assert(requests[#requests][2][3]==10 and requests[#requests][2][4]==0)
    failure=nil
    count=#requests
    page.events.Button_refine_one()
    assert(requests[count+1][2][3]==1 and window.root.removed)
    count=#requests
    page.events.Button_refine_one()
    assert(#requests==count)
    profile.level=7
end
do
    opened.UI_heroFormation_hero3.events.Image_slot1()
    local window=opened.UI_armAndTreasure_main
    local info=opened.UI_armAndTreasure_mainItem
    assert(#info:getUIByName("ListView_info").children==3)
    assert(not opened.UI_Tips_ArmStrengthCell:getUIByName("Button_strength").visible)
    local price={equipmentId=arm.id,templateId=arm.templateId,equipmentRevision="4",revision="42",
        configRevision=string.rep("a",194),level=3,limit=9,currentCost=2,offers={},reason="reinforcement_outcome_unknown"}
    payload.reinforcementQuote=price
    failure="reinforcement_unverified"
    press(window:getUIByName("Button_label1"))
    local readOnly=assert(opened.UI_armAndTreasure_strength)
    assert(notices[#notices]:find("Chỉ xem",1,true))
    local before=#requests
    readOnly.events.Button_one_times()
    readOnly.events.Button_multile_times()
    assert(#requests==before)
    failure=nil
    press(window:getUIByName("Button_label3"))
    price.currentCost=9
    press(window:getUIByName("Button_label1"))
    assert(notices[#notices]:find("Bảng phí",1,true) and opened.UI_armAndTreasure_strength==readOnly)
    price.currentCost=2
    press(window:getUIByName("Button_label1"))
    local page=assert(opened.UI_armAndTreasure_strength)
    assert(info.root.removed and page:getUIByName("Label_level").text=="3/9")
    assert(page:getUIByName("Label_next_level").text=="4/9" and page:getUIByName("Label_cost").text=="2")
    assert(page:getUIByName("Label_talent").text:find("Next",1,true))
    assert(#page:getUIByName("ListView_att").children==2)
    assert(opened.UI_armAtt_cell:getUIByName("Label_add_att").text=="+2")
    local count=#requests
    page.events.Button_one_times()
    assert(#requests==count and notices[#notices]:find("quy tắc",1,true))
    price.reason=nil
    price.offers={{mode="single",targetLevel=5,copper=2,affordable=true},
        {mode="multi",targetLevel=6,copper=9,affordable=true}}
    page.events.Button_multile_times()
    assert(#requests==count and notices[#notices]:find("Bảng phí",1,true))
    price.offers[2].copper=10
    failure="insufficient_copper"
    page.events.Button_multile_times()
    assert(requests[#requests][1]=="beginReinforce" and requests[#requests][2][3]=="multi")
    assert(notices[#notices]:find("Không đủ bạc",1,true))
    failure=nil
    press(window:getUIByName("Button_label3"))
    count=#requests
    page.events.Button_one_times()
    assert(#requests==count and page.root.removed)
    press(window:getUIByName("Button_label1"))
    opened.UI_armAndTreasure_strength.events.Button_one_times()
    local sent=requests[count+2]
    assert(sent[1]=="beginReinforce" and sent[2][1]==arm.id and sent[2][2]=="4")
    assert(sent[2][3]=="single" and sent[2][4]=="42" and sent[2][5]==price.configRevision and window.root.removed)
end
do
    local gear=payload.ownedAssets.equipment
    gear[2]={id="9007199254740996",templateId=113001,equipType=2,revision="3",heroId="1",position=2}
    gear[3]={id="9007199254740997",templateId=113001,equipType=2,revision="1",heroId=empty}
    local function openChange()
        opened.UI_heroFormation_hero3.events.Image_slot1()
        local detail=opened.UI_armAndTreasure_main
        detail.events.Button_change()
        assert(detail.root.removed)
        return opened.UI_heroFormation_armChoose
    end
    local selector=openChange()
    local check=selector:getUIByName("CheckBox_12")
    assert(not check:getSelectedState() and #selector:getUIByName("ListView_10").children==4)
    selector.events.CheckBox_12()
    assert(#selector:getUIByName("ListView_10").children==2)
    opened.UI_heroFormation_armChooseItem.events.Button_equip()
    local change=requests[#requests-2]
    assert(change[1]=="beginMoveEquipment" and change[2][3]==gear[3].id and change[2][6]==0)
    assert(change[2][7]==arm.id and change[2][8]=="4")
    selector=openChange()
    failure="bag_full"
    opened.UI_heroFormation_armChooseItem.events.Button_equip()
    local move=requests[#requests]
    assert(move[1]=="beginMoveEquipment" and move[2][3]==gear[2].id and move[2][6]==1)
    assert(move[2][7]==arm.id and move[2][8]=="4" and not selector.root.removed)
    assert(notices[#notices]:find("Không đủ chỗ",1,true))
    failure=nil
    opened.UI_heroFormation_armChooseItem.events.Button_equip()
    assert(selector.root.removed)
    gear[2],gear[3]=nil,nil
end
opened.UI_heroFormation_hero3.events.Image_slot1()
opened.UI_armAndTreasure_main.events.Button_discharge()
local detach=requests[#requests-2]
assert(detach[1]=="beginChangeEquipment" and detach[2][5]=="4" and detach[2][6]==0)
do
    local right=opened.UI_heroFormation_hero3_list_cell
    local summary=opened.UI_heroFormation_hero_union
    assert(right:getUIByName("Label_1Num").text=="139")
    assert(summary:getUIByName("Label_bind1").text=="Union 22")
    assert(summary:getUIByName("Label_bind2").text=="Union 23")
    assert(summary:getUIByName("Label_bind3").text=="Union 21")
    assert(summary:getUIByName("Label_bind14").text==" ")
    local before=#requests
    right.events.Panel_union()
    local popup=assert(opened.UI_heroFormation_unionPop)
    local rows=popup:getUIByName("ListView_1").children
    assert(#rows==3 and rows[1].widgets.Image_flag_light.visible and rows[2].widgets.Image_flag.visible)
    assert(rows[3].widgets.Label_name.text=="Union 21" and rows[3].widgets.Label_attr.text=="Linked Hero")
    local badges=rows[2].widgets.ListView_show.children
    assert(#badges==3 and badges[1].opacity==255 and badges[2].opacity==255 and badges[3].opacity==150)
    badges[2].click(badges[2],2)
    local group=assert(opened.UI_heroFormation_union_group)
    assert(group:getUIByName("Label_tilte").text=="Test condition")
    local members=group:getUIByName("ListView_hero").children
    assert(#members==2 and members[1].children[1].children[1].opacity==255)
    assert(members[2].children[1].children[1].opacity==150)
    group.root.click(group.root,2)
    assert(group.root.removed and not popup.root.removed)
    local previous=opened.UI_guide_panel
    badges[1].click(badges[1],2)
    local guide=assert(opened.UI_guide_panel)
    assert(guide~=previous and guide:getUIByName("Label_ownNum").text=="1")
    group.root.click(group.root,2)
    assert(not guide.root.removed)
    press(guide.root)
    assert(guide.root.removed and not popup.root.removed)
    popup.root.click(popup.root,2)
    assert(popup.root.removed and #requests==before)
end
opened.UI_heroFormation_hero3.events.Panel_touch()
local detail=opened.UI_heroDetail_main
assert(not detail:getUIByName("Image_zhankai").visible and not detail:getUIByName("Button_group").visible)
assert(not detail:getUIByName("Button_gold").touch and not detail:getUIByName("Button_left").visible)
detail.events.Button_group()
assert(not detail:getUIByName("Image_zhankai").visible)
do
    local old=data.row
    data.row=function(db,t,id)
        if db=="function_node" and id==121 then return {require_lv="7"} end
        if db=="hero" then
            local row=old(db,t,id)
            row.hero_gold_open="1"
            return row
        end
        return old(db,t,id)
    end
    local menu=require("scripts/hero_visibility")
    local p={level=7,levelUnlocks={level=7,revision=require("scripts/content_manifest").unlockRevision,open={121}}}
    local ctx=menu.bind(p,{level=7,templateId=1,isMain=true},{hero_gold_open="1",init_quality="5"})
    assert(ctx.info:isCanUpGold())
    p.levelUnlocks.revision="stale"
    assert(not menu.bind(p,{level=7,templateId=1,isMain=true},{hero_gold_open="1"}).info:isCanUpGold())
    data.row=old
end
assert(detail:getUIByName("Image_country").portrait=="gameImage/country/country_2.png")
assert(detail:getUIByName("Image_career").portrait=="gameImage/career/career_3.png")
assert(detail:getUIByName("Image_career").visible and detail:getUIByName("Image_country").visible)
assert(opened.UI_heroDetail_attr:getUIByName("Label_attr1").text==139)
assert(opened.UI_heroDetail_attr:getUIByName("Label_name7").text=="Attribute 6")
assert(opened.UI_heroDetail_detailBg:getUIByName("ListView_3").children[2],
    "missing Union section in hero 795")
local initialInfoRows=#opened.UI_heroDetail_detailBg:getUIByName("ListView_3").children
assert(initialInfoRows>=1)
assert(detail:getUIByName("Button_levelUp").visible)
assert(not detail:getUIByName("Button_jiangXing").visible and not detail:getUIByName("Button_xilian").visible)
count=#requests
detail.events.Button_takeOff()
assert(#requests==count and notices[#notices]:find("cấp 30",1,true))
press(detail:getUIByName("Button_levelUp"))
assert(requests[#requests][1]=="beginLevelCheck" and requests[#requests][2][1]==first)
local levels=opened.UI_heroDetail_levelUpBg
assert(not opened.UI_heroDetail_detailBg.root.visible and levels:getUIByName("Label_attrAdd1").text=="+2.5")
assert(levels:getUIByName("Label_level").text==6 and levels:getUIByName("Label_exp").text=="3/10")
assert(levels:getUIByName("ProgressBar_7").visible and levels:getUIByName("ProgressBar_7").percent==30)
local absent=assert(levels:getUIByName("Image_exp1").children[1],notices[#notices])
local held=levels:getUIByName("Image_exp2").children[1]
assert(absent.children[2].portrait=="gameImage/icon/item/exp10014.png" and absent.opacity==150)
assert(held.children[2].portrait=="gameImage/icon/item/exp10010.png" and held.opacity==255)
assert(held.children[1].portrait=="gameImage/frame/frame_3.png" and held.children[3].text=="4")
assert(held.size.width==80 and levels:getUIByName("Image_plus1").visible and not levels:getUIByName("Image_plus2").visible)
do
    local before=#requests
    levels.events.Image_exp2()
    local guide=assert(opened.UI_guide_panel,notices[#notices])
    assert(guide:getUIByName("Label_ownNum").text=="4" and guide:getUIByName("Label_name").text=="EXP 10010")
    assert(not guide:getUIByName("Button_yijian").visible and not guide:getUIByName("Button_reset").visible)
    local rows=guide:getUIByName("ListView_show").children
    assert(#rows==8 and rows[1].widgets.Label_title.text=="Source 3" and rows[1].widgets.Image_go.visible)
    assert(rows[2].widgets.Label_title.text=="Source 7" and not rows[2].widgets.Image_go.visible)
    assert(rows[3].widgets.Image_lock.visible and not rows[3].widgets.Image_go.visible)
    assert(rows[4].widgets.Label_title.text:find("#9",1,true))
    assert(rows[5].widgets.Image_lock.visible and not rows[5].widgets.Image_go.visible)
    assert(rows[6].widgets.Label_title.text=="Chapter 11 -- Stage 2" and not rows[6].widgets.Image_go.visible)
    assert(rows[6].widgets.Label_battleName.text=="Thường  ?/3")
    assert(rows[7].widgets.Label_title.text=="Elite -- Stage 6" and rows[7].widgets.Label_battleName.text=="Tinh anh  ?/3")
    assert(not rows[7].widgets.Image_go.visible and not rows[7].widgets.Image_lock.visible)
    assert(rows[8].widgets.Label_title.text=="Chapter 11 -- Stage 8")
    assert(rows[3].widgets.Label_battleName.text=="Mở ở cấp 80.")
    assert(rows[5].widgets.Label_battleName.text=="Mở ở cấp 80.")
    press(rows[3])
    assert(notices.title=="Nguồn nhận" and notices[#notices]=="Mở ở cấp 80.")
    local savedUnlocks=profile.levelUnlocks
    profile.levelUnlocks={level=profile.level,revision="stale",open={4}}
    press(rows[1])
    assert(notices[#notices]==require("scripts/vi_VN").bag.unknown and not guide.root.removed)
    profile.levelUnlocks=savedUnlocks
    press(rows[2]);press(rows[3]);press(rows[4]);press(rows[5]);press(rows[6]);press(rows[8])
    assert(#requests==before+1 and requests[#requests][1]=="beginCampaignRead" and not guide.root.removed)
    assert(lobby.close() and guide.root.removed and not detail.root.removed)
    local read=data.row
    data.row=function(db,kind,id)
        if db=="function_node" and id==4 then return {require_lv="1",require_mission_id="8001"} end
        return read(db,kind,id)
    end
    levels.events.Image_exp1()
    -- checkStronghLink groups open sources first. Find the same link even when it moved.
    local blocked
    for _,row in ipairs(opened.UI_guide_panel:getUIByName("ListView_show").children) do
        if row.widgets.Label_title.text=="Source 3" then blocked=row end
    end
    assert(blocked and not blocked.widgets.Image_go.visible and not blocked.widgets.Image_lock.visible)
    local previousCount=#notices
    press(blocked)
    assert(#notices==previousCount+1 and notices[#notices]==require("scripts/vi_VN").bag.unknown,notices[#notices])
    assert(lobby.close())
    data.row=read
    before=before+1
    local savedRevision=profile.revision
    profile.revision=42
    payload.campaignProgress={status="ok",level=profile.level,revision="42",configRevision=string.rep("a",64),
        chapters={{id=11,kind=1,stages={{id=2,open=false,limit=3,remaining=0}}},
            {id=12,kind=2,stages={{id=6,open=true,limit=3,remaining=2}}}}}
    for _,invalid in ipairs({{"revision","41"},{"level",profile.level+1},{"configRevision",string.rep("z",64)}}) do
        local view=payload.campaignProgress
        local key,old=invalid[1],view[invalid[1]]
        view[key]=invalid[2]
        levels.events.Image_exp1()
        local list=opened.UI_guide_panel:getUIByName("ListView_show").children
        assert(not list[6].widgets.Image_go.visible and not list[7].widgets.Image_go.visible)
        assert(lobby.close())
        view[key]=old
        before=before+1
    end
    levels.events.Image_exp1()
    press(rows[1])
    assert(#requests==before+2 and opened.UI_guide_panel:getUIByName("Label_ownNum").text=="0")
    local refreshed=opened.UI_guide_panel:getUIByName("ListView_show").children
    assert(refreshed[6].widgets.Label_battleName.text=="Tinh anh  2/3" and refreshed[6].widgets.Image_go.visible)
    assert(refreshed[7].widgets.Label_battleName.text=="Thường  0/3" and refreshed[7].widgets.Image_lock.visible)
    local campaign=require("scripts/campaign")
    local open,calls=campaign.open,0
    campaign.open=function() calls=calls+1 end
    press(refreshed[7])
    assert(calls==0 and not opened.UI_guide_panel.root.removed)
    profile.revision=43
    press(refreshed[6])
    assert(calls==0 and not opened.UI_guide_panel.root.removed)
    profile.revision=42
    press(refreshed[6]); press(refreshed[6])
    profile.revision=savedRevision
    campaign.open=open
    assert(calls==1 and #requests==before+2 and opened.UI_guide_panel.root.removed)
    payload.campaignProgress=nil
end
local beforeBlockedLevel=#requests
levels.events.Button_levelUp()
assert(#requests==beforeBlockedLevel and requests[#requests][1]=="beginCampaignRead")
assert(notices[#notices]:find("định mức",1,true))
do
    local quote=payload.levelCheck
    local function reload()
        press(detail:getUIByName("Button_information"))
        press(detail:getUIByName("Button_levelUp"))
    end
    quote.eligible=true
    quote.offers={{mode="single",targetLevel=7,totalExp=60,itemCost={["10010"]=4}}}
    reload()
    -- Three earned plus eight paid exceeds the exact threshold. No silent loss.
    local before=#requests
    levels.events.Button_levelUp()
    assert(#requests==before)
    -- Only a reviewed additive delta permits carry. The original reader
    -- maps 61 to level 7 and 62 to level 8 on this synthetic curve.
    local single=quote.offers[1]
    single.totalExp=61
    for _,delta in ipairs({false,7,8}) do
        single.grantedExp=delta or nil
        reload()
        before=#requests
        failure="stale_profile"
        levels.events.Button_levelUp()
        failure=nil
        assert(#requests==before+(delta==8 and 1 or 0))
    end
    single.grantedExp,single.totalExp=nil,60
    quote.currentExp,quote.expNeeded,quote.expHeld=2,8,10
    quote.materials[1].quantity="5"
    quote.offers[2]={mode="auto",targetLevel=8,totalExp=62,itemCost={["10010"]=5},costIndex=2}
    for _,bad in ipairs({{second,795,0},{first,796,0},{first,795,-1},{first,795,0.5},{first,795,2147483648}}) do
        quote.heroId,quote.templateId,single.costIndex=unpack(bad)
        reload()
        before=#requests
        levels.events.Button_levelUp()
        assert(#requests==before)
    end
    quote.heroId,quote.templateId,single.costIndex=first,795,0
    reload()
    failure="stale_profile"
    levels.events.Button_levelUpFive()
    local req=requests[#requests]
    assert(req[1]=="beginLevelUp" and req[2][1]==first and req[2][2]=="auto")
    assert(req[2][3]=="42" and req[2][4]==quote.configRevision and req[2][5]==2)
    before=#requests
    levels.events.Button_levelUp()
    assert(#requests==before and not detail.root.removed)
    failure=nil
    reload()
    local original,complete=host.request
    host.request=function(method,args,signature,done)
        assert(not complete and method=="beginLevelUp" and args[2]=="single" and args[5]==0)
        assert(signature:match("String;I%)Z$"))
        complete=done
    end
    levels.events.Button_levelUp()
    levels.events.Button_levelUpFive()
    detail.events.Button_back()
    detail.events.Button_change()
    detail.events.Button_takeOff()
    assert(not detail.root.removed and levels.root.visible)
    host.request=original
    local board=payload.formationBoard
    payload.formationBoard=slots(false,"1",second,first,true)
    payload.formationBoard.dischargeLevel=30
    complete("server_unavailable")
    complete("ok")
    assert(detail.root.removed and requests[#requests-1][1]=="beginFormationRead")
    assert(opened.UI_heroFormation_mainItem:getUIByName("Image_select3").visible)
    assert(not opened.UI_heroFormation_mainItem:getUIByName("Image_select2").visible)
    opened.UI_heroFormation_hero3.events.Panel_touch()
    detail=opened.UI_heroDetail_main
    assert(detail:getUIByName("Label_levelValue").text=="6")
    press(detail:getUIByName("Button_levelUp"))
    payload.formationBoard=slots(false,"1",second,nil,true)
    payload.formationBoard.dischargeLevel=30
    opened.UI_heroDetail_levelUpBg.events.Button_levelUp()
    assert(detail.root.removed and notices[#notices]==require("scripts/vi_VN").heroNoLongerDeployed)
    for i=1,6 do assert(not opened.UI_heroFormation_mainItem:getUIByName("Image_select"..i).visible) end
    payload.formationBoard=board
    lobby.formation()
    slot(2)
    opened.UI_heroFormation_hero3.events.Panel_touch()
    detail=opened.UI_heroDetail_main
end
detail.events.Button_change()
assert(detail.root.removed and lobby.close())
slot(2)
opened.UI_heroFormation_hero3.events.Panel_touch()
profile.level=30
opened.UI_heroDetail_main.events.Button_takeOff()
local remove=requests[#requests-2]
assert(remove[1]=="beginRemoveHero" and remove[2][1]==2 and remove[2][2]==first and remove[2][3]=="42")
assert(requests[#requests-1][1]=="beginFormationRead" and requests[#requests][1]=="beginAssetsRead")
do
    opened.UI_heroFormation_hero3.events.Panel_touch()
    local detail=opened.UI_heroDetail_main
    local progress=detail:getUIByName("Button_jinJie")
    assert(progress.visible)
    local previous=payload.levelCheck
    local stock={heroId=first,templateId=795,level=6,evolveStep=0,revision="42",
        items={["10010"]={held="4",owned="9007199254740993"}},heroes={["800"]={held="1",owned="6"}}}
    failure="materials_only"
    payload.levelCheck,payload.evolutionQuote=stock,stock
    press(detail:getUIByName("Button_levelUp"))
    local locked=opened.UI_heroDetail_levelUpBg
    local n=#requests
    locked.events.Button_levelUp()
    locked.events.Button_levelUpFive()
    assert(#requests==n and not locked:getUIByName("ProgressBar_7").visible)
    locked.events.Image_exp2()
    assert(opened.UI_guide_panel:getUIByName("Label_ownNum").text=="9007199254740993")
    assert(lobby.close())
    press(progress)
    local preview=opened.UI_heroDetail_progress
    assert(preview:getUIByName("Label_num1").text=="4/2" and preview:getUIByName("Label_num3").text=="0/1")
    assert(preview:getUIByName("Label_full").visible)
    n=#requests
    preview.events.Button_progress()
    preview.events.Image_frame2()
    assert(#requests==n and opened.UI_guide_panel:getUIByName("Label_ownNum").text=="6")
    assert(lobby.close())
    stock.heroId=second
    press(detail:getUIByName("Button_information"))
    press(progress)
    assert(opened.UI_heroDetail_progress:getUIByName("Label_full").text:find("chưa khớp",1,true))
    failure=nil
    payload.levelCheck=previous
    press(detail:getUIByName("Button_information"))
    local quote={revision="42",configRevision=string.rep("e",64),ruleId=701,templateId=795,newTemplateId=795,
        step=1,copper=10,requiredLevel=5,eligible=true,materials={
            {slot=1,templateId=10010,table="item_normal",held="4",required=2},
            {slot=2,templateId=800,table="hero",held="1",owned="5",required=1},
            {slot=3,templateId=10012,table="item_normal",held="1",required=1}}}
    payload.evolutionQuote=quote
    quote.copper=0
    press(progress)
    local page=opened.UI_heroDetail_progress
    assert(page:getUIByName("Label_full").text:find("chưa khớp",1,true))
    local before=#requests
    page.events.Button_progress()
    assert(#requests==before)
    press(detail:getUIByName("Button_levelUp"))
    quote.copper=10
    quote.revision="43"
    press(progress)
    assert(not opened.UI_heroDetail_progress:getUIByName("Label_attr1").visible)
    press(detail:getUIByName("Button_information"))
    assert(opened.UI_heroDetail_detailBg.root.visible and #opened.UI_heroDetail_detailBg:getUIByName("ListView_3").children==initialInfoRows)
    quote.revision="42"
    press(progress)
    page=opened.UI_heroDetail_progress
    assert(not page:getUIByName("Label_full").visible,page:getUIByName("Label_full").text)
    assert(page:getUIByName("Label_attr1").text==139 and page:getUIByName("Label_attrAdd1").text==143.25)
    assert(page:getUIByName("Label_num1").text=="4/2" and page:getUIByName("Label_num2").text=="1/1")
    assert(page:getUIByName("Label_num3").text=="1/1" and page:getUIByName("Label_wasteValue").text==10)
    for i,count in ipairs({"4","5","1"}) do
        page.events["Image_frame"..i]()
        local guide=opened.UI_guide_panel
        assert(not guide.root.removed and guide:getUIByName("Label_ownNum").text==count)
        assert(lobby.close() and guide.root.removed and not detail.root.removed)
    end
    before=#requests
    page.events.Button_auto()
    assert(#requests==before)
    failure="insufficient_copper"
    page.events.Button_progress()
    assert(not detail.root.removed and notices[#notices]:find("bạc",1,true))
    assert(notices.title=="Tiến cấp")
    failure=nil
    page.events.Button_progress()
    local req=requests[#requests-2]
    assert(req[1]=="beginEvolveHero" and req[2][1]==first and req[2][2]==701 and req[2][3]=="42" and req[2][4]==quote.configRevision)
    assert(detail.root.removed and requests[#requests-1][1]=="beginFormationRead")
end
do
    -- Synthetic ordinary steps. A preview is not a debit. Each step needs
    -- its own receipt, and cancelling or replaying callbacks must be harmless.
    local oldRow,oldRequest,oldQuote=data.row,host.request,payload.evolutionQuote
    data.row=function(db,kind,id)
        if db=="hero_progress" and (id==701 or id==702) then
            local row=oldRow(db,kind,701)
            row.progress_hero_cost,row.progress_new_item_id="",""
            return row
        end
        local row=oldRow(db,kind,id)
        if db=="hero" and id==795 then row.progress_id="701|702" end
        return row
    end
    for _,outcome in ipairs({"ok","stale_profile","timeout"}) do
        local plan={ruleIds={701,702},copper=20,items={{templateId=10010,count=4}}}
        payload.evolutionQuote={revision="42",configRevision=string.rep("e",64),ruleId=701,templateId=795,
            newTemplateId=795,step=1,copper=10,requiredLevel=5,eligible=true,automatic=plan,
            materials={{slot=1,templateId=10010,table="item_normal",held="4",required=2}}}
        opened.UI_heroFormation_hero3.events.Panel_touch()
        local detail=opened.UI_heroDetail_main
        press(detail:getUIByName("Button_jinJie"))
        local page=opened.UI_heroDetail_progress
        local sent={}
        host.request=function(method,args,sig,done,failed)
            if method~="beginEvolveHero" then return oldRequest(method,args,sig,done,failed) end
            sent[#sent+1]={args=args,done=done,failed=failed}
        end
        plan.copper=19
        page.events.Button_auto()
        assert(notices[#notices]:find("chưa khớp",1,true) and #sent==0)
        plan.copper=20
        page.events.Button_auto()
        local modal=opened.UI_current_buy
        assert(modal:getUIByName("Label_content1").text:find("20 bạc",1,true))
        assert(modal:getUIByName("Label_content2").text:find("×4",1,true))
        page.events.Button_progress()
        detail.events.Button_back()
        modal.events.Button_confirm()
        assert(modal.root.removed and not detail.root.removed and #sent==0)
        page.events.Button_auto()
        local accept=opened.UI_current_buy.events.Button_confirm
        local loading=host.loading
        host.loading={busy=function() return true end}
        accept()
        assert(#sent==0 and not opened.UI_current_buy.root.removed and notices[#notices]:find("Đang xử lý",1,true))
        host.loading=loading
        accept();accept();page.events.Button_auto();detail.events.Button_back()
        assert(not detail.root.removed and #sent==1 and sent[1].args[2]==701 and sent[1].args[3]=="42")
        sent[1].done("ok");sent[1].done("ok")
        assert(#sent==2 and sent[2].args[1]==first and sent[2].args[2]==702 and sent[2].args[3]=="43")
        if outcome=="timeout" then sent[2].failed() else sent[2].done(outcome) end
        assert(#sent==2 and detail.root.removed)
        assert(notices[#notices]:find(outcome=="ok" and "2 bậc" or "1/2",1,true))
        host.request=oldRequest
    end
    data.row,payload.evolutionQuote=oldRow,oldQuote
end
do
    opened.UI_heroFormation_hero3.events.Panel_touch()
    local parent=opened.UI_heroDetail_main
    press(parent:getUIByName("Button_levelUp"))
    opened.UI_heroDetail_levelUpBg.events.Image_exp2()
    local guide=opened.UI_guide_panel
    local firstRow=guide:getUIByName("ListView_show").children[1]
    local before=#requests
    press(firstRow)
    assert(#requests==before+1 and requests[#requests][1]=="beginBagRead")
    assert(guide.root.removed and parent.root.removed and not opened.UI_Bag_ItemPanel.root.removed)
end
assert(lobby.close())

-- Original HUD row, activity tab, eligibility and receipt-driven refresh.
local function activeTop()
    local visible={}
    for _,button in ipairs(menu.root.children) do
        if not button.removed then visible[#visible+1]=button end
    end
    return visible
end
local activityButton=activeTop()[1]
assert(#activeTop()==1 and activityButton.position.x==1085 and activityButton.position.y==500)
local tier={id=1,level=1,canClaim=true,claimed=false,supported=true,reward={{type=2,templateId=0,amount=2}}}
local future={id=2,level=90,canClaim=false,claimed=false,supported=true,reward={{type=1,templateId=0,amount=1}}}
payload.growthRewards={revision="55",configRevision=string.rep("c",64),entries={future,tier},allClaimed=false}
failure="growth_unverified"
press(activityButton)
assert(opened.UI_activity_commonMenu and not opened.UI_activity_levelGiftCell and notices[#notices]:find("cấu hình",1,true))
assert(opened.UI_activity_levelGift and not opened.UI_activity_activityCell:getUIByName("Image_red").visible)
assert(#opened.UI_activity_levelGift:getUIByName("ListView_reward").children==0)
local missingPanel=opened.UI_activity_commonMenu
opened.UI_activity_activityCell.events.Button_activity()
assert(missingPanel.root.removed and requests[#requests][1]=="beginGrowthRead")
assert(not opened.UI_activity_levelGiftCell)
opened.UI_activity_commonMenu.events.Button_exit()
assert(opened.UI_activity_commonMenu.root.removed)
do
    local prior=profile.level
    local before=activeTop()[1]
    profile.level=99
    options.refresh()
    local visible=activeTop()
    assert(before.removed and #visible==2 and visible[2].path:find("late.png",1,true))
    options.refresh()
    assert(#activeTop()==2 and visible[1]==activeTop()[1])
    profile.level=prior
    options.refresh()
    assert(#activeTop()==1 and visible[2].removed)
    local count=#requests
    press(activityButton)
    assert(activityButton.removed and #requests==count)
    activityButton=activeTop()[1]
end
failure=nil
press(activityButton)
local gifts=opened.UI_activity_levelGift:getUIByName("ListView_reward").children
assert(#gifts==2 and opened.UI_activity_activityCell:getUIByName("Image_red").visible)
assert(not opened.UI_activity_levelGiftCell:getUIByName("Button_get").touch)
assert(opened.UI_activity_levelGiftCell:getUIByName("Button_get").shaderMode==1)
local noRequest=#requests
opened.UI_activity_levelGiftCell.events.Button_get()
assert(#requests==noRequest)
local frameGift={id=3,level=3,canClaim=true,claimed=false,supported=true,reward={{type=35,templateId=9,amount=1}}}
payload.growthRewards.entries={frameGift}
opened.UI_activity_activityCell.events.Button_activity()
local frameCell=opened.UI_activity_levelGiftCell
assert(frameCell:getUIByName("Button_get").touch and #frameCell.root.children==2)
local image=frameCell.root.children[2].children[1]
assert(image.portrait=="jsonUI/publicSource/avatar_box/test_frame.png" and image.visible)
assert(image.position.x==frameCell.root.children[2].size.width/2)
payload.growthRewards.entries={tier}
opened.UI_activity_activityCell.events.Button_activity()
local gift=opened.UI_activity_levelGiftCell
assert(gift:getUIByName("Button_get").touch and #gift.root.children==2)
assert(gift.root.children[2].children[2].portrait=="gameImage/priceIcon/goldicon.png")
local before=refreshes
failure="bag_full"
gift.events.Button_get()
assert(refreshes==before and not tier.claimed and notices[#notices]:find("đủ chỗ",1,true))
failure=nil
payload.growthRewards.entries={{id=1,level=1,canClaim=false,claimed=true,supported=true,reward=tier.reward},future}
gift.events.Button_get()
local claim=requests[#requests-1]
assert(claim[1]=="beginGrowthClaim" and claim[2][1]==1 and claim[2][2]=="55" and claim[2][3]==payload.growthRewards.configRevision)
assert(refreshes==before+1 and requests[#requests][1]=="beginGrowthRead")
assert(not opened.UI_activity_levelGiftCell:getUIByName("Button_get").visible)
assert(not opened.UI_activity_activityCell:getUIByName("Image_red").visible)
opened.UI_activity_commonMenu.events.Button_exit()
assert(opened.UI_activity_commonMenu.root.removed)

-- Synthetic campaign state, compared to original controller callbacks and layouts.
do
    local oldRow,oldIds,previousArmature,oldLang=data.row,data.ids,CCArmature.create,lang
    lang=function(key) return ({shen_61="Finish %s",shen_60="Level %d",shen_49="Sweep %d"})[key] or oldLang(key) end
    local order="1001|1002|2001"
    local gates={[21]=32,[27]=22,[126]=105,[130]=120,[136]=130,[154]=145,[200]=1}
    local expected={ [1000]=101,[1001]=102,[1002]=103,[2001]=104 }
    CCMoveBy=CCScaleTo
    data.ids=function(db,kind)
        if kind=="copy" then return {1000,1001,1002} end
        assert(kind=="copy_elite")
        return {2001}
    end
    local bad=false
    local ticket
    data.row=function(db,kind,id)
        if kind=="function_node" then return {require_lv=gates[id],require_strongh_id=id==62 and "100206" or ""} end
        if kind=="current_config" then return {current_version_copy=order,copy_fresher_reward="4|10010|1",sweep_item=ticket} end
        if kind=="item_normal" and id==10010 then return {name="Chapter box",quality="3",small_pic="item/chest"} end
        if kind=="item_normal" and id==10011 then return {name="Second",quality="4",small_pic="item/second"} end
        if kind=="strongh" then return {at_copy_id=bad and 0 or id==104 and 2001 or id+899,default_limit="3",
            star_number="3",stamina_cost_win="5",stamina_cost_lose="2",level_require="1",normal_player_reward="21"} end
        assert(kind=="copy" or kind=="copy_elite")
        return {copy_type=id==2001 and 2 or 1,chapter="Chapter "..id,name="Name "..id,icon="building_hulaoguan",
            is_show=id==1000 and "0" or "1",image_name_word="1001",icon_offset="4|8",
            strongh_number=1,strongh_1=expected[id],level_require="1",next_copy=id==1001 and 1002 or nil,
            score_require="1|2|3",open_function_name="jingjichang",pre_copy=id==1002 and "1001" or "",
            open_copy_id=id==1001 and "1002" or "",require_copy_id=id==1002 and "1001" or ""}
    end
    CCArmature.create=function(_,key)
        local obj=widget()
        function obj:getAnimation() return {play=function(_,name) assert(name==key) end} end
        return obj
    end
    local m=require("scripts/campaign")
    local projection=m.project()
    assert(projection.sweepItemId==nil)
    ticket="10010"
    assert(m.project().sweepItemId==10010)
    ticket="0"
    assert(not pcall(m.project))
    ticket=nil
    assert(#projection.chapters==4 and projection.chapters[2].opens[1]==1002)
    local projected=projection.chapters[3]
    assert(projected.scores[3]==3 and projected.stages[1].maxStars==3 and projected.stages[1].winCost==5)
    assert(projected.stages[1].normalPlayerReward==21)
    assert(projected.stages[1].entryCost==2 and projected.stages[1].requiredLevel==1)
    assert(projection.chapters[3].requires[1]==1001 and projection.chapters[4].stages[1].limit==3)
    bad=true
    assert(not pcall(m.project))
    bad=false
    local view={status="ok",revision="100",level=100,completed=3,configRevision=string.rep("c",64),
        chapters={{id=1000,kind=1,open=true},{id=1001,kind=1,open=true},
            {id=1002,kind=1,open=false},{id=2001,kind=2,open=true}},
        milestone={index=1,chapters=4,current=1,total=2,itemId=10010,icon=1}}
    local current
    local synced,formations=0,0
    local function enter(v)
        payload.campaignProgress=v
        m.open(host,layout,function(name) current=layout(name); return current end,
            function() current.root:removeFromParentAndCleanup(true) end,
            function(p) return p==current and not p.root.removed end,profile,notify,
            function() notices[#notices+1]="unsupported" end,
            function() synced=synced+1; return true end,nil,function(parent,active,done)
                formations=formations+1
                if parent then assert(active()); done(false) end
            end)
        return current
    end
    local n=#requests
    local oldLog=host.log
    local diagnostic
    host.log=function(text) diagnostic=text end
    local p=enter(view)
    assert(p:getUIByName("Image_boxBg").visible and p:getUIByName("Label_jindu").text=="1/2")
    assert(p:getUIByName("ProgressBar_jindu").percent==50 and p:getUIByName("Button_pillCopy").visible)
    assert(not p:getUIByName("Button_statueCopy").visible)
    local page=assert(opened.UI_cuplicate_chooseBg,diagnostic)
    local cells=page:getUIByName("ListView_cell")
    assert(#cells.children==2 and #page:getUIByName("ListView_bg").children==2,diagnostic)
    assert(cells.children[1].children[1].position.x==170 and cells.children[2].children[1].position.y==397)
    assert(opened.UI_cuplicate_chooseItem:getUIByName("Image_condition").visible)
    local locked=opened.UI_cuplicate_chooseItem:getUIByName("Panel_building").children[1]
    local noticeCount=#notices
    press(locked)
    assert(not opened.UI_cuplicate_main and #notices==noticeCount)
    cells.scroll()
    press(p:getUIByName("Button_elite"))
    assert(page.root.removed and not p:getUIByName("Image_boxBg").visible and not p.root.removed)
    press(p:getUIByName("Button_normal"))
    assert(p:getUIByName("Image_boxBg").visible)
    p.events.Image_boxBg()
    assert(notices[#notices]=="unsupported")
    view.chapters[2].stages={{id=100206,open=true}}
    view.chapters[2].passed=0
    p.events.Image_boxBg()
    assert(notices[#notices]:find("vượt ải",1,true) and not opened.UI_cuplicate_fresherReward)
    view.chapters[2].passed=1
    p.events.Image_boxBg()
    local reward=assert(opened.UI_cuplicate_fresherReward,diagnostic)
    assert(reward:getUIByName("Label_itemName").text=="Chapter box" and reward:getUIByName("Label_jindu").text=="1/2",diagnostic)
    assert(reward:getUIByName("Panel_intro2").visible and not reward:getUIByName("Label_intro1").visible)
    press(reward:getUIByName("Button_item"))
    assert(notices[#notices]=="unsupported" and #requests==n+1)
    press(reward.root)
    assert(reward.root.removed and not p.root.removed)
    view.completed,view.milestone.current=4,2
    p.events.Image_boxBg()
    reward=opened.UI_cuplicate_fresherReward
    assert(reward:getUIByName("Label_intro1").visible and not reward:getUIByName("Panel_intro2").visible)
    press(reward:getUIByName("Button_item"))
    assert(#requests==n+1 and p.dismissReward() and not p.dismissReward())
    p.events.Button_back()
    assert(p.root.removed and #requests==n+1)
    view.level=1
    view.completed=3
    view.milestone.current=2
    p=enter(view)
    assert(not p:getUIByName("Image_boxBg").visible and not p:getUIByName("Button_pillCopy").visible)
    press(p:getUIByName("Button_elite"))
    assert(notices[#notices]:find("32",1,true) and not p:getUIByName("Button_normal").touch)
    p=enter({status="progress_unavailable"})
    assert(not p:getUIByName("Image_boxBg").visible and p:getUIByName("Label_jindu").text==nil)
    assert(#requests==n+3)
    view.chapters[2].passed=0
    p=enter(view)
    assert(opened.UI_cuplicate_chooseItem:getUIByName("Label_condition").text=="Finish Name 1001",diagnostic)
    view.chapters[3].open=true
    view.chapters[2].passed=1
    p=enter(view)
    assert(opened.UI_cuplicate_chooseItem:getUIByName("Label_chapter").text=="Chapter 1002",diagnostic)
    local c=view.chapters[3]
    c.stages,c.passed,c.stars,c.scores={{id=103,open=true}},1,2,{1,2,3}
    local function checkChapter(text,complete)
        diagnostic=nil
        p=enter(view)
        local cell=opened.UI_cuplicate_chooseItem
        assert(cell:getUIByName("Image_starBg").visible==(text~=nil),diagnostic)
        assert(cell:getUIByName("Label_star").text==text,diagnostic)
        assert(cell:getUIByName("Image_complete").visible==complete,diagnostic)
        return cell
    end
    checkChapter("2/3",false)
    c.stars=3
    checkChapter("3/3",true)
    c.scores={1,2,4}
    checkChapter(nil,false)
    c.stars,c.scores=nil,{1,2,3}
    checkChapter(nil,false)
    c.stars,c.passed=0,0
    local activeCell=checkChapter("0/3",false)
    assert(activeCell:getUIByName("Image_functionName").portrait=="gameImage/functionName/jingjichang.png")
    assert(activeCell:getUIByName("Image_nameBg").children[1].y==210,diagnostic)
    do
        local read,keys,dir,scale,images=data.row,data.ids,CCDirector,CCScaleBy,ImageView
        local sound=host.playEffect
        host.playEffect=function(id) assert(id==58 or id==77) end
        local fault,quickStage
        CCDirector={sharedDirector=function() return {getVisibleSize=function() return CCSizeMake(1136,640) end} end}
        CCScaleBy={create=function() return {reverse=function() return function() end end} end}
        ImageView={create=function()
            local img=widget()
            function img:getContentSize()
                if self.portrait and self.portrait:find("copyBg") then return CCSizeMake(950,820) end
                return CCSizeMake(200,250)
            end
            return img
        end}
        data.ids=function(db,k) if k=="stronghPos" then return {103} end return keys(db,k) end
        data.row=function(db,k,id)
            if k=="copyBg" then return {id=id,bg="20"} end
            if k=="background" then
                return {id=id,pic=fault=="path" and "../bad" or "tile"..id,
                    bg_effect_1=id==20 and "9,60|0,300|0" or "",
                    next_background_id=id==20 and "21" or fault=="cycle" and "20" or ""}
            end
            if k=="backgroundeffect" then return {id=id,name="cloud"} end
            if k=="get_star" then return {id=id,des="Criterion "..id} end
            if k=="picture_offset" then return {id=id,pic_id="icon/hero/test",pic_flip="2",
                pic_offset="4,8",centre_offset="50|125",scale="0.5,0.75"} end
            if k=="stronghPos" then return {id=id,pos=fault=="pos" and "bad" or "1260,230"} end
            local r=read(db,k,id)
            r.id=id
            if k=="copy" then r.effect="mist,22,44" end
            if k=="strongh" then
                r.icon_id="77"; r.half_length="77"; r.name="Point "..id; r.strongh_location="88|120"
                if quickStage and id==102 then r.default_limit="99" end
                r.show_loops=id==104 and "10010,99999" or "10010,10011,10010"
                if id==104 then
                    r.get_star="8,9,10"
                    r.star_reward1="4|10010|2,4|10011|5"
                    r.star_reward2="4|10011|3"
                    r.star_reward3="4|10010|4"
                end
                r.level_require=id==103 and "110" or "1"; r.combat="999"
                if fault=="owner" then r.at_copy_id="999" end
            end
            return r
        end
        local older=view.chapters[2]
        local saved=older.stages
        cjson.null={}
        c.stages[1].stars,c.stages[1].maxStars=cjson.null,cjson.null
        local map=require("scripts/campaign_map")
        older.stages={{id=102,open=true,stars=cjson.null,maxStars=cjson.null}}
        assert(map.read(older).points[102].stars==nil)
        older.stages[1].stars="2"
        assert(not pcall(map.read,older))
        older.stages[1].stars=4
        assert(not pcall(map.read,older))
        older.stages[1].stars=2
        older.stages[1].id=103
        assert(not pcall(map.read,older))
        older.stages[1].id=102
        older.stages[1].maxStars=1
        assert(not pcall(map.read,older))
        older.stages={{id=102,open=true,stars=2,maxStars=3,limit=3,remaining=2,
            quote={winCost=5,entryCost=2,winRemainder=3,affordable=true,requiredLevel=1,sweepLabel=2,playerExp="21"}}}
        local start=#requests
        local building=activeCell:getUIByName("Panel_building").children[1]
        local function tap() diagnostic=nil; press(building) end
        for _,why in ipairs({"path","cycle","pos","owner"}) do
            fault=why
            tap()
            assert(diagnostic and not opened.UI_cuplicate_main,why)
        end
        fault=nil
        local before=CCFileUtils
        CCFileUtils={sharedFileUtils=function() return {fullPathForFilename=function(_,s)
            if s:find("icon/hero/test",1,true) then return s end
            return "/"..s
        end} end}
        tap()
        assert(diagnostic and diagnostic:find("icon/hero/test") and not opened.UI_cuplicate_main,diagnostic)
        CCFileUtils=before
        tap()
        local detail=assert(opened.UI_cuplicate_main,diagnostic)
        assert(detail.events,diagnostic)
        local bg=detail:getUIByName("Panel_bg").children
        assert(bg[1].children[2].position.x==950 and bg[1].children[1].children[1].y==-384)
        assert(bg[1].children[1].children[2].position.y==300 and bg[2].y==-320)
        assert(bg[2].children[1].position.y==44 and bg[3].y==-320)
        assert(bg[3].children[1].position.y==282 and bg[3].children[1].position.x==1260)
        local scroll=detail:getUIByName("ScrollView_4")
        assert(scroll.inner.width==1900 and scroll.inner.height==820 and scroll.jump.x>70)
        assert(detail:getUIByName("Button_last").visible and not detail:getUIByName("Button_next").visible)
        local point=opened.UI_cuplicate_judian
        local head=point:getUIByName("Panel_army").children[1]
        assert(head.anchor.x==0.25 and head.anchor.y==0.5 and head.sx==0.5 and head.sy==0.75 and head.flip)
        assert(head.rect[1]==4 and head.rect[3]==196 and head.rect[4]==242)
        assert(tonumber(point:getUIByName("Label_combat_num").text)==999 and not point:getUIByName("Image_star1").visible)
        assert(detail:getUIByName("Label_starTotal").text=="/3")
        press(head)
        assert(notices[#notices]:find("110"))
        detail.events.Button_formation()
        assert(formations==1)
        fault="cycle"
        detail.events.Button_last()
        assert(not detail.root.removed and diagnostic:find("Cycle"))
        fault=nil
        detail.events.Button_last()
        local previous=opened.UI_cuplicate_main
        assert(previous~=detail and detail.root.removed and previous.events,diagnostic)
        assert(previous:getUIByName("Panel_bg").children[3].children[1].position.x==88)
        local passed=opened.UI_cuplicate_judian
        assert(passed:getUIByName("Image_star2").visible and not passed:getUIByName("Image_star3").visible)
        older.stages[1].quote.winRemainder=4
        press(passed:getUIByName("Panel_army").children[1])
        assert(diagnostic:find("Entry cost mismatch") and not opened.UI_cuplicate_InfoPanel)
        older.stages[1].quote.winRemainder=3
        press(passed:getUIByName("Panel_army").children[1])
        local info=assert(opened.UI_cuplicate_InfoPanel,diagnostic)
        local page=assert(opened.UI_cuplicate_InfoPanel_common,diagnostic)
        assert(info:getUIByName("Label_title").text=="Point 102" and info:getUIByName("Image_star2").visible,diagnostic)
        local portrait=info:getUIByName("Image_head")
        assert(portrait.sx==0.5 and portrait.anchor.y==125/portrait:getContentSize().height)
        assert(page:getUIByName("Label_lessNum").text=="2/3" and page:getUIByName("Label_executionNum").text=="5")
        assert(page:getUIByName("Label_gainExpNum").text=="21")
        do
            local currentStage=older.stages[1]
            local original=currentStage.quote
            local clock={serverTime=57599,attemptsValidUntil=57600,revision="100",level=1,
                configRevision=view.configRevision,chapters={older}}
            local timer,reply,live,reads=nil,nil,true,0
            local root={runAction=function(_,fn) timer=fn end}
            local source={request=function(method,args,signature,done)
                assert(method=="beginCampaignRead")
                reads=reads+1
                reply=done
            end,bridge=function() return payload.campaignProgress end}
            local warning
            m.watchAttempts(source,root,clock,function() return live end,previous.refreshAttempts,
                function(text) warning=text end)
            local first=timer
            first()
            assert(reads==1 and page:getUIByName("Label_lessNum").text=="—" and not page:getUIByName("Button_sweep").visible)
            local fresh={id=102,open=true,stars=2,limit=3,remaining=3,quote={winCost=5,sweepLabel=3,playerExp="21"}}
            payload.campaignProgress={status="ok",serverTime=57600,attemptsValidUntil=144000,revision="100",
                level=1,configRevision=view.configRevision,chapters={{id=older.id,open=older.open,passed=older.passed,stages={fresh}}}}
            reply("ok")
            assert(not warning and timer~=first and page:getUIByName("Label_lessNum").text=="3/3",warning)
            assert(page:getUIByName("Button_sweep").text=="Sweep 3")
            first()
            assert(reads==1)
            timer()
            payload.campaignProgress.revision="101"
            payload.campaignProgress.serverTime=144000
            payload.campaignProgress.attemptsValidUntil=230400
            reply("ok")
            assert(warning and page:getUIByName("Label_lessNum").text=="—" and currentStage.quote==nil)
            live=false
            timer()
            assert(reads==2)
            currentStage.remaining,currentStage.quote=2,original
            previous.refreshAttempts()
            payload.campaignProgress=view
        end
        assert(page:getUIByName("Button_sweep").text=="Sweep 2" and not page:getUIByName("Button_sweep2").visible)
        local possible=page:getUIByName("ListView_drop").children
        assert(#possible==3,diagnostic)
        assert(possible[1].size.width==90 and possible[1].children[1].children[1].portrait=="gameImage/frame/frame_3.png")
        assert(possible[2].children[1].children[2].portrait=="gameImage/icon/item/second.png")
        assert(possible[3].children[1].children[2].portrait=="gameImage/icon/item/chest.png")
        press(possible[2].children[1])
        assert(notices[#notices]:find("Second",1,true))
        previous.events.Button_next()
        assert(not previous.root.removed)
        do
            local saved,reply,failed=host.request
            local calls=0
            host.request=function(method,args,sig,done,fail)
                assert(method=="beginCampaignDeployment" and args[1]==102 and sig=="(I)Z")
                calls=calls+1
                reply,failed=done,fail
            end
            page.events.Button_fight()
            page.events.Button_fight()
            assert(calls==1)
            reply("battle_grid_unverified")
            assert(notices[#notices]:find("lưới",1,true))
            local late=reply
            page.events.Button_fight()
            late("ok")
            assert(calls==2 and notices[#notices]:find("lưới",1,true))
            failed()
            assert(notices[#notices]:find("kết nối",1,true))
            payload.campaignDeployment={stageId=103,deploymentRevision=string.rep("a",64),heroes={{}}}
            page.events.Button_fight()
            reply("ok")
            assert(notices[#notices]:find("chưa hợp lệ",1,true))
            payload.campaignDeployment.stageId=102
            page.events.Button_fight()
            reply("ok")
            assert(notices[#notices]:find("Chưa đủ dữ liệu",1,true))
            payload.campaignDeployment=nil
            host.request=saved
        end
        page.events.Button_sweep()
        assert(notices[#notices]=="unsupported")
        local q=older.stages[1].quote
        for key,label in pairs({level_locked="cấp 18",three_stars_required="3 sao",
            insufficient_execution="thể lực",ticket_unverified="xác minh",ticket_missing="Không đủ vé",
            drops_unverified="phần thưởng",unlock_unverified="điều kiện",unknown="unsupported"}) do
            q.sweep={status=key,requiredLevel=18}
            page.events.Button_sweep()
            assert(notices[#notices]:find(label,1,true),key)
        end
        q.sweep=nil
        page.events.Button_sweep1()
        assert(formations==2)
        press(info:getUIByName("Image_mask_bg"))
        assert(info.root.removed)
        local count=#notices
        press(possible[1].children[1])
        page.events.Button_sweep()
        page.events.Button_sweep2()
        page.events.Button_sweep1()
        press(head); detail.events.Button_back(); detail.events.Button_formation()
        assert(#notices==count and formations==2 and not previous.root.removed)
        for _,invalid in ipairs({cjson.null,21,"021","22","21.0"}) do
            older.stages[1].quote.playerExp=invalid
            press(passed:getUIByName("Panel_army").children[1])
            assert(opened.UI_cuplicate_InfoPanel_common:getUIByName("Label_gainExpNum").text=="—")
            opened.UI_cuplicate_InfoPanel.back()
        end
        older.stages[1].quote.playerExp="21"
        previous.events.Button_next()
        assert(previous.root.removed and opened.UI_cuplicate_main~=previous,diagnostic)
        quickStage=true
        older.stages[1].limit=99
        older.stages[1].quote=cjson.null
        opened.UI_cuplicate_main.events.Button_last()
        local quickHead=opened.UI_cuplicate_judian:getUIByName("Panel_army").children[1]
        press(quickHead)
        local quickPage=opened.UI_cuplicate_InfoPanel_common
        assert(quickPage:getUIByName("Button_sweep2").visible and quickPage:getUIByName("Button_sweep").text=="Càn quét")
        quickPage.events.Button_sweep2()
        assert(notices[#notices]=="unsupported")
        opened.UI_cuplicate_InfoPanel.back()
        older.stages[1].quote=q
        q.quickSweep={status="level_locked",requiredLevel=100}
        q.sweep={status="three_stars_required"}
        press(quickHead)
        quickPage=opened.UI_cuplicate_InfoPanel_common
        quickPage.events.Button_sweep2()
        assert(notices[#notices]:find("cấp 100",1,true))
        quickPage.events.Button_sweep()
        assert(notices[#notices]:find("3 sao",1,true))
        opened.UI_cuplicate_InfoPanel.back()
        quickStage=nil
        older.stages[1].limit=3
        opened.UI_cuplicate_main.events.Button_next()
        opened.UI_cuplicate_main.events.Button_back()
        assert(opened.UI_cuplicate_main.root.removed and not p.root.removed and #requests==start)
        local elite=view.chapters[4]
        local previousLevel=view.level
        view.level=32
        elite.passed=1
        elite.stages={{id=104,open=true,remaining=0,limit=3,stars=2,eliteBits=5,quote={winCost=5,affordable=false,playerExp="672"}}}
        press(p:getUIByName("Button_elite"))
        press(opened.UI_cuplicate_chooseItem:getUIByName("Panel_building").children[1])
        local eliteRoad=opened.UI_cuplicate_main
        assert(not eliteRoad.root.removed,diagnostic)
        press(opened.UI_cuplicate_judian:getUIByName("Panel_army").children[1])
        local eliteInfo=assert(opened.UI_cuplicate_InfoPanel_elite,diagnostic)
        assert(eliteInfo:getUIByName("Label_gainExpNum").text=="—")
        assert(#eliteInfo:getUIByName("ListView_drop").children==0 and diagnostic:find("Campaign display items"))
        assert(eliteInfo:getUIByName("Image_24").portrait=="cuplicate_bg_reward.png")
        assert(eliteInfo:getUIByName("Button_buyNum").visible and not eliteInfo:getUIByName("Button_sweep").visible)
        local criteria=eliteInfo:getUIByName("ListView_reward").children
        assert(#criteria==3,diagnostic)
        for index,item in ipairs(criteria) do
            local mark=index==2 and "undone" or "reach"
            assert(item.widgets.Image_biaoqian.portrait=="jsonUI/publicSource/word/public_word_cuplicate_icon_"..mark..".png")
            assert(item.widgets.Label_condition.text=="Criterion "..(index+7))
            assert(item.widgets.Panel_icon_reward1.children[1].children[3].text==tostring(index+1))
        end
        eliteInfo.events.Button_fight()
        assert(notices[#notices]:find("thể lực",1,true))
        assert(p.dismissChapter() and opened.UI_cuplicate_InfoPanel.root.removed and not eliteRoad.root.removed)
        elite.stages[1].eliteBits=7
        press(opened.UI_cuplicate_judian:getUIByName("Panel_army").children[1])
        assert(#opened.UI_cuplicate_InfoPanel_elite:getUIByName("ListView_reward").children==0)
        assert(diagnostic:find("Elite score mismatch") and p.dismissChapter())
        elite.stages[1].eliteBits=cjson.null
        press(opened.UI_cuplicate_judian:getUIByName("Panel_army").children[1])
        local unknown=opened.UI_cuplicate_InfoPanel_elite:getUIByName("ListView_reward").children
        assert(#unknown==3 and unknown[1].widgets.Image_biaoqian.visible==false and p.dismissChapter())
        elite.stages[1].eliteBits=8
        press(opened.UI_cuplicate_judian:getUIByName("Panel_army").children[1])
        assert(diagnostic:find("Invalid star flags") and p.dismissChapter())
        assert(p.dismissChapter() and eliteRoad.root.removed and not p.dismissChapter() and #requests==start)
        elite.passed,elite.stages,view.level=nil,nil,previousLevel
        older.stages=saved
        host.playEffect=sound
        c.stages[1].stars,c.stages[1].maxStars,cjson.null=nil,nil,nil
        data.row,data.ids,CCDirector,CCScaleBy,ImageView=read,keys,dir,scale,images
    end
    c.stars,c.passed=3,1
    order="1001|2001"
    diagnostic=nil
    p=enter(view)
    assert(diagnostic and diagnostic:find("Missing chapter priority",1,true),diagnostic)
    order="1001|1002|2001"
    view.completed,view.milestone.current=4,2
    view.milestone.claimRevision=string.rep("d",64)
    p=enter(view)
    p.events.Image_boxBg()
    local claimButton=opened.UI_cuplicate_fresherReward:getUIByName("Button_item")
    failure="bag_full"
    press(claimButton)
    failure=nil
    assert(synced==0 and notices[#notices]:find("đã đầy",1,true))
    local prior,callback=host.request
    host.request=function(method,args,signature,done)
        assert(not callback and method=="beginCampaignClaim" and args[1]==4)
        assert(args[2]=="100" and args[3]==view.milestone.claimRevision and #args==3)
        assert(signature=="(ILjava/lang/String;Ljava/lang/String;)Z")
        callback=done
    end
    press(claimButton)
    press(claimButton)
    assert(callback and synced==0)
    host.request=prior
    payload.campaignProgress={status="ok",level=1,revision="101",configRevision=view.configRevision,
        completed=4,chapters=view.chapters}
    callback("ok")
    assert(synced==1 and current~=p and requests[#requests][1]=="beginCampaignRead")
    assert(not current:getUIByName("Image_boxBg").visible)
    press(claimButton)
    assert(synced==1)
    lang=oldLang
    data.row,data.ids,CCArmature.create,host.log=oldRow,oldIds,previousArmature,oldLog
end

-- In-memory Dev projection. No device, player records or real output files.
local project=require("scripts/feature_catalog_export")
local token=string.rep("a",32)
local marker, campaignMarker, encoded, written, renamed, skillMarker, opponentMarker
local originalOpen, originalRename=io.open,os.rename
io.open=function(path,mode)
    if path=="fixture/campaign_opponents.request" and opponentMarker then
        return {read=function(_,n) return opponentMarker:sub(1,n) end,close=function() end}
    end
    if path=="fixture/battle_skills.request" and skillMarker then
        return {read=function(_,n) return skillMarker:sub(1,n) end,close=function() end}
    end
    if path=="fixture/campaign_catalog.request" and campaignMarker then
        return {read=function() return campaignMarker end,close=function() end}
    end
    if path=="fixture/gameplay_catalog.request" and marker then
        return {read=function() return marker end,close=function() end}
    end
    if mode=="wb" then
        assert(path=="fixture/gameplay-catalog-"..token..".json.tmp")
        return {write=function(_,bytes) written=bytes; return true end,close=function() return true end}
    end
end
os.rename=function(path,target) assert(path==target..".tmp"); renamed=target; return true end
cjson.encode=function(o) encoded=o; return "encoded" end
project(nil,"fixture/")
marker="../invalid"
project(nil,"fixture/")
assert(not written)
data.ids=function(_,kind,condition)
    if kind=="item_normal" and condition=='type = "10"' then return {10201,10202,10203,10204} end
    if kind=="vip" and not condition then return {1000} end
    if kind=="hero" then return {500,501} end
    if kind=="activity_grow_up" then local ids={}; for i=1,24 do ids[i]=i end; return ids end
    if kind=="vip" then assert(condition=='vip_level = "0"'); return {1000} end
    if kind=="item_normal" then assert(condition=="type = '12'") end
    local ids={}
    for i=1,({item_soul=160,item_fragment=52,item_normal=50,item_arm=2})[kind] do ids[i]=i end
    return ids
end
data.row=function(_,kind,id)
    if kind=="hero_interface" then return {tri_attr_base="2,3,6",combat_multi="1|2,4|0.5"} end
    if kind=="herogift" then assert(id==1001); return {attri_ids="1|2,1|3"} end
    if kind=="hero_union" then
        if id==21 then return {type="2",use_ids="113001|113002",attributes="1|2,1|3"} end
        if id==22 then return {type="1",use_ids="500,501",attributes="4|5"} end
        if id==23 then return {type="4",condition_ids="501|502",condition_num="1",group_user_id="500",attributes="11|500"} end
        error("unknown union")
    end
    if kind=="hero_progress" then
        if id==702 then error("unsupported row") end
        return {progress_item_cost="10010|2",progress_new_item_id="",progress_hero_cost="500|1",progress_copper_cost="10",
            progress_new_hero_id="",require_hero_lv="1",require_red_upgrade_level="",require_gold_rank="",require_awake_rank=""}
    end
    if kind=="activity" then assert(id==2); return {function_node_id="4"} end
    if kind=="avatar_box" then return {avatar_box_class=id==11 and "1" or "3",private_field="excluded",
        recycle_item=id==9 and "2|0|4,4|50001|2" or "35|10|1"} end
    if kind=="item_direct" then return {choose=id==20001 and "4|50001|5,5|500|1" or "4|bad|2",
        level="2",select_max_num="3",daily_limit="2",delay_day="1",time="30",private_field="excluded"} end
    if kind=="activity_grow_up" then return {lv=tostring(id),open_lv="1",reward="1|0|8,35|9|1,35|10|1,35|11|1,4|20001|1",reward_after="5|500|1,4|50001|6,4|20002|1"} end
    if kind=="level_limit" then assert(id==1); return {hero_lv_factor="12500|1|30",item_enhance_lv_factor="15000|1|10",
        item_progress_lv_factor="5000|1|12",red_arm_progress_lv="0|1,35|2,45|5"} end
    if kind=="level_up_exp" and id==3 then return {exp_0="10",exp_1="12"} end
    if kind=="item_normal" and id>=10201 and id<=10204 then return {progress_exp="5"} end
    if kind=="equip_lv_up" then assert(id==1); return {en_lv_0="2|7",en_lv_1="3",en_lv_2="",unrelated="omitted"} end
    if kind=="bag" then return {base_bag_storage="6",buy_storage="2",buy_storage_limit="3",
        buy_storage_price="1|2,3|5"} end
    if kind=="vip" then assert(id==1000); return {increase_hero_storage="0",increase_arm_storage="2",
        open_refine_five="1",vip_level="0"} end
    if kind=="item_arm" then return {type="2",if_exp="0",if_not_equip=id==1 and "0" or nil,en_id="1",
        base_ids="1|8",grow_ids="1|2",strength_gift="3|1001",quality="4",if_progress="1",
        progress_exp_id="3",progress_add="4|3",advanced_gift="1|1001"} end
    return {composit_hero_id="500",prototype="501",progress_id=id==500 and "701" or "702",exp_id="1",frag_count="3",composit_id="113001",
        show_base_attr="1|4|5|9",base_attrs="1|100,4|15",grow_attrs="1|2.5",progress_attrs="1|4.25",
        hero_upgrade_base="1|1",gift_ids=id==500 and "1|1001" or "invalid",union_arm_id="1|21",union_hero_id="22|23",
        composite_after="10010",composite_number="4",exp_item="10010|10012|10014|10015",current_version_lv_limit="7",
        arrangement="1|3,1|6,10|9,11|2,12|5,13|8,200|1,200|4,200|7",max_hero="6",
        bag_inputLimit="5",activity_decollate_time="20260501000000",hero_lv_factor="10000|0|30",exp_1="20",hero_provide_exp="7",private_field="omitted"}
end
marker=token
project(nil,"fixture/")
assert(renamed and written=="encoded" and encoded.version=="1.4.4199" and #encoded.fragments==262)
assert(encoded.lineupObservation.arrangement=="1|3,1|6,10|9,11|2,12|5,13|8" and encoded.lineupObservation.max_hero=="6")
assert(not encoded.token and not encoded.fragments[1].private_field and encoded.fragments[1].prototypeId==501)
assert(encoded.levels.itemExp["10010"]==7 and encoded.levels.curves["1"][2]==20)
assert(encoded.levels.playerLevelLimit==7)
assert(encoded.levels.heroCurves["501"]==1 and not encoded.levels.payments)
assert(encoded.levels.factor[1]==12500 and encoded.levels.factor[2]==1)
assert(encoded.reinforcement.templateCurves["1"]==1 and encoded.reinforcement.factor[1]==15000)
assert(encoded.refinement.itemExp["10201"]==5 and encoded.refinement.curves["3"][1]==10)
assert(encoded.refinement.arms["1"].gifts["1"].additions[2][2]==3 and encoded.refinement.multiVip==0)
assert(not encoded.refinement.payments and not encoded.refinement.arms["1"].manualItemsOnly)
assert(encoded.reinforcement.curves["1"]["0"]==2 and encoded.reinforcement.curves["1"]["1"]==3)
assert(not encoded.reinforcement.outcomes and not encoded.reinforcement.curves["1"].unrelated)
assert(#encoded.evolution==1 and encoded.evolutionSkipped==1 and encoded.evolution[1].ruleId==701)
assert(encoded.attributeSkipped==1 and encoded.attributes.heroes["500"].gifts["1"].additions[2][2]==3)
assert(encoded.attributes.arms["1"].grow["1"]==2 and encoded.attributes.weights["4"]==0.5)
assert(encoded.attributes.arms["1"].strengthGifts["3"].additions[2][2]==3)
assert(table.concat(encoded.unionObservations.heroes["500"],",")=="21,22,23")
assert(encoded.unionObservations.unions["21"].additions[2][2]==3)
assert(encoded.unionObservations.unions["23"].conditionNum==1 and not encoded.attributes.unions)
assert(not pcall(require("scripts/hero_attributes").unions,{union_arm_id="9|21"},{}))
assert(not pcall(require("scripts/hero_attributes").unions,{union_hero_id="21"},{}))
assert(not encoded.attributes.heroes["500"].private_field and not encoded.attributes.heroes["501"])
assert(encoded.evolution[1].item.count==2 and encoded.evolution[1].hero.templateId==500)
assert(#encoded.growth.rows==24 and encoded.growth.rows[1].rewardAfter[1].prototypeId==501)
assert(#encoded.choiceCandidates==1 and encoded.choiceSkipped==1 and not encoded.directUse)
assert(#encoded.directObservations==2 and encoded.directObservations[1].gates.daily_limit==2)
assert(encoded.directObservations[2].gates.delay_day==1 and encoded.directObservations[2].gates.time==30)
assert(not encoded.directObservations[1].gates.private_field)
local choice=encoded.choiceCandidates[1]
assert(choice.templateId==20001 and choice.gates.select_max_num==3 and choice.bagInputLimit==5)
assert(choice.rewards[2].prototypeId==501 and not choice.private_field)
assert(encoded.growth.rows[1].rewardAfter[2].templateId==50001 and encoded.growth.rows[1].reward[1].amount==8)
local frames=encoded.growth.activityFrames
assert(#frames==2 and frames[1].id==9 and frames[1].frameClass==3 and not frames[1].private_field)
assert(frames[1].recycle[1].amount==4 and frames[1].recycle[2].templateId==50001 and not frames[2].recycle)
assert(#encoded.equipment==1 and encoded.equipment[1].type==2)
assert(encoded.bags.rules[1].vipBonus==0 and encoded.bags.rules[2].vipBonus==2)
local prices=encoded.bags.rules[1].prices
assert(prices[2]["until"]==3 and prices[2].gold==5)
local panel=one("BaseBagPanel")
for i,cost in ipairs({2,5,5}) do
    assert(panel.getCurrentOpenGridGold({},i-1,{{1,2},{3,5}})==cost)
end
assert(panel.getCurrentOpenGridGold({},3,{{1,2},{3,5}})==nil)
local originalRow=data.row
data.row=function(db,kind,id)
    if kind=="level_limit" then return {} end
    if kind=="activity_grow_up" and id==24 then return {lv="24",open_lv="1",reward="2|0|2",reward_after="2|0|-1"} end
    return originalRow(db,kind,id)
end
project(nil,"fixture/")
assert(encoded.levelsUnavailable and not encoded.levels and encoded.growthUnavailable and not encoded.growth)
assert(#encoded.fragments==262 and encoded.bags)
data.row=function(db,kind,id)
    if kind=="item_soul" then error("missing numeric rule") end
    return originalRow(db,kind,id)
end
project(nil,"fixture/")
assert(encoded.bags and encoded.heroFragmentsUnavailable and encoded.levels.heroCurves["501"]==1)
assert(#encoded.fragments==102 and table.concat(encoded.fragmentGroups,",")=="equipment,item")
data.row=function(db,kind,id)
    if kind=="level_up_exp" and id==2 then return {exp_1="12",exp_3="19"} end
    local row=originalRow(db,kind,id)
    if kind=="hero" and id==501 then row.exp_id="2" end
    return row
end
project(nil,"fixture/")
assert(encoded.levelSkipped==1 and encoded.levels.heroCurves["500"]==1 and not encoded.levels.heroCurves["501"])
assert(not encoded.levels.curves["2"] and encoded.evolution[1].ruleId==701)
data.row=function(db,kind,id)
    local row=originalRow(db,kind,id)
    if kind=="hero" then row.frag_count=nil end
    if kind=="item_fragment" and id==52 then row.frag_count=nil end
    return row
end
project(nil,"fixture/")
assert(encoded.levels and encoded.heroFragmentsUnavailable and encoded.equipmentFragmentsUnavailable)
assert(#encoded.fragments==50 and table.concat(encoded.fragmentGroups,",")=="item")
data.row=function(db,kind,id)
    if kind=="item_soul" or kind=="item_normal" or kind=="item_fragment" then error("missing") end
    return originalRow(db,kind,id)
end
project(nil,"fixture/")
assert(encoded.bags and encoded.equipment and encoded.fragmentsUnavailable and not encoded.fragments)
-- Campaign and recipe boxes remain traceable without growth. A broken drop,
-- repeated ID or cyclic choice must never create an executable reward rule.
do
    local campaign=require("scripts/campaign")
    local originalProject=campaign.project
    local counts={}
    campaign.project=function()
        return {milestones={{chapters=3,itemId=20003,icon=1},{chapters=4,itemId=30001,icon=2}}}
    end
    data.row=function(db,kind,id)
        if kind=="activity" then error("growth unavailable") end
        if kind=="item_direct" or kind=="item_randgift" then
            counts[id]=(counts[id] or 0)+1
            if id==20003 then return {choose="4|20004|1,4|30001|2,5|500|1"} end
            if id==20004 then return {choose="4|20003|1,4|30002|1,4|20005|1"} end
            if id==30001 then return {use_level_min="1",use_level_max="60",require_ids="10010|2,10012|1",
                private_field="omitted"} end
            if id==30002 then return {require_ids="invalid"} end
            error("missing row")
        end
        local row=originalRow(db,kind,id)
        if kind=="item_normal" and id==1 then row.composite_after="20003" end
        return row
    end
    campaignMarker=string.rep("b",32)
    project(nil,"fixture/")
    assert(not encoded.campaign and not encoded.growth and encoded.directObservations[1].sources[1].kind=="fragment")
    counts={}
    campaignMarker=token
    project(nil,"fixture/")
    assert(encoded.campaign and encoded.growthUnavailable and not encoded.directUse and not encoded.randomDrops)
    assert(#encoded.choiceCandidates==2 and #encoded.randomObservations==2 and #encoded.incompleteBoxes==2)
    local origins=encoded.directObservations[1].sources
    assert(#origins==3 and origins[1].kind=="campaign" and origins[1].id==3 and origins[2].kind=="fragment")
    assert(origins[3].kind=="choice" and origins[3].id==20004 and origins[3].index==0)
    assert(encoded.choiceCandidates[1].rewards[3].prototypeId==501 and encoded.choiceSkipped==1)
    local random=encoded.randomObservations[1]
    assert(#random.sources==2 and random.gates.use_level_max==60 and random.requirements[1].amount==2)
    assert(random.requirements[2].templateId==10012 and not random.private_field and not random.gates.private_field)
    assert(encoded.randomObservations[2].incomplete and not encoded.randomObservations[2].requirements)
    for _,id in ipairs({20003,20004,20005,30001,30002}) do assert(counts[id]==1) end
    campaign.project=originalProject
end
do
    local oldRow,reads=data.row,0
    local stage={id="102",team_id="1|51,2|52"}
    local team={id="51",monsters="501|5,502|3",private_field="omit"}
    local monster={id="501",prototype_id="21"}
    local template={id="21",com_atk="12",angry_atk="11",private_field="omit"}
    campaignMarker=nil
    data.row=function(db,kind,id)
        if db=="copy" and kind=="strongh" then
            reads=reads+1
            if id==102 then return stage end
            if id>=200 then return {id=tostring(id),team_id=stage.team_id} end
            error("unknown stage")
        end
        if db=="team" then assert(kind=="team" and id==51); return team end
        if db=="monster" then
            if kind=="monster" then
                if id==10001110101 then return monster end
                assert(id==501 or id==502)
                return id==501 and monster or {id="502",prototype_id="22"}
            end
            assert(kind=="monster_tmpl" and (id==21 or id==22))
            return id==21 and template or {id="22",com_atk="12",angry_atk="11"}
        end
        return oldRow(db,kind,id)
    end
    project(nil,"fixture/")
    opponentMarker=string.rep("b",32).."\n102"
    project(nil,"fixture/")
    assert(reads==0 and not encoded.campaignOpponents and not encoded.campaignOpponentsUnavailable)
    local function request(ids)
        opponentMarker=token.."\n"..ids
        encoded=nil
        project(nil,"fixture/")
        assert(encoded and encoded.bags)
        return encoded.campaignOpponents
    end
    local rows=request("102")
    if package.preload["scripts/dev/campaign_opponents"] then
        assert(#rows==1 and rows[1].stageId==102 and rows[1].teamId==51 and not rows[1].private_field)
        local slots=rows[1].members
        assert(#slots==2 and slots[1].position==5 and slots[2].position==3)
        for i,slot in ipairs(slots) do
            assert(slot.monsterId==500+i and slot.prototypeId==20+i and not slot.private_field)
            assert(slot.commonSkill==12 and slot.angrySkill==11)
        end
        opponentFixture=rows
        team.monsters="10001110101|5"
        monster.id="10001110101"
        assert(request("102")[1].members[1].monsterId==10001110101)
        monster.id="501"
        team.monsters="501|5\\~502|3"
        assert(#request("102")[1].members==2)
        for _,bad in ipairs({{team,"monsters","501|4"},{team,"monsters","501|5,502|5"},
            {team,"monsters","501|5|2"},{stage,"team_id","1|51|52"},{stage,"id","101"},
            {monster,"prototype_id","0"},{template,"com_atk","1+1"},{template,"angry_atk",""}}) do
            local row,key,value=unpack(bad)
            local old=row[key]
            row[key]=value
            assert(not request("102") and encoded.campaignOpponentsUnavailable,key)
            row[key]=old
        end
        local ids={}
        for i=200,327 do ids[#ids+1]=i end
        assert(#request(table.concat(ids,","))==128)
        for _,bad in ipairs({"102,103","102,102","102,,200",table.concat(ids,",")..",328"}) do
            assert(not request(bad) and encoded.campaignOpponentsUnavailable)
        end
    else
        assert(not rows and encoded.campaignOpponentsUnavailable and reads==0)
    end
    opponentMarker,data.row=nil,oldRow
end
do
    local oldIds,oldRow=data.ids,data.row
    local reads=0
    local targetRow={id="101",type="1",base_target_area="1",special="",number="",range="",
        is_remove_caster="",private_field="omitted"}
    local row={id="11",type="1",pre_add_buffers="41,41",final_add_buffers="42",child_skill_id="12,12",
        phase_coef="4000\\~6000",attribute_init="2|9,2|-1.5",attribute_grow="2|3",execute_count="0",
        trigger_condition_lua="error('must not run')",private_field="omitted"}
    data.ids=function(db,kind,...)
        if db=="skill" then assert(kind=="skill"); return {11,12} end
        return oldIds(db,kind,...)
    end
    local handler,commonTarget,attackHandler,damageRow,damageMethod
    local damageReads=0
    local invalidAttack
    data.row=function(db,kind,id,handlers)
        if db=="hero" and kind=="hero" then
            local item=oldRow(db,kind,id)
            item.id=tostring(id)
            item.com_atk=id==500 and "12" or "999"
            item.angry_atk=id==500 and "11" or "999"
            item.awake_com_atk=invalidAttack or "12"
            item.awake_angry_atk=""
            return item
        end
        if db=="fightBaseData" then
            if kind=="battle_config" then
                damageReads=damageReads+1
                assert(id==1 and damageRow)
                for key in pairs(damageRow) do handlers[key]="0" end
                handlers.Absolute_Damage_nugong,handlers.Absolute_Damage_pugong="array","array"
                handlers.hit_arg2=damageMethod
                return damageRow
            end
            assert(kind=="target" and id==tonumber(targetRow.id))
            return targetRow
        end
        if db~="skill" then return oldRow(db,kind,id) end
        reads=reads+1
        handlers.is_oppose_debuff=handler
        for _,key in ipairs({"channel","damage_type","skip_dodge","skip_crit","skip_parry","is_special_atk","is_replace_baseNum"}) do
            handlers[key]=attackHandler
        end
        assert(kind=="skill" and (id==11 or id==12))
        if id==11 then return row end
        return {id="12",type="2",target_id=commonTarget,channel="1",skip_dodge="1",skip_crit="0",skip_parry="",
            is_special_atk="",is_replace_baseNum="",damage_type="2",pre_add_buffers="",final_add_buffers="",child_skill_id="",
            phase_coef="",attribute_init="",attribute_grow="",execute_count=""}
    end
    cjson.encode=function(obj) encoded=obj; return '{"version":"1.4.4199"}' end
    for _,wrong in ipairs({string.rep("b",32).."\n11",token.."\n11\n",token.."\n11;"}) do
        skillMarker=wrong
        project(nil,"fixture/")
        assert(reads==0 and not encoded.battleSkillsUnavailable and not written:find("battleSkills"))
        assert(not encoded.heroAttackObservations)
    end
    skillMarker=token.."\n11,11"
    project(nil,"fixture/")
    if package.preload["scripts/dev/battle_skills"] then
        assert(reads==2 and not encoded.battleSkillsUnavailable)
        skillFixture=written
        assert(#encoded.heroAttackObservations==1 and not encoded.heroAttackSkipped)
        heroAttackFixture=encoded.heroAttackObservations[1]
        for _,bad in ipairs({"11","0","999","12.0","error('must not run')"}) do
            invalidAttack=bad
            project(nil,"fixture/")
            assert(not encoded.heroAttackObservations and encoded.heroAttackSkipped==1)
        end
        invalidAttack=nil
        row.channel,row.rage_cost="3","120"
        project(nil,"fixture/")
        rageFixture=written
        row.target_id,commonTarget="101","101"
        project(nil,"fixture/")
        directFixture=written
        attackHandler="0"
        row.skip_crit,row.skip_parry,row.skip_dodge="1","0",""
        row.damage_type,row.is_special_atk,row.is_replace_baseNum="","0",""
        project(nil,"fixture/")
        attackFixture=written
        assert(damageReads==1 and encoded.battleDamageUnavailable and not encoded.battleDamage)
        damageRow={id="1",hit_arg2="101",dodge_arg2="102",hit_min="100",hit_max="9700",
            critical_arg2="103",anticritical_arg2="104",crtical_min="102",crtical_max="9100",
            parry_arg2="105",antiparry_arg2="106",parry_min="200",parry_max="9500",
            force_melee_arg="2",lead_melee_arg="3",intellect_magic_arg="4",lead_magic_arg="5",
            max_absolute_hit="7500",max_absolute_dodge="7100",max_absolute_critical="7300",max_absolute_anticritical="7200",
            floating_damage="400",shatter_defense="2300",PVPEfloat="700",dodge_reduction_factor="3700",
            Absolute_Damage_nugong="10000\\~6200\\~3100",Absolute_Damage_pugong="7100,4600,2300",unrelated="omitted"}
        damageMethod="0"
        project(nil,"fixture/")
        assert(encoded.battleDamage and not encoded.battleDamageUnavailable)
        damageFixture=encoded.battleDamage
        for _,invalid in ipairs({"", "1+1", "0", "nan"}) do
            damageRow.hit_arg2=invalid
            project(nil,"fixture/")
            assert(encoded.battleDamageUnavailable and not encoded.battleDamage and written==attackFixture)
        end
        damageRow.hit_arg2,damageMethod="101","unknown"
        project(nil,"fixture/")
        assert(encoded.battleDamageUnavailable and not encoded.battleDamage)
        local prior=damageReads
        for _,unsafe in ipairs({"convert_lua","unknown"}) do
            attackHandler=unsafe
            project(nil,"fixture/")
            assert(written==directFixture and prior==damageReads)
        end
        attackHandler=nil
        for _,bad in ipairs({"","0","1+1","999"}) do
            row.target_id,commonTarget=bad,bad
            project(nil,"fixture/")
            assert(written==rageFixture)
        end
        row.target_id,commonTarget=nil,nil
        row.rage_cost="1+1"
        project(nil,"fixture/")
        assert(encoded.battleSkillsUnavailable and not written:find("battleSkills"))
        row.channel,row.rage_cost=nil,nil
        row.type="3"
        row.act_success_lua=""
        row.trigger_condition="9"
        row.damage_type="1"
        row.round_execute="0"
        row.is_revive_skill=""
        row.motion_id="0"
        project(nil,"fixture/")
        assert(not written:find('"trigger"') and not written:find("must not run"))
        row.trigger_condition_lua=""
        row.trigger_target_range=""
        project(nil,"fixture/")
        triggerFixture=written
        row.trigger_target_range="102"
        targetRow.id,targetRow.base_target_area,targetRow.special,targetRow.number="102","3","7","1"
        targetRow.range=string.rep("0,",40).."1"..string.rep(",0",40)
        project(nil,"fixture/")
        targetFixture=written
        handler="0"
        row.is_oppose_debuff=""
        project(nil,"fixture/")
        assert(written:find('"opposeDebuff":0'))
        row.is_oppose_debuff="0"
        project(nil,"fixture/")
        assert(written:find('"opposeDebuff":1'))
        handler="script"
        project(nil,"fixture/")
        assert(not written:find('"opposeDebuff"'))
        for key,bad in pairs({range="1,2",special="25",number="-1",base_target_area="6",type="3"}) do
            local previous=targetRow[key]
            targetRow[key]=bad
            project(nil,"fixture/")
            assert(written:find('"trigger"') and not written:find('"target"'))
            targetRow[key]=previous
        end
        for _,raw in ipairs({"return 0","0"}) do
            row.act_success_lua=raw
            project(nil,"fixture/")
            assert(not written:find('"trigger"'))
        end
        row.act_success_lua=nil
        project(nil,"fixture/")
        assert(not written:find('"trigger"'))
        row.type="1"
        for key,invalid in pairs({id="12",type="4",phase_coef="9999",child_skill_id="99",
            pre_add_buffers="1,,2",attribute_init="31|4",attribute_grow="2|1+2",execute_count="-1"}) do
            local value=row[key]
            row[key]=invalid
            project(nil,"fixture/")
            assert(encoded.battleSkillsUnavailable and not written:find("battleSkills") and encoded.bags,key)
            row[key]=value
        end
    else
        assert(encoded.battleSkillsUnavailable and reads==0)
    end
end
io.open,os.rename=originalOpen,originalRename
-- Isolated widget contract. No grant, network request or player save.
do
    local saveTolua,saveMoved=tolua,TOUCH_EVENT_MOVED
    tolua={cast=function(p) return p end}
    TOUCH_EVENT_MOVED=1
    local function noop() end
    local function identity(_,p) return p end
    local function at(w,x)
        function w:convertToWorldSpace(p) return ccp(x+p.x,p.y) end
        w.convertToNodeSpace=identity
        function w:getTouchStartPos() return ccp(0,0) end
        function w:getTouchMovePos() return ccp(self.destination,5) end
        return w
    end
    local function view(name)
        local p=layout(name)
        if name=="UI_bright_book_gift_all" then return p end
        p.root.convertToNodeSpace=identity
        p:getUIByName("CheckBox_tips_btn").addEventListenerCheckBox=noop
        at(p:getUIByName("Panel_bag"),600)
        for _,key in ipairs({"Label_info_tex","Label_gift_tex"}) do
            p:getUIByName(key).getVirtualRenderer=function(self) return self end
        end
        return p
    end
    local drops,widgets={},{}
    local function record(id) return {id=id,quality=5,icon={"test"},bright_book_icon={}} end
    local placed={id=11,slot_id=88,quality=5,grid={0,0},fashionRecord=record(88)}
    local vacant={id=12,slot_id=0,quality=5,grid={200,0}}
    local bag={fashionRecord=record(89),isEquipped=function(self) return self.used end}
    local proxy={getTabList=function() return {{id=1}} end,
        getSlotById=function() return {placed,vacant} end,getPageSlotData=noop,
        bagListByTabId=function() return {bag} end,isShowEquipped=true}
    local function empty() return {} end
    proxy.getGiftInfoByTabId,proxy.getLineById,proxy.getAttrInfoByTabId=empty,empty,empty
    local env={}
    local original=require("scripts/controller")(nil,{g=env,AudioEngine={playEffectByID=noop}})
    local function modules(key)
        local class=original(key)
        if key=="FashionBrightBookPreviewPanel" then return class end
        if key=="FashionBrightBookPanel" then
            class.addArmature,class.removeArmature=noop,noop
        elseif key=="FashionBrightBookListItem" then
            class.initLayout=function(self)
                self.root,self.img_choose,self.label_name=widget(),widget(),widget()
                self.label_name.getVirtualRenderer=function(w) return w end
                self.panel={getUIByName=widget}
            end
            class.setData=noop
        elseif key:find("FashionBrightBook",1,true) and key~="FashionBrightBookDragSlot" then
            class.initLayout=function(self)
                self.root,self.panel_icon=widget(),widget()
            end
            class.setData=function(self,dto)
                self.data=dto
                if key=="FashionBrightBookSlotItem" then
                    self.panel_touch=at(widget(),dto.grid[1])
                    widgets[dto.id]=self.panel_touch
                elseif key=="FashionBrightBookBagCell" then
                    self.Panel_touch=at(widget(),600)
                    widgets.bag=self.Panel_touch
                end
            end
        end
        return class
    end
    local session={modules=modules,env=env,proxy=proxy,placements={}}
    local panel=require("scripts/bright_book").open({log=noop,playEffect=noop},view,{sex=1},session,
        function() return true end,function() error("drag callback failed") end,noop,
        function(...) drops[#drops+1]=table.concat({...},",") end,1,2)
    local function drag(key,x)
        local w=widgets[key]
        w.destination=x
        w.click(w,0); w.click(w,1); w.click(w,3)
    end
    drag("bag",180)
    drag(11,180)
    drag(11,570)
    assert(table.concat(drops,"/")=="1,12,89,0/1,12,0,11/1,11,0,0")
    proxy.getActivateGift=empty
    panel.events.Button_check()
    local preview=opened.UI_bright_book_gift_all
    assert(preview.widgets.Image_bg_1.touch and #preview.widgets.ListView_gift_all_show.children==0)
    drag("bag",180)
    panel.back()
    assert(preview.root.removed and #drops==3)
    proxy.getActivateGift=function() return {{icon="test"},{icon="test"}} end
    panel.events.Button_check()
    preview=opened.UI_bright_book_gift_all
    assert(#preview.widgets.ListView_gift_all_show.children==2)
    preview.root.click(preview.root,TOUCH_EVENT_ENDED)
    assert(preview.root.removed)
    panel.pending=true
    drag("bag",180)
    panel.pending=nil
    vacant.quality=6
    drag("bag",180)
    proxy.isShowAttrPanel=true
    drag(11,570)
    assert(#drops==3)
    tolua,TOUCH_EVENT_MOVED=saveTolua,saveMoved
end

-- Native wardrobe and Bright Book callbacks, synthetic projections only.
do
    local bridge=require("scripts/bright_book")
    local current,previous=4,0
    local book={getLineActivateNumByBookId=function(_,page) return page==1 and previous or current end}
    local env={mainData={fashionBrightBookData=book,userdata={sex=2}},baseJsonUI={new=function(_,key) return layout(key) end}}
    local modules=require("scripts/controller")(nil,{g=env,CCPoint=ccp,CCSize=CCSizeMake})
    local proxy=modules("FashionBrightBookProxy")
    local gift=modules("GiftDTO")
    function gift:new() return setmetatable({},{__index=self}) end
    local rows={{id=1,gift_id={{1,91}},gift2_num=0,dresshero_gift={}},
        {id=2,gift_id={{4,92}},gift2_num=1,dresshero_gift={{6,93},{6,94}}}}
    function proxy:getTabList() return rows end
    local session={env=env,proxy=proxy,book=book}
    assert(#bridge.unlocks(session,2,3)==0)
    previous=1
    local notices=bridge.unlocks(session,2,3)
    assert(#notices==1 and notices[1].gift_id[2]==92)
    assert(#bridge.unlocks(session,2,4)==0 and #bridge.unlocks(session,2,5)==0)
    current=6
    notices=bridge.unlocks(session,2,4)
    assert(#notices==1 and notices[1].type==2 and notices[1].gift_id[2]==94)
    env.databaseManager={fashionBrightBookGiftReader={getRowById=function(_,id)
        assert(id==94)
        return {name="verified name",des="verified description"}
    end}}
    local unlock=modules("FashionBrightUnlockGiftPanel")
    local view=setmetatable({data=notices[1],addChild=function(self,child) self.root=child.root end},{__index=unlock})
    view:initLayout()
    view:setData(view.data)
    assert(view.label_name.text=="verified name" and view.label_des.text=="verified description")
    local oldFiles,oldImage=CCFileUtils,ImageView
    ImageView={create=widget}
    CCFileUtils={sharedFileUtils=function() return {fullPathForFilename=function(_,p)
        return p:find("frame_10.",1,true) and "/"..p or p
    end} end}
    local originalCalls=0
    for quality=10,13 do
        local row={quality=quality,icon={"male","female"}}
        local cell={image_frame=widget()}
        bridge.bagRecord(cell,row,2,function() originalCalls=originalCalls+1 end)
        if quality>10 then
            assert(cell.icon.portrait=="gameImage/icon/female.png" and not cell.icon.touch)
            assert(cell.image_frame.portrait=="gameImage/frame/frame_"..quality..".png")
        end
    end
    assert(originalCalls==1)
    CCFileUtils,ImageView=oldFiles,oldImage
end

-- The controller creates the stock popup and asks for a hint only on locked rows.
do
    local oldLabel,oldTTF,oldRich,oldElement=Label,CCLabelTTF,RichText,RichElementText
    local hints,names,descriptions={},{},{}
    Label={create=function()
        local label=widget()
        label.getVirtualRenderer=function(self) return self end
        names[#names+1]=label
        return label
    end}
    CCLabelTTF={create=function()
        local label=widget()
        label.setHorizontalAlignment=function() end
        label.setDimensions=label.setSize
        label.setString=label.setText
        descriptions[#descriptions+1]=label
        return label
    end}
    RichElementText={create=function(_,_,_,_,text) hints[#hints+1]=text;return text end}
    RichText={create=function()
        local rich=widget()
        rich.pushBackElement=function(self,value) self.hint=value end
        rich.formatText=function() end
        rich.getTextHeight=function(self) assert(self.hint);return 22 end
        return rich
    end}
    local reader={getRowById=function(_,id)
        return {strength_gift=id==1 and {} or {{1,111},{20,222}}}
    end}
    local env={baseJsonUI={new=function(_,name) return layout(name) end},
        databaseManager={fashionReader=reader,herogiftReader={getRowById=function(_,id)
            return {name="gift"..id,des="description"..id}
        end}},colorConst={color_52f91e=1,getRGB=function() return 82,249,30 end}}
    local modules=require("scripts/controller")(nil,{g=env,CCPoint=ccp,CCSize=CCSizeMake,
        lang=function(key) assert(key=="hero_fashion_8");return "Unlock %s" end})
    local parent={root=widget()}
    local closed,empty=false,false
    local show=assert(loadstring(giftAdapter))()(modules,reader,parent,
        function() return true end,function() closed=true end,function() empty=true end,{log=function() end})
    show({id=1})
    assert(empty and #parent.root.children==0)
    show({id=9,level=1})
    assert(#hints==1 and hints[1]=="Unlock 20" and #names==2)
    assert(names[1].text=="gift111" and descriptions[2].text=="description222")
    assert(names[1].color[1]==82 and names[2].color[1]==236)
    local child=parent.root.children[1]
    child.click(child,TOUCH_EVENT_ENDED)
    assert(closed)
    show({id=9})
    assert(#hints==3 and hints[2]=="Unlock 1" and hints[3]=="Unlock 20")
    Label,CCLabelTTF,RichText,RichElementText=oldLabel,oldTTF,oldRich,oldElement
end

-- A synthetic quote drives the packaged controller and real widget contract.
-- No grant or balance is written to a Dev account.
do
    local strength=require("scripts/fashion_strength")
    local manifest=require("scripts/hero_visuals")
    local models=require("scripts/hero_models")
    local original,oldStanding,oldRelease,oldFile,oldHash=data.row,models.standing,models.releaseStanding,CCFileUtils,manifest.strengthRevision
    local raw={strength_item_use="41|0",strength_item_num="3|0",strength_copper_num="25"}
    local revision=string.rep("a",64)
    manifest.strengthRevision=revision
    local profile={revision=4,copper=100,gold=7,wardrobe={strengthLimit=2}}
    local q={fashionId=9,configRevision=revision,level=1,limit=2,copper="100",revision="4",materialId=41,required=3,cost="25",held="3"}
    for k,v in pairs({required=2,limit=3,cost="26",materialId=44,level=2,revision="5",copper="75",configRevision="wrong"}) do
        local bad=setmetatable({[k]=v},{__index=q})
        assert(not pcall(strength.check,bad,9,1,profile,revision,raw),k)
    end
    local record={grow_attr={{11,55}},lihui_id={"7"},strength_gift={{2,19}},name_art_effect="fixture",title_scale=1}
    local user={sex=1,dress_info={[9]=1}}
    local reader={getRowById=function() return record end}
    local env={config={},mainData={userdata=user},baseJsonUI={new=function(_,key) return layout(key) end},panelNameConst={},databaseManager={
        affixReader={getName=function() return "Attack" end},
        herogiftReader={getRowById=function() return {name="gift",des="description"} end}}}
    local sends,blocked,closed,released=0,0,0,0
    env.moduleManager={open=function(key) assert(key=="bagGuidePanel");blocked=blocked+1 end}
    env.alertSuspend={showAlert=function() blocked=blocked+1 end}
    local modules=require("scripts/controller")({["ui.UIEffectUtil"]={playArmature=function(_,_,_,_,_,parent)
        local node=widget();parent:addNode(node);return node end}},
        {g=env,CCPoint=ccp,CCSize=CCSizeMake,lang=function() return "unlock %s" end})
    data.row=function(db)
        if db=="fashion" then return raw end
        assert(db=="item_normal")
        return {small_pic="item/stone",name="stone",quality="4"}
    end
    CCFileUtils={sharedFileUtils=function() return {fullPathForFilename=function() return "test" end} end}
    models.standing=function() return widget(),"portrait" end
    models.releaseStanding=function() released=released+1 end
    local function open()
        return strength.open({log=function() end},layout,modules,env,user,reader,profile,q,
            function() return true end,function() closed=closed+1 end,
            function(_,quote) assert(quote==q);sends=sends+1 end,function() blocked=blocked+1 end)
    end
    local view=open()
    assert(view.widgets.Label_levelBefore.text==1 and view.widgets.Label_levelAfter.text==2)
    assert(view.widgets.Label_attr1.text==0 and view.widgets.Label_attrNew1.text==55)
    assert(view.widgets.Label_num1.text=="3/3" and not view.widgets.Image_item2.visible)
    view.events.Button_strength()
    view.events.Button_strength_auto()
    view.events.Button_exit()
    view.release();view.release()
    assert(sends==1 and blocked==1 and closed==1 and released==1 and user.dress_info[9]==1)
    q.held,q.reason="2","insufficient_materials"
    view=open();view.events.Button_strength();view.release()
    assert(sends==1 and blocked==2)
    q.level,user.dress_info[9],q.reason=2,2,"strength_limit"
    view=open();view.events.Button_strength();view.release()
    assert(view.widgets.Label_max.visible and not view.widgets.Image_itemBg.visible and sends==1 and blocked==3)
    data.row,models.standing,models.releaseStanding,CCFileUtils,manifest.strengthRevision=original,oldStanding,oldRelease,oldFile,oldHash
end

-- HUD digits belong to a single profile snapshot. Never reuse a removed total,
-- infer it from incomplete hero components or accumulate sprites on refresh.
do
    local oldDefaults,oldCache,oldSprite,oldRow=CCUserDefault,CCSpriteFrameCache,CCSprite,data.row
    CCUserDefault={sharedUserDefault=function() return {getBoolForKey=function() return false end} end}
    CCSpriteFrameCache={sharedSpriteFrameCache=function() return {addSpriteFramesWithFile=function(_,path)
        assert(path=="gameImage/number/battle.plist" or path=="gameImage/number/VIP.plist")
    end} end}
    CCSprite={createWithSpriteFrameName=function(_,frame)
        local node=widget()
        node.frame=frame
        return node
    end}
    data.row=function(db)
        assert(db=="level_up_exp")
        return {exp_0="0",exp_1="10"}
    end
    local head,resources=layout("UI_main_head"),layout("UI_main_resource")
    local p={uname="Fixture",level=1,exp=0,execution=100,gold=5,copper=0,hudComponentRaw=55555}
    local refresh=require("scripts/hud_status").bind({armature=function() error("no render") end,log=function() end},
        head,resources,p,{exp_id="1"},{})
    local battle,vip=head.widgets.Panel_battle.children,head.widgets.Panel_vip.children
    assert(#battle==0 and #vip==0)
    local pending=head.widgets.Image_bg.children[1]
    assert(pending.visible and not pending.touch and pending.text==require("scripts/vi_VN").town.pendingPower)
    assert(not head.widgets.Image_vip.visible)
    p.vip=0
    refresh()
    assert(#vip==1 and vip[1].frame=="VIP0.png")
    assert(head.widgets.Image_vip.visible and pending.visible)
    p.fc,p.vip=123,7
    refresh()
    assert(#battle==3 and battle[3].frame=="battle3.png" and vip[1].removed and vip[2].frame=="VIP7.png")
    assert(not pending.visible)
    p.fc="123"
    refresh()
    assert(#battle==3 and not battle[1].removed and #vip==2)
    p.vip=nil
    refresh()
    assert(vip[2].removed and #vip==2)
    assert(not head.widgets.Image_vip.visible)
    p.fc="0"
    refresh()
    assert(#battle==4 and battle[1].removed and battle[2].removed and battle[3].removed and battle[4].frame=="battle0.png")
    assert(not pending.visible)
    p.fc=nil
    refresh()
    assert(battle[4].removed and pending.visible and #head.widgets.Image_bg.children==1)
    for _,invalid in ipairs({-1,1.25,"1e9",false,empty,0/0,math.huge}) do
        p.fc=invalid
        refresh()
        assert(#battle==4)
    end
    data.row,CCUserDefault,CCSpriteFrameCache,CCSprite=oldRow,oldDefaults,oldCache,oldSprite
end

-- Formation snapshots must not combine old combat components or positions
-- with a new board, even when the hero IDs are still valid.
do
    for _,key in ipairs({"Button_change","Button_takeOff"}) do
        local button=opened.UI_heroDetail_main:getUIByName(key)
        assert(button.titleOffset.x==15 and button.titleOffset.y==0 and button.touch==button.visible)
    end
    local previousBoard,previousRoster=payload.formationBoard,payload.roster
    local hero={id="1",templateId=1,isMain=true,level=1,slot=1,attributes={ownerRevision="41"}}
    payload.formationBoard,payload.roster=slots(false,"1"),{heroes={hero}}
    local count,previous=#notices,opened.UI_heroFormation_main
    controls.open()
    assert(#notices==count+1 and opened.UI_heroFormation_main==previous)
    hero.attributes.ownerRevision,hero.slot="42",2
    controls.open()
    assert(#notices==count+2 and opened.UI_heroFormation_main==previous)
    payload.formationBoard,payload.roster=previousBoard,previousRoster
end

-- Exercise the actual popup, including aliased widget references that a source grep cannot catch.
do
    local saved,keys={},{"CCEGLView","CCLayerColor","ccc4","ImageView","CCFadeIn","CCFadeOut","CCFileUtils","CCSequence","CCRepeatForever"}
    for _,key in ipairs(keys) do saved[key]=_G[key] end
    CCEGLView={sharedOpenGLView=function() return {getDesignResolutionSize=function() return CCSizeMake(1136,640) end} end}
    CCLayerColor={create=widget}
    ccc4=function(...) return {...} end
    ImageView={create=widget}
    CCFileUtils={sharedFileUtils=function() return {fullPathForFilename=function(_,path) return "/"..path end} end}
    CCFadeIn,CCFadeOut={create=function() end},{create=function() end}
    CCSequence={createWithTwoActions=function() end}
    CCRepeatForever={create=function() return function() end end}
    local originalRow=data.row
    data.row=function(db,kind,id)
        if db=="item" and kind=="item_direct" and id==22102 then return {name="Đan",small_pic="item/test"} end
        assert(db=="shop" and kind=="gold_ware" and id==1)
        return {item_id_num="4|22102|1",ware_limit="1|15",item_price="2|20"}
    end
    local offer={shopId=8,wareId=1,templateId=22102,quantity=1,currencyType=2,baseGold=20,
        minimumLevel=15,revision=string.rep("a",64),purchaseSupported=false}
    local bag={items={{templateId=22102,quantity="2"},{templateId=22101,quantity="5"},{templateId=22102,quantity="3"}}}
    local finish
    local client={loading={busy=function() return false end},serverProfile=true,log=function() end,
        request=function(method,_,_,done) assert(method=="beginStaminaRead"); finish=done end,
        bridge=function(method) assert(method=="itemBag"); return bag end}
    local profile={level=14}
    local bound=realProfileControls()(client,{addWidget=function() end},layout,profile,{config={}})
    local function open()
        bound.stamina()
        local panel=opened.UI_Shop_Buy
        assert(not panel.widgets.Button_cancel.text and not panel.widgets.Button_confirm.visible)
        assert(not panel.widgets.Image_gold.visible and not panel.widgets.Label_costNum.visible)
        return panel
    end
    local old=open()
    local stale=finish
    old.events.Button_cancel()
    assert(old.root.removed)
    local p=open()
    stale("ok")
    assert(p.widgets.Label_ownNum.text=="—")
    finish("ok")
    assert(p.widgets.Label_ownNum.text=="5" and not p.widgets.Image_gold.visible)
    bag.executionOffer=offer
    for _,field in ipairs({"baseGold","minimumLevel","revision","purchaseSupported","currencyType"}) do
        local original=offer[field]
        offer[field]=field=="revision" and "bad" or 99
        local invalid=open()
        finish("ok")
        assert(invalid.widgets.Label_ownNum.text=="5" and not invalid.widgets.Image_gold.visible)
        offer[field]=original
    end
    for _,level in ipairs({14,15,230}) do
        profile.level=level
        local ready=open()
        finish("ok")
        assert(ready.widgets.Label_costNum.text=="20" and ready.widgets.Image_gold.visible)
        assert((ready.widgets.Label_todayNum.text:find("15",1,true)~=nil)==(level<15))
        assert(not ready.widgets.Button_confirm.visible and not ready.widgets.Button_cancel.text)
        ready.events.Button_cancel()
        assert(ready.root.removed and not bound.close())
    end
    data.row=originalRow
    for _,key in ipairs(keys) do _G[key]=saved[key] end
end

-- QuickenPanel and the draggable QuickWindow share one scoped speed preference.
-- Synthetic role and clock, with 1.4.4199 current_config from the Dev reader.
do
    local old={}; local keys={"CCUserDefault","CCDirector","CCLayer","CCLayerColor","CCSprite","CCSpriteBatchNode",
        "CCSpriteFrameCache","TouchGroup","CCSequence","CCDelayTime","CCCallFunc","ccc4","CCMoveTo","CCArray"}
    for _,key in ipairs(keys) do old[key]=_G[key] end
    local clock=os.time
    local prefs={}
    function prefs:getStringForKey(key) return self[key] or "" end
    function prefs:setStringForKey(key,v) self[key]=v end
    function prefs:getBoolForKey(key) return self[key]==true end
    function prefs:setBoolForKey(key,v) self[key]=v end
    function prefs:flush() end
    CCUserDefault={sharedUserDefault=function() return prefs end}
    local scale,scene=1,widget()
    local scheduler={setTimeScale=function(_,value) scale=value end,getTimeScale=function() return scale end}
    local function size() return CCSizeMake(1136,640) end
    local director={getScheduler=function() return scheduler end,getWinSize=size,
        getRunningScene=function() return scene end,getOpenGLView=function() return {getDesignResolutionSize=size} end}
    CCDirector={sharedDirector=function() return director end}
    ccc4=function(...) return {...} end
    local touch
    CCLayerColor={create=function()
        local node=widget()
        function node:registerScriptTouchHandler(fn,_,priority) assert(priority==-112); touch=fn end
        function node:setTouchMode() end
        function node:setTouchPriority() end
        return node
    end}
    CCLayer={create=function()
        local node=widget()
        function node:addChild(child) child.parent=self; table.insert(self.children,child) end
        function node:convertToNodeSpace(pt) return pt end
        return node
    end}
    CCSprite={create=function(_,path)
        local node=widget()
        node.path=path
        node.anchor=ccp(0.5,0.5)
        function node:boundingBox() return {containsPoint=function(_,pt)
            return math.abs(pt.x-self.position.x)<=50 and math.abs(pt.y-self.position.y)<=50 end} end
        return node
    end,createWithSpriteFrameName=function(_,path)
        local node=widget()
        node.frame=path
        return node
    end}
    CCSpriteBatchNode=Layout
    CCSpriteFrameCache={sharedSpriteFrameCache=function() return {addSpriteFramesWithFile=function(_,path)
        assert(path=="gameImage/number/quicken.plist" or path=="gameImage/number/quicken_window.plist")
    end} end}
    local root=widget()
    root.parent=scene
    local child,restarted,busy=nil,false,false
    local function close() child.onClose(); child=nil end
    local function open(name) child=layout(name); return child end
    local role={uid="42",level=9}
    local config={quicken_begin_level="10",quicken_multiple_max="5",quicken_gear_num="10"}
    local function mount()
        return require("scripts/quicken_controls")({loading={busy=function() return busy end},
            restart=function() restarted=true end,log=error},root,role,{config=config,serverId=1,notify=error},
            open,function() return child~=nil end,close)
    end
    local speed=assert(mount())
    local icon=scene.children[1].children[1]
    local button=widget()
    local click=speed.bindButton(button)
    click()
    assert(not child and not button.visible and not icon.visible and scale==1)
    role.level=10; speed.tick()
    assert(button.visible and icon.visible and icon.position.x==468 and icon.position.y==640)
    assert(not touch("began",100,640) and touch("began",468,630))
    touch("ended",468,630)
    local panel=assert(child)
    click(); assert(child==panel)
    local digits=panel:getUIByName("Panel_times").children[1]
    assert(digits._text=="x1" and digits._container.children[1].frame=="quickenMul.png")
    local events=panel.events
    assert(panel:getUIByName("Button_start").visible and not panel:getUIByName("Button_stop").visible)
    events.Button_start()
    assert(scale==1.4 and not panel:getUIByName("Button_start").visible and panel:getUIByName("Button_stop").visible)
    assert(not icon.children[1].visible and icon.children[2].visible)
    for n=2,10 do
        events.Button_add()
        assert(math.abs(scale-(1+n*0.4))<1e-9 and digits._text=="x"..n)
    end
    events.Button_add_max(); events.Button_add(); assert(scale==5 and digits._text=="x10")
    events.Button_reduce(); assert(scale==4.6 and icon.children[2]._text=="9")
    events.Button_reduce_min(); events.Button_reduce(); assert(scale==1.4)
    events.Image_choose(); assert(not icon.visible and panel:getUIByName("Image_gou").visible)
    close(); assert(not icon.visible)
    speed.logout(); assert(restarted and scale==1)
    speed=mount(); assert(scale==1.4)
    busy=true; click=speed.bindButton(button); click(); assert(not child)
    busy=false; click()
    assert(child:getUIByName("Image_gou").visible)
    child.events.Image_choose()
    child.events.Button_stop()
    assert(scale==1 and child:getUIByName("Button_start").visible)
    child.events.Button_start()
    role.level=9; speed.tick()
    assert(scale==1 and not child and not button.visible)
    role.level=10; speed.tick(); assert(scale==1.4)
    role.uid="43"; speed=mount(); assert(scale==1)
    config.quicken_gear_num="0"; assert(not mount() and scale==1)
    -- Polling an HTTP result must not expire after 15/scale real seconds.
    local queue,now={},100
    os.time=function() return math.floor(now) end
    TouchGroup={create=function()
        local node=widget()
        function node:setTouchPriority() end
        function node:addWidget(w) self:addChild(w) end
        function node:runAction(a) table.insert(queue,a) end
        return node
    end}
    CCSequence={createWithTwoActions=function(_,delay,fn) return {delay,fn} end}
    CCDelayTime={create=function(_,t) return t end}
    CCCallFunc={create=function(_,fn) return fn end}
    scale=3
    local loading=require("scripts/loading")(error,error)
    local failed=false
    local late="pending"
    loading.data(function() return late end,error,function() failed=true end)
    assert(math.abs(table.remove(queue,1)[1]-2.1)<0.0001)
    for i=1,400 do
        local action=table.remove(queue,1)
        now=now+action[1]/scale
        action[2]()
        if failed then break end
    end
    assert(failed and now>=115 and now<115.1 and not loading.busy())
    assert(not loading.ready())
    late="ok"
    assert(loading.ready())
    late="pending"
    assert(loading.ready()) -- old poller was discarded, not reused by the new request
    local received
    loading.data(function() return "fresh" end,function(code) received=code end,error)
    table.remove(queue,1)
    table.remove(queue,1)[2]()
    assert(received=="fresh" and loading.ready())
    os.time=clock
    for _,key in ipairs(keys) do _G[key]=old[key] end
end
