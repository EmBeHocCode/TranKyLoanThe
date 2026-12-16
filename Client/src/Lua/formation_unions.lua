-- Bind the existing right-hand formation cell and union popup to one roster snapshot.
local data=require("scripts/client_data")
local controllers=require("scripts/controller")
local attributes=require("scripts/hero_attributes")
local portraits=require("scripts/hero_portraits")

local function numbers(text)
    local result={}
    if text and text~="" then
        for _,part in ipairs(data.fields((text:gsub(",","|")),"|")) do
            local id=assert(tonumber(part))
            assert(id>0 and id%1==0)
            result[#result+1]=id
        end
    end
    return result
end

local function project(hero,record,modules)
    local view=hero.attributes
    local states={}
    if type(view)=="table" and type(view.evaluatedUnionIds)=="table" then
        for _,id in ipairs(view.evaluatedUnionIds) do states[id]=false end
        for _,id in ipairs(view.activeUnionIds or {}) do assert(states[id]~=nil); states[id]=true end
    end
    local info=setmetatable({union_hero_list={},union_arm_list_type={}},{__index=modules("UnionInfo")})
    local rows,groups={},{}
    local function add(id,arm)
        local row=data.row("hero_union","hero_union",id)
        local kind=tonumber(row.type)
        assert((arm and kind==2) or (not arm and (kind==1 or kind==4)))
        assert(type(row.name)=="string" and row.name~="" and not rows[id])
        local parsed={id=id,name=row.name,type=kind,des=row.des,des_name=row.des_name,
            use_ids=numbers(row.use_ids),arrange_piority=tonumber(row.arrange_piority)}
        rows[id]=parsed
        return {record=parsed,state=states[id]}
    end
    for _,id in ipairs(numbers(record.union_hero_id)) do
        table.insert(info.union_hero_list,add(id,false))
    end
    if record.union_arm_id and record.union_arm_id~="" then
        for _,encoded in ipairs(data.fields(record.union_arm_id,",")) do
            local values=numbers(encoded)
            local kind=values[1]
            assert(#values>1)
            if kind<=4 then
                groups[#groups+1]=values
                local list=info.union_arm_list_type[kind] or {}
                info.union_arm_list_type[kind]=list
                for i=2,#values do list[#list+1]=add(values[i],true) end
            end
        end
    end
    return info,rows,groups,states
end

local function showPopup(env,modules,layout,hero,heroes,snapshot,info,rows,groups,states,close,unavailable)
    local dialog=layout("UI_heroFormation_unionPop")
    local list=dialog:getUIByName("ListView_1")
    local function icon(id,arm)
        local source=arm and data.row("item","item_arm",id) or data.row("hero","hero",id)
        local path=not arm and portraits[source.head_pic] or nil
        if arm and (source.small_pic or ""):match("^[%w_]+/[%w_.-]+$") then
            path="gameImage/icon/"..source.small_pic..".png"
        end
        local quality=tonumber(arm and source.quality or source.init_quality)
        assert(path and modules("BaseItemIcon").ColorMap[quality] and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
        local node=setmetatable({},{__index=modules("BaseItemIcon")})
        node:ctor()
        node:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=id,num=1},80)
        node.lblIconNum:setVisible(false)
        node.root:setTouchEnabled(true)
        node.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then unavailable() end end)
        return node.root
    end
    local owned,arms={},{}
    for _,h in pairs(heroes) do owned[h.templateId]=true end
    for _,item in ipairs(snapshot.inventory and snapshot.inventory.equipment or {}) do arms[item.templateId]=true end
    local function make()
        local panel=layout("UI_heroFormation_unionItem")
        local function get(name) return panel:getUIByName(name) end
        get("Panel_attr"):setVisible(false)
        local base=modules("AttrItemUnionItem")
        local item=setmetatable({root=panel.root,label_name=get("Label_name"),label_des=get("Label_attr"),
            listview=get("ListView_show"),image_bg=get("Image_bg"),image_bg_light=get("Image_bg_light"),
            image_flag=get("Image_flag"),image_flag_light=get("Image_flag_light")},{__index=base})
        function item:_getHeroIconState(id)
            local row=data.row("hero","hero",id)
            for _,template in ipairs(numbers(row.hero_ids)) do if owned[template] then return true end end
            return owned[id]==true
        end
        function item:_getArmIconState(id) return arms[id]==true end
        function item:_createHeroIcon(id) return icon(id,false) end
        function item:_createItemIcon(id) return icon(id,true) end
        function item:addIcon()
            -- Conditional tags require their own reader. Never substitute a random portrait.
            if self.record.type~=4 and pcall(base.addIcon,self) then return end
            self.listview:removeAllItems()
            self.listview:setTouchEnabled(true)
            self.listview:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then unavailable() end end)
        end
        function item:setState(value)
            if type(value)=="boolean" then base.setState(self,value)
            else
                self.image_bg:setVisible(true)
                self.image_bg_light:setVisible(false)
                self.image_flag:setVisible(false)
                self.image_flag_light:setVisible(false)
            end
        end
        return item
    end
    env.databaseManager={heroUnionReader={getRowById=function(_,id) return assert(rows[id]) end}}
    env.mainData={userdata={godArm_close=true}}
    local base=modules("HeroUnionPanel")
    local function state(_,record) return states[record.id] end
    local model=setmetatable({heroInfo={record={union_arm_id=groups},formationPos=hero.slot,
        getUnionInfo=function() return info end},_getHeroUnionState=state,_getArmUnionState=state,
        listView={pushBackCustomItem=function(_,item) list:pushBackCustomItem(item.root) end}},{__index=base})
    -- Controller environments are isolated per formation view.
    base.AttrItemUnionItem={new=make}
    model:updateContent()
    dialog.root:setTouchEnabled(true)
    dialog.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then close() end end)
    return dialog
