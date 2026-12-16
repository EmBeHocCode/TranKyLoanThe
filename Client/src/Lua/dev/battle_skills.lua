-- Optional Dev build only. Read raw strings through the regular client data API.
-- Never dispatch column handlers, compile expressions or copy arbitrary record fields.
local function integer(raw,minimum)
    assert(type(raw)=="string" and raw:match("^%d+$"))
    local n=tonumber(raw)
    assert(n>=minimum and n<=2147483647)
    return n
end

local function list(data,raw)
    assert(type(raw)=="string")
    if raw=="" then return {} end
    -- BaseDBReader_client.dealStr restores escaped commas before array().
    local parts=data.fields((raw:gsub("\\~",",")),",")
    assert(#parts<=256)
    return parts
end

-- Lua CJSON in the client may encode empty tables as objects. Only emit fixed
-- field names and validated numbers here so [] is unambiguous on .NET.
local function array(parts)
    return "["..table.concat(parts,",").."]"
end

local function attributes(data,raw)
    local pairs=list(data,raw)
    for i,entry in ipairs(pairs) do
        local key,value=entry:match("^(%d+)|(%-?%d+%.?%d*)$")
        local index=integer(key,1)
        local n=tonumber(value)
        assert(index<=30 and n and math.abs(n)<math.huge)
        pairs[i]=string.format("[%d,%.17g]",index,n)
    end
    return array(pairs)
end

local function targetRule(data,id)
    local rule=data.row("fightBaseData","target",id)
    assert(integer(rule.id,1)==id)
    local kind=integer(rule.type,1)
    local area=integer(rule.base_target_area,1)
    local remove=rule.is_remove_caster=="" and 0 or integer(rule.is_remove_caster,0)
    local special=rule.special=="" and 0 or integer(rule.special,0)
    assert(kind<=2 and (area<=4 or area>=7 and area<=10) and remove<=1 and special<=21)
    local count=rule.number=="" and "" or ',"number":'..integer(rule.number,0)
    local mask=list(data,rule.range)
    assert(#mask==0 or #mask==81)
    for i,bit in ipairs(mask) do
        assert(bit=="0" or bit=="1")
        mask[i]=tonumber(bit)
    end
    return string.format(',"target":{"id":%d,"type":%d,"area":%d,"removeCaster":%d,"special":%d%s,"range":%s}',
        id,kind,area,remove,special,count,array(mask))
end

-- Do not approximate a scripted condition with the default success chance.
-- Missing script columns are also insufficient evidence for a numeric rule.
local function numericTrigger(data,row,handlers)
    if row.trigger_condition_lua~="" or row.act_success_lua~="" then return "" end
    local event=integer(row.trigger_condition,1)
    local damage=row.damage_type=="" and 0 or integer(row.damage_type,0)
    local revive=row.is_revive_skill=="" and 0 or integer(row.is_revive_skill,0)
    assert(revive<=1)
    local motion=row.motion_id=="" and 0 or (integer(row.motion_id,0) and 1)
    local limit=row.round_execute=="" and "" or ',"roundLimit":'..integer(row.round_execute,0)
    local override=""
    local handler=handlers.is_oppose_debuff
    if handler=="" or handler=="0" then
        -- BaseDBReader.convert maps empty to nil. Numeric zero is truthy in Lua.
        if row.is_oppose_debuff=="" then override=',"opposeDebuff":0'
        elseif tonumber(row.is_oppose_debuff) then override=',"opposeDebuff":1' end
    end
    local ok,target=pcall(function()
        return targetRule(data,row.trigger_target_range=="" and 101 or integer(row.trigger_target_range,1))
    end)
    return string.format(',"trigger":{"condition":%d,"damageType":%d,"revive":%d,"motion":%d%s%s}',
        event,damage,revive,motion,limit..override,ok and target or "")
end

-- UnitCalculator compares skip fields with 1. Lua tests the other two
-- fields for truthiness, so numeric zero still enables them.
local function attackRule(row,handlers,kind)
    local function numeric(key)
        assert(handlers[key]=="" or handlers[key]=="0")
        if row[key]~="" then return integer(row[key],0) end
    end
    local function skip(key)
        local n=numeric(key) or 0
        assert(n<=1)
        return n
    end
    local channel=numeric("channel")
    assert(channel and channel>=1 and channel<=6)
    if kind==1 then integer(row.rage_cost,0) end
    local fields=string.format(',"attack":{"damageType":%d,"skipDodge":%d,"skipCrit":%d,"skipParry":%d,"special":%d,"replaceBase":%d}',
        numeric("damage_type") or 0,skip("skip_dodge"),skip("skip_crit"),skip("skip_parry"),
        numeric("is_special_atk") and 1 or 0,numeric("is_replace_baseNum") and 1 or 0)
    return (kind==2 and ',"channel":'..channel or "")..fields
end

-- The optional group is atomic. Ignore unfamiliar conversion handlers.
local function damageRules(data)
    local handlers={}
    local row=data.row("fightBaseData","battle_config",1,handlers)
    assert(integer(row.id,1)==1)
    local function decimal(raw)
        assert(type(raw)=="string" and raw:match("^%-?%d+%.?%d*$"))
        local n=tonumber(raw)
        assert(n and math.abs(n)<math.huge)
        return n
    end
    local function scalar(key)
        assert(handlers[key]=="" or handlers[key]=="0")
        return decimal(row[key])
    end
    local function team(key)
        assert(handlers[key]=="array")
        local parts=list(data,row[key])
        assert(#parts>0)
        for i,v in ipairs(parts) do parts[i]=decimal(v) end
        return parts
    end
    local function rates(pos,neg,low,high,positive,negative)
        local v={scalar(pos),scalar(neg),scalar(low),scalar(high)}
        assert(v[1]>0 and v[2]>0 and v[3]<=v[4])
        if positive then
            v[5],v[6]=scalar(positive),scalar(negative)
            assert(v[5]>=0 and v[6]>=0)
        end
        return v
    end
    local limit=scalar("PVPEfloat")
    assert(limit>=0 and scalar("floating_damage")>=0)
    return {
        critical=rates("critical_arg2","anticritical_arg2","crtical_min","crtical_max",
            "max_absolute_critical","max_absolute_anticritical"),
        hit=rates("hit_arg2","dodge_arg2","hit_min","hit_max","max_absolute_hit","max_absolute_dodge"),
        parry=rates("parry_arg2","antiparry_arg2","parry_min","parry_max"),
        physical={scalar("force_melee_arg"),scalar("lead_melee_arg")},
        spell={scalar("intellect_magic_arg"),scalar("lead_magic_arg")},
        commonTeam=team("Absolute_Damage_pugong"),rageTeam=team("Absolute_Damage_nugong"),
        floatingDamage=integer(row.floating_damage,0),environmentLimit=limit,
        shatterDefense=scalar("shatter_defense"),dodgeReduction=scalar("dodge_reduction_factor")
    }
end

return function(data,requested)
    local hasAttack=false
    local queue,seen,records={},{},{}
    local kinds={}
    local function enqueue(id)
        if not seen[id] then
            assert(#queue<256)
            queue[#queue+1],seen[id]=id,true
        end
    end
    for _,s in ipairs(data.fields(requested,",")) do enqueue(integer(s,1)) end
    assert(#queue>0)
    local known={}
    for _,id in ipairs(data.ids("skill","skill")) do known[id]=true end
    for _,id in ipairs(queue) do
        assert(known[id])
        local handlers={}
        local row=data.row("skill","skill",id,handlers)
        assert(integer(row.id,1)==id)
        local kind=integer(row.type,1)
        assert(kind==1 or kind==2 or kind==3 or kind==5)
        kinds[id]=kind
        local function ids(raw,isChild)
            local values=list(data,raw)
            for i,value in ipairs(values) do
                local other=integer(value,1)
                if isChild then enqueue(other) end
                values[i]=other
            end
            return array(values)
        end
        local phases=list(data,row.phase_coef)
        local sum=0
        for i,value in ipairs(phases) do
            phases[i]=integer(value,0)
            sum=sum+phases[i]
        end
        assert(#phases==0 or sum==10000)
        local limit=""
        if row.execute_count~="" then limit=',"executeCount":'..integer(row.execute_count,0) end
        local trigger=""
        if kind==3 then
            local supported,numeric=pcall(numericTrigger,data,row,handlers)
            if supported then trigger=numeric end
        end
        local rage=""
        if kind==1 and row.channel and row.rage_cost and row.channel~="" and row.rage_cost~="" then
            rage=',"channel":'..integer(row.channel,0)..',"rageCost":'..integer(row.rage_cost,0)
        end
        local direct=""
        if (kind==1 or kind==2) and row.target_id and row.target_id~="" then
            -- A direct attack has no trigger-range fallback. Omit unsupported selectors.
            local ok,rule=pcall(function() return targetRule(data,integer(row.target_id,1)) end)
            if ok then
                local supported,attack=pcall(attackRule,row,handlers,kind)
                if supported then hasAttack=true end
                direct=rule..(supported and attack or "")
            end
        end
        records[id]='{"id":'..id..',"type":'..kind..limit..trigger..rage..direct..
            ',"before":'..ids(row.pre_add_buffers)..',"after":'..ids(row.final_add_buffers)..
            ',"phases":'..array(phases)..',"children":'..ids(row.child_skill_id,true)..
            ',"initial":'..attributes(data,row.attribute_init)..',"growth":'..attributes(data,row.attribute_grow)..'}'
    end
    table.sort(queue)
    for i,id in ipairs(queue) do queue[i]=assert(records[id]) end
    -- Observe only templates linked to this explicit skill request. These
    -- values are not a player's equipped skills or a verified combat state.
    local function observe(tid,row)
        local function skill(value,kind)
            local id=integer(value,1)
            assert(kinds[id]==kind)
            return id
        end
        if not kinds[tonumber(row.com_atk)] and not kinds[tonumber(row.angry_atk)] then return end
        assert(integer(row.id,1)==tid)
        local result={templateId=tid,prototypeId=integer(row.prototype,1),
            common=skill(row.com_atk,2),angry=skill(row.angry_atk,1)}
        if row.awake_com_atk and row.awake_com_atk~="" then result.awakeCommon=skill(row.awake_com_atk,2) end
        if row.awake_angry_atk and row.awake_angry_atk~="" then result.awakeAngry=skill(row.awake_angry_atk,1) end
        return result
    end
    if hasAttack then
        local ok,rules=pcall(damageRules,data)
        if ok then return array(queue),rules,observe end
        return array(queue),false,observe
    end
    return array(queue),nil,observe
end
