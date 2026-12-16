local data=require("scripts/client_data")
local available=require("scripts/hero_visuals")
local models={}

local function anchoredNpc(actor, isScale)
    -- EffectSprite:createMotionArmature treats every populated is_scale value
    -- as truthy, including a numeric zero returned by BaseDBReader_client.
    local factor = 640 / 720
    if isScale ~= nil and isScale ~= "" then factor = factor / 1.38 end
    actor:setScale(factor)
    local size = actor:getContentSize()
    local anchor = actor:getAnchorPoint()
    local width, height = size.width * factor, size.height * factor
    local npc = CCLayer:create()
    npc:ignoreAnchorPointForPosition(false)
    npc:setContentSize(CCSizeMake(width, height))
    npc:setAnchorPoint(anchor)
    actor:setPosition(ccp(width * anchor.x, height * anchor.y))
    npc:addChild(actor, 1)
    actor:getAnimation():play("STAND")
    return npc
end

models.anchoredNpc=anchoredNpc

function models.place(node,record,context,x,y,scale)
    node:setPosition(ccp(x,y))
    node:setScale(scale)
    if record.resourceKey then
        require("scripts/content_assets").model(node,record.resourceKey,context)
    end
end

-- Only base motion_id and the protagonist's default fashion have confirmed sources.
-- Skip unknown or incomplete motions before calling the native loader.
function models.create(host,record,mainId)
    local function load()
        local name=record.motion_id
        if mainId then
            local fashion=data.row("fashion","fashion",1)
            name=data.fields(fashion.model,",")[mainId]
        end
        if not available.models[name] then return end
        host.armature("hero/"..name)
        local actor=CCArmature:create(name)
        if actor then return anchoredNpc(actor,record.is_scale),actor end
    end
    local ok,node,armature=pcall(load)
    if not ok then
        if host.log then host.log("Hero animation unavailable") end
        return
    end
    return node,armature
end

function models.badges(controller,panel,record)
    local function badge(kind)
        local id=record[kind]
        if id and available.badges[kind.."_"..id] then return id end
    end
    local view={image_country=panel:getUIByName("Image_country"),image_career=panel:getUIByName("Image_career"),
        heroInfo={record={country=badge("country"),career=badge("career")}}}
    controller.setCountryIcon(view)
    controller.setCareerIcon(view)
end

return models
