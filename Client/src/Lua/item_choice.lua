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

local function bind(dialog,entry,max,layout,host,submit,notify,blocked)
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
    end}},{g=env,CCSize=CCSizeMake,sendNotification=signal,AudioEngine={playEffectByID=host.playEffect}})
    env.priceTypeConst=mod("PriceTypeConst")
    local colours=mod("QualityColourConst")
    env.qualityColourConst=colours
    bag=mod("BagItemPanel")
    local panel,cell,price=mod("BagItemChoosePanel"),mod("BagChooseCell"),mod("PriceIcon")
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
    if not allowed then
        state.chooseItem=function() notify("Túi","Chưa xác minh danh sách hoặc điều kiện nhận thưởng.") end
        dialog:getUIByName("Button_confirm"):setBright(false)
        notify("Túi","Chỉ xem được lựa chọn. Chưa thể xác nhận phần thưởng.")
    end
    return state,localMax
end

return {bind=bind,tuples=choices}
