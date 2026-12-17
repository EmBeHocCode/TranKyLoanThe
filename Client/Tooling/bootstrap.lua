-- Packaged bootstrap. A signed manifest must be checked before login.
local activity="vn/trankyloan/the/offline/nativeui/LoginActivity"
local bridge=CCLuaJavaBridge.callStaticMethod
local director=CCDirector:sharedDirector()
local files=CCFileUtils:sharedFileUtils()
local view=director:getOpenGLView()
local frame=view:getFrameSize()
local height=frame.height*1136/frame.width
if height>768 then view:setDesignResolutionSize(1136,768,kResolutionShowAll)
else view:setDesignResolutionSize(1136,640,kResolutionShowAll) end
files:addSearchPath("scripts")
files:addSearchPath("res")
files:addSearchPath("res/jsonUI")
local vi=require("scripts/vi_VN").update
local scene,layer=CCScene:create(),TouchGroup:create()
scene:addChild(layer)
local root=assert(GUIReader:shareReader():widgetFromJsonFile("jsonUI/UI_login_download.json"))
layer:addWidget(root)
local function node(name,kind)
    return assert(tolua.cast(UIHelper:seekWidgetByName(root,name),kind))
end
local label=node("Label_downloadInfo","Label")
local amount=node("Label_fileProgress","Label")
node("Label_version","Label"):setText("")
local bar=node("Image_progressBg","ImageView")
for i,field in ipairs({label,amount}) do
    field:setAnchorPoint(ccp(0.5,0.5))
    field:setPosition(ccp(568,149-32*i))
    field:setText("")
    field:setFontSize(i==1 and 24 or 21)
    field:setColor(ccc3(255,248,213))
    local renderer=tolua.cast(field:getVirtualRenderer(),"CCLabelTTF")
    if renderer then renderer:enableStroke(ccc3(44,23,14),2,true) end
end
local function armature(name)
    local path="ArmatureRes/common/"..name
    CCArmatureDataManager:sharedArmatureDataManager():addArmatureFileInfo(path..".pvr.ccz",path..".plist",path..".xml")
    return assert(CCArmature:create(name))
end
local bars=require("scripts/loading_bar")
local draw=bars.mount(bar,armature,function(message)
    bridge(activity,"log",{message},"(Ljava/lang/String;)V")
end)
local shown=0
local function after(seconds,callback)
    scene:runAction(CCSequence:createWithTwoActions(CCDelayTime:create(seconds),CCCallFunc:create(callback)))
end
local function enter(path)
    if path~="" then
        -- Only the verified revision is visible. Never search previous revisions.
        assert(path:match("^/data/[%w_./%-]+/client%-updates/rev%-%x+$"))
        files:removeSearchPath("")
        files:removeSearchPath("res")
        files:removeSearchPath("res/jsonUI")
        files:addSearchPath(path.."/res")
        files:addSearchPath(path.."/res/jsonUI")
        files:addSearchPath("res")
        files:addSearchPath("res/jsonUI")
        files:addSearchPath("")
        if files.purgeCachedEntries then files:purgeCachedEntries() end
        table.insert(package.loaders,1,function(name)
            local file=name:match("^scripts/([%w_%-]+)$")
            if not file then return end
            local handle=io.open(path.."/scripts/"..file..".lua","rb")
            if not handle then return end
            local source=handle:read("*a")
            handle:close()
            return assert(loadstring(source,"@scripts/"..file..".lua"))
        end)
        package.loaded["scripts/vi_VN"]=nil
        package.loaded["scripts/loading_bar"]=nil
    end
    require("scripts/entry")
end
local retry=false
local function failure(reason)
    retry=true
    label:setText(reason=="invalid" and vi.invalid or vi.retry)
    amount:setText("")
end
local function poll()
    local ok,value=bridge(activity,"dataUpdateStatus",{},"()Ljava/lang/String;")
    if not ok or type(value)~="string" then failure(); return end
    local state,current,total,path=value:match("^(%a+)|(%d+)|(%d+)|(.*)$")
    if not state or state=="invalid" or state=="retry" then failure(state); return end
    current,total=tonumber(current),tonumber(total)
    local ready=state=="ready"
    if total==0 and not ready then after(0.08,poll); return end
    local target=total>0 and math.min(100,current*100/total) or 100
    label:setText(total==0 and vi.applying or vi.downloading)
    local function render(value)
        shown=value
        draw(value)
        if total>0 then
            local bytes=value==target and current or math.floor(total*value/100)
            local percent=math.floor(value)
            amount:setText(total<1000 and vi.small:format(bytes,total,percent)
                or vi.size:format(bytes/1000000,total/1000000,percent))
        end
    end
    local function advance()
        if not ready then after(0.04,poll); return end
        if total>0 then label:setText(vi.ready) end
        after(0.12,function()
            local ok,why=pcall(enter,path)
            if not ok then
                bridge(activity,"log",{"Data activation failed: "..tostring(why):sub(1,120)},"(Ljava/lang/String;)V")
                failure("invalid")
            end
        end)
    end
    if target<=shown then render(target); advance(); return end
    local duration=total==0 and 0.55 or math.max(0.05,(target-shown)*0.008)
    bars.animate(scene,shown,target,duration,render,advance)
end
local function check()
    retry=false
    label:setText(vi.checking)
    amount:setText("")
    shown=0
    draw(0)
    local ok,started=bridge(activity,"beginDataUpdate",{},"()Z")
    if not ok then failure(); return end
    after(0.08,poll)
end
root:setTouchEnabled(true)
root:addTouchEventListener(function(_,event)
    if retry and event==TOUCH_EVENT_ENDED then check() end
end)
if director:getRunningScene() then director:replaceScene(scene) else director:runWithScene(scene) end
check()
