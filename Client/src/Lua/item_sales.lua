local controllers=require("scripts/controller")
local sales={}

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
    local function notice(text) notify("Bán vật phẩm",text) end
    local limit=snapshot.saleLimit
    if type(limit)~="number" or limit<1 or type(snapshot.saleRevision)~="string" or
        #snapshot.saleRevision~=64 or type(snapshot.revision)~="string" then
        notice("Chưa có bảng giá bán đã xác minh.")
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
            if total>9007199254740991 then notice("Giá trị vượt giới hạn hiển thị."); return end
            local row=setmetatable({id=item.templateId,refinery_reward={{1,0,rule.unitPrice}}},{__index=item.dbItem})
            table.insert(rows,{id=item.templateId,num=n,quantity=item.quantity,dbItem=row,
                text=item.text,tempItemType=item.tempItemType})
        end
    end
    if #rows==0 then notice("Không có chồng vật phẩm thường đủ điều kiện bán."); return end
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
    local function copper() return "gameImage/priceIcon/coppericon.png" end
    local env={soundConst=setmetatable({SOUND_SELECTED=65},{__index=g.soundConst}),
        priceIconFactory={getPriceIconPath=copper},noteConst={BAG_SELLCELL_SELECTED=1},
        databaseManager={currentConfigReader={getSellItemLimit=function() return limit end}},
        alertSuspend={showAlert=function() notice("Có thể chọn tối đa "..limit.." chồng.") end},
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
        dialog:addEvent(filter:createTabEvent())
        dialog:addTouchBeginSoundMap(filter:createTabSound())
        center(panel.root,dialog.root,10)
    end
    function state:itemSell()
        if not enabled() or dialog then return end
        local ids,selection={},{}
        for id in pairs(proxy.sellMap) do ids[#ids+1]=id end
        if #ids==0 then notice("Chọn vật phẩm cần bán."); return end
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
                    if not sync() then notice("Đã bán. Cần tải lại số dư.") end
                else notice("Chưa xác nhận giao dịch. Đang tải lại túi.") end
                refresh()
            end
            host.request("beginSellItems",{table.concat(selection,","),snapshot.revision,snapshot.saleRevision},
                "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z",finished,function() finished("offline") end)
        end
        dialog:getUIByName("Label_title"):setText("Bán vật phẩm")
        dialog:getUIByName("Label_content1"):setText(string.format("Bán %.0f vật phẩm để nhận %.0f bạc?",
            proxy.currentSelectedNum,proxy.currentPrice))
        dialog:getUIByName("Label_content2"):setText(proxy:checkHasHighQuality() and "Có vật phẩm trên phẩm tím." or "")
        dialog:getUIByName("Panel_check_0"):setVisible(false)
        dialog:getUIByName("Button_cancel"):setTitleText("Hủy")
        dialog:getUIByName("Button_confirm"):setTitleText("Xác nhận")
        local actions=setmetatable({close=closeDialog,_sureBtnHandler=confirm},{__index=module("SpendGoldPanel")})
        dialog:addEvent(actions:_createEvents())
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
    panel.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then close() end end)
    panel:addTouchBeginSoundMap(state:createTabSound())
    center(bag.root,panel.root,20)
    return panel
end

return sales
