local data = require("scripts/client_data")

local models=require("scripts/hero_models")

local function deployHint(item,original,stroke)
    if item.plusIcon then return end
    original.plus(item)
    local icon=item.plusIcon
    local text=require("scripts/vi_VN").town
    -- MainTownNpcItem.plus animates this ImageView. UI_main also contains a
    -- Chinese frame named main_plus2.png, so load the loose PNG as a sprite.
    local path=text.deployTexture
    local sprite
    if path and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
        sprite=CCSprite:create(path)
    end
    if sprite then
        sprite:setAnchorPoint(ccp(0.5,0.5))
        sprite:setPosition(ccp(0,0))
        icon:addNode(sprite)
    else
        local label=Label:create()
        label:setAnchorPoint(ccp(0.5,0.5))
        label:setPosition(ccp(0,0))
        label:setFontSize(22)
        label:setText((text.deploy:gsub(" +","\n")))
        label:setTouchEnabled(false)
        stroke(label,ccc3(0x2f,0xa3,0xda))
        icon:addChild(label)
    end
    icon:getVirtualRenderer():setVisible(false)
end

local function bindSlots(host,character,slots,original,stroke)
    local function update(state,id)
        local item,visual=state.item,state.visual
        if state.id~=id then
            if state.actor then state.actor:removeFromParentAndCleanup(true); state.actor=nil end
            if state.plate then state.plate:removeFromParentAndCleanup(true); state.plate=nil end
            state.id=id
            if id then
                local ok,row=pcall(data.row,"hero","hero",id)
                if ok and row then
                    state.actor=models.create(host,row)
                    if state.actor then
                        models.place(state.actor,row,"lobby",0,0,1)
                        visual:addNode(state.actor,-4)
                    end
                    if row.name and row.name~="" then
                        local plate=host.loadLayout("UI_main_name2")
                        local label=plate:getUIByName("Label_name")
                        label:setText(row.name)
                        stroke(label,ccc3(0,0,0))
                        plate.root:setPosition(ccp(0,150))
                        plate.root:setAnchorPoint(ccp(0.5,0))
                        visual:addChild(plate.root,4)
                        state.plate=plate.root
                    end
                end
                if not state.actor and host.log then host.log("Town motion unavailable for template "..id) end
            end
        end
        item.fazhen:setVisible(not state.actor)
        if id then
            original.unLock(item)
            original.removePlusIcon(item)
        elseif character.level>=item.openLevel then
            original.unLock(item)
            deployHint(item,original,stroke)
        else
            original.removePlusIcon(item)
            original.lock(item)
            item.openlabel:setText("Mở Lv" .. item.openLevel)
        end
    end
    return function()
        local occupied={}
        if type(character.townHeroes)=="table" then
            for _,hero in ipairs(character.townHeroes) do
                if type(hero)=="table" and slots[hero.slot] and type(hero.templateId)=="number" then
                    occupied[hero.slot]=hero.templateId
                end
            end
        end
        for slot,state in pairs(slots) do update(state,occupied[slot]) end
    end
end

