-- Shared by HeroLvUpUIAdapter and HeroProgressUIAdapter. Source rows describe
-- navigation only. A link is never proof of an entitlement or a drop.
local data=require("scripts/client_data")
local controllers=require("scripts/controller")

-- A link ID and a chapter ID can be equal. Keep diagnostics distinct, bounded,
-- and free of arbitrary DB strings, paths returned by Cocos and player data.
local iconReports,reportCount={},0
local function reportIcon(host,node,status,key)
    if not host.log or reportCount>=128 then return end
    local id=node.linkType.."/"..node.id
    if iconReports[id] then return end
    iconReports[id]=true
    reportCount=reportCount+1
    host.log("Guide icon "..status.." "..id..(key and " "..key or ""))
end

local function guideIcon(host,node,widget,base,prefix)
    local source=node.copyData or node.copyHeroLegendData
    local key=source and source.copyInfo.stronghHead or node.linkDb.icon
    if key==nil or key=="" then
        reportIcon(host,node,"empty")
    elseif type(key)~="string" or #key>96 or not key:match("^[%w_]+/[%w_.-]+$")
        or key:find("..",1,true) or key:find("/.",1,true) then
        reportIcon(host,node,"invalid")
    else
        -- BaseGuideCell.setIcon appends .png itself. Do not substitute a
        -- similarly named activity icon when this exact file is absent.
        local path=prefix..key..".png"
        local resolved=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
        if not resolved or resolved=="" or resolved==path then
            reportIcon(host,node,"missing",key)
        elseif not pcall(base.setIcon,widget) then
            reportIcon(host,node,"binding-failed",key)
        else
            -- A successful binding does not establish that the texture renders.
            if not source then reportIcon(host,node,"bound",key) end
            return
        end
    end
    widget.img_icon:setVisible(false)
end

local function ids(raw)
    if not raw or raw=="" or raw=="0" then return {} end
    local values=data.fields(raw:gsub("|",","),",")
    for i,value in ipairs(values) do
        assert(value:match("^%d+$") and tonumber(value)<=2147483647)
        values[i]=tonumber(value)
    end
    return values
end

