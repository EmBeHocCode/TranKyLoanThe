-- CopyInfo is a read-only stage inspection. The original sweep1 callback
-- opens FormationPanel. It must never consume a challenge or buy a reset.
return function(host,layout,modules,proxy,point,kind,visible,dismiss,message,unavailable,formation)
    local stage=point.stage
    local quote=type(stage.quote)=="table" and stage.quote or nil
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
        -- An elite condition list requires the verified judge and star rules.
        get("Label_zhujianNum"):setText("—")
    end
    get("Label_spendExecution"):setText(lang("shen_45"))
    get("Label_gainPrice"):setText(lang("shen_46"))
    get("Label_executionNum"):setText(quote and tostring(quote.winCost) or "—")
    get("Label_gainPriceNum"):setText("—")
    get("Label_gainExpNum"):setText("—")
    local reset=remaining==0
    get("Label_lessNumTitle"):setText(lang(reset and "shen_47" or "shen_48"))
    get("Label_lessNum"):setText(remaining and not reset and (remaining.."/"..limit) or "—")
    get("Button_buyNum"):setVisible(reset)
    get("Button_buyNum"):setTitleText(lang("reset"))
    local batch=quote and quote.sweepLabel
    local sweep=type(batch)=="number" and batch>=1 and batch<=10 and batch%1==0
        and remaining~=nil and batch<=remaining and (point.stars or 0)>0
    get("Button_sweep"):setVisible(sweep)
    if sweep then get("Button_sweep"):setTitleText(string.format(lang("shen_49"),batch)) end
    if normal then
        get("Button_sweep2"):setVisible(sweep and limit==99)
        get("Button_buyNum2"):setVisible(reset)
    end
    local busy=false
    local function active() return not busy and visible(panel) end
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
        else message("Chưa hỗ trợ vào trận.") end
    end
    info:regBtnCb(lineup,pending,fight,pending,pending)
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
