local function field(array, index)
    return tolua.cast(array:objectAtIndex(index), "CCString"):getCString()
end

local function fields(encoded, separator)
    local values = {}
    for value in (encoded .. separator):gmatch("(.-)" .. separator) do
        values[#values + 1] = value
    end
    return values
end

local function configTable(database, tableName)
    return assert(CConfigurationManager:sharedConfigurationManager(false):getTable(
        "database/" .. database .. ".db", tableName), tableName)
end

local function ids(database, tableName, condition, stringKeys)
    local source = configTable(database, tableName)
    local values = tolua.cast(source:getIdsByConditionStr(condition or 'id != "0"'), "CCArray")
    local result = {}
    if values then
        for index = 0, values:count() - 1 do
            local id = stringKeys and field(values,index) or tonumber(field(values, index))
            if id then result[#result + 1] = id end
        end
    end
    table.sort(result)
    return result
end

local function row(database, tableName, id, handlers)
    local custom=require("scripts/content_assets").row(database,tableName,id)
    if custom then return custom end
    local source = configTable(database, tableName)
    local columns = tolua.cast(source:getColumnName(), "CCArray")
    local header = tolua.cast(source:getRowById("0"), "CCArray")
    local values = assert(tolua.cast(source:getRowById(id), "CCArray"), tableName .. "/" .. tostring(id))
    local result = {}
    for index = 0, columns:count() - 2 do
        local name=field(columns,index)
        result[name] = field(values, index)
        if handlers and index>0 then handlers[name]=field(header,index) end
    end
    -- The native configuration table stores the remaining column names and
    -- row values in the final string, as read by BaseDBReader_client.
    local metadata=field(header,header:count()-1)
    local extra = metadata:match("^(.-)\\~")
    if extra then
        local names=fields(extra,",")
        local methods=handlers and fields(metadata:match("^.-\\~(.*)$"),",")
        local additionalValues = fields(field(values, values:count() - 1), ",")
        for index, name in ipairs(names) do
            result[name] = additionalValues[index] and additionalValues[index]:gsub("\\~", ",")
            if methods and #methods==#names then handlers[name]=methods[index] end
        end
    end
    return result
end

-- The authenticated stock read is independent of server pricing. Only missing
-- keys in a complete owner snapshot mean zero. Never use its counts as an offer.
local function material(stock,hero,id,isHero)
    assert(stock.heroId==hero.id and stock.templateId==hero.templateId and stock.level==hero.level
        and stock.evolveStep==(hero.evolve or 0) and type(stock.revision)=="string")
    assert(type(stock.items)=="table" and type(stock.heroes)=="table")
    local counts=(isHero and stock.heroes or stock.items)[tostring(id)]
    if not counts then return {held="0",owned="0"} end
    assert(type(counts.held)=="string" and counts.held:match("^%d+$")
        and type(counts.owned)=="string" and counts.owned:match("^%d+$"))
    return counts
end

local function itemTable(id)
    return id>10000 and id<=20000 and "item_normal" or id>20000 and id<=30000 and "item_direct"
        or id>30000 and id<=40000 and "item_randgift" or id>1100000 and id<=1200000 and "item_godarm_gem"
end

return {row=row,ids=ids,fields=fields,material=material,itemTable=itemTable}
