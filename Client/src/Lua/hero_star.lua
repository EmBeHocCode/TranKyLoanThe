-- In HeroDetailPanel the star page is gated by node 29 and hero_destiny_ids.
-- The formation's template star count is not the player's star_level/star_pos.
local data=require("scripts/client_data")
local vi=require("scripts/vi_VN")
local function lang(key) return (assert(vi[key],key)) end
local star={}

local function constellation(record,modules)
    local group=assert(tonumber(record.hero_destiny_ids))
    assert(group>0 and group==math.floor(group))
    local reader=setmetatable({},{__index=modules("HeroDestinyReader")})
    local cache={}
    function reader:getIdsByConditionStr(condition)
        assert(condition==string.format('ids = "%d"',group))
        return data.ids("hero_destiny","hero_destiny",condition)
    end
    function reader:getRowById(id)
        if not cache[id] then
            local row=data.row("hero_destiny","hero_destiny",id)
            assert(tonumber(row.id)==id and tonumber(row.ids)==group)
            cache[id]={id=id,position=assert(tonumber(row.position))}
        end
        return cache[id]
    end
    local positions=reader:getHeroDestinyDataByIds(group)
    -- Baseline 1.4.4199 has four groups of eight in hero_destiny.db and
    -- eight fixed pairs of Image_star/Image_staron in UI_heroDetail_star.
    assert(#positions==8)
    for i,position in ipairs(positions) do
        if i>1 then assert(position.position>positions[i-1].position) end
    end
    return positions
end

function star.open(layout,parent,hero,record,modules,profile,unavailable,message,avatarPath)
    local adapter=modules("HeroStarUpUIAdapter")
    local page=layout("UI_heroDetail_star")
    local function get(name) return page:getUIByName(name) end
    local function blocked()
        if message then message(lang("hero_star_no_state")) else unavailable() end
    end
    page:addEvent(adapter.createEventTable({strengthHandler=blocked,autoStrengthHandler=blocked,onStrengthMax=blocked}))
    page:addTouchBeginSoundMap(adapter.createTabSound())
    -- Clear the layout's sample hero, cost, probability, level and bonus before
    -- mounting the page. Do not invoke setHeroInfo's fallback to progress zero.
    get("Label_hero_name"):setText(hero.isMain and profile.uname or hero.name)
    get("Label_lv"):setText(lang("hero_star_preview"))
    get("Label_gailv"):setText(lang("hero_star_light_rate"))
    get("Label_pro"):setText("—")
    get("Label_wasteValue"):setText("—")
    get("Image_bg2"):setTouchEnabled(true)
    get("Panel_waiting"):setVisible(false)
    get("Panel_waiting"):setTouchEnabled(false)
    get("Image_waiting"):setVisible(false)
    get("Image_attr"):setVisible(false)
    get("Image_bg"):setVisible(false)
    for i=1,8 do
        get("Image_star"..i):setVisible(false)
        get("Image_staron"..i):setVisible(false)
    end
    local ok,positions=pcall(constellation,record,modules)
    local career=tonumber(record.career)
    if ok and career and career==math.floor(career) and career>=1 and career<=5 then
        local path=string.format("jsonUI/uiSource/heroDetail/heroDetail_starBg%d.png",career)
        if CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
            get("Image_bg"):loadTexture(path)
            get("Image_bg"):setVisible(true)
            local last
            for i=1,#positions do
                local icon=get("Image_star"..i)
                icon:setVisible(true)
                icon:setZOrder(2)
                local point=ccp(icon:getPosition())
                if last then
                    local segment=CCDrawNode:create()
                    segment:drawSegment(point,last,1,ccc4f(0xa1,0x69,0x15,1))
                    get("Image_bg2"):addNode(segment)
                end
                last=point
            end
        else ok=false end
    else ok=false end
    local path=avatarPath
    if not hero.isMain then path=require("scripts/hero_portraits")[record.head_pic] end
    local quality=hero.quality or tonumber(record.init_quality)
    local base=modules("BaseItemIcon")
    if path and base.ColorMap[quality] and CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path then
        local icon=setmetatable({},{__index=base})
        icon:ctor()
        icon:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=hero.templateId,num=1},80)
        icon.lblIconNum:setVisible(false)
        get("Panel_touxiang"):addChild(icon.root)
    end
    if not ok then get("Label_lv"):setText(lang("hero_star_unverified")) end
    parent.root:addChild(page.root)
    return page
end

return star
