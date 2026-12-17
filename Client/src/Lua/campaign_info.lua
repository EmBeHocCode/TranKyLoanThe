-- CopyInfo is a read-only stage inspection. The original sweep1 callback
-- opens FormationPanel. It must never consume a challenge or buy a reset.
local data=require("scripts/client_data")
local rewardIcon=require("scripts/reward_icon")

-- show_loops is a list of possible item icons, not a drop table. Preserve
-- duplicates and source order. Never invent an item for an unmatched row.
local function drops(raw,info,modules,list)
    if not raw or raw=="" then return end
    local keys={}
    for i,value in ipairs(data.fields((raw:gsub(",","|")),"|")) do
        local id=tonumber(value)
        assert(value:match("^%d+$") and id>0 and id<=2147483647,"Invalid item reference")
        keys[i]=id
    end
    local cell=modules("DropItemCell_noName")
    local pending={}
    for i,entry in ipairs(info:_groupDropTb(keys)) do
        local root=Layout:create()
        root:setSize(CCSizeMake(90,90))
        local row=setmetatable({addChild=function(_,node) root:addChild(node) end,
            removeAllChildrenWithCleanup=function() root:removeAllChildrenWithCleanup(true) end},{__index=cell})
        row:setData(entry,i)
        pending[i]=root
    end
    for _,root in ipairs(pending) do list:pushBackCustomItem(root) end
end

