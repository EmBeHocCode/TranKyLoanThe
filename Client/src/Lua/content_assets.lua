-- Immutable template metadata. The Cocos texture cache owns image data.
local manifest=require("scripts/content_manifest")
local module={revision=manifest.revision}
local templates,keys={},{}
local states=setmetatable({},{__mode="k"})
for _,row in ipairs(manifest.templates) do
    local source=({hero="hero/hero",item="item_normal/item_normal",equipment="item/item_arm"})[row.kind]
    templates[source.."/"..row.templateId]=row
    keys[row.key]=row
end

function module.row(database,tableName,id)
    local entry=templates[database.."/"..tableName.."/"..tostring(id)]
    if not entry then return end
    local icon=entry.path:match("^gameImage/icon/(.*)%.png$")
    -- Consumers normalize fields in place. Never share a mutable native row.
    local row={id=tostring(id),name=entry.name,quality=tostring(entry.quality),resourceKey=entry.key}
    if entry.kind=="hero" then
        row.head_pic,row.init_quality,row.prototype=icon,row.quality,tostring(entry.prototypeId)
        row.motion_id=entry.motionKey
    elseif entry.kind=="equipment" then
        row.small_pic,row.type,row.if_exp,row.if_not_equip=icon,tostring(entry.equipType),"0","0"
    else
        row.small_pic,row.type,row.bag_type=icon,"1",entry.bagType.."|1"
    end
    return row
end

function module.model(node,key,context)
    local entry=keys[key]
    local rule=entry and entry.modelDisplay and entry.modelDisplay[context]
    if not rule then return end
    local size=node:getContentSize()
    if rule.size and (size.width<=0 or size.height<=0) then return false end
    return module.apply(node,rule,size.width,size.height)
end

function module.apply(node,rule,width,height)
    if not rule then return end
    local base=states[node]
    if not base then
        base={x=node:getPositionX(),y=node:getPositionY(),sx=node:getScaleX(),sy=node:getScaleY(),
              anchor=node:getAnchorPoint()}
        states[node]=base
    end
    local dx,dy=0,0
    if rule.offset then dx,dy=rule.offset[1],rule.offset[2] end
    node:setPosition(ccp(base.x+dx,base.y+dy))
    node:setAnchorPoint(rule.anchor and ccp(rule.anchor[1],rule.anchor[2]) or base.anchor)
    if rule.crop then
        local crop=rule.crop
        local sprite=node.getVirtualRenderer and node:getVirtualRenderer() or node
        if not sprite.setTextureRect then sprite=tolua.cast(sprite,"CCSprite") end
        if not sprite or not sprite.setTextureRect then return false end
        width,height=crop[3],crop[4]
        sprite:setTextureRect(CCRectMake(crop[1],crop[2],width,height))
    end
    local sx,sy=base.sx,base.sy
    if rule.size then
        sx,sy=rule.size[1]/width,rule.size[2]/height
        if rule.aspect~="stretch" then
            sx=(rule.aspect=="fill" and math.max or math.min)(sx,sy)
            sy=sx
        end
    end
    node:setScaleX(sx*(rule.scale or 1))
    node:setScaleY(sy*(rule.scale or 1))
    return true
end

-- The original PriceIcon controller already loads and sizes its image.
-- Keep that size as the base and leave its frame and labels untouched.
function module.style(node,key,context)
    local entry=keys[key]
    if not entry then return false end
    local rule=entry.display and (entry.display[context] or
        (context=="equipment" or context=="roster") and entry.display.bag)
    if rule or states[node] then
        local ok,result=pcall(module.apply,node,rule or {},entry.width,entry.height)
        if not ok or not result then
            node:loadTexture(entry.path)
            pcall(module.apply,node,{},entry.width,entry.height)
            return false
        end
    end
    return true
end

function module.load(node,key,context)
    local entry=keys[key]
    if not entry then
        if states[node] then
            module.apply(node,{},1,1)
            states[node]=nil
        end
        return false
    end
    node:loadTexture(entry.path)
    return module.style(node,key,context)
end
return module
