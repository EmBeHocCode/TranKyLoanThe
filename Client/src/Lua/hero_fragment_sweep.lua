-- BagSoulFragmentSweepPanel reads only owned soul stacks with a stronghold
-- link. Selection stays local. No reset or sweep without a server quote.
local data=require("scripts/client_data")
local rewardIcon=require("scripts/reward_icon")
local vi=require("scripts/vi_VN").heroSweep

local function width(label)
    return label:getVirtualRenderer():getContentSize().width*label:getScaleX()
end

local function fit(label,right)
    local available=right-label:getPositionX()
    local used=width(label)
    if used>available and available>0 then label:setScale(label:getScaleX()*available/used) end
end

local function hasStage(value)
    if not value or value=="" or value=="0" then return false end
    for _,raw in ipairs(data.fields(value:gsub("|",","),",")) do
        if not raw:match("^%d+$") or tonumber(raw)<1 or tonumber(raw)>2147483647 then return false end
    end
    return true
end

local function rows(snapshot)
    assert(type(snapshot)=="table" and type(snapshot.revision)=="string" and type(snapshot.fragments)=="table")
    local result={}
    for _,stack in ipairs(snapshot.fragments) do
        if stack.kind=="hero" then
            local id=stack.templateId
            local item=data.row("item","item_soul",id)
            if hasStage(item.strongh_link) then
                local target=tonumber(item.composit_hero_id)
                assert(target and target==stack.targetId and tonumber(stack.quantity)>0)
                local required=tonumber(data.row("hero","hero",target).frag_count)
                assert(required and required>0 and (type(stack.required)~="number" or stack.required==required))
                result[#result+1]={id=id,name=assert(item.name),quantity=stack.quantity,required=required}
            end
        end
    end
    return result
end

return function(host,parent,layout,active,notify)
    local popup,pending
    local function message(text) notify(vi.title,text) end
    local function dismiss()
        if pending then pending=nil; return true end
        if not popup then return false end
        popup.root:removeFromParentAndCleanup(true)
        popup=nil
        return true
    end
    local function render(stacks)
        local panel=layout("UI_Bag_fragment_sweep_panel")
        local function current() return popup==panel and active() end
        local function field(key) return panel:getUIByName(key) end
        local factory={}
        local env=setmetatable({priceIconFactory=factory,resPathConst={Frame="gameImage/frame/"},
            soundConst={SOUND_SELECTED=65},alertSuspend={showAlert=function() message(vi.full) end},
            util=setmetatable({dealNumToWanStr=tostring},{__index=g.util})},{__index=g})
        -- The panel declaration imports CopyProxy, which instantiates story
        -- services even before a tap. Only bind local view callbacks here.
        local resolve=require("scripts/controller")({
            ["game.modules.copy.CopyProxy"]={},
            ["game.modules.bag.bagSoul.BagSoulProxy"]={},
            ["game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepProxy"]={},
        },{g=env,CCSize=CCSizeMake,CCPoint=ccp})
        local original=resolve("BagSoulFragmentSweepPanel")
        local cell=resolve("BagSoulFragmentSweepCell")
        local colours,price=resolve("QualityColourConst"),resolve("PriceIcon")
        -- The original cell owns the quantity label. Keep the thumbnail
        -- free of the reward renderer's separate "1" amount.
        local thumbnail={regInfo=function(self,kind,amount,style)
            price.regInfo(self,kind,amount,style,false,false)
        end}
        env.priceTypeConst=resolve("PriceTypeConst")
        local count=field("Label_num")
        field("Label_chooseNum"):setText(vi.chosen)
        count:setText("0")
        local selection={map={},count=0}
        function selection:getSelectItemNum() return self.count end
        function selection:addSelectItem(item)
            if not self.map[item.id] then self.map[item.id]=item; self.count=self.count+1 end
        end
        function selection:removeSelectItem(item)
            if self.map[item.id] then self.map[item.id]=nil; self.count=self.count-1 end
        end
        local function request()
            if current() then message(selection.count==0 and vi.need or vi.unavailable) end
        end
        field("Button_reset"):setTitleText(vi.reset)
        field("Button_sweep"):setTitleText(vi.sweep)
        for _,key in ipairs({"Button_reset","Button_sweep"}) do
            field(key):enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
        end
        panel:addEvent(original.createTabEvent({onButtonReset=request,onButtonSweep=request}))
        panel:addTouchBeginSoundMap(original.createTabSound())
        local list=field("ListView_fragment")
        list:setItemsMargin(2)
        local row
        for i,stack in ipairs(stacks) do
            local column=(i-1)%2
            if column==0 then
                row=Layout:create()
                row:setSize(CCSizeMake(928,114))
                list:pushBackCustomItem(row)
            end
            local item=layout("UI_Bag_fragment_sweep_cell")
            local anchor=item:getUIByName("Image_icon")
            anchor:setVisible(false)
            local icon,_,quality=rewardIcon(factory,thumbnail,{type=4,templateId=stack.id,amount=1},env.priceTypeConst.TYPE_5)
            icon:setPosition(ccp(anchor:getPositionX(),anchor:getPositionY()))
            icon:setTouchEnabled(false)
            item.root:addChild(icon)
            local name=item:getUIByName("Label_name")
            name:setText(stack.name)
            name:setColor(ccc3(colours.getColourByQualityId(quality)))
            g.util.addLabelStroke(name,ccc3(0,0,0))
            fit(name,item.root:getSize().width-10)
            local caption,amount=item:getUIByName("Label_num"),item:getUIByName("Label_numEnough")
            caption:setText(vi.count)
            amount:setText(stack.quantity.."/"..stack.required)
            amount:setPositionX(math.max(amount:getPositionX(),caption:getPositionX()+width(caption)+6))
            local checkbox=item:getUIByName("Image_chooseBg")
            fit(amount,checkbox:getPositionX()-checkbox:getAnchorPoint().x*checkbox:getSize().width-6)
            local selected=item:getUIByName("Image_choose")
            selected:setVisible(false)
            local state={_isSelect=false,_data=stack,img_choose=selected,proxy=selection,
                onButtonCallback=function(n) count:setText(tostring(n)) end}
            function state:selectedStatus()
                if current() then cell.selectedStatus(self) end
            end
            item:addEvent(cell.createTabEvent(state))
            item:addTouchBeginSoundMap(cell.createTabSound())
            item.root:setTouchEnabled(true)
            item.root:setAnchorPoint(ccp(0,0))
            item.root:setPosition(ccp(column*468,0))
            row:addChild(item.root)
        end
        list:jumpToTop()
        panel.root:setTouchEnabled(true)
        field("Image_bg"):setTouchEnabled(true)
        panel.root:addTouchEventListener(function(_,event)
            if current() and event==TOUCH_EVENT_ENDED then dismiss() end
        end)
        parent.root:addChild(panel.root,100)
        popup=panel
        if #stacks==0 then message(vi.empty) end
    end
    local function open()
        if not active() or pending or popup or (host.loading.busy and host.loading.busy()) then return end
        local ticket={}
        pending=ticket
        local function finish(status)
            if pending~=ticket then return end
            pending=nil
            if not active() then return end
            if status~="ok" then message(vi.missing); return end
            local ok,reason=pcall(function()
                local raw=host.bridge("ownedAssets",{},"()Ljava/lang/String;")
                render(rows((cjson or require("cjson")).decode(raw)))
            end)
            if not ok then host.log("Fragment sweep: "..tostring(reason)); message(vi.missing) end
        end
        host.request("beginAssetsRead",{},"()Z",finish,function() finish(nil) end)
    end
    return open,dismiss,function() return popup~=nil or pending~=nil end
end
