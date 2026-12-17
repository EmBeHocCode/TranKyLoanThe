-- Read-only wardrobe. The profile certifies only the built-in look. Neither
-- browsing nor the grid's selection grants an item or applies its attributes.
local data=require("scripts/client_data")
local models=require("scripts/hero_models")
local attributes=require("scripts/hero_attributes")

local function pairsOfNumbers(value)
    local result={}
    if value and value~="" then
        for _,pair in ipairs(data.fields(value,",")) do
            local key,n=pair:match("^(%d+)|([%-%.%d]+)$")
            result[#result+1]={assert(tonumber(key)),assert(tonumber(n))}
        end
    end
    return result
end

local function catalog(sex)
    local rows={}
    local reader={getAllIds=function() return data.ids("fashion","fashion") end}
    function reader:getRowById(id)
        if rows[id] then return rows[id] end
        local row=data.row("fashion","fashion",id)
        local result={id=id,quality=assert(tonumber(row.quality)),is_infinite=assert(tonumber(row.is_infinite)),
            model=data.fields(row.model,","),icon=data.fields(row.icon,","),is_scale=row.is_scale,
            base_attr=pairsOfNumbers(row.base_attr),grow_attr=pairsOfNumbers(row.grow_attr),
            lihui_id=data.fields(row.lihui_id,","),default_sound=data.fields(row.default_sound or "",","),
            name_art=row.name_art and row.name_art:match("^fashion/[%w_-]+$"),name=row.name}
        assert(result.icon[sex]:match("^fashion/[%w_-]+$") and result.model[sex]:match("^[%w_-]+$"))
        local title=row.name_art_effect
        if title and title:match("^[%w_-]+$") then
            local path="ArmatureRes/common/"..title..".xmlb"
            if CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
                result.name_art_effect=title
                result.title_scale=assert(tonumber(row.title_scale))
            end
        end
        rows[id]=result
        return result
    end
    return reader
end

return function(host,layout,profile,context,current,close,message)
    if not profile.defaultAppearance or not context.info or not context.info.isProtagonist
        or context.gate(67)~=true then return end
    local cfg=data.row("current_config","current_config",1)
    local look=assert(models.defaultFashion(context.record,context.info.htid,profile,cfg))
    local defaults={}
    for _,value in ipairs(data.fields(cfg.default_fashion_ids,",")) do defaults[assert(tonumber(value))]=true end
    assert(defaults[look.id])
    local user={sex=look.sex,utid=profile.utid,default_fashion_id=look.id,default_fashion_ids=defaults,
        dress_id=look.id,dress_info={[look.id]=1},dress_new={},dress_expire={}}
    -- attr_dress_id stays unknown until an authoritative wardrobe is available.
    local reader=catalog(look.sex)
    local env={databaseManager={fashionReader=reader,heroReader={getRowById=function() return {sex=look.sex} end},
        currentConfigReader={getConfig=function() return cfg end}},
        mainData={userdata=user,fashionBrightBookData={getSlotIsActivateById=function() return false end}},
        config={qualityEffectOpen=false},resPathConst={Frame="gameImage/frame/"},
        baseJsonUI={new=function(_,name) return layout(name) end}}
    env.assetManager={loadRes=function(_,path) host.armature(path) end}
    local modules=require("scripts/controller")({["ui.UIEffectUtil"]=require("scripts/ui/UIEffectUtil")},
        {g=env,CCSize=CCSizeMake,CCPoint=ccp})
    local base,cell,proxyBase=modules("FashionPanel"),modules("FashionItem"),modules("FashionProxy")
    env.databaseManager.affixReader=attributes.reader(modules)
    local proxy=setmetatable({},{__index=proxyBase})
    proxy:init()
    local panel=layout("UI_fashion_main")
    local function field(key) return panel:getUIByName(key) end
    local function show(key,value)
        local button=field(key)
        button:setVisible(value)
        button:setTouchEnabled(value)
    end
    local function unsupported()
        if current(panel) then message("Chỉ xem thử. Chưa đồng bộ quyền và giao dịch Thời Trang.") end
    end
    local state=setmetatable({panel=panel,proxy=proxy,hero_isLihui=false},{__index=base})
    function state:close() close(panel) end
    panel.back=function() state:close() end
    panel.onDismiss=function() state:removeHeroSound(); state:removeHeroView(); state:removeTime() end
    for _,key in ipairs({"EquipLooks","EquipAttr","Strength","Reborn","Huoqu","Card","Qiehuan"}) do
        state["onButton"..key]=unsupported
    end
    function state:onButtonHuoqu()
        if not current(panel) then return end
        local outfit=reader:getRowById(self.current_id)
        local route=outfit.is_infinite==0 and "Cỗ Máy Thời Gian" or "Hoạt Động"
        message(outfit.name.." · Chỉ xem thử. Chưa đồng bộ "..route..".")
    end
    state.onBrightBook=unsupported
    state.onPanelTouch=unsupported
    for _,key in ipairs({"equip","equip_attr","equip_looks","huoqu","qiehuan","book","bright_book","strength","reborn"}) do
        state["button_"..key]=field("Button_"..key)
    end
    for _,key in ipairs({"name","bgRight","red","timeBg"}) do state["image_"..key]=field("Image_"..key) end
    for i=1,4 do
        for _,key in ipairs({"attrName","attr","stengthName","strengthAttr"}) do
            state["label_"..key..i]=field("Label_"..key..i)
        end
    end
    state.panel_have=field("Panel_have")
    state.panel_location=field("Panel_location")
    state.image_red:setVisible(false)
    show("Button_bright_book",context.gate(186)==true)
    state.button_huoqu:setTitleText("Cách nhận")
    local events=state:createEventTable()
    events.Button_equip=unsupported
    panel:addEvent(events)
    panel:addTouchBeginSoundMap(state:createTabSound())
    local list=field("ListView_item")
    state.listView={pushBackCustomItem=function(_,item) list:pushBackCustomItem(item.root) end}
    function cell:new()
        local item=setmetatable({proxy=proxy},{__index=self})
        function item:addChild(child)
            self.root=child.root
            self.root:setSize(CCSizeMake(125,115))
        end
        function item:onTouch()
            if current(panel) then cell.onTouch(self) end
        end
        item:initLayout()
        return item
    end
    -- Reuse the stock sort, selection, expiry badge, stat labels and list callbacks.
    -- Keep the model and title empty for missing assets, never reuse the last preview.
    function state:removeHeroSound()
        if self.soundId then SimpleAudioEngine:sharedEngine():stopEffect(self.soundId); self.soundId=nil end
    end
    function state:playHeroSound(raw)
        local id=tonumber(raw)
        if not id or CCUserDefault:sharedUserDefault():getBoolForKey("tranky.offline.effects.disabled") then return end
        local ok,sound=pcall(data.row,"sound","sound",id)
        local key=ok and sound and (sound.resource or ""):match("^(AUDIO_[%w_-]+)$")
        if not key then return end
        local path="sound/"..key..".mp3"
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)==path then return end
        self.soundId=SimpleAudioEngine:sharedEngine():playEffect(path,false)
        if host.log then host.log("Fashion voice "..id.." handle "..tostring(self.soundId)) end
    end
    function state:addArmature()
        local outfit=reader:getRowById(self.current_id)
        local motion=outfit.model[look.sex]
        if not require("scripts/hero_visuals").models[motion] then
            if current(panel) then message("Chưa xác minh khung hình của "..outfit.name..".") end
            return
        end
        host.armature("hero/"..motion)
        self.armature=models.anchoredNpc(assert(CCArmature:create(motion)),outfit.is_scale)
        self.armature:setPosition(ccp(0,25))
        self.armature:setScale(1.38)
        self.panel_location:addNode(self.armature)
    end
    function state:update()
        base.update(self)
        local selected=self.current_id
        local builtIn=selected==look.id
        -- Never imply a selectable attribute slot or an equippable item from a preview.
        show("Button_equip_attr",false)
        show("Button_equip_looks",false)
        show("Button_huoqu",not builtIn)
        for _,key in ipairs({"strength","reborn","equip"}) do
            local button=self["button_"..key]
            button:setTouchEnabled(builtIn and button:isVisible())
        end
        for i=1,4 do
            attributes.fitLabel(self["label_attrName"..i],self["label_attr"..i])
            attributes.fitLabel(self["label_stengthName"..i],self["label_strengthAttr"..i])
        end
        if host.log then host.log("Fashion preview "..selected.." default "..look.id) end
    end
    state:initFashionItem()
    state:onSelectItem(look.id)
    return panel
end
