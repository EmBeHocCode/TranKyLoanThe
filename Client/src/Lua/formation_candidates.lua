-- Read-only hints from the original HeroUtil. Never sent as part of placement.
local data=require("scripts/client_data")
local attributes=require("scripts/hero_attributes")
local controllers=require("scripts/controller")

local function reader()
    local templates,links={},{}
    local database={heroReader={},heroUnionReader={}}
    function database.heroReader:getRowById(id)
        if not templates[id] then
            local row=data.row("hero","hero",id)
            templates[id]={union_hero_id=attributes.heroLinks(row)}
        end
        return templates[id]
    end
    function database.heroUnionReader:getRowById(id)
        if not links[id] then
            local condition=attributes.unionCondition(data.row("hero_union","hero_union",id))
            assert(condition.type~=2)
            links[id]=condition
        end
        return links[id]
    end
    return controllers(nil,{g={databaseManager=database,heroUnionConst={UNION_TYPE_HERO_CONDITION=4}}})("HeroUtil")
end

return function(heroes,target,canReplace)
    local idle,deployed,used,positions,templates={},{},{},{},{}
    local occupant=heroes[target.heroId]
    for _,entry in pairs(heroes) do
        if entry.slot then
            if entry.prototype then used[entry.prototype]=true end
            if entry.slot~=target.slot then
                positions[entry.slot]=entry.prototype
                templates[entry.slot]=entry.templateId
            end
        end
    end
    local util=reader()
    local function predict(entry)
        -- getHtidList returns prototypes for presence and template IDs for link lookup.
        for slot in pairs(templates) do assert(positions[slot]) end
        positions[target.slot],templates[target.slot]=assert(entry.prototype),entry.templateId
        return util:getFormationAddUnionNum(positions,{},entry.prototype,templates)
    end
    local scores,complete={},true
    for _,entry in pairs(heroes) do
        if not entry.isMain and entry~=occupant then
            if not entry.slot and (not occupant or canReplace) and
                (not used[entry.prototype] or (occupant and occupant.prototype==entry.prototype)) then
                idle[#idle+1]=entry
                local ok,count=pcall(predict,entry)
                if ok then scores[entry]=count else complete=false end
            elseif occupant and entry.slot and entry.slot>1
                and (not entry.prototype or entry.prototype~=occupant.prototype) then
                deployed[#deployed+1]=entry
            end
        end
    end
    -- A missing row must not rank a candidate below a known zero. Sort the
    -- complete group by the remaining baseline keys if any score is unknown.
    local function sort(entries)
        local keys={}
        for _,entry in ipairs(entries) do
            -- Keep SQLite integer IDs exact past Lua's 53-bit precision.
            keys[entry]={{record={init_quality=entry.quality or 0},evolve_level=entry.evolve or 0,
                level=entry.level,hid=string.rep("0",math.max(0,19-#entry.id))..entry.id},
                complete and scores[entry] or 0}
        end
        table.sort(entries,function(a,b) return util.sortHeroInfo(keys[a],keys[b]) end)
    end
    sort(idle)
    sort(deployed)
    return idle,deployed,scores,complete
end
