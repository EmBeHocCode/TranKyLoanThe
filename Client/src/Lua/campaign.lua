-- Local HTTP only. Chapter selection and rewards never contact CNetwork.
local data=require("scripts/client_data")
local campaign={}
-- Schedule from the server clock. A local timer can invalidate a display,
-- but only another authenticated read can supply the next day's counters.
function campaign.watchAttempts(host,root,view,active,redraw,message)
    if not view or type(view.attemptsValidUntil)~="number" or type(view.serverTime)~="number" then return end
    local deadline=view.attemptsValidUntil
    local delay=deadline-view.serverTime
    if delay<=0 or delay>86400 or delay%1~=0 then return end
    local function update(fresh)
        if fresh.revision~=view.revision or fresh.level~=view.level or fresh.configRevision~=view.configRevision
            or fresh.sweepRevision~=view.sweepRevision or #fresh.chapters~=#view.chapters
            or type(fresh.serverTime)~="number" or fresh.serverTime<deadline
            or type(fresh.attemptsValidUntil)~="number" or fresh.attemptsValidUntil<=fresh.serverTime
            or fresh.attemptsValidUntil-fresh.serverTime>86400 then return false end
        local changes={}
        for i,chapter in ipairs(view.chapters) do
            local nextChapter=fresh.chapters[i]
            if chapter.id~=nextChapter.id or chapter.passed~=nextChapter.passed or chapter.open~=nextChapter.open
                or #chapter.stages~=#nextChapter.stages then return false end
            for j,stage in ipairs(chapter.stages) do
                local other=nextChapter.stages[j]
                if stage.id~=other.id or stage.limit~=other.limit or stage.open~=other.open
                    or stage.stars~=other.stars or stage.eliteBits~=other.eliteBits then return false end
                changes[#changes+1]={stage,other}
            end
        end
        for _,pair in ipairs(changes) do pair[1].remaining,pair[1].quote=pair[2].remaining,pair[2].quote end
        view.attemptsValidUntil,view.serverTime=fresh.attemptsValidUntil,fresh.serverTime
        return true
    end
    local function expire()
        if not active() or view.attemptsValidUntil~=deadline then return end
        for _,chapter in ipairs(view.chapters) do
            for _,stage in ipairs(chapter.stages or {}) do stage.remaining,stage.quote=nil,nil end
        end
        redraw()
        campaign.read(host,function(fresh)
            if not active() or view.attemptsValidUntil~=deadline then return end
            local ok,matched=pcall(update,fresh)
            if not ok or not matched then message("Lượt đã hết hạn. Mở lại phụ bản để đồng bộ."); return end
            redraw()
            campaign.watchAttempts(host,root,view,active,redraw,message)
        end)
    end
    root:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(delay),CCCallFunc:create(expire)))
end

local function ids(raw)
    if not raw or raw=="" or raw=="0" then return end
    local result=data.fields((raw:gsub(",","|")),"|")
    for i,value in ipairs(result) do
        assert(value:match("^%d+$") and tonumber(value)>0)
        result[i]=tonumber(value)
    end
    return result
end

