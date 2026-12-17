-- Owned by the current hero bag, including when entered via the refinery.
-- Shop stock, free quotas and refresh prices belong to a server snapshot.
local data=require("scripts/client_data")
local vi=require("scripts/vi_VN").heroShop
local controller=require("scripts/controller")

local function visible(widget,show)
    widget:setVisible(show)
    widget:setTouchEnabled(show)
end

local function available(path)
    local full=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
    return full and full~="" and full~=path
end

local function picture(modules,id)
    local raw=data.row("picture_offset","picture_offset",id)
    assert(tonumber(raw.id)==id and raw.pic_id:match("^[%w_%-][%w_/%-]*$") and not raw.pic_id:find("//",1,true))
    local function pair(value)
        local parts=data.fields((value:gsub(",","|")),"|")
        assert(#parts==2 and tonumber(parts[1]) and tonumber(parts[2]))
        return {tonumber(parts[1]),tonumber(parts[2])}
    end
    local row={pic_id=raw.pic_id,pic_offset=pair(raw.pic_offset),pic_flip=tonumber(raw.pic_flip),
        scale=raw.scale and raw.scale~="" and pair(raw.scale) or {},centre_offset={}}
    local info=modules("PictureOffsetReader").getPictureInfoById({getRowById=function() return row end},id)
    if not available(info.url) then info.url="gameImage/"..raw.pic_id..".pvr.ccz" end
    assert(available(info.url),"Unpackaged portrait "..raw.pic_id)
    return info
end

-- GET /roster and a profile energy tick can settle the owner's clock
-- independently. A roster may carry its revision only on hero attributes.
local function rosterState(roster,revision,utid)
    if type(roster)~="table" or type(roster.heroes)~="table" then return end
    local mainId
    local stale=roster.revision~=nil and tostring(roster.revision)~=tostring(revision)
    for _,hero in ipairs(roster.heroes) do
        if type(hero)~="table" then return end
        if hero.attributes~=nil and (type(hero.attributes)~="table" or
                hero.attributes.ownerRevision~=tostring(revision)) then stale=true end
        if hero.isMain==true then
            if mainId or type(hero.id)~="string" or not hero.id:match("^[1-9]%d*$")
                or hero.templateId~=utid then return end
            mainId=hero.id
        end
    end
    return mainId,stale
end

return function(host,layout,profile,notify,currentPanel,sync)
    local modal
    local constants=controller()("ShopConst")
    local function accepts(id) return id==constants.SHOP_TYPE_SOUL end
    local function message(text) notify(vi.title,text) end
    local function dismiss(all)
        local m=modal
        if not m then return false end
        if m.quick and not all then
            m.quick.root:removeFromParentAndCleanup(true)
            m.quick=nil
        elseif m.help and not all then
            m.help.root:removeFromParentAndCleanup(true)
            m.help=nil
        else
            modal=nil
            m.root:removeFromParentAndCleanup(true)
        end
        return true
    end
    local function mount(parent,shop,valid)
        local cfg=data.row("current_config","current_config",1)
        local quickVip,quickLevel=tonumber(cfg.shop_shortcutBuy_vip),tonumber(cfg.shop_shortcutBuy_lv)
        local multiLevel=tonumber(cfg.shop_multi_refresh_level)
        local m={proxy={select=true},_shopConfig=shop}
        local function live() return modal==m and currentPanel()==parent and not m.help and not m.quick and valid() end
        local function blocked() if live() then message(vi.unavailable) end end
        local function explain(_,id)
            if not live() or id~=45 then return end
            local ok,view=pcall(require("scripts/introduction"),host,layout,m.root,id,
                function() return modal==m and m.help~=nil end,
                function(v) if modal==m and m.help==v then dismiss() end end)
            if ok then m.help=view else
                host.log("Hero shop introduction 45: "..tostring(view))
                message(vi.help)
            end
        end
        local db={currentConfigReader={
            getShopShortCutBuyVip=function() return quickVip or math.huge end,
            getShopShortCutBuyLevel=function() return quickLevel or math.huge end}}
        local env={config={},util=g.util,soundConst=g.soundConst,shopConst=constants,databaseManager=db,
            mainData={userdata={level=profile.level,vip=tonumber(profile.vip) or -1}},
            resPathConst={PublicSource="jsonUI/publicSource/",GameImage="gameImage/"},fileTypeConst={PNG=".png"},
            baseJsonUI={new=function(_,name)
                local panel=layout(name)
                function panel:getSize() return self.root:getSize() end
                return panel
            end},
            assetManager={addSpriteFrameByName=function(_,name)
                assert(name=="shop")
                CCSpriteFrameCache:sharedSpriteFrameCache():addSpriteFramesWithFile("jsonUI/uiSourcePkg/shop.plist")
            end},
            panelNameConst={introductionPanel="help"},moduleManager={open=explain}}
        -- Bind only the local view. Never construct network or console proxies.
        local modules=controller({["game.modules.console.ConsoleProxy"]={ins=function() return nil end}},
            {g=env,CCPoint=ccp,CCSize=CCSizeMake,CCRect=function(x,y,w,h)
                assert(w>0 and h>0,"Invalid portrait crop")
                return (CCRectMake or CCRect)(x,y,w,h)
            end})
        setmetatable(m,{__index=modules("SoulShopView")})
        function m:addChild(panel) self.root=panel.root end
        function m:setSize(size) self.root:setSize(size) end
        function m:createTabEvent()
            local actions=modules("BaseShopView").createTabEvent(self)
            -- The stock service does not own a red-dot subscription in this client.
            actions.Button_back=function() if modal==m then dismiss() end end
            return actions
        end
        m._refreshList,m._refreshFive=blocked,blocked
        function m:_quickBuy()
            if not live() or not self.bt_quickBuy:isVisible() then return end
            if shop.if_refresh~=1 then return blocked() end
            if m.pending or (host.loading and host.loading.busy and host.loading.busy()) then return end
            local view,roster,owner,revision,utid=nil,parent.heroRoster,profile.uid,profile.revision,profile.utid
            local function active() return modal==m and view~=nil and m.quick==view and currentPanel()==parent end
            local function current()
                return live() and profile.uid==owner and profile.utid==utid and parent.heroRoster==roster
            end
            local function request(method,args,signature,done)
                local ticket={}
                m.pending=ticket
                local function finish(status)
                    if m.pending~=ticket then return end
                    m.pending=nil
                    if current() and profile.revision==revision then done(status) end
                end
                host.request(method,args,signature,finish,function() finish(nil) end)
            end
            local function payload(name)
                local raw=host.bridge(name,{},"()Ljava/lang/String;")
                local ok,value=pcall((cjson or require("cjson")).decode,raw)
                if ok and type(value)=="table" then return value end
            end
            local function present(snapshot)
                if not current() or profile.revision~=revision then return end
                local ok,result=pcall(require("scripts/hero_shop_quick"),host,layout,m.root,profile,shop,
                    active,notify,function() if active() then dismiss() end end,roster,snapshot)
                if ok then
                    view=result
                    m.quick=view
                else
                    host.log("Hero shop quick: "..tostring(result))
                    message(vi.quickBuy.missing)
                end
            end
            local mainId,stale=rosterState(roster,revision,utid)
            if not owner or not revision or not mainId then return present() end
            local readMaterials,refreshed
            local function refresh()
                if refreshed or not sync then return present() end
                refreshed=true
                -- One coherent profile + roster read, never relabel old rows.
                request("beginFormationRead",{},"()Z",function(status)
                    if status~="ok" then return present() end
                    local fresh=payload("roster")
                    if not fresh or not sync() then return present() end
                    if not current() or not profile.revision then return end
                    revision=profile.revision
                    local id,mismatch=rosterState(fresh,revision,utid)
                    if id~=mainId or mismatch then return present() end
                    parent.heroRoster,roster=fresh,fresh
                    if host.log then host.log("Hero shop roster synchronized") end
                    readMaterials()
                end)
            end
            readMaterials=function()
                request("beginShopMaterialsRead",{mainId},"(Ljava/lang/String;)Z",function(status)
                    if status=="stale_profile" then return refresh() end
                    local stock=status=="ok" and payload("shopMaterials") or nil
                    if stock and stock.revision~=tostring(revision) then return refresh() end
                    present(stock)
                end)
            end
            if stale then refresh() else readMaterials() end
        end
        local multi=shop.if_refresh==1 and multiLevel~=nil and profile.level>=multiLevel
        function m:_select()
            if live() and multi then modules("BaseShopView")._select(self) end
        end
        m:_initLayout()
        m.root:setTouchEnabled(true)
        local title="jsonUI/publicSource/word/"..assert(shop.title_word:match("^[%w_%-]+$"))..".png"
        assert(available(title),"Unpackaged title "..shop.title_word)
        local ok,pic=pcall(picture,modules,shop.picture_id)
        if ok then
            db.pictureOffsetReader={getPictureInfoById=function(_,id) assert(id==shop.picture_id) return pic end}
            m:_initTitle()
        else
            m.img_title:loadTexture(title)
            m.lb_talk:setText(shop.talk)
            m.img_pic:setVisible(false)
            host.log("Hero shop portrait: "..tostring(pic))
        end
        -- The Vietnamese title is wider than the editor image. Keep the
        -- speech bubble clear of its left edge without moving the portrait.
        local titleParent=m.img_title:getParent()
        if titleParent then
            local left=titleParent:getPositionX()+m.img_title:getPositionX()-m.img_title:getContentSize().width/2
            m.img_talk:setPositionX(math.min(m.img_talk:getPositionX(),left-m.img_talk:getSize().width/2-6))
        end
        m.img_talk:setVisible(shop.talk~="")
        m.bt_quickBuy:setTitleText(vi.quick)
        visible(m.bt_quickBuy,m.bt_quickBuy:isVisible())
        visible(m.bt_explain,m.bt_explain:isVisible())
        visible(m.bt_reward,false)
        visible(m.listview_reward,false)
        m.bt_shop:setTitleText(vi.shop)
        m.bt_shop:setTouchEnabled(false)
        m.bt_shop:setBright(false)
        m.listview:setTouchEnabled(false)
        for _,node in ipairs({m.panel_note,m.panel_free,m.panel_refreshCost,m.lb_time,m.lb_max_times}) do
            node:setVisible(false)
        end
        -- Remove all editor examples (prices, countdowns and purchase caps).
        m.panel_refresh:setVisible(shop.if_refresh==1)
        m.bt_refresh:setTouchEnabled(shop.if_refresh==1)
        visible(m.button_five,multi)
        m.panel_choose:setVisible(multi)
        m.img_bg_select:setTouchEnabled(multi)
        m.img_select:setVisible(multi and m.proxy.select)
        if not multi then m.panel_refresh:setPositionX(m.panel_refresh_x+100) end
        m.panel:getUIByName("Label_choose"):setText(vi.maximum)
        m.panel:getUIByName("Label_des"):setVisible(false)
        local note=m.lb_note
        note:setText(vi.stock)
        note:setAnchorPoint(ccp(0.5,0.5))
        note:setPosition(ccp(m.listview:getPositionX()+m.listview:getSize().width/2,
            m.listview:getPositionY()+m.listview:getSize().height/2))
        note:setVisible(true)
        require("scripts/resource_bar")(env,modules,m.root,{{profile.copper,"gameImage/priceIcon/coppericon.png"},
            {profile.gold,"gameImage/priceIcon/goldicon.png"},{nil,"gameImage/priceIcon/herosoulicon.png"}})
        parent.root:addChild(m.root,200)
        modal=m
        host.log("Hero shop opened: id="..shop.id.." portrait="..tostring(ok).." multi="..tostring(multi))
    end
    local function open(id,valid)
        if not accepts(id) or modal or not valid() then return false end
        local parent=currentPanel()
        if not parent then return false end
        local ok,result=pcall(function()
            local shop=data.row("shop","shop_config",id)
            assert(tonumber(shop.id)==id)
            local node=shop.function_node_id
            if node and node~="" and node~="156" then
                local selector=require("scripts/lobby_menu")(profile)
                selector.refresh()
                local allowed,level=selector.gate(assert(tonumber(node)))
                if not allowed then
                    message(allowed==false and level and vi.locked:format(level) or vi.missing)
                    return false
                end
            end
            -- A type-2 row is a redirect, never an offer to open this panel.
            assert(tonumber(shop.shop_type)==constants.SHOP_TYPE_1,"Unknown shop or redirect")
            local refresh=tonumber(shop.if_refresh)
            assert(refresh==0 or refresh==1)
            mount(parent,{id=id,title_word=shop.title_word,talk=shop.talk or "",consume_res_id=shop.consume_res_id,
                picture_id=assert(tonumber(shop.picture_id)),if_refresh=refresh},valid)
            return true
        end)
        if not ok then
            host.log("Hero shop: "..tostring(result))
            message(vi.missing)
            return false
        end
        return result
    end
    return {accepts=accepts,open=open,dismiss=dismiss,active=function() return modal~=nil end}
end
