-- Activity 2. Keep the baseline panel, list, cell and button logic. Only the
-- authenticated host selects the reward variant and changes player state.
local data = require("scripts/client_data")
local controllers = require("scripts/controller")
local rewardIcon=require("scripts/reward_icon")
local vi=require("scripts/vi_VN").growthRewards

local function renderedWidth(node)
    local renderer=node.getVirtualRenderer and node:getVirtualRenderer()
    local size=renderer and renderer:getContentSize() or node:getSize()
    return size.width*node:getScaleX()
end

local function fitLabel(label,available)
    local width=renderedWidth(label)
    if available>0 and width>available then label:setScale(label:getScaleX()*available/width) end
end

-- A blocked read can still include verified, invariant reward rows. A
-- per-row variant must never be inferred from the client clock or level.
local function blocked(view,tier,level)
    if tier.rewardUnverified then return vi.variant end
    if tier.missing then return vi.missing end
    if type(view.blockReason)=="string" and view.blockReason~="" then
        return vi.status[view.blockReason] or vi.unavailable
    end
    if tier.status and tier.status~="ready" then
        return vi.status[tier.status] or vi.status.growth_reward_unsupported
    end
    if not tier.supported then return vi.status.growth_reward_unsupported end
    if not tier.canClaim or tier.level>level then return vi.status.level_locked end
end

