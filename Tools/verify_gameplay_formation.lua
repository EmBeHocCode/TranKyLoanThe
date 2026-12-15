-- Synthetic server fixtures and mock widgets validate routing, not Cocos rendering.
local function widget()
    local node = {children = {}}
    function node:addChild(child) self.children[#self.children + 1] = child end
    function node:pushBackCustomItem(child) self:addChild(child) end
    function node:setText(value) self.text = value end
    function node:setTitleText(value) self.text = value end
    function node:getTitleText() return self.text end
    function node:getPosition() return self:getPositionX(), self:getPositionY() end
    function node:setVisible(value) self.visible = value end
    function node:isVisible() return self.visible end
    function node:setTag(value) self.tag = value end
    function node:setColor(value) self.color = value end
    function node:setTitleColor() end
    function node:setBright() end
    function node:setScale() end
    function node:setZOrder() end
    function node:setTitleFontSize(size) self.fontSize=size end
    function node:loadTextureNormal(path) self.normal=path end
    function node:enableTitleStroke() end
    function node:addTouchEventListener(fn) self.click = fn end
    function node:jumpToTop() end
    function node:setItemsMargin() end
    function node:removeAllItems() self.children = {} end
    function node:runAction(action) action() end
    function node:addNode(child) self:addChild(child) end
    function node:getContentSize() return self:getSize() end
    function node:setTouchEnabled(value) self.touch = value end
    function node:loadTexture(value) self.portrait = value end
    function node:removeFromParentAndCleanup() self.removed = true end
    function node:getSize() return {width = 100, height = 100} end
    function node:setPosition(point) self.position = point end
    function node:setPositionY(y) self.y = y end
    function node:getPositionX() return self.position and self.position.x or 0 end
    function node:getPositionY() return self.position and self.position.y or self.y or 0 end
    function node:loadTextures(path) self.path = path end
    function node:setCapInsets() end
    function node:setScale9Enabled() end
    function node:setAnchorPoint() end
    function node:setSize(size) self.size = size end
    return node
end

Layout = {create = widget}
ccp = function(x, y) return {x = x, y = y} end
CCSizeMake = function(w, h) return {width = w, height = h} end
CCSpriteFrameCache = {sharedSpriteFrameCache = function()
    return {addSpriteFramesWithFile = function(_, path) assert(path:find("heroFormation.plist", 1, true)) end}
end}
cjson = {decode = function(value) return value end}
local data = require("scripts/client_data")
data.row = function(_, _, id) return {name = "Fixture " .. id, init_quality = id} end
g = {soundConst = {SOUND_UI_NORMAL_CLICK = 2}, util = {addLabelStroke = function() end}}
lang = function(key) return key end
seeall = function() return function() end end
ccc3 = function(r, g, b) return {r,g,b} end
CCSprite = {create = widget}
CCFileUtils = {sharedFileUtils = function() return {fullPathForFilename = function(_, path) return "/" .. path end} end}
CCSequence = {createWithTwoActions = function(_, _, cb) return cb end}
CCDelayTime = {create = function() return 0 end}
CCCallFunc = {create = function(_, cb) return cb end}

local opened, notices, requests = {}, {}, {}
local function layout(name)
    assert(layouts[name], name)
    local panel = {root = widget(), widgets = {}}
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
    findWidget = function() return nil end,
    bridge = function(name) return payload[name] end,
    request = function(method, arguments, signature, done)
        requests[#requests + 1] = {method, arguments, signature}
        if method == "beginFormationRead" then done("ok") else done(failure or "ok") end
    end,
}
local controls
controls = require("scripts/formation_controls")(host,
    function(name) controls.reset(); return layout(name) end,
    layout, function() controls.reset() end, {uname = "Local"}, "avatar.png",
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

local first, second = "9007199254740993", "9007199254740995"
controls.open(2)
local chooser = opened.UI_heroFormation_choose
assert(chooser:getUIByName("ListView_14").children[2])
opened.UI_heroFormation_chooseItem.events.Button_in()
assert(requests[#requests - 1][1] == "beginPlaceHero")
assert(requests[#requests - 1][2][2] == first and requests[#requests - 1][2][4] == "")
assert(chooser.root.removed)

payload.formationBoard = slots(false, "1", first, second)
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

-- Actual controller bodies must not publish module symbols or resolve SDK proxies.
local controllers = require("scripts/controller")
local one, two = controllers(), controllers()
assert(one("HeroChoosePanel") ~= two("HeroChoosePanel") and _G.TYPE_ON_FORMATION == nil)
assert(not pcall(function() one("HeroChoosePanel").FormationProxy:ins() end))
assert(one("MainMenu").openBagSecondaryList and one("BagSoulPanel").createTabEvent)
assert(one("BagSoulCell").setData and one("BagEmptyPanel").setData)

failure = nil
host.loading = {switch = function(fn) fn() end}
local function notify(_, value) notices[#notices+1] = value end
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
    if db == "bag" then assert(id == 4); return {des="Empty fixture"} end
    if id == 10001 then assert(db == "item_normal"); return {name="A",quality="2",bag_type="1|0",small_pic="item/a"} end
    if id == 10002 then return {name="B",type="12",quality="3",bag_type="6|0",composite_number="9"} end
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
package.preload["scripts/profile_controls"] = function()
    return function() return {close = function() return false end} end
end
local readItem = data.row
data.row = function(db, kind, id)
    if db == "hero" then return {name = "Hero " .. id, qualification="9", init_quality="3"} end
    if db ~= "function_button" then return readItem(db, kind, id) end
    if id == 1 then return {button_number="2",button_1="hero.png,1,wujiang,0,31,0,1",
        button_2="bag.png,1,bigbeibao,0,32,0,1"} end
    if id == 7 then return {button_number="2",button_1="item.png,1,beibao,0,33,0,1",
        button_2="locked.png,1,other,0,1,0,99"} end
    return {button_number="0"}
end
profile.level = 1
payload.roster.heroCapacity=5
payload.ownedAssets = {revision="42", configRevision=string.rep("b",64), equipmentCapacity=2,
    equipment={{id=first,templateId=113001,level=empty,heroId=empty}},
    fragments={{templateId=50001,quantity="12",required=5,targetId=795,kind="hero",ready=true,onFormation=true},
        {templateId=3113001,quantity="3",required=empty,targetId=113001,kind="equipment",ready=false},
        {templateId=10002,quantity="9",required=9,targetId=10001,kind="item",ready=true}}}
local refreshes = 0
local menu = layout("UI_main_bottom")
local lobby = require("scripts/lobby_controls")(host, {addWidget = function() end}, menu, profile,
    "face", notify, nil, {}, 0, {config={bag_quality_type="All|0",hero_sweep_all_openLv="2",
        arm_compose_multi_openLv="30|100"},read=function() return {uid=13,status="ok"} end,
        refresh=function() refreshes=refreshes+1 end})
local buttons = menu:getUIByName("Image_btnBg").children
local function press(button) button.click(button, TOUCH_EVENT_ENDED) end
press(buttons[1])
local rosterPanel = opened.UI_Bag_heroPanel
local rows = rosterPanel:getUIByName("ListView_show").children
assert(#rows == 2 and #rows[1].children == 2 and #rows[2].children == 1)
assert(rows[1].size.width == 928 and rows[1].children[2].position.x == 468)
assert(rosterPanel:getUIByName("Label_limitNum2").text=="/5")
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
local mutation=requests[#requests-1]
assert(mutation[1]=="beginCompose" and mutation[2][1]==50001 and mutation[2][2]==2)
assert(mutation[2][3]=="42" and mutation[2][4]==payload.ownedAssets.configRevision and refreshes==1)
rosterPanel=opened.UI_Bag_heroPanel
press(rosterPanel:getUIByName("Button_hero"))
assert(rosterPanel:getUIByName("ListView_show").visible)
rosterPanel.events.Button_back()
press(buttons[2])
local popup = buttons[3]
assert(#popup.children == 1 and popup.position.y == 90)
press(popup.children[1])
assert(popup.removed and requests[#requests][1] == "beginBagRead")
assert(opened.UI_Bag_ItemPanel ~= bag)
press(opened.UI_Bag_ItemPanel:getUIByName("Button_item6"))
opened.UI_Bag_ArmFragmentCell.events.Button_show()
assert(requests[#requests-1][1]=="beginCompose" and requests[#requests-1][2][1]==10002)
assert(lobby.close())
lobby.equipment()
local equipment=opened.UI_Bag_ArmPanel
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
assert(#requests==count and notices[#notices]:find("Chưa xác minh",1,true))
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
assert(#requests==count)
equipment.events.Button_exit()
part.quantity="4"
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
payload.ownedAssets.equipmentLevel=7
local arm=payload.ownedAssets.equipment[1]
arm.revision,arm.equipType="3",2
payload.levelCheck={level=6,limit=30,expNeeded=7,expHeld=8}
lobby.formation()
opened.UI_heroFormation_hero3.events.Panel_touch()
assert(not opened.UI_heroDetail_main:getUIByName("Button_levelUp").visible)
assert(not opened.UI_heroDetail_main:getUIByName("Button_takeOff").visible)
assert(lobby.close())
slot(2)
local position=opened.UI_heroFormation_hero3
position.events.Image_slot1()
assert(notices[#notices]:find("cấp 7",1,true))
profile.level=7
position.events.Image_slot1()
opened.UI_heroFormation_armChooseItem.events.Button_equip()
local wear=requests[#requests-2]
assert(wear[1]=="beginChangeEquipment" and wear[2][1]==2 and wear[2][2]==first and wear[2][3]==arm.id)
assert(wear[2][4]=="42" and wear[2][5]=="3" and wear[2][6]==1)
arm.heroId,arm.position,arm.revision=first,2,"4"
opened.UI_heroFormation_hero3.events.Image_slot1()
opened.UI_armAndTreasure_main.events.Button_discharge()
local detach=requests[#requests-2]
assert(detach[1]=="beginChangeEquipment" and detach[2][5]=="4" and detach[2][6]==0)
opened.UI_heroFormation_hero3.events.Panel_touch()
local detail=opened.UI_heroDetail_main
assert(detail:getUIByName("Button_levelUp").visible)
assert(not detail:getUIByName("Button_jiangXing").visible and not detail:getUIByName("Button_xilian").visible)
count=#requests
detail.events.Button_takeOff()
assert(#requests==count and notices[#notices]:find("cấp 30",1,true))
press(detail:getUIByName("Button_levelUp"))
assert(requests[#requests][1]=="beginLevelCheck" and requests[#requests][2][1]==first)
local levels=opened.UI_heroDetail_levelUpBg
assert(levels:getUIByName("Label_level").text=="6/30")
levels.events.Button_levelUp()
assert(requests[#requests][1]=="beginLevelCheck")
detail.events.Button_change()
assert(detail.root.removed and lobby.close())
slot(2)
opened.UI_heroFormation_hero3.events.Panel_touch()
profile.level=30
opened.UI_heroDetail_main.events.Button_takeOff()
local remove=requests[#requests-2]
assert(remove[1]=="beginRemoveHero" and remove[2][1]==2 and remove[2][2]==first and remove[2][3]=="42")
assert(requests[#requests-1][1]=="beginFormationRead" and requests[#requests][1]=="beginAssetsRead")
assert(lobby.close())

-- In-memory Dev projection. No device, player records or real output files.
local project=require("scripts/feature_catalog_export")
local token=string.rep("a",32)
local marker, encoded, written, renamed
local originalOpen, originalRename=io.open,os.rename
io.open=function(path,mode)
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
    if kind=="vip" then assert(condition=='vip_level = "0"'); return {1000} end
    if kind=="item_normal" then assert(condition=="type = '12'") end
    local ids={}
    for i=1,({item_soul=160,item_fragment=52,item_normal=50,item_arm=2})[kind] do ids[i]=i end
    return ids
end
data.row=function(_,kind,id)
    if kind=="bag" then return {base_bag_storage="6",buy_storage="2",buy_storage_limit="3",
        buy_storage_price="1|2,3|5"} end
    if kind=="vip" then assert(id==1000); return {increase_hero_storage="0",increase_arm_storage="2"} end
    if kind=="item_arm" then return {type="2",if_exp="0",if_not_equip=id==1 and "0" or nil} end
    return {composit_hero_id="500",prototype="501",exp_id="1",frag_count="3",composit_id="113001",
        composite_after="10010",composite_number="4",exp_item="10010|10012|10014|10015",
        hero_lv_factor="10000|0|30",exp_1="20",hero_provide_exp="7",private_field="omitted"}
end
marker=token
project(nil,"fixture/")
assert(renamed and written=="encoded" and encoded.version=="1.4.4199" and #encoded.fragments==262)
assert(not encoded.token and not encoded.fragments[1].private_field and encoded.fragments[1].prototypeId==501)
assert(encoded.levels.itemExp["10010"]==7 and encoded.levels.curves["1"][2]==20)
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
    if kind=="item_soul" then error("missing numeric rule") end
    return originalRow(db,kind,id)
end
project(nil,"fixture/")
assert(encoded.bags and encoded.heroFragmentsUnavailable and encoded.levelsUnavailable)
assert(#encoded.fragments==102 and table.concat(encoded.fragmentGroups,",")=="equipment,item")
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
io.open,os.rename=originalOpen,originalRename
