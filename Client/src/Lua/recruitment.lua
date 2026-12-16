-- Route 42 is read-only until settlement and the original panel are verified.
local data=require("scripts/client_data")
local reasons={
    counter_unverified="chưa có bộ đếm",
    catalog_changed="cấu hình đã đổi",
    clock_mismatch="sai thời gian",
}

local function count(n)
    return type(n)=="number" and n>=0 and n<=2147483647 and n%1==0
end

local function describe(pool)
    local ok,row=pcall(data.row,"raffle","raffle",pool.poolId)
    local label=ok and row and row.name
    if type(label)~="string" or label=="" then label="Nhóm "..pool.poolId end
    local prefix=label..": "
    if reasons[pool.status] then return prefix..reasons[pool.status] end
    local d=pool.display
    assert(pool.status=="read_only" and type(pool.counterRevision)=="string"
        and pool.counterRevision:match("^%d+$") and type(d)=="table")
    assert(count(d.freeRemaining) and count(d.cooldownLeft) and count(d.recoveryLeft))
    assert(d.freeAvailable==(d.freeRemaining>0 and d.cooldownLeft==0))
    if d.freeAvailable then return prefix..d.freeRemaining.." lượt miễn phí" end
    if d.freeRemaining>0 then return prefix.."chờ "..d.cooldownLeft.." giây" end
    if d.recoveryLeft>0 then return prefix.."hồi sau "..d.recoveryLeft.." giây" end
    return prefix.."hết lượt miễn phí"
end

local function summary(host)
    local raw=host.bridge("takeRecruitment",{},"()Ljava/lang/String;")
    local view=(cjson or require("cjson")).decode(raw)
    assert(view.drawSupported==false and type(view.revision)=="string" and view.revision:match("^%d+$"))
    assert(type(view.configRevision)=="string" and #view.configRevision==64
        and view.configRevision:match("^%x+$") and #view.pools==2)
    local lines={}
    for _,pool in ipairs(view.pools) do
        local id=pool.poolId
        assert((id==1 or id==2) and not lines[id])
        lines[id]=describe(pool)
    end
    return table.concat(lines,"\n")
end

return function(host,notify)
    local function show(text) notify("Chiêu mộ · Chưa hỗ trợ rút",text) end
    local function failed() show("Không đọc được dữ liệu chiêu mộ.") end
    return function()
        host.request("beginRecruitmentRead",{},"()Z",function(status)
            if status=="recruitment_unverified" then return show("Chưa xác minh cấu hình chiêu mộ.") end
            if status=="invalid_session" then return show("Phiên đã hết hạn. Vui lòng đăng nhập lại.") end
            if status~="ok" then return failed() end
            local ok,text=pcall(summary,host)
            if ok then show(text) else failed() end
        end,failed)
    end
end