return function(host,open,layout,close,current,sync,notify,profile)
    local function message(text) notify(vi.title,text) end
    local function failure() message(vi.failure) end
    local show
    local function render(view,readError)
        if view and view.allClaimed then close(); message(vi.all); return end
        local factory={}
        local env=setmetatable({
            priceIconFactory=factory, resPathConst={PublicSource="jsonUI/publicSource/",Frame="gameImage/frame/",Icon="gameImage/icon/"},
            mainData={userdata={level=profile.level,checkActRewardIsChange=function() return "" end}},
            util=setmetatable({shader=host.shade,
                dealNumToWanStr=tostring},{__index=g.util})
        },{__index=g})
        local mod=controllers(nil,{g=env,CCSize=CCSizeMake,CCPoint=ccp})
        env.priceTypeConst=mod("PriceTypeConst")
        env.headFrameConst=mod("HeadFrameConst")
        local base,tab,cell=mod("ActivityPanel"),mod("ActivityListBtnCell"),mod("ActivityGrowUpCell")
        CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/UI_activity.plist")
        local panel=open("UI_activity_commonMenu")
        -- Panel_top puts the original title immediately after Button_exit.
        -- The localized texture is wider than the design-time image. Keep its
        -- left edge clear of the button without moving the button or hitbox.
        local back=panel:getUIByName("Button_exit")
        local heading=panel:getUIByName("Image_systemName")
        local right=back:getPositionX()+(1-back:getAnchorPoint().x)*back:getSize().width*back:getScaleX()
        local minX=right+heading:getAnchorPoint().x*renderedWidth(heading)
        if heading:getPositionX()<minX then heading:setPositionX(minX) end
        panel:addEvent(base.createTabEvent({close=close}))
        panel:addTouchBeginSoundMap(base.createTabSound())
        -- Keep the real activity route and page visible when the reviewed
        -- reward catalog is absent. Only a server tier may create a claim.
        local red,pending,stale=false,false,false
        if view then
            view.received={}
            for _,tier in ipairs(view.entries) do
                if tier.claimed then table.insert(view.received,tier.level) end
                tier.isGet=tier.claimed
            end
            mod("ActivityGrowUpItem").sortByGet({},view.entries)
        end
        local info=data.row("activity","activity",2)
        local choice=layout("UI_activity_activityCell")
        local title=choice:getUIByName("Label_name")
        title:setText(info.name)
        local icon=choice:getUIByName("Image_19")
        if info.icon and info.icon:match("^activity/[%w_-]+$") then icon:loadTexture("gameImage/icon/"..info.icon..".png") end
        local menu={data=info,image_red=choice:getUIByName("Image_red")}
        local iconRight=icon:getPositionX()+(1-icon:getAnchorPoint().x)*renderedWidth(icon)
        local dotLeft=menu.image_red:getPositionX()-menu.image_red:getAnchorPoint().x*renderedWidth(menu.image_red)
        fitLabel(title,2*math.min(title:getPositionX()-iconRight,dotLeft-title:getPositionX()))
        tab.setRedPointVisible(menu,false)
        choice:getUIByName("Button_activity"):setBright(false)
        choice:addEvent(tab.createTabEvent({cellSelectedBySelf=function() if not pending and current(panel) then show(panel) end end}))
        choice:addTouchBeginSoundMap(tab.createTabSound())
        panel:getUIByName("ListView_show"):pushBackCustomItem(choice.root)
        local page=layout("UI_activity_levelGift")
        panel:getUIByName("Panel_show"):addChild(page.root)
        page:getUIByName("Image_titleBg"):loadTexture("jsonUI/publicSource/big/public_big_dengjilibao.pvr.ccz")
        local list=page:getUIByName("ListView_reward")
        list:setItemsMargin(5)
        if not view then
            message(vi.status[readError] or vi.unavailable)
            return
        end
        if #view.entries==0 then message(vi.empty); return end
        local proxy=setmetatable({getGrowUpData=function() return view.received end},{__index=mod("ActivityGrowUpProxy")})
        local function claim(tier)
            if pending or not current(panel) or tier.claimed then return end
            if stale then show(panel); return end
            local reason=blocked(view,tier,profile.level)
            if reason then message(reason); return end
            pending=true
            host.request("beginGrowthClaim",{tier.level,view.revision,view.configRevision},
                "(ILjava/lang/String;Ljava/lang/String;)Z",function(status)
                    if not current(panel) then return end
                    pending=false
                    if status=="ok" then
                        -- An accepted claim must not be repeated after a failed refresh.
                        stale=true
                        tab.setRedPointVisible(menu,false)
                        if not sync() then failure() end
                        show(panel)
                    elseif status=="already_claimed" or status=="stale_profile" or status=="catalog_changed" then
                        stale=true
                        tab.setRedPointVisible(menu,false)
                        message(vi.changed)
                        show(panel)
                    else message(vi.status[status] or vi.unknown) end
                end,function() pending=false; if current(panel) then failure() end end)
        end
        local price=mod("PriceIcon")
        local function drawReward(prize,style)
            if prize.type==env.priceTypeConst.ITWM_HEAD_FRAME then
                local frame=require("scripts/profile_frames").row(prize.templateId)
                assert(frame.id==prize.templateId and tonumber(frame.avatar_box_class)==env.headFrameConst.HEADFRAME_TYPE_ACTIVITY)
                local name=frame.avatar_box_source
                assert(name and name:match("^[%w_-]+$"))
                frame.avatar_box_type=tonumber(frame.avatar_box_type)
                local node=Layout:create()
                local width=env.priceTypeConst.getIconWidthByType(style)
                node:setSize(CCSizeMake(width,width))
                local model=setmetatable({proxy={getHeadFrameDbData=function() return {frame} end},
                    addChild=function(_,child) node:addChild(child) end},{__index=mod("HeadFrameNode")})
                if frame.avatar_box_type==env.headFrameConst.HEADFRAME_RES_TYPE_IMAGE then
                    local path=env.resPathConst.PublicSource.."avatar_box/"..name..".png"
                    assert(CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
                else
                    assert(frame.avatar_box_type==env.headFrameConst.HEADFRAME_RES_TYPE_EFFECT)
                    model.addEffect=function(_,effect,path,size)
                        assert(effect==name and path=="common/")
                        assert(require("scripts/profile_frames").draw(host,node,frame,size/2,size/2,size-15))
                    end
                end
                model:setData(frame.id,style,true)
                return node
            end
            return rewardIcon(factory,price,prize,style,host)
        end
        -- ActivityGrowUpCell builds its rewards synchronously. Reserve only
        -- the failed slot and keep every other verified reward in its place.
        local currentTier
        function factory:createIconByTable(prize,style)
            local ok,icon=pcall(drawReward,prize,style)
            if ok and icon then return icon end
            currentTier.missing=true
            if host.log then host.log("Growth level "..currentTier.level.." missing icon "..tostring(prize.templateId)) end
            local empty=Layout:create()
            local width=env.priceTypeConst.getIconWidthByType(style)
            empty:setSize(CCSizeMake(width,width))
            empty:setTouchEnabled(false)
            return empty
        end
        for _, tier in ipairs(view.entries) do
            local item=layout("UI_activity_levelGiftCell")
            local button=item:getUIByName("Button_get")
            local state=setmetatable({items={},proxy=proxy,Button_recieve=button,
                addChild=function(_,child) item.root:addChild(child) end,
                lvImg={setText=function(_,lv)
                    local digits=Layout:create()
                    digits:setPosition(ccp(1,0))
                    digits:setScale(0.8)
                    digits:setAnchorPoint(ccp(0.5,0.5))
                    item:getUIByName("Panel_level"):addChild(digits)
                    local sprites=assert(require("scripts/hud_status").numberSprites(digits,"bigvip",lv,0,0))
                    -- BaseNumberImage sizes the container before applying its centre anchor.
                    local width,height=0,0
                    for _,sprite in ipairs(sprites) do
                        local size=sprite:getContentSize()
                        width,height=width+size.width,math.max(height,size.height)
                    end
                    digits:setSize(CCSizeMake(width,height))
                end},
                getReward=function() claim(tier) end},{__index=cell})
            state:initIcon()
            item:addEvent(state:createTabEvent())
            item:addTouchBeginSoundMap(state:createTabSound())
            local rewards=not tier.rewardUnverified and type(tier.reward)=="table" and tier.reward or {}
            tier.missing=#rewards==0
            currentTier=tier
            local ok,err=pcall(state.setData,state,{lv=tier.level,reward=rewards})
            currentTier=nil
            if not ok then
                tier.missing=true
                state:closeItems()
                state:setBtnState()
                if host.log then host.log("Growth level "..tier.level.." display: "..tostring(err)) end
            end
            -- ui_66 already means “Đạt cấp”. The Chinese suffix is redundant
            -- in Vietnamese. Reuse this label for status, never the button image.
            local label=item:getUIByName("Label_4")
            local reason=blocked(view,tier,profile.level)
            label:setVisible(reason~=nil and not tier.claimed)
            if tier.claimed then
                button:setTouchEnabled(false)
            elseif reason then
                label:setText(reason)
                label:setAnchorPoint(ccp(0,0.5))
                label:setFontSize(20)
                local empty=#rewards==0 or not ok
                local x=empty and 20 or 215
                label:setPosition(ccp(x,empty and button:getPositionY() or label:getPositionY()))
                local limit=empty and button:getPositionX()-button:getAnchorPoint().x*button:getSize().width
                    or item.root:getSize().width
                fitLabel(label,limit-x-15)
                if tier.level<=profile.level then env.util:shader(button,1) end
                button:setTouchEnabled(false)
            else
                red=true
            end
            list:pushBackCustomItem(item.root)
        end
        tab.setRedPointVisible(menu,red)
        if list.refreshView then list:refreshView() end
        list:jumpToTop()
    end
    show=function(parent)
        host.request("beginGrowthRead",{},"()Z",function(status)
            if parent and not current(parent) then return end
            if status=="growth_locked" then message(vi.status.growth_locked); return end
            if status=="growth_unverified" or status=="growth_gate_unverified"
                or status=="server_open_time_unverified" or status=="route_unavailable" then
                host.loading.switch(function() if not parent or current(parent) then render(nil,status) end end,
                    function() close(); failure() end)
                return
            end
            if status~="ok" then failure(); return end
            local ok,view=pcall((cjson or require("cjson")).decode,host.bridge("growthRewards",{},"()Ljava/lang/String;"))
            if not ok or type(view)~="table" or type(view.entries)~="table" or type(view.revision)~="string"
                or type(view.configRevision)~="string" then failure(); return end
            host.loading.switch(function() if not parent or current(parent) then render(view) end end,
                function() close(); failure() end)
        end,failure)
    end
    return function() show(nil) end
end
