-- FormationPanel owns a temporary deployment. Main roster slots and equipment
-- never move here. Only an acknowledged save changes the player's board.
local data=require("scripts/client_data")
local controllers=require("scripts/controller")
local models=require("scripts/hero_models")

return function(host,layout,profile,snapshot,heroes,active,close,message,unavailable)
    local panel=layout("UI_lineUp_main")
    local function field(name) return panel:getUIByName(name) end
    local policy=snapshot.lineup
    local level=profile.level
    local env=setmetatable({mainData={userdata=profile,herosData={getHeroInfo=function(_,id)
        -- FormationSlot moves the original hid field, including IDs above 2^53.
        return setmetatable({hid=id},{__index=assert(heroes[id])})
    end}},noteConst={},panelNameConst={introductionPanel="help"},
        moduleManager={open=unavailable}},{__index=g})
    local modules=controllers(nil,{g=env,sendNotification=function() end,AudioEngine={playEffectByID=host.playEffect}})
    local base=modules("FormationPanel")
    local order=modules("FormationData").attack_sep_list
    local drag=modules("DragManager")
    drag:ctor()
    function drag:ins() return self end
    local proxy=setmetatable({listTemp={},formationOpenMap={}},{__index=modules("FormationProxy")})
    local state=setmetatable({panel=panel,proxy=proxy},{__index=base})
    local pending,ready,dragging=false,false,nil
    local guide
    local function closeGuide(child)
        if guide~=child then return end
        guide.root:removeFromParentAndCleanup(true)
        guide=nil
    end
    function env.moduleManager.open(name,id)
        if name~="help" then return unavailable() end
        if guide or pending or dragging or not active(panel) then return end
        local ok,result=pcall(require("scripts/introduction"),host,layout,panel.root,id,
            function() return active(panel) end,closeGuide)
        if ok then guide=result else
            host.log("Formation guide unavailable: "..tostring(result))
            message("Chưa đọc được hướng dẫn Bố Trận.")
        end
    end
    local function encode()
        local values={}
        for i,pos in ipairs(order) do values[i]=proxy.listTemp[pos] or "0" end
        return table.concat(values,",")
    end
    local initial
    local function finish(key,status)
        if not active(panel) or pending~=key then return end
        pending=false
        if status=="ok" then close(true,snapshot.revision); return end
        if status=="stale_profile" or status=="formation_changed" or status=="catalog_changed" then
            message("Đội hình hoặc điều kiện mở ô đã thay đổi. Đang tải lại.")
            close(true)
        else
            message("Máy chủ chưa xác nhận lưu bố trận. Đang đọc lại vị trí đã lưu.")
            close(true)
        end
    end
    function state:close()
        if not active(panel) or pending or dragging then return end
        if guide then return closeGuide(guide) end
        if not ready or initial==encode() then close(false); return end
        if host.loading and host.loading.busy and host.loading.busy() then return end
        local key={}
        pending=key
        host.request("beginArrange",{encode(),snapshot.revision,policy.configRevision},
            "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z",function(status) finish(key,status) end,
            function() finish(key,"failed") end)
    end
    function panel.back() state:close() end
    state.onOpenFormationBookLevelUp=unavailable
    state.onOpenFormationMasterPanel=unavailable
    state.onButtonEquip=unavailable
    panel:addEvent(state:createEventTable())
    panel:addTouchBeginSoundMap(state:createTabSound())
    panel.root:setTouchEnabled(true)
    local menu=require("scripts/lobby_menu")(profile)
    menu.refresh()
    local open,gate=menu.gate(110)
    local unlocked=open==true
    field("Panel_book"):setVisible(unlocked)
    field("Image_bg"):setVisible(not unlocked)
    field("Label_open_level"):setVisible(not unlocked)
    if not unlocked then
        field("Label_open_level"):setText(gate and level and level<gate and
            ("Trận pháp mở ở cấp "..gate) or "Chưa xác minh điều kiện trận pháp.")
    else
        field("Label_formation_name"):setText("Trận pháp chưa được hỗ trợ.")
        field("Label_formationLevel"):setText("")
    end
    local note=field("Label_open_level_limit")
    note:setVisible(false)
    local function explain(text)
        note:setText(text)
        note:setVisible(true)
        field("Label_open_level"):setVisible(false)
    end
    for _,pos in ipairs(order) do
        field("Image_frame"..pos):setVisible(false)
        field("Label_shunxu"..pos):setText(" ")
    end
    if type(policy)~="table" or type(policy.cells)~="table" or #policy.cells~=6
        or type(policy.configRevision)~="string" or #policy.configRevision~=64 or type(level)~="number" then
        explain("Chưa có điều kiện mở ô bố trận đã xác minh.")
        return panel
    end
    local present={}
    for i,pos in ipairs(order) do
        local cell=policy.cells[i]
        assert(cell.position==pos and type(cell.requiredLevel)=="number" and cell.requiredLevel>=1)
        proxy.formationOpenMap[pos]=cell.requiredLevel
        if type(cell.heroId)=="string" then
            local hero=assert(heroes[cell.heroId])
            assert(hero.slot and not present[hero.id] and level>=cell.requiredLevel)
            present[hero.id]=true
            proxy.listTemp[pos]=hero.id
        end
    end
    if not heroes[snapshot.slots[1].heroId] then
        explain("Cần đưa nhân vật chính ra trận trước.")
        return panel
    end
    initial=encode()
    -- Explicit Dev draft for unpositioned members, never an inferred saved
    -- formation. A roster change leaves the other heroes where the owner put them.
    local draft=false
    for _,slot in ipairs(snapshot.slots) do
        local hero=heroes[slot.heroId]
        if hero and not present[hero.id] then
            local free
            for _,pos in ipairs(order) do
                if level>=proxy.formationOpenMap[pos] and not proxy.listTemp[pos] then free=pos; break end
            end
            if not free then explain("Chưa đủ vị trí đã mở để bố trận."); return panel end
            proxy.listTemp[free]=hero.id
            draft=true
        end
    end
    local slotBase,dragBase=modules("FormationSlot"),modules("DragFormationItem")
    local itemBase=modules("FormationItem")
    local function createItem(hero,source)
        local record=data.row("hero","hero",hero.templateId)
        local actor,armature=models.create(host,record,hero.isMain and hero.templateId,profile)
        assert(actor and armature)
        local root=Layout:create()
        root:setSize(CCSizeMake(100,150))
        actor:setPosition(ccp(50,20))
        actor:setScale(1.15)
        root:addNode(actor)
        local item=setmetatable({root=root,armature=actor,heroInfo=hero},{__index=dragBase})
        function item:setVisible(v) if not source or source.item==item then root:setVisible(v) end end
        function item:setPosition(p) root:setPosition(p) end
        function item:getPosition() return root:getPosition() end
        function item:getSize() return CCSizeMake(100,150) end
        function item:removeFromParentAndCleanup(flag) root:removeFromParentAndCleanup(flag) end
        if not source then
            -- The wrapper layer owns scale. Only the armature supports opacity.
            itemBase.showTempEffect({armature={
                setOpacity=function(_,alpha) armature:setOpacity(alpha) end,
                setScale=function(_,scale) actor:setScale(scale) end}})
            return item
        end
        item:setSourceUI(source)
        function item:creatDragTemp() return createItem(hero) end
        function item:addTouchEventListener(handler)
            root:setTouchEnabled(true)
            root:addTouchEventListener(function(sender,event)
                if not active(panel) or not ready or pending or source.item~=item then return end
                if event==TOUCH_EVENT_BEGAN and not dragging then dragging=item end
                if dragging~=item then return end
                local worked,problem=pcall(handler,sender,event)
                if not worked or event==TOUCH_EVENT_CANCELED or event==TOUCH_EVENT_ENDED then
                    dragging=nil
                    drag:removeItem()
                    for _,pos in ipairs(order) do field("Image_frame"..pos):setVisible(false) end
                    if not worked then
                        if host.log then host.log("Lineup drag: "..tostring(problem)) end
                        ready=false
                        explain("Không thể kéo tướng. Hãy mở lại bố trận.")
                    end
                end
            end)
        end
        item:regDrag()
        return item
    end
    -- Keep all rectangles and the floating actor in the panel's coordinates.
    -- This also handles letterboxing without assuming a physical display size.
    function drag:addItem(item)
        self:removeItem()
        self._item=item
        self._itemW,self._itemH=100,150
        panel.root:addChild(item.root,100)
        for _,slot in ipairs(self._slotList) do
            local origin=panel.root:convertToNodeSpace(slot.ui:convertToWorldSpace(ccp(0,0)))
            local size=slot.ui:getSize()
            slot.rect={origin.x,origin.y,origin.x+size.width,origin.y+size.height}
        end
    end
    function drag:moveItem(world) self._item:setPosition(panel.root:convertToNodeSpace(world)) end
    function state:creatFormationSlot(ui,index)
        local slot=setmetatable({ui=ui,proxy=proxy,image_frame=field("Image_frame"..index)},{__index=slotBase})
        function slot:_addLock()
            local lock=layout("UI_lineUp_lock")
            modules("FormationSlotLock").setOpenLevel({label_des=lock:getUIByName("Label_level")},self.openLevel)
            lock.root:setPosition(ccp(55,0))
            ui:addChild(lock.root)
        end
        function slot:addItem(hero)
            local item=createItem(hero,self)
            self:removeItem()
            self.heroInfo,self.item=hero,item
            item:setPosition(ccp(60,35))
            ui:addChild(item.root)
        end
        slot:setIndex(index)
        drag:regSlot(slot)
        return slot
    end
    state:initFormationSlot()
    ready=pcall(base.refreshFormation,state)
    if not ready then explain("Chưa đủ mô hình để chỉnh bố trận.")
    elseif draft then explain("Vị trí đề xuất. Quay lại để lưu bố trận.") end
    return panel
end
