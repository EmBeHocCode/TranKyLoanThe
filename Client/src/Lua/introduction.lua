-- The controller chooses the introduction ID. Only the bundled local table is read.
local data=require("scripts/client_data")
local function readPage(host,id)
    local function invalid(reason)
        local note="Local introduction "..id.." unavailable: "..reason
        host.log(note)
        error(note,0)
    end
    local ok,row=pcall(data.row,"common","introduction",id)
    if not ok or type(row)~="table" then invalid("row") end
    local count=tonumber(row.total_num)
    if not count or count<1 or count~=math.floor(count) then invalid("total_num") end
    row.total_num=count
    local content=false
    for i=1,count do
        local field="introduction_"..i
        local line=row[field]
        if type(line)~="string" then invalid(field.." of "..count) end
        -- IntroductionPanel measures every slot, including its 16 px spacing.
        -- Preserve explicit blank strings in place. Never fill a missing key.
        if line:find("%S") then content=true end
    end
    if not content then invalid("no text in "..count.." slots") end
    return row
end

return function(host,layout,parent,id,active,closed)
    local env={baseJsonUI={new=function(_,name) return layout(name) end},
        util={addLabelStrokeHex=function(node,hex,size)
            g.util.addLabelStroke(node,ccc3(tonumber(hex:sub(1,2),16),
                tonumber(hex:sub(3,4),16),tonumber(hex:sub(5,6),16)),size)
        end},databaseManager={introductionReader={getRowById=function(_,key)
            assert(key==id)
            local row=readPage(host,id)
            -- Two untranslated lines in the 4199 Vietnamese table. Avoid
            -- replacing different rules if a future catalog revises this page.
            if id==92 then
                for i=1,row.total_num do
                    local k="introduction_"..i
                    if row[k]:find("每个明鉴共两个天赋",1,true) and row[k]:find("之前的明鉴提供",1,true) then
                        row[k]="8. Mỗi Minh Giám có 2 thiên phú. Cần đủ số đường kích hoạt và số thiên phú đã mở từ các Minh Giám đứng trước."
                    elseif row[k]:find("限时时装不能装备在时装明鉴中",1,true) then
                        row[k]="9. Không thể gắn Thời Trang có thời hạn vào Minh Giám."
                    end
                end
            end
            return row
        end}}}
    local modules=require("scripts/controller")(nil,{g=env,CCSize=CCSizeMake})
    local state=setmetatable({initData=id},{__index=modules("IntroductionPanel")})
    function state:addWidget(panel) self.root=panel.root end
    function state:setOutSideClose(value)
        self.root:setTouchEnabled(value)
        self.root:addTouchEventListener(function(_,action)
            if action==TOUCH_EVENT_ENDED and active() then closed(self.panel) end
        end)
    end
    state:_initLayout()
    parent:addChild(state.root,51)
    host.log("Local introduction "..id.." displayed")
    return state.panel
end
