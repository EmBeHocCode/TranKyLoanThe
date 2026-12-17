-- Read-only sections of HeroAttrUIAdapter. Each entry owns its measured
-- ListView row, so long translated descriptions do not cover the next row.
local data=require("scripts/client_data")

local function numbers(text)
    local result={}
    for value in (text or ""):gmatch("[^,|]+") do
        assert(value:match("^%d+$"))
        result[#result+1]=tonumber(value)
    end
    return result
end

local function groups(text)
    local result={}
    for entry in (text or ""):gmatch("[^,]+") do
        local pair=numbers(entry)
        assert(#pair>=2)
        result[#result+1]=pair
    end
    return result
end

local function nonempty(value)
    if value and value~="" then return value end
end

local function gift(_,id)
    local row=data.row("herogift","herogift",id)
    return {name=assert(nonempty(row.name)),des=nonempty(row.des),special_gift=tonumber(row.special_gift)}
end

local function skill(_,id)
    local row=data.row("skill","skill",id)
    assert(tonumber(row.id)==id)
    -- des_replace contains Lua expressions. A template view has no verified
    -- active skill / story / Bright Book snapshot. Never execute DB strings.
    local desc=(row.desc or ""):gsub("%[data%d+%]","—")
    return {id=id,name=assert(nonempty(row.name)),desc=desc}
end

local function union(_,id)
    local row=data.row("hero_union","hero_union",id)
    return {id=id,name=assert(nonempty(row.name)),des=nonempty(row.des),
        des_name=nonempty(row.des_name),arrange_piority=tonumber(row.arrange_piority)}
end

local function treasure(_,id)
    local kind=id>100000 and id<=180000 and "item_arm" or id>180000 and id<=200000 and "item_treasure"
        or id>300000 and id<=400000 and "item_jewel"
    local row=data.row("item",assert(kind,"unknown treasure type"),id)
    assert(tonumber(row.id)==id,"treasure mismatch")
    return {name=assert(nonempty(row.name)),quality=assert(tonumber(row.quality)),small_pic=row.small_pic}
end

return function(list,layout,hero,row,owned)
    local env={util=g.util,resPathConst={PublicWordSource="jsonUI/publicSource/word/",PublicSourceIcon="jsonUI/publicSource/icon/"},
        databaseManager={skillReader={getRowById=skill},heroUnionReader={getRowById=union},
            herogiftReader={getRowById=gift}},itemFactory={getRecord=treasure},mainData={userdata={}},
        baseJsonUI={new=function(_,name)
            local panel=layout(name)
            function panel:getSize() return self.root:getSize() end
            return panel
        end}}
    local modules=require("scripts/controller")(nil,{g=env,CCSize=CCSizeMake,CCPoint=ccp})
    env.richTextConst=modules("RichTextConst")
    env.richTextUtil=modules("RichTextUtil")
    env.colorConst=modules("ColorConst")
    env.qualityColourConst=modules("QualityColourConst")

    local function append(name,load)
        local base=modules("AttrItem"..name)
        local item=setmetatable({},{__index=base})
        function item:addChild(panel) self.root=panel.root end
        function item:setSize(size) self.root:setSize(size) end
        if name=="Gift" or name=="Union" then
            function item:_creatLabelName(color,text)
                local label=base._creatLabelName(self,color,text)
                local width=label:getVirtualRenderer():getContentSize().width
                if width>108 then label:setScale(108/width) end
                return label
            end
        end
        item:initLayout()
        item.root:setTouchEnabled(false)
        item.titlePanel:setTouchEnabled(false)
        item._container:setTouchEnabled(false)
        local title=item.panel:getUIByName("Label_title")
        title:setText(lang("hero_attr_title_"..name:lower()))
        title:setVisible(true)
        item.panel:getUIByName("Image_title"):setVisible(false)
        load(item)
        list:pushBackCustomItem(item.root)
    end

    local function section(name,load)
        local ok,why=pcall(append,name,load)
        if not ok then print("Hero info "..hero.templateId.." "..name..": "..tostring(why)) end
    end
    local common,angry=tonumber(row.com_atk),tonumber(row.angry_atk)
    if common and angry then
        section("Skill",function(item)
            function item:getSkillDes(record) return record.desc end
            item:_initSkill({com_atk=common,angry_atk=angry})
        end)
    end
    if row.awake_arm and (owned or row.awake_arm~="") then
        section("Awake",function(item)
            function item:_createItemIcon(id)
                local meta=treasure(nil,id)
                assert((meta.small_pic or ""):match("^[%w_%-]+/[%w_%-]+$"))
                local path="gameImage/icon/"..meta.small_pic..".png"
                assert(CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path,path)
                local icon=setmetatable({},{__index=modules("BaseItemIcon")})
                icon:ctor()
                icon:setItemInfo({dbItem=meta,templateId=id,small_pic=path,num=1},90)
                icon.lblIconNum:setVisible(false)
                return icon.root
            end
            item:setRecord({awake_arm=numbers(row.awake_arm),awake_gift=numbers(row.awake_gift)})
        end)
    end
    if nonempty(row.union_arm_id) or nonempty(row.union_hero_id) or
        (owned and row.union_arm_id=="" and row.union_hero_id=="") then
        section("Union",function(item)
            local record={union_arm_id=groups(row.union_arm_id),union_hero_id=numbers(row.union_hero_id)}
            local active={}
            for _,id in ipairs(owned and hero.attributes.activeUnionIds or {}) do active[id]=true end
            function item:_getHeroUnionState(link) return active[link.id]==true end
            item._getArmUnionState=item._getHeroUnionState
            if owned then item:setHeroInfo({record=record,formationPos=hero.slot})
            else item:setRecord(record) end
        end)
    end
    if row.gift_ids and (owned or row.gift_ids~="") then
        section("Gift",function(item)
            local gifts=groups(row.gift_ids)
            for _,pair in ipairs(gifts) do assert(#pair==2) end
            item:_initGift({gift_ids=gifts},owned and assert(tonumber(hero.evolve)) or 0)
        end)
    end
    if row.birth~=nil then
        section("Des",function(item) item:_initDes({birth=nonempty(row.birth)}) end)
    end
end
