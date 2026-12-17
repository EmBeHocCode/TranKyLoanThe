-- Numeric projections go only to the existing opt-in local catalog export.
local data=require("scripts/client_data")
local attributes={}

-- Reserve the real text bounds, including the value anchor, in layout units.
function attributes.fitLabel(label,value)
    if not (label.getVirtualRenderer and label.getAnchorPoint and value.getAnchorPoint) then return end
    local width=label:getVirtualRenderer():getContentSize().width
    local gap=value:getPositionX()-label:getPositionX()
    local room=gap-value:getContentSize().width*value:getAnchorPoint().x-8
    local used=width*(1-label:getAnchorPoint().x)
    if used>room and room>0 then label:setScale(math.min(label:getScaleX(),room/used)) end
end

local function numeric(text)
    local n=tonumber(text)
    assert(n and math.abs(n)<=2147483647)
    return n
end

local function key(text)
    local id=numeric(text)
    assert(id>0 and id==math.floor(id))
    return id
end

local function keys(text,size)
    local list=data.fields((text:gsub(",","|")),"|")
    assert(#list==size)
    for i,id in ipairs(list) do list[i]=key(id) end
    return list
end

local function pairsOf(text)
    if text=="" then return nil end
    local values={}
    for i,encoded in ipairs(data.fields(text,",")) do
        local tuple=data.fields(encoded,"|")
        assert(#tuple==2)
        values[i]={numeric(tuple[1]),numeric(tuple[2])}
    end
    return values
end

local function map(text)
    local result={}
    for _,pair in ipairs(pairsOf(text) or {}) do result[tostring(key(pair[1]))]=pair[2] end
    if next(result) then return result end
end

function attributes.interface()
    local row=data.row("hero_interface","hero_interface",1)
    return {tri=keys(row.tri_attr_base,3),weights=assert(map(row.combat_multi)),heroes={}}
end

local function ids(text)
    assert(type(text)=="string" and text~="")
    local list=data.fields((text:gsub(",","|")),"|")
    local seen={}
    for i,id in ipairs(list) do
        list[i]=key(id)
        assert(not seen[list[i]])
        seen[list[i]]=true
    end
    return list
end

-- HeroChoosePanel needs only the membership data, never the attribute effects.
function attributes.heroLinks(record)
    assert(type(record.union_hero_id)=="string")
    return record.union_hero_id=="" and {} or ids(record.union_hero_id)
end

function attributes.unionCondition(source)
    local kind=key(source.type)
    assert(kind==1 or kind==2 or kind==4)
    if kind~=4 then return {type=kind,use_ids=ids(source.use_ids)} end
    local members=ids(source.condition_ids)
    local threshold=key(source.condition_num)
    assert(threshold<=#members)
    return {type=kind,group_user_id=key(source.group_user_id),condition_num=threshold,condition_ids=members}
end

-- Opt-in observations. Do not infer attributes or activate an unknown bond.
function attributes.unions(row,cache)
    local links,seen={},{}
    local function add(id,equipment)
        assert(not seen[id])
        local rule=cache[tostring(id)]
        if not rule then
            local source=data.row("hero_union","hero_union",id)
            local condition=attributes.unionCondition(source)
            rule={type=condition.type,additions=assert(pairsOf(source.attributes)),
                groupUserId=condition.group_user_id,conditionNum=condition.condition_num,
                members=condition.condition_ids or condition.use_ids}
            for _,pair in ipairs(rule.additions) do key(pair[1]) end
        end
        assert((rule.type==2)==equipment)
        cache[tostring(id)]=rule
        seen[id]=true
        links[#links+1]=id
    end
    if row.union_arm_id and row.union_arm_id~="" then
        for _,encoded in ipairs(data.fields(row.union_arm_id,",")) do
            local values=data.fields(encoded,"|")
            assert(#values>1 and key(values[1])<=4)
            for i=2,#values do add(key(values[i]),true) end
        end
    end
    if row.union_hero_id and row.union_hero_id~="" then
        for _,id in ipairs(ids(row.union_hero_id)) do add(id,false) end
    end
    return #links>0 and links or nil
end

function attributes.project(row)
    local gifts={}
    for _,pair in ipairs(pairsOf(row.gift_ids) or {}) do
        local step,id=pair[1],key(pair[2])
        assert(step>=0 and step==math.floor(step))
        local gift=data.row("herogift","herogift",id)
        gifts[tostring(step)]={id=id,additions=pairsOf(gift.attri_ids)}
    end
    return {prototypeId=key(row.prototype),display=keys(row.show_base_attr,4),base=assert(map(row.base_attrs)),
        grow=map(row.grow_attrs),progress=map(row.progress_attrs),upgradeBase=map(row.hero_upgrade_base),
        gifts=next(gifts) and gifts or nil}
end

local function armBase(row)
    local seen={}
    for _,pair in ipairs(pairsOf(row.base_ids) or {}) do
        assert(not seen[pair[1]])
        seen[pair[1]]=true
    end
    return {base=assert(map(row.base_ids)),grow=map(row.grow_ids)}
end

local function projectGifts(text)
    local gifts={}
    for _,pair in ipairs(pairsOf(text or "") or {}) do
        local level,id=pair[1],key(pair[2])
        assert(level>=0 and level==math.floor(level) and not gifts[tostring(level)])
        local gift=data.row("herogift","herogift",id)
        gifts[tostring(level)]={id=id,additions=assert(pairsOf(gift.attri_ids))}
    end
    return next(gifts) and gifts or nil
end

function attributes.arm(row)
    local factors=armBase(row)
    factors.strengthGifts=projectGifts(row.strength_gift)
    return factors
end

function attributes.refinement(row)
    assert(tonumber(row.if_progress)==1)
    return {ifProgress=1,quality=key(row.quality),curveId=key(row.progress_exp_id),
        gains=assert(pairsOf(row.progress_add)),gifts=projectGifts(row.advanced_gift)}
end

function attributes.reader(modules)
    local affix=modules("AffixReader")
    function affix:getRowById(id)
        local row=data.row("affix","affix",id)
        assert(type(row.display_name)=="string" and row.display_name~="")
        row.type=tonumber(row.type)
        return row
    end
    return affix
end

function attributes.armRows(modules,gear,record)
    local affix=attributes.reader(modules)
    local factors=armBase(record)
    local rows={}
    for _,entry in ipairs(pairsOf(record.base_ids)) do
        local id=tostring(entry[1])
        local value=assert(gear.baseAttributes[id])
        local expected=factors.base[id]+(gear.level-1)*(factors.grow and factors.grow[id] or 0)
        assert(value==expected and affix:getRowById(entry[1]).type)
        rows[#rows+1]={entry[1],value,factors.base[id]+gear.level*(factors.grow and factors.grow[id] or 0)}
    end
    for id in pairs(gear.baseAttributes) do assert(factors.base[id]) end
    return rows,affix
end

function attributes.armLabels(modules,environment,state,cell,gear,record)
    if type(gear.baseAttributes)~="table" or type(gear.level)~="number" then return end
    local rows,affix=attributes.armRows(modules,gear,record)
    environment.databaseManager={affixReader=affix}
    state.image_bg=cell:getUIByName("Image_bg")
    state:addAttr(rows)
end

-- Keep baseline adapters scoped to the selected hero. No writes or network side effects.
function attributes.bind(hero,record,modules,environment,layout)
    local display=keys(record.show_base_attr,4)
    local tri=keys(data.row("hero_interface","hero_interface",1).tri_attr_base,3)
    local affix=attributes.reader(modules)
    local view=hero.attributes
    local owned=type(view)=="table"
    local current,grow={},{}
    local info={level=hero.level,record={show_base_attr=display,grow_attrs_map=grow},
        getShowBaseAttr=function() return display end}
    if owned then
        assert(view.scope=="hero_base" or view.scope=="hero_and_arm_base" or view.scope=="hero_arm_and_strength_gifts"
            or view.scope=="hero_and_refined_arm" or view.scope=="hero_with_bright_book")
        assert(#view.values==7 and type(view.ownerRevision)=="string")
        for i,entry in ipairs(view.values) do
            local id=display[i] or tri[i-4]
            assert(entry.key==id and type(entry.current)=="number" and type(entry.growth)=="number")
            current[id],grow[id]=entry.current,entry.growth
        end
    else
        local template={}
        for id,value in pairs(assert(map(record.base_attrs))) do template[tonumber(id)]=value end
        for _,id in ipairs(display) do assert(template[id]) end
        info.record.base_attrs_map=template
    end
    environment.databaseManager={affixReader=affix,
        heroInterfaceReader={getRowById=function() return {tri_attr_base=tri} end},
        heroReader={getRowById=function(_,id) assert(id==hero.templateId); return info.record end}}
    function info:getAttr(id) return assert(current[id]) end
    local binding={}
    function binding.open(parent)
        local page=layout("UI_heroDetail_detailBg")
        page.root:setTouchEnabled(false)
        local attr=layout("UI_heroDetail_attr")
        local item=setmetatable({panel=attr},{__index=modules("AttrItemAttr")})
        local list=page:getUIByName("ListView_3")
        if owned then
            local adapter=modules("HeroAttrUIAdapter")
            local state={heroInfo=info,item_list={},listView={pushBackCustomItem=function(_,cell)
                list:pushBackCustomItem(cell.panel.root)
            end}}
            adapter.pushBackItem(state,item)
        else
            item:setHtid(hero.templateId)
            list:pushBackCustomItem(attr.root)
        end
        -- Translated labels can exceed their design width. Fit the actual
        -- glyphs inside the original columns without moving the value labels.
        for i=1,7 do
            local label=attr:getUIByName("Label_name"..i)
            local value=attr:getUIByName("Label_attr"..i)
            attributes.fitLabel(label,value)
        end
        local title=attr:getUIByName("Label_title")
        attr:getUIByName("Image_title"):setVisible(false)
        title:setVisible(true)
        title:setText(not owned and "Mẫu" or view.scope=="hero_base" and "Cơ bản" or
            view.scope=="hero_with_bright_book" and "Đã cộng" or "Có đồ")
        -- Keep the measured attribute row usable if an optional reader is missing.
        local ok,problem=pcall(function()
            require("scripts/hero_info")(list,layout,hero,record,owned,environment.awakeGuide)
        end)
        if not ok then print("Hero info "..hero.templateId..": "..tostring(problem)) end
        parent.root:addChild(page.root)
        return page
    end
    local function labels(page)
        local state={heroInfo=info}
        for i=1,4 do
            for _,name in ipairs({"attrName","attr","attrAdd"}) do
                state["label_"..name..i]=page:getUIByName("Label_"..name..i)
            end
        end
        return state
    end
    local function reveal(state)
        for i=1,4 do
            attributes.fitLabel(state["label_attrName"..i],state["label_attr"..i])
            for _,name in ipairs({"attrName","attr","attrAdd"}) do state["label_"..name..i]:setVisible(true) end
        end
    end
    function binding.level(page,result)
        if not owned or result.level~=hero.level or not result.levelExp or result.levelExp<=0 then return end
        local state=labels(page)
        state.bar=page:getUIByName("ProgressBar_7")
        state.label_level=page:getUIByName("Label_level")
        state.label_exp=page:getUIByName("Label_exp")
        function info:getExpInfo() return hero.level,result.currentExp,result.levelExp end
        modules("HeroLvUpUIAdapter").updateValue(state,false)
        reveal(state)
    end
    function binding.progress(page,quote)
        if not owned or view.previewRuleId~=quote.ruleId or view.ownerRevision~=quote.revision or
            view.evolutionRevision~=quote.configRevision then return end
        local state=labels(page)
        for i=1,4 do
            local value=view.values[i]
            assert(type(value.preview)=="number")
            state["label_attrName"..i]:setText(affix:getName(value.key))
            state["label_attr"..i]:setText(value.current)
            state["label_attrAdd"..i]:setText(value.preview)
        end
        reveal(state)
    end
    return binding
end

return attributes
