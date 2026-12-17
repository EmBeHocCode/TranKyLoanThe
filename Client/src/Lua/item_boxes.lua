local data=require("scripts/client_data")
local controllers=require("scripts/controller")
local rewardIcon=require("scripts/reward_icon")
local boxes={}
local vi=require("scripts/vi_VN").bag

-- Numeric observations for review. No drop table is inferred from the UI flag.
function boxes.project(reader)
    local limit=tonumber(reader.row("current_config","current_config",1).open_num_limit)
    assert(limit and limit>=1 and limit<=2147483647 and limit%1==0)
    local ids={}
    for _,id in ipairs(reader.ids("item","item_direct")) do
        local row=reader.row("item","item_direct",id)
        if ((row.bag_type or "")..","):match("^2|1,") then ids[#ids+1]=id end
    end
    assert(#ids>0)
    table.sort(ids)
    return {limit=limit,templateIds=ids}
end

function boxes.open(bag,layout,snapshot,items,session,base,active,closed,submit)
    local limit=tonumber(data.row("current_config","current_config",1).open_num_limit)
    local preview=snapshot.boxPreview
    assert(limit and limit==snapshot.boxLimit and #preview>0 and #preview<=limit)
    assert(type(snapshot.revision)=="string" and type(snapshot.useRevision)=="string" and #snapshot.useRevision==64)
    local byId,rows,selection={},{},{}
    for _,entry in ipairs(items) do if not entry.lotId then byId[entry.templateId]=entry end end
    local factory={}
    local env=setmetatable({
        priceIconFactory=factory,resPathConst={Frame="gameImage/frame/",PublicSource="jsonUI/publicSource/"},
        soundConst=setmetatable({SOUND_SELECTED=65},{__index=g.soundConst}),
        util=setmetatable({dealNumToWanStr=tostring},{__index=g.util}),
    },{__index=g})
    local mod=controllers({["ui.BaseListViewCell"]={setData=function(self,row,index)
        self.data,self.index=row,index
    end}},{g=env,CCSize=CCSizeMake})
    local tips,cell=mod("BagItemOneClickTipsPanel"),mod("BagItemOneClickTipsCell")
    env.priceTypeConst=mod("PriceTypeConst")
    env.qualityColourConst=mod("QualityColourConst")
    function factory:createIconById(kind,id,count,style)
        return rewardIcon(self,mod("PriceIcon"),{type=kind,templateId=id,amount=count},style)
    end
    local last=0
    for i,stack in ipairs(preview) do
        local entry=assert(byId[stack.templateId])
        assert(stack.templateId>last and base._isSupportOneKeyOpen({},entry) and not entry.useBlock)
        assert(stack.quantity==tonumber(entry.quantity) and stack.quantity==entry.useMax)
        assert(entry.batch==(stack.quantity>1) and type(entry.choices)~="table")
        last=stack.templateId
        rows[i]={tid=last,num=stack.quantity}
        selection[i]=last..":"..entry.quantity
    end
    local function send() submit(table.concat(selection,",")) end
    if session.suppressed then send(); return end
    local panel=layout("UI_Bag_ItemPanel_oneClick_Tips")
    -- No UILang entry exists for this panel. Use its original text nodes.
    -- The serialized 100 is an example, not the authenticated stack limit.
    panel:getUIByName("Label_title"):setText(lang("ui_4001"))
    panel:getUIByName("Label_qvxiao"):setText(lang("cancel"))
    panel:getUIByName("Label_queding"):setText(lang("open"))
    panel:getUIByName("Label_tips1"):setText(vi.openPreview)
    panel:getUIByName("Label_tips1"):setFontSize(18)
    local limitLine=panel:getUIByName("Label_tips1_0")
    limitLine:ignoreContentAdaptWithSize(true)
    limitLine:setPositionX(0)
    limitLine:setText(string.format(vi.openLimit,limit))
    panel:getUIByName("Label_tips2"):setVisible(false)
    panel:getUIByName("Label_tips4"):setVisible(false)
    local reminder=panel:getUIByName("Label_tips3")
    reminder:setAnchorPoint(ccp(0,0.5))
    reminder:setPositionX(-64)
    reminder:setText(vi.suppress)
    reminder:setFontSize(18)
    g.util.addLabelStroke(panel:getUIByName("Label_title"),ccc3(0x2d,0x1a,0x08))
    for _,key in ipairs({"Label_qvxiao","Label_queding"}) do
        g.util.addLabelStroke(panel:getUIByName(key),ccc3(0x9e,0x29,0x1b))
    end
    local list=panel:getUIByName("ListView_rankReward")
    local check=panel:getUIByName("Image_check")
    check:setTouchEnabled(false)
    check:setVisible(false)
    local disposed=false
    local state=setmetatable({imgCheck=check,_isChecked=false,close=function()
        if disposed then return end
        disposed=true
        panel.root:removeFromParentAndCleanup(true)
        closed()
    end,_confirmCb=function()
        session.suppressed=tips:isSuppressed()
        send()
    end},{__index=tips})
    local events={}
    for key,callback in pairs(state:_createEvents()) do
        events[key]=function() if not disposed and active() then callback() end end
    end
    panel.dismiss=function() if not disposed and active() then state:close() end end
    panel:addEvent(events)
    panel:addTouchBeginSoundMap(state:_createSounds())
    list:setItemsMargin(5)
    local line
    for i,row in ipairs(rows) do
        local view=layout("UI_Bag_ItemPanel_oneClick_Tips_item")
        local size=view.root:getSize()
        local column=(i-1)%6
        if column==0 then
            line=Layout:create()
            local top=0
            if i==1 then
                local count=math.ceil(#rows/6)
                local height=count*size.height+(count-1)*5
                local viewport=list:getContentSize().height
                top=math.max(0,(viewport-height)/2)
                list:setTouchEnabled(height>=viewport)
            end
            line:setSize(CCSizeMake(6*size.width+80,size.height+top))
            list:pushBackCustomItem(line)
        end
        local adapter=setmetatable({img_icon=view:getUIByName("Image_icon")},{__index=cell})
        adapter:setData(row,i)
        view.root:setTouchEnabled(false)
        view.root:setAnchorPoint(ccp(0,0))
        view.root:setPosition(ccp(column*(size.width+16),0))
        line:addChild(view.root)
    end
    local frame=bag.root:getSize()
    panel.root:setAnchorPoint(ccp(0.5,0.5))
    panel.root:setPosition(ccp(frame.width/2,frame.height/2))
    panel.root:setTouchEnabled(true)
    panel.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then state:close() end end)
    bag.root:addChild(panel.root,20)
    return panel
end

return boxes
