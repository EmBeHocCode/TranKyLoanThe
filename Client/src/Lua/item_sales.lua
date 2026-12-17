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
    function panel.dismiss()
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
    local function copper() return "gameImage/priceIcon/coppericon.png" end
    local env={soundConst=setmetatable({SOUND_SELECTED=65},{__index=g.soundConst}),
        priceIconFactory={getPriceIconPath=copper},noteConst={BAG_SELLCELL_SELECTED=1},
        databaseManager={currentConfigReader={getSellItemLimit=function() return limit end}},
        alertSuspend={showAlert=function() notice(vi.limit:format(limit)) end},
        util={getTblLen=function(_,t) local n=0; for _ in pairs(t) do n=n+1 end; return n end}}
    local state
    local module=controllers(nil,{g=setmetatable(env,{__index=g}),
        sendNotification=function() state:updateLayout() end})
    env.itemConsts=module("ItemConsts")
    env.itemQualityConst=module("ItemQualityConst")
    local tag=module("BagConsts").BUTTONITEM
    local proxy=setmetatable({currentType=1},{__index=module("BagFragmentSellProxy")})
    proxy:clearItemMap()
    proxy:sortItem(rows)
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
                proxy:filterQualityData(rows,qualities)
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
        if #ids==0 then notice(vi.select); return end
        table.sort(ids)
        for _,id in ipairs(ids) do selection[#selection+1]=id..":"..proxy.sellMap[id].quantity end
        dialog=layout("UI_current_buy")
        local current=dialog
        local function confirm()
            if not enabled() or dialog~=current then return end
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
        dialog:getUIByName("Label_title"):setText(vi.title)
        dialog:getUIByName("Label_content1"):setText(string.format(vi.confirm,
            proxy.currentSelectedNum,proxy.currentPrice))
        dialog:getUIByName("Label_content2"):setText(proxy:checkHasHighQuality() and vi.warning or "")
        dialog:getUIByName("Panel_check_0"):setVisible(false)
        dialog:getUIByName("Button_cancel"):setTitleText(lang("cancel"))
        dialog:getUIByName("Button_confirm"):setTitleText(lang("ui_1955"))
        local actions=setmetatable({close=closeDialog,_sureBtnHandler=confirm},{__index=module("SpendGoldPanel")})
        bindDialog(current,actions:_createEvents())
        dialog:addTouchBeginSoundMap(actions:createTabSound())
        center(panel.root,dialog.root,10)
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
        cell:composeStatus()
        get("Label_numEnough"):setText(entry.quantity)
        get("Label_name"):setText(entry.dbItem.name)
        get("Label_name"):setColor(ccc3(module("QualityColourConst").getColourByQualityId(entry.dbItem.quality)))
        get("Image_resource"):loadTexture(copper())
        get("Label_priceNum"):setText(tostring(cell:getOnePrice()))
        icon(get("Image_icon"),entry.dbItem)
        local toggle=cell:createTabEvent().Panel_36
        view:addEvent({Panel_36=function() if enabled() and not dialog then toggle() end end})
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
