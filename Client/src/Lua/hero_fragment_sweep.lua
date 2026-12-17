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

local function stageIds(value)
    if not value then return end
    local ids={}
    if value=="" or value=="0" then return ids end
    for _,raw in ipairs(data.fields(value:gsub("|",","),",")) do
        if not raw:match("^%d+$") or tonumber(raw)<1 or tonumber(raw)>2147483647 then return end
        ids[#ids+1]=tonumber(raw)
    end
    return ids
end

local function rows(snapshot)
    assert(type(snapshot)=="table" and type(snapshot.revision)=="string" and type(snapshot.fragments)=="table")
    local result={}
    for _,stack in ipairs(snapshot.fragments) do
        if stack.kind=="hero" then
            local id=stack.templateId
            local item=data.row("item","item_soul",id)
            local all=stageIds(item.strongh_link)
            if all and #all>0 then
                local target=tonumber(item.composit_hero_id)
                assert(target and target==stack.targetId and tonumber(stack.quantity)>0)
                local required=tonumber(data.row("hero","hero",target).frag_count)
                assert(required and required>0 and (type(stack.required)~="number" or stack.required==required))
                result[#result+1]={id=id,name=assert(item.name),quantity=stack.quantity,required=required,
                    all=all,normal=stageIds(item.strongh_link_normal)}
            end
        end
    end
    return result,snapshot.revision
end

-- BagSoulFragmentSweepProxy._caleCanSweepNum counts each linked stage per
-- selected stack. Only the existing campaign cache can supply stars and
-- counters. Never substitute the static daily limit for remaining attempts.
local function attempts(host,profile,revision,selection,elite)
    if not profile or type(profile.execution_server_time)~="number" or
        type(profile.execution_observed_at)~="number" then return end
    local raw=host.bridge("campaignProgress",{},"()Ljava/lang/String;")
    if not raw then return end
    local view=(cjson or require("cjson")).decode(raw)
    local elapsed=os.time()-profile.execution_observed_at
    local now=profile.execution_server_time+elapsed
    if elapsed<0 or view.status~="ok" or view.revision~=revision or view.level~=profile.level
        or type(view.configRevision)~="string" or type(view.serverTime)~="number"
        or type(view.attemptsValidUntil)~="number" or view.serverTime>now or now>=view.attemptsValidUntil
        or view.attemptsValidUntil-view.serverTime>86400 then return end
    local index={}
    for _,chapter in ipairs(view.chapters) do
        for _,stage in ipairs(chapter.stages) do
            if index[stage.id] then return end
            index[stage.id]=stage
        end
    end
    local remaining,maximum=0,0
    for _,row in pairs(selection.map) do
        local links=elite and row.all or row.normal
        if not links then return end
        for _,id in ipairs(links) do
            local stage=index[id]
            if not stage or type(stage.open)~="boolean" then return end
            if stage.open then
                if type(stage.stars)~="number" or stage.stars<0 or stage.stars>3 or stage.stars%1~=0 then return end
                if stage.stars>=3 then
                    if type(stage.limit)~="number" or stage.limit<0 or stage.limit%1~=0 then return end
                    if stage.limit>0 then
                        if type(stage.remaining)~="number" or stage.remaining<0 or stage.remaining%1~=0 then return end
                        remaining,maximum=remaining+stage.remaining,maximum+stage.limit
                        if remaining>2147483647 or maximum>2147483647 then return end
                    end
                end
            end
        end
    end
    return remaining,maximum,view.attemptsValidUntil-now
end

return function(host,parent,layout,active,notify,profile)
    local popup,pending,dialog
    -- CopyOneKeySweepProxy.ctor starts all three options unchecked. Keep
    -- these preferences scoped to the current roster, with no spend handler.
    local options={_isFightElite=false,pills=false,rebel=false}
    function options:getIsAutoSpendTilidan() return self.pills end
    function options:getIsAutoFightRebel() return self.rebel end
    function options:changeAutoSpendTilidan(value) self.pills=value end
    function options:changeAutoFightRebel(value) self.rebel=value end
    local function message(text) notify(vi.title,text) end
    local function dismiss(force)
        if dialog then
            dialog.root:removeFromParentAndCleanup(true)
            dialog=nil
            if not force then return true end
        end
        if pending then pending=nil; return true end
        if not popup then return false end
        popup.root:removeFromParentAndCleanup(true)
        popup=nil
        return true
    end
    local function render(stacks,revision)
        local panel=layout("UI_Bag_fragment_sweep_panel")
        local function current() return popup==panel and not dialog and active() end
        local function field(key) return panel:getUIByName(key) end
        local factory={}
        local env=setmetatable({priceIconFactory=factory,resPathConst={Frame="gameImage/frame/"},
            soundConst={SOUND_SELECTED=65,SOUND_UI_NORMAL_CLICK=2},alertSuspend={showAlert=function() message(vi.full) end},
            util=setmetatable({dealNumToWanStr=tostring},{__index=g.util})},{__index=g})
        -- The panel declaration imports CopyProxy, which instantiates story
        -- services even before a tap. Only bind local view callbacks here.
        local resolve=require("scripts/controller")({
            ["game.modules.copy.CopyProxy"]={},
            ["game.modules.copy.copyOneKeySweep.CopyOneKeySweepProxy"]={},
            ["game.modules.bag.bagSoul.BagSoulProxy"]={},
            ["game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepProxy"]={},
        },{g=env,CCSize=CCSizeMake,CCPoint=ccp,AudioEngine={playEffectByID=host.playEffect}})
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
        local function confirm()
            if not current() then return end
            if selection.count==0 then message(vi.need); return end
            local base=resolve("BagSoulFragmentSweepConfirmPanel")
            local view=layout("UI_Bag_fragment_sweep_confirm")
            local function shown() return dialog==view and popup==panel and active() end
            local function get(key) return view:getUIByName(key) end
            local labels=vi.confirm
            get("Label_saoDang"):setText(labels.title)
            get("Label_sweep"):setText(labels.remaining)
            get("Label_power"):setText(labels.power)
            get("Label_enemy"):setText(labels.enemy)
            get("Label_elite"):setText(labels.elite)
            local bg=get("Image_saoDangBg")
            local right=bg:getPositionX()+bg:getSize().width*0.5-24
            for _,key in ipairs({"Label_power","Label_enemy","Label_elite"}) do fit(get(key),right) end
            fit(get("Label_sweep"),get("Label_number2"):getPositionX()-6)
            local state=setmetatable({proxy=options,sweepProxy={},_layout={},_sweepNumLbl=get("Label_number2")},{__index=base})
            -- Native callbacks can arrive after Back. Do not let a detached
            -- checkbox read a released widget or change the next panel.
            function state._layout:getUIByName(key)
                local box=get(key)
                return {addEventListenerCheckBox=function(_,cb)
                    box:addEventListenerCheckBox(function(sender,event) if shown() then cb(sender,event) end end)
                end,getSelectedState=function() return box:getSelectedState() end,
                    setSelectedState=function(_,value) box:setSelectedState(value) end}
            end
            local timerSet=false
            local function refresh()
                local ok,left,max,ttl=pcall(attempts,host,profile,revision,selection,options._isFightElite)
                state._sweepNum=ok and left or nil
                if state._sweepNum then
                    state:_refreshNumLbl(left,max)
                else
                    state._sweepNumLbl:setText(labels.unknown)
                end
                state._sweepNumLbl:setScale(1)
                fit(state._sweepNumLbl,right)
                if ttl and not timerSet then
                    timerSet=true
                    local speed=CCDirector:sharedDirector():getScheduler():getTimeScale()
                    view.root:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(ttl*speed),
                        CCCallFunc:create(function() if shown() then refresh() end end)))
                end
            end
            function state.sweepProxy:checkItemList() refresh() end
            function state:close() if shown() then dismiss() end end
            function state:_okHandler()
                if not shown() then return end
                refresh()
                if self._sweepNum==nil then message(labels.missing)
                elseif self._sweepNum==0 then message(labels.insufficient)
                else message(vi.unavailable) end
            end
            state:_initCheckBox()
            view:addEvent(state:_createEvents())
            view:addTouchBeginSoundMap(state:_createTabSound())
            view.root:setTouchEnabled(true)
            bg:setTouchEnabled(true)
            view.root:addTouchEventListener(function(_,event)
                if event==TOUCH_EVENT_ENDED then state:close() end
            end)
            panel.root:addChild(view.root,100)
            dialog=view
            refresh()
        end
        field("Button_reset"):setTitleText(vi.reset)
        field("Button_sweep"):setTitleText(vi.sweep)
        for _,key in ipairs({"Button_reset","Button_sweep"}) do
            field(key):enableTitleStroke(ccc3(0x5c,0x33,0x20),1,true)
        end
        panel:addEvent(original.createTabEvent({onButtonReset=request,onButtonSweep=function()
            local ok,reason=pcall(confirm)
            if not ok then
                if dialog then dismiss() end
                host.log("Fragment sweep confirm: "..tostring(reason))
                message(vi.missing)
            end
        end}))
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
