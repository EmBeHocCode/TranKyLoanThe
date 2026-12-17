-- Activity 2. Keep the baseline panel, list, cell and button logic. Only the
-- authenticated host selects the reward variant and changes player state.
local data = require("scripts/client_data")
local controllers = require("scripts/controller")
local rewardIcon=require("scripts/reward_icon")

return function(host,open,layout,close,current,sync,notify,profile)
    local function message(text) notify("Quà cấp độ",text) end
    local function failure() message("Chưa đọc được trạng thái nhận quà từ máy chủ.") end
    local show
    local function render(view)
        if view and view.allClaimed then close(); message("Đã nhận đủ quà cấp độ."); return end
        local factory={}
        local env=setmetatable({
            priceIconFactory=factory, resPathConst={PublicSource="jsonUI/publicSource/",Frame="gameImage/frame/",Icon="gameImage/icon/"},
            mainData={userdata={level=profile.level,checkActRewardIsChange=function() return "" end}},
            util=setmetatable({shader=host.shade,
                dealNumToWanStr=tostring},{__index=g.util})
        },{__index=g})
        local mod=controllers(nil,{g=env,CCSize=CCSizeMake})
        env.priceTypeConst=mod("PriceTypeConst")
        env.headFrameConst=mod("HeadFrameConst")
        local base,tab,cell=mod("ActivityPanel"),mod("ActivityListBtnCell"),mod("ActivityGrowUpCell")
        CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/UI_activity.plist")
        local panel=open("UI_activity_commonMenu")
        panel:addEvent(base.createTabEvent({close=close}))
        panel:addTouchBeginSoundMap(base.createTabSound())
        -- Keep the real activity route and page visible when the reviewed
        -- reward catalog is absent. Only a server tier may create a claim.
        local red=false
        if view then
            view.received={}
            for _,tier in ipairs(view.entries) do
                if tier.claimed then table.insert(view.received,tier.level) end
                if tier.canClaim then red=true end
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
        tab.setRedPointVisible({data=info,image_red=choice:getUIByName("Image_red")},red)
        choice:getUIByName("Button_activity"):setBright(false)
        choice:addEvent(tab.createTabEvent({cellSelectedBySelf=function() if current(panel) then show(panel) end end}))
        choice:addTouchBeginSoundMap(tab.createTabSound())
        panel:getUIByName("ListView_show"):pushBackCustomItem(choice.root)
        local page=layout("UI_activity_levelGift")
        panel:getUIByName("Panel_show"):addChild(page.root)
        page:getUIByName("Image_titleBg"):loadTexture("jsonUI/publicSource/big/public_big_dengjilibao.pvr.ccz")
        local list=page:getUIByName("ListView_reward")
        list:setItemsMargin(5)
        if not view then
            message("Máy chủ chưa có cấu hình quà cấp độ đã xác minh.")
            return
        end
        if #view.entries==0 then message("Chưa có mốc quà hiển thị ở cấp hiện tại."); return end
        local proxy=setmetatable({getGrowUpData=function() return view.received end},{__index=mod("ActivityGrowUpProxy")})
        local pending=false
        local function claim(tier)
            if pending or not current(panel) or tier.claimed then return end
            if not tier.supported or tier.missing then message("Chưa hỗ trợ đầy đủ phần thưởng ở mốc này."); return end
            if not tier.canClaim then message("Chưa đạt cấp nhận quà."); return end
            pending=true
            host.request("beginGrowthClaim",{tier.level,view.revision,view.configRevision},
                "(ILjava/lang/String;Ljava/lang/String;)Z",function(status)
                    if not current(panel) then return end
                    pending=false
                    if status=="ok" then
                        if not sync() then failure(); return end
                        show(panel)
                    elseif status=="already_claimed" or status=="stale_profile" or status=="catalog_changed" then
                        message("Dữ liệu đã thay đổi. Đang tải lại danh sách.")
                        show(panel)
                    elseif status=="bag_full" then message("Túi không còn đủ chỗ nhận quà.")
                    elseif status=="capacity_unverified" then message("Chưa xác minh được sức chứa túi.")
                    else message("Máy chủ chưa xác nhận giao dịch.") end
                end,function() pending=false; failure() end)
        end
        local price=mod("PriceIcon")
        function factory:createIconByTable(prize,style)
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
            return rewardIcon(factory,price,prize,style)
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
                    require("scripts/hud_status").numberSprites(digits,"bigvip",lv,0,0)
                end},
                getReward=function() claim(tier) end},{__index=cell})
            state:initIcon()
            item:addEvent(state:createTabEvent())
            item:addTouchBeginSoundMap(state:createTabSound())
            local ok=pcall(state.setData,state,{lv=tier.level,reward=tier.reward})
            if not ok then
                tier.missing=true
                state:closeItems()
                state:setBtnState()
            end
            if not tier.claimed and (tier.missing or not tier.supported) then
                button:setBright(false)
                button:setTouchEnabled(true)
            end
            list:pushBackCustomItem(item.root)
        end
        list:jumpToTop()
    end
    show=function(parent)
        host.request("beginGrowthRead",{},"()Z",function(status)
            if parent and not current(parent) then return end
            if status=="growth_locked" then message("Hoạt động chưa mở."); return end
            if status=="growth_unverified" or status=="growth_gate_unverified"
                or status=="server_open_time_unverified" or status=="route_unavailable" then
                host.loading.switch(function() if not parent or current(parent) then render(nil) end end,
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
