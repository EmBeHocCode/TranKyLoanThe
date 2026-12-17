local data = require("scripts/client_data")
local evolution = {}

local function positive(value)
    local n=tonumber(value)
    assert(n and n>=1 and n<=2147483647 and n==math.floor(n))
    return n
end

local function pair(raw)
    if raw=="" then return nil end
    local fields=data.fields(raw,"|")
    assert(#fields==2)
    return {templateId=positive(fields[1]),count=positive(fields[2])}
end

local function ids(record)
    if record.progress_id=="" then return {} end
    return data.fields((record.progress_id:gsub(",","|")),"|")
end

-- Use exactly the columns addressed by HeroProxy and HeroProgressUIAdapter.
-- Missing columns and unsupported simultaneous costs cannot become free steps.
local function rule(tid,record,step,id)
    local row=data.row("hero_progress","hero_progress",id)
    local costs=data.fields(row.progress_item_cost,",")
    assert(#costs<=2 and costs[1]~="")
    local extra=pair(row.progress_new_item_id)
    local mainOnly=#costs==2
    if mainOnly then assert(not extra); extra=assert(pair(costs[2])) end
    local target=row.progress_new_hero_id~="" and positive(row.progress_new_hero_id) or nil
    local prototype=positive(record.prototype)
    local nextPrototype=target and positive(data.row("hero","hero",target).prototype) or nil
    assert(not target or nextPrototype==prototype)
    local advanced=false
    for _,key in ipairs({"require_red_upgrade_level","require_gold_rank","require_awake_rank"}) do
        assert(type(row[key])=="string")
        if row[key]~="" then advanced=true end
    end
    return {templateId=tid,step=step,ruleId=id,prototypeId=prototype,requiredLevel=positive(row.require_hero_lv),
        copper=row.progress_copper_cost=="0" and 0 or positive(row.progress_copper_cost),
        item=assert(pair(costs[1])),extra=extra,hero=pair(row.progress_hero_cost),
        newTemplateId=target,newPrototypeId=nextPrototype,mainOnly=mainOnly,advancedGate=advanced}
end

function evolution.project(tid,record)
    record=record or data.row("hero","hero",tid)
    local rows={}
    for step,id in ipairs(ids(record)) do rows[step]=rule(tid,record,step,positive(id)) end
    return rows
end

local reasons={
    hero_level_required="Tướng chưa đủ cấp.",
    evolution_gate_unverified="Chưa xác minh điều kiện tiến cấp đặc biệt.",
    ambiguous_hero_cost="Có nhiều tướng nguyên liệu phù hợp. Chưa xác minh thứ tự chọn.",
    insufficient_heroes="Thiếu tướng nguyên liệu chưa đầu tư và chưa ra trận.",
    insufficient_copper="Không đủ bạc.",
    insufficient_materials="Không đủ vật phẩm tiến cấp.",
    evolution_unverified="Chưa có cấu hình tiến cấp đã xác minh.",
    stale_profile="Hồ sơ đã thay đổi. Hãy mở lại thông tin tướng.",
    catalog_changed="Cấu hình đã thay đổi. Hãy mở lại thông tin tướng."
}

local function verify(hero,record,view)
    assert(view.templateId==hero.templateId and view.step==(hero.evolve or 0)+1)
    assert(type(view.revision)=="string" and type(view.configRevision)=="string" and #view.configRevision==64)
    if type(hero.attributes)=="table" then assert(view.revision==hero.attributes.ownerRevision) end
    local id=positive(ids(record)[view.step])
    local expected=rule(hero.templateId,record,view.step,id)
    assert(view.ruleId==id and view.copper==expected.copper and view.requiredLevel==expected.requiredLevel)
    assert(view.newTemplateId==(expected.newTemplateId or hero.templateId))
    assert(not view.eligible or (not expected.advancedGate and (not expected.mainOnly or hero.isMain)))
    local costs={[1]=expected.item,[2]=expected.hero,[3]=expected.extra}
    for _,cost in ipairs(view.materials) do
        local original=assert(costs[cost.slot])
        assert(original.templateId==cost.templateId and original.count==cost.required)
        assert(type(cost.held)=="string" and cost.held:match("^%d+$"))
        costs[cost.slot]=nil
    end
    assert(not next(costs))
    return expected
end

-- HeroAttrInfo.initGiftMap and HeroInfo.getNextGift use the next evolution
-- step as a key, not the index in the (potentially sparse) gift list.
local function nextGift(get,record,level,adapter,environment)
    local id
    for entry in (record.gift_ids or ""):gmatch("[^,]+") do
        local step,value=entry:match("^(%d+)|(%d+)$")
        if tonumber(step)==level+1 then id=positive(value) end
    end
    if not id then return end
    local row=data.row("herogift","herogift",id)
    assert(row.name and row.name~="" and row.des and row.des~="")
    local key=row.des:gsub("%s+",""):gsub("：",":"):gsub("％","%%"):gsub("。$","")
    local desc=require("scripts/vi_VN").heroInfo.giftDescriptions[key] or row.des
    local state={heroInfo={evolve_level=level,isProgressMax=function() return false end,
        getNextGift=function() return id end},image_gift=get("Image_giftUnlock"),
        panel_herogift=get("Panel_herogift"),label_herogift=get("Label_herogift")}
    local previous=environment.databaseManager
    environment.databaseManager={herogiftReader={getRowById=function(_,requested)
        assert(requested==id)
        return {name=row.name,des=desc}
    end}}
    local ok,why=pcall(adapter.updateGift,state)
    environment.databaseManager=previous
    if not ok then state.panel_herogift:setVisible(false); error(why) end
    state.image_gift:setVisible(true)
end

local function heroBadge(id,row)
    local env={databaseManager={heroReader={getRowById=function(_,requested)
        assert(requested==id)
        return {name=row.name,init_quality=positive(row.init_quality),head_pic=row.head_pic}
    end}}}
    local modules=require("scripts/controller")(nil,{g=env,CCSize=CCSizeMake,CCPoint=ccp})
    require("scripts/union_icons").bind(modules,env)
    local icon=env.makeBadge()
    icon:setHtid(id,80)
    return icon
end

function evolution.open(host,layout,parent,hero,record,modules,environment,decode,active,refresh,notify,unavailable,attributes,sources)
    local page=layout("UI_heroDetail_progress")
    parent.root:addChild(page.root)
    local adapter=modules("HeroProgressUIAdapter")
    local function get(key) return page:getUIByName(key) end
    local function status(text)
        get("Label_full"):setVisible(text~=nil)
        get("Label_full"):setText(text or "")
    end
    local function currentAttributes()
        if not attributes or type(hero.attributes)~="table" then return end
        local reader=environment.databaseManager.affixReader
        for i=1,4 do
            local value=hero.attributes.values[i]
            local name,current=get("Label_attrName"..i),get("Label_attr"..i)
            name:setText(reader:getName(value.key))
            current:setText(value.current)
            require("scripts/hero_attributes").fitLabel(name,current)
            name:setVisible(true)
            current:setVisible(true)
        end
    end
    local pending,ready
    local function submit()
        if not active() or pending then return end
        if not ready then notify("Chưa đủ điều kiện tiến cấp."); return end
        pending=true
        local function failed() pending=false; if active() then notify("Chưa xác nhận tiến cấp. Hãy tải lại hồ sơ.") end end
        host.request("beginEvolveHero",{hero.id,ready.ruleId,ready.revision,ready.configRevision},
            "(Ljava/lang/String;ILjava/lang/String;Ljava/lang/String;)Z",function(code)
                pending=false
                if not active() then return end
                if code=="ok" then ready=nil; refresh()
                else
                    if code=="stale_profile" or code=="catalog_changed" then ready=nil end
                    notify(reasons[code] or "Máy chủ chưa xác nhận tiến cấp.")
                end
            end,failed)
    end
    local binding={onButtonProgress=submit,onButtonProgressAuto=unavailable,heroInfo={htid=hero.templateId}}
    for i=1,3 do
        local touch=adapter["onTouchSlot"..i]
        binding["onTouchSlot"..i]=function(self)
            if not active() or pending or not self.progress_record then return end
            touch(self)
        end
    end
    page:addEvent(adapter.createEventTable(binding))
    page:addTouchBeginSoundMap(adapter.createTabSound())
    get("Button_auto"):setVisible(true)
    get("Panel_attr_after"):setVisible(false)
    get("Label_levelBefore"):setText(tostring(hero.evolve or 0))
    get("Label_levelAfter"):setText("")
    for _,key in ipairs({"Image_giftUnlock","Panel_herogift","Label_waste","Label_wasteValue","Image_silver"}) do
        get(key):setVisible(false)
    end
    for i=1,4 do
        for _,key in ipairs({"Label_attrName","Label_attr","Label_attrAdd"}) do get(key..i):setVisible(false) end
    end
    for i=1,3 do
        get("Image_frame"..i):setTouchEnabled(false)
        for _,key in ipairs({"Image_frame","Image_plus","Label_num","Label_name"}) do get(key..i):setVisible(false) end
    end
    local function render(view,readOnly)
        local expected
        if readOnly then
            if type(hero.attributes)=="table" then assert(view.revision==hero.attributes.ownerRevision) end
            local step=(hero.evolve or 0)+1
            expected=rule(hero.templateId,record,step,positive(ids(record)[step]))
            local materials={}
            for i=1,3 do
                local cost=({expected.item,expected.hero,expected.extra})[i]
                if cost then
                    local count=data.material(view,hero,cost.templateId,i==2)
                    materials[#materials+1]={slot=i,templateId=cost.templateId,required=cost.count,
                        held=count.held,owned=count.owned,table=i==2 and "hero" or assert(data.itemTable(cost.templateId))}
                end
            end
            view={step=step,copper=expected.copper,materials=materials}
        else expected=verify(hero,record,view) end
        local amounts={}
        local localRow={progress_item_cost={},progress_hero_cost={},progress_new_item_id={}}
        local state={progress_record=localRow,isProtagonist=hero.isMain,label_name2=get("Label_name2"),
            label_cost=get("Label_wasteValue"),label_waste=get("Label_waste"),image_silver=get("Image_silver")}
        state.label_waste_x,state.label_waste_y=state.label_waste:getPosition()
        for i=1,3 do
            state["label_num"..i]=get("Label_num"..i)
            state["image_plus"..i]=get("Image_plus"..i)
            state["slot_"..i]={_ui=get("Image_frame"..i)}
        end
        for _,m in ipairs(view.materials) do
            local i=m.slot
            local slot=state["slot_"..i]
            local row,path,quality,icon
            if i==2 then
                row=data.row("hero","hero",m.templateId)
                path=require("scripts/hero_portraits")[row.head_pic]
                assert(path and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
                icon=heroBadge(m.templateId,row)
                localRow.progress_hero_cost[1]={m.templateId,m.required}
            else
                local kind=m.table
                assert(kind=="item_normal" or kind=="item_direct" or kind=="item_randgift" or kind=="item_godarm_gem")
                row=data.row(kind=="item_normal" and kind or "item",kind,m.templateId)
                assert(row.small_pic:match("^item/[%w_.-]+$"))
                path="gameImage/icon/"..row.small_pic..".png"
                quality=tonumber(row.quality)
                local list=i==3 and not expected.mainOnly and localRow.progress_new_item_id or localRow.progress_item_cost
                list[i==3 and expected.mainOnly and 2 or 1]={m.templateId,m.required}
                assert(modules("BaseItemIcon").ColorMap[quality] and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
                icon=setmetatable({},{__index=modules("BaseItemIcon")})
                icon:ctor()
                icon:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=m.templateId,num=1},80)
                icon.lblIconNum:setVisible(false)
            end
            slot._ui:addChild(icon.root)
            slot._ui:setVisible(true)
            slot._icon=icon
            slot.setIconOpacity=modules(i==2 and "HeroProgressHeroSlot" or "HeroProgressItemSlot").setIconOpacity
            state["label_num"..i]:setVisible(true)
            amounts[m.templateId]=tonumber(m.held)
        end
        local function held(_,id) return amounts[id] end
        environment.mainData.bagData={getNumByTempId=held}
        environment.mainData.herosData={getProgressHeroNum=held}
        adapter.onBagChange(state)
        for _,m in ipairs(view.materials) do state["label_num"..m.slot]:setText(m.held.."/"..m.required) end
        get("Label_levelAfter"):setText(tostring(view.step))
        state.label_waste:setVisible(true)
        adapter.updateCopper(state,view.copper)
        if readOnly then pcall(currentAttributes)
        elseif attributes then pcall(attributes.progress,page,view) end
        -- The three material frames also live under Panel_attr_after.
        -- Keep them reachable even without a numeric attribute preview.
        for i=1,4 do get("Image_point"..i):setVisible(get("Label_attrAdd"..i):isVisible()) end
        get("Panel_attr_after"):setVisible(true)
        for _,m in ipairs(view.materials) do
            local heroCost=m.slot==2
            sources[m.templateId]={kind=heroCost and "hero" or "item",table=m.table,
                owned=m.owned or (not heroCost and m.held or nil)}
            get("Image_frame"..m.slot):setTouchEnabled(true)
        end
        binding.progress_record=localRow
        if hero.level<expected.requiredLevel then
            status(string.format(lang("heroFormation_14"),expected.requiredLevel))
            get("Label_full"):setColor(ccc3(0xdc,0x37,0x37))
        elseif readOnly then status(reasons.evolution_unverified)
        elseif view.eligible==true then ready=view; status(nil)
        else status(reasons[view.reason] or "Chưa đủ điều kiện tiến cấp.") end
    end
    if type(record.progress_id)~="string" then status(reasons.evolution_unverified); return page end
    local level=hero.evolve or 0
    if level>=#ids(record) then
        status(lang("heroFormation_15"))
        get("Label_full"):setColor(ccc3(0xce,0xba,0xad))
        pcall(currentAttributes)
        return page
    end
    local shown,why=pcall(nextGift,get,record,level,adapter,environment)
    if not shown and host.log then host.log("Next evolution gift: "..tostring(why)) end
    status("Đang kiểm tra nguyên liệu…")
    local function failed()
        if active() then status(reasons.evolution_unverified) end
    end
    host.request("beginEvolutionRead",{hero.id},"(Ljava/lang/String;)Z",function(code)
        if not active() then return end
        if code~="ok" and code~="materials_only" then failed(); return end
        local ok=pcall(render,decode("evolutionQuote"),code=="materials_only")
        if not ok then ready=nil; status("Dữ liệu tiến cấp chưa khớp với client.") end
    end,failed)
    return page
end

return evolution
