-- The 4199 quick menu is grouped by refine_menu.type, not by the order
-- of the tabs. DecomposeProxy also applies close flags by row ID, not tag.
local data=require("scripts/client_data")
local vi=require("scripts/vi_VN").heroRecycle

return function(host,layout,parentRoot,profile,selector,modulesContext,active,notify,close,choose)
    local owner,revision,level=profile.uid,profile.revision,profile.level
    local ids=data.ids("refine_menu","refine_menu")
    local rows={}
    for _,id in ipairs(ids) do
        local raw=data.row("refine_menu","refine_menu",id)
        local kind=tonumber(raw.type)
        assert(tonumber(raw.id)==id and (kind==1 or kind==2 or kind==3),"refine_menu row "..id)
        rows[id]={id=id,type=kind,point=tonumber(raw.point),pic=raw.pic,
            target=tonumber(raw.target),ui_button=raw.ui_button}
    end
    local flags=setmetatable({},{__index=function(_,key)
        local value=profile[key]
        if value==nil and modulesContext then value=modulesContext[key] end
        return value==true or value==1 or value=="1"
    end})
    local env={
        baseJsonUI={new=function(_,name)
            local panel=layout(name)
            function panel:getSize() return self.root:getSize() end
            return panel
        end},
        databaseManager={refineMenukReader={
            getAllIds=function() return ids end,getRowById=function(_,id) return rows[id] end}},
        mainData={userdata=flags,openSwitchData={isAlreadyOpen=function(_,point)
            return point and selector.gate(point)==true
        end}},
        soundConst=g.soundConst,noteConst={NOTE_REFINERY_COLLECT="collect"},
        util={addLabelStrokeHex=function(label,hex,size)
            g.util.addLabelStroke(label,ccc3(tonumber(hex:sub(1,2),16),
                tonumber(hex:sub(3,4),16),tonumber(hex:sub(5,6),16)),size)
        end}
    }
    local proxy,finished
    local function dismiss()
        if finished or not active() then return false end
        finished=true
        close()
        return true
    end
    local function selected(note,payload)
        if finished or not active() or note~=env.noteConst.NOTE_REFINERY_COLLECT then return end
        -- Re-evaluate gates on release in case the profile changed while open.
        selector.refresh()
        if profile.uid==owner and profile.revision==revision and profile.level==level and selector.gate(49)==true then
            for _,group in ipairs(proxy:getCollectData()) do
                for _,entry in ipairs(group) do
                    if entry.target==payload.tag and entry.ui_button==payload.name then
                        if dismiss() then choose(entry.target,entry.ui_button) end
                        return
                    end
                end
            end
        end
        if dismiss() then notify(vi.title,vi.missing) end
    end
    local modules=require("scripts/controller")(nil,{g=env,sendNotification=selected})
    proxy=setmetatable({},{__index=modules("DecomposeProxy")})
    selector.refresh()
    assert(selector.gate(49)==true and #ids>0,"refine_menu unavailable")
    local cell=modules("RefineryCollectCell")
    -- Native Layout objects are the children mounted by the original panel.
    -- Adapt only the Lua BaseUI shell and the unverified red-dot projection.
    function cell:new()
        local item=setmetatable({},{__index=self})
        function item:addChild(view) self.root=view.root end
        function item:setSize(size) self.root:setSize(size) end
        function item:setAnchorPoint(pt) self.root:setAnchorPoint(pt) end
        function item:setPosition(pt) self.root:setPosition(pt) end
        function item:updataRed() self.red:setVisible(false) end
        function item:setData(entry)
            assert(entry.target and entry.target%1==0 and entry.target>0 and
                (entry.ui_button or ""):match("^Button_[%w_]+$") and
                (entry.pic or ""):match("^[%w_%-]+$"),"refine_menu row "..entry.id)
            local path="jsonUI/uiSource/refinery/"..entry.pic..".png"
            local full=CCFileUtils:sharedFileUtils():fullPathForFilename(path)
            assert(full and full~="" and full~=path,"refine_menu icon "..entry.id)
            cell.setData(self,entry)
        end
        item:initLayout()
        return item
    end
    local state=setmetatable({proxy=proxy},{__index=modules("RefineryCollectPanel")})
    function state:addWidget(view)
        local find=view.getUIByName
        self.findWidget=find
        function view:getUIByName(name)
            local node=find(self,name)
            if not name:match("^Panel_%d+_%d+$") then return node end
            return {getContentSize=function() return node:getContentSize() end,
                addChild=function(_,item) node:addChild(item.root) end}
        end
    end
    function state:setOutSideClose(enabled)
        self.layout.root:setTouchEnabled(enabled)
        self.layout.root:addTouchEventListener(function(_,action)
            if action==TOUCH_EVENT_ENDED then dismiss() end
        end)
    end
    state:initlayout()
    assert(#state.cellList>0,"refine_menu has no verified destinations")
    local panel=state.layout
    panel.getUIByName=state.findWidget
    panel:getUIByName("Image_bg_more"):setTouchEnabled(true)
    parentRoot:addChild(panel.root,100)
    host.log("Local refinery quick menu entries "..#state.cellList)
    return panel
end