-- CopyChapterReader gives normal IDs precedence. An unreadable normal row
-- must never silently resolve to an elite chapter with the same number.
local normalChapters
local function chapterRow(id,legend)
    if legend then return data.row("heroLegend","copy_heroLegend",id) end
    if not normalChapters then
        local keys=data.ids("copy","copy")
        assert(#keys>0)
        normalChapters={}
        for _,key in ipairs(keys) do normalChapters[key]=true end
    end
    local normal=normalChapters[id]
    local page=data.row(normal and "copy" or "copy_small",normal and "copy" or "copy_elite",id)
    assert(tonumber(page.copy_type)==(normal and 1 or 2))
    return page
end

local function guide(host,layout,modules,profile,args,stock,active,close,jump,message,unsupported)
    local hero=args.type=="hero"
    local inline=hero and args.inlineHero==true
    local stack=type(args.data)=="table" and args.data or nil
    local tid=stack and stack.templateId or args.data
    local row=data.row(hero and "hero" or stock.table=="item_normal" and "item_normal" or "item",stock.table,tid)
    local unknown=stock.unknownBalance==true and not hero and not stack and
        (stock.table=="item_treasure" or stock.table=="item_jewel")
    assert(row.name and row.name~="" and (unknown or inline or type(stock.owned)=="string" and stock.owned:match("^%d+$")))
    local owned=stock.owned
    if args.fixNum==-1 then
        assert(hero and tonumber(owned)>0 and tonumber(owned)<=2147483647)
        owned=tostring(tonumber(owned)-1)
    end
    local info={name=row.name,quality=tonumber(row.quality),init_quality=tonumber(row.init_quality),
        link=ids(row.link),strongh_link=ids(row.strongh_link),hero_legend_link=ids(row.hero_legend_link)}
    local panel=layout(inline and "UI_Bag_heroGuidePanel" or "UI_guide_panel")
    local function field(name) return panel:getUIByName(name) end
    local list=field("ListView_show")
    local const=modules("LinkGuideConst")
    local targets=modules("LinkTargetTypeConst")
    local bags=modules("BagConsts")
    local function destination(link)
        local target=targets.TARGET_TYPE_IDS[link[1]]
        if not target then return end
        if target==targets.TARGET_TYPE_ITEM_BAG then return "beibao" end
        if target==targets.TARGET_TYPE_HERO_BAG or target==targets.TARGET_TYPE_HERO_PROGRESS then return "wujiang" end
        if target==targets.TARGET_TYPE_EQUIP_BAG then return "zhuangbeibeibao" end
        if target==targets.TARGET_TYPE_ACTIVITY then return "huodong" end
        if target==targets.TARGET_TYPE_FORMATION then return "zhenrong" end
        if target==targets.TARGET_TYPE_COPY or target==targets.TARGET_TYPE_COPY_CHAPTER
            or target==targets.TARGET_TYPE_COPY_ID or target==targets.TARGET_TYPE_COPY_FIRST_NOT_FULL_STAR then
            return "fuben"
        end
        if target==targets.TARGET_TYPE_BAG then
            return ({[bags.DB_BAG_ITEM]="beibao",[bags.DB_BAG_HERO]="wujiang",
                [bags.DB_BAG_ARM]="zhuangbeibeibao"})[link[2]]
        end
    end
    local selector=require("scripts/lobby_menu")(profile)
    local strings=require("scripts/vi_VN").bag
    selector.refresh()
    local function openNode(_,id)
        if id==120 then return nil end -- huntDeerData has its own switch
        return selector.gate(id)
    end
    local routed=false
    local env=setmetatable({
        mainData={userdata=profile,openSwitchData={isAlreadyOpen=openNode}},
        soundConst=setmetatable({SOUND_CHAT_SEND_BTN=58},{__index=g.soundConst}),
        guideManager={getCurStepName=function() return g.guideManager and g.guideManager.getCurStepName
            and g.guideManager:getCurStepName() end},
        linkGuideConst=const,qualityColourConst=modules("QualityColourConst"),itemConsts=modules("ItemConsts"),
        resPathConst={Icon="gameImage/icon/"},noteConst={BAG_GUIDE_CLOSE="close"},
        linkTargetManager={linkById=function(_,id,arg)
            local key=destination({id,arg})
            if not key or not jump then unsupported(); return end
            routed=jump(key)
        end},
        alertSuspend={showAlert=function(_,text) message(text) end},
        databaseManager={currentConfigReader={getOneKeySweepLevelLimit=function()
            return tonumber(data.row("current_config","current_config",1).cleanUp_lv_limit) or 70
        end},heroReader={getRowById=function() return info end}},
        itemFactory={getRecord=function() return info end,getItemTypeByTid=function() return stock.table end},
    },{__index=g})
    -- Defer network-only proxies. Read chapter names without requesting battle state.
    local offline={ins=function(self) return self end}
    local localController=controllers({
        ["game.modules.copy.CopyProxy"]=offline,
        ["game.modules.copy.copyPanel.CopyInfoDataController"]=offline,
        ["game.modules.heroLegend.copy.HeroLegendCopyProxy"]=offline,
        ["game.modules.shop.EnShopProxy"]=offline,["game.modules.pillCopy.PillCopyProxy"]=offline,
        ["ui.BaseListViewCell"]={ctor=function() end,setData=function(self,v,i) self.data,self.index=v,i end},
    },{g=env,CCSize=CCSizeMake,AudioEngine={playEffectByID=host.playEffect},
        sendNotification=function(note) if note=="close" and routed and active() then close() end end})
    local dto=localController("LinkDto")
    local owner=profile.uid
    local campaignStages,stageView={},nil
    local function matches(view)
        return view and owner==profile.uid and view.level==profile.level
            and view.revision==tostring(profile.revision)
            and #view.configRevision==64 and view.configRevision:match("^%x+$")
    end
    local function loadLink(node)
        if node.linkType==const.LINK_TYPE1 then
            local source=data.row("link_config","link_config",node.id)
            local link={name=assert(source.name),link_des=assert(source.link_des),icon=source.icon,
                link_type=assert(tonumber(source.link_type)),link_id=ids(source.link_id),function_node=tonumber(source.function_node)}
            node.linkDb=link
            if host.log and (node.id==18 or node.id==22 or node.id==23) then
                -- Catalog identifiers only, never log an inventory or an owner.
                local first,second=tonumber(link.link_id[1]) or 0,tonumber(link.link_id[2]) or 0
                host.log(string.format("Guide route: link=%d type=%d target=%d arg=%d gate=%d",
                    node.id,link.link_type,first,second,link.function_node or 0))
                local shopId=link.link_type==const.LINK_SHOP and first
                    or (link.link_type==const.LINK_FUNCTION and first==41 and second)
                if shopId and shopId>0 then
                    local found,shop=pcall(data.row,"shop","shop_config",shopId)
                    if found and shop then
                        host.log(string.format("Guide shop: id=%d type=%d gate=%d redirect=%d",
                            tonumber(shop.id) or 0,tonumber(shop.shop_type) or 0,
                            tonumber(shop.function_node_id) or 0,tonumber(shop.shop_link_target_id) or 0))
                    end
                end
            end
            if link.link_type==const.LINK_FUNCTION then
                node.specialFun={}
                node.gate=link.function_node
                if node.gate then
                    local allowed,level=openNode(nil,node.gate)
                    node.unknown=allowed==nil
                    node.requiredLevel=allowed==false and level or nil
                end
                if not node.unknown then dto.setFunction(node) end
                node.route=destination(link.link_id)
            elseif link.link_type==const.LINK_SHOP then
                -- ShopConfigReader and LinkDto.setShop gate on function_node_id.
                -- No vendor inventory or time-limited shop session is available.
                node.unknown=true
                local found,shop=pcall(data.row,"shop","shop_config",link.link_id[1])
                local gate=found and tonumber(shop.function_node_id)
                if gate then
                    local allowed,level=openNode(nil,gate)
                    node.gate=gate
                    if allowed==false then node.unknown=false; node.requiredLevel=level end
                end
            elseif link.link_type==const.LINK_NOT_JUMP then dto.setOpen(node,true)
            elseif link.link_type==const.LINK_NOT_OPEN then dto.setOpen(node,false)
            else node.unknown=true end
        else
            local legend=node.linkType==const.LINK_TYPE3
            local copy=data.row("copy","strongh",node.id)
            local chapter=assert(tonumber(copy.at_copy_id))
            local page=chapterRow(chapter,legend)
            node.linkDb.link_type=legend and const.LINK_HERO_LEGEND or const.LINK_COPY
            node[legend and "copyHeroLegendData" or "copyData"]={
                copyInfo={name=assert(copy.name),stronghHead=copy.strongh_head},
                pageInfo={id=chapter,name=assert(page.name),copyType=tonumber(page.copy_type)},
                max=tonumber(copy.default_limit)}
            node.unknown=true
            local entry=not legend and campaignStages[node.id]
            if entry and entry.chapter==chapter and entry.kind==tonumber(page.copy_type)
                and entry.stage.limit==tonumber(copy.default_limit) then
                local stage=entry.stage
                node.unknown=type(stage.open)~="boolean"
                node.isOpen=stage.open==true
                if type(stage.remaining)=="number" then
                    node.copyData.current=stage.remaining
                    node.hasCopyNum=stage.remaining
                end
            end
        end
    end
    function dto:new(options)
        local node=setmetatable({linkType=options.linkType,id=options.id,linkDb={},hasCopyNum=0,isOpen=false},{__index=self})
        if not pcall(loadLink,node) then node.unknown=true; node.missing=true end
        return node
    end
    local base=localController("BaseGuideCell")
    local cell=localController(inline and "HeroFragmentGuideCell" or "BagGuideCell")
    local original=localController(inline and "HeroGuideUIAdapter" or "BagGuidePanel")
    local cellLayout=inline and "UI_Bag_heroGuideCell" or "UI_Guide_Cell"
    local function add(node,index)
        local view=layout(cellLayout)
        local root=view.root
        env.baseJsonUI={new=function(_,name)
            assert(name==cellLayout)
            return {getUIByName=function(_,key) return view:getUIByName(key) end,
                setTouchEnabled=function(_,v) root:setTouchEnabled(v) end,getSize=function() return root:getSize() end,
                addTouchEventListener=function(_,fn) root:addTouchEventListener(fn) end}
        end}
        local obj=setmetatable({addChild=function() end,setSize=function() end},{__index=cell})
        function obj:selected(sender,event)
            if not active() or event~=TOUCH_EVENT_ENDED then return end
            if owner~=profile.uid then return end
            if node.gate then
                -- The snapshot can expire while the source popup is open.
                selector.refresh()
                local allowed,level=openNode(nil,node.gate)
                if allowed==false and level then message(strings.locked:format(level)); return end
                if allowed~=true or node.requiredLevel then message(strings.unknown); return end
            end
            if node.copyData then
                if node.unknown then unsupported()
                elseif not matches(stageView) then message(strings.campaignMissing)
                elseif not node.isOpen then message("Ải chưa mở.")
                elseif jump and jump("fuben") then close()
                else unsupported() end
                return
            end
            if node.unknown or (node.isOpen and node.linkDb.link_type==const.LINK_FUNCTION and not node.route) then
                unsupported(); return
            end
            base.selected(self,sender,event)
        end
        function obj:setCopy()
            local c=node.copyData
            self.lb_title:setText(c.pageInfo.name.." -- "..c.copyInfo.name)
            local kind=c.pageInfo.copyType==2 and "Tinh anh" or "Thường"
            self.lb_copyName:setText(kind..(c.max and c.max>0 and ("  "..(c.current or "?").."/"..c.max) or "  Chưa rõ lượt"))
            self.img_lock:setVisible(not node.unknown and not node.isOpen)
            self.img_go:setVisible(not node.unknown and node.isOpen and jump~=nil)
        end
        function obj:setIcon()
            guideIcon(host,node,self,base,env.resPathConst.Icon)
        end
        obj:ctor()
        if inline then root:setTouchEnabled(true); base.setTouch(obj,false) end
        if node.missing then
            reportIcon(host,node,"unreadable-link")
            obj.lb_title:setText("Chưa đọc được nguồn #"..node.id)
            obj.lb_copyName:setText("")
            obj.img_icon:setVisible(false)
        else base.setData(obj,node,index) end
        if node.unknown or (node.isOpen and node.linkDb.link_type==const.LINK_FUNCTION and not node.route) then
            obj.img_go:setVisible(false)
            obj.img_lock:setVisible(false)
        end
        if node.requiredLevel then
            obj.lb_copyName:setText(strings.locked:format(node.requiredLevel))
        end
        list:pushBackCustomItem(root)
    end
    local state=setmetatable({panel=panel,_listViewAdapter={resetData=function(_,links)
            for i,node in ipairs(links) do add(node,i) end
            list:jumpToTop()
        end}},{__index=original})
    if inline then
        list:setItemsMargin(2)
        state._listViewAdapter:resetData(state:checkStronghLink(info))
    else
        state.lb_name,state.lb_have=field("Label_name"),field("Label_ownNum")
        state.img_icon,state._fixNum=field("Image_icon"),0
        state._oneKeySweepBtn,state._oneKeyResetBtn=field("Button_yijian"),field("Button_reset")
        local function icon()
            local quality=hero and info.init_quality or info.quality
            local path
            if hero then path=require("scripts/hero_portraits")[row.head_pic]
            elseif row.small_pic and row.small_pic:match("^[%w_]+/[%w_.-]+$") then
                path="gameImage/icon/"..row.small_pic..".png"
            end
            if not path or CCFileUtils:sharedFileUtils():fullPathForFilename(path)==path then
                state.img_icon:setVisible(false)
                host.log("Missing guide icon for template "..tid)
                return
            end
            local picture=setmetatable({},{__index=modules("BaseItemIcon")})
            picture:ctor()
            picture:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=tid,num=1},100)
            picture.lblIconNum:setVisible(false)
            picture.root:setPosition(ccp(state.img_icon:getPositionX(),state.img_icon:getPositionY()))
            state.img_icon:setVisible(false)
            panel.root:addChild(picture.root)
        end
        state.addHeroIcon,state.addItemIcon=icon,icon
        env.mainData.herosData={getHtidNum=function() return tonumber(owned) end}
        env.mainData.bagData={getNumByTempId=function() return tonumber(owned) end}
        if stack then
            local types=env.itemConsts
            local kind=types.ITEM_TYPE_NORMAL
            info.id=tid
            if stock.table=="item_soul" then
                kind=types.ITEM_TYPE_HEROFRAGMENT
                info.composit_hero_id=assert(tonumber(row.composit_hero_id))
                local target=data.row("hero","hero",info.composit_hero_id)
                info.frag_count=assert(tonumber(target.frag_count))
            elseif stock.table=="item_fragment" then
                kind=types.ITEM_TYPE_FRAGMENT
                info.frag_count=assert(tonumber(row.frag_count))
            else assert(stock.table=="item_normal") end
            state:setItemInfo({dbItem=info,num=tonumber(owned),tempItemType=kind})
        elseif unknown then
            -- BagGuidePanel.setItemInfoById performs arithmetic on bag counts.
            -- Use its source and icon paths without supplying a fabricated count.
            state.lb_name:setText(info.name)
            state.lb_name:setColor(ccc3(env.qualityColourConst.getColourByQualityId(info.quality)))
            state._listViewAdapter:resetData(state:checkStronghLink(info))
            state:addItemIcon(tid)
        elseif hero then state:setHeroInfoById(tid) else state:setItemInfoById(tid) end
        state.lb_have:setText(unknown and require("scripts/vi_VN").heroGuideUnknown
            or owned..(info.frag_count and ("/"..info.frag_count) or ""))
        state:_setItemId(not hero and tid or nil,info)
        for _,button in ipairs({state._oneKeySweepBtn,state._oneKeyResetBtn}) do
            button:enableTitleStroke(ccc3(0x82,0x24,0x0f),1,true)
        end
        if g.util and g.util.addLabelStroke then g.util.addLabelStroke(state.lb_name,ccc3(0,0,0)) end
        panel:addEvent({Button_yijian=unsupported,Button_reset=unsupported})
        panel:addTouchBeginSoundMap(state:createTabSound())
        panel.root:setTouchEnabled(true)
        panel.root:addTouchEventListener(function(_,event) if active() and event==TOUCH_EVENT_ENDED then close() end end)
    end
    local function refresh()
        if #info.strongh_link==0 or not active() then return end
        require("scripts/campaign").read(host,function(view)
            if not active() or not matches(view) then return end
            local ok,problem=pcall(function()
                selector.refresh()
                local nextStages={}
                for _,chapter in ipairs(view.chapters) do
                    for _,stage in ipairs(chapter.stages) do
                        assert(not nextStages[stage.id],"duplicate campaign stage")
                        nextStages[stage.id]={chapter=chapter.id,kind=chapter.kind,stage=stage}
                    end
                end
                campaignStages,stageView=nextStages,view
                local rows=state:checkStronghLink(info)
                list:removeAllItems()
                state._listViewAdapter:resetData(rows)
            end)
            if not ok then host.log("Campaign links: "..tostring(problem)) end
        end)
    end
    return panel,refresh
end

return guide
