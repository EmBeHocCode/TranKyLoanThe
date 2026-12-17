-- Bind only the original menu list selectors. No remote proxies or SDK startup.
local data=require("scripts/client_data")
local revision=require("scripts/content_manifest").unlockRevision

return function(profile)
    local reader={}
    function reader:getRowById(id)
        local row=data.row("function_button","function_button",id)
        local result={button_number=assert(tonumber(row.button_number))}
        for i=1,result.button_number do
            local key="button_"..i
            local entry=data.fields(row[key],",")
            entry[4],entry[7]=tonumber(entry[4]),tonumber(entry[7])
            result[key]=entry
        end
        return result
    end

    local opened,matched={},false
    local function refresh()
        local state=profile.levelUnlocks
        local previous=opened
        opened={}
        matched=type(state)=="table" and state.level==profile.level and state.revision==revision
            and type(revision)=="string" and #revision==64 and type(state.open)=="table"
        if matched then
            for _,node in ipairs(state.open) do opened[node]=true end
        end
        for node in pairs(previous) do if not opened[node] then return matched,true end end
        for node in pairs(opened) do if not previous[node] then return matched,true end end
        return matched,false
    end
    local function gate(node)
        local ok,row=pcall(data.row,"function_node","function_node",node)
        if not ok or not row then return nil end
        local level=tonumber(row.require_lv)
        if not level or level<1 or tonumber(row.require_strongh_id) or tonumber(row.vip)
            or tonumber(row.require_mission_id) then return nil end
        if level>profile.level then return false,level end
        if matched and opened[node] then return true,level end
        -- Compatibility with the previously deployed Dev host, which has no snapshot.
        if profile.levelUnlocks==nil and node==4 then return true end
        return nil
    end
    local env={
        databaseManager={mainMenuButtonReader=reader},
        menuConst={MAIN_MENU_TIANMING="tianming", MAIN_MENU_HUANGCHENG="huangcheng",
                   MAIN_MENU_LEGION_ENTER="juntuanliebiao", MAIN_MENU_CHOUKA="chouka",
                   MAIN_MENU_BIG_BAG="bigbeibao", MAIN_MENU_KUAFUZHENGBA="kuafuzhengba",
                   MAIN_MENU_XIANSHIHUODONG="xianshihuodong", MAIN_MENU_SOUL_STONE_LIST="hunxia"},
        mainData={userdata=profile,openSwitchData={isAlreadyOpen=function(_,id) return gate(id)==true end}},
        openSwitchConst={NODE_133=133},
    }
    local resolve=require("scripts/controller")(nil,{g=env})
    local original=resolve("MainMenuProxy")
    local left=resolve("FuncMenuProxy")
    local function secondary(entry)
        if entry[3]~="chouka" or not entry[7] then return false end
        -- The baseline closure captures the first DTO, so scope it to this evaluation.
        return original.checkSecondaryByBtnName({}, {btnName=entry[3],openLv=entry[7]})
    end
    local proxy=setmetatable({limitBtnCheckFuns={}}, {__index=original})
    -- No cross-guild availability signal yet. Keep the ordinary guild entry.
    function proxy:isLegionCrossServerOpen() return false end
    local function entries(group)
        if group==1 then return proxy:getMenulistBottom() end
        if group==4 then return left:getMenulistLeft() end
        if group==10 then return left:getSecondaryListById() end
        if group==5 then return proxy:getMenulistBottom2() end
        if group==6 then return proxy:getMenulistRight() end
        if group==7 then return proxy:getMenulistBottom3() end
        local row=reader:getRowById(group)
        local result={}
        for index=1,row.button_number do
            local entry=row["button_"..index]
            -- ActivityMenuProxy.getTopList11 applies a separate live condition
            -- to every 1.4.4199 entry except the tower. MainMenuBtn checks
            -- node 123 after display, independently of the icon level.
            local verified=group~=11 or (entry[3]=="tongtianta" and entry[4]==123 and entry[7])
            if verified and proxy:checkBtnShowByBtnData(entry) then result[#result+1]=entry end
        end
        return result
    end
    return {refresh=refresh,gate=gate,entries=entries,proxy=proxy,secondary=secondary}
end
