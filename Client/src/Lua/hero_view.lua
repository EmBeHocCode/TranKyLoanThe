local data = require("scripts/client_data")
local portraits = require("scripts/hero_portraits")

local function describe(hero, profile, avatarPath)
    local ok, record = pcall(data.row, "hero", "hero", hero.templateId)
    if hero.isMain then
        return profile.uname, avatarPath, hero.prototypeId or hero.templateId,
            ok and tonumber(record.init_quality) or nil, ok and tonumber(record.qualification) or nil
    end
    if not ok then return "Tướng #" .. hero.templateId, nil, hero.prototypeId end
    local head = record.head_pic
    return record.name or ("Tướng #" .. hero.templateId), portraits[head],
        hero.prototypeId or tonumber(record.prototype), tonumber(record.init_quality), tonumber(record.qualification), record.resourceKey
end

return describe
