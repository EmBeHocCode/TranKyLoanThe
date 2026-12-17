local data=require("scripts/client_data")
local currencies = {[1]="coppericon",[2]="goldicon",[14]="execution",[15]="herosoulicon"}

local function packaged(path)
    local full=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
    return full and full~="" and full~=path
end

-- PriceIconFactory._createItem uses SpiritItemIcon for ItemFactory's
-- (200000,300000] range. It has its own frame, scale and amount placement.
local function spirit(prize,style,host)
    local row=data.row("item","item_spirit",prize.templateId)
    assert(tonumber(row.id)==prize.templateId,"spirit template mismatch")
    assert(packaged("jsonUI/publicSource/icon/public_icon_zhanhunbag.png"),"missing spirit frame")
    local effect=row.effect_name
    if effect=="" then effect=nil end
    local path
    if effect then
        assert(effect:match("^[%w_-]+$") and host and host.armature,"invalid spirit effect")
        for _,ext in ipairs({".xmlb",".plistb",".pvr.ccz"}) do
            local file="ArmatureRes/spirit/"..effect..ext
            assert(packaged(file),file)
        end
    else
        assert((row.small_pic or ""):match("^[%w_-]+/[%w_-]+$"),"missing spirit icon for "..prize.templateId)
        path="gameImage/icon/"..row.small_pic..".png"
        assert(packaged(path),path)
    end
    local node=Layout:create()
    local env={util=g.util}
    local mod=require("scripts/controller")({["ui.BaseUI"]={ctor=function() end}},
        {g=env,CCSize=CCSizeMake,CCPoint=ccp})
    env.itemQualityConst=mod("ItemQualityConst")
    env.itemIconSizeTypeConst=mod("ItemIconSizeTypeConst")
    local icon=setmetatable({addChild=function(_,child) node:addChild(child) end,
        setSize=function(_,size) node:setSize(size) end},{__index=mod("SpiritItemIcon")})
    function icon:addEffect(name)
        host.armature("spirit/"..name)
        local sprite=assert(CCArmature:create(name),name)
        self.effectSprite=sprite
        self.icon:addNode(sprite)
        sprite:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(1/60),
            CCCallFunc:create(function() sprite:getAnimation():playWithIndex(0) end)))
    end
    icon:ctor()
    local size=mod("PriceTypeConst").getIconWidthByType(style)
    icon:setItemInfo({dbItem={effect_name=effect,quality=tonumber(row.quality)},small_pic=path,
        templateId=prize.templateId,num=prize.amount},size)
    return node,row.name,tonumber(row.quality)
end

local function display(prize)
    local kind,id=prize.type,prize.templateId
    if currencies[kind] then
        local row=data.row("priceicon","resource_des",kind)
        return "gameImage/priceIcon/"..currencies[kind]..".png",tonumber(row.quality) or 1,row.name or row.resource_name
    end
    local key,quality,name,resourceKey
    if kind==5 then
        local row=data.row("hero","hero",id)
        key,quality,name=row.head_pic,row.init_quality,row.name
        resourceKey=row.resourceKey
    elseif kind==4 then
        local tableName=id>10000 and id<=20000 and "item_normal" or id>20000 and id<=30000 and "item_direct"
            or id>30000 and id<=40000 and "item_randgift" or id>50000 and id<=60000 and "item_soul"
            or id>100000 and id<=180000 and "item_arm" or id>180000 and id<=200000 and "item_treasure"
            or id>300000 and id<=400000 and "item_jewel"
            or id>1100000 and id<=1200000 and "item_godarm_gem"
            or id>3100000 and id<=3200000 and "item_fragment"
        if not tableName then return end
        local row=data.row(tableName=="item_normal" and tableName or "item",tableName,id)
        key,quality,name=row.small_pic,row.quality,row.name
        resourceKey=row.resourceKey
    end
    if type(key)=="string" and key:match("^[%w_]+/[%w_.-]+$") then
        return "gameImage/icon/"..key..".png",tonumber(quality),name,resourceKey
    end
end

return function(factory,price,prize,style,host)
    if prize.type==4 and prize.templateId>200000 and prize.templateId<=300000 then
        return spirit(prize,style,host)
    end
    local path,quality,name,resourceKey=display(prize)
    assert(path and quality and quality%1==0 and quality>=1 and quality<=13,
        "unsupported reward icon "..prize.type.."/"..prize.templateId)
    assert(packaged(path),path)
    local frame="gameImage/frame/frame_"..quality..".png"
    assert(packaged(frame),frame)
    function factory:getPriceIconPath() return path end
    function factory:getPriceQualityByTypeAndID() return quality end
    local node=Layout:create()
    local image
    price.regInfo({addChild=function(self,child)
            if child~=self.frameImg and not image then image=child end
            node:addChild(child)
        end,
        setSize=function(_,size) node:setSize(size) end},prize.type,prize.amount,style,true,false)
    if image and resourceKey then require("scripts/content_assets").style(image,resourceKey,"reward") end
    return node,name,quality
end