local function milestones()
    local raw=data.row("current_config","current_config",1).copy_fresher_reward
    if not raw or raw=="" then return end
    local result={}
    for _,tuple in ipairs(data.fields(raw,",")) do
        local row=ids(tuple)
        assert(#row==3 and row[1]>2)
        result[#result+1]={chapters=row[1],itemId=row[2],icon=row[3]}
    end
    return result
end

local function scores(row)
    local values=ids(row.score_require)
    if not values then return end
    assert(#values<=3)
    for i,n in ipairs(values) do
        assert(n>(values[i-1] or 0))
    end
    return values
end

-- Called only by the explicit local catalog export. Follow referenced stages
-- in ordinal order and cross-check the reverse mapping before emitting numbers.
function campaign.project()
    local chapters={}
    for kind,path in ipairs({{"copy","copy"},{"copy_small","copy_elite"}}) do
        for _,id in ipairs(data.ids(path[1],path[2])) do
            local row=data.row(path[1],path[2],id)
            local count=assert(tonumber(row.strongh_number))
            assert(count>0 and count<=999 and count==math.floor(count) and tonumber(row.copy_type)==kind)
            local chapter={id=id,kind=kind,level=assert(tonumber(row.level_require)),
                peakForce=tonumber(row.fc_require),requires=ids(row.require_copy_id),
                opens=ids(row.open_copy_id),stages={}}
            local known,thresholds=pcall(scores,row)
            if known then chapter.scores=thresholds end
            for i=1,count do
                local sid=assert(tonumber(row["strongh_"..i]))
                local stage=data.row("copy","strongh",sid)
                assert(tonumber(stage.at_copy_id)==id and tonumber(stage.default_limit)>0)
                chapter.stages[i]={id=sid,limit=tonumber(stage.default_limit),opens=ids(stage.open_strongh_id)}
                local max,cost=tonumber(stage.star_number),tonumber(stage.stamina_cost_win)
                if max and max>=1 and max<=3 and max%1==0 then chapter.stages[i].maxStars=max end
                if cost and cost>=0 and cost<=2147483647 and cost%1==0 then chapter.stages[i].winCost=cost end
                local entry,level=tonumber(stage.stamina_cost_lose),tonumber(stage.level_require)
                if entry and chapter.stages[i].winCost and entry>=0 and entry<=cost and entry%1==0 then
                    chapter.stages[i].entryCost=entry
                end
                if level and level>=0 and level<=2147483647 and level%1==0 then chapter.stages[i].requiredLevel=level end
                local reward=tonumber(stage.normal_player_reward)
                if reward and reward>=0 and reward<=2147483647 and reward%1==0 then
                    chapter.stages[i].normalPlayerReward=reward
                end
            end
            chapters[#chapters+1]=chapter
        end
    end
    local result={chapters=chapters,milestones=milestones()}
    local ticket=data.row("current_config","current_config",1).sweep_item
    if ticket~=nil and ticket~="" then
        local id=tonumber(ticket)
        assert(id and id>0 and id<=2147483647 and id%1==0,"Invalid sweep ticket")
        result.sweepItemId=id
    end
    return result
end

function campaign.read(host,done)
    host.request("beginCampaignRead",{},"()Z",function(status)
        if status~="ok" then done(nil); return end
        local ok,view=pcall((cjson or require("cjson")).decode,host.bridge("campaignProgress",{},"()Ljava/lang/String;"))
        if ok and type(view)=="table" and view.status=="ok" and type(view.revision)=="string"
            and type(view.configRevision)=="string" and type(view.level)=="number" and type(view.chapters)=="table" then
            done(view)
        else done(nil) end
    end,function() done(nil) end)
end

local function chapterData(view,kind)
    local order=ids(data.row("current_config","current_config",1).current_version_copy)
    local db,tableName=kind==1 and "copy" or "copy_small",kind==1 and "copy" or "copy_elite"
    local chapters,opened,records,complete={},{},{},{}
    for _,chapter in ipairs(view.chapters) do
        if type(chapter.stages)=="table" and #chapter.stages>0 and type(chapter.passed)=="number"
            and chapter.passed%1==0 and chapter.passed>=0 and chapter.passed<=#chapter.stages then
            complete[chapter.id]=chapter.passed==#chapter.stages
        end
        if chapter.kind==kind then chapters[chapter.id]=chapter end
    end
    local function load(id)
        if records[id] then return records[id] end
        assert(chapters[id])
        local row=data.row(db,tableName,id)
        assert(tonumber(row.copy_type)==kind)
        local offset=data.fields(((row.icon_offset or ""):gsub(",","|")),"|")
        local nextId,prevId=tonumber(row.next_copy),tonumber(row.pre_copy)
        local known,limits=pcall(scores,row)
        local chapter=chapters[id]
        local stars
        if known and limits and type(chapter.scores)=="table" and #limits==#chapter.scores
            and type(chapter.stars)=="number" and chapter.stars>=0 and chapter.stars%1==0 then
            stars=chapter.stars
            for i,n in ipairs(limits) do if n~=chapter.scores[i] then stars=nil end end
        end
        local picture=row.open_function_name
        if type(picture)=="string" and picture:match("^[%w_%-]+$") and picture~="0" then
            local path="gameImage/functionName/"..picture..".png"
            local found=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
            if not found or found=="" or found==path then picture=nil end
        else picture=nil end
        records[id]={id=id,chapterName=row.chapter,nameWordImage=row.image_name_word,copyType=kind,
            scores=known and limits or nil,stars=stars,openFuncNamePic=picture,preChapterId=chapters[prevId] and prevId,
            nextChapterId=chapters[nextId] and nextId or nil,icon=row.icon,iconOffset={tonumber(offset[1]),tonumber(offset[2])},
            name=row.name,isShow=tonumber(row.is_show),level_limit=tonumber(row.level_require),
            requireChapters=ids(row.require_copy_id),fc_require=tonumber(row.fc_require)}
        return records[id]
    end
    -- Only the selector's two read methods see this environment. Its top-level
    -- imports cannot instantiate story, combat or network services.
    local detached={ins=function() return nil end}
    local config={current_version_copy=assert(order)}
    local reader={getConfig=function() return config end}
    local snapshot={normalChapterList=kind==1 and chapters or {},eliteChapterList=kind==2 and chapters or {},
        checkCopyChapterHasOpen=function(_,id) return chapters[id] and chapters[id].open==true end}
    local scope={mainData={copyData=snapshot},databaseManager={currentConfigReader=reader,
        copyChapterReader={getCopyChapterInfoById=function(_,id) return load(id) end}}}
    local read=require("scripts/controller")({
        ["game.modules.story.EnStoryProxy"]=detached,["game.modules.dialog.EnDialogProxy"]=detached,
        ["game.battle.fight.FightProxy"]=detached,["game.modules.copy.CopyFightProxy"]=detached,
        ["game.modules.rebel.EnRebelProxy"]=detached,
    },{g=scope,Logger={showFatal=function() error("Missing chapter priority") end}})
    reader.getNormalCopyChapterPriority=read("CurrentConfigReader").getNormalCopyChapterPriority
    local source=read("CopyProxy")
    local visible,last=source.getChapterIds({_caleAllOpenChapters=source._caleAllOpenChapters},kind,true)
    local seen={}
    for _,id in ipairs(visible) do
        assert(not seen[id],"Cyclic chapter order")
        seen[id]=true
        local record=load(id)
        assert(record.icon:match("^[%w_%-]+$") and record.nameWordImage:match("^[%w_%-]+$"))
        opened[id]=chapters[id].open==true
    end
    return visible,last,records,opened,complete
end

local function bindReward(host,layout,modules,env,proxy,panel,active,view,unavailable,claim)
    local popup
    local function close()
        if not popup then return false end
        popup.root:removeFromParentAndCleanup(true)
        popup=nil
        return true
    end
    panel.dismissReward=close
    proxy.fetchFresherReward=claim
    env.panelNameConst.copyFresherRewardPanel="copyFresherRewardPanel"
    env.moduleManager.open=function(key)
        if not active() or popup then return end
        if key~="copyFresherRewardPanel" or not panel:getUIByName("Image_boxBg"):isVisible() then
            unavailable(); return
        end
        local function render()
            local id=view.milestone.itemId
            local kind=assert(data.itemTable(id))
            local row=data.row(kind=="item_normal" and kind or "item",kind,id)
            row.quality=assert(tonumber(row.quality))
            assert(row.name and row.name~="")
            env.itemFactory={getRecord=function(_,tid) assert(id==tid); return row end}
            env.resPathConst.Icon="gameImage/icon/"
            env.qualityColourConst=modules("QualityColourConst")
            local item=modules("TemplateItem")
            function item:new()
                return setmetatable({getDBTable=function(self) return env.itemFactory:getRecord(self.templateId) end},{__index=self})
            end
            local frame=layout("UI_cuplicate_fresherReward")
            local function field(key) return frame:getUIByName(key) end
            local reward=modules("CopyFresherRewardPanel")
            local model=setmetatable({intro1Lab=field("Label_intro1"),intro2Pnl=field("Panel_intro2"),
                intro22Lab=field("Label_intro22"),itemBtn=field("Button_item"),itemNameLab=field("Label_itemName"),
                jinduLab=field("Label_jindu"),jinduProg=field("ProgressBar_jindu"),close=close},{__index=reward})
            model.copyNumImg={setText=function(_,number)
                local digits=Layout:create()
                digits:setPosition(ccp(0,4))
                digits:setScale(1.4)
                require("scripts/hud_status").numberSprites(digits,"VIP",number,0,-2)
                model.intro2Pnl:addChild(digits)
            end}
            local button=model.itemBtn
            local listener
            -- The original ready callback now sees the local proxy. Do not
            -- install the native tooltip when the item is still locked.
            model.itemBtn={
                loadTextureNormal=function(_,path) button:loadTextureNormal(path) end,
                addTouchEventListener=function(_,fn)
                    if view.completed>=view.milestone.chapters then listener=fn end
                end,
            }
            model:onFetchFresherReward()
            model.itemBtn=button
            button:addTouchEventListener(function(sender,event)
                if popup~=frame or not active() then return end
                if listener then return listener(sender,event) end
                if event==TOUCH_EVENT_BEGAN then host.playEffect(2)
                elseif event==TOUCH_EVENT_ENDED then unavailable() end
            end)
            frame.root:setTouchEnabled(true)
            frame.root:addTouchEventListener(function(_,event)
                if popup==frame and event==TOUCH_EVENT_ENDED then close() end
            end)
            local effect=require("scripts/ui/UIEffectUtil")
            effect:playFloat(model.itemBtn,ccp(0,8),ccp(0,-8),1)
            panel.root:addChild(frame.root,100)
            popup=frame
        end
        local ok,problem=pcall(render)
        if not ok then host.log("Campaign reward: "..tostring(problem)); unavailable() end
    end
end

local function showMap(host,layout,modules,env,proxy,parent,view,kind,message,active,enter)
    local visible,last,records,opened,complete=chapterData(view,kind)
    if not last then return false end
    local page=layout("UI_cuplicate_chooseBg")
    env.databaseManager.copyChapterReader={getCopyChapterInfoById=function(_,id) return records[id] end}
    env.mainData.copyData.checkCopyChapterHasOpen=function(_,id) return opened[id]==true end
    env.mainData.copyData.checkCopyChapterIsFinished=function(_,id)
        assert(complete[id]~=nil,"Unknown chapter completion")
        return complete[id]
    end
    proxy.getChapterIds=function() return visible,last end
    proxy.getChapterStarNum=function(_,id) return records[id].stars end
    local chapterDto=modules("CopyChapterDto")
    local dto=modules("ListViewUnfixedWidthDto")
    function dto:new() return setmetatable({},{__index=self}) end
    local function renderCell(root,entry,index)
        local module=modules("NormalCopySelectListItem")
        local cell=layout("UI_cuplicate_chooseItem")
        local container=Layout:create()
        root:addChild(container)
        container:addChild(cell.root)
        local model=setmetatable({_container=container,_buildingImg=ImageView:create()},{__index=module})
        for key,name in pairs({_chapterLbl="Label_chapter",_chapterBgImg="Image_chapterBg",_nameImg="Image_name_word",
            _nameBgImg="Image_nameBg",_buildingPanel="Panel_building",_conditionLbl="Label_condition",
            _starLbl="Label_star",_starBgImg="Image_starBg",_completeImg="Image_complete",
            _openFuncPanel="Panel_function",_openFuncNameImg="Image_functionName",
            _conditionBgImg="Image_condition"}) do model[key]=cell:getUIByName(name) end
        model._buildingPanel:addChild(model._buildingImg)
        model._buildingImg:setAnchorPoint(ccp(0,0))
        -- Star totals, box state and bonds are separate server facts.
        for _,key in ipairs({"Image_starBg","Image_complete","Image_prompt","Panel_function","Panel_jiban","Image_jiban"}) do
            cell:getUIByName(key):setVisible(false)
        end
        function model:_updateJiBanLayer() end
        -- Chest flags and tutorial state cannot be inferred from the star total.
        function model:_checkHasBox() cell:getUIByName("Image_prompt"):setVisible(false) end
        function model:updateGuide() end
        function model:_addSwordArmature()
            host.armature("copy/fubenjian")
            module._addSwordArmature(self)
        end
        function model:_changeHandler()
            local locked=not opened[self._chapterId]
            if not locked and self._chapterDto.stars~=nil and complete[self._chapterId]~=nil then
                self._chapterDto.getProgressMaxStarNum=chapterDto.getProgressMaxStarNum
                module._changeHandler(self)
                return
            end
            self:_showOpenFuncName()
            self._conditionBgImg:setVisible(locked)
            local label=""
            if locked then
                local ok,hint=pcall(self.groupNoOpenTips,self,self._chapterId)
                label=ok and hint and hint~="" and hint or "Chưa mở"
            end
            self._conditionLbl:setText(label)
            self._buildingImg:setBright(not locked)
            if self._buildingArmature then self._buildingArmature:setVisible(not locked) end
        end
        function model:_initBuildingArmature(name)
            if not name then return end
            local key="copy/fubenjianzhu_"..name
            local file="ArmatureRes/"..key..".xmlb"
            if CCFileUtils:sharedFileUtils():fullPathForFilename(file)==file then return end
            local ok=pcall(function() host.armature(key); module._initBuildingArmature(self,name) end)
            if not ok then host.log("Unavailable chapter animation "..key) end
        end
        function model:cellSelectedBySelf()
            if self._selectedCb then self._selectedCb() end
        end
        function model:_openChapter()
            if active() then module._openChapter(self) end
        end
        model:setData(entry,index)
        model:_addEvents()
    end
    local dispatch=env.moduleManager.open
    env.panelNameConst.copyPanel="copyPanel"
    env.moduleManager.open=function(key,args)
        if key~="copyPanel" then return dispatch(key,args) end
        if not active() then return end
        for _,chapter in ipairs(view.chapters) do
            if chapter.kind==kind and chapter.id==args.copyChapterId and chapter.open==true then
                return enter(chapter,records[chapter.id],args.backBtnCb,records)
            end
        end
    end
    local function list(name,suffix)
        local widget=page:getUIByName(name)
        return {
            resetData=function(_,entries)
                for i,entry in ipairs(entries) do
                    local root=Layout:create()
                    root:setSize(CCSizeMake(341,suffix=="_line" and 640 or 768))
                    if not suffix then renderCell(root,entry,i)
                    else
                        local cell=setmetatable({addChild=function(_,node) root:addChild(node) end},
                            {__index=modules("NormalCopySelectListItem"..suffix)})
                        cell:ctor()
                        cell:setData(entry,i)
                    end
                    widget:pushBackCustomItem(root)
                end
            end,
            selectedIndex=function(_,i)
                local width=#visible*341-widget:getSize().width
                if width>0 then widget:jumpToPercentHorizontal(math.min(100,(i-1)*341/width*100)) end
            end,
            getCurrentScrollPercent=function()
                local width=widget:getInnerContainerSize().width-widget:getSize().width
                return width<=0 and 0 or math.max(0,math.min(100,-widget:getInnerContainer():getPositionX()*100/width))
            end,
            jumpToPercent=function(_,v) widget:jumpToPercentHorizontal(v) end,
        }
    end
    local scene=setmetatable({_listView=list("ListView_cell"),_listView_bg=list("ListView_bg","_bg"),
        _listView_line=list("ListView_line","_line")},{__index=modules("NormalCopySelectSprite")})
    scene:setData({type=kind})
    page:getUIByName("ListView_cell"):addEventListenerScrollView(function() if active() then scene:_scrollHandler() end end)
    parent:addChild(page.root)
    return page
end

-- Both the chapter chooser and LinkTargetManager._linkTypeCopy enter the
-- same native CopyPanel. Only their return destination differs.
local function chapterNavigation(host,layout,panel,view,profile,active,message,unavailable,sync,formation,options)
    local detail
    local page,blocked,close,reload=options.page,options.blocked,options.close,options.reload
    local abort,mounted=options.abort,options.mounted
    local function enter(chapter,record,back,records,old)
        if detail~=old or blocked() or not active() then return end
        local origin=page()
        local function live() return active() and page()==origin end
        local function render()
            if not live() or detail~=old or blocked() then
                if not old and abort then abort() end
                return
            end
            if not old and options.beforeMount and not options.beforeMount() then return end
            local scene
            local function showing() return scene and detail==scene and live() end
            local function leave()
                if not showing() then return end
                detail=nil
                scene.root:removeFromParentAndCleanup(true)
                back()
            end
            local function adjacent(id)
                if not records[id] then return end
                for _,other in ipairs(view.chapters) do
                    if other.id==id and other.kind==chapter.kind and other.open==true then return other end
                end
            end
            local function navigate(id)
                local other=adjacent(id)
                if showing() and other then enter(other,records[id],back,records,scene) end
            end
            local function route(parent,visible,finish)
                if not showing() then return end
                if not formation then
                    if finish then finish(false) end
                    unavailable()
                elseif not parent then formation()
                else
                    formation(parent,visible,function(changed,savedFrom)
                        if not showing() or not visible() then return end
                        if not changed then finish(false); return end
                        if not sync or not sync() then close(); message("Cần tải lại hồ sơ."); return end
                        -- Only a confirmed lineup mutation at this exact revision can
                        -- retain the stage dialog. Reject stale or unrelated snapshots.
                        if savedFrom==view.revision and profile.level==view.level then
                            campaign.read(host,function(fresh)
                                if not showing() or not visible() then return end
                                if fresh and fresh.revision==tostring(profile.revision)
                                    and fresh.configRevision==view.configRevision and fresh.level==view.level
                                    and fresh.sweepRevision==view.sweepRevision
                                    and fresh.attemptsValidUntil==view.attemptsValidUntil
                                    and fresh.completed==view.completed then
                                    view.revision=fresh.revision
                                    finish(false)
                                    scene.refreshAttempts()
                                else
                                    finish(true)
                                    reload()
                                end
                            end)
                            return
                        end
                        finish(true)
                        reload()
                    end)
                end
            end
            local ok,result=pcall(require("scripts/campaign_map").render,host,layout,
                chapter,record,view.level,showing,leave,message,unavailable,adjacent,navigate,route)
            if not ok then
                host.log("Campaign chapter "..chapter.id..": "..tostring(result))
                if not old and abort then abort() end
                message("Chưa đủ dữ liệu hoặc tài nguyên bản đồ chương.")
                return
            end
            scene=result
            if panel.dismissReward then panel.dismissReward() end
            panel.root:addChild(scene.root,100)
            detail=scene
            if mounted then mounted(scene,chapter.id) end
            if old then old.root:removeFromParentAndCleanup(true); old=nil end
        end
        host.loading.switch(render,function()
            if not live() then
                if not old and abort then abort() end
                return
            end
            if not old and abort then abort() end
            message("Không tải được bản đồ chương.")
        end)
    end
    return enter,function() return detail end
end

-- Link 1 goes straight to the last open normal chapter, preserving the
-- exact empty-bag tab. Do not select a locked preview or create a battle.
function campaign.openLinked(host,layout,panel,valid,profile,notify,unavailable,sync,formation)
    if panel.dismissChapter or not valid() or (host.loading.busy and host.loading.busy()) then return end
    local uid,utid=profile.uid,profile.utid
    local strings=require("scripts/vi_VN").bag
    local function message(text) notify(strings.campaignTitle,text) end
    local current,back
    local function active()
        return panel.dismissChapter==back and profile.uid==uid and profile.utid==utid and valid()
    end
    local function release()
        if panel.dismissChapter==back then panel.dismissChapter=nil end
    end
    local function close()
        local scene=current and current()
        release()
        if scene then scene.root:removeFromParentAndCleanup(true) end
    end
    back=function()
        local scene=current and current()
        if scene and active() then scene.back() else release() end
        return true
    end
    panel.dismissChapter=back
    local function readFailed()
        local live=active()
        release()
        if live then message(strings.campaignMissing) end
    end
    local function received(view)
        if not active() then release(); return end
        if not view or view.level~=profile.level or view.revision~=tostring(profile.revision)
            or #view.configRevision~=64 or not view.configRevision:match("^%x+$") then return readFailed() end
        local ok,visible,last,records,opened=pcall(chapterData,view,1)
        if not ok or not last or not opened[last] or not records[last] then
            if host.log then host.log("Linked campaign: no verified normal chapter") end
            return readFailed()
        end
        local chapter
        for _,entry in ipairs(view.chapters) do
            if entry.id==last and entry.kind==1 and entry.open==true then
                if chapter then return readFailed() end
                chapter=entry
            end
        end
        if not chapter then return readFailed() end
        local function reload()
            if not active() then return end
            close()
            campaign.openLinked(host,layout,panel,valid,profile,notify,unavailable,sync,formation)
        end
        local function mounted(scene,id)
            if host.log then host.log("Linked campaign: normal chapter "..id) end
            campaign.watchAttempts(host,scene.root,view,function()
                return active() and current()==scene
            end,scene.refreshAttempts,message)
        end
        local enter
        enter,current=chapterNavigation(host,layout,panel,view,profile,active,message,unavailable,sync,formation,{
            page=function() return panel end,blocked=function() return false end,
            close=close,reload=reload,abort=release,mounted=mounted,
            beforeMount=function()
                if view.level==profile.level and view.revision==tostring(profile.revision) then return true end
                readFailed()
                return false
            end})
        enter(chapter,records[last],release,records)
    end
    if not pcall(campaign.read,host,received) then readFailed() end
end

function campaign.open(host,layout,open,close,current,profile,notify,unavailable,sync,previous,formation)
    local function message(text) notify("Phó bản",text) end
    campaign.read(host,function(view)
        if previous and not current(previous) then return end
        host.loading.switch(function()
            if previous and not current(previous) then return end
            CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/UI_cuplicate.plist")
            local panel=open("UI_cuplicate_choose")
            local function active() return current(panel) end
            local function field(name) return panel:getUIByName(name) end
            local function gate(_,id)
                local ok,row=pcall(data.row,"function_node","function_node",id)
                local level=ok and tonumber(row.require_lv)
                if ok and view and not level and not tonumber(row.vip) and tonumber(row.require_strongh_id) then
                    -- OpenSwitchReader.getAllDataIdsByCopyId is triggered by a clear,
                    -- not by the visibility of the next unpassed stage.
                    local required=tonumber(row.require_strongh_id)
                    for _,chapter in ipairs(view.chapters) do
                        for i,stage in ipairs(chapter.stages or {}) do
                            if stage.id==required then
                                if i<=chapter.passed then return true end
                                message("Cần vượt ải yêu cầu trước."); return false
                            end
                        end
                    end
                end
                if level and (view and view.level or profile.level)<level then message("Mở ở cấp "..level.."."); return false end
                if not level or tonumber(row.require_strongh_id) or tonumber(row.vip) then unavailable(); return false end
                return true
            end
            local proxy={ins=function(self) return self end}
            local nodes={}
            for _,id in ipairs({21,27,62,126,130,136,154,200}) do nodes["NODE_"..id]=id end
            local env={mainData={userdata={level=view and view.level or profile.level},openSwitchData={isAlreadyOpen=gate},
                    copyData={getPassCopyNum=function() return view.completed end}},
                openSwitchConst=nodes,moduleManager={open=unavailable},panelNameConst={},linkTargetManager={linkById=unavailable},
                soundConst=setmetatable({SOUND_CLICK_BUILD=77},{__index=g.soundConst}),
                databaseManager={openSwitchReader={getRowById=function(_,id)
                    return {require_lv=assert(tonumber(data.row("function_node","function_node",id).require_lv))}
                end}},util={split=function(_,s,sep) return data.fields(s,sep) end,
                    shader=host.shade},
                resPathConst={GameImage="gameImage/",PublicSource="jsonUI/publicSource/",
                    UI_COPY="jsonUI/uiSource/cuplicate/",PublicWordSource="jsonUI/publicSource/word/"}}
            local modules=require("scripts/controller")({["game.modules.copy.CopyProxy"]=proxy,
                ["ui.BaseListViewCell"]={ctor=function() end,setData=function() end}},
                {g=env,CCSize=CCSizeMake,AudioEngine={playEffectByID=host.playEffect}})
            local original=modules("CopySelectPanel")
            local const=modules("CopyConsts")
            local pending=false
            local function claim()
                if pending or not active() then return end
                local m=view and view.milestone
                if not sync or type(m)~="table" or type(m.claimRevision)~="string"
                    or #m.claimRevision~=64 or view.completed<m.chapters then unavailable(); return end
                pending=true
                local function finish(status)
                    if not active() then return end
                    pending=false
                    if status=="bag_full" then message("Túi tướng hoặc trang bị đã đầy."); return end
                    if status=="item_daily_limit" then message("Đã hết lượt dùng hộp hôm nay."); return end
                    if status=="capacity_unverified" or status=="campaign_reward_unverified" then unavailable(); return end
                    if status=="ok" then
                        if not sync() then close(); message("Cần tải lại hồ sơ để đồng bộ phần thưởng."); return end
                    elseif status~="stale_profile" and status~="campaign_milestone_changed" and status~="catalog_changed" then
                        message("Chưa xác nhận được giao dịch. Vui lòng thử lại."); return
                    end
                    panel.dismissReward()
                    panel:getUIByName("Image_boxBg"):setVisible(false)
                    campaign.open(host,layout,open,close,current,profile,notify,unavailable,sync,panel,formation)
                end
                host.request("beginCampaignClaim",{m.chapters,view.revision,m.claimRevision},
                    "(ILjava/lang/String;Ljava/lang/String;)Z",finish,function() finish("server_unavailable") end)
            end
            bindReward(host,layout,modules,env,proxy,panel,active,view,unavailable,claim)
            local state=setmetatable({close=close,_fresherRewardBgImg=field("Image_boxBg"),_boxBtn=field("Button_box"),
                _jinduLab=field("Label_jindu"),_jinduProg=field("ProgressBar_jindu"),pillCopyBtn=field("Button_pillCopy"),
                darkGoldCopyBtn=field("Button_darkGoldCopy"),jointSkillCopyBtn=field("Button_jointSkillCopy"),
                Button_statueCopy=field("Button_statueCopy")},{__index=original})
            for _,key in ipairs({"Image_redPoint","Image_darkGoldCopyRedP","Image_jointSkillCopyRP","Image_statueCopyRedP"}) do
                field(key):setVisible(false)
            end
            local function reward()
                local m=view and view.milestone
                if type(m)~="table" then return end
                local rows=milestones()
                local row=rows[m.index]
                assert(row.chapters==m.chapters and row.itemId==m.itemId and row.icon==m.icon)
                assert(m.total==row.chapters-2 and m.current==math.max(0,math.min(view.completed,row.chapters)-2))
                local rewards={}
                for i,r in ipairs(rows) do rewards[i]={r.chapters,r.itemId,r.icon} end
                env.mainData.copyData.fresherRewardIndex=m.index
                env.databaseManager.currentConfigReader={getRowById=function() return {copy_fresher_reward=rewards} end}
                if not state.fresherRewardUpArm then
                    host.armature("copy/fubensuipianTX_1"); host.armature("copy/fubensuipianTX_2")
                    state:addFresherRewardTX()
                end
                state:addData2RewardImg()
                state._fresherRewardBgImg:setVisible(true)
            end
            local tabs=setmetatable({_playTouchBeginSound=function() host.playEffect(2) end},
                {__index=require("scripts/ui/TabButtonList")})
            local page,selected,generation
            local dispatch=env.moduleManager.open
            local enter,currentChapter=chapterNavigation(host,layout,panel,view,profile,active,message,
                unavailable,sync,formation,{page=function() return page end,blocked=function() return pending end,
                    close=close,reload=function()
                        campaign.open(host,layout,open,close,current,profile,notify,unavailable,sync,panel,formation)
                    end})
            function panel.dismissChapter()
                local detail=currentChapter()
                if not detail then return false end
                detail.back()
                return true
            end
            local function selectKind(kind,button)
                if not active() or currentChapter() then return end
                if panel.dismissReward then panel.dismissReward() end
                if kind==2 and not gate(nil,21) or kind==3 and not gate(nil,27) then
                    tabs:setDefaultSelect(selected); return
                end
                if kind==3 then tabs:setDefaultSelect(selected); unavailable(); return end
                if page then page.root:removeFromParentAndCleanup(true); page=nil end
                selected=button
                tabs:setDefaultSelect(button)
                local key=kind==1 and const.COPY_KIND_NORMAL or const.COPY_KIND_ELITE
                for _,fn in ipairs({"refreshPillCopyEntry","refreshDarkGoldCopyEntry","refreshJointSkillCopyEntry","refreshStatueCopyEntry"}) do
                    if not pcall(original[fn],state,key) then host.log("Unknown campaign gate "..fn) end
                end
                field("Image_titleWord"):loadTexture(env.resPathConst.PublicWordSource..
                    (kind==1 and "public_word_title_putongfuben.png" or "public_word_title_jingyingfuben.png"))
                state._fresherRewardBgImg:setVisible(false)
                if not view then message("Chưa có dữ liệu tiến độ hoặc cấu hình phụ bản đã xác minh."); return end
                if kind==1 and not pcall(reward) then message("Mốc thưởng chưa khớp với cấu hình máy chủ.") end
                env.moduleManager.open=dispatch
                generation={}
                local identity=generation
                local function tabActive() return active() and generation==identity and not currentChapter() end
                local ok,result=pcall(showMap,host,layout,modules,env,proxy,field("Panel_bg"),view,kind,message,tabActive,enter)
                if ok and result then page=result
                else
                    if not ok then host.log("Campaign map: "..tostring(result)) end
                    message("Chưa đủ dữ liệu để hiển thị bản đồ chương.")
                end
            end
            local normal,elite,daily=field("Button_normal"),field("Button_elite"),field("Button_daily")
            tabs:setButtons({[normal]=function() selectKind(1,normal) end,[elite]=function() selectKind(2,elite) end,
                [daily]=function() selectKind(3,daily) end})
            panel:addEvent(state:_createEventTab())
            panel:addTouchBeginSoundMap(state:_createSoundTab())
            selectKind(1,normal)
            campaign.watchAttempts(host,panel.root,view,active,function()
                local detail=currentChapter()
                if detail then detail.refreshAttempts() end
            end,message)
        end,function() close(); message("Không tải được giao diện phụ bản.") end)
    end)
end

return campaign
