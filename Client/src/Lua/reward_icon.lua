local data=require("scripts/client_data")
local currencies = {[1]="coppericon",[2]="goldicon",[14]="execution",[15]="herosoulicon"}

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
            or id>200000 and id<=300000 and "item_spirit" or id>300000 and id<=400000 and "item_jewel"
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

return function(factory,price,prize,style)
    local path,quality,name,resourceKey=display(prize)
    assert(path and quality and quality>=1 and quality<=9)
    assert(CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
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
