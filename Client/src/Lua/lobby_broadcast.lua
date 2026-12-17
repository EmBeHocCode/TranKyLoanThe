-- Only local, reviewed type-1 tips. Never start BroadcastViewProxy's network
-- subscriptions or substitute a push, rich message or remote event.
local data = require("scripts/client_data")
local androidExcluded = {[17]=true,[19]=true,[22]=true}
local icons = {guangbo=true,diaochan=true,shijieboss=true}

local function allowsLocalTips(push)
    if type(push)=="string" and push:match("^%d+[,|%d]*$") then
        for id in push:gmatch("%d+") do if tonumber(id)==1 then return true end end
    elseif type(push)=="table" then
        for _,id in ipairs(push) do if tonumber(id)==1 then return true end end
    end
    return false
end

-- reviewed is a local build input keyed by main_pop.id, never the runtime
-- rows themselves. Replacing an approved tip or its icon revokes approval.
local function readTips(reviewed)
    local ids,rows={},{}
    for _,id in ipairs(data.ids("main_pop","main_pop")) do
        local expected=reviewed[id]
        if expected and not androidExcluded[id] and icons[expected.icon] then
            local row=data.row("main_pop","main_pop",id)
            if tonumber(row.id)==id and tonumber(row.type)==1 and row.icon==expected.icon
                and type(row.content)=="string" and row.content==expected.content
                and row.content:find("%S") and not row.content:find("[%c<>/@]")
                and not row.content:lower():find("www%.") then
                local path="gameImage/mainPush/"..row.icon..".png"
                local resolved=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
                if resolved and resolved~="" and resolved~=path then
                    ids[#ids+1]=id
                    rows[id]={id=id,type=1,icon=row.icon,content=row.content}
                end
            end
        end
    end
    return ids,rows
end

local function mount(host,layer,reviewed)
    local ids,rows=readTips(reviewed)
    if #ids==0 then return nil,"no_matching_tip" end
    local reader={getAllIds=function() return ids end,getRowById=function(_,id) return rows[id] end}
    local original=require("scripts/controller")(nil,{g={
        config={},databaseManager={mainPopReader=reader},resPathConst={GameImage="gameImage/"},
        util={addLabelStroke=assert(g.util.addLabelStroke)}
    }})("BroadcastViewTop")
    local panel=host.loadLayout("UI_main_paomadeng")
    local view=setmetatable({proxy={curMap={[1]=true},banIds=androidExcluded},
        panel_cut=panel:getUIByName("Panel_cut")},{__index=original})
    view:initData()
    local root=panel.root
    root:setPosition(ccp(218,475))
    root:setTouchEnabled(false)
    root:setVisible(false)
    layer:addWidget(root)
    local visible,disposed=false,false
    local function stop()
        visible=false
        root:stopAllActions()
        view:stopMove()
        view.default_list_second=0
        root:setVisible(false)
    end
    local function setVisible(inLobby)
        if disposed or visible==(inLobby==true) then return end
        if not inLobby then stop(); return end
        visible=true
        root:setVisible(true)
        -- Bind the clock to the widget. Scene cleanup cancels the clock and
        -- the label action together, with no global scheduler registration.
        root:runAction(CCRepeatForever:create(CCSequence:createWithTwoActions(
            CCDelayTime:create(5),CCCallFunc:create(function()
                if not disposed and visible then view:onTimer() end
            end))))
    end
    local function dispose()
        if disposed then return end
        disposed=true
        stop()
        root:removeFromParentAndCleanup(true)
    end
    return {setVisible=setVisible,dispose=dispose}
end

local function bindBroadcast(host,layer,current,reviewed)
    if not current or not allowsLocalTips(current.main_push) then return nil,"scene_disabled" end
    if type(reviewed)~="table" or not next(reviewed) then return nil,"no_reviewed_tip" end
    local ok,binding,reason=pcall(mount,host,layer,reviewed)
    if not ok then return nil,"broadcast_unavailable" end
    return binding,reason
end

return {bindBroadcast=bindBroadcast}