-- MainTown's carousel and the six fixed slots share one authoritative lineup.
-- Use the native list geometry and snapping, with a TouchGroup hit area so a
-- hidden town cannot steal touches from panels stacked above it.
local function carousel(host,root,character,hero,levels,original,stroke,enter)
    local raw=data.row("common","main_config",1)
    local config={leng=assert(tonumber(raw.leng)),huadong=assert(tonumber(raw.huadong))}
    for _,field in ipairs({"sort","round","scale","round_leng","touch","touming"}) do
        local values={}
        for v in assert(raw[field],field):gmatch("[^,|]+") do values[#values+1]=assert(tonumber(v),field) end
        config[field]=values
    end
    assert(#config.sort==config.leng and #config.touch==4 and config.huadong>0)
    -- The packaged interpreter exports fmod under its modern name. Keep
    -- signed remainders here, because % would snap left swipes differently.
    local rotateMath=setmetatable({mod=math.mod or math.fmod},{__index=math})
    local modules=require("scripts/controller")({["ui.BaseUI"]={ctor=function() end}},
        {CCSize=CCSizeMake,CCPoint=ccp,math=rotateMath})
    local base=modules("BaseRotateList")
    local list=setmetatable({},{__index=base})
    function list:addChild(node) root:addChild(node) end
    function list:setPosition(pos) root:setPosition(pos) end
    local cells={}
    local keys={}
    local function clear()
        if list._container then list:_removeTimer() end
        root:removeAllChildrenWithCleanup(true)
        for _,key in ipairs(keys) do models.releaseStanding(key) end
        keys={}
    end
    local function setup()
        local occupied={[1]=character.utid}
        for _,v in ipairs(character.townHeroes or {}) do
            if v.slot~=1 then occupied[v.slot]=v.templateId end
        end
        function list:_setTouchLayer(_,rect)
            local hit=Layout:create()
            hit:setAnchorPoint(ccp(0,0))
            hit:setSize(CCSizeMake(rect[3]+rect[4],rect[1]+rect[2]))
            hit:setPosition(ccp(-rect[3],-rect[2]))
            hit:setTouchEnabled(true)
            root:addChild(hit,20)
            local start,angle,moved
            -- The Android binding can deliver a generic CCObject as sender.
            -- Keep the typed Layout for the actual touch coordinates.
            hit:addTouchEventListener(function(_,event)
                if not root:isVisible() then return end
                if event==TOUCH_EVENT_BEGAN then
                    self:_removeTimer()
                    start=tolua.cast(hit:getTouchStartPos(),"CCPoint").x
                    angle,moved=self._baseAngle,false
                elseif event==TOUCH_EVENT_MOVED and start then
                    local x=tolua.cast(hit:getTouchMovePos(),"CCPoint").x
                    if not moved and math.abs(x-start)<2 then return end
                    if not moved then self:_setCellMoveState();moved=true end
                    self._baseAngle=angle+(x-start)/self._reSpeed
                    self:_refreshCellsStatus()
                elseif start then
                    start=nil
                    self:_fixScrollingAngle(angle)
                    if event~=TOUCH_EVENT_ENDED or moved then return end
                    local point=tolua.cast(hit:getTouchEndPos(),"CCPoint")
                    local target
                    for _,cell in ipairs(cells) do
                        local p=cell.root:convertToNodeSpace(point)
                        if math.abs(p.x)<=150 and p.y>=0 and p.y<=350 and
                            (not target or cell:getPositionY()<target:getPositionY()) then target=cell end
                    end
                    if target then enter(target.slot) end
                end
            end)
        end
        base.ctor(list,0,config.touch)
        local factory={new=function() return list end}
        local town=require("scripts/controller")({["ui.rotateList.BaseRotateList"]=factory})("MainTown")
        function list:resetData(rows)
            self._cells=cells
            self._data=rows
            for i,row in ipairs(rows) do
                local index=row.index
                local visual=Layout:create()
                visual:setTouchEnabled(false)
                self._container:addChild(visual)
                local item=setmetatable({root=visual,slot=index,openLevel=levels[index]}, {__index=original})
                for _,name in ipairs({"addChild","setPosition","setScale","setVisible","getPositionY","setZOrder","setOpacity"}) do
                    item[name]=function(_,...) return visual[name](visual,...) end
                end
                cells[i]=item
                local id=occupied[index]
                if id then
                    local record=index==1 and hero or data.row("hero","hero",id)
                    local lh=models.standingId(record,index==1 and id or nil,character)
                    if lh then
                        local node,key=models.standing(lh,host.log,tonumber(record.lihui_background)~=1)
                        keys[#keys+1]=key
                        local pos=data.fields(record.lihui_offset or "",",")
                        local x,y=tonumber(pos[1]),tonumber(pos[2])
                        assert(x and y,"Missing lihui_offset")
                        node:setPosition(ccp(x,y))
                        node:setScale(0.7)
                        visual:addChild(node)
                    else
                        local small=assert(models.create(host,record,index==1 and id or nil,character))
                        visual:addNode(small,-4)
                    end
                    local plate=host.loadLayout("UI_main_name")
                    local label=plate:getUIByName("Label_name")
                    -- The stock plate is one glyph wide. Automatic wrapping
                    -- breaks short Latin names mid-syllable on the last line.
                    local glyphs={}
                    for glyph in (index==1 and character.uname or record.name):gmatch("[^\128-\191][\128-\191]*") do
                        glyphs[#glyphs+1]=glyph
                    end
                    label:ignoreContentAdaptWithSize(true)
                    label:setText(table.concat(glyphs,"\n"))
                    local measured=label:getVirtualRenderer():getContentSize()
                    label:setScale(math.min(1,30/math.max(1,measured.width),145/math.max(1,measured.height)))
                    stroke(label,ccc3(0,0,0))
                    plate:getUIByName("Image_bg"):setSize(CCSizeMake(34,160))
                    plate.root:setAnchorPoint(ccp(0.5,0))
                    plate.root:setPosition(ccp(-110,100))
                    visual:addChild(plate.root,4)
                else
                    original.initfazhen(item)
                    if character.level>=assert(levels[index]) then deployHint(item,original,stroke)
                    else original.lock(item);item.openlabel:setText("Mở Lv"..levels[index]) end
                end
            end
        end
        local scene={proxy={mainConfigReader=config},touchPriority=0,mainLayer={addChild=function() end}}
        function scene:initAllHeroInfo()
            local rows={}
            for i,index in ipairs(config.sort) do rows[i]={index=index} end
            list:resetData(rows)
            list:jumpToIndex(1)
        end
        town.initRotateList(scene)
        if host.log then host.log("Town LIHUI slots "..#cells.." portraits "..#keys) end
    end
    local ok,err=pcall(setup)
    if not ok then clear();error(err) end
    return clear
end

local function bind(host, layer, character, config, actor, hero, currentControls, notify)
    local stroke = function(label, color, size)
        local renderer = tolua.cast(label:getVirtualRenderer(), "CCLabelTTF")
        if renderer then renderer:enableStroke(color or ccc3(0,0,0), size or 1, true) end
    end
    g.resPathConst.PublicSource = "jsonUI/publicSource/"
    g.resPathConst.UiSource = "jsonUI/uiSource/"
    g.util = g.util or {}
    g.util.addLabelStroke = stroke
    package.preload["ui.UIEffectUtil"] = function() return require("scripts/ui/UIEffectUtil") end
    local original = require("scripts/game/modules/main/town/MainTownNpcItem")
    local unlockLevels = {}
    for _, encoded in ipairs(data.fields(config.battle_number_limit, ",")) do
        local values = data.fields(encoded, "|")
        if tonumber(values[2]) then unlockLevels[tonumber(values[2])] = tonumber(values[1]) end
    end

    local positions = data.fields(config.main_hero_location, ",")
    local nameLabel,slots=nil,{}
    local fixed={}
    local rotating=Layout:create()
    rotating:setTouchEnabled(false)
    rotating:setVisible(false)
    layer:addWidget(rotating)
    local function enter(index)
        if index==1 or (unlockLevels[index] and character.level>=unlockLevels[index]) then
            local controls=currentControls()
            if controls then controls.formation(index,true) end
        elseif unlockLevels[index] then
            notify("Đội hình","Ô này mở ở cấp "..unlockLevels[index]..".")
        end
    end
    local function slot(index)
        local values = data.fields(positions[index], "|")
        local visual = Layout:create()
        visual:setPosition(ccp(tonumber(values[1]), tonumber(values[2])))
        visual:setScale(tonumber(values[3]))
        local hitArea = Layout:create()
        hitArea:setSize(CCSizeMake(150, 200))
        hitArea:setAnchorPoint(ccp(0.5, 0))
        hitArea:setTouchEnabled(true)
        visual:addChild(hitArea)
        layer:addWidget(visual)
        fixed[index]={visual=visual,hit=hitArea}
        return visual, hitArea
    end

    for index = #positions, 1, -1 do
        local visual, hitArea = slot(index)
        local openLevel = unlockLevels[index]
        if index == 1 then
            visual:addNode(models.anchoredNpc(actor, hero.is_scale), -4)
            local namePlate = host.loadLayout("UI_main_name2")
            local label = namePlate:getUIByName("Label_name")
            nameLabel = label
            label:setText(character.uname)
            stroke(label, ccc3(0, 0, 0))
            namePlate.root:setPosition(ccp(0, 150))
            namePlate.root:setAnchorPoint(ccp(0.5, 0))
            visual:addChild(namePlate.root, 4)
        elseif openLevel then
            local item = setmetatable({openLevel = openLevel,
                addChild = function(_, widget, z)
                    if z then visual:addChild(widget, z) else visual:addChild(widget) end
                end}, {__index = original})
            original.initfazhen(item)
            slots[index]={item=item,visual=visual}
        end
        hitArea:addTouchEventListener(function(_, event)
            if event==TOUCH_EVENT_ENDED and visual:isVisible() then enter(index) end
        end)
    end
    local refresh=bindSlots(host,character,slots,original,stroke)
    local configData=models.displayConfig(character)
    local clear,signature
    local function render()
        refresh()
        local large=configData:getConfig("hero_show_lihui")
        local identity={character.uname,tostring(character.level),tostring(character.revision)}
        for _,v in ipairs(character.townHeroes or {}) do identity[#identity+1]=v.slot.."/"..v.templateId end
        local token=table.concat(identity,":")
        if clear and (not large or signature~=token) then clear();clear=nil end
        if large and not clear then
            local ok,result=pcall(carousel,host,rotating,character,hero,unlockLevels,original,stroke,enter)
            if ok then clear,signature=result,token
            else host.log("Town standing unavailable "..tostring(result));large=false end
        end
        rotating:setVisible(large)
        for _,entry in pairs(fixed) do
            entry.visual:setVisible(not large)
            entry.hit:setTouchEnabled(not large)
        end
        return large
    end
    return nameLabel,render,configData
end

return {bind=bind,bindSlots=bindSlots,anchoredNpc=models.anchoredNpc}
