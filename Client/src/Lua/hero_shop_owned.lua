-- ShopQuickChooseCell.setCellInfo uses getHtidNum and getNumByTempId.
-- MaterialCount.owned includes deployed heroes and positive inventory lots.
-- Neither this number nor the narrower "held" value is a purchase offer.
local data=require("scripts/client_data")

local function unknown() return nil end

local function integer(n)
    return type(n)=="number" and n>0 and n<=2147483647 and n%1==0
end

local function digits(s)
    return type(s)=="string" and (s=="0" or s:match("^[1-9]%d*$"))
end

local function checkedCounts(source)
    local values={}
    for key,count in pairs(source) do
        assert(digits(key) and integer(tonumber(key)))
        local owned,held=count.owned,count.held
        -- Preserve the wire representation. Totals may exceed LuaJIT's
        -- exact integer range when the same template has several lots.
        assert(digits(owned) and digits(held))
        assert(#held<#owned or (#held==#owned and held<=owned))
        values[tonumber(key)]=owned
    end
    return values
end

local function required(id)
    local fragment=data.row("item","item_soul",id)
    local target=tonumber(fragment.composit_hero_id)
    assert(tonumber(fragment.id)==id and integer(target))
    local hero=data.row("hero","hero",target)
    local n=tonumber(hero.frag_count)
    assert(tonumber(hero.id)==target and integer(n))
    return tostring(n)
end

local function bind(snapshot,profile,roster)
    local uid,revision,utid=profile.uid,snapshot.revision,profile.utid
    assert(digits(tostring(uid)) and tostring(uid)~="0" and integer(utid))
    assert(digits(revision) and revision~="0" and revision==tostring(profile.revision))
    assert(not roster.revision or tostring(roster.revision)==revision)
    local main,seen,totals=nil,{},{}
    for _,hero in ipairs(roster.heroes) do
        assert(digits(hero.id) and hero.id~="0" and not seen[hero.id] and integer(hero.templateId))
        assert(hero.attributes==nil or hero.attributes.ownerRevision==revision)
        seen[hero.id]=true
        local id=hero.templateId
        totals[id]=(totals[id] or 0)+1
        if hero.isMain then
            assert(hero.isMain==true and not main and id==utid and hero.id==snapshot.heroId)
            assert(snapshot.templateId==id and integer(hero.level) and snapshot.level==hero.level)
            assert(snapshot.evolveStep==hero.evolveStep and (hero.evolveStep==0 or integer(hero.evolveStep)))
            main=hero
        end
    end
    assert(main)
    local heroes,items=checkedCounts(snapshot.heroes),checkedCounts(snapshot.items)
    for id,n in pairs(totals) do assert(heroes[id]==tostring(n)) end
    for id,n in pairs(heroes) do assert(totals[id] and n==tostring(totals[id])) end
    local needs={}
    return function(row)
        if profile.uid~=uid or profile.utid~=utid or tostring(profile.revision)~=revision then return nil end
        if type(row)~="table" or not integer(row.id) then return nil end
        local id=row.id
        if row.kind=="heroes" then return heroes[id] or "0" end
        if row.kind=="fragments" and id>50000 and id<=60000 then
            if not needs[id] then
                local ok,n=pcall(required,id)
                if not ok then return nil end
                needs[id]=n
            end
            return (items[id] or "0").."/"..needs[id]
        end
        -- ItemFactory / TreasureFragmentInfoReader. The shop catalog sets
        -- fragmentIcon after resolving item_treasure_fragment. BagData counts
        -- these by template, without the hero-fragment recipe denominator.
        -- V4 can report observed stacks + lots, but does not yet cover the
        -- complete treasure bag. An absent balance must stay unknown.
        if row.kind=="items" and row.fragmentIcon==true and id>400000000 and id<=500000000 then
            return items[id]
        end
        -- Equipment instances and other specialised inventories are not
        -- represented by the material endpoint. Missing is not zero there.
        if row.kind=="items" and (data.itemTable(id) or id>3100000 and id<=3200000) then
            return items[id] or "0"
        end
        return nil
    end
end

return function(snapshot,profile,roster)
    local ok,lookup=pcall(bind,snapshot,profile,roster)
    return ok and lookup or unknown
end