end

return function(view,hero,heroes,snapshot,layout,active,attach,close,unavailable,message)
    local env=setmetatable({baseJsonUI={new=function(_,name) return layout(name) end},
        heroUnionConst={UNION_TYPE_HERO_CONDITION=4}},{__index=g})
    local modules=controllers(nil,{g=env,CCSize=CCSizeMake})
    env.colorConst=modules("ColorConst")
    local right=layout("UI_heroFormation_hero3_list_cell")
    local cell=setmetatable({ui=right},{__index=modules("FormationDetailViewRightCell")})
    local state={}
    cell:setData({parent=state})
    state.label_level:setText(tostring(hero.level))
    state.label_ziZhi:setText(tostring(hero.qualification or "—"))
    state.label_upgrade_level:setText("")
    state.panel_awake_level:setVisible(false)
    for i=1,6 do state["Image_star_on"..i]:setVisible(false) end
    local affix=attributes.reader(modules)
    for i=1,4 do
        local entry=type(hero.attributes)=="table" and hero.attributes.values[i]
        local ok,name=pcall(function() return affix:getName(entry.key) end)
        state["label_name"..i]:setText(ok and name or "—")
        state["label_attr"..i]:setText(ok and tostring(entry.current) or "—")
    end
    local summary=setmetatable({},{__index=modules("FormationDetailUnionView")})
    summary:initLayout()
    state.listView_union:pushBackCustomItem(summary.panel.root)
    local function setup()
        local record=data.row("hero","hero",hero.templateId)
        local info,rows,groups,states=project(hero,record,modules)
        if not next(rows) then return end
        local original=modules("FormationDetailUnionView")
        function summary:_setUnionLabel(index,entry)
            if index>original.UNION_NUM then return end
            if entry.state==nil then self["label_union"..index]:setText(entry.record.name)
            else original._setUnionLabel(self,index,entry) end
        end
        summary:updateUnion({unionInfo=info})
        function state:onTouchUnionPanel()
            if not active() then return end
            local ok,popup=pcall(showPopup,env,modules,layout,hero,heroes,snapshot,info,rows,groups,states,close,unavailable)
            if not ok then unavailable(); return end
            local size=view.root:getSize()
            popup.root:setAnchorPoint(ccp(0.5,0.5))
            popup.root:setPosition(ccp(size.width/2,size.height/2))
            view.root:addChild(popup.root,20)
            attach(popup)
            for id in pairs(rows) do
                if states[id]==nil then message("Một số duyên chưa có điều kiện đã xác minh."); break end
            end
        end
    end
    state.onTouchUnionPanel=unavailable
    state.onTouchDetailAttrPanel=unavailable
    if not pcall(setup) then summary:clearUnion() end
    right:addEvent(cell:createEventTable())
    right:addTouchBeginSoundMap(cell:createTabSound())
    view:getUIByName("ListView_right_attrs"):pushBackCustomItem(right.root)
end
