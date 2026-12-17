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

-- UserData:setUtid selects the built-in outfit by initial quality. The
-- template ID identifies a row, never an index into a male/female picture pair.
function models.defaultFashion(record,mainId,profile,current)
    current=current or data.row("current_config","current_config",1)
    local config,seen={},{}
    for _,field in ipairs({"male_hero_protagonist","female_hero_protagonist"}) do
        local list={}
        for _,raw in ipairs(data.fields(current[field] or "",",")) do
            local id=tonumber(raw)
            if not raw:match("^%d+$") or not id or id<=0 or seen[id] then return nil end
            seen[id]=true
            list[#list+1]=id
        end
        config[field]=list
    end
    if #config.male_hero_protagonist~=#config.female_hero_protagonist then return nil end
    if not seen[mainId] or (profile and profile.utid and profile.utid~=mainId) then return nil end
    local reader=require("scripts/controller")()("CurrentConfigReader")
    local sex=reader.getHeroTypeByUtid({getConfig=function() return config end},mainId)
    -- HeroInfo indexes model/head_pic by record.sex, UserData resolves the
    -- protagonist through CurrentConfigReader. Both must name the same entry.
    if tonumber(record.sex)~=sex then return nil end
    local quality=tonumber(record.init_quality)
    local id
    for _,pair in ipairs(data.fields(current.default_fashion_map or "",",")) do
        local q,key=pair:match("^(%d+)|(%d+)$")
        if not q or tonumber(key)<1 then return nil end
        if tonumber(q)==quality then
            if id then return nil end
            id=tonumber(key)
        end
    end
    if not id or id<1 then return nil end
    local expected=profile and profile.defaultAppearance
    if expected~=nil and (type(expected)~="table" or expected.templateId~=mainId
        or expected.initialQuality~=quality or expected.sex~=sex or expected.fashionId~=id
        or type(expected.revision)~="string" or #expected.revision~=64
        or not expected.revision:match("^[0-9a-f]+$")) then return nil end
    local outfit=data.row("fashion","fashion",id)
    local name=data.fields(outfit.model or "",",")[sex]
    local head=data.fields(outfit.head_pic or "",",")[sex]
    if not name or not name:match("^[%w_-]+$") or not head or not head:match("^[%w_-]+/[%w_-]+$") then return nil end
    return {model=name,head=head,sex=sex,id=id,quality=quality}
end

-- A default belongs to the template. All other looks require an unexpired
-- character grant and a matching client/server wardrobe revision.
function models.wardrobe(profile,look)
    local value=profile and profile.wardrobe
    if not value then return end
    if type(value)~="table" or type(value.revision)~="string" or #value.revision~=64
        or value.revision~=available.wardrobeRevision or type(value.owned)~="table"
        or type(value.serverTime)~="number" or type(value.strengthLimit)~="number" then return end
    local levels,expiry={[look.id]=1},{}
    local visual,attr=look.id,look.id
    for _,right in ipairs(value.owned) do
        local id=right.fashionId
        if type(id)~="number" or id<1 or id~=math.floor(id) or levels[id] or
            type(right.level)~="number" or right.level<1 or right.level~=math.floor(right.level) then return end
        if right.expiresAt~=nil and type(right.expiresAt)~="userdata" then
            if type(right.expiresAt)~="number" or right.expiresAt<value.serverTime then return end
            expiry[id]=right.expiresAt
        end
        if right.visual then
            if visual~=look.id then return end
            visual=id
        end
        if right.attribute then
            if attr~=look.id then return end
            attr=id
        end
        levels[id]=right.level
    end
    if visual~=value.visualId or attr~=value.attributeId then return end
    return {visual=visual,attr=attr,levels=levels,expiry=expiry,revision=value.revision}
end

function models.activeFashion(record,mainId,profile,current)
    local look=models.defaultFashion(record,mainId,profile,current)
    if not look then return end
    local rights=models.wardrobe(profile,look)
    if not rights or rights.visual==look.id then return look end
    local row=data.row("fashion","fashion",rights.visual)
    local name=data.fields(row.model or "",",")[look.sex]
    local head=data.fields(row.head_pic or "",",")[look.sex]
    if not name or not available.models[name] or not head or not head:match("^[%w_-]+/[%w_-]+$")
        or not require("scripts/hero_portraits")[head] then return look end
    return {id=rights.visual,model=name,head=head,sex=look.sex,quality=look.quality}
end

function models.create(host,record,mainId,profile)
    local function load()
        local name=record.motion_id
        if mainId then
            local choice=models.activeFashion(record,mainId,profile)
            if not choice then return end
            name=choice.model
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
