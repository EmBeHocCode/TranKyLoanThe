local data=require("scripts/client_data")
local attributes=require("scripts/hero_attributes")
local refine={}

local function integer(raw,min)
    local n=assert(tonumber(raw))
    assert(n>=min and n<=2147483647 and n==math.floor(n))
    return n
end

local function limits()
    local row=data.row("level_limit","level_limit",1)
    local factor=data.fields((row.item_progress_lv_factor:gsub(",","|")),"|")
    assert(#factor==3)
    for i,v in ipairs(factor) do factor[i]=integer(v,i==2 and -2147483647 or 0) end
    assert(factor[3]>0)
    local red={}
    for _,pair in ipairs(data.fields(row.red_arm_progress_lv or "",",")) do
        if pair~="" then
            local player,limit=pair:match("^(%d+)|(%d+)$")
            red[#red+1]={integer(player,0),integer(limit,0)}
        end
    end
    return factor,next(red) and red or nil
end

function refine.cap(quality,level)
    local f,red=limits()
    if quality<6 then return math.min(math.floor(f[1]/10000*level+f[2]),f[3]) end
    assert(red)
    for i=#red,1,-1 do if level>red[i][1] then return red[i][2] end end
    return 0
end

local function materials()
    local ids=data.ids("item_normal","item_normal",'type = "10"')
    assert(#ids==4)
    local prices,records={},{}
    for _,id in ipairs(ids) do
        local row=data.row("item_normal","item_normal",id)
        assert(not records[id])
        records[id]=row
        prices[tostring(id)]=integer(row.progress_exp,1)
    end
    return prices,ids,records
end

-- The direct commands return consume from the server. Do not extrapolate costs
-- from item order or enable manual settlement merely because the UI previews EXP.
function refine.catalog()
    local factor,red=limits()
    local result={factor=factor,redLimits=red,itemExp=materials(),arms={},curves={}}
    local single=data.row("current_config","current_config",1).open_refine_one
    if tonumber(single) then result.singleLevel=integer(single,0) end
    local ok,vip=pcall(function()
        for _,id in ipairs(data.ids("vip","vip")) do
            local row=data.row("vip","vip",id)
            if tonumber(row.open_refine_five)==1 then return integer(row.vip_level,0) end
        end
    end)
    if ok then result.multiVip=vip end
    return result
end

function refine.add(rules,tid,record)
    local arm=attributes.refinement(record)
    assert(arm.quality<6 or rules.redLimits)
    local key=tostring(arm.curveId)
    if not rules.curves[key] then
        local row=data.row("level_up_exp","level_up_exp",arm.curveId)
        local values,last={},-1
        for name,v in pairs(row) do
            local index=tonumber(name:match("^exp_(%d+)$"))
            if index and v~="" and v~="0" then
                assert(index<100000)
                values[index+1]=integer(v,1)
                last=math.max(last,index)
            end
        end
        assert(last>=0)
        for i=1,last+1 do assert(values[i]) end
        rules.curves[key]=values
    end
    rules.arms[tostring(tid)]=arm
end

local errors={
    refinement_unverified="Chưa có cấu hình tinh luyện đã xác minh.",
    refinement_limit="Đã đạt giới hạn tinh luyện.",
    refinement_cost_unknown="Chưa xác minh định mức tiêu hao cho thao tác này.",
    refinement_overflow="Vật phẩm vượt giới hạn EXP. Chưa tiêu hao.",
    refinement_vip_unverified="Chưa xác minh quyền VIP cho tinh luyện nhiều lần.",
    refinement_single_locked="Chưa đạt cấp mở tinh luyện một lần.",
    insufficient_materials="Không đủ nguyên liệu tinh luyện.",
    stale_equipment="Trang bị đã thay đổi.",stale_profile="Hồ sơ đã thay đổi.",
    catalog_changed="Dữ liệu tinh luyện chưa đồng bộ."
}

local function materialIcon(modules,row,id,quantity)
    local path=assert(row.small_pic:match("^item/[%w_.-]+$"))
    path="gameImage/icon/"..path..".png"
    assert(CCFileUtils:sharedFileUtils():fullPathForFilename(path)~=path)
    local quality=integer(row.quality,1)
    assert(modules("BaseItemIcon").ColorMap[quality])
    local icon=setmetatable({},{__index=modules("MaterialIcon")})
    icon:ctor()
    icon:setItemInfo({dbItem={quality=quality},small_pic=path,templateId=id,num=tonumber(quantity) or 0},
        modules("ItemIconSizeTypeConst").ITEM_ICON_TYPE_77)
    icon:setLabel(quantity or "—")
    icon.lblIconNum:setColor(quantity=="0" and ccc3(254,26,14) or ccc3(255,255,255))
    local size=icon.root:getSize()
    icon.root:setPosition(ccp(-size.width*0.5,-size.height*0.5))
    icon.root:setTag(id)
    icon.root:setTouchEnabled(true)
    return icon.root,icon
end

function refine.rows(record,level)
    local attrs={}
    for _,pair in ipairs(data.fields(record.progress_add,",")) do
        local key,value=pair:match("^(%d+)|(.+)$")
        local n=assert(tonumber(value))
        attrs[#attrs+1]={integer(key,1),n*level,n*(level+1)}
    end
    return attrs
end

function refine.open(host,modules,env,item,record,inventory,profile,opt,active,display,restore,gift)
    local function warn(code)
        restore()
        opt.message(errors[code] or "Chưa xác nhận được dữ liệu tinh luyện.")
    end
    local function mount(quote)
        local level=integer(item.refinementLevel,0)
        local limit=refine.cap(integer(record.quality,1),profile.level)
        local curve=integer(record.progress_exp_id,1)
        local reader=setmetatable({getRowById=function(_,id) return data.row("level_up_exp","level_up_exp",id) end},
            {__index=require("scripts/game/dbReader/LevelUpExpReader")})
        local total=assert(tonumber(item.refinementTotalExp))
        assert(total>=0 and total<9007199254740992)
        local offset=total-reader:getTotalExpByIdAndLevel(curve,level)
        local required=reader:getNextLevelNeedExpById(curve,level)
        assert(offset>=0 and (offset<required or (offset==0 and level>=limit)))
        local prices,ids,records=materials()
        local quantities={}
        if quote then
            assert(quote.equipmentId==item.id and quote.equipmentRevision==item.revision
                and quote.templateId==item.templateId and quote.revision==inventory.revision
                and type(quote.configRevision)=="string" and quote.limit==limit and quote.level==level
                and quote.currentExp==offset and (tonumber(quote.levelExp) or 0)==required and #quote.materials==4)
            for _,v in ipairs(quote.materials) do
                assert(prices[tostring(v.templateId)]==v.unitExp and not quantities[v.templateId])
                assert(type(v.quantity)=="string" and v.quantity:match("^%d+$"))
                quantities[v.templateId]=v.quantity
            end
        end
        env.databaseManager.affixReader=attributes.reader(modules)
        local arm={progress_level=level,progress_attrMap=refine.rows(record,level),getProgressMax=function() return limit end,
            getProgressAttrMapTemp=function(_,lv) return refine.rows(record,lv) end,
            getProgressExp=function() return level,offset,required end,
            getNextAdvancedGift=function() return gift(record,level,"advanced_gift") end}
        local pending=false
        local held
        local function submit(steps,id,count)
            if not active() or pending or held then return end
            if level>=limit then warn("refinement_limit"); return end
            if not quote then warn("refinement_unverified"); return end
            if steps==0 then
                if not quote.manual then warn("refinement_cost_unknown"); return end
                if count<1 or count>tonumber(quantities[id]) then warn("insufficient_materials"); return end
            else
                if steps==1 and tonumber(quote.singleLevel) and profile.level<quote.singleLevel then
                    warn("refinement_single_locked"); return
                end
                if steps==10 and tonumber(quote.multiVip) and quote.multiVip>0 then
                    warn("refinement_vip_unverified"); return
                end
                local offer
                for _,o in ipairs(quote.offers) do if o.steps==steps then offer=o end end
                if not offer then warn("refinement_cost_unknown"); return end
                if not offer.affordable then warn("insufficient_materials"); return end
                local exp=0
                for key,n in pairs(offer.materials) do
                    if not prices[key] or n<1 then warn("catalog_changed"); return end
                    exp=exp+prices[key]*n
                end
                if level+steps>limit or total+exp~=reader:getTotalExpByIdAndLevel(curve,level+steps) then
                    warn("catalog_changed"); return
                end
            end
            pending=true
            local function finish(status)
                pending=false
                if not active() then return end
                if status~="ok" then warn(status) end
                if status=="ok" or status=="stale_profile" or status=="stale_equipment" or status=="catalog_changed" then
                    opt.dismiss()
                    opt.refresh()
                end
            end
            host.request("beginRefine",{item.id,item.revision,steps,id,count,inventory.revision,quote.configRevision},
                "(Ljava/lang/String;Ljava/lang/String;IIILjava/lang/String;Ljava/lang/String;)Z",
                finish,function() finish("unknown") end)
        end
        local proxy={sendArmUpgradeLevelRequest=function(_,_,steps) submit(steps,0,0) end,
            sendArmUpgradeRequest=function(_,_,items) local id,n=next(items); submit(0,id,n) end}
        local adapter=setmetatable({_arm=arm,_proxy=proxy,_multimes_times=10,
            _lst_send_success=true,_bag_is_update=true},{__index=modules("ArmAdvanceUIAdapter")})
        local progress=modules("ProgressBarAdapter")
        function progress:new() return setmetatable({},{__index=self}) end
        adapter:initLayout()
        if required>0 then adapter:updateBaseInfoLayer()
        else
            -- The original adapter divides by the next level cost, absent at the last level.
            adapter._cur_level,adapter._limit_level=level,limit
            adapter._lb_level:setText(level.."/"..limit)
            adapter._lb_next_level:setText(lang("arm_limit_level"))
            adapter._lb_exp:setText(lang("arm_limit_level"))
            adapter._progress_bar:setPercent(100)
            adapter._img_gift:setVisible(false)
        end
        adapter:setAttr()
        for index,id in ipairs(ids) do
            local icon,material=materialIcon(modules,records[id],id,quantities[id])
            adapter.panel:getUIByName("Image_cost"..index):addChild(icon,1)
            adapter.panel:getUIByName("Label_add"..index):setText("+"..prices[tostring(id)])
            local function preview(n)
                local lv,exp,need=level,offset+n*prices[tostring(id)],required
                while lv<limit and need>0 and exp>=need do
                    lv,exp=lv+1,exp-need
                    need=reader:getNextLevelNeedExpById(curve,lv)
                end
                if exp>0 and (lv>=limit or need<=0) then return false end
                adapter._used_num=n
                material:setLabel(tostring(tonumber(quantities[id])-n))
                adapter._cur_level,adapter._cur_exp,adapter._max_exp=lv,exp,need
                if need>0 then adapter:updateExp()
                else
                    adapter._lb_level:setText(lv.."/"..limit)
                    adapter._lb_exp:setText(lang("arm_limit_level"))
                    adapter._progress_bar:setPercent(100)
                end
                adapter:updateAttr()
                return true
            end
            icon:addTouchEventListener(function(_,event)
                if not active() or pending then return end
                if event==TOUCH_EVENT_BEGAN and not held then
                    if level>=limit then warn("refinement_limit"); return end
                    if not quote or not quote.manual then warn("refinement_cost_unknown"); return end
                    if tonumber(quantities[id])<1 then warn("insufficient_materials"); return end
                    if not preview(1) then warn("refinement_overflow"); return end
                    held=id
                    adapter._cur_material_id,adapter._all_cost_material_ids=id,nil
                    local elapsed=300
                    if tonumber(quantities[id])>1 then
                        local tick=CCCallFunc:create(function()
                            if held~=id or not active() then return end
                            local n=math.max(1,math.floor(elapsed/1000))
                            preview(math.min(tonumber(quantities[id]),adapter._used_num+n))
                            elapsed=elapsed+300
                        end)
                        icon:runAction(CCRepeatForever:create(CCSequence:createWithTwoActions(CCDelayTime:create(0.3),tick)))
                    end
                elseif held==id and (event==TOUCH_EVENT_ENDED or event==TOUCH_EVENT_CANCELED) then
                    icon:stopAllActions()
                    held=nil
                    -- Undo the hold preview even on success. Reload only after the receipt.
                    material:setLabel(quantities[id])
                    adapter:updateBaseInfoLayer()
                    adapter._lb_next_level:setColor(ccc3(0x42,0xcd,0x46))
                    adapter:setAttr()
                    if event==TOUCH_EVENT_ENDED then adapter:endTimeUpdate() end
                end
            end)
        end
        display(adapter.panel)
        if not quote then opt.message("Chỉ xem thông tin tinh luyện. Chưa có cấu hình máy chủ.") end
    end
    local function receive(status)
        if not active() then return end
        local readOnly=status=="refinement_unverified" or status=="route_unavailable"
        if status~="ok" and not readOnly then warn(status); return end
        local ok=pcall(function()
            if readOnly then mount(nil); return end
            local raw=host.bridge("refinementQuote",{},"()Ljava/lang/String;")
            mount((cjson or require("cjson")).decode(raw))
        end)
        if not ok then warn("catalog_changed") end
    end
    host.request("beginRefinementRead",{item.id},"(Ljava/lang/String;)Z",receive,function() receive("unknown") end)
end

return refine
