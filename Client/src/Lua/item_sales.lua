local controllers=require("scripts/controller")
local sales={}
local vi=require("scripts/vi_VN").bag.sale

-- Explicit Dev projection only. Keep unknown currencies, multiple returns and
-- unsupported rows out of the reviewed price list.
function sales.project(data)
    local limit=tonumber(data.row("current_config","current_config",1).sell_item_limit)
    assert(limit and limit>=1 and limit%1==0 and limit<=2147483647)
    local result={limit=limit,items={}}
    for _,kind in ipairs({"item_normal","item_direct"}) do
        local db=kind=="item_normal" and kind or "item"
        for _,id in ipairs(data.ids(db,kind)) do
            local row=data.row(db,kind,id)
            if tonumber(row.sell)==1 then
                local raw=row.refinery_reward
                if not raw or raw=="" then raw=row.hero_refinery_reward end
                local price=tonumber((raw or ""):match("^1|0|([1-9]%d*)$"))
                if price and price<=2147483647 then
                    table.insert(result.items,{templateId=id,sell=1,currencyType=1,unitPrice=price})
                end
            end
        end
    end
    assert(#result.items>0)
    return result
end

local showSale

function sales.open(host,bag,layout,snapshot,items,icon,active,closed,notify,sync,refresh)
    local function notice(text) notify(vi.title,text) end
    local limit=snapshot.saleLimit
    if type(limit)~="number" or limit<1 or type(snapshot.saleRevision)~="string" or
        #snapshot.saleRevision~=64 or type(snapshot.revision)~="string" then
        notice(vi.priceMissing)
        return
    end
    local rows={}
    local total=0
    for _,item in ipairs(items) do
        local rule=item.sale
        if type(rule)=="table" and rule.sell==1 and rule.templateId==item.templateId and
            rule.currencyType==1 and not item.lotId and not item.text.expire_time then
            local n=tonumber(item.quantity)
            total=total+n*rule.unitPrice
            if total>9007199254740991 then notice(vi.overflow); return end
            local row=setmetatable({id=item.templateId,refinery_reward={{1,0,rule.unitPrice}}},{__index=item.dbItem})
            table.insert(rows,{id=item.templateId,num=n,quantity=item.quantity,dbItem=row,
                text=item.text,tempItemType=item.tempItemType})
        end
    end
    if #rows==0 then notice(vi.none); return end
    return showSale(host,bag,layout,snapshot,rows,icon,active,closed,notify,limit,sync,refresh,false)
end

-- Hero fragments use refineryHeroFragment, a different transaction and
-- currency from normal item sales. Read the bag again and preview local
-- prices only. Neither the price nor the selection enters beginSellItems.
function sales.openFragments(host,bag,layout,active,notify)
    if not active() or bag.dismissSale or (host.loading.busy and host.loading.busy()) then return end
    local strings=vi.fragments
    local function notice(text) notify(strings.title,text) end
    local panel
    local function dismiss(force)
        if bag.dismissSale~=dismiss then return false end
        if panel then panel.dismiss(force) else bag.dismissSale=nil end
        return true
    end
    bag.dismissSale=dismiss
    local function current() return bag.dismissSale==dismiss and active() end
    local function closed() if bag.dismissSale==dismiss then bag.dismissSale=nil end end
    local function show()
        local snapshot=(cjson or require("cjson")).decode(host.bridge("ownedAssets",{},"()Ljava/lang/String;"))
        assert(type(snapshot)=="table" and type(snapshot.revision)=="string" and type(snapshot.fragments)=="table")
        -- /inventory/owned projects only stacks covered by the active
        -- fragment catalog. Without that catalog an empty list proves nothing.
        local revision=snapshot.configRevision
        if type(revision)~="string" or #revision~=64 or not revision:match("^%x+$") then
            closed(); notice(strings.catalogMissing); return
        end
        local stacks,seen,invalid={},{},false
        for _,stack in ipairs(snapshot.fragments) do
            if type(stack)~="table" or type(stack.kind)~="string" then invalid=true
            elseif stack.kind=="hero" then
                local id=stack.templateId
                if type(id)~="number" or id<=50000 or id>60000 or id%1~=0 then invalid=true
                elseif seen[id] then seen[id]="duplicate"; invalid=true
                else seen[id]=true; stacks[#stacks+1]=stack end
            end
        end
        if #stacks==0 then closed(); notice(invalid and strings.invalidRows or strings.none); return end
        local data=require("scripts/client_data")
        local limit=tonumber(data.row("current_config","current_config",1).sell_item_limit)
        assert(limit and limit>=1 and limit%1==0 and limit<=2147483647)
        local module=controllers()
        local types=module("PriceTypeConst")
        local colours=module("QualityColourConst").colourTable
        local rows,total={},0
        local function add(stack)
            local id=stack.templateId
            local soul=data.row("item","item_soul",id)
            local quality=tonumber(soul.quality)
            assert((not soul.id or tonumber(soul.id)==id) and colours[quality] and type(soul.name)=="string" and soul.name~="")
            assert(type(stack.quantity)=="string" and stack.quantity:match("^[1-9]%d*$"))
            local amount=tonumber(stack.quantity)
            assert(amount and amount>0 and amount%1==0 and amount<=9007199254740991)
            -- A divergent recipe still has an identifiable stack. Show it,
            -- but give neither manual selection nor the quality filter a price.
            local target=tonumber(soul.composit_hero_id)
            local count,country
            if target and target==stack.targetId and target>0 and target%1==0 then
                local ok,hero=pcall(data.row,"hero","hero",target)
                if ok and type(hero)=="table" and (not hero.id or tonumber(hero.id)==target) then
                    local required=tonumber(hero.frag_count)
                    if required and required>0 and required%1==0 and required==stack.required then
                        count,country=required,tonumber(hero.country)
                    end
                end
            end
            local raw=soul.refinery_reward
            if not raw or raw=="" then raw=soul.hero_refinery_reward end
            local kind,price=(type(raw)=="string" and raw or ""):match("^([1-9]%d*)|0|([1-9]%d*)$")
            price=tonumber(price)
            local reward
            if count and tonumber(kind)==types.HERO_SOUL and price and price<=2147483647 then
                total=total+price*amount
                reward={{types.HERO_SOUL,0,price}}
            end
            rows[#rows+1]={id=id,num=amount,quantity=stack.quantity,frag_count=count or "—",text={},
                heroDbItem={country=country},dbItem={id=id,quality=quality,name=soul.name,refinery_reward=reward}}
        end
        for _,stack in ipairs(stacks) do
            if seen[stack.templateId]==true and not pcall(add,stack) then invalid=true end
        end
        if total>9007199254740991 then closed(); notice(vi.overflow); return end
        if #rows==0 then closed(); notice(strings.invalidRows); return end
        panel=showSale(host,bag,layout,snapshot,rows,nil,current,closed,notify,limit,nil,nil,true)
        if invalid then notice(strings.invalidRows) end
    end
    local function finish(status)
        if not current() then closed(); return end
        if status~="ok" then closed(); notice(strings.missing); return end
        local ok,reason=pcall(show)
        if not ok then
            closed()
            host.log("Hero fragment sale: "..tostring(reason))
            notice(strings.missing)
        end
    end
    host.request("beginAssetsRead",{},"()Z",finish,function() finish(nil) end)
end

showSale=function(host,bag,layout,snapshot,rows,icon,active,closed,notify,limit,sync,refresh,fragments)
    local strings=fragments and vi.fragments or vi
    local function notice(text) notify(strings.title,text) end
    local panel=layout("UI_Bag_fragmentSellPanel")
    local dialog,pending,disposed
    local function enabled() return not disposed and not pending and active() end
    local function closeDialog()
        if not pending and dialog then dialog.root:removeFromParentAndCleanup(true); dialog=nil end
    end
    local function center(parent,child,z)
        local frame=parent:getSize()
        child:setAnchorPoint(ccp(0.5,0.5))
        child:setPosition(ccp(frame.width/2,frame.height/2))
        child:setTouchEnabled(true)
        parent:addChild(child,z)
    end
    local function close()
        if not enabled() or dialog then return end
        disposed=true
        panel.root:removeFromParentAndCleanup(true)
        closed()
    end
    function panel.dismiss(force)
        if fragments and force and not disposed then
            disposed=true
            panel.root:removeFromParentAndCleanup(true)
            closed()
            return
        end
        if not enabled() then return end
        if dialog then closeDialog() else close() end
    end
    local function bindDialog(current,events)
        for key,handler in pairs(events) do
            events[key]=function()
                if enabled() and dialog==current then handler() end
            end
        end
        current:addEvent(events)
    end
    local function currencyIcon()
        return fragments and "gameImage/priceIcon/herosoulicon.png" or "gameImage/priceIcon/coppericon.png"
    end
    local env={soundConst=setmetatable({SOUND_SELECTED=65},{__index=g.soundConst}),
        priceIconFactory={getPriceIconPath=currencyIcon},noteConst={BAG_SELLCELL_SELECTED=1},
        databaseManager={currentConfigReader={getSellItemLimit=function() return limit end}},
        alertSuspend={showAlert=function() notice(vi.limit:format(limit)) end},
        util={getTblLen=function(_,t) local n=0; for _ in pairs(t) do n=n+1 end; return n end}}
    local state
    local module=controllers(nil,{g=setmetatable(env,{__index=g}),
        sendNotification=function() state:updateLayout() end})
    env.itemConsts=module("ItemConsts")
    env.itemQualityConst=module("ItemQualityConst")
    local tags=module("BagConsts")
    local tag=fragments and tags.BUTTONSOULFRAGMENT or tags.BUTTONITEM
    local proxy=setmetatable({currentType=fragments and module("PriceTypeConst").HERO_SOUL or 1,
        currentClass=tag},{__index=module("BagFragmentSellProxy")})
    proxy:clearItemMap()
    if fragments then proxy:sortHeroFragment(rows) else proxy:sortItem(rows) end
    local priced={}
    for _,row in ipairs(rows) do
        if row.dbItem.refinery_reward then priced[#priced+1]=row end
    end
    local function field(key) return panel:getUIByName(key) end
    state=setmetatable({proxy=proxy,lb_num=field("Label_num"),lb_priceNum=field("Label_priceNum"),
        img_icon=field("Image_icon")},{__index=module("BagFragmentSellPanel")})
    field("Label_price"):setText(vi.credit)
    field("Label_chooseNum"):setText(vi.selected)
    field("Button_choose"):setTitleFontSize(19)
    for _,key in ipairs({"Button_choose","Button_sell"}) do
        field(key):enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
    end
    function state:updateLayout()
        module("BagFragmentSellPanel").updateLayout(self)
        self.lb_num:setText(string.format("%.0f",self.proxy.currentSelectedNum))
        self.lb_priceNum:setText(string.format("%.0f",self.proxy.currentPrice))
    end
    local cells={}
    function state:openChoosePanel()
        if not enabled() or dialog then return end
        dialog=layout("UI_Bag_ChoosePanel")
        local current=dialog
        local filter=setmetatable({_index=tag,choose1=false,choose2=false,close=closeDialog,
            img_choose1=dialog:getUIByName("Image_choose1"),img_choose2=dialog:getUIByName("Image_choose2"),
            _callback=function(qualities)
                if not enabled() or dialog~=current then return end
                proxy:filterQualityData(priced,qualities)
                for _,cell in ipairs(cells) do cell:_initSelectedStatus() end
                state:updateLayout()
            end},{__index=module("BagSellChoosePanel")})
        filter.img_choose1:setVisible(false)
        filter.img_choose2:setVisible(false)
        -- UILang assigns the same string to both. Restore the two distinct
        -- labels selected by BagSellChoosePanel._initLayout for normal items.
        dialog:getUIByName("Label_quality1"):setText(lang("zyl_bag_27"))
        dialog:getUIByName("Label_quality2"):setText(lang("zyl_bag_28"))
        for _,key in ipairs({"Button_close","Button_confirm"}) do
            dialog:getUIByName(key):enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
        end
        bindDialog(current,filter:createTabEvent())
        dialog:addTouchBeginSoundMap(filter:createTabSound())
        center(panel.root,dialog.root,10)
    end
    function state:itemSell()
        if not enabled() or dialog then return end
        local ids,selection={},{}
        for id in pairs(proxy.sellMap) do ids[#ids+1]=id end
        if #ids==0 then notice(strings.select); return end
        table.sort(ids)
        for _,id in ipairs(ids) do selection[#selection+1]=id..":"..proxy.sellMap[id].quantity end
        dialog=layout("UI_current_buy")
        local current=dialog
        local function confirm()
            if not enabled() or dialog~=current then return end
            if fragments then closeDialog(); notice(strings.blocked); return end
            pending=true
            local function finished(status)
                pending=false
                if not active() or dialog~=current then return end
                closeDialog()
                if status=="ok" then
                    if not sync() then notice(vi.resync) end
                elseif status=="sale_limit" then notice(vi.limit:format(limit))
                else notice(vi.errors[status] or vi.unknown) end
                refresh()
            end
            host.request("beginSellItems",{table.concat(selection,","),snapshot.revision,snapshot.saleRevision},
                "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z",finished,function() finished("offline") end)
        end
        dialog:getUIByName("Label_title"):setText(strings.title)
        dialog:getUIByName("Label_content1"):setText(string.format(fragments and strings.preview or vi.confirm,
            proxy.currentSelectedNum,proxy.currentPrice))
        dialog:getUIByName("Label_content2"):setText(proxy:checkHasHighQuality() and vi.warning or
            (fragments and strings.blocked or ""))
        dialog:getUIByName("Panel_check_0"):setVisible(false)
        dialog:getUIByName("Button_cancel"):setTitleText(lang("cancel"))
        dialog:getUIByName("Button_confirm"):setTitleText(lang("ui_1955"))
        local actions=setmetatable({close=closeDialog,_sureBtnHandler=confirm},{__index=module("SpendGoldPanel")})
        bindDialog(current,actions:_createEvents())
        dialog:addTouchBeginSoundMap(actions:createTabSound())
        center(panel.root,dialog.root,10)
    end
    local fragmentIcon
    if fragments then
        local factory={}
        local renderEnv={priceIconFactory=factory,resPathConst={Frame="gameImage/frame/"},util=g.util,
            priceTypeConst=module("PriceTypeConst")}
        local price=controllers(nil,{g=renderEnv,CCSize=CCSizeMake,CCPoint=ccp})("PriceIcon")
        local thumbnail={regInfo=function(self,kind,amount,style)
            price.regInfo(self,kind,amount,style,false,false)
        end}
        local rewardIcon=require("scripts/reward_icon")
        fragmentIcon=function(id)
            return rewardIcon(factory,thumbnail,{type=4,templateId=id,amount=1},renderEnv.priceTypeConst.TYPE_5)
        end
    end
    local function fit(label,right)
        local available=right-label:getPositionX()
        local width=label:getVirtualRenderer():getContentSize().width*label:getScaleX()
        if available>0 and width>available then label:setScale(label:getScaleX()*available/width) end
    end
    local list=field("ListView_fragment")
    list:setItemsMargin(2)
    local line
    for i,entry in ipairs(rows) do
        local col=(i-1)%2
        if col==0 then
            line=Layout:create()
            line:setSize(CCSizeMake(928,114))
            list:pushBackCustomItem(line)
        end
        local view=layout("UI_Bag_SellCell")
        local function get(key) return view:getUIByName(key) end
        local cell=setmetatable({proxy=proxy,_data=entry,img_choose=get("Image_choose"),
            lb_numEnough=get("Label_numEnough")},{__index=module("BagFragmentSellCell")})
        cell:_initSelectedStatus()
        if fragments then entry.tempItemType=env.itemConsts.ITEM_TYPE_HEROFRAGMENT end
        cell:composeStatus()
        get("Label_numEnough"):setText(fragments and entry.quantity.."/"..entry.frag_count or entry.quantity)
        get("Label_name"):setText(entry.dbItem.name)
        get("Label_name"):setColor(ccc3(module("QualityColourConst").getColourByQualityId(entry.dbItem.quality)))
        get("Image_resource"):loadTexture(currencyIcon())
        get("Label_priceNum"):setText(entry.dbItem.refinery_reward and tostring(cell:getOnePrice()) or "—")
        if fragments then
            -- The Vietnamese quantity and unit-price captions can extend
            -- past the original 66 px labels into the value or currency.
            local currency,check=get("Image_resource"),get("Image_chooseBg")
            local right=check:getPositionX()-check:getSize().width*check:getAnchorPoint().x-6
            fit(get("Label_name"),view.root:getSize().width-10)
            fit(get("Label_num"),get("Label_numEnough"):getPositionX()-4)
            fit(get("Label_numEnough"),right)
            fit(get("Label_price"),currency:getPositionX()-currency:getSize().width*currency:getAnchorPoint().x-4)
            fit(get("Label_priceNum"),right)
            local anchor=get("Image_icon")
            anchor:setVisible(false)
            local created,node=pcall(fragmentIcon,entry.id)
            if created then
                node:setPosition(ccp(anchor:getPositionX(),anchor:getPositionY()))
                node:setTouchEnabled(false)
                view.root:addChild(node)
            else
                host.log("Missing fragment icon "..entry.id)
            end
        else icon(get("Image_icon"),entry.dbItem) end
        local toggle=cell:createTabEvent().Panel_36
        view:addEvent({Panel_36=function()
            if not enabled() or dialog then return end
            if not entry.dbItem.refinery_reward then notice(strings.missing); return end
            toggle()
        end})
        view:addTouchBeginSoundMap(cell:createTabSound())
        view.root:setAnchorPoint(ccp(0,0))
        view.root:setPosition(ccp(468*col,0))
        line:addChild(view.root)
        cells[i]=cell
    end
    state:updateLayout()
    local events=state:createTabEvent()
    panel:addEvent(events)
    panel.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then panel.dismiss() end end)
    panel:addTouchBeginSoundMap(state:createTabSound())
    center(bag.root,panel.root,20)
    return panel
end

return sales
