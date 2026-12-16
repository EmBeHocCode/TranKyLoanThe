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

return function(data,requested)
    local queue,seen,records={},{},{}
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
        local row=data.row("skill","skill",id)
        assert(integer(row.id,1)==id)
        local kind=integer(row.type,1)
        assert(kind==1 or kind==2 or kind==3 or kind==5)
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
        records[id]='{"id":'..id..',"type":'..kind..limit..
            ',"before":'..ids(row.pre_add_buffers)..',"after":'..ids(row.final_add_buffers)..
            ',"phases":'..array(phases)..',"children":'..ids(row.child_skill_id,true)..
            ',"initial":'..attributes(data,row.attribute_init)..',"growth":'..attributes(data,row.attribute_grow)..'}'
    end
    table.sort(queue)
    for i,id in ipairs(queue) do queue[i]=assert(records[id]) end
    return array(queue)
end