-- CopyDto pairs get_star[i] with the first tuple of star_reward<i>.
-- Only a server bitset identifies which conditions were met.
local function eliteConditions(point,proxy,modules,list)
    local raw=point.conditions
    if not raw or raw=="" then return end
    local keys=data.fields((raw:gsub(",","|")),"|")
    assert(#keys<=3 and #keys==point.maxStarNum,"Star count mismatch")
    local bits=point.stage.eliteBits
    if bits==(cjson or require("cjson")).null then bits=nil end
    assert(bits==nil or type(bits)=="number","Invalid star flags")
    if not bits and point.stars==0 then bits=0 end
    local status
    if bits then
        assert(bits>=0 and bits%1==0 and bits<2^#keys,"Invalid star flags")
        status=setmetatable({},{__index=modules("BitArray")})
        status:setDecimal2BitArray(bits)
        local score=0
        for i=1,#keys do score=score+status:getBitValueByIndex(i) end
        assert(score==point.stars,"Elite score mismatch")
    end
    proxy.curCopyId=point.id
    function proxy:checkIsReachConditionByIndex(key,index)
        assert(key==point.id and status)
        return status:getBitValueByIndex(index)==1
    end
    local cell=modules("StarConditionCell")
    local pending={}
    for index,key in ipairs(keys) do
        local first=(point.previews[index]:gsub("\\~",",")):match("^([^,]+)")
        local prize=data.fields(first,"|")
        assert(key:match("^%d+$") and tonumber(key)>0 and tonumber(key)<=2147483647
            and #prize==3,"Invalid star preview")
        for i,v in ipairs(prize) do
            assert(v:match("^%d+$") and tonumber(v)<=2147483647,"Invalid star reward")
            prize[i]=tonumber(v)
        end
        assert(prize[3]>0)
        local row=setmetatable({},{__index=cell})
        function row:addChild(ui) self.root=ui.root end
        if not status then function row:refreshUI() self._markImg:setVisible(false) end end
        row:_initLayout()
        row:setData({starId=tonumber(key),reward=prize},index)
        pending[index]=row.root
    end
    for _,root in ipairs(pending) do list:pushBackCustomItem(root) end
end

-- BaseCopyInfoSprite displays nominal EXP. The actual credit may be capped.
-- Compare the server string without rounding a 64-bit product in LuaJIT.
local function previewExp(amount,reward,level)
    if type(amount)~="string" or not reward or reward<0 or reward>2147483647 or reward%1~=0
        or type(level)~="number" or level<1 or level>2147483647 or level%1~=0 then return "—" end
    local low=reward%1000000*level
    local high=math.floor(reward/1000000)*level+math.floor(low/1000000)
    local expected=high==0 and tostring(low) or string.format("%.0f%06d",high,low%1000000)
    return amount==expected and amount or "—"
end

local function terms(point)
    local stage=point.stage
    local quote=type(stage.quote)=="table" and stage.quote~=(cjson or require("cjson")).null and stage.quote or nil
    local remaining=type(stage.remaining)=="number" and stage.remaining or nil
    local limit=stage.limit
    if remaining then assert(remaining>=0 and remaining%1==0 and limit==point.sourceLimit,"Attempt mismatch") end
    if quote then
        assert(type(quote.winCost)=="number" and quote.winCost==point.sourceCost,"Cost mismatch")
        if type(quote.entryCost)=="number" then
            assert(quote.entryCost==point.sourceEntry and quote.winRemainder==quote.winCost-quote.entryCost,
                "Entry cost mismatch")
        end
        if type(quote.requiredLevel)=="number" then
            assert(quote.requiredLevel==point.levelLimit,"Level mismatch")
        end
    end
    return quote,remaining,limit
end

return function(host,layout,modules,proxy,point,kind,level,visible,dismiss,message,unavailable,formation,factory)
    local quote,remaining,limit=terms(point)
    local panel=layout("UI_cuplicate_InfoPanel")
    local function field(key) return panel:getUIByName(key) end
    local state=setmetatable({_panel=panel,_proxy=proxy,_copyDto=point,_copyId=point.id,
        _headImg=field("Image_head"),_lightImg=field("Image_judianLight"),
        _titleLbl=field("Label_title")},{__index=modules("CopyInfo")})
    if point.stars==nil then
        function state:_refreshStar()
            for i=1,3 do
                field("Image_star"..i):setVisible(false)
                field("Image_starbg"..(i==1 and "" or i)):setVisible(false)
            end
        end
    end
    state:_refreshUI()
    state:_initHead()
    local normal=kind==1
    local info=setmetatable({},{__index=modules(normal and "NormalCopyInfoSprite" or "EliteCopyInfoSprite")})
    local page=layout(info:getJsonUIName())
    local function get(key) return page:getUIByName(key) end
    field("Panel_fuben"):addChild(page.root)
    if not normal then
        for _,key in ipairs({"Image_30","Image_24"}) do
            get(key):loadTexture("cuplicate_bg_reward.png",UI_TEX_TYPE_PLIST or 1)
        end
        get("Label_zhujianNum"):setText("—")
    end
    get("Label_spendExecution"):setText(lang("shen_45"))
    get("Label_gainPrice"):setText(lang("shen_46"))
    get("Label_gainPriceNum"):setText("—")
    get("Button_buyNum"):setTitleText(lang("reset"))
    local reset,sweep
    local function counters()
        get("Label_executionNum"):setText(quote and tostring(quote.winCost) or "—")
        get("Label_gainExpNum"):setText(normal and quote and previewExp(quote.playerExp,point.sourceReward,level) or "—")
        reset=remaining==0
        get("Label_lessNumTitle"):setText(lang(reset and "shen_47" or "shen_48"))
        get("Label_lessNum"):setText(remaining and not reset and (remaining.."/"..limit) or "—")
        get("Button_buyNum"):setVisible(reset)
        local batch=quote and quote.sweepLabel
        sweep=remaining~=nil and remaining>0 and (point.stars or 0)>0
        local known=sweep and type(batch)=="number" and batch>=1 and batch<=10 and batch%1==0 and batch<=remaining
        get("Button_sweep"):setVisible(sweep)
        if sweep then get("Button_sweep"):setTitleText(known and string.format(lang("shen_49"),batch) or "Càn quét") end
        if normal then
            get("Button_sweep2"):setVisible(sweep and limit==99)
            get("Button_buyNum2"):setVisible(reset)
        end
    end
    counters()
    function panel.refreshAttempts()
        if not visible(panel) then return end
        local ok,q,left=pcall(terms,point)
        if ok then quote,remaining=q,left
        else quote,remaining=nil,nil; host.log("Campaign refresh: "..tostring(q)) end
        counters()
    end
    local busy=false
    local function active() return not busy and visible(panel) end
    local icon=modules("PriceIcon")
    function factory:createIconByTable(price,style)
        local node,name=rewardIcon(self,icon,{type=price[1],templateId=price[2],amount=price[3]},style)
        node:setTouchEnabled(true)
        node:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and active() then
                message(name and ("Xem trước vật phẩm "..name..".") or "Chưa có mô tả vật phẩm.")
            end
        end)
        return node
    end
    local ok,reason=pcall(drops,point.displayItems,info,modules,get("ListView_drop"))
    if not ok then
        host.log("Campaign display items "..point.id..": "..tostring(reason))
        message("Chưa đủ dữ liệu hiển thị vật phẩm có thể rơi.")
    end
    if not normal then
        local ready,problem=pcall(eliteConditions,point,proxy,modules,get("ListView_reward"))
        if not ready then
            host.log("Campaign elite criteria "..point.id..": "..tostring(problem))
            message("Chưa xác minh được điều kiện sao của ải.")
        end
    end
    local function pending() if active() then unavailable() end end
    local function lineup()
        if not active() then return end
        busy=true
        formation(panel,function() return visible(panel) end,function(changed)
            if not visible(panel) then return end
            busy=false
            if changed then dismiss(panel) end
        end)
    end
    local function fight()
        if not active() then return end
        if not quote or type(quote.affordable)~="boolean" then unavailable()
        elseif not quote.affordable then message("Không đủ thể lực.")
        elseif reset then message("Đã hết lượt khiêu chiến.")
        elseif not remaining then message("Chưa xác minh số lượt còn lại.")
        else
            if host.loading and host.loading.busy and host.loading.busy() then return end
            local function deploymentMessage(code)
                local messages={
                    invalid_stage="Mã ải không hợp lệ.",
                    campaign_unavailable="Chưa tải được tiến độ ải.",
                    stage_locked="Ải chưa mở.",
                    stage_level_locked="Cấp nhân vật chưa đủ để vào ải.",
                    stage_terms_unverified="Chưa xác minh đủ chi phí và giới hạn của ải.",
                    no_attempts="Đã hết lượt khiêu chiến.",
                    insufficient_execution="Không đủ thể lực.",
                    arrangement_unverified="Chưa xác minh được lịch vị trí chiến đấu.",
                    formation_policy_unavailable="Chưa tải được điều kiện ô chiến đấu.",
                    battle_lineup_changed="Đội hình chiến đấu đã thay đổi, hãy tải lại.",
                    formation_changed="Đội hình đã thay đổi, hãy tải lại.",
                    slot_locked="Ô chiến đấu chưa mở ở cấp hiện tại.",
                    starter_required="Đội hình chưa có chủ tướng.",
                    opponents_unverified="Chưa xác minh được đội quái của ải.",
                    hero_skills_unverified="Chưa xác minh được kỹ năng của tướng.",
                    battle_catalog_unverified="Catalog trận đấu chưa được xác minh.",
                    battle_grid_unverified="Trận đấu chưa đủ cấu hình lưới đã xác minh.",
                    player_reward_unverified="Chưa xác minh được EXP thưởng của ải.",
                    player_curve_unverified="Chưa xác minh được đường cấp nhân vật.",
                }
                return messages[code] or "Chưa chuẩn bị được trận đấu."
            end
            -- The formation button remains a separate, real mutation flow.
            -- A challenge must preflight the current server lineup directly,
            -- so a stale local panel can never be treated as a battle start.
            local ticket={}
            busy=ticket
            local function finish(code)
                if busy~=ticket then return end
                busy=false
                if not active() then return end
                if code==nil then message("Chưa kết nối được tính năng kiểm tra đội hình."); return end
                if code~="ok" then
                    message(deploymentMessage(code))
                    return
                end
                local raw=host.bridge("campaignDeployment",{},"()Ljava/lang/String;")
                local ok,view=pcall((cjson or require("cjson")).decode,raw)
                if not ok or type(view)~="table" or view.stageId~=point.id or
                    type(view.deploymentRevision)~="string" or #view.deploymentRevision~=64 or
                    not view.deploymentRevision:match("^%x+$") or
                    type(view.heroes)~="table" or #view.heroes<1 then
                    message("Dữ liệu đội hình trận chưa hợp lệ.")
                    return
                end
                -- This is a real server preflight. Wave stats and result
                -- settlement are still separate, so do not claim victory.
                message("Đội hình hợp lệ. Chưa đủ dữ liệu để bắt đầu trận đấu.")
            end
            host.request("beginCampaignDeployment",{point.id},"(I)Z",finish,finish)
        end
    end
    local function sweepReason(quick)
        if not active() or not sweep or (quick and (not normal or limit~=99)) then return end
        local check=quote and quote[quick and "quickSweep" or "sweep"]
        if type(check)~="table" then unavailable(); return end
        if check.status=="level_locked" and type(check.requiredLevel)=="number"
            and check.requiredLevel%1==0 and check.requiredLevel>level then
            message("Càn quét mở ở cấp "..check.requiredLevel..".")
        elseif check.status=="three_stars_required" then message("Cần đạt 3 sao để càn quét.")
        elseif check.status=="insufficient_execution" then message("Không đủ thể lực.")
        elseif check.status=="ticket_missing" then message("Không đủ vé càn quét.")
        elseif check.status=="ticket_unverified" then message("Chưa xác minh được vé càn quét.")
        elseif check.status=="unlock_unverified" then message("Chưa xác minh điều kiện mở càn quét.")
        elseif check.status=="drops_unverified" then message("Chưa hỗ trợ càn quét vì thiếu dữ liệu phần thưởng.")
        else unavailable() end
    end
    info:regBtnCb(lineup,function() sweepReason(false) end,fight,pending,function() sweepReason(true) end)
    page:addEvent(info:createTabEvent())
    local mask=field("Image_mask_bg")
    mask:setTouchEnabled(true)
    function panel.back() if active() then dismiss(panel) end end
    mask:addTouchEventListener(function(_,event)
        if event==TOUCH_EVENT_ENDED then panel.back() end
    end)
    panel.root:setTouchEnabled(true)
    host.playEffect(point.enterEffectId)
    return panel
end
