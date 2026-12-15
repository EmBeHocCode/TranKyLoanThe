-- Each screen owns its module state. Never run baseline boot, SDK or RPC proxies.
local index = require("scripts/controllers/index")
local names = {}
for name, key in pairs(index) do names[key] = name end

return function(bindings, globals)
    local loaded = {}
    local function resolve(name)
        if bindings and bindings[name] then return bindings[name] end
        if loaded[name] then return loaded[name] end
        local key = index[name]
        if not key then
            -- Some declarations import proxies used only by unsupported actions.
            local function missing() error("Unsupported client dependency: " .. name, 2) end
            return setmetatable({}, {__index = missing, __call = missing})
        end
        local factory = require("scripts/controllers/" .. key)
        local env = {require = resolve, package = {seeall = function() end}}
        loaded[name] = env
        -- Several panels import BaseItemIcon at module load, even before a
        -- character is selected. Bind its constants in every isolated context.
        if key=="BaseItemIcon" then
            env.g=setmetatable({itemQualityConst=resolve("game.consts.ItemQualityConst"),
                itemIconSizeTypeConst=resolve("game.consts.ItemIconSizeTypeConst")},
                {__index=globals and globals.g or g})
        end
        local base
        env.seeall = function(parent)
            if index[parent] or (bindings and bindings[parent]) then base = resolve(parent) end
        end
        env.module = function() env.super = base end
        env._G = env
        setmetatable(env, {__index = function(_, field)
            if globals and globals[field] ~= nil then return globals[field] end
            if base and rawget(base, field) ~= nil then return base[field] end
            return _G[field]
        end})
        setfenv(factory, env)(name)
        return env
    end
    return function(key) return resolve(assert(names[key], key)) end
end
