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

local function ids(database, tableName, condition)
    local source = configTable(database, tableName)
    local values = tolua.cast(source:getIdsByConditionStr(condition or 'id != "0"'), "CCArray")
    local result = {}
    if values then
        for index = 0, values:count() - 1 do
            local id = tonumber(field(values, index))
            if id then result[#result + 1] = id end
        end
    end
    table.sort(result)
    return result
end

local function row(database, tableName, id)
    local source = configTable(database, tableName)
    local columns = tolua.cast(source:getColumnName(), "CCArray")
    local header = tolua.cast(source:getRowById("0"), "CCArray")
    local values = assert(tolua.cast(source:getRowById(id), "CCArray"), tableName .. "/" .. tostring(id))
    local result = {}
    for index = 0, columns:count() - 2 do
        result[field(columns, index)] = field(values, index)
    end
    -- The native configuration table stores the remaining column names and
    -- row values in the final string, as read by BaseDBReader_client.
    local extra = field(header, header:count() - 1):match("^(.-)\\~")
    if extra then
        local additionalValues = fields(field(values, values:count() - 1), ",")
        for index, name in ipairs(fields(extra, ",")) do
            result[name] = additionalValues[index] and additionalValues[index]:gsub("\\~", ",")
        end
    end
    return result
end

return {row = row, ids = ids, fields = fields}
