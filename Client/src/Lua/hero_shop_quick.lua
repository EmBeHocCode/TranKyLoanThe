-- ShopQuickPanel is a selection view. Its catalogue is not a stock snapshot.
-- Never send a purchase or persist choices without a server quote.
local controller=require("scripts/controller")
local data=require("scripts/client_data")
local shop=require("scripts/vi_VN").heroShop
local vi=shop.quickBuy
local groups={"heroes","fragments","items"}

local function fit(label,text,maxWidth)
    label:setText(text)
    local width=label:getVirtualRenderer():getContentSize().width
    if width*label:getScaleX()>maxWidth then label:setScale(maxWidth/width) end
end

local function selection()
    local proxy={selectedHerosMap={},selectedItemsMap={}}
    function proxy:map(kind) return kind==1 and self.selectedHerosMap or self.selectedItemsMap end
    function proxy:pushItemInMap(row,kind) self:map(kind)[row.id]=row end
    function proxy:popItemFromMap(row,kind) self:map(kind)[row.id]=nil end
    -- BaseShopProxy.selectedDataByType keeps the selected entries first.
    function proxy:ordered(rows,kind)
        local first,rest={},{}
        for _,row in ipairs(rows) do
            local list=self:map(kind)[row.id] and first or rest
            list[#list+1]=row
        end
        for _,row in ipairs(rest) do first[#first+1]=row end
        return first
    end
    return proxy
end

local function iconFor(modules,env,row)
    if not row.path or not env.qualityColourConst.colourTable[row.quality] then return end
    local icon
    if row.kind=="heroes" then
        icon=env.makeBadge()
        local key=assert(row.path:match("^gameImage/icon/(.+)%.png$"))
        icon:setRecord({init_quality=row.quality,head_pic=key},100)
    else
        local class=modules((row.kind=="fragments" or row.fragmentIcon) and "FragmentItemIcon" or "BaseItemIcon")
        icon=setmetatable({},{__index=class})
        icon:ctor()
        icon:setItemInfo({templateId=row.id,small_pic=row.path,dbItem={quality=row.quality},num=1},100)
        icon.lblIconNum:setVisible(false)
    end
    icon.root:setTouchEnabled(false)
    return icon.root
end

return function(host,layout,parentRoot,profile,config,active,notify,close,roster,snapshot)
    local function notice(text) notify(shop.title,text) end
    local lookup=require("scripts/hero_shop_owned")(snapshot,profile,roster)
    local ok,catalog,issues,stats=pcall(require("scripts/hero_shop_catalog"),profile,roster)
    if not ok then host.log("Shop catalogue: "..tostring(catalog)); catalog={} end
    if issues and issues>0 then
        host.log("Shop catalogue gaps: "..issues)
        if stats then
            host.log(("Hero shop diagnostics: wares=%d ignored=%d duplicates=%d icon=%d format=%d missing=%d unsupported=%d invalid=%d formation=%d [%s]"):format(
                stats.wares,stats.ignored,stats.duplicates,stats.icon,stats.format,stats.missing,
                stats.unsupported,stats.invalid,stats.formation,table.concat(stats.examples,",")))
        end
    end
    if ok then
        host.log(("Hero shop catalogue: heroes=%d fragments=%d items=%d"):format(
            #catalog.heroes,#catalog.fragments,#catalog.items))
        -- Only public template IDs. Never log the player's inventory or selection.
        local treasure={}
        for _,row in ipairs(catalog.items) do
            if row.fragmentIcon and row.id>400000000 and row.id<=500000000 then
                treasure[#treasure+1]=row.id
            end
        end
        if #treasure>0 then
            table.sort(treasure)
            host.log("Hero shop treasure templates: "..table.concat(treasure,","))
        end
    end
    local fragments={}
    for _,row in ipairs(catalog.fragments or {}) do fragments[row.id]=true end
    local read,cfg=pcall(data.row,"current_config","current_config",1)
    local lower=read and cfg and tonumber(cfg.shop_lower_limit)
    local gold=tonumber(profile.gold)
    local hasLimit=lower and lower>0 and lower%1==0 and gold and gold>=0 and gold%1==0 and gold<2^53
    local env=setmetatable({
        soundConst=setmetatable({SOUND_SELECTED=65,SOUND_BAG_OPEN_GRID_BTN=64},{__index=g.soundConst}),
        mainData={userdata={gold=gold}},
        databaseManager={currentConfigReader={getShopLowerLimit=function() return lower end,
            getShopDefaultNum=function() return tonumber(cfg.shop_default_num) end}},
        alertSuspend={showAlert=function() notice(vi.lower:format(lower)) end},
        baseJsonUI={new=function(_,name) return layout(name) end},
        priceIconFactory={
            getPriceNameByTypeAndID=function() return vi.soul end,
            getPriceIconPath=function() return "gameImage/priceIcon/herosoulicon_6.png" end}
    },{__index=g})
    local modules=controller({
        ["ui.TabButtonList"]={new=function()
            return setmetatable({_playTouchBeginSound=function() host.playEffect(5) end},
                {__index=require("scripts/ui/TabButtonList")})
        end},
        ["ui.PageNavigatorUI"]={new=function()
            return setmetatable({_curPage=1,_totalNum=1},{__index=controller()("PageNavigatorUI")})
        end}
    },{g=env,CCSize=CCSizeMake,CCPoint=ccp,AudioEngine={playEffectByID=host.playEffect}})
    env.shopConst=modules("ShopConst")
    assert(tonumber(config.id)==env.shopConst.SHOP_TYPE_SOUL and tonumber(config.if_refresh)==1)
    env.iconTipTypeConst=modules("IconTipTypeConst")
    env.itemConsts=modules("ItemConsts")
    env.itemFactory={getItemTypeByTid=function(_,id)
        if fragments[id] then return env.itemConsts.ITEM_TYPE_HEROFRAGMENT end
    end}
    require("scripts/union_icons").bind(modules,env)
    env.resPathConst.ItemFrame="gameImage/frame/item/"
    local base,cellBase=modules("ShopQuickPanel"),modules("ShopQuickChooseCell")
    local proxy=selection()
    -- Only resource 15 is verified for Shop Tướng. Unknown configurations
    -- must not inherit the editor's sample currencies or checked controls.
    local soul=assert(modules("PriceTypeConst").HERO_SOUL)
    local known=tonumber(config.consume_res_id)==soul
    local state=setmetatable({_shopType=env.shopConst.SHOP_TYPE_SOUL,_proxy=proxy,
        _consumeList=known and {soul} or {},_isSelect1=known},{__index=base})
    function state:setOutSideClose(enabled)
        self.panel.root:setTouchEnabled(enabled)
        self.panel.root:addTouchEventListener(function(_,event)
            if event==TOUCH_EVENT_ENDED and active() then close() end
        end)
    end
    -- Keep the panel detached while resolving assets and building the first
    -- page. A failed controller import or widget lookup cannot block Back.
    function state:addWidget(view) self.root=view.root end
    function state:setButtonNames()
        for i,title in ipairs(vi.tabs) do
            local button=self["bt_tag"..i]
            button:setTitleText(title)
            button:setTitleFontSize(21)
        end
        self.bt_buy:setTitleText(shop.quick)
    end
    local function updateLimit()
        for _,name in ipairs({"Button_add500","Button_reduce500"}) do
            state.panel:getUIByName(name):setTouchEnabled(state._isSelect3==true)
        end
    end
    function state:selected(i)
        if not active() or i==2 then return end
        if not known or (i==3 and not hasLimit) then notice(vi.missing); return end
        base.selected(self,i)
        updateLimit()
    end
    function state:add500() if active() and self._isSelect3 then base.add500(self) end end
    function state:reduce500() if active() and self._isSelect3 then base.reduce500(self) end end
    function state:quickBuy()
        if not active() then return end
        if not known then notice(vi.missing)
        elseif not self._isSelect1 and not self._isSelect3 then notice(vi.payment)
        elseif not next(proxy.selectedHerosMap) and not next(proxy.selectedItemsMap) then notice(vi.need)
        else notice(vi.stock) end
    end
    state:_initlayout()
    local panel=state.panel
    local function get(name) return panel:getUIByName(name) end
    fit(get("Label_des"),vi.hint,280)
    fit(get("Label_des1"),vi.method,260)
    fit(get("Label_des2"),vi.limit,225)
    fit(get("Label_goldName"),vi.gold,52)
    fit(state.lb_resourceName1,known and vi.soul or vi.unknown,82)
    state.resImg1:setVisible(known)
    state.img_select1:setVisible(known)
    state.selectBg2:setVisible(false)
    state.selectBg2:setTouchEnabled(false)
    state.goldPanel:setTouchEnabled(false)
    if not known then
        state.goldPanel:setPosition(ccp(state.selectBg2:getPositionX(),state.selectBg2:getPositionY()))
    end
    if hasLimit and gold>=lower then state:_initNavigator() else state.lb_cost:setText(vi.unknown) end
    updateLimit()
    local generation=0
    local function addCell(parent,row,kind,x)
        local view=layout("UI_Shop_shortcutBuy_choose_cell")
        local function field(name) return view:getUIByName(name) end
        local cell=setmetatable({_type=kind,_data=row,_is_have=row.deployed==true,
            img_select=field("Image_select1"),tip_bg=ImageView:create()},{__index=cellBase})
        cell:setProxy(proxy)
        view.root:addChild(cell.tip_bg)
        cell.tip_bg:setPosition(ccp(10,95))
        cell:initSelected()
        cell:initTip()
        local name=field("Label_name")
        fit(name,row.name,330)
        g.util.addLabelStroke(name,ccc3(0,0,0))
        if env.qualityColourConst.colourTable[row.quality] then
            name:setColor(ccc3(env.qualityColourConst.getColourByQualityId(row.quality)))
        end
        fit(field("Label_des"),vi.own,126)
        fit(field("Label_own"),lookup(row) or vi.unknown,130)
        local slot=field("Image_slot")
        local loaded,icon=pcall(iconFor,modules,env,row)
        if loaded and icon then slot:addChild(icon)
        else
            slot:setVisible(false)
            if not loaded then host.log("Quick icon "..row.id..": "..tostring(icon)) end
        end
        local token=generation
        view.root:addTouchEventListener(function(sender,event)
            if generation==token and active() then cell:selected(sender,event) end
        end)
        view.root:setPosition(ccp(x,0))
        parent:addChild(view.root)
    end
    local function show(index)
        generation=generation+1
        local list=state.listview
        list:removeAllItems()
        list:setItemsMargin(5)
        local kind=index==1 and 1 or 2
        local rows=proxy:ordered(catalog[groups[index]] or {},kind)
        local knownCounts=0
        for _,row in ipairs(rows) do if lookup(row)~=nil then knownCounts=knownCounts+1 end end
        host.log(("Hero shop owned: tab=%d verified=%d total=%d"):format(index,knownCounts,#rows))
        for i=1,#rows,2 do
            local line=Layout:create()
            line:setSize(CCSizeMake(942,122))
            addCell(line,rows[i],kind,0)
            if rows[i+1] then addCell(line,rows[i+1],kind,476) end
            list:pushBackCustomItem(line)
        end
        list:jumpToTop()
        if #rows==0 then notice(vi.empty) end
    end
    function state:onBtnCallback(i) if active() then show(i) end end
    state:_setTagButtons()
    show(1)
    parentRoot:addChild(state.root,100)
    return panel
end
