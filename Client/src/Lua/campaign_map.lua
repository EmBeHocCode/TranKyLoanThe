-- A read-only view of the authoritative campaign snapshot. No fight, story,
-- chest or guide progress is acknowledged by opening a map.
local data=require("scripts/client_data")
local map={}
local function optionalNumber(v)
    if v==nil or v==(cjson or require("cjson")).null then return nil end
    assert(type(v)=="number","Invalid numeric field")
    return v
end
local function number(v)
    local n=tonumber(v)
    assert(n and math.abs(n)<=2147483647,"Invalid map number")
    return n
end
local function id(v)
    local n=number(v)
    assert(n>0 and n%1==0,"Invalid map id")
    return n
end
local function pair(raw)
    local p=data.fields((raw:gsub(",","|")),"|")
    assert(#p==2,"Invalid map pair")
    return {number(p[1]),number(p[2])}
end
local function path(key)
    assert(type(key)=="string" and key:match("^[%w_%-/]+$") and not key:match("^/")
        and not key:find("//",1,true),"Invalid image key")
    return key
end
local function exists(file)
    local full=CCFileUtils:sharedFileUtils():fullPathForFilename(file)
    return full and full~="" and full~=file
end
local function row(db,kind,key)
    local r=data.row(db,kind,key)
    assert(id(r.id)==key,kind.." key mismatch")
    return r
end
local function packagedEffect(folder,name)
    local base="ArmatureRes/"..folder.."/"..name
    return exists(base..".xmlb") and exists(base..".plistb") and exists(base..".pvr.ccz")
end

-- Validate the linked list before invoking BackgroundReader.getIdArrById.
-- Its native loop assumes the catalog is acyclic.
local function backgrounds(chapter)
    local first=id(row("copy_small","copyBg",chapter).bg)
    local key,rows,effects,missing=first,{},{},{}
    while key do
        assert(not rows[key],"Cycle in chapter background")
        local raw=row("background","background",key)
        local r={id=key,pic=path(raw.pic)}
        local image="gameImage/copyBg/"..r.pic..".jpg"
        assert(exists(image),image)
        rows[key]=r
        local i,out=1,1
        while true do
            local value=raw["bg_effect_"..i]
            if not value or value=="" then break end
            local parts=data.fields((value:gsub("\\~",",")),",")
            assert(#parts==3,"Invalid background effect")
            local effectId=id(parts[1])
            local effect=path(row("background","backgroundeffect",effectId).name)
            if packagedEffect("common",effect) then
                effects[effectId]={name=effect}
                r["bg_effect_"..out]={effectId,pair(parts[2]),pair(parts[3])}
                out=out+1
            else missing[effect]=true end
            i=i+1
        end
        local nextId=raw.next_background_id
        if nextId and nextId~="" then r.next_background_id=id(nextId) end
        key=r.next_background_id
    end
    return first,rows,effects,missing
end

local function portrait(key)
    local raw=row("picture_offset","picture_offset",key)
    local function optional(v) return v and v~="" and pair(v) or {} end
    local pic={pic_id=path(raw.pic_id),pic_offset=pair(raw.pic_offset),pic_flip=tonumber(raw.pic_flip),
        scale=optional(raw.scale),centre_offset=optional(raw.centre_offset)}
    local stem="gameImage/"..pic.pic_id
    pic.url=stem..".png"
    if not exists(pic.url) then
        pic.url=stem..".pvr.ccz"
        assert(exists(pic.url),pic.url)
    end
    return pic
end

function map.read(chapter)
    assert(chapter.open==true and (chapter.kind==1 or chapter.kind==2),"Closed chapter")
    local normal=chapter.kind==1
    local raw=row(normal and "copy" or "copy_small",normal and "copy" or "copy_elite",chapter.id)
    assert(id(raw.copy_type)==chapter.kind and id(raw.strongh_number)==#chapter.stages
        and chapter.passed>=0 and chapter.passed<=#chapter.stages and chapter.passed%1==0,"Chapter mismatch")
    local first,tiles,effects,missing=backgrounds(chapter.id)
    local result={first=first,tiles=tiles,effects=effects,missing=missing,points={},visible={},pictures={},boxes={}}
    local scene={}
    result.scene=scene
    if tonumber(raw.if_effect)==1 then
        -- Before/after variants depend on a first-entry flag absent from the API.
        missing["transfer-state"]=true
    elseif raw.effect and raw.effect~="" then
        local parts=data.fields(raw.effect,",")
        assert(#parts%3==0,"Invalid scene effects")
        for i=1,#parts,3 do
            local name=path(parts[i])
            if packagedEffect("sceneEffect",name) then
                scene[#scene+1]=name
                scene[#scene+1]=number(parts[i+1])
                scene[#scene+1]=number(parts[i+2])
            else missing[name]=true end
        end
    end
    local positions={}
    for _,key in ipairs(data.ids("copy","stronghPos")) do positions[key]=true end
    for i,stage in ipairs(chapter.stages) do
        local key=id(raw["strongh_"..i])
        assert(stage.id==key and not result.points[key] and type(stage.open)=="boolean","Stage mismatch")
        local src=row("copy","strongh",key)
        assert(id(src.at_copy_id)==chapter.id,"Wrong stage owner")
        local p={id=key,chapterId=chapter.id,name=src.name,combat=tonumber(src.combat) or 0,
            stronghType=tonumber(src.strongh_type),difficulties=tonumber(src.difficlties) or 1,
            maxStarNum=tonumber(src.star_number),hasBox=tonumber(src.is_box_reward)==1}
        result.points[key]=p
        if p.hasBox or stage.open then
            if positions[key] then
                local pos=row("copy","stronghPos",key)
                p.pos=pair(pos.pos)
                p.boxPos=pos.boxPos and pos.boxPos~="" and pair(pos.boxPos) or {p.pos[1]+100,p.pos[2]}
            else
                p.pos=pair(src.strongh_location)
                p.boxPos=p.pos
            end
        end
        if p.hasBox then result.boxes[#result.boxes+1]=p.boxPos end
        if stage.open then
            assert(type(p.name)=="string" and #p.name>0 and id(p.maxStarNum)<=3,"Invalid point")
            local max,stars=optionalNumber(stage.maxStars),optionalNumber(stage.stars)
            assert(not max or max==p.maxStarNum,"Star rules differ")
            p.levelLimit=number(src.level_require)
            p.enterEffectId=tonumber(src.enter_sound) or 58
            p.infoHeroHalfPic=tonumber(src.half_length)
            p.stage=stage
            p.sourceCost=tonumber(src.stamina_cost_win)
            p.sourceEntry=tonumber(src.stamina_cost_lose)
            p.sourceReward=tonumber(src.normal_player_reward)
            p.sourceLimit=tonumber(src.default_limit)
            p.displayItems=src.show_loops
            p.conditions=src.get_star
            p.previews={src.star_reward1,src.star_reward2,src.star_reward3}
            p.icon=id(src.icon_id)
            result.pictures[p.icon]=result.pictures[p.icon] or portrait(p.icon)
            if i<=chapter.passed then
                if stars~=nil then
                    assert(stars>=0 and stars<=p.maxStarNum and stars%1==0,"Invalid stage score")
                    p.stars=stars
                end
            else
                assert(stars==nil,"Score without clear")
                p.stars=0
            end
            result.visible[#result.visible+1]=key
        end
    end
    assert(#result.visible>0,"No accessible stage")
    return result
end

local function container(root)
    return {addChild=function(_,item) root:addChild(item.root) end,
        removeAllChildrenWithCleanup=function() root:removeAllChildrenWithCleanup(true) end}
end

function map.render(host,layout,chapter,record,level,active,leave,message,unavailable,adjacent,navigate,formation)
    local model=map.read(chapter)
    local panel=layout("UI_cuplicate_main")
    local function field(key) return panel:getUIByName(key) end
    local proxy={ins=function(self) return self end,getCopyIDs=function() return model.visible end,
        getCopyStarNum=function(_,key) return assert(model.points[key].stars) end}
    local detached={ins=function() return nil end}
    local size=CCDirector:sharedDirector():getVisibleSize()
    local localRecord=setmetatable({sceneEffect=model.scene},{__index=record})
    local db={copyReader={getCopyInfoById=function(_,key) return assert(model.points[key]) end},
        copyChapterReader={getCopyChapterInfoById=function() return localRecord end},
        copyBgReader={getRowById=function() return {bg=model.first} end},
        backgroundEffectReader={getRowById=function(_,key) return assert(model.effects[key]) end}}
    local env={databaseManager=db,config={max_desigh_h=768,visibleSize=size},
        util=setmetatable({dealNumToWanStr=tostring},{__index=g.util}),
        resPathConst={GameImage="gameImage/",CopyBg="gameImage/copyBg/",Frame="gameImage/frame/",
            PublicWordSource="jsonUI/publicSource/word/"},fileTypeConst={PNG=".png"},
        priceIconFactory={},soundConst=g.soundConst,
        assetManager={loadRes=function(_,key) host.armature(key) end},
        baseJsonUI={new=function(_,name) return layout(name) end}}
    local modules=require("scripts/controller")({["game.modules.copy.CopyProxy"]=proxy,
        ["game.modules.dialog.EnDialogProxy"]=detached,["game.modules.copy.copyPanel.CopyInfoDataController"]=detached,
        ["game.modules.copy.CopyFightProxy"]=detached,["game.modules.story.EnStoryProxy"]=detached,
        ["game.battle.fight.FightProxy"]=detached,
        ["ui.BaseListViewCell"]={setData=function(self,value,index) self.data,self.index=value,index end}},
        {g=env,CCPoint=ccp,CCSize=CCSizeMake,CCRect=function(x,y,w,h)
            assert(w>=0 and h>=0,"Invalid picture crop")
            return (CCRectMake or CCRect)(x,y,w,h)
        end})
    local function reader(key,rows)
        return setmetatable({getRowById=function(_,k) return assert(rows[k]) end},{__index=modules(key)})
    end
    db.backgroundReader=reader("BackgroundReader",model.tiles)
    db.pictureOffsetReader=reader("PictureOffsetReader",model.pictures)
    local baselinePicture=db.pictureOffsetReader.getPictureInfoById
    function db.pictureOffsetReader:getPictureInfoById(key)
        local info=baselinePicture(self,key)
        info.url=self:getRowById(key).url
        return info
    end
    env.priceTypeConst=modules("PriceTypeConst")
    db.copyStarConditionReader=setmetatable({getRowById=function(_,key)
        local condition=row("copy_small","get_star",key)
        assert(type(condition.des)=="string" and #condition.des>0,"Missing star condition")
        return condition
    end},{__index=modules("CopyStarConditionReader")})
    local bg=field("Panel_bg")
    local tiles,scene,points=Layout:create(),Layout:create(),Layout:create()
    bg:addChild(tiles)
    bg:addChild(scene)
    bg:addChild(points)
    scene:setPositionY(-640/2)
    points:setPositionY(-640/2)
    local cell=modules("CopyBgCell")
    function cell:new()
        local root=Layout:create()
        return setmetatable({root=root,addChild=function(_,img) root:addChild(img) end,
            addNode=function(_,node) root:addNode(node) end,setPosition=function(_,pos) root:setPosition(pos) end,
            resetData=function(self,key)
                cell.resetData(self,key)
                assert(self:getWidth()>0 and self:getHeight()>0,"Empty background texture")
            end},{__index=cell})
    end
    local background=setmetatable({_cellContainer=container(tiles)},{__index=modules("CopyBgSprite")})
    background:resetData(chapter.id)
    local gap=background:getHeight()-768
    local popup
    function panel.refreshAttempts()
        if active() and popup then popup.refreshAttempts() end
    end
    function panel.back()
        if not active() then return end
        if popup then popup.back() else leave() end
    end
    local function inspect(p)
        if popup or not active() then return end
        local function present(child) return active() and popup==child end
        local function dismiss(child)
            if present(child) then popup=nil; child.root:removeFromParentAndCleanup(true) end
        end
        local function render()
            if p.infoHeroHalfPic and not model.pictures[p.infoHeroHalfPic] then
                model.pictures[p.infoHeroHalfPic]=portrait(p.infoHeroHalfPic)
            end
            return require("scripts/campaign_info")(host,layout,modules,proxy,p,chapter.kind,level,
                present,dismiss,message,unavailable,formation,env.priceIconFactory)
        end
        local ok,child=pcall(render)
        if not ok then
            host.log("Campaign stage "..p.id..": "..tostring(child))
            message("Chưa đủ dữ liệu hoặc tài nguyên thông tin ải.")
            return
        end
        panel.root:addChild(child.root,100)
        popup=child
    end
    local point=modules("CopyPointItem")
    local labels=require("scripts/vi_VN").campaign
    local anchors={}
    env.guideManager={register=function(_,item)
        -- Local view anchors only. No account guide state is written.
        local key=item:getGuideName()
        assert(not anchors[key],"Duplicate map point")
        anchors[key]=item
    end}
    function point:new()
        local root=Layout:create()
        local item=setmetatable({root=root,addChild=function(_,ui) root:addChild(ui.root) end,
            setPosition=function(_,pos) root:setPosition(pos) end},{__index=point})
        item:_initLayout()
        -- Label_combat_num is a child of Label_combat. Keep their layout-relative anchors.
        item.lb_combat:setText(labels.suggestedPower)
        function item:_refreshStarLbl()
            if self._dto.stars~=nil then point._refreshStarLbl(self) end
        end
        function item:_headImageRunAction()
            local p=self._dto
            assert(self._headHeight>0 and self._headImg:getContentSize().width>0,"Empty stage portrait")
            self:_showNodes(true)
            if p.stars==nil then self._starPanel:setVisible(false) end
            self:_runHeadNormalAction()
            if p.stars==0 then host.armature("copy/fubenjian"); self:_addSwordArmature() end
            self._headImg:addTouchEventListener(function(_,event)
                if not active() or popup then return end
                if event==TOUCH_EVENT_BEGAN then self:_runHeadClickAction()
                elseif event==TOUCH_EVENT_CANCELED then self:_runHeadNormalAction()
                elseif event==TOUCH_EVENT_ENDED then
                    self:_runHeadNormalAction()
                    if level<p.levelLimit then message(labels.unlockLevel:format(p.levelLimit))
                    else inspect(p) end
                end
            end)
        end
        return item
    end
    -- No first-entry animation receipt in this snapshot. Never persist a view
    -- as having completed the original story, tutorial or battle.
    function proxy:checkIsNeedOpenMotionById() return nil end
    local road=setmetatable({_pointContainer=container(points),_proxy=proxy,
        _sceneArmatureContainer=scene},{__index=modules("CopyRoadSprite")})
    road:setBgHeightGap(gap)
    road:refreshData(chapter.id)
    local scroll=field("ScrollView_4")
    local state=setmetatable({_motionContainer=scroll,_bgHeightGap=gap,_tb={copyChapterId=chapter.id}},
        {__index=modules("CopyPanel")})
    local w,h=background:getWidth(),background:getHeight()
    if #model.visible<#chapter.stages then
        local limit=road:getMaxSize()
        local x,y=limit[1],limit[2]
        for _,box in ipairs(model.boxes) do x,y=math.max(x,box[1]),math.max(y,box[2]+gap) end
        w=math.min(w,state:_caleMaxNum(x+250,size.width))
        h=math.min(h,state:_caleMaxNum(y+400,size.height))
    end
    scroll:setInnerContainerSize(CCSizeMake(w,h))
    state:_jumpToPercentBothDirection(state:_getRoadJumpPercent())
    field("Label_name"):setText(record.name)
    field("Image_systemName"):loadTexture("jsonUI/publicSource/word/"..
        (chapter.kind==1 and "public_word_title_putongfuben.png" or "public_word_title_jingyingfuben.png"))
    for _,name in ipairs({"Image_tag","Image_bossBg","Image_jiaofeiBg","Image_panjunBg"}) do field(name):setVisible(false) end
    local score=record.stars
    local total=score and modules("CopyChapterDto").getProgressMaxStarNum(record)
    field("Image_progress"):setVisible(total~=nil)
    if total then
        local bar=field("ProgressBar_bar16")
        bar:setPercent(score/total*100)
        field("Label_starTotal"):setText("/"..total)
        field("Label_starNow"):setText(tostring(score))
        for i=1,3 do
            local milestone=field("Panel_star"..i)
            local target=record.scores[i]
            milestone:setVisible(target~=nil)
            if target then
                field("Label_star"..i):setText(tostring(target))
                milestone:setPositionX(target*bar:getSize().width/total-milestone:getSize().width/2)
                -- The snapshot has no chest receipt. Keep the threshold and
                -- never show an invented claim state from the star count.
                field("Button_box"..i):setVisible(false)
            end
        end
    end
    local function pending() if active() then unavailable() end end
    proxy.curCopyChapterId=chapter.id
    env.mainData={copyData={checkCopyChapterHasOpen=function(_,key) return adjacent(key)~=nil end}}
    env.panelNameConst={copyPanel="copyPanel"}
    env.sceneNameConst={formationScene="formationScene"}
    env.moduleManager={open=function(name,args)
        if not active() then return end
        if name=="copyPanel" then navigate(args.copyChapterId)
        elseif name=="formationScene" and formation then formation()
        else unavailable() end
    end}
    field("Button_next"):setVisible(adjacent(record.nextChapterId)~=nil)
    field("Button_last"):setVisible(adjacent(record.preChapterId)~=nil)
    local events=state:createTabEvent()
    for name in pairs(events) do
        if name~="Button_next" and name~="Button_last" then events[name]=pending end
    end
    events.Button_back=leave
    events.Button_formation=function() if active() then state:_formationBtnHandler() end end
    local function guard(fn) return function() if active() and not popup then fn() end end end
    for name,fn in pairs(events) do events[name]=guard(fn) end
    panel:addEvent(events)
    panel.root:setTouchEnabled(true)
    for effect in pairs(model.missing) do host.log("Missing chapter effect: "..effect) end
    return panel
end

return map
