-- Only the first displayed team reference (team_id[1][2]) is established.
-- Keep the list order and the original position numbers, not server turn order.
local positions={[3]=true,[6]=true,[9]=true,[2]=true,[5]=true,[8]=true}

local function positive(text,monster)
    assert(type(text)=="string" and text:match("^%d+$"))
    local n=tonumber(text)
    -- Lua CJSON in this client emits 14 significant digits.
    assert(n>0 and n<=(monster and 99999999999999 or 2147483647))
    return n
end

return function(data,requested)
    local caches={}
    local function lookup(db,kind,id)
        local rows=caches[kind] or {}
        caches[kind]=rows
        if not rows[id] then
            local row=data.row(db,kind,id)
            assert(positive(row.id,kind=="monster")==id)
            rows[id]=row
        end
        return rows[id]
    end
    local stages,seen={},{}
    for _,text in ipairs(data.fields(requested,",")) do
        local sid=positive(text)
        assert(not seen[sid] and #stages<128)
        seen[sid]=true
        local stage=lookup("copy","strongh",sid)
        local first=(stage.team_id:gsub("\\~",",")):match("^([^,]+)")
        local pair=data.fields(first,"|")
        assert(#pair==2 and pair[1]:match("^%d+$"))
        local id=positive(pair[2])
        local team=lookup("team","team",id)
        local members,used={},{}
        for _,tuple in ipairs(data.fields((team.monsters:gsub("\\~",",")),",")) do
            local parts=data.fields(tuple,"|")
            assert(#parts==2)
            local monsterId,position=positive(parts[1],true),positive(parts[2])
            assert(positions[position] and not used[position])
            used[position]=true
            local monster=lookup("monster","monster",monsterId)
            local prototype=positive(monster.prototype_id)
            local template=lookup("monster","monster_tmpl",prototype)
            members[#members+1]={position=position,monsterId=monsterId,prototypeId=prototype,
                commonSkill=positive(template.com_atk),angrySkill=positive(template.angry_atk)}
        end
        assert(#members>0)
        stages[#stages+1]={stageId=sid,teamId=id,members=members}
    end
    assert(#stages>0)
    return stages
end
