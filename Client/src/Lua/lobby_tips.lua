-- MainTipsMoreItem, Android 1.4.4199. Only the half-cost reminder has a
-- server window. The independent "panjun" notice requires separate data.
local function timestamp(n)
    return type(n)=="number" and n>0 and n<math.huge and n==math.floor(n)
end

local function window(profile,observed)
    local r=profile.rebelReminder
    local server,at=profile.execution_server_time,profile.execution_observed_at
    if type(r)~="table" or type(r.active)~="boolean" or not timestamp(server)
        or not timestamp(at) or not timestamp(observed) or observed<at
        or not timestamp(r.startsAt) or not timestamp(r.endsAt) or r.startsAt>=r.endsAt
        or server>=r.endsAt or r.active~=(server>=r.startsAt)
        or r.nextTransitionAt~=(r.active and r.endsAt or r.startsAt) then return end
    local now=server+(observed-at)
    -- Ask the existing profile reader for a fresh snapshot on either edge.
    -- Never turn an upcoming reminder into a live one from a device clock.
    if now>=r.nextTransitionAt then return nil,true end
    if r.active then return r.startsAt end
end

local function bind(host,layer,profile,selector,options)
    local entry
    for _,row in ipairs(selector.proxy:getFastTipsButton()) do
        if row[3]=="xiaohaojianban" and row[4]==53 and tonumber(row[2])==80
            and row[1]:match("^[%w_%-]+%.png$") then entry=row; break end
    end
    if not entry then return nil,"missing_button" end
    local session=assert(options.session)
    local uid=assert(profile.uid)
    -- The original selector only reads dto.btnName. Avoid the SDK/web-ad
    -- branch of MenuButtonDto.setData when projecting this local button.
    local dto={new=function()
        return {setData=function(self,data) self.btnName=data[3] end}
    end}
    local env={baseJsonUI={new=function(_,name) return host.loadLayout(name) end},
        soundConst={SOUND_TX_GENGDUO_BTN=39}}
    local original=require("scripts/controller")({["game.modules.main.menu.MenuButtonDto"]=dto},
        {g=env})("MainTipsMoreItem")
    local active,disposed
    local view=setmetatable({duration=0.1,btnDatas={entry},menuTab={},
        nameFuncTab={[entry[3]]=function() return active~=nil end}},{__index=original})
    local function reset()
        view.img_more:stopAllActions()
        view.img_buttonBg:stopAllActions()
        view:removeBtnsLayer()
        view.isOpen,view.isRotate=false,false
        view.img_buttonBg:setVisible(false)
        view.Panel_mask:setTouchEnabled(false)
    end
    local function tick()
        if disposed then return false end
        local start,due
        if profile.uid==uid and type(profile.rebelReminder)=="table"
            and type(profile.levelUnlocks)=="table" and profile.levelUnlocks.level==profile.level
            and selector.gate(53)==true then
            start,due=window(profile,os.time())
            if session.rebelUid==uid and session.rebelStart==start then start=nil end
        end
        if start~=active then
            reset()
            active=start
            local visible=view:isTipsBtnShow()
            view.panel.root:setVisible(visible)
            view.panel:getUIByName("Panel_more"):setTouchEnabled(visible)
            view:setRpState()
        end
        return due==true
    end
    local function close()
        if disposed or not view.isOpen then return false end
        if view.isRotate then reset(); view:setRpState() else view:closeMoreBtn() end
        return true
    end
    local function enteredRebel()
        tick()
        if not active then return false end
        session.rebelUid,session.rebelStart=uid,active
        tick()
        return true
    end
    function view:addChild(panel)
        panel.root:setPositionY(panel.root:getPositionY()-options.edgeOffset)
        panel.root:setVisible(false)
    end
    function view:setMenuOutSideClose(enabled)
        self.Panel_mask:setTouchEnabled(enabled)
    end
    function view:createTabEvent()
        return {Panel_more=function()
            tick()
            if not active or self.isRotate or host.loading.busy() then return end
            if not self.isOpen and options.dismissSecondary() then return end
            self:onMore()
        end,Panel_mask=close}
    end
    function view:addBtn(data)
        local child=Button:create()
        local path="jsonUI/publicSource/main_button/"..data[1]
        child:loadTextures(path,path,"")
        child:setAnchorPoint(ccp(0.5,0))
        child:setScale(0.8)
        child:setTouchEnabled(true)
        local owner,start=self.btnsLayer,active
        child:addTouchEventListener(function(_,event)
            tick()
            if disposed or active~=start or self.btnsLayer~=owner or not self.isOpen or self.isRotate then return end
            if event==TOUCH_EVENT_ENDED or event==TOUCH_EVENT_CANCELED then child:setScale(0.8) end
            if host.loading.busy() then return end
            if event==TOUCH_EVENT_BEGAN then
                host.playEffect(tonumber(data[5]))
                child:setScale(0.7)
            elseif event==TOUCH_EVENT_ENDED then
                close()
                -- Only a successful scene entry consumes the session reminder.
                if options.enterRebel and options.enterRebel()==true then enteredRebel()
                else options.notify("Cường Địch","Chưa hỗ trợ vào Cường Địch trên máy chủ này.") end
            end
        end)
        return child
    end
    view:initLayout()
    view.Panel_mask:setPositionY(options.edgeOffset)
    view.Panel_mask:setSize(options.design)
    view.Panel_mask:setTouchEnabled(false)
    view.Image_red:setVisible(false)
    view.panel:getUIByName("Panel_more"):setTouchEnabled(false)
    tick()
    layer:addWidget(view.panel.root)
    local function dispose()
        if disposed then return end
        disposed,active=true,nil
        reset()
        view.panel.root:removeFromParentAndCleanup(true)
    end
    return {tick=tick,close=close,enteredRebel=enteredRebel,dispose=dispose,
        isOpen=function() return not disposed and view.isOpen==true end}
end

return function(...)
    local ok,tips,reason=pcall(bind,...)
    if not ok then return nil,"tips_unavailable" end
    return tips,reason
end
