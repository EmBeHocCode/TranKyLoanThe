local directory = "/sdcard/Android/data/vn.trankyloan.the.offline.nativeui/files/dev_updates/"

local function collect(database)
    local config = require("scripts/client_data")
    local rows = {}
    for _, id in ipairs(config.ids(database, database)) do
        local row = config.row(database, database, id)
        row.id = id
        rows[#rows + 1] = row
    end
    return rows
end

-- Explicit local Dev request only. The native reader returns strings. Project
-- numeric gameplay fields, never entire rows or any player/session state.
local function number(value)
    local n = tonumber(value)
    assert(n and n >= 1 and n <= 2147483647 and n == math.floor(n), "Invalid gameplay field")
    return n
end

local function placement(data)
    local config=data.row("current_config","current_config",1)
    local expected={[2]=true,[3]=true,[5]=true,[6]=true,[8]=true,[9]=true}
    local active,seen={},{}
    assert(number(config.max_hero)==6)
    for _,entry in ipairs(data.fields(config.arrangement,",")) do
        local level,pos=entry:match("^(%d+)|(%d+)$")
        pos=number(pos)
        assert(number(level) and not seen[pos] and pos<=9)
        seen[pos]=true
        -- FormationData.attack_sep_list exposes only the six playable cells.
        -- Retain the complete input in fieldObservations for independent review.
        if expected[pos] then
            active[#active+1]=entry
            expected[pos]=nil
        end
    end
    assert(not next(expected))
    return {arrangement=table.concat(active,","),max_hero=config.max_hero}
end

local function levels(data)
    local config = data.row("current_config", "current_config", 1)
    local function list(value, size)
        local parts = data.fields((value:gsub(",", "|")), "|")
        assert(#parts == size)
        for i, part in ipairs(parts) do
            local n = tonumber(part)
            assert(n and n == math.floor(n))
            parts[i] = n
        end
        return parts
    end
    local limits = data.row("level_limit","level_limit",1)
    local result = {factor=list(limits.hero_lv_factor,3), itemExp={}, heroCurves={}, curves={}}
    if tonumber(config.current_version_lv_limit) then
        result.playerLevelLimit=number(config.current_version_lv_limit)
    end
    for _, id in ipairs(list(config.exp_item,4)) do
        local kind = id > 10000 and id <= 20000 and "item_normal"
            or id > 20000 and id <= 30000 and "item_direct"
            or id > 30000 and id <= 40000 and "item_randgift"
            or id > 1100000 and id <= 1200000 and "item_godarm_gem"
        assert(kind and not result.itemExp[tostring(id)])
        local row = data.row(kind == "item_normal" and kind or "item",kind,id)
        result.itemExp[tostring(id)] = number(row.hero_provide_exp)
    end
    return result
end

local function addCurve(data,rules,id,hero)
    local curve=number(hero.exp_id)
    local key=tostring(curve)
    if not rules.curves[key] then
        local row=data.row("level_up_exp","level_up_exp",curve)
        local values={0}
        local last=0
        for name,value in pairs(row) do
            local index=tonumber(name:match("^exp_(%d+)$"))
            if index and value~="" then
                values[index+1]=value=="0" and 0 or number(value)
                last=math.max(last,index)
            end
        end
        assert(last>=1)
        for i=1,last+1 do assert(values[i]) end
        rules.curves[key]=values
    end
    rules.heroCurves[tostring(id)]=curve
end

-- Numeric observations only. A display interval is not a drop table.
local function recruitment(data)
    local function nonnegative(value)
        return value=="0" and 0 or number(value)
    end
    local function entries(row,methods,key)
        assert(methods[key]=="array" or methods[key]=="array2" or methods[key]=="array_2")
        local records={}
        for _,entry in ipairs(data.fields((row[key]:gsub("~",",")),",")) do
            local values=data.fields(entry,"|")
            assert(#values>=2 and values[2]~="")
            records[#records+1]=values
        end
        return records
    end
    local ids=data.ids("vip","vip",'vip_level = "0"')
    assert(#ids==1)
    local methods,limits={},{}
    local vip=data.row("vip","vip",ids[1],methods)
    for _,pair in ipairs(entries(vip,methods,"raffle_free_limit")) do
        local id=number(pair[1])
        assert(not limits[id])
        limits[id]=nonnegative(pair[2])
    end
    local rules={vipLevel=0,vipId=ids[1],cooldownReduction=nonnegative(vip.free_raffle_cd_release),pools={}}
    local function price(id,row,types)
        local function material(field)
            if row[field]=="" then return nil end
            local options=entries(row,types,field)
            -- Do not infer how a list of alternatives is settled.
            assert(#options==1)
            local pair=options[1]
            assert(#pair==2 or #pair==3)
            return {templateId=number(pair[#pair-1]),quantity=number(pair[#pair])}
        end
        local single={item=material("raffle_item"),token=material("raffle_cost_token")}
        local multi={item=material("multi_raffle_item"),token=material("multi_raffle_cost_token")}
        assert(single.item and multi.item)
        local discounted=false
        if id==2 and multi.token then
            assert(vip.open_first_pick=="0" or vip.open_first_pick=="1")
            discounted=vip.open_first_pick=="1"
            if discounted then multi.firstToken=assert(material("first_ten_token")) end
        end
        return {poolId=id,single=single,multi=multi,firstDiscount=discounted}
    end
    for id=1,2 do
        local types,intervals,seen={},{},{}
        local row=data.row("raffle","raffle",id,types)
        for _,pair in ipairs(entries(row,types,"count_drop")) do
            local n=number(pair[1])
            assert(not seen[n])
            seen[n]=true
            intervals[#intervals+1]=n
        end
        local multi=number(row.multi_raffle_number)
        assert(#intervals>0 and multi>1 and limits[id])
        -- RaffleData.getRaffleFreeTimeCD and getRaffleFreeRecoveryTime return
        -- zero for empty DB values. Reject absent fields or malformed numbers.
        rules.pools[id]={id=id,freeLimit=limits[id],cooldown=row.free_raffle_cd=="" and 0 or nonnegative(row.free_raffle_cd),
            recovery=row.free_raffle_recovery=="" and 0 or nonnegative(row.free_raffle_recovery),baseCount=nonnegative(row.base_count),
            multiCount=multi,intervals=intervals}
        local ok,observed=pcall(price,id,row,types)
        if ok then
            rules.costs=rules.costs or {}
            rules.costs[#rules.costs+1]=observed
        end
    end
    return rules
end

local function bags(data)
    -- VipReader._getIdByVipLevel uses vip_level, not a fixed row offset.
    local ids = data.ids("vip","vip",'vip_level = "0"')
    assert(#ids==1)
    local vip = data.row("vip","vip",ids[1])
    local function nonnegative(value)
        local n = tonumber(value)
        assert(n and n>=0 and n<=2147483647 and n==math.floor(n))
        return n
    end
    local result = {vipLevel=0,vipId=ids[1],rules={}}
    for id, key in ipairs({"increase_hero_storage","increase_arm_storage"}) do
        local row = data.row("bag","bag",id)
        local rule = {id=id,base=number(row.base_bag_storage),step=number(row.buy_storage),
            limit=nonnegative(row.buy_storage_limit),vipBonus=nonnegative(vip[key]),prices={}}
        local last=0
        for _, encoded in ipairs(data.fields(row.buy_storage_price,",")) do
            local pair=data.fields(encoded,"|")
            local bound=number(pair[1])
            assert(#pair==2 and bound>last)
            rule.prices[#rule.prices+1]={["until"]=bound,gold=nonnegative(pair[2])}
            last=bound
        end
        assert(last>=rule.limit)
        result.rules[id]=rule
    end
    return result
end

local function growth(data)
    local activity=data.row("activity","activity",2)
    local cutoff=data.row("current_config","current_config",1).activity_decollate_time
    assert(type(cutoff)=="string" and (cutoff=="" or (#cutoff==14 and cutoff:match("^%d+$"))))
    local result={nodeId=number(activity.function_node_id),cutoff=cutoff,rows={}}
    local seen={}
    local function prizes(raw,recycling)
        local rewards={}
        for _, encoded in ipairs(data.fields(raw,",")) do
            local tuple=data.fields(encoded,"|")
            assert(#tuple==3)
            local prize={type=number(tuple[1]),templateId=tuple[2]=="0" and 0 or number(tuple[2]),amount=number(tuple[3])}
            if recycling then
                assert(prize.type==1 or prize.type==2 or prize.type==14 or prize.type==4)
            elseif prize.type==35 and not seen[prize.templateId] then
                seen[prize.templateId]=true
                local ok,frame=pcall(data.row,"avatar_box","avatar_box",prize.templateId)
                if ok and tonumber(frame.avatar_box_class)==3 then
                    local rule={id=prize.templateId,frameClass=3}
                    local valid,recycle=pcall(prizes,frame.recycle_item,true)
                    if valid then rule.recycle=recycle end
                    result.activityFrames=result.activityFrames or {}
                    table.insert(result.activityFrames,rule)
                end
            end
            if prize.type==5 then prize.prototypeId=number(data.row("hero","hero",prize.templateId).prototype) end
            rewards[#rewards+1]=prize
        end
        assert(#rewards>0)
        return rewards
    end
    for _, id in ipairs(data.ids("activity","activity_grow_up")) do
        local row=data.row("activity","activity_grow_up",id)
        local tier={id=id,level=number(row.lv),openLevel=row.open_lv=="0" and 0 or number(row.open_lv),
            reward=prizes(row.reward)}
        if cutoff~="" then tier.rewardAfter=prizes(row.reward_after) end
        result.rows[#result.rows+1]=tier
    end
    assert(#result.rows==24)
    return result
end

-- Follow only referenced boxes. Retain each source even when multiple routes
-- reach the same template. Evidence cannot enable directUse or a random drop.
local function traceBoxes(data,result)
    local queue,seen,rows,observed,random,unreadable={},{},{},{},{},{}
    local function link(id,origin)
        local kind=data.itemTable(id)
        if kind~="item_direct" and kind~="item_randgift" then return end
        if not seen[id] then
            seen[id]={templateId=id,kind=kind,sources={}}
            queue[#queue+1]=seen[id]
        end
        local sources=seen[id].sources
        sources[#sources+1]=origin
    end
    local function candidate(node)
        local id=node.templateId
        local record=data.row("item",node.kind,id)
        local gates={}
        for _,key in ipairs({"level","user_level_max","use_level_min","use_level_max","select_max_num","daily_limit","delay_day","link_target_id",
            "limit_use","use_max_type","new_year_id","use_bag_ids","require_ids","time"}) do
            local value=record[key]
            if value and value~="" then
                local n=tonumber(value)
                gates[key]=n and n>=0 and n<=2147483647 and n==math.floor(n) and n or true
            end
        end
        node.gates=gates
        if node.kind=="item_randgift" then
            random[#random+1]=node
            if gates.require_ids and gates.require_ids~=0 then
                local requirements={}
                for _,pair in ipairs(data.fields(record.require_ids,",")) do
                    local values=data.fields(pair,"|")
                    assert(#values==2)
                    requirements[#requirements+1]={templateId=number(values[1]),amount=number(values[2])}
                end
                node.requirements=requirements
            end
            return
        end
        local choice=record.choose and record.choose~="" and record.choose~="0" or false
        node.choice=choice
        observed[#observed+1]=node
        if not choice then return end
        local row={templateId=id,bagInputLimit=number(data.row("current_config","current_config",1).bag_inputLimit),
            rewards={},gates=gates}
        for _,t in ipairs(require("scripts/item_choice").tuples(record)) do
            local reward={type=t[1],templateId=t[2],amount=t[3]}
            if t[1]==5 then reward.prototypeId=number(data.row("hero","hero",t[2]).prototype) end
            row.rewards[#row.rewards+1]=reward
        end
        rows[#rows+1]=row
        for index,p in ipairs(row.rewards) do
            if p.type==4 then link(p.templateId,{kind="choice",id=id,index=index-1}) end
        end
    end
    for _,tier in ipairs(result.growth and result.growth.rows or {}) do
        for variant,bundle in ipairs({tier.reward,tier.rewardAfter}) do
            for _,p in ipairs(bundle) do
                if p.type==4 then link(p.templateId,{kind="growth",id=tier.id,after=variant==2}) end
            end
        end
    end
    for _,m in ipairs(result.campaign and result.campaign.milestones or {}) do
        link(m.itemId,{kind="campaign",id=m.chapters})
    end
    for _,recipe in ipairs(result.fragments or {}) do
        if recipe.kind=="item" then link(recipe.targetId,{kind="fragment",id=recipe.sourceId}) end
    end
    -- Iterative walk handles cycles without recursion. Each ID is read once.
    local cursor,skipped=1,0
    while cursor<=#queue do
        local node=queue[cursor]
        if not pcall(candidate,node) then
            if node.kind=="item_direct" then skipped=skipped+1 end
            node.incomplete=true
            unreadable[#unreadable+1]={templateId=node.templateId,sources=node.sources}
        end
        cursor=cursor+1
    end
    if #rows>0 then result.choiceCandidates=rows end
    if #observed>0 then result.directObservations=observed end
    if #random>0 then result.randomObservations=random end
    if #unreadable>0 then result.incompleteBoxes=unreadable end
    result.choiceSkipped=skipped
end

local function selected(folder,nonce,name,data)
    local marker=io.open(folder..name..".request","rb")
    if not marker then return end
    local text=marker:read(3073) or ""
    marker:close()
    local key,ids=text:match("^([a-f0-9]+)\n([%d,]+)$")
    if key~=nonce or #text>3072 then return end
    local ok,value,extra,observe=pcall(function() return require("scripts/dev/"..name)(data,ids) end)
    if ok then return value,nil,extra,observe end
    return nil,true
end

local function project(folder)
    local request = io.open(folder .. "gameplay_catalog.request", "rb")
    if not request then return end
    local nonce = request:read(33)
    request:close()
    if not nonce or #nonce ~= 32 or not nonce:match("^[a-f0-9]+$") then return end
    local target = folder .. "gameplay-catalog-" .. nonce .. ".json"
    for _, path in ipairs({target,target .. ".tmp"}) do
        local previous = io.open(path,"rb")
        if previous then previous:close(); return end
    end
    local data = require("scripts/client_data")
    local result = {version=require("scripts/version").script}
    assert(result.version == "1.4.4199")
    -- Field diagnostics only for an explicit Dev export. Do not return native
    -- errors, arbitrary columns, text labels, or any account state.
    local inspection={}
    local function inspect(key,db,kind,id,allowed)
        local methods,values={},{}
        local ok,row=pcall(data.row,db,kind,id,methods)
        if not ok or type(row)~="table" then return end
        for _,field in ipairs(allowed) do
            local raw=row[field]
            local numeric=type(raw)=="string" and #raw<=512 and raw:match("^[%d|,;~%.%-]*$")
            local method=methods[field]
            values[field]={present=raw~=nil,numeric=numeric or nil,
                format=type(method)=="string" and method:match("^[%a_0-9]+$") or nil}
        end
        inspection[key]=values
    end
    inspect("formation","current_config","current_config",1,{"max_hero","arrangement","sweep_item"})
    inspect("vip","vip","vip",1000,{"raffle_free_limit","free_raffle_cd_release","open_first_pick"})
    for id=1,2 do
        inspect("raffle"..id,"raffle","raffle",id,{"free_raffle_cd","free_raffle_recovery",
            "base_count","multi_raffle_number","count_drop","raffle_item","raffle_cost_token",
            "multi_raffle_item","multi_raffle_cost_token","first_ten_token"})
    end
    result.fieldObservations=inspection
    local found,fields=pcall(placement,data)
    if found then result.lineupObservation=fields else result.lineupUnavailable=true end
    local skillJson,missing,damage,observe=selected(folder,nonce,"battle_skills",data)
    if damage==false then result.battleDamageUnavailable=true
    elseif damage then result.battleDamage=damage end
    result.battleSkillsUnavailable=missing
    result.campaignOpponents,result.campaignOpponentsUnavailable=selected(folder,nonce,"campaign_opponents",data)
    -- The larger stage projection needs a separate opt-in for the same request.
    local opt=io.open(folder.."campaign_catalog.request","rb")
    if opt then
        local match=opt:read(33)==nonce
        opt:close()
        if match then
            local ok,rules=pcall(require("scripts/campaign").project)
            if ok then result.campaign=rules else result.campaignUnavailable=true end
        end
    end
    local hasBags, bagRules = pcall(bags,data)
    local hasRecruitment, counters=pcall(recruitment,data)
    if hasRecruitment then result.recruitment=counters else result.recruitmentUnavailable=true end
    local salesOk,sales=pcall(require("scripts/item_sales").project,data)
    local boxesOk,observations=pcall(require("scripts/item_boxes").project,data)
    if boxesOk then result.oneClickObservations=observations else result.oneClickUnavailable=true end
    if salesOk then result.itemSales=sales else result.itemSalesUnavailable=true end
    if hasBags then result.bags=bagRules else result.bagsUnavailable=true end
    local hasGrowth, tiers=pcall(growth,data)
    if hasGrowth then result.growth=tiers else result.growthUnavailable=true end
    local heroes, targets = {}, {}
    local linked = pcall(function()
        local ids = data.ids("item","item_soul")
        assert(#ids==160)
        for _, id in ipairs(ids) do
            local tid = number(data.row("item","item_soul",id).composit_hero_id)
            targets[#targets+1]={id=id,tid=tid}
            heroes[tid] = heroes[tid] or data.row("hero","hero",tid)
        end
    end)
    -- Keep each source family atomic. Missing recipes must not suppress
    -- independent families or an otherwise complete EXP projection.
    local fragments, groups = {}, {}
    local function family(kind, expected, collect)
        local rows = {}
        if not pcall(collect,rows) or #rows~=expected then
            result[kind.."FragmentsUnavailable"]=true
            return
        end
        groups[#groups+1]=kind
        for _, row in ipairs(rows) do fragments[#fragments+1]=row end
    end
    family("hero",160,function(rows)
        assert(linked)
        for _, link in ipairs(targets) do
            local hero=heroes[link.tid]
            rows[#rows+1]={sourceId=link.id,kind="hero",targetId=link.tid,
                required=number(hero.frag_count),prototypeId=number(hero.prototype)}
        end
    end)
    family("equipment",52,function(rows)
        for _, id in ipairs(data.ids("item","item_fragment")) do
            local row=data.row("item","item_fragment",id)
            rows[#rows+1]={sourceId=id,kind="equipment",
                targetId=number(row.composit_id),required=number(row.frag_count)}
        end
    end)
    family("item",50,function(rows)
        for _, id in ipairs(data.ids("item_normal","item_normal","type = '12'")) do
            local row=data.row("item_normal","item_normal",id)
            rows[#rows+1]={sourceId=id,kind="item",
                targetId=number(row.composite_after),required=number(row.composite_number)}
        end
    end)
    if #groups>0 then result.fragments,result.fragmentGroups=fragments,groups
    else result.fragmentsUnavailable=true end
    traceBoxes(data,result)
    local attributes=require("scripts/hero_attributes")
    local hasAttributes,projection=pcall(attributes.interface)
    local unionRows,unionLinks,observed={},{},{}
    local gear,arms = {},{}
    local reinforcement=require("scripts/equipment_detail")
    local prices={templateCurves={},curves={}}
    local haveLimits,limits=pcall(reinforcement.limits)
    local refine=require("scripts/equipment_refinement")
    local haveRefine,refineRules=pcall(refine.catalog)
    local hasGear = pcall(function()
        for _, id in ipairs(data.ids("item","item_arm")) do
            local row = data.row("item","item_arm",id)
            if not inspection.equipment then
                inspect("equipment","item","item_arm",id,{"type","if_exp","if_not_equip","en_id","if_progress"})
            end
            local kind, exp, blocked = tonumber(row.type), tonumber(row.if_exp), tonumber(row.if_not_equip)
            -- BagData.getArmsByType uses type alone for standard arms. The
            -- optional exclusion flags apply to other categories. Do not
            -- interpret malformed or partially supplied flags as permission.
            if row.if_exp==nil and row.if_not_equip==nil then exp,blocked=0,0 end
            if kind and kind >= 1 and kind <= 4 and (exp==0 or exp==1) and (blocked==0 or blocked==1) then
                gear[#gear+1] = {templateId=id,type=kind,ifExp=exp,ifNotEquip=blocked}
                if haveLimits and exp==0 and blocked==0 and tonumber(row.en_id) then
                    local ok=pcall(function()
                        local key=tostring(number(row.en_id))
                        prices.curves[key]=prices.curves[key] or reinforcement.prices(tonumber(key))
                        prices.templateCurves[tostring(id)]=tonumber(key)
                    end)
                    if not ok then result.reinforcementSkipped=(result.reinforcementSkipped or 0)+1 end
                end
                if hasAttributes and exp==0 and blocked==0 then
                    local valid,factors=pcall(attributes.arm,row)
                    if valid then arms[tostring(id)]=factors
                    else result.armAttributeSkipped=(result.armAttributeSkipped or 0)+1 end
                end
                if haveRefine and exp==0 and blocked==0 and tonumber(row.if_progress)==1 then
                    if not pcall(refine.add,refineRules,id,row) then
                        result.refinementSkipped=(result.refinementSkipped or 0)+1
                    end
                end
            end
        end
    end)
    if hasGear and #gear > 0 then result.equipment = gear else result.equipmentUnavailable=true end
    if hasGear and haveRefine and next(refineRules.arms) then result.refinement=refineRules
    else result.refinementUnavailable=true end
    if hasGear and next(prices.templateCurves) then
        prices.factor=limits
        result.reinforcement=prices
    else result.reinforcementUnavailable=true end
    -- A hero can be obtained without a soul recipe. Share the existing indexed
    -- hero walk with evolution and attributes, keeping only numeric EXP data.
    local hasLevels,rules=pcall(levels,data)
    local evolution=require("scripts/hero_evolution")
    local staged,skipped,attacks={},0,{}
    local complete=pcall(function()
        for _,tid in ipairs(data.ids("hero","hero")) do
            local found,row=pcall(function() return heroes[tid] or data.row("hero","hero",tid) end)
            if observe and found then
                local ok,entry=pcall(observe,tid,row)
                if not ok then result.heroAttackSkipped=(result.heroAttackSkipped or 0)+1
                elseif entry then attacks[#attacks+1]=entry end
            end
            if hasLevels and (not found or not pcall(addCurve,data,rules,tid,row)) then
                result.levelSkipped=(result.levelSkipped or 0)+1
            end
            if found and hasAttributes then
                local ok,factors=pcall(attributes.project,row)
                if ok then
                    projection.heroes[tostring(tid)]=factors
                    local valid,links=pcall(attributes.unions,row,unionRows)
                    if valid and links then
                        unionLinks[tostring(tid)]=links
                        for _,id in ipairs(links) do observed[tostring(id)]=unionRows[tostring(id)] end
                    elseif not valid then result.unionSkipped=(result.unionSkipped or 0)+1 end
                else result.attributeSkipped=(result.attributeSkipped or 0)+1 end
            end
            local valid,rows=false,nil
            if found then valid,rows=pcall(evolution.project,tid,row) end
            if valid then
                for _,row in ipairs(rows) do staged[#staged+1]=row end
            else skipped=skipped+1 end
        end
    end)
    if complete and #attacks>0 then result.heroAttackObservations=attacks end
    if complete and hasLevels and next(rules.heroCurves) then result.levels=rules
    else result.levelsUnavailable=true end
    if complete and #staged>0 then
        result.evolution,result.evolutionSkipped=staged,skipped
    else result.evolutionUnavailable=true end
    if complete and hasAttributes and next(projection.heroes) then
        if next(unionLinks) then result.unionObservations={heroes=unionLinks,unions=observed} end
        if hasGear and next(arms) then projection.arms=arms end
        result.attributes=projection
    else result.attributesUnavailable=true end
    if not (skillJson or result.recruitment or result.oneClickObservations or result.itemSales or result.campaignOpponents or result.campaign or result.fragments or result.bags or result.equipment or result.levels or result.growth or result.evolution or result.attributes) then
        result.error="no_verified_numeric_groups"
    end
    local payload = (cjson or require("cjson")).encode(result)
    if skillJson then
        assert(payload:sub(1,1)=="{" and payload:sub(-1)=="}")
        payload=payload:sub(1,-2)..',"battleSkills":'..skillJson..'}'
    end
    local output = assert(io.open(target .. ".tmp","wb"))
    assert(output:write(payload))
    assert(output:close())
    assert(os.rename(target .. ".tmp",target))
end

-- ShopManager.openShopById(SHOP_TYPE_SOUL) and BaseShopView._initTitle.
-- Keep this optional observation separate from the shop 8 pricing projection.
-- No wares or live store state are inferred from the static presentation.
local function heroShop(data)
    local result={tables={},missing={}}
    local function missing(key) result.missing[#result.missing+1]=key end
    local function read(db,name,key,fields)
        local ok,row=pcall(function()
            local id=number(key)
            local raw=data.row(db,name,id)
            assert(tonumber(raw.id)==id)
            local out={id=id}
            for field in fields:gmatch("%S+") do
                local value=raw[field]
                if value and value~="" then
                    assert(type(value)=="string" and #value<=2048)
                    out[field]=value
                end
            end
            return out
        end)
        if not ok then missing(name); return end
        result.tables[name]={row}
        return row
    end
    local shop=read("shop","shop_config",3,"shop_type shop_link_target_id function_node_id title_word talk "..
        "picture_id sound_id if_refresh if_auto_refresh refresh_time freeNum_upper_limit consume_res_id")
    if shop then
        if not shop.title_word then missing("shop_config/3/title_word") end
        if shop.function_node_id and shop.function_node_id~="156" then
            read("function_node","function_node",shop.function_node_id,
                "require_lv require_strongh_id require_mission_id vip is_open")
        end
        local pic=read("picture_offset","picture_offset",shop.picture_id,"pic_id pic_offset pic_flip scale centre_offset")
        if pic and (not pic.pic_id or not pic.pic_offset) then missing("picture_offset/fields") end
    end
    read("current_config","current_config",1,
        "copy_interval shop_multi_refresh_level shop_shortcutBuy_vip shop_shortcutBuy_lv shop_lower_limit shop_default_num")
    -- Preserve empty slots separately from absent columns in this help page.
    local ok,page=pcall(data.row,"common","introduction",45)
    local count=ok and type(page)=="table" and tonumber(page.total_num)
    if count and count>0 and count<=100 and count%1==0 and tonumber(page.id)==45 then
        local help={id=45,total_num=count}
        for i=1,count do
            local key="introduction_"..i
            if type(page[key])=="string" then help[key]=page[key] else missing("introduction/45/"..key) end
        end
        result.tables.introduction={help}
    else missing("introduction/45") end
    return result
end

-- Local, explicit observation only. No path, SQL, or field names come from the request.
local function appearance(folder)
    local request=io.open(folder.."appearance_catalog.request","rb")
    if not request then return end
    local nonce=request:read(33)
    request:close()
    if not nonce or #nonce~=32 or not nonce:match("^[a-f0-9]+$") then return end
    local target=folder.."appearance-catalog-"..nonce..".json"
    for _,path in ipairs({target,target..".tmp"}) do
        local old=io.open(path,"rb")
        if old then old:close(); return end
    end
    local data=require("scripts/client_data")
    local result={version=require("scripts/version").script,tables={},missing={}}
    assert(result.version=="1.4.4199")
    local sources={
        fashion={"fashion","fashion_book","fashion_book_point"},
        dress_hero={"dress_hero","dress_herobook","dress_heroStory_book","dress_herobook_point"},
        player_title={"player_title","hero_title","hero_title_lvUp","hero_title_config",
            "title_collection_config","achievement_playerTitle"},
        avatar_box={"avatar_box"},skin={"heroSkin_config"},hero_model={"hero_model"},
        spine={"spine","spine_lh","spine_effect"},
        brightBook={"bright_book_attr","bright_book_gift","bright_book_map","bright_book_tab"},
        activity_yuanxiao={"activity_yuanxiao_big"},
        hero={"hero"},item_normal={"item_normal"},item={"item_direct","item_fragment","item_virtual"},
        current_config={"current_config"}
    }
    local spineFields={
        json=true,atlas=true,scale=true,effect=true,autio=true,lihui_bg=true,reversal=true,
        spine_id=true,png_name=true,png_pos=true,effect_id=true,json_name=true,atlas_name=true,
        effect_name=true,offset=true,opacity=true,flip=true,anchor_offset=true,layer=true
    }
    local function selectRows(db,name)
        local rows={}
        for _,id in ipairs(data.ids(db,name,nil,db=="hero_model")) do
            local raw=data.row(db,name,id)
            local row={id=id}
            for key,value in pairs(raw) do
                local k=key:lower()
                if key~="id" and value~="" and key:match("^[%w_]+$") and
                    not k:find("url") and not k:find("token") and not k:find("password") and
                    not k:find("secret") and not k:find("private") and not k:find("babeltime") and
                    (db~="spine" or spineFields[k]) and
                    (db~="activity_yuanxiao" or k=="item_id" or k=="quality" or k=="name" or k=="pic") and
                    (db~="current_config" or k:find("dress") or k:find("fashion") or k:find("skin") or
                        k:find("title") or k:find("avatar") or k:find("upgrade_limit") or
                        k=="male_hero_protagonist" or k=="female_hero_protagonist" or
                        k=="shop_buy_limit" or k=="shop_gold_buy_limit" or k=="shop_multi_refresh" or
                        k=="shop_multi_refresh_level" or k=="stamia_recover_limit" or k=="stamia_recovertime" or k=="bag_inputlimit" or
                        k=="quicken_multiple_max" or k=="quicken_gear_num" or k=="quicken_begin_level" or
                        k=="button_show_pre_level" or k=="pill_open_level" or k=="awake_open_lv") and
                    (db~="hero" or k:find("dress") or k:find("skin") or k:find("motion") or
                        k:find("model") or k:find("pic") or k:find("spine") or k:find("effect") or
                        k:find("transform") or k:find("open") or k:find("atk") or k=="name" or
                        k=="awake_lh_id" or k=="hero_ids" or k=="sex" or k=="prototype" or k=="init_quality" or k=="lh_id" or k=="qualification") then
                    row[key]=value
                end
            end
            rows[#rows+1]=row
        end
        return rows
    end
    for db,names in pairs(sources) do
        for _,name in ipairs(names) do
            local ok,rows=pcall(selectRows,db,name)
            if ok then result.tables[name]=rows else result.missing[#result.missing+1]=name end
        end
    end
    -- Capture only the item shop and links used by the empty item bag.
    local function projection(db,name,id,fields)
        local value=data.row(db,name,id)
        local out={id=id}
        for key in fields:gmatch("%S+") do
            if value[key] and value[key]~="" then out[key]=value[key] end
        end
        return out
    end
    local ok=pcall(function()
        local bag=projection("bag","bag",4,"link")
        result.tables.bag={bag}
        local links={}
        for id in (bag.link or ""):gmatch("%d+") do
            links[#links+1]=projection("link_config","link_config",tonumber(id),"name link_type link_id icon function_node")
        end
        result.tables.link_config=links
    end)
    if not ok then table.insert(result.missing,"bag/4/links") end
    ok=pcall(function()
        result.tables.shop_config={projection("shop","shop_config",8,"function_node_id refresh_time")}
        local items={}
        for _,id in ipairs(data.ids("shop","gold_ware")) do
            local row=projection("shop","gold_ware",id,
                "item_id_num item_price need_item ware_type ware_limit ware_buy_limit vip_buy_increase increase_array sale_array")
            if (row.item_id_num or ""):match("^4|2210[1-4]|%d+$") then items[#items+1]=row end
        end
        result.tables.gold_ware=items
    end)
    if not ok then table.insert(result.missing,"shop/8/execution") end
    result.heroShop=heroShop(data)
    -- HeroEffectSpineSprite resolves effect_id through fightBaseData, not
    -- effect.db. Only the optional skill reader build carries that database.
    local readerAvailable=pcall(require,"scripts/dev/battle_skills")
    if readerAvailable then
        local wanted={}
        for _,entry in ipairs(result.tables.spine_effect or {}) do
            local id=tonumber(entry.effect_id)
            if id and id>0 and id==math.floor(id) then wanted[id]=true end
        end
        local ordered={}
        for id in pairs(wanted) do ordered[#ordered+1]=id end
        table.sort(ordered)
        local effects={}
        for _,id in ipairs(ordered) do
            local ok,rec=pcall(data.row,"fightBaseData","effect",id)
            if ok and rec and tonumber(rec.id)==id and rec.effect and rec.effect~="" then
                effects[#effects+1]={id=id,effect=rec.effect}
            else
                result.missing[#result.missing+1]="effect/"..id
            end
        end
        result.tables.effect=effects
    else
        result.missing[#result.missing+1]="effect/reader"
    end
    -- LevelLimitReader reads row 1, not current_config or the garment's curve length.
    local ok,limit=pcall(data.row,"level_limit","level_limit",1)
    local factor=ok and limit and limit.fashion_enhance_lv_factor
    if factor and factor:match("^%d+[,|]%-?%d+[,|]%d+$") then
        result.tables.level_limit={{id=1,fashion_enhance_lv_factor=factor}}
    else
        result.missing[#result.missing+1]="level_limit/fashion_enhance_lv_factor"
    end
    local voices,seenVoices={},{}
    for _,item in ipairs(result.tables.fashion or {}) do
        for raw in (item.default_sound or ""):gmatch("%d+") do
            local id=tonumber(raw)
            if id>0 and not seenVoices[id] then
                seenVoices[id]=true
                local found,sound=pcall(data.row,"sound","sound",id)
                local track=found and sound and sound.resource and sound.resource:match("^([%w_.-]+)")
                if track and track~="empty" and not track:find("..",1,true) then
                    voices[#voices+1]={id=id,resource=track,is_loop=sound.is_loop,delay_time=sound.delay_time}
                else
                    result.missing[#result.missing+1]="sound/"..id
                end
            end
        end
    end
    table.sort(voices,function(a,b) return a.id<b.id end)
    result.tables.sound=voices
    -- Resolve only the hero gift IDs referenced by the appearance tables.
    local ids,seen={},{}
    local function add(value)
        local id=tonumber(value)
        if id and id>0 and not seen[id] then ids[#ids+1]=id; seen[id]=true end
    end
    for _,name in ipairs({"fashion","dress_hero","fashion_book_point","dress_herobook_point"}) do
        for _,entry in ipairs(result.tables[name] or {}) do
            add(entry.hero_gift_id)
            for id in (entry.strength_gift or ""):gmatch("%d+|(%d+)") do add(id) end
        end
    end
    -- gift_id references herogift. dresshero_gift uses the separate bright_book_gift table.
    for _,tab in ipairs(result.tables.bright_book_tab or {}) do
        for id in (tab.gift_id or ""):gmatch("%d+|(%d+)") do add(id) end
    end
    table.sort(ids)
    result.tables.herogift={}
    for _,id in ipairs(ids) do
        local ok,gift=pcall(data.row,"herogift","herogift",id)
        if ok and gift and tonumber(gift.id)==id then
            table.insert(result.tables.herogift,{id=id,gift_type=gift.gift_type,attri_ids=gift.attri_ids,
                add_all_attri_type=gift.add_all_attri_type,add_all_attri=gift.add_all_attri})
        else
            table.insert(result.missing,"herogift/"..id)
        end
    end
    local payload=(cjson or require("cjson")).encode(result)
    local output=assert(io.open(target..".tmp","wb"))
    assert(output:write(payload))
    assert(output:close())
    assert(os.rename(target..".tmp",target))
end

-- Separate opt-in and output keep the existing appearance and gameplay
-- revisions independent of the mission catalog. No network or player state.
-- folder comes from LoginActivity.catalogDirectory() for the running package.
local function taskCatalog(folder)
    local request=io.open(folder.."task_catalog.request","rb")
    if not request then return end
    local nonce=request:read(33)
    request:close()
    if not nonce or #nonce~=32 or not nonce:match("^[a-f0-9]+$") then return end
    local target=folder.."task-catalog-"..nonce..".json"
    for _,path in ipairs({target,target..".tmp"}) do
        local previous=io.open(path,"rb")
        if previous then previous:close(); return end
    end
    local result={version=require("scripts/version").script,tables={},missing={}}
    if result.version~="1.4.4199" then return end
    local data=require("scripts/client_data")
    -- TaskListItem and AchievementListItem pass icon[1] to PriceIconFactory.
    -- BaseDBReader_client.array uses commas between rows, pipes between
    -- numeric fields. PriceIconFactory accepts type|id with optional quantity.
    local function isPriceIcon(value)
        for entry in (value..","):gmatch("(.-),") do
            if not (entry:match("^%d+|%d+$") or entry:match("^%d+|%d+|%d+$")) then return false end
        end
        return true
    end
    local function read(db,name,columns,onlyId)
        local ids=onlyId and {onlyId} or data.ids(db,name)
        assert(#ids>0)
        local rows={}
        for _,id in ipairs(ids) do
            local raw=data.row(db,name,id)
            assert(tonumber(raw.id)==id and id>0)
            if name=="main_pop" then assert(tonumber(raw.type)) end
            -- BroadcastViewTop.initData + BroadcastViewProxy's Android banIds.
            -- Never copy a server message or a template for a server push.
            if name~="main_pop" or (tonumber(raw.type)==1 and id~=17 and id~=19 and id~=22) then
                local row={id=id}
                local function copy(key)
                    local value=raw[key]
                    if not value or value=="" then return end
                    if key=="icon" and (name=="mission_daily" or name=="achievement") then
                        if isPriceIcon(value) then row.icon=value
                        else result.missing[#result.missing+1]=name.."/"..id.."/icon" end
                        return
                    end
                    local lower=value:lower()
                    local image=key=="icon" or key=="small_pic"
                    if lower:find("//",1,true) or lower:find("www.",1,true)
                        or lower:match("%a[%w+.-]*:") or lower:match("%w+%.[%a][%a]+[/#?]")
                        or (not image and lower:match("%w+%.%a%a+"))
                        or (image and (lower:find("..",1,true) or not lower:match("^[%w_./%-]+$"))) then
                        result.missing[#result.missing+1]=name.."/"..id.."/"..key
                        return
                    end
                    row[key]=value
                end
                for key in columns:gmatch("%S+") do copy(key) end
                -- DayTaskPointReader chooses a reward tier by the refresh level.
                if name=="active_point" then
                    for key in pairs(raw) do
                        if key:match("^reward[1-9]%d*$") then copy(key) end
                    end
                end
                if name=="current_config" then
                    assert(row.main_push and row.main_push:match("^[%d,|]+$"))
                    local limit=raw.mission_daily_limit
                    if limit and limit:match("^%d+$") then row.mission_daily_limit=limit
                    else result.missing[#result.missing+1]="current_config/1/mission_daily_limit" end
                end
                rows[#rows+1]=row
            end
        end
        return rows
    end
    local function selectTable(db,name,columns,onlyId)
        local ok,rows=pcall(read,db,name,columns,onlyId)
        if ok then result.tables[name]=rows else result.missing[#result.missing+1]=name end
    end
    selectTable("mission","mission_daily","name description icon lv_require arrange_priority "..
        "mission_complete_type type mission_complete_data mission_complete_id mission_complete_strongh "..
        "link_target_id link_target_data mission_reward mission_active_point superCheckInScore time_open time_close exp_reward")
    selectTable("mission","active_point","point level_range")
    selectTable("achievement","achievement","name des icon arrange_priority main_type type target_num "..
        "link_target_id link_target_data reward score fore_achievement back_achievement proto_id is_show")
    selectTable("achievement","achievement_point","point reward")
    selectTable("main_pop","main_pop","type icon content")
    selectTable("current_config","current_config","main_push",1)
    -- The two level 56 gift templates resolve via SpiritInfoReader.
    -- Never enumerate item.db or infer ownership from template presence.
    local spirits={}
    for _,id in ipairs({200003,203006}) do
        local ok,rows=pcall(read,"item","item_spirit","quality small_pic name effect_name",id)
        if ok then spirits[#spirits+1]=rows[1]
        else result.missing[#result.missing+1]="item_spirit/"..id end
    end
    result.tables.item_spirit=spirits
    local payload=(cjson or require("cjson")).encode(result)
    local output=assert(io.open(target..".tmp","wb"))
    assert(output:write(payload))
    assert(output:close())
    assert(os.rename(target..".tmp",target))
end

return function(revision, folder)
    if folder then
        appearance(folder)
        taskCatalog(folder)
        return project(folder)
    end
    local marker = directory .. "feature_catalog.request"
    local request = io.open(marker, "rb")
    if not request then return end
    local token = request:read(32)
    local trailing = request:read(1)
    request:close()
    if not token or #token ~= 32 or not token:match("^[a-f0-9]+$") or trailing then return end

    local result = {token = token, revision = revision}
    local ok, problem = pcall(function()
        result.version = require("scripts/version").script
        result.function_button = collect("function_button")
        result.function_node = collect("function_node")
    end)
    if not ok then result.error = tostring(problem) end

    local json = cjson or require("cjson")
    local target = directory .. "feature-catalog-" .. token .. ".json"
    local temporary = target .. ".tmp"
    local payload = json.encode(result)
    local output = assert(io.open(temporary, "wb"))
    assert(output:write(payload))
    assert(output:close())
    assert(os.rename(temporary, target))
    os.remove(marker)
end
