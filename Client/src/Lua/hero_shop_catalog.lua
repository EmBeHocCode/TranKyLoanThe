-- ShopManager / ShopSoulWareReader select shop.soul_ware for shop 3.
-- This is the static quick-pick list, never a quote, stock or ownership.
local data=require("scripts/client_data")
local portraits=require("scripts/hero_portraits")
local catalog

local function gap(stats,reason,id,key)
    stats[reason]=stats[reason]+1
    local examples=stats.examples
    if not id or (#examples>=5 and stats[reason]>1) then return end
    -- Only public template/ware IDs and whitelisted resource keys. Never
    -- include error strings, raw config, player IDs or filesystem paths.
    local sample=reason..":"..id
    if type(key)=="string" and #key<=48 and key:match("^[%w_]+/[%w_.-]+$") and not key:find("..",1,true) then
        sample=sample..":"..key
    end
    if stats[reason]==1 then
        table.insert(examples,1,sample)
        examples[6]=nil
    else
        examples[#examples+1]=sample
    end
end

local function positive(value)
    local n=tonumber(value)
    assert(n and n>0 and n<=2147483647 and n%1==0)
    return n
end

local function read(db,tableName,id)
    local ok,row=pcall(data.row,db,tableName,id)
    if not ok or type(row)~="table" or tonumber(row.id)~=id then error("missing",0) end
    return row
end

local function icon(key,hero)
    if type(key)~="string" or not key:match("^[%w_]+/[%w_.-]+$") or key:find("..",1,true) then return end
    local path
    if hero then path=portraits[key] else path="gameImage/icon/"..key..".png" end
    if not path then return end
    local full=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
    if full and full~="" and full~=path then return path end
end

local function entry(isHero,id)
    local row,kind,htid,fragmentIcon
    if isHero then
        row=read("hero","hero",id)
        kind,htid="heroes",id
    elseif id>50000 and id<=60000 then -- ItemFactory.ITEM_TYPE_HEROFRAGMENT
        row=read("item","item_soul",id)
        kind,htid="fragments",positive(row.composit_hero_id)
    else
        local source=data.itemTable(id)
            or id>100000 and id<=180000 and "item_arm"
            or id>180000 and id<=200000 and "item_treasure"
            or id>200000 and id<=300000 and "item_spirit"
            or id>300000 and id<=400000 and "item_jewel"
            or id>3100000 and id<=3200000 and "item_fragment"
            or id>3300000 and id<=3400000 and "item_jewel_fragment"
            or id>400000000 and id<=500000000 and "item_treasure_fragment"
        if not source then error("unsupported",0) end
        row=read(source=="item_normal" and source or "item",source,id)
        -- ItemFactory / TreasureFragmentInfoReader: type 6. PriceIconFactory
        -- uses the fragment badge, but BaseShopProxy reserves tab 2 for
        -- hero souls. Other fragment types remain in the ordinary item tab.
        fragmentIcon=source=="item_fragment" or source=="item_jewel_fragment" or source=="item_treasure_fragment"
        kind="items"
    end
    assert(type(row.name)=="string" and row.name~="")
    local key=row[isHero and "head_pic" or "small_pic"]
    local ok,path=pcall(icon,key,isHero)
    return {id=id,name=row.name,quality=positive(row[isHero and "init_quality" or "quality"]),
        path=ok and path or nil,kind=kind,htid=htid,fragmentIcon=fragmentIcon},key
end

local function templates(stats)
    local rows,seen={},{[4]={},[5]={}}
    local function collect(ware)
        -- BaseShopProxy.getListGoods uses only item_id_num[1], even if a
        -- ware bundles several rewards. Item and hero IDs are distinct.
        local ok,source=pcall(read,"shop","soul_ware",ware)
        if not ok then return gap(stats,"missing",ware) end
        local raw=source.item_id_num
        local first=type(raw)=="string" and raw:match("^[^,]+")
        if not first then return gap(stats,"format",ware) end
        local kind,id=first:match("^(%d+)|(%d+)|%d+$")
        if not kind then kind,id=first:match("^(%d+)|(%d+)$") end
        if not kind then return gap(stats,"format",ware) end
        -- PriceTypeConst: only 4 and 5 enter the maps. Zero is a valid
        -- ignored type, but never a template ID (DB row 0 is metadata).
        kind,id=tonumber(kind),tonumber(id)
        local map=seen[kind]
        if not map then stats.ignored=stats.ignored+1; return end
        if id<=0 or id>2147483647 then return gap(stats,"invalid",ware) end
        if map[id] then stats.duplicates=stats.duplicates+1; return end
        map[id]=true
        local valid,row,key=pcall(entry,kind==5,id)
        if not valid then
            local reason=(row=="missing" or row=="unsupported") and row or "invalid"
            return gap(stats,reason,id)
        end
        if not row.path then gap(stats,"icon",id,key) end
        rows[#rows+1]=row
    end
    local ok,ids=pcall(data.ids,"shop","soul_ware")
    if not ok or type(ids)~="table" or #ids==0 then
        gap(stats,"missing")
        return rows
    end
    stats.wares=#ids
    for _,id in ipairs(ids) do
        if type(id)~="number" or id<1 or id>2147483647 or id%1~=0 then gap(stats,"invalid")
        else collect(id) end
    end
    return rows
end

-- HeroFormationData.updateUnionMap adds each deployed HTID and its
-- prototype to htidMap_pos. Reserve heroes and partners are not included.
local function formation(profile,roster)
    if type(roster)~="table" or not profile or not profile.revision then return end
    if roster.revision and tostring(roster.revision)~=tostring(profile.revision) then return end
    local ids,slots,instances={},{},{}
    for _,hero in ipairs(roster.heroes or roster) do
        local slot=hero.slot
        if type(slot)=="number" then
            if slot<1 or slot>6 or slot%1~=0 or slots[slot] or type(hero.id)~="string" or instances[hero.id]
                or type(hero.attributes)~="table" or hero.attributes.ownerRevision~=tostring(profile.revision)
                or (hero.isMain and (slot~=1 or profile.utid and hero.templateId~=profile.utid))
                or (slot==1 and hero.isMain==false) then return end
            slots[slot],instances[hero.id]=true,true
            ids[positive(hero.templateId)]=true
            local prototype=hero.prototypeId or hero.prototype
            if not prototype then prototype=read("hero","hero",hero.templateId).prototype end
            ids[positive(prototype)]=true
        end
    end
    return ids
end

local function order(a,b)
    if a.deployed~=b.deployed then return a.deployed==true end
    if a.quality~=b.quality then return a.quality>b.quality end
    return a.id<b.id
end

return function(profile,roster)
    local groups={heroes={},fragments={},items={}}
    local stats={wares=0,ignored=0,duplicates=0,icon=0,format=0,missing=0,unsupported=0,invalid=0,formation=0,examples={}}
    local rows
    if catalog then
        rows=catalog.rows
        stats.wares,stats.ignored,stats.duplicates=catalog.wares,catalog.ignored,catalog.duplicates
    else
        rows=templates(stats)
        if #rows>0 and stats.icon+stats.format+stats.missing+stats.unsupported+stats.invalid==0 then
            catalog={rows=rows,wares=stats.wares,ignored=stats.ignored,duplicates=stats.duplicates}
        end
    end
    local ok,deployed=pcall(formation,profile,roster)
    if not ok or not deployed then deployed=nil;gap(stats,"formation") end
    -- Only static definitions may be cached. Never reuse a previous
    -- character's markers, selection or row tables after switching accounts.
    for _,row in ipairs(rows) do
        local list=groups[row.kind]
        list[#list+1]={id=row.id,name=row.name,quality=row.quality,path=row.path,
            kind=row.kind,fragmentIcon=row.fragmentIcon,deployed=deployed and deployed[row.htid]}
    end
    for _,list in pairs(groups) do table.sort(list,order) end
    return groups,stats.icon+stats.format+stats.missing+stats.unsupported+stats.invalid+stats.formation,stats
end
