-- Shared ArmExtMainPanel binding for the bag and formation. Only the local
-- server can grant levels. Native tables describe limits and prices, not rolls.
local data=require("scripts/client_data")
local detail={}

function detail.limits()
    local raw=data.row("level_limit","level_limit",1).item_enhance_lv_factor
    local parts=data.fields((raw:gsub(",","|")),"|")
    assert(#parts==3)
    for i,v in ipairs(parts) do
        local n=assert(tonumber(v))
        assert(n==math.floor(n) and math.abs(n)<=2147483647)
        parts[i]=n
    end
    assert(parts[1]>=0 and parts[3]>0)
    return parts
end

function detail.prices(id)
    local prices={}
    for name,raw in pairs(data.row("equip_lv_up","equip_lv_up",id)) do
        local key=name:match("^en_lv_(%d+)$")
        if key and raw~="" then
            local fee=tonumber(data.fields(raw,"|")[1])
            if fee and fee>0 and fee<=2147483647 and fee==math.floor(fee) then prices[key]=fee end
        end
    end
    assert(next(prices))
    return prices
end

local function gift(record,level,field)
    local nextId,nextLevel
    for _,pair in ipairs(data.fields(record[field or "strength_gift"] or "",",")) do
        local target,id=pair:match("^(%d+)|(%d+)$")
        target=tonumber(target)
        if target and target>level and (not nextLevel or target<nextLevel) then
            nextId,nextLevel=tonumber(id),target
        end
    end
    return nextId,nextLevel
end

local function attributeList(layout)
    local list={}
    function list:regUI(widget,cell,_,margin)
        self.widget,self.cell=widget,cell
        widget:setItemsMargin(margin)
    end
    function list:resetData(rows)
        self.widget:removeAllItems()
        for _,row in ipairs(rows) do
            local cell=layout("UI_armAtt_cell")
            self.cell.updateCell({_data=row,_lb_att_name=cell:getUIByName("Label_att_name"),
                _lb_att_num=cell:getUIByName("Label_att_num"),_lb_add_att=cell:getUIByName("Label_add_att")})
            self.widget:pushBackCustomItem(cell.root)
        end
    end
    return list
end

local messages={
    equipment_level_limit="Trang bị đã đạt giới hạn cấp.",
    equipment_level_unknown="Chưa xác minh cấp trang bị này.",
    reinforcement_price_unknown="Chưa xác minh phí ở cấp này.",
    reinforcement_outcome_unknown="Chưa có quy tắc tăng cấp cho thao tác này.",
    insufficient_copper="Không đủ bạc.",
    reinforcement_unverified="Chưa có bảng phí đã xác minh cho trang bị này.",
    equipment_locked="Chưa mở cường hóa.",
    stale_equipment="Trang bị đã thay đổi.",stale_profile="Hồ sơ đã thay đổi.",
    catalog_changed="Bảng phí đã thay đổi."
}

function detail.bind(host,layout,info,item,record,inventory,profile,opt)
    local tabs=require("scripts/ui/TabButtonList")
    local env={openSwitchConst={NODE_3=3,NODE_22=22},mainData={openSwitchData={isAlreadyOpen=function(_,node)
        if node==22 then return type(inventory.refinementUnlock)=="number" and profile.level>=inventory.refinementUnlock end
        return node==3 and type(inventory.equipmentLevel)=="number" and profile.level>=inventory.equipmentLevel
    end}},baseJsonUI={new=function(_,name)
        local panel=layout(name)
        function panel:getSize() return self.root:getSize() end
        function panel:setSize(size) self.root:setSize(size) end
        return panel
    end},guideManager={getCurStepName=function() return nil end}}
    local modules=require("scripts/controller")({
        ["ui.BaseUI"]={ctor=function(icon)
            icon.root=Layout:create()
            function icon:addChild(child) self.root:addChild(child) end
            function icon:setSize(size) self.root:setSize(size) end
        end},
        ["ui.TabButtonList"]={new=function()
            return setmetatable({_playTouchBeginSound=function() host.playEffect(5) end},{__index=tabs})
        end},
        ["ui.ListViewWithBaseCellAdapter"]={new=function() return attributeList(layout) end}
    },{g=setmetatable(env,{__index=g}),CCSize=CCSizeMake,CCPoint=ccp})
    local base,const=modules("ArmExtMainPanel"),modules("ArmConst")
    local state={panel=info,arm_type=tonumber(item.equipType) or tonumber(record.type),closeHandler=opt.dismiss,
        arm={dbItem={en_id=tonumber(record.en_id),if_progress=tonumber(record.if_progress)}},
        disChangeArmHandler=opt.takeOff or opt.unavailable,changeArmHanlder=opt.change or opt.unavailable}
    local actions=base.createEventTable(state)
    for key in pairs(actions) do
        if key~="Button_back" and key~="Button_discharge" and key~="Button_change" then actions[key]=opt.unavailable end
    end
    info:addEvent(actions)
    info:addTouchBeginSoundMap(base.createTabSound())
    info:getUIByName("Label_name"):setText(record.name or ("#"..item.templateId))
    info:getUIByName("Label_owner"):setText(opt.owner and string.format(lang("arm_equiped_hero"),opt.owner) or "")
    info:getUIByName("Label_gradeNum"):setText(record.item_class or "")
    local colours=modules("QualityColourConst")
    local quality=tonumber(record.quality)
    local qualityName=quality and colours.getQualityNameById(quality)
    local qualityLabel=info:getUIByName("Label_pinzhi")
    qualityLabel:setVisible(qualityName~=nil)
    if qualityName then
        qualityLabel:setText(string.format(lang("arm_19"),qualityName))
        qualityLabel:setColor(ccc3(colours.getColourByQualityId(quality)))
        info:getUIByName("Label_name"):setColor(ccc3(colours.getColourByQualityId(quality)))
    end
    info:getUIByName("Button_discharge"):setVisible(opt.takeOff~=nil)
    info:getUIByName("Button_change"):setVisible(opt.change~=nil)
    info.root:setTouchEnabled(true)
    if not const.isArm(state.arm_type) then
        local unsupported={}
        for i=1,5 do unsupported["Button_label"..i]=opt.unavailable end
        info:addEvent(unsupported)
        return
    end
    local valid,rows,affix=pcall(require("scripts/hero_attributes").armRows,modules,item,record)
    if not valid then rows={} end
    env.databaseManager={affixReader=affix,herogiftReader={getRowById=function(_,id)
        return data.row("herogift","herogift",id)
    end}}
    local page,generation,selected=nil,0,const.OP_INFO
    local function display(panel,mode)
        if page then page.root:removeFromParentAndCleanup(true) end
        page,selected=panel,mode
        info:getUIByName("Panel_layer"):addChild(panel.root)
    end
    local function restore()
        state.tabButtons:setDefaultSelect(selected==const.OP_INFO and state._btn_info
            or selected==const.OP_PROGRESS and state._btn_advance or state._btn_strength)
    end
    local function showInfo()
        local adapter=setmetatable({},{__index=modules("ArmInfoUIAdapter")})
        adapter:initLayout()
        local function cell(key)
            local c=setmetatable({root=Layout:create(),_noteHeight=0},{__index=modules(key)})
            function c:addChild(child) self.root:addChild(type(child)=="table" and child.root or child) end
            function c:setSize(size) self.root:setSize(size) end
            c:init()
            adapter._list_view:pushBackCustomItem(c.root)
            return c
        end
        if valid then
            local baseCell=cell("ArmDetailCell")
            baseCell:setButtonStatus(true)
            local level=tostring(item.level)
            local ok,f=pcall(detail.limits)
            if ok then level=level.."/"..math.min(math.floor(f[1]/10000*profile.level+f[2]),f[3]) end
            baseCell:setData(rows,nil,lang("strength_level")..":",level)
        end
        if base.checkCanAdvance(state) and type(item.refinementLevel)=="number" then
            local refine=require("scripts/equipment_refinement")
            local ok,values=pcall(refine.rows,record,item.refinementLevel)
            local known,limit=pcall(refine.cap,quality,profile.level)
            if ok and known then
                env.databaseManager.affixReader=require("scripts/hero_attributes").reader(modules)
                local progress=cell("ArmDetailCell")
                progress:setButtonStatus(true)
                progress:setData(values,lang("advance")..lang("hero_shuxing"),lang("advance_level")..":",
                    item.refinementLevel.."/"..limit)
            end
        end
        cell("ArmDetailInfoCell"):setData(record.des or "")
        display(adapter.panel,const.OP_INFO)
    end
    local function problem(code)
        restore()
        opt.message(messages[code] or "Chưa xác nhận được dữ liệu cường hóa.")
    end
    local function showStrength(quote,token)
        local factor=detail.limits()
        local limit=math.min(math.floor(factor[1]/10000*profile.level+factor[2]),factor[3])
        if quote then
            assert(quote.equipmentId==item.id and quote.templateId==item.templateId and
                quote.revision==inventory.revision and quote.equipmentRevision==item.revision and
                quote.level==item.level and type(quote.configRevision)=="string" and quote.limit==limit)
        end
        local reader=modules("EquipLvUpReader")
        local curve=assert(tonumber(record.en_id))
        local fees=detail.prices(curve)
        function reader:getRowById(id)
            assert(id==curve)
            local values={}
            for key,price in pairs(fees) do values["en_lv_"..key]={price} end
            return values
        end
        local price=fees[tostring(item.level)]
        if quote then
            if price then assert(quote.currentCost==reader:getCopper(curve,item.level))
            else assert(type(quote.currentCost)~="number" and #quote.offers==0) end
        end
        local function active() return opt.active() and generation==token end
        local pending=false
        local function submit(mode)
            if not active() or pending then return end
            if not quote then problem("reinforcement_unverified"); return end
            if type(quote.reason)=="string" then problem(quote.reason); return end
            local offer
            for _,candidate in ipairs(quote.offers) do if candidate.mode==mode then offer=candidate end end
            if not offer then problem("reinforcement_outcome_unknown"); return end
            if not offer.affordable then problem("insufficient_copper"); return end
            local ok,targetPrice=pcall(function()
                assert(offer.targetLevel>item.level and offer.targetLevel<=quote.limit)
                return mode=="single" and price or reader:getTotalCopper(curve,item.level,offer.targetLevel)
            end)
            if not ok or targetPrice~=offer.copper then problem("catalog_changed"); return end
            pending=true
            local function finish(status)
                pending=false
                if not active() then return end
                if status~="ok" then problem(status) end
                if status=="ok" or status=="stale_profile" or status=="stale_equipment" or status=="catalog_changed" then
                    opt.dismiss()
                    opt.refresh()
                end
            end
            host.request("beginReinforce",{item.id,item.revision,mode,inventory.revision,quote.configRevision},
                "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)Z",
                finish,function() finish("unknown") end)
        end
        local proxy={getReinforceCost=function() return price or "—" end,
            sendReinforceRequest=function() submit("single") end,
            sendMultiTimesReinforceRequest=function() submit("multi") end}
        local adapter=setmetatable({_proxy=proxy,_multimes_times=5,_arm={reinforce_level=item.level,attrMap=rows,
            getReinforceMax=function() return limit end,getNextStrengthGift=function() return gift(record,item.level) end}},
            {__index=modules("ArmStrengthUIAdapter")})
        adapter:initLayout()
        adapter:addArm()
        display(adapter.panel,const.OP_STRENGTH)
    end
    function state:showSubPanel(mode)
        if not opt.active() then return end
        if mode~=const.OP_STRENGTH and mode~=const.OP_INFO and mode~=const.OP_PROGRESS then
            restore(); opt.unavailable(); return
        end
        generation=generation+1
        local token=generation
        if mode==const.OP_INFO then
            if not pcall(showInfo) then problem("unknown") end
            return
        end
        if mode==const.OP_PROGRESS then
            if not base.checkCanAdvance(self) then restore(); opt.message("Trang bị này chưa hỗ trợ tinh luyện."); return end
            if not base.checkOpenAdvance(self) then
                restore()
                opt.message(type(inventory.refinementUnlock)=="number" and
                    ("Tinh luyện mở ở cấp "..inventory.refinementUnlock..".") or "Chưa xác minh điều kiện mở tinh luyện.")
                return
            end
            require("scripts/equipment_refinement").open(host,modules,env,item,record,inventory,profile,opt,
                function() return opt.active() and generation==token end,
                function(panel) display(panel,mode) end,restore,gift)
            return
        end
        if not base.checkOpenStrength(self) then problem("equipment_locked"); return end
        if not base.checkCanStrength(self) then problem("reinforcement_unverified"); return end
        if type(item.level)~="number" then problem("equipment_level_unknown"); return end
        local function finish(status)
            if not opt.active() or generation~=token then return end
            if status=="reinforcement_unverified" or status=="route_unavailable" then
                if pcall(showStrength,nil,token) then
                    opt.message("Chỉ xem phí từ client. Máy chủ chưa có bảng phí đã xác minh.")
                else problem("reinforcement_unverified") end
                return
            end
            if status~="ok" then problem(status); return end
            local ok=pcall(function()
                local raw=host.bridge("reinforcementQuote",{},"()Ljava/lang/String;")
                showStrength((cjson or require("cjson")).decode(raw),token)
            end)
            if not ok then problem("catalog_changed") end
        end
        host.request("beginReinforcementRead",{item.id},"(Ljava/lang/String;)Z",finish,function() finish("unknown") end)
    end
    -- Tab callbacks also notify the baseline guide and HUD. This isolated panel
    -- has no guide session and refreshes its wallet only from the profile API.
    function state:nextGuide() end
    function state:changeResouceUI() end
    base.initButtons(state,1)
    if tonumber(record.if_progress)==0 then state.tabButtons:setBtnVisible({[const.OP_PROGRESS]=true}) end
    state:showSubPanel(const.OP_INFO)
end

return detail
