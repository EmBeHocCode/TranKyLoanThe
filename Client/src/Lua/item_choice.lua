-- BagItemChoosePanel stores a one-based selection. Let BagItemPanel convert
-- that index for the request, exactly once, after matching the ordered tuples.
local data=require("scripts/client_data")
local controllers=require("scripts/controller")
local rewardIcon=require("scripts/reward_icon")

local function choices(record)
    local rows={}
    for _,value in ipairs(data.fields(record.choose,",")) do
        local parts=data.fields(value,"|")
        assert(#parts==3)
        local row={}
        for i,part in ipairs(parts) do
            assert(part:match("^%d+$"))
            row[i]=tonumber(part)
            assert(row[i]<=2147483647)
        end
        assert(row[1]>0 and row[3]>0)
        rows[#rows+1]=row
    end
    assert(#rows>0)
    return rows
end

-- PriceIconFactory routes type 26 to FashionIcon, not to the currency icon.
-- Reuse the panel's own duplicate predicate, badge, icon geometry and selection.
local function fashionBindings(env,mod,profile,revision)
    local models=require("scripts/hero_models")
    local look=assert(profile and profile.defaultAppearance and
        models.defaultFashion(data.row("hero","hero",profile.utid),profile.utid,profile))
    local rights=models.wardrobe(profile,look)
    local user=env.mainData.userdata
    user.sex=look.sex
    user.dress_info=rights and rights.levels or {}
    env.itemIconSizeTypeConst=mod("ItemIconSizeTypeConst")
    env.resPathConst.Icon,env.resPathConst.PublicWordSource="gameImage/icon/","jsonUI/publicSource/word/"
    local frames=mod("BaseItemIcon").ColorMap
    function env.util:getColorBgPathByQuality(quality) return assert(frames[quality]) end
    env.util.addLabelStrokeHex=g.util.addLabelStrokeHex or function(label)
        g.util.addLabelStroke(label,ccc3(0,0,0))
    end
    local function present(file)
        assert(CCFileUtils:sharedFileUtils():fullPathForFilename(file)~=file,file)
    end
    present(env.resPathConst.PublicWordSource.."public_word_yiyongyou.png")
    local cache={}
    local reader={}
    env.databaseManager={fashionReader=reader}
    function reader:getRowById(id)
        if cache[id] then return cache[id] end
        local row=data.row("fashion","fashion",id)
        local icons=data.fields(row.icon or "",",")
        local quality=assert(tonumber(row.quality))
        assert(tonumber(row.id)==id and row.name and row.name~="" and env.qualityColourConst.colourTable[quality])
        assert(#icons==2 and icons[look.sex]:match("^fashion/[%w_-]+$"))
        present(env.resPathConst.Icon..icons[look.sex]..".png")
        present(env.util:getColorBgPathByQuality(quality))
        cache[id]={name=row.name,quality=quality,icon=icons}
        return cache[id]
    end
    local base=mod("FashionIcon")
    function env.priceIconFactory:createIconByTable(prize,style)
        assert(prize[1]==env.priceTypeConst.FASHION and style==env.priceTypeConst.TYPE_5)
        local node=Layout:create()
        local badge=setmetatable({addChild=function(_,child) node:addChild(child) end,
            setSize=function(_,size) node:setSize(size) end},{__index=base})
        badge:initlayout()
        badge:setData(prize[2],env.itemIconSizeTypeConst.ITEM_ICON_TYPE_100)
        return node
    end
    return rights and tostring(profile.revision)==revision
end

local function bind(dialog,entry,max,layout,host,submit,notify,blocked,profile,revision)
    local tuples=choices(entry.dbItem)
    local inputLimit=tonumber(data.row("current_config","current_config",1).bag_inputLimit)
    local selectMax=tonumber(entry.dbItem.select_max_num)
    assert(not entry.dbItem.select_max_num or entry.dbItem.select_max_num=="" or selectMax)
    assert(inputLimit and inputLimit>0 and inputLimit%1==0)
    assert(not selectMax or (selectMax>0 and selectMax%1==0))
    local localMax=math.min(tonumber(entry.quantity),inputLimit,selectMax or inputLimit)
    local allowed=not blocked and max==localMax and type(entry.choices)=="table" and #entry.choices==#tuples
    for i,t in ipairs(tuples) do
        local p=allowed and entry.choices[i]
        if not p or p.type~=t[1] or p.templateId~=t[2] or p.amount~=t[3] then allowed=false end
    end
    local proxy={itemChoose={}}
    local state,bag
    local factory={}
    local env=setmetatable({
        mainData={userdata={currentConfig={bag_inputLimit=inputLimit}},heroSkinData={skinMap={}}},
        noteConst={NOTE_HEROSKIN_BAG_SELECT="selection",BAG_CHOOSECELLCALL="confirm"},
        priceIconFactory=factory,resPathConst={Frame="gameImage/frame/",PublicSource="jsonUI/publicSource/"},
        soundConst=setmetatable({SOUND_SELECTED=65,SOUND_BAG_OPEN_GRID_BTN=64},{__index=g.soundConst}),
        util=setmetatable({dealNumToWanStr=tostring},{__index=g.util}),
        alertSuspend={showAlert=function() notify("Túi","Hãy chọn một phần thưởng.") end}
    },{__index=g})
    local function signal(event,value)
        if event=="selection" then state:resetMaxNum({data=value})
        elseif event=="confirm" and allowed then
            bag.onChooseItemCellCallBack({proxy={useGoods=function(_,id,n,args)
                if id==entry.templateId then submit(n,args[1]) end
            end}},{data=value})
        end
    end
    local mod=controllers({["ui.BaseListViewCell"]={setData=function(self,row,index)
        self.data,self.index=row,index
    end}},{g=env,CCSize=CCSizeMake,CCPoint=ccp,sendNotification=signal,AudioEngine={playEffectByID=host.playEffect}})
    env.priceTypeConst=mod("PriceTypeConst")
    local colours=mod("QualityColourConst")
    env.qualityColourConst=colours
    bag=mod("BagItemPanel")
    local panel,cell,price=mod("BagItemChoosePanel"),mod("BagChooseCell"),mod("PriceIcon")
    local fashion=false
    for _,tuple in ipairs(tuples) do
        if tuple[1]==env.priceTypeConst.FASHION then fashion=true end
    end
    if fashion then
        local ok,matched=pcall(fashionBindings,env,mod,profile,revision)
        if not ok or not matched then allowed=false end
        for _,t in ipairs(tuples) do
            if t[1]~=env.priceTypeConst.FASHION or t[3]~=1 then allowed=false end
        end
        -- This is a settlement restriction, independent of the catalog's input limit.
        localMax=1
    end
    local list=dialog:getUIByName("ListView_show")
    -- Defer close until HTTP confirms the debit. A rejected claim stays open.
    state=setmetatable({_data=tuples,_id=entry.templateId,proxy=proxy,listview=list,_max_num=localMax,
        close=function() end},{__index=panel})
    list:setItemsMargin(30)
    for i,t in ipairs(tuples) do
        local view=layout("UI_Bag_ItemChooseCell")
        local icon=view:getUIByName("Image_icon")
        icon:setVisible(false)
        local label=view:getUIByName("Label_item")
        local button=view:getUIByName("Image_chooseBg")
        local model=setmetatable({proxy=proxy,_isSelect=false,img_sign=view:getUIByName("Image_choose"),
            addItemIcon=function()
                local reward={type=t[1],templateId=t[2],amount=t[3]}
                local node,name,quality=rewardIcon(factory,price,reward,env.priceTypeConst.TYPE_5)
                assert(name and name~="")
                node:setPosition(ccp(icon:getPositionX(),icon:getPositionY()))
                view.root:addChild(node)
                label:setText(name)
                label:setColor(ccc3(colours.getColourByQualityId(quality)))
                g.util.addLabelStroke(label,ccc3(0,0,0))
            end},{__index=cell})
        if t[1]==env.priceTypeConst.FASHION then
            model.img_icon,model.lb_name=icon,label
            function model:addChild(node) view.root:addChild(node) end
            model.addItemIcon=cell.addItemIcon
        end
        local ok=pcall(model.setData,model,t,i)
        if not ok then
            allowed=false
            label:setText("Chưa hỗ trợ")
        end
        button:setTouchEnabled(ok)
        button:addTouchEventListener(function(sender,event)
            if ok then model:selected(sender,event) end
        end)
        list:pushBackCustomItem(view.root)
    end
    state:setListViewPos(tuples)
    if fashion and allowed then
        function state:chooseItem()
            local index=self.proxy.itemChoose.index
            if index and self:checkHeroTitle(index) then
                return notify("Túi","Đã sở hữu bộ này. Chưa xác minh mức quy đổi, hãy chọn bộ khác.")
            end
            if self._pageNavigator:getCurrentPage()~=1 then
                return notify("Túi","Mỗi lần chỉ nhận được một bộ Thời Trang.")
            end
            return panel.chooseItem(self)
        end
    end
    if not allowed then
        state.chooseItem=function() notify("Túi","Chưa xác minh danh sách hoặc điều kiện nhận thưởng.") end
        dialog:getUIByName("Button_confirm"):setBright(false)
        notify("Túi","Chỉ xem được lựa chọn. Chưa thể xác nhận phần thưởng.")
    end
    return state,localMax
end

return {bind=bind,tuples=choices}
