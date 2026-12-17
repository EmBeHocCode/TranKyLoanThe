-- Read-only sections of HeroAttrUIAdapter. Each entry owns its measured
-- ListView row, so long translated descriptions do not cover the next row.
local data=require("scripts/client_data")
local vi=require("scripts/vi_VN").heroInfo

-- Cocos splits normal RichElementText at character boundaries. The original
-- ADV_TEXT path lays out one Label as a unit, keeping colours and native heights.
local function wordRuns(runs,defaults,types)
    local result={}
    local previous
    for _,run in ipairs(runs) do
        local kind=run.type or defaults.type or types.TYPE_NORMAL_TEXT
        local text=run.text
        if kind~=types.TYPE_NORMAL_TEXT or not text or text:find("[\r\n]") then
            result[#result+1]=run
            previous=nil
        else
            text=text:gsub(",([^%s%d])",", %1"):gsub("(%d)%s+%%","%1%%")
            if previous and (text:match("^%s") or previous.text:match("%)$") and text:match("^%S")) then
                previous.text=previous.text:gsub("%s*$","").." "
            end
            local first=#result+1
            for word,space in text:gmatch("(%S+)(%s*)") do
                -- Preserve the label and its signed bonus together, e.g. HP +7.5%.
                if #result>=first and (word:match("^%+%d") or word:match("^＋%d")) then
                    previous.text=previous.text..word..space
                else
                    previous={type=types.TYPE_ADV_TEXT,text=word..space,
                        fontName=run.fontName or defaults.fontName or "FZYHK--GBK1-0.ttf",
                        fontSize=run.fontSize or defaults.fontSize or 20,color=run.color or defaults.color}
                    result[#result+1]=previous
                end
            end
        end
    end
    return result
end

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
    local desc=nonempty(row.des)
    if desc then
        local key=desc:gsub("%s+",""):gsub("：",":"):gsub("％","%%"):gsub("。$","")
        desc=vi.giftDescriptions[key] or desc
    end
    return {name=assert(nonempty(row.name)),des=desc,special_gift=tonumber(row.special_gift)}
end

-- AttrItemSkill.getSkillDes indexes des_replace from one. Accept only a
-- literal assignment, never dynamically evaluate code from the database.
-- The template excludes replacement skills, Story and Bright Book bonuses.
local inspected={}
local function skill(_,id)
    local handlers={}
    local row=data.row("skill","skill",id,handlers)
    assert(tonumber(row.id)==id)
    local values={}
    local raw=(row.des_replace or ""):gsub("\\~",",")
    local handler=handlers.des_replace
    local shape=raw=="" and "missing" or "expression"
    if handler=="array" and #raw<=4096 then
        for index,entry in ipairs(data.fields(raw,",")) do
            -- An empty element can change the original array's indices.
            if not entry:find("%S") then break end
            local literal=entry:match("^%s*data%s*=%s*(%-?%d+%.?%d*)%s*;?%s*$")
            local value=literal and tonumber(literal)
            if value and math.abs(value)<math.huge then
                values[index]=tostring(value)
                if index==1 then shape="literal" end
            end
        end
    end
    local found,total=0,0
    local desc=(row.desc or ""):gsub("%[data(%d+)%]",function(index)
        total=total+1
        local value=values[tonumber(index)]
        if value then found=found+1; return value end
        return "—"
    end)
    desc=desc:gsub("—[ \t]*%%","—"):gsub("—[ \t]*％","—"):gsub("[ \t]+([,%.!%?])","%1")
    -- Translate only observed complete sentences, after resolving the original placeholders.
    local key=desc:gsub("%s+",""):gsub("％","%%"):gsub("。$","")
    desc=vi.skillDescriptions[key] or desc
    if total>0 and not inspected[id] then
        inspected[id]=true
        local kind=handler=="array" and "array" or "other"
        print("Hero skill template "..id.." "..kind.." "..shape.." resolved "..found.."/"..total)
    end
    return {id=id,name=assert(nonempty(row.name)),desc=desc}
end

local function union(_,id)
    local row=data.row("hero_union","hero_union",id)
    return {id=id,name=assert(nonempty(row.name)),des=nonempty(row.des),
        des_name=nonempty(row.des_name),arrange_piority=tonumber(row.arrange_piority)}
end

-- HeroFormationData.updateUnionMap indexes both HTID and prototype, but only
-- for the deployed lineup. These colours describe the snapshot, not a grant
-- of the separate team attributes calculated by HeroAttrInfo.
local function activeAuras(hero,formation,ids,rows)
    if type(formation)~="table" or type(hero.slot)~="number" then return end
    local deployed,slots={},{}
    for _,entry in pairs(formation) do
        local slot=entry.slot
        if type(slot)~="number" or slot<1 or slot>6 or slot%1~=0 or slots[slot] then return end
        local tid=entry.templateId
        if type(tid)~="number" then return end
        local prototype=entry.prototypeId or entry.prototype
        if not prototype then prototype=tonumber(data.row("hero","hero",tid).prototype) end
        if type(prototype)~="number" or prototype<=0 then return end
        slots[slot]=entry
        deployed[tid],deployed[prototype]=true,true
    end
    local owner=slots[hero.slot]
    if not owner or not hero.id or owner.id~=hero.id or owner.templateId~=hero.templateId then return end
    -- HeroInfo.getAuraInfo compares each condition in the original order.
    local active={}
    for _,id in ipairs(ids) do
        local row=rows[id]
        local threshold=tonumber(row.condition_num)
        if not threshold or threshold<1 or threshold%1~=0 then return end
        local count=0
        for _,tid in ipairs(numbers(row.condition_ids)) do
            if deployed[tid] then count=count+1 end
            if count>=threshold then active[#active+1]=id; break end
        end
    end
    return active
end

local function treasure(_,id)
    local kind=id>100000 and id<=180000 and "item_arm" or id>180000 and id<=200000 and "item_treasure"
        or id>300000 and id<=400000 and "item_jewel"
    local row=data.row("item",assert(kind,"unknown treasure type"),id)
    assert(tonumber(row.id)==id,"treasure mismatch")
    return {name=assert(nonempty(row.name)),quality=assert(tonumber(row.quality)),small_pic=row.small_pic,sourceTable=kind}
end

return function(list,layout,hero,row,owned,guide)
    local env={util=g.util,resPathConst={PublicWordSource="jsonUI/publicSource/word/",PublicSourceIcon="jsonUI/publicSource/icon/"},
        databaseManager={skillReader={getRowById=skill},heroUnionReader={getRowById=union},
            herogiftReader={getRowById=gift}},itemFactory={getRecord=treasure},mainData={userdata={}},
        baseJsonUI={new=function(_,name)
            local panel=layout(name)
            function panel:getSize() return self.root:getSize() end
            return panel
        end}}
    local modules=require("scripts/controller")(nil,{g=env,CCSize=CCSizeMake,CCPoint=ccp,AudioEngine=guide})
    env.richTextConst=modules("RichTextConst")
    local rich=modules("RichTextUtil")
    env.richTextUtil=setmetatable({}, {__index=rich})
    function env.richTextUtil:createRichTextFromTable(runs,size,defaults)
        local words=wordRuns(runs,defaults or {},env.richTextConst)
        return rich.createRichTextFromTable(self,words,size,defaults)
    end
    env.colorConst=modules("ColorConst")
    env.qualityColourConst=modules("QualityColourConst")

    local function append(name,load)
        local base=modules("AttrItem"..name)
        local item=setmetatable({},{__index=base})
        function item:addChild(panel) self.root=panel.root end
        function item:setSize(size) self.root:setSize(size) end
        if name=="Gift" or name=="Union" or name=="Aura" then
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
        title:setText(name=="Skill" and vi.baseSkillTitle or name=="Aura" and vi.auraTitle
            or lang("hero_attr_title_"..name:lower()))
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
                if guide then
                    -- AttrItemAwake owns the tap, sound and item route. Skill and
                    -- union descriptions in this detail view are plain labels.
                    env.panelNameConst={bagGuidePanel="bagGuidePanel"}
                    env.moduleManager={open=function(route,args)
                        if args.data==id then guide.open(route,args,meta.sourceTable) end
                    end}
                    self:addIconEvnet(icon.root,id,"item")
                end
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
    local function aura()
        if not nonempty(row.aura_id) then return end
        section("Aura",function(item)
            local ids,rows={},{}
            for _,id in ipairs(numbers(row.aura_id)) do
                local ok,entry=pcall(data.row,"hero_aura","hero_aura",id)
                if ok and id>0 and tonumber(entry.id)==id and nonempty(entry.name) and nonempty(entry.des) then
                    ids[#ids+1]=id
                    rows[id]={name=entry.name,des=entry.des,des_name=nonempty(entry.des_name),
                        condition_num=entry.condition_num,condition_ids=entry.condition_ids}
                else
                    print("Hero info "..hero.templateId.." unavailable aura "..id)
                end
            end
            assert(#ids>0,"no readable aura")
            env.databaseManager.heroAuraReader={getRowById=function(_,id) return assert(rows[id]) end}
            local record={aura_id=ids}
            local ok,active=pcall(activeAuras,hero,owned and guide and guide.formationHeroes,ids,rows)
            if ok and active then
                item:setHeroInfo({record=record,getAuraInfo=function() return active end})
            else
                item:setRecord(record)
            end
        end)
    end
    -- HeroAttrUIAdapter.setHtid inserts Aura before Gift. getClassList
    -- appends it after the owned hero's progression talents instead.
    if not owned then aura() end
    if row.gift_ids and (owned or row.gift_ids~="") then
        section("Gift",function(item)
            local gifts=groups(row.gift_ids)
            for _,pair in ipairs(gifts) do assert(#pair==2) end
            item:_initGift({gift_ids=gifts},owned and assert(tonumber(hero.evolve)) or 0)
        end)
    end
    if owned then aura() end
    if row.birth~=nil then
        section("Des",function(item) item:_initDes({birth=nonempty(row.birth)}) end)
    end
end
