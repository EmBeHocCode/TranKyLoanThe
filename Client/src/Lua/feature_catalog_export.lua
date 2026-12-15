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

return function(revision)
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
