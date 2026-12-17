-- FashionStrengthPanel owns level previews, talents, prices and button guards.
-- Only the HTTP receipt and a fresh profile may advance the selected outfit.
local data=require("scripts/client_data")
local models=require("scripts/hero_models")
local strength={}

function strength.check(q,id,level,profile,revision,raw)
    assert(type(revision)=="string" and #revision==64 and q.configRevision==revision)
    assert(q.fashionId==id and q.level==level and q.limit==profile.wardrobe.strengthLimit)
    assert(tostring(profile.revision)==q.revision and tonumber(q.copper)==tonumber(profile.copper))
    if level>=q.limit then
        assert(q.reason=="strength_limit")
        return
    end
    local function at(field) return assert(data.fields(raw[field],",")[level]) end
    assert(at("strength_item_use")==q.materialId.."|0" and at("strength_item_num")==q.required.."|0")
    assert(at("strength_copper_num")==q.cost and tonumber(q.held)>=0)
    return {q.materialId,0},{q.required,0},tonumber(q.cost)
end

local function material(id)
    local row=data.row("item_normal","item_normal",id)
    local path="gameImage/icon/"..assert(row.small_pic:match("^item/[%w_.-]+$"))..".png"
    assert(CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
    return {quality=assert(tonumber(row.quality)),name=assert(row.name),path=path}
end

local function resources(env,modules,root,profile,q,item)
    -- Reuse the original combined bar geometry and resource cells. No payment
    -- links or simulated balances. At cap there is no next material quote.
    local combine=modules("ResourcesFreeCombineUI")
    local bar=setmetatable({_container=Layout:create()},{__index=combine})
    local values={{profile.copper,"gameImage/priceIcon/coppericon.png"},{profile.gold,"gameImage/priceIcon/goldicon.png"}}
    if item then table.insert(values,1,{q.held,item.path}) end
    function bar:_createCell()
        local cell=setmetatable({},{__index=modules("ResourcesCell")})
        function cell:addChild(layout) self.root=layout.root end
        function cell:resetData(pair)
            self._imgPuls:setVisible(false)
            self._bgImg:setTouchEnabled(false)
            self._numLbl:setText(tostring(pair[1]))
            local icon=ImageView:create()
            icon:loadTexture(pair[2])
            icon:setScale(self._iconContainer:getSize().height/math.max(1,icon:getSize().height))
            self._iconContainer:addChild(icon)
        end
        cell:ctor()
        function cell:getSize() return self.root:getSize() end
        function cell:setPositionX(x) self.root:setPositionX(x) end
        function cell:setPositionY(y) self.root:setPositionY(y) end
        self._container:addChild(cell.root)
        return cell
    end
    function bar:setPosition(pos) self._container:setPosition(pos) end
    env.config.fixSize=root:getSize()
    bar:regInfo(values)
    root:addChild(bar._container)
end

function strength.open(host,layout,modules,env,user,reader,profile,q,active,close,submit,message)
    local id,level=q.fashionId,user.dress_info[q.fashionId]
    local raw=data.row("fashion","fashion",id)
    local ids,counts,cost=strength.check(q,id,level,profile,require("scripts/hero_visuals").strengthRevision,raw)
    local item=ids and material(q.materialId)
    local main=env.mainData
    local record=setmetatable({strength_item_use={[level]=ids},strength_item_num={[level]=counts},
        strength_copper_num={[level]=cost}},{__index=reader:getRowById(id)})
    local panel=layout("UI_fashion_strength")
    local base=modules("FashionStrengthPanel")
    local function field(name) return panel:getUIByName(name) end
    local view=setmetatable({record=record,panel=panel,current_id=id,proxy={dress_info=user.dress_info}},
        {__index=base})
    user.reinforceMax_fashion,user.copper=q.limit,tonumber(q.copper)
    env.qualityColourConst=modules("QualityColourConst")
    env.itemFactory={getRecord=function(_,key) assert(key==q.materialId);return item end}
    env.util,env.soundConst=g.util,g.soundConst
    env.panelNameConst.bagGuidePanel="bagGuidePanel"
    env.priceTypeConst=modules("PriceTypeConst")
    main.bagData={getNumByTempId=function(_,key) return key==q.materialId and tonumber(q.held) or 0 end}
    for _,name in ipairs({"levelBefore","levelAfter","itemName1","itemName2","copper","num1","num2","max","talent"}) do
        view["label_"..name]=field("Label_"..name)
    end
    for _,name in ipairs({"item1","item2","itemBg","name","talent"}) do view["image_"..name]=field("Image_"..name) end
    for i=1,4 do
        view["image_attr"..i.."_bg"]=field("Image_attr"..i.."_bg")
        for _,name in ipairs({"attrName","attr","attrNew"}) do view["label_"..name..i]=field("Label_"..name..i) end
    end
    view.slot1={addContent=function(_,key)
        assert(key==q.materialId)
        local icon=setmetatable({},{__index=modules("BaseItemIcon")})
        icon:ctor()
        icon:setItemInfo({dbItem={quality=item.quality},small_pic=item.path,templateId=key,num=1},80)
        icon.lblIconNum:setVisible(false)
        view.image_item1:addChild(icon.root)
    end}
    view.image_name:setVisible(record.name_art~=nil)
    if record.name_art then view.image_name:loadTexture("gameImage/icon/"..record.name_art..".png") end
    -- UIEffectUtil adds native nodes to a Widget. The Dev layout wrapper
    -- exposes lookup/events separately from its native root.
    view.panel=panel.root
    view:addEffectName(record)
    view.panel=panel
    view.image_itemBg:setVisible(ids~=nil)
    view.label_max:setVisible(not ids)
    view:update()
    resources(env,modules,panel.root,profile,q,item)
    function view:close() if active(panel) then close(panel) end end
    function view:onButtonStrengthAuto()
        if active(panel) then message("Chưa xác minh chi phí cường hóa tự động. Chưa trừ đồ.") end
    end
    function view:onButtonStrength()
        if not active(panel) then return end
        if q.reason=="fashion_attributes_unavailable" then return message("Chưa thể tính lại thuộc tính bộ đang mặc.") end
        base.onButtonStrength(self)
    end
    function view.proxy:sendReinforce(selected,price)
        if active(panel) and id==selected and price==cost and (q.reason==nil or type(q.reason)=="userdata") then
            submit(panel,q)
        end
    end
    for _,name in ipairs({"Button_strength","Button_strength_auto"}) do
        field(name):enableTitleStroke(ccc3(0x82,0x3d,0x0f),1,true)
    end
    panel:addEvent(view:createEventTable())
    panel:addTouchBeginSoundMap(view:createTabSound())
    local location=field("Panel_location")
    local portrait,key=models.standing(assert(tonumber(record.lihui_id[user.sex])),host.log)
    panel.release=function() if key then models.releaseStanding(key);key=nil end end
    location:addChild(portrait)
    portrait:setPosition(ccp(0,0))
    return panel
end

return strength
