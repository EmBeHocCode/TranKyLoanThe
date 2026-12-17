"""Check the gameplay APK and execute its controller adapters using synthetic widgets."""

import argparse
import base64
import hashlib
import json
import os
import re
import time
from pathlib import Path
from zipfile import ZipFile

from lupa.luajit21 import LuaRuntime


LAYOUTS = (
    "UI_head_quicken", "UI_Shop_Buy", "UI_Shop_Panel",
    "UI_Shop_shortcutBuy_choose", "UI_Shop_shortcutBuy_choose_cell",
    "UI_cuplicate_main", "UI_cuplicate_judian",
    "UI_cuplicate_InfoPanel", "UI_cuplicate_InfoPanel_common", "UI_cuplicate_InfoPanel_elite",
    "UI_cuplicate_starReward",
    "UI_cuplicate_choose", "UI_cuplicate_chooseBg", "UI_cuplicate_chooseItem", "UI_cuplicate_fresherReward",
    "UI_heroFormation_main", "UI_heroFormation_mainItem", "UI_heroFormation_choose",
    "UI_heroFormation_chooseItem", "UI_heroFormation_armChooseItem_title", "UI_heroFormation_unionLock",
    "UI_Bag_ItemPanel", "UI_Bag_ItemCell", "UI_Bag_ItemPanel_quality", "UI_Bag_ArmFragmentCell", "UI_Bag_ItemUsePanel",
    "UI_Bag_ItemChoose", "UI_Bag_ItemChooseCell",
    "UI_Bag_fragmentSellPanel","UI_Bag_SellCell","UI_Bag_ChoosePanel",
    "UI_Bag_ItemPanel_oneClick_Tips","UI_Bag_ItemPanel_oneClick_Tips_item",
    "UI_guide_panel", "UI_Guide_Cell",
    "UI_emptyBag_Bg", "UI_emptyBag_Cell", "UI_head_avatarBox", "UI_head_avatarBox_item", "UI_Bag_heroPanel", "UI_Bag_heroCell",
    "UI_main_name", "UI_main_name2", "UI_main_head", "UI_main_resource", "UI_main_bottom", "UI_main_flex", "UI_main_more",
    "UI_Bag_ArmPanel", "UI_Bag_ArmCell", "UI_Bag_heroFragmentCell", "UI_Bag_hecheng",
    "UI_heroDetail_main", "UI_heroDetail_levelUpBg", "UI_heroDetail_progress",
    "UI_heroDetail_detailBg", "UI_heroDetail_attr", "UI_heroDetail_skill", "UI_main_paomadeng",
    "UI_heroDetail_evaluate", "UI_Decompose_MainPanel", "UI_Decompose_ListCell", "UI_Decompose_RefineryPanel",
    "UI_Decompose_Slot5", "UI_Decompose_Slot10", "UI_Decompose_RefinerySelectPanel", "UI_Decompose_RefinerySelectCell",
    "UI_Decompose_more", "UI_Decompose_more_cell",
    "UI_heroDetail_star", "UI_Bag_heroGuidePanel", "UI_Bag_heroGuideCell", "UI_main_tipsMore",
    "UI_Bag_fragment_sweep_panel", "UI_Bag_fragment_sweep_cell", "UI_Bag_fragment_sweep_confirm",
    "UI_heroFormation_hero3", "UI_heroFormation_armChoose", "UI_heroFormation_armChooseItem",
    "UI_heroFormation_hero3_train_cell", "UI_heroFormation_hero3_equip_cell",
    "UI_heroFormation_hero3_list_cell", "UI_heroFormation_hero_union", "UI_heroFormation_unionPop", "UI_heroFormation_unionItem",
    "UI_heroFormation_union_group",
    "UI_lineUp_main", "UI_lineUp_lock",
    "UI_armAndTreasure_main", "UI_current_buy",
    "UI_armAndTreasure_strength", "UI_armAtt_cell", "UI_armAndTreasure_mainItem",
    "UI_armAndTreasure_strength_0",
    "UI_Tips_ArmStrengthCell", "UI_Tips_ArmDesCell",
    "UI_fashion_handbook_gift", "UI_fashion_strength", "UI_current_source", "UI_current_introduction", "UI_bright_book_bg", "UI_bright_book_cell", "UI_bright_book_item",
    "UI_bright_book_attr_info_cell", "UI_bright_book_attr_tips", "UI_bright_book_line_cell",
    "UI_bright_book_slot_cell", "UI_bright_book_gift_all", "UI_bright_book_gift_all_cell",
    "UI_bright_book_gift_info_cell", "UI_bright_book_unlock_gift",
    "UI_activity_commonMenu", "UI_activity_activityCell", "UI_activity_levelGift", "UI_activity_levelGiftCell",
)


def names(node):
    yield node["options"]["name"]
    for child in node.get("children", []):
        yield from names(child)


def verify_attribute_math(assets):
    # Same synthetic factors as AttributeComponentsRespectLuaOrderingAndPreviewBranches.
    root = assets / "assets/scripts/game"
    vm = LuaRuntime()
    vm.execute("module=function() end")
    vm.execute((root / "consts/AttrConst.lua").read_text(encoding="utf-8-sig"))
    vm.execute("AttrConst=_G")
    for file, functions in (("modules/bag/bagItem/BagItemCell", ("checkIsDelay",)),
                            ("modules/hero/HeroUtil", ("getHeroUnionState","getArmUnionState")),
                            ("struct/hero/HeroAttrInfo", ("_calculateUnionAttr",)),
                            ("gamedata/HeroFormationData", ("updateUnionMap",)),
                            ("modules/bag/bagItem/BagItemProxy", ("checkIsExpire",)),
                            ("gamedata/BagData", ("fixedTimeRefreshNoDelay",)),
                            ("modules/heroFormation/AttrCalculateUtil", ("_getAttr", "getFc")),
                            ("struct/hero/HeroInfo", ("_getValue", "getAttr_newHero", "isHaveStrength", "isHaveStar",
                                                      "isHaveProgress", "isHaveWash", "isProgressCost")),
                            ("gamedata/HerosData", ("getProgressHeroNum",)),
                            ("struct/item/ArmItem", ("_calculateAttrBase","_calculateGiftAttr","_clearAttrMap",
                                                    "getProgressMax","getProgressExp","getProgressAdd")),
                            ("struct/hero/ArmInfo", ("_calculateArmsAttr","_addAttr")),
                            ("gamedata/UserData", ("getLevelLimit","getProgressMaxArmRed","addActHeadFrameId")),
                            ("modules/headFrame/HeadFrameProxy", ("getIsCanUseFrame",)),
                            ("dbReader/LevelUpExpReader", ("_getConfigById","getTotalExpByIdAndLevel","getNextLevelNeedExpById")),
                            ("dbReader/EquipLvUpReader", ("getCopper","getTotalCopper")),
                            ("modules/arm/ArmProxy", ("onReinforceResponse","onMultiTimesReinforceResponse"))):
        source = (root / (file + ".lua")).read_text(encoding="utf-8-sig")
        for name in functions:
            vm.execute(re.search(r"^function " + name + r"\(.*?^end\b", source, re.M | re.S)[0])
        if "getFc" in functions:
            vm.execute(re.search(r"^key_list = .*", source, re.M)[0])
    vm.execute("""
        do
            local team={position={1,2},partner={},buddy={}}
            local nextHero={htid=700,record={prototype=501,awake_arm={}},unionInfo={union_hero_map={},union_arm_map={}}}
            local primary={htid=500,record={prototype=500,awake_arm={}},unionInfo={union_hero_map={},union_arm_map={}}}
            g={heroUnionConst={UNION_TYPE_HERO_CONDITION=4},mainData={heroFormationData=team,
                herosData={getHeroInfo=function(_,i) return i==1 and primary or nextHero end}}}
            function team:isFormationPosHaveArm(pos,id) return pos==1 and id==113001,{type=1} end
            updateUnionMap(team)
            assert(team.unionMap[700] and team.unionMap[501] and team.unionMap[500])
            local all={type=1,use_ids={500,501},attributes={{4,5}}}
            local some={type=4,group_user_id=500,condition_ids={501,502},condition_num=1,attributes={{11,500}}}
            local gear={type=2,use_ids={113002,113001},attributes={{1,2},{1,3}}}
            assert(getHeroUnionState({},all) and getHeroUnionState({},some))
            assert(not getHeroUnionState({},some,{[501]=true}))
            assert(getArmUnionState({},gear,1) and not getArmUnionState({},gear,2))
            local log={}
            local hero={formationPos=1,getUnionInfo=function()
                return {union_arm_list={{record=gear,state=true}},
                        union_hero_list={{record=all,state=true},{record=some,state=true}}}
            end}
            local info={heroInfo=hero,_addValue=function(_,k,v) log[#log+1]=k.."="..v end}
            _calculateUnionAttr(info)
            assert(table.concat(log,",")=="1=2,1=3,4=5,11=500")
            hero.formationPos=nil
            _calculateUnionAttr(info)
            assert(#log==4)
            team.position={1}
            updateUnionMap(team)
            assert(not getHeroUnionState({},all) and not getHeroUnionState({},some))
        end
        local midnight=20000*86400-28800
        local now=midnight-1
        g={timeManager={getServerTime=function() return now end},alertSuspend={showAlert=function() end}}
        local lot={time=now,dbItem={delay_day=1},text={expire_time=midnight}}
        local cell={getDelayStr=function() return "fixture" end}
        assert(checkIsDelay(cell,lot) and not checkIsExpire({},lot))
        now=midnight
        assert(not checkIsDelay(cell,lot) and not checkIsExpire({},lot))
        now=midnight+1
        assert(checkIsExpire({},lot))
        local daily={daily_use={[20001]=1}}
        fixedTimeRefreshNoDelay(daily)
        assert(not next(daily.daily_use))
        local material=setmetatable({level=1,exp=0,star_pos=0,star_level=0,evolve_level=0,
            va_use_wash={},htid=500},{__index=_G})
        local roster={heroInfoMap={[1]=material,[2]={htid=501}}}
        assert(getProgressHeroNum(roster,500)==1)
        for key,value in pairs({level=2,exp=1,star_pos=1,star_level=1,evolve_level=1,
                formationPos=1,partnerPos=1,buddyPos=1,va_use_wash={1}}) do
            local old=material[key]
            material[key]=value
            assert(getProgressHeroNum(roster,500)==0,key)
            material[key]=old
        end
        local converted
        local user={vip=0}
        local frame={id=9,avatar_box_class=3,avatar_box_name="fixture",recycle_item={{2,0,4},{4,50001,2}}}
        local proxy={getHeadFrameDbData=function() return {frame} end}
        g={headFrameConst={HEADFRAME_TYPE_VIP=1,HEADFRAME_TYPE_KING=2,HEADFRAME_TYPE_ACTIVITY=3},
            mainData={userdata=user},alertSuspend={showAlert=function() end},
            databaseManager={headFrameReader={getRowById=function(_,id) assert(id==9); return frame end}},
            rewardManager={groupRewardInfoByTb=function() return "fixture" end,
                addRewardsByFixTb=function(_,items) converted=items end}}
        assert(not getIsCanUseFrame(proxy,9))
        addActHeadFrameId(user,9)
        assert(getIsCanUseFrame(proxy,9) and not converted)
        addActHeadFrameId(user,9)
        assert(#user.va_avatar==1 and converted==frame.recycle_item)
        local weights={[1]=2,[4]=0.5}
        g={mainData={heroTitleData={getEquipAttr=function() return 0 end}},
            databaseManager={heroInterfaceReader={getCombatMultiValue=function(_,k) return weights[k] end}}}
        local v={[1]=115.25,[11]=1250,[111]=3,[174]=500,[4]=15}
        local h={level=3,evolve_level=1,record={prototype=500},_getValue=_getValue,
            getAttr=function(_,k) return v[k] or 0 end}
        local fc,attrs=getFc({_getAttr=_getAttr,saveAttr=function() end},h)
        assert(fc==286.078125 and attrs[1]==139 and attrs[4]==15)
        assert(getAttr_newHero(h,1,{base_attrs_map={100},grow_attrs_map={2.5},progress_attrs_map={4.25}})==111)
        assert(_calculateAttrBase({dbItem={attrBaseMap={8},attrGrowMap={2}}},1,3)==12)
        assert(_calculateAttrBase({dbItem={attrBaseMap={8},attrGrowMap={2}}},1,0)==6)
        assert(getLevelLimit({level=7},{12500,1,10})==9 and getLevelLimit({level=3},{15000,1,5})==5)
        local charge
        local reader={getCopper=getCopper,getRowById=function(_,id)
            assert(id==1)
            return {en_lv_0={1},en_lv_1={3},en_lv_2={4},en_lv_3={2},en_lv_4={3}}
        end}
        g.databaseManager.equipLvUpReader=reader
        g.mainData.userdata={delCopper=function(_,n) charge=n end}
        g.guideManager={register=function() end}
        g.noteConst={}
        sendNotification=function() end
        local arm={dbItem={en_id=1},reinforce_level=0,setReinforceLevel=function(self,n) self.reinforce_level=n end,
            addReinforceCost=function(_,n) assert(n==charge) end}
        onMultiTimesReinforceResponse({},{level=3,upLevel=3},nil,arm)
        assert(arm.reinforce_level==3 and charge==8 and charge==getTotalCopper(reader,1,0,3))
        onReinforceResponse({},{level=5,upLevel=2},nil,arm,getCopper(reader,1,3))
        assert(arm.reinforce_level==5 and charge==2)
        -- Isolate ordinary arms. Other systems have no input in this fixture.
        local function none() end
        local function zero() return 0 end
        ipairsByKey=function(t)
            local keys={}
            for k in pairs(t) do keys[#keys+1]=k end
            table.sort(keys)
            local i=0
            return function() i=i+1 if keys[i] then return keys[i],t[keys[i]] end end
        end
        g.databaseManager.herogiftReader={getRowById=function(_,id)
            return {attri_ids=({[1001]={{4,2},{4,3}},[1002]={{4,7}}})[id]}
        end}
        g.mainData.halidomData={getSystemAttr=zero}
        g.mainData.jossData={getAttrMasterPer=zero,getAttr=none}
        local gear={_clearAttrMap=_clearAttrMap,giftMap_strength={[3]=1001,[5]=1002},giftMap_advanced={},
            gift_attrMap={},attrMap={{1,12}},wash_attrMap={},progress_attrMap={},getWashPerAdd=zero,type=2,dbItem={},
            _calculateStarGiftAttr=none,_calculateGoldGiftAttr=none,_calculateColorGoldGiftAttr=none,
            _calculateTrayGoldGiftAttr=none,_calculateGildGoldGiftAttr=none,_calculateIronGoldGiftAttr=none}
        for _,test in ipairs({{2,15},{3,20},{5,27},{2,15}}) do
            gear.reinforce_level=test[1]
            _calculateGiftAttr(gear)
            local info={_addAttr=_addAttr,attrMap={},armingDetail={gear}}
            _calculateArmsAttr(info)
            assert(15+(info.attrMap[4] or 0)==test[2])
        end
        local red={{0,1},{35,2},{45,5}}
        assert(getProgressMaxArmRed({level=35},red)==1 and getProgressMaxArmRed({level=36},red)==2)
        assert(getProgressMaxArmRed({level=45},red)==2 and getProgressMaxArmRed({level=46},red)==5)
        g.mainData.userdata={progressMax_arm=12,progressMax_arm_red=1}
        gear.dbItem={progress_exp_id=3,progress_add={{4,3}},quality=6}
        assert(getProgressMax(gear)==1)
        gear.dbItem.quality=4
        assert(getProgressMax(gear)==12)
        local curve={}
        for i=0,11 do curve["exp_"..i]=10 end
        g.databaseManager.levelUpExpReader={getTotalExpByIdAndLevel=getTotalExpByIdAndLevel,
            getNextLevelNeedExpById=getNextLevelNeedExpById,_getConfigById=_getConfigById,
            getRowById=function(_,id) assert(id==3) return curve end}
        gear.reinforce_level=5
        gear.giftMap_advanced={[1]=1002}
        for _,test in ipairs({{0,0,27},{1,10,37},{11,115,67},{12,120,70}}) do
            gear.progress_level,gear.progress_exp=test[1],test[2]
            local level,offset,cost=getProgressExp(gear)
            assert(level==test[1] and offset==test[2]%10 and cost==(level==12 and 0 or 10))
            gear.progress_attrMap=getProgressAdd(gear,level)
            _calculateGiftAttr(gear)
            local info={_addAttr=_addAttr,attrMap={},armingDetail={gear}}
            _calculateArmsAttr(info)
            assert(15+info.attrMap[4]==test[3])
        end
    """)


def verify_stage_quotes(assets):
    """Compare the same synthetic inputs used by the .NET regression against isolated original callbacks."""
    root=assets / "assets/scripts/game/modules/copy"
    samples=Path(__file__).resolve().parents[1]/"Server/tests/GameServer.RegressionTests/Fixtures/campaign-cost.fixture.json"
    fixture=json.loads(samples.read_bytes())
    cases=fixture["cases"]
    vm=LuaRuntime(unpack_returned_tuples=True)
    for file,methods in (("CopyProxy",("reduceFailedExecution","_reduceExecution")),
                         ("copyInfo/CopyInfo",("_checkFightByNum","_sweep10","_sweepByNum","_quickSweep")),
                         ("copyInfo/BaseCopyInfoSprite",("_refreshAddTimes",))):
        source=(root/(file+".lua")).read_text(encoding="utf-8-sig")
        for name in methods:
            vm.execute(re.search(r"^function "+name+r"\(.*?^end\b",source,re.S|re.M)[0])
    read=vm.execute("""
        return function(cost,entry,balance,left,stars)
            local dto={executionSpendFailed=entry,executionSpendSuccess=cost,chanllengeTimesLimit=99}
            local paid,denied,label
            function lang(key) return key=="shen_49" and "%d" or key end
            local node={setVisible=function() end,setText=function() end,
                setTitleText=function(_,value) label=tonumber(value) end}
            proxy={getCopyLessTimes=function() return left end,getCopyStarNum=function() return stars end,
                getExecution=function() return balance end}
            local state={_proxy=proxy,_copyDto=dto,_reduceExecution=_reduceExecution,
                _lessNumLbl=node,_lessNumTitleLbl=node,_sweep10Btn=node,_buyNumBtn=node,_resetBuyNumLbl=function() end}
            g={mainData={userdata={delExecution=function(_,n) paid=n end}},
                databaseManager={copyReader={getCopyInfoById=function() return dto end}},
                moduleManager={open=function() denied=true end},panelNameConst={},alertSuspend={showAlert=function() end},
                priceTypeConst={},spendManager={checkIsEnoughByInfo=function() return true,balance end}}
            reduceFailedExecution(state)
            _checkFightByNum(state,1)
            _refreshAddTimes(state)
            return paid,not denied,label
        end
    """)
    for case in cases:
        assert read(*case[:5])==(case[1],case[5],case[6]),case
    print("Campaign entry cost, affordability and sweep labels:",len(cases),"LuaJIT cases")
    # Stop at the original dispatch boundary. No network and no fabricated drops.
    sweep=vm.execute("""
        return function(stars,batch,single,quick,balance,stock)
            local result
            local levels={[46]=batch,[45]=single,[288]=quick}
            local function gate(_,node)
                if levels[node]>1 then result="level_locked:"..levels[node]; return false end
                return true
            end
            local function blocked() result="insufficient_execution" end
            local function dispatch() result="drops_unverified" end
            function lang(key) return key end
            CopyQuickSweepTipsPanel={isNeedTips=function() return false end}
            g={openSwitchConst={NODE_45=45,NODE_46=46,NODE_288=288},
                mainData={openSwitchData={isAlreadyOpen=gate},bagData={getNumByTempId=function(_,id)
                    assert(id==10010); return stock end}},
                databaseManager={currentConfigReader={getSweepItemId=function() return 10010 end},
                    vipReader={getMultiSweepVipLevel=function() return 999 end}},
                panelNameConst={},moduleManager={open=blocked},priceTypeConst={},
                alertSuspend={showAlert=function(_,key)
                    result=assert(({shen_50="three_stars_required",shen_52="ticket_missing",
                        shen_157="insufficient_execution"})[key])
                end},spendManager={checkIsEnoughByInfo=function() return true,balance end}}
            local state={_copyDto={executionSpendSuccess=5},_checkFightByNum=_checkFightByNum,
                _sweepByNum=_sweepByNum,_startQuickSweepLoop=dispatch,
                _proxy={getCopyLessTimes=function() return 98 end,getCopyStarNum=function() return stars end,
                    getExecution=function() return balance end,fightSweep=function(_,n,cb,hide,multi)
                        assert(n==1 and multi==true); dispatch()
                    end}}
            _sweep10(state)
            local first=assert(result)
            result=nil
            _quickSweep(state)
            return first,assert(result)
        end
    """)
    for case in fixture["sweepCases"]:
        assert sweep(*case[:6])==tuple(case[6:]),case
    print("Campaign sweep and quick sweep gate order:",len(fixture["sweepCases"]),"LuaJIT pairs")
    verify_campaign_refresh(assets / "assets/scripts",fixture["refreshCases"])


def verify_campaign_refresh(scripts,cases):
    # TimeUtil uses the Lua process timezone. Scope UTC+8 to the WSL verifier.
    previous=os.environ.get("TZ")
    try:
        os.environ["TZ"]="Etc/GMT-8"
        time.tzset()
        vm=LuaRuntime(unpack_returned_tuples=True)
        config=(scripts/"config/Config.lua").read_text(encoding="utf-8-sig")
        start=int(re.search(r"^startSecondPerDay\s*=\s*(\d+)\s*$",config,re.M)[1])
        assert start==0 and vm.eval('os.date("%z",0)')=="+0800"
        for file,names in (("utils/TimeUtil",("getDateByTime","getTimeByDate","getToday0AmTimeStamp")),
                           ("game/manager/TimeManager",("getNextRefreshTime",)),
                           ("game/gamedata/CopyData",("_reInitCopyInfo","getCopyInfoDto"))):
            source=(scripts/(file+".lua")).read_text(encoding="utf-8-sig")
            for name in names:
                vm.execute(re.search(r"^function "+name+r"\(.*?^end\b",source,re.S|re.M)[0])
        refresh=vm.execute("""
            return function(now,limit,stars,offset)
                g={config={startSecondPerDay=offset},timeUtil={getDateByTime=getDateByTime,
                    getTimeByDate=getTimeByDate,getToday0AmTimeStamp=getToday0AmTimeStamp},
                    databaseManager={copyReader={getCopyInfoById=function() return {chanllengeTimesLimit=limit} end}}}
                local manager={getServerTime=function() return now end}
                local copy={_copyList={}}
                CopyInfoDto={new=function() return {} end}
                local info=getCopyInfoDto(copy,102)
                assert(info.canDefeatNum==limit and info.resetNum==0)
                info.starNum,info.resetNum,info.canDefeatNum=stars,2,0
                _reInitCopyInfo(copy)
                return now+getNextRefreshTime(manager),info.canDefeatNum,info.resetNum,info.starNum
            end
        """)
        for now,boundary,limit,stars in cases:
            assert refresh(now,limit,stars,start)==(boundary,limit,0,stars),now
        print("Campaign daily boundary, initial quota and stars:",len(cases),"LuaJIT cases")
    finally:
        if previous is None:
            os.environ.pop("TZ",None)
        else:
            os.environ["TZ"]=previous
        time.tzset()


def verify_box_callbacks(assets):
    """Run the reference claim callbacks with an in-memory transport only."""
    vm = LuaRuntime()
    source = (assets / "assets/scripts/game/modules/copy/CopyProxy.lua").read_text(encoding="utf-8-sig")
    for name in ("fetchFresherReward", "onGetRewardItem", "onFetchFresherReward"):
        vm.execute(re.search(r"^function " + name + r"\(.*?^end\b", source, re.S | re.M)[0])
    vm.execute("""
        local count, calls, subscribed, alert = 2, {}, nil, false
        local data={fresherRewardIndex=1,getPassCopyNum=function() return count end}
        local actor=setmetatable({},{__index=_G})
        function lang(key) return key end
        function regNotification(_,fn,self) assert(self==actor); subscribed=fn end
        function removeNotification(_,self) assert(self==actor); subscribed=nil end
        function sendNotification(key) assert(key=="changed") end
        CopyConsts={COPY_GET_FRESHER_REWARD="changed"}
        g={mainData={copyData=data},noteConst={BAG_DATA_CHANGE="bag"},
            netConst={CS_COPY_FETCH_FRESHER_REWARD="claim",CS_SHOP_USE="use"},
            alertSuspend={showAlert=function() alert=true end},
            loadingManager={showDataLoading=function() end},
            databaseManager={currentConfigReader={getRowById=function()
                return {copy_fresher_reward={{3,20001,1}}}
            end}},
            network={sendMsg=function(_,key,cb,args) calls[#calls+1]={key,cb,args} end}}
        actor:fetchFresherReward()
        assert(alert and #calls==0 and not subscribed)
        count=3
        actor:fetchFresherReward()
        assert(#calls==1 and calls[1][1]=="claim" and subscribed and data.fresherRewardIndex==1)
        calls[1][2]({})
        assert(data.fresherRewardIndex==2)
        subscribed(actor)
        assert(not subscribed and #calls==2 and calls[2][1]=="use")
        assert(calls[2][3][1]==20001 and calls[2][3][2]==1)
    """)


def verify_campaign(assets, path):
    """Compare sanitized loopback responses against the local 1.4.4199 readers."""
    root = assets / "assets/scripts/game"
    fixture = json.loads(path.read_bytes())
    assert fixture["cases"]
    vm = LuaRuntime()
    for source, methods in (
        ("gamedata/CopyData", """
            parseCopyInfo checkCopyChapterHasOpen checkCopyChapterIsFinished checkCopyChapterLevelLimit
            checkCopyChapterFcLimit checkCopyHasOpen getPassCopyNum getCopyInfoDto getChapterInfoDtoById
            _caleAllNextCopy caleNextCopyByCopyId _checkOpenNextChapter openChapter _getOrCreateChapterInfo"""),
        ("modules/copy/copyPanel/CopyInfoDataController", "_initChapterData"),
        ("modules/copy/copySelectPanel/CopySelectPanel", "addData2RewardImg"),
    ):
        text = (root / (source + ".lua")).read_text(encoding="utf-8-sig")
        for method in methods.split():
            code = re.search(r"^function " + method + r"\s*\(.*?^end\b", text, re.S | re.M)
            assert code, method
            vm.execute(code[0])
    check = vm.execute("""
        CopyConst={COPY_TYPE_1=1,COPY_TYPE_2=2}
        CopyChapterInfoDto={new=function() return {copyIds={},copyIdMap={}} end}
        CopyInfoDto={new=function() return {} end}
        BitArray={new=function() return {setDecimal2BitArray=function() end} end}
        return function(rules,case)
            local chapters,stages,rewards={},{},{}
            for _,c in ipairs(rules.chapters) do
                local ids={}
                for i,s in ipairs(c.stages) do
                    ids[i]=s.id
                    stages[s.id]={chapterId=c.id,id=s.id,openCopyIds=s.opens or {},chanllengeTimesLimit=s.limit}
                end
                chapters[c.id]={copyType=c.kind,copyIds=ids,level_limit=c.level,fc_require=c.peakForce,
                    requireChapters=c.requires,openChapters=c.opens or {}}
            end
            for i,m in ipairs(rules.milestones or {}) do rewards[i]={m.chapters,m.itemId,m.icon} end
            local v=case.response
            assert(v.status=="ok" and #v.chapters==#rules.chapters)
            local data=setmetatable({},{__index=_G})
            g={mainData={copyData=data,userdata={level=v.level,fight_force_max=case.force}},
                databaseManager={
                    copyChapterReader={getCopyChapterInfoById=function(_,id) return assert(chapters[id]) end},
                    copyReader={getCopyInfoById=function(_,id) return assert(stages[id]) end},
                    currentConfigReader={getRowById=function() return {copy_fresher_reward=rewards} end}},
                resPathConst={GameImage=""}}
            for kind=1,2 do
                local rows={}
                for id,n in pairs(case.passed) do
                    if chapters[tonumber(id)].copyType==kind then
                        rows[id]={star=0,prize=0,box_reward_num=0,pass_strongh=n}
                    end
                end
                data:parseCopyInfo({copyData=rows,fresherRewardIndex=case.claimed or 0},kind)
            end
            assert(data:getPassCopyNum()==v.completed,"completed")
            for _,c in ipairs(v.chapters) do
                assert(data:checkCopyChapterHasOpen(c.id)==c.open,"chapter "..c.id)
                local info=data:getChapterInfoDtoById(c.id)
                assert((info and info.passStronghNum or 0)==c.passed,"passed "..c.id)
                if info then _initChapterData({_chapterIdMap={}},{va_copy=case.counters},c.id) end
                for _,s in ipairs(c.stages) do
                    assert(data:checkCopyHasOpen(s.id)==s.open,"stage "..s.id)
                    local left
                    if case.counters[tostring(s.id)] then left=data:getCopyInfoDto(s.id).canDefeatNum end
                    assert(left==s.remaining,"counter "..s.id)
                end
            end
            local noop=function() end
            local widget={setVisible=noop,loadTextureNormal=noop,setPercent=noop,
                setText=function(self,value) self.progress=value end}
            addData2RewardImg({_boxBtn=widget,_jinduLab=widget,_jinduProg=widget,_fresherRewardBgImg=widget,
                fresherRewardUpArm=widget,fresherRewardDownArm=widget})
            local m=v.milestone
            assert(widget.progress==(m and (m.current.."/"..m.total) or nil),"milestone")
        end
    """)
    for case in fixture["cases"]:
        check(vm.table_from(fixture["rules"], recursive=True), vm.table_from(case, recursive=True))
    print(json.dumps({"campaign_lua_matches": len(fixture["cases"])}))


def verify_menu(apk, assets, folder):
    """Feed numeric levelUnlocks responses to the packaged Lua list selectors."""
    from content import SOURCES
    export=json.loads((assets/SOURCES["runtimeUnlockExport"]).read_bytes())
    nodes={n["id"]:{k:n.get(k) for k in ("require_lv","require_strongh_id","vip")}
           for n in export["function_node"]}
    groups={g["id"]:{k:v for k,v in g.items() if re.fullmatch("button_(number|[0-9]+)",k)}
            for g in export["function_button"]}
    vm=LuaRuntime()
    with ZipFile(apk) as archive:
        for name in ("client_data","controller","content_manifest","lobby_menu","controllers/index",
                     "controllers/MainMenuProxy","controllers/MainMenu","controllers/FuncMenuProxy"):
            vm.execute('package.preload["scripts/'+name+'"]=assert(loadstring(...))',
                       archive.read("assets/scripts/"+name+".lua").decode("utf8"))
    check=vm.execute("""
        local data=require("scripts/client_data")
        local controls=require("scripts/controller")()("MainMenu")
        ccp=function(x,y) return {x=x,y=y} end
        return function(nodes,groups,state)
            data.row=function(db,_,id)
                if db=="function_node" then return assert(nodes[id]) end
                assert(db=="function_button")
                return assert(groups[id])
            end
            local selector=require("scripts/lobby_menu")({level=state.level,levelUnlocks=state})
            assert(selector.refresh(),"stale profile or APK revision")
            for id,row in pairs(nodes) do
                local level=tonumber(row.require_lv)
                if level and level>0 and not tonumber(row.require_strongh_id) and not tonumber(row.vip) then
                    assert(selector.gate(id)==(state.level>=level),"level gate "..id)
                else
                    assert(selector.gate(id)==nil,"non-level gate "..id)
                end
            end
            local seen={}
            controls.initRightBtn({proxy=selector.proxy,initMenuBtn=function(_,entry,point)
                assert(point.y==10 and not seen[point.x],"overlap")
                seen[point.x]=true
                seen[entry[3]]=true
            end})
            local castle=selector.gate(133)
            assert((seen.huangcheng==true)==castle and (seen.tianming==true)~=castle)
            local draw=selector.entries(4)[1]
            local children=selector.entries(10)
            assert(draw[3]=="chouka" and draw[7]==50 and tonumber(draw[2])==42)
            assert(selector.secondary(draw)==(state.level>=50))
            assert(#children==2 and children[1][3]=="jiuguan" and children[1][2]==draw[2])
            assert(children[2][3]=="hongjiang" and children[2][4]==83 and tonumber(children[2][2])==109)
            for _,group in ipairs({5,7}) do
                for _,entry in ipairs(selector.entries(group)) do assert(entry[7]<=state.level) end
            end
            return castle
        end
    """)
    samples=sorted(folder.glob("gates-*.json"))
    assert samples
    for sample in samples:
        state=json.loads(sample.read_bytes())
        assert set(state)=={"revision","level","open"} and type(state["level"]) is int
        assert state["open"]==sorted(set(state["open"])) and set(state["open"])<=nodes.keys()
        castle=check(vm.table_from(nodes,recursive=True),vm.table_from(groups,recursive=True),
                     vm.table_from(state,recursive=True))
        print(f"Lua HUD level={state['level']} gates={len(nodes)} castle={castle}")


def verify_recruitment(assets, projection, data_source):
    fixture=Path(__file__).resolve().parents[1]/"Server/tests/GameServer.RegressionTests/Fixtures/recruitment.fixture.json"
    samples=json.loads(fixture.read_bytes())
    assert samples["origin"]=="fixture"
    vm=LuaRuntime(unpack_returned_tuples=True)
    scripts=assets/"assets/scripts/game"
    for file,functions in [
            ("dbReader/VipReader",["getFreeRaffleCdRelease","getRaffleFreeLimitById","getOpenFirstTenGodDiscount"]),
            ("dbReader/RaffleReader",["getRecoveryType","getFreeRaffleCD","getFreeRaffleRecovery","getBaseCount","getCountdrop",
                "getRaffleCostItem","getMultiRaffleCostItem","getRaffleSpecailItem","getMultiRaffleCostSpecialItem",
                "getFirstMultiRaffleSpecialItem"]),
            ("gamedata/BagData",["getNumByTempId"]),
            ("gamedata/RaffleData",["setRaffleInfo","getFreeTimes","getFreeLimitTimesById","getRaffleFreeTimeCD",
                                    "getRaffleFreeRecoveryTime","getIsFree","getIsRecovery","getFirstTenRaffle"]),
            ("modules/raffle/RaffleProxy",["getLeftHighTimes","resetCostTipsById"])]:
        source=(scripts/(file+".lua")).read_text(encoding="utf-8-sig")
        for name in functions:
            vm.execute(re.search(r"^function "+name+r"\s*\(.*?^end\b",source,re.S|re.M)[0])
    constants=(scripts/"consts/RaffleConst.lua").read_text(encoding="utf-8-sig")
    vm.globals().RaffleConst=vm.table_from({key:int(value) for key,value in re.findall(
        r"^(RAFFLE_\w+_ID)\s*=\s*(\d+)",constants,re.M)})
    for key,value in re.findall(r'^(RAFFLE_(?:SIGNAL|MULTILE))\s*=\s*"(\w+)"',constants,re.M):
        vm.globals().RaffleConst[key]=value
    vm.execute(re.search(r"^local function fields\(.*?^end\b",data_source,re.M|re.S)[0].removeprefix("local "))
    for name in ("number","recruitment"):
        vm.execute(re.search(r"^local function "+name+r"\(.*?^end\b",projection,re.M|re.S)[0].removeprefix("local "))
    run=vm.execute("""
        local data={fields=fields,ids=function() return {1000} end}
        local rows={
            {free_raffle_cd="12",free_raffle_recovery="0",multi_raffle_number="5",base_count="1",count_drop="3|7,10|8"},
            {free_raffle_cd="2",free_raffle_recovery="20",multi_raffle_number="10",base_count="0",count_drop="10|8~3|7"}}
        local method="array"
        rows[1].raffle_item,rows[1].multi_raffle_item="10010|1","10010|5"
        rows[1].raffle_cost_token,rows[1].multi_raffle_cost_token="",""
        rows[2].raffle_item,rows[2].multi_raffle_item="10012|1","10012|10"
        rows[2].raffle_cost_token,rows[2].multi_raffle_cost_token="7|10014|2","7|10014|20"
        rows[2].first_ten_token="7|10015|8"
        function data.row(db,t,id,types)
            if db=="vip" then
                types.raffle_free_limit="array2"
                return {raffle_free_limit="1|3,2|2",free_raffle_cd_release="3",open_first_pick="1"}
            end
            assert(db=="raffle" and t=="raffle")
            types.count_drop=method
            for field in pairs(rows[id]) do if field~="count_drop" then types[field]="array2" end end
            return rows[id]
        end
        local projection=recruitment(data)
        rows[2].free_raffle_cd,rows[2].free_raffle_recovery="",""
        local empty=recruitment(data).pools[2]
        assert(empty.cooldown==0 and empty.recovery==0)
        rows[2].free_raffle_cd=nil
        assert(not pcall(recruitment,data))
        rows[2].free_raffle_cd,rows[2].free_raffle_recovery="2","20"
        rows[2].multi_raffle_item="10012|10,10010|1"
        assert(#recruitment(data).costs==1)
        rows[2].multi_raffle_item="10012|10"
        method="unknown"
        assert(not pcall(recruitment,data))
        method="array"
        rows[1].count_drop="3|7,3|8"
        assert(not pcall(recruitment,data))
        local reader=setmetatable({},{__index=_G})
        function reader:getRowById(id)
            local pool=projection.pools[id]
            if not pool then return {} end
            local drop={}
            for i,n in ipairs(pool.intervals) do drop[i]={n,1} end
            local result={count_drop=drop,free_raffle_cd=pool.cooldown,free_raffle_recovery=pool.recovery,base_count=pool.baseCount}
            for field,raw in pairs(rows[id]) do
                if field~="count_drop" and raw:find("|",1,true) then result[field]={fields(raw,"|")} end
            end
            return result
        end
        function reader:getValueByVipAndKey(level,key)
            assert(level==0)
            if key=="free_raffle_cd_release" then return projection.cooldownReduction end
            if key=="open_first_pick" then return 1 end
            assert(key=="raffle_free_limit")
            return {{1,projection.pools[1].freeLimit},{2,projection.pools[2].freeLimit}}
        end
        g={mainData={userdata={vip=0},openSwitchData={isAlreadyOpen=function() return false end}},
           openSwitchConst={},timeManager={},databaseManager={vipReader=reader,raffleReader=reader},
           qualityColourConst={getColourByQualityId=function(n) return n end}}
        lang,ccc3=function(s) return s end,function(n) return n end
        local state=setmetatable({initCdTimer=function() end,initRecoveryTimer=function() end},{__index=_G})
        g.mainData.raffleData=state
        TemplateItem={new=function() return {getDBTable=function() return {} end} end}
        local function prices(id,a,b,c,d)
            local bag={tempNums={},getNumByTempId=getNumByTempId}
            for tid,count in pairs({[10010]=a,[10012]=b,[10014]=c,[10015]=d}) do
                bag.tempNums[tid]={{num=count}}
            end
            g.mainData.bagData=bag
            local function hints(first)
                state._is_have_ten_god=first
                local tips=resetCostTipsById({_cost_items={}},id)
                return tips[RaffleConst.RAFFLE_SIGNAL],tips[RaffleConst.RAFFLE_MULTILE]
            end
            local single,multi=hints(false)
            local _,first=hints(true)
            local function enough(hint) return not (hint.less_item or hint.less_token) and 1 or 0 end
            return single.cost_itemtype,single.cost,enough(single),multi.cost_itemtype,multi.cost,enough(multi),
                first.cost_itemtype==10015 and enough(first) or 0
        end
        return function(id,used,last,recovery,draws,now)
            g.timeManager.getServerTime=function() return now end
            state:setRaffleInfo({raffle={primary_free_num=used,senior_free_num=used,
                primary_free_time=last,senior_free_time=last,primary_get_free_time=recovery,senior_get_free_time=recovery,
                primary_raffle_num=draws,senior_raffle_num=draws}})
            local free,cd,seconds=state:getIsFree(id)
            local recovering,wait=state:getIsRecovery(id)
            local left,_,quality=state:getLeftHighTimes(id)
            assert(cd==(seconds>0) and recovering==(wait>0))
            return state:getFreeTimes(id),free and 1 or 0,seconds,wait,left,quality
        end,projection,prices
    """)
    evaluate,projection,prices=run
    def plain(value):
        if not hasattr(value,"items"):
            return value
        if len(value)>0:
            return [plain(value[i]) for i in range(1,len(value)+1)]
        return {k:plain(v) for k,v in value.items()}
    assert plain(projection)==dict(samples["recruitment"],costs=samples["costs"])
    for case in samples["priceCases"]:
        assert prices(*case[:5])==tuple(case[5:]),case
    print("Recruitment display materials and first multi discount:",len(samples["priceCases"]),"LuaJIT cases")
    for case in samples["cases"]:
        assert evaluate(*case[:6])==tuple(case[6:]),case
    print("Recruitment projection and display counters:",len(samples["cases"]),"LuaJIT cases")


def verify_widget_return(archive):
    # Native addNode rejects a second result passed as zOrder by a trailing
    # getUIByName call. Exercise the packaged function, not a replacement.
    entry=archive.read("assets/scripts/entry.lua").decode("utf8")
    start=entry.index("local function loadLayout(name)")
    end=entry.index("local function startBackground",start)
    LuaRuntime().execute("""
        local parent={}
        local GUIReader={shareReader=function(s) return s end,widgetFromJsonFile=function() return {} end}
        local function findWidget(_,key) if key=="Image_bg" then return parent end end
        """ + entry[start:end] + """
        local panel=loadLayout("UI_fashion_main")
        local function effect(node,zOrder) assert(node==parent and zOrder==nil) end
        effect(panel:getUIByName("Image_bg"))
        assert(not pcall(panel.getUIByName,panel,"missing"))
    """)


def verify_treasure_guide(sources):
    """Run the packaged roster validation, tap handler and balance label with delayed reads."""
    src, guide = sources["formation_controls"], sources["material_guide"]
    configure = src[src.index("local function configure(snapshot, roster)"):src.index("local selectCandidates=")]
    taps = src[src.index("local readingTreasure,"):src.index("local levelQuote,levelPending")]
    balance = guide[guide.index("local unknown=stock.unknownBalance"):guide.index("if args.fixNum==-1")]
    label = guide[guide.index("state.lb_have:setText("):guide.index("state:_setItemId(not hero")]
    vm = LuaRuntime()
    vm.globals().vi = vm.execute(sources["vi_VN"])
    vm.execute("""
    package.loaded["scripts/vi_VN"]=vi
    local function run(mode,kind)
        local reads,pending,notices,shown=0,nil,0,0
        local host,environment={},{}
        local panel,levelRequest,generation={},1,1
        local chooser,sourceGuide,infoOnly,snapshot=panel
        local profile={uid=12,revision=11,utid=71}
        local hero={id="31",templateId=71,evolve=0,level=7,isMain=true,slot=1,attributes={ownerRevision="10"}}
        local roster={hero}
        local board={revision="11",slots={}}
        for i=1,6 do board.slots[i]={slot=i,unlocked=i==1,requiredLevel=1} end
        board.slots[1].heroId=hero.id
        local fresh={id="31",templateId=71,evolveStep=0,level=7,isMain=true,slot=1,attributes={ownerRevision="11"}}
        local inventory={revision="11",equipment={{templateId=100001},{templateId=100001,heroId="31"}}}
        if mode=="same" then hero.attributes.ownerRevision="11" end
        local function describeHero() return "fixture" end
        local function syncProfile() return mode~="wrongOwner" end
        local function message() notices=notices+1 end
        local function decode(key)
            return assert(({ownedAssets=inventory,formationBoard=board,roster={heroes={fresh}}})[key])
        end
        function host.request(key,args,sig,done)
            assert(not pending and #args==0 and sig=="()Z")
            reads=reads+1
            assert(key==(reads==2 and "beginFormationRead" or "beginAssetsRead"),key)
            pending=done
        end
        local function finish()
            local done=assert(pending)
            pending=nil
            done("ok")
        end
        local function showGuide(route,args,stock)
            assert(route=="bagGuidePanel" and stock.table==kind and stock.kind=="item")
            local row,info,hero,inline,stack={name="fixture"},{},false,false,nil
            local state={lb_have={setText=function(_,text)
                if kind=="item_arm" then assert(text=="1") -- exclude worn gear
                else assert(stock.owned==nil and text==vi.heroGuideUnknown and text~="0" and text~="") end
                shown=shown+1
            end}}
    """ + balance + label + """
        end
    """ + configure + taps + """
        local function tap()
            local id=({item_arm=100001,item_treasure=180001,item_jewel=300001})[kind]
            environment.awakeGuide.open("bagGuidePanel",{data=id,type="item"},kind)
        end
        tap();tap()
        assert(reads==1 and shown==0)
        finish()
        if mode=="same" then assert(reads==1 and shown==1 and notices==0);return end
        assert(reads==2 and shown==0)
        if mode=="back" then chooser=nil
        elseif mode=="tab" then levelRequest=2
        elseif mode=="account" then profile.uid=13
        elseif mode=="scene" then generation=2
        elseif mode=="changedAgain" then board.revision="12"
        elseif mode=="replacement" then fresh.id="32";board.slots[1].heroId="32"
        elseif mode=="changedLevel" then fresh.level=8 end
        finish()
        assert(not pending and reads==2)
        if mode=="retry" then
            assert(shown==1 and notices==0)
            tap();finish()
            assert(reads==3 and shown==2 and notices==0 and not pending)
        elseif mode=="back" or mode=="tab" or mode=="account" or mode=="scene" then
            assert(shown==0 and notices==0)
        else assert(shown==0 and notices==1,mode) end
    end
    for _,kind in ipairs({"item_arm","item_treasure","item_jewel"}) do
        run("same",kind);run("retry",kind)
    end
    for _,mode in ipairs({"back","tab","account","scene","changedAgain","replacement","changedLevel","wrongOwner"}) do
        run(mode,"item_treasure")
    end
    """)
    print("Treasure guide: 14 LuaJIT cases for revision, dismissal, owner, worn arms and unverified balances")


def verify_hero_branches(sources, layouts):
    """Exercise the APK's hero branches in an isolated VM, with no mutation bridge."""
    vm = LuaRuntime()
    vm.globals().layouts = vm.table_from({name: vm.table_from(dict(keys.items())) for name, keys in layouts.items()})
    for name, source in sources.items():
        vm.execute(f'package.preload["scripts/{name}"] = assert(loadstring(...))', source)
    # Reuse the shared widget factory, rich text and layout lookup. Leave the
    # other suites' state, controllers, clock and request history untouched.
    suite = Path(__file__).with_suffix(".lua").read_text(encoding="utf-8")
    widget = suite[:suite.index("local nativeRow=data.row")]
    layout_end = suite.index("\nend\n", suite.index("local function layout(name)")) + len("\nend\n")
    ui = suite[suite.index("g = {soundConst ="):layout_end]
    vm.execute(widget + ui + r"""
    local strings=require("scripts/vi_VN")
    local clock,pending=200
    os.time=function() return clock end
    TOUCH_EVENT_BEGAN,TOUCH_EVENT_ENDED,CHECKBOX_STATE_EVENT_SELECTED=0,2,0
    CCPoint,ImageView,Button=ccp,Layout,Layout
    CCDirector={sharedDirector=function() return {getScheduler=function()
        return {getTimeScale=function() return 2 end} end} end}
    CCArray={create=function() return {addObject=table.insert} end}
    CCSequence.create=function() return function() end end
    CCFadeTo={create=function() return function() end end}
    CCArmature={create=function(_,key)
        local node=widget()
        function node:getAnimation() return {play=function(_,name) assert(name==key) end} end
        return node
    end}
    local baseLayout,saleCells=layout,{}
    layout=function(name)
        local view=baseLayout(name)
        if name=="UI_Bag_SellCell" then saleCells[#saleCells+1]=view end
        local get=view.getUIByName
        function view:getUIByName(key)
            local w=get(self,key)
            -- These buttons start visible and touchable in UI_Decompose_ListCell.
            if name=="UI_Decompose_ListCell" and w.visible==nil and
                (key=="Button_hero" or key=="Button_treasureReborn" or key=="Button_treasureCompose") then
                w.visible,w.touch=true,true
            end
            function w:addEventListenerCheckBox(cb) self.check=cb end
            function w:setTitleOffsetY(y) self.offset=y end
            return w
        end
        return view
    end
    local bag={revision="42",configRevision=string.rep("a",64),
        fragments={{kind="hero",templateId=50001,targetId=501,required=10,quantity="4"}}}
    local campaign
    local host={loading={busy=function() return false end},armature=function() end,playEffect=function() end,
        log=function(why) assert(why=="Hero recycle gate 51: missing chapter link or profile",why) end,
        request=function(name,_,sig,done)
            assert(name=="beginAssetsRead" and sig=="()Z" and not pending,name)
            requests[#requests+1]=name
            pending=done
        end,
        bridge=function(name)
            if name=="ownedAssets" then return bag end
            assert(name=="campaignProgress",name)
            return campaign
        end}
    local function finish()
        local done=assert(pending)
        pending=nil
        done("ok")
    end
    local function notify(_,text) notices[#notices+1]=text end
    local function active() return true end
    local profile={level=10,execution_server_time=1000,execution_observed_at=clock}
    local parent=layout("UI_Bag_heroPanel")
    data.row=function(_,kind,id)
        if kind=="item_soul" and id==50001 then
            return {name="Shard",composit_hero_id="501",quality="5",small_pic="hero/test",
                strongh_link="101|102|103|104",strongh_link_normal="101|102|103",hero_refinery_reward="15|0|5"}
        elseif kind=="hero" and id==501 then return {country="1",frag_count="10"}
        elseif kind=="current_config" then return {sell_item_limit="2"}
        elseif kind=="function_node" then return {require_lv=id==49 and "10" or "99"}
        elseif kind=="hero_aura" and (id==1 or id==2) then
            return {id=id,name="Aura "..id,des="Bonus",condition_ids="501|602",condition_num=tostring(id)}
        end
        error(kind.."/"..tostring(id))
    end
    do
        local vi=strings.heroSweep
        local open,back,shown=require("scripts/hero_fragment_sweep")(host,parent,layout,active,notify,profile)
        open(); finish()
        local panel=opened.UI_Bag_fragment_sweep_panel
        panel.events.Button_sweep()
        assert(notices[#notices]==vi.need and not opened.UI_Bag_fragment_sweep_confirm)
        local cell=opened.UI_Bag_fragment_sweep_cell
        cell.events.Panel_36()
        local function change(box,on)
            box:setSelectedState(on)
            box.check(box,on and CHECKBOX_STATE_EVENT_SELECTED or 1)
        end
        local function confirm()
            panel.events.Button_sweep()
            local view=assert(opened.UI_Bag_fragment_sweep_confirm)
            assert(not view.root.removed and view.widgets.Label_saoDang.text==vi.confirm.title)
            return view,view.widgets
        end
        local dialog,w=confirm()
        assert(w.Label_number2.text==vi.confirm.unknown)
        dialog.events.Button_confirm()
        assert(notices[#notices]==vi.confirm.missing)
        change(w.CheckBox_open1,true); change(w.CheckBox_open2,true)
        cell.events.Panel_36()
        assert(panel.widgets.Label_num.text=="1")
        assert(back() and dialog.root.removed and not panel.root.removed)
        change(w.CheckBox_open1,false)
        local stages={{id=101,stars=3,open=true,limit=10,remaining=3},{id=102,stars=2,open=true,limit=10,remaining=10},
            {id=103,open=false},{id=104,open=true,stars=3,limit=4,remaining=2}}
        campaign={status="ok",revision="42",configRevision="test",level=10,serverTime=1000,
            attemptsValidUntil=1200,chapters={{stages=stages}}}
        dialog,w=confirm()
        assert(w.CheckBox_open1.selected and w.CheckBox_open2.selected and not w.CheckBox_open3.selected)
        assert(w.Label_number2.text=="3/10")
        change(w.CheckBox_open3,true)
        assert(w.Label_number2.text=="5/14")
        dialog.events.Button_confirm()
        assert(notices[#notices]==vi.unavailable)
        change(w.CheckBox_open3,false)
        stages[1].remaining=0
        dialog.events.Button_confirm()
        assert(notices[#notices]==vi.confirm.insufficient)
        campaign.revision="43"
        dialog.events.Button_confirm()
        assert(w.Label_number2.text==vi.confirm.unknown)
        campaign.revision,clock="42",400
        dialog.events.Button_confirm()
        assert(w.Label_number2.text==vi.confirm.unknown)
        dialog.events.Button_cancel()
        assert(dialog.root.removed and not panel.root.removed)
        dialog=confirm(); dialog.root.click(dialog.root,TOUCH_EVENT_ENDED)
        assert(dialog.root.removed)
        dialog=confirm()
        assert(back(true) and not shown() and dialog.root.removed and panel.root.removed)
        dialog.events.Button_confirm()
        assert(#requests==1 and not pending)
    end
    do
        local main={id="1",slot=1,templateId=501,prototypeId=500}
        local partner={id="2",slot=2,templateId=702,prototypeId=602}
        local function aura(formation,owned)
            local list=widget()
            require("scripts/hero_info")(list,layout,main,{aura_id="1|2"},owned,{formationHeroes=formation})
            assert(#list.children==1)
            local view=list.children[1].widgets
            assert(view.Label_title.text==strings.heroInfo.auraTitle and not view.Image_title.visible)
            local nodes=view.Panel_container.children
            assert(#nodes==4 and nodes[1].text=="Aura 1" and nodes[3].text=="Aura 2")
            return nodes[1].color[1],nodes[3].color[1]
        end
        local a,b=aura({main},true)
        assert(a==0x52 and b==0xec)
        a,b=aura({main,partner},true)
        assert(a==0x52 and b==0x52)
        a,b=aura({main,partner},false)
        assert(a==0xec and b==0xec)
        a,b=aura({main,main},true)
        assert(a==0xec and b==0xec)
    end
    do
        local revision=require("scripts/content_manifest").unlockRevision
        local function unlock(allowed)
            profile.levelUnlocks={level=profile.level,revision=revision,open=allowed and {49} or {}}
        end
        local open,back,shown=require("scripts/hero_recycle")(host,parent,layout,active,notify,profile,
            {recover_ten_limit_lv="11"},{heroes={}},"")
        unlock(false); open()
        assert(not shown() and notices[#notices]==strings.heroRecycle.missing)
        unlock(true); open()
        assert(shown() and opened.UI_Decompose_Slot5)
        local sell=opened.UI_Decompose_RefineryPanel.events.Button_sell
        sell(); sell()
        assert(pending and #requests==2 and back() and shown())
        finish()
        assert(not opened.UI_Bag_fragmentSellPanel)
        sell(); finish()
        local sale=assert(opened.UI_Bag_fragmentSellPanel)
        sale.events.Button_choose()
        assert(back() and opened.UI_Bag_ChoosePanel.root.removed and not sale.root.removed)
        opened.UI_Bag_SellCell.events.Panel_36()
        sale.events.Button_sell()
        assert(back() and opened.UI_current_buy.root.removed and not sale.root.removed)
        assert(back() and sale.root.removed and shown())
        sell(); finish()
        unlock(false)
        assert(back() and opened.UI_Bag_fragmentSellPanel.root.removed and shown())
        sell()
        assert(not pending and #requests==4 and back() and not shown() and not back())
    end
    do
        local texts=strings.bag.sale.fragments
        local owner=layout("UI_Bag_heroPanel")
        local function show()
            saleCells={}
            require("scripts/item_sales").openFragments(host,owner,layout,active,notify)
            assert(pending)
            finish()
        end
        local source,good,catalog=data.row,bag.fragments[1],bag.configRevision
        bag.fragments,bag.configRevision={},nil
        show()
        assert(not owner.dismissSale and notices[#notices]==texts.catalogMissing)
        bag.configRevision=string.rep("x",64)
        show()
        assert(not owner.dismissSale and notices[#notices]==texts.catalogMissing)
        bag.configRevision=catalog
        show()
        assert(not owner.dismissSale and notices[#notices]==texts.none)
        data.row=function(db,kind,id)
            if kind=="item_soul" and id==50002 then
                local row=source(db,kind,50001)
                row.name="Mismatch"
                return row
            end
            return source(db,kind,id)
        end
        local bad={kind="hero",templateId=50002,targetId=502,required=10,quantity="3"}
        bag.fragments={bad,good,{kind="hero",templateId=50003,targetId=501,required=10,quantity="1"}}
        show()
        assert(#saleCells==2 and notices[#notices]==texts.invalidRows)
        local rows={}
        for _,view in ipairs(saleCells) do rows[view.widgets.Label_name.text]=view end
        local wrong,valid=assert(rows.Mismatch),assert(rows.Shard)
        local sale=opened.UI_Bag_fragmentSellPanel
        assert(wrong.widgets.Label_priceNum.text=="—" and wrong.widgets.Label_numEnough.text=="3/—")
        wrong.events.Panel_36()
        assert(notices[#notices]==texts.missing and not wrong.widgets.Image_choose.visible)
        valid.events.Panel_36()
        assert(tonumber(sale.widgets.Label_priceNum.text)==20)
        local reads=#requests
        sale.events.Button_sell()
        local preview=assert(opened.UI_current_buy)
        assert(preview.widgets.Label_content1.text==texts.preview:format(4,20))
        preview.events.Button_confirm()
        assert(notices[#notices]==texts.blocked and #requests==reads and not pending)
        assert(owner.dismissSale() and sale.root.removed)
        bad.targetId,bad.required=501,9
        bag.fragments={bad}
        show()
        local mismatch=assert(saleCells[1])
        mismatch.events.Panel_36()
        assert(notices[#notices]==texts.missing and not mismatch.widgets.Image_choose.visible)
        assert(mismatch.widgets.Label_priceNum.text=="—" and owner.dismissSale())
        bag.fragments={good,good}
        show()
        assert(not owner.dismissSale and notices[#notices]==texts.invalidRows)
        data.row,bag.fragments=source,{good}
    end
    do
        -- OpenSwitchData node 51 depends on clearing the last stage, not
        -- merely opening it. Node 49 must remain usable without that proof.
        local source,request,oldView,ids,logger=data.row,host.request,campaign,data.ids,host.log
        local chapter={id="1005",copy_type="1",strongh_number="10"}
        local progress={id=1005,kind=1,open=true,passed=9,stages={}}
        for i=1,10 do
            chapter["strongh_"..i]=tostring(100500+i)
            progress.stages[i]={id=100500+i,open=true}
        end
        data.row=function(db,kind,id)
            if kind=="function_node" and id==51 then return {id="51",require_strongh_id="100510"} end
            if db=="copy" and kind=="strongh" and id==100510 then return {id=id,at_copy_id="1005"} end
            if db=="copy" and kind=="copy" and id==1005 then return chapter end
            if db=="refine_menu" and kind==db then
                return {id=id,type="1",point=id==1 and "49" or "51",pic="test",
                    target=id,ui_button=id==1 and "Button_hero" or "Button_treasureCompose"}
            end
            return source(db,kind,id)
        end
        data.ids=function(db,kind) assert(db=="refine_menu" and kind==db);return {1,2} end
        local gateLog
        host.log=function(text)
            if text:match("quick menu entries [12]$") then return end
            gateLog=assert(text:match("^Hero recycle gate 51: (.+)$"),text)
        end
        local user={uid="91",revision="42",level=10,levelUnlocks={level=10,
            revision=require("scripts/content_manifest").unlockRevision,open={49}}}
        campaign={status="ok",revision="42",configRevision=string.rep("b",64),level=10,chapters={progress}}
        local reads=0
        host.request=function(name,args,sig,done)
            assert(name=="beginCampaignRead" and #args==0 and sig=="()Z" and not pending)
            pending,reads=done,reads+1
        end
        local open,back,shown=require("scripts/hero_recycle")(host,parent,layout,active,notify,user,
            {recover_ten_limit_lv="11"},{heroes={}},"")
        local function enter()
            local before=reads
            open();open()
            assert(shown() and pending and reads==before+1)
        end
        local function check(unlocked,status,expectedGate)
            gateLog=nil
            enter()
            local done=pending
            pending=nil
            done(status or "ok")
            assert(gateLog==(expectedGate or (unlocked and "open" or "locked")),gateLog)
            local tabs=opened.UI_Decompose_ListCell.widgets
            assert(shown() and tabs.Button_hero.visible)
            for _,button in ipairs({tabs.Button_treasureReborn,tabs.Button_treasureCompose}) do
                assert(button.visible==unlocked and button.touch==unlocked)
            end
            opened.UI_Decompose_RefineryPanel.events.Button_more()
            local menu=opened.UI_Decompose_more
            assert(menu.widgets.Panel_1_1 and (menu.widgets.Panel_1_2~=nil)==unlocked)
            if unlocked then
                user.revision="43"
                opened.UI_Decompose_more_cell.events.Button_1()
                assert(menu.root.removed and notices[#notices]==strings.heroRecycle.missing)
                user.revision="42"
            else assert(back() and menu.root.removed) end
            assert(back() and not shown())
        end
        local old=opened.UI_Decompose_MainPanel
        enter();assert(back() and not shown());finish()
        assert(opened.UI_Decompose_MainPanel==old)
        enter();user.revision="43";finish()
        assert(not shown() and opened.UI_Decompose_MainPanel==old)
        user.revision="42"
        enter();user.uid="92";finish()
        assert(not shown() and opened.UI_Decompose_MainPanel==old)
        user.uid="91"
        check(false,nil,"locked")
        progress.passed=10
        check(true)
        local function unknown(reason,status) check(false,status,"unverified reason="..reason) end
        campaign.revision="41";unknown("profile_mismatch");campaign.revision="42"
        progress.stages[10].id=100509;unknown("stage_order");progress.stages[10].id=100510
        progress.stages[10].open=false;unknown("stage_state");progress.stages[10].open=true
        campaign.chapters={};unknown("missing_chapter")
        campaign.chapters={progress,progress};unknown("duplicate_chapter")
        campaign.chapters={progress}
        progress.open=nil;unknown("chapter_state")
        -- An internally contradictory chapter must never unlock Node 51.
        -- The server contract requires chapter.open=true before passed=10
        -- can be treated as evidence. Check both closed/empty and closed/
        -- apparently complete snapshots with every stage closed.
        progress.open=false
        for i=1,10 do progress.stages[i].open=false end
        progress.passed=0;check(false,"ok","locked")
        progress.stages[1].open=true;unknown("stage_state");progress.stages[1].open=false
        progress.passed=10;unknown("closed_progress")
        progress.open=true
        for i=1,10 do progress.stages[i].open=true end
        campaign.configRevision="bad";unknown("catalog_revision")
        campaign.configRevision=string.rep("b",64)
        unknown("campaign_read","server_unavailable")
        check(true)
        data.row,host.request,campaign,data.ids,host.log=source,request,oldView,ids,logger
    end
    do
        -- Synthetic refine_menu rows distinguish group, close flag and node.
        -- Each click is dispatched by the real RefineryCollectCell controller.
        local source,ids,logger=data.row,data.ids,host.log
        local options={
            [1]={id="1",type="1",point="49",pic="one",target="1",ui_button="Button_first"},
            [2]={id="2",type="1",point="99",pic="locked",target="2",ui_button="Button_locked"},
            [4]={id="4",type="1",point="49",pic="pet",target="3",ui_button="Button_pet"},
            [10]={id="10",type="2",point="49",pic="two",target="4",ui_button="Button_second"},
            [20]={id="20",type="3",point="49",pic="three",target="5",ui_button="Button_third"}}
        data.ids=function(db,name)
            assert(db=="refine_menu" and name=="refine_menu")
            return {1,2,4,10,20}
        end
        data.row=function(db,name,id)
            if name=="refine_menu" then assert(db==name);return assert(options[id]) end
            return source(db,name,id)
        end
        host.log=function(text) assert(text:match("quick menu entries [13]$") or text=="Hero recycle gate 51: missing chapter link or profile",text) end
        local user={level=10,pet_close=true,levelUnlocks={level=10,open={49},
            revision=require("scripts/content_manifest").unlockRevision}}
        local selector=require("scripts/lobby_menu")(user)
        local panel,choices=nil,0
        local function show()
            panel=require("scripts/hero_recycle_menu")(host,layout,parent.root,user,selector,{},
                function() return panel~=nil end,notify,
                function() panel.root:removeFromParentAndCleanup(true);panel=nil end,
                function(tag,key)
                    assert(not panel and tag==5 and key=="Button_third")
                    choices=choices+1
                end)
            assert(panel.widgets.Image_bg_more.touch and not panel.widgets.Panel_1_2)
            for i,name in ipairs({"one","two","three"}) do
                local entries=panel.widgets["Panel_"..i.."_1"].children
                assert(#entries==1 and not entries[1].widgets.Image_red.visible)
                assert(entries[1].widgets.Button_1.path=="jsonUI/uiSource/refinery/"..name..".png")
            end
            return opened.UI_Decompose_more_cell.events.Button_1
        end
        local before=#requests
        local click=show()
        click();click()
        assert(not panel and choices==1)
        local removed=show()
        click()
        assert(panel and choices==1)
        user.levelUnlocks.open={}
        removed()
        assert(not panel and choices==1 and notices[#notices]==strings.heroRecycle.missing)
        user.levelUnlocks.open={49}
        click=show()
        panel.root.click(panel.root,TOUCH_EVENT_ENDED)
        click()
        assert(not panel and choices==1 and #requests==before and not pending)
        -- Enter via the actual refinery, select the current hero tab and
        -- check that Back pops the picker before the surrounding refinery.
        data.ids=function(db,name) assert(db=="refine_menu" and db==name);return {1} end
        options[1].ui_button="Button_hero"
        local open,back,shown=require("scripts/hero_recycle")(host,parent,layout,active,notify,user,
            {recover_ten_limit_lv="11"},{heroes={}},"")
        open()
        local more=opened.UI_Decompose_RefineryPanel.events.Button_more
        local tabs=opened.UI_Decompose_MainPanel.widgets.ListView_choose
        opened.UI_Decompose_ListCell.widgets.Button_hero:setVisible(true)
        more()
        local menu=opened.UI_Decompose_more
        assert(not menu.root.removed and shown())
        opened.UI_Decompose_more_cell.events.Button_1()
        assert(menu.root.removed and tabs.percent==0 and shown())
        more()
        assert(back() and opened.UI_Decompose_more.root.removed and shown())
        assert(back() and not shown() and #requests==before)
        data.row,data.ids,host.log=source,ids,logger
    end
    do
        -- Isolated routing fixtures only. No stock, prices or server calls.
        CCSpriteFrameCache.sharedSpriteFrameCache=function() return {addSpriteFramesWithFile=function(_,p)
            assert(p=="jsonUI/uiSourcePkg/shop.plist")
        end} end
        CCRectMake=function(...) return {...} end
        local original,redirect,consume=data.row,false,"15"
        local wares={"5|501|1","5|502|1","4|50001|2","4|10001|1","4|10001|1"}
        local head=assert(next(require("scripts/hero_portraits")))
        data.ids=function(db,kind)
            assert(db=="shop" and kind=="soul_ware")
            return {1,2,3,4,5}
        end
        data.row=function(db,kind,id)
            if kind=="shop_config" and id==3 then
                return {id="3",title_word="test",picture_id="5",if_refresh="1",consume_res_id=consume,
                    shop_type=redirect and "2" or "1",function_node_id="31",talk="ok"}
            elseif kind=="picture_offset" then return {id="5",pic_id="test",pic_offset="10|20"}
            elseif kind=="current_config" then return {shop_shortcutBuy_vip="7",shop_shortcutBuy_lv="110",
                shop_multi_refresh_level="100",shop_lower_limit="100",shop_default_num="500"}
            elseif db=="shop" and kind=="soul_ware" then return {id=id,item_id_num=assert(wares[id])}
            elseif kind=="hero" and (id==501 or id==502) then
                return {id=id,name="Hero "..id,init_quality="4",head_pic=head,frag_count="10"}
            elseif kind=="item_soul" and id==50001 then
                return {id=id,name="Shard",quality="3",composit_hero_id="501",small_pic="hero/test"}
            elseif kind=="item_normal" and id==10001 then
                return {id=id,name="Item",quality="2",small_pic="item/test"}
            end
            return original(db,kind,id)
        end
        local expectedRosterGap=false
        host.log=function(msg)
            if expectedRosterGap and msg=="Shop catalogue gaps: 1" then return end
            assert(not msg:match("^Hero shop:") and not msg:match("^Hero shop quick:")
                and not msg:match("^Quick icon ") and not msg:match("^Shop catalogue"),msg)
        end
        local shop=require("scripts/hero_shop")(host,layout,profile,notify,function() return parent end)
        local function level(lv,open)
            profile.level=lv
            profile.levelUnlocks={revision=require("scripts/content_manifest").unlockRevision,
                level=lv,open=open and {31,49} or {49}}
        end
        level(98,true)
        assert(not shop.open(3,active) and not shop.active())
        level(99,false)
        assert(not shop.open(3,active) and not shop.active())
        level(99,true)
        assert(not shop.open(8,active) and not shop.open(3,function() return false end))
        assert(shop.open(3,active) and shop.active() and not shop.open(3,active))
        local p=opened.UI_Shop_Panel
        assert(not p.widgets.Button_five.visible and not p.widgets.Button_shortcutBuy.visible)
        p.events.Button_shortcutBuy()
        assert(not opened.UI_Shop_shortcutBuy_choose)
        assert(p.widgets.Image_picture.rect[3]==90 and p.widgets.Image_picture.rect[4]==80)
        assert(not p.widgets.Panel_refreshCost.visible and not p.widgets.Panel_free.visible)
        local count=#requests
        p.events.Button_refresh()
        assert(notices[#notices]==strings.heroShop.unavailable and #requests==count)
        p.events.Button_back()
        assert(not shop.active() and p.root.removed and not parent.root.removed)
        level(100,true)
        profile.vip,profile.gold,profile.revision=7,720,"42"
        parent.heroRoster={revision="42",heroes={{id="unit",slot=1,templateId=501,prototypeId=501,
            attributes={ownerRevision="42"}}}}
        local open,back,shown=require("scripts/hero_recycle")(host,parent,layout,active,notify,profile,
            {recover_ten_limit_lv="101"},{heroes={}},"",shop)
        open()
        opened.UI_Decompose_RefineryPanel.events.Button_shop()
        local w=opened.UI_Shop_Panel.widgets
        assert(shown() and shop.active() and w.Button_five.visible and w.Button_shortcutBuy.visible)
        local vi=assert(strings.heroShop.quickBuy)
        local function press(node) node.click(node,TOUCH_EVENT_ENDED) end
        local function quick()
            opened.UI_Shop_Panel.events.Button_shortcutBuy()
            local view=assert(opened.UI_Shop_shortcutBuy_choose)
            local widgets=view.widgets
            assert(not view.root.removed and widgets.Button_buy.text==strings.heroShop.quick)
            assert(widgets.Label_des.text==vi.hint and widgets.Label_des1.text==vi.method)
            for i=1,3 do
                local title=assert(vi.tabs[i])
                assert(title~="" and widgets["Button_tag"..i].text==title)
            end
            return view,widgets,view.events
        end
        local dialog,ui,actions=quick()
        opened.UI_Shop_Panel.events.Button_shortcutBuy()
        assert(opened.UI_Shop_shortcutBuy_choose==dialog)
        assert(ui.Image_select1.visible and not ui.Image_selectBg2.visible and not ui.Image_selectBg2.touch)
        assert(not ui.Image_bg3.visible and not ui.Button_add500.touch and ui.Label_resourceName.text==vi.soul)
        assert(ui.Image_resourceIcon.portrait=="gameImage/priceIcon/herosoulicon_6.png")
        actions.Button_buy(); assert(notices[#notices]==vi.need)
        actions.Image_selectBg1(); actions.Button_buy(); assert(notices[#notices]==vi.payment)
        actions.Image_selectBg3()
        assert(ui.Image_bg3.visible and ui.Button_add500.touch and tonumber(ui.Label_costNum.text)==100)
        actions.Button_add500(); assert(tonumber(ui.Label_costNum.text)==600)
        actions.Button_add500(); assert(tonumber(ui.Label_costNum.text)==720)
        actions.Button_reduce500(); actions.Button_reduce500(); assert(tonumber(ui.Label_costNum.text)==100)
        actions.Image_selectBg3(); actions.Button_add500()
        assert(not ui.Image_bg3.visible and not ui.Button_add500.touch and tonumber(ui.Label_costNum.text)==100)
        actions.Image_selectBg1()
        local function cells()
            assert(#ui.ListView_show.children==1)
            return ui.ListView_show.children[1].children
        end
        local first=cells()
        assert(#first==2 and first[2].position.x==476 and first[1].widgets.Label_name.text=="Hero 501")
        assert(first[1].children[1].visible and #first[1].widgets.Image_slot.children==1)
        assert(first[1].widgets.Label_own.text==vi.unknown)
        press(first[2]); press(ui.Button_tag2)
        local fragment=cells()[1]
        assert(fragment.widgets.Label_name.text=="Shard" and #fragment.widgets.Image_slot.children==1)
        press(first[2]); assert(first[2].widgets.Image_select1.visible)
        press(ui.Button_tag3)
        assert(#cells()==1 and cells()[1].widgets.Label_name.text=="Item")
        press(ui.Button_tag1)
        local selected=cells()[1]
        assert(selected.widgets.Label_name.text=="Hero 502" and selected.widgets.Image_select1.visible)
        actions.Button_buy()
        assert(notices[#notices]==vi.stock and #requests==count and not pending and profile.gold==720)
        assert(shop.dismiss() and dialog.root.removed and shop.active() and not opened.UI_Shop_Panel.root.removed)
        local before=#notices
        press(selected); actions.Button_buy()
        assert(selected.widgets.Image_select1.visible and #notices==before)
        profile.gold=0
        local previous=actions
        dialog,ui,actions=quick()
        previous.Button_buy()
        assert(#notices==before)
        assert(not cells()[1].widgets.Image_select1.visible)
        actions.Image_selectBg3()
        assert(notices[#notices]==vi.lower:format(100) and not ui.Image_bg3.visible)
        press(dialog.root)
        assert(dialog.root.removed and shop.active() and not pending and #requests==count)
        assert(w.Image_select.visible)
        opened.UI_Shop_Panel.events.Image_bgSelect()
        assert(not w.Image_select.visible and shop.dismiss() and shown() and back() and not shop.active())
        level(110,true)
        profile.vip,consume=0,nil
        assert(shop.open(3,active) and opened.UI_Shop_Panel.widgets.Button_shortcutBuy.visible)
        dialog,ui,actions=quick()
        actions.Button_buy()
        assert(notices[#notices]==vi.missing and not ui.Image_select1.visible and not ui.Image_resourceIcon.visible)
        assert(shop.dismiss(true) and not shop.active() and opened.UI_Shop_Panel.root.removed)
        assert(#requests==count)
        -- Contract fixture for /roster/materials. Owned includes deployed heroes
        -- and lots, whereas held only counts currently consumable material.
        local main={id="71",slot=1,templateId=501,prototypeId=501,isMain=true,level=20,evolveStep=0,
            attributes={ownerRevision="42"}}
        local roster={revision="42",heroes={main}}
        local stock={heroId="71",templateId=501,revision="42",level=20,evolveStep=0,
            heroes={["501"]={owned="1",held="0"}},
            items={["50001"]={owned="7",held="4"},["10001"]={owned="9007199254740993",held="5"}}}
        local bind=require("scripts/hero_shop_owned")
        profile.uid,profile.utid="91",501
        local hero={kind="heroes",id=501}
        stock.items["400181001"]={owned="7",held="3"}
        local lookup=bind(stock,profile,roster)
        assert(lookup(hero)=="1" and lookup({kind="heroes",id=502})=="0")
        assert(lookup({kind="fragments",id=50001})=="7/10")
        assert(lookup({kind="items",id=10001})=="9007199254740993")
        assert(lookup({kind="items",id=10002})=="0" and lookup({kind="items",id=100001})==nil)
        assert(lookup({kind="items",id=400181001,fragmentIcon=true})=="7")
        assert(lookup({kind="items",id=400181002,fragmentIcon=true})==nil)
        assert(lookup({kind="items",id=400181001})==nil)
        assert(lookup({kind="items",id=400000000,fragmentIcon=true})==nil)
        assert(lookup({kind="fragments",id=50002})==nil)
        profile.uid="92";assert(lookup(hero)==nil)
        profile.uid,profile.revision="91","43"
        assert(lookup(hero)==nil and bind(stock,profile,roster)(hero)==nil)
        profile.revision="42"
        for key,bad in pairs({heroId="72",templateId=502,level=19,evolveStep=1,revision="43"}) do
            local good=stock[key]
            stock[key]=bad
            assert(bind(stock,profile,roster)(hero)==nil,key)
            stock[key]=good
        end
        stock.items["50001"].held="8"
        assert(bind(stock,profile,roster)(hero)==nil)
        stock.items["50001"].held="4"
        stock.heroes["501"].owned="2"
        assert(bind(stock,profile,roster)(hero)==nil)
        stock.heroes["501"].owned="1"
        assert(bind(stock,profile,roster)(hero)=="1")
        -- The only accepted bridge request on this path is a material read.
        local reads,received=0,0
        host.request=function(name,args,sig,done)
            assert(name=="beginShopMaterialsRead" and args[1]==main.id and #args==1)
            assert(sig=="(Ljava/lang/String;)Z" and not pending)
            reads,pending=reads+1,done
        end
        host.bridge=function(name,args,sig)
            assert(name=="shopMaterials" and #args==0 and sig=="()Ljava/lang/String;")
            received=received+1
            return stock
        end
        parent.heroRoster,consume=roster,"15"
        assert(shop.open(3,active))
        local buy=opened.UI_Shop_Panel.events.Button_shortcutBuy
        buy();buy()
        assert(reads==1 and received==0 and pending and opened.UI_Shop_shortcutBuy_choose==dialog)
        finish()
        dialog=opened.UI_Shop_shortcutBuy_choose
        ui,actions=dialog.widgets,dialog.events
        assert(received==1 and not dialog.root.removed and cells()[1].widgets.Label_own.text=="1")
        assert(cells()[2].widgets.Label_own.text=="0")
        press(ui.Button_tag2);assert(cells()[1].widgets.Label_own.text=="7/10")
        press(ui.Button_tag3);assert(cells()[1].widgets.Label_own.text=="9007199254740993")
        press(cells()[1]); actions.Button_buy()
        assert(notices[#notices]==vi.stock and reads==1 and profile.gold==0 and not pending)
        assert(shop.dismiss() and dialog.root.removed)
        buy();profile.revision="43";finish()
        assert(opened.UI_Shop_shortcutBuy_choose==dialog)
        profile.revision="42"
        buy();assert(shop.dismiss() and not shop.active());finish()
        assert(opened.UI_Shop_shortcutBuy_choose==dialog and reads==3)
        parent.heroRoster,expectedRosterGap=nil,true
        assert(shop.open(3,active))
        dialog,ui,actions=quick()
        for i=1,3 do
            if i>1 then press(ui["Button_tag"..i]) end
            assert(cells()[1].widgets.Label_own.text==vi.unknown)
        end
        assert(reads==3 and not pending and shop.dismiss(true))
        -- A profile tick can invalidate the bag's roster while the shop stays
        -- open. Only the two authenticated read methods may run here.
        local function checkShopRefresh(mode)
            local synced,bridged,requestsMade=0,0,{}
            local fresh={heroes={{id=main.id,isMain=true,slot=1,templateId=501,prototypeId=501,
                level=20,evolveStep=0,attributes={ownerRevision="43"}}}}
            local old=opened.UI_Shop_shortcutBuy_choose
            local function sync()
                synced=synced+1
                assert(synced==1 and profile.uid=="91" and not pending)
                profile.revision="43"
                return true
            end
            local current=require("scripts/hero_shop")(host,layout,profile,notify,function() return parent end,sync)
            local materialsFirst=mode=="twice" or mode=="newer"
            profile.uid,profile.revision,stock.revision="91",materialsFirst and "42" or "43","43"
            -- RosterView from the live bridge may carry ownerRevision only
            -- on the entries, not on the enclosing object.
            parent.heroRoster={heroes={main}}
            host.request=function(method,args,sig,done)
                assert(not pending and #requestsMade<3,mode)
                if method=="beginFormationRead" then
                    assert(#args==0 and sig=="()Z")
                else
                    assert(method=="beginShopMaterialsRead" and #args==1 and args[1]==main.id)
                    assert(sig=="(Ljava/lang/String;)Z")
                end
                requestsMade[#requestsMade+1]=method
                pending=done
            end
            host.bridge=function(method,args,sig)
                assert(#args==0 and sig=="()Ljava/lang/String;" and current.active())
                bridged=bridged+1
                if method=="roster" then return fresh end
                assert(method=="shopMaterials")
                return stock
            end
            local function complete(method,status)
                assert(requestsMade[#requestsMade]==method,mode)
                local done=assert(pending)
                pending=nil
                done(status or "ok")
            end
            assert(current.open(3,active))
            local tap=opened.UI_Shop_Panel.events.Button_shortcutBuy
            tap();tap()
            assert(#requestsMade==1 and opened.UI_Shop_shortcutBuy_choose==old)
            if materialsFirst then complete("beginShopMaterialsRead",mode=="twice" and "stale_profile" or "ok") end
            if mode=="back" then assert(current.dismiss(true))
            elseif mode=="account" then profile.uid="92"
            elseif mode=="replaced" then parent.heroRoster=fresh end
            complete("beginFormationRead")
            if mode=="back" or mode=="account" or mode=="replaced" then
                assert(#requestsMade==1 and not pending and synced==0 and bridged==0)
                assert(opened.UI_Shop_shortcutBuy_choose==old)
            else
                assert(synced==1 and parent.heroRoster==fresh and opened.UI_Shop_shortcutBuy_choose==old)
                if mode=="late" then assert(current.dismiss(true)) end
                complete("beginShopMaterialsRead",mode=="twice" and "stale_profile" or "ok")
                assert(not pending and #requestsMade==(materialsFirst and 3 or 2))
                if mode=="late" then
                    assert(bridged==1 and opened.UI_Shop_shortcutBuy_choose==old)
                else
                    dialog=opened.UI_Shop_shortcutBuy_choose
                    assert(dialog~=old and not dialog.root.removed)
                    ui=dialog.widgets
                    assert(cells()[1].widgets.Label_own.text==(mode=="twice" and vi.unknown or "1"))
                    press(ui.Button_tag2)
                    assert(cells()[1].widgets.Label_own.text==(mode=="twice" and vi.unknown or "7/10"))
                    press(cells()[1]);dialog.events.Button_buy()
                    assert(not pending and profile.gold==0 and stock.items["50001"].owned=="7")
                end
            end
            if current.active() then assert(current.dismiss(true)) end
        end
        for _,mode in ipairs({"refresh","back","account","replaced","late","twice","newer"}) do
            checkShopRefresh(mode)
        end
        redirect=true
        host.log=function(s) assert(s:find("redirect")) end
        assert(not shop.open(3,active) and not shop.active())
    end
    """)
    print("Hero adapters: sweep, aura, refinery node 51, quick menu, fragment catalogue and sale, shop gates, quick selection, owned counts, bounded roster refresh, limits and back passed (synthetic LuaJIT widgets)")
    verify_linked_campaign(sources)


def verify_linked_campaign(sources):
    """Link 1 opens a chapter over the fragment bag. Use the APK's CopyProxy ordering."""
    vm=LuaRuntime()
    for name, source in sources.items():
        if name.startswith("controllers/") or name in {"controller","client_data","campaign","vi_VN"}:
            vm.execute(f'package.preload["scripts/{name}"] = assert(loadstring(...))',source)
    suite=Path(__file__).with_suffix(".lua").read_text(encoding="utf-8")
    vm.execute(suite[:suite.index("local nativeRow=data.row")] + """
    g={util={},soundConst={}}
    local campaign=require("scripts/campaign")
    local map={}
    package.loaded["scripts/campaign_map"]=map
    function data.row(db,t,id)
        if db=="current_config" then return {current_version_copy="1010|1000|1001|1002|1003"} end
        assert(db=="copy" and t=="copy" and id~=2001)
        return {id=id,copy_type="1",chapter=tostring(id),name="fixture",is_show=id==1003 and "0" or "1",
            next_copy=id==1001 and "1002" or nil,pre_copy=id==1001 and "1000" or nil,
            icon="chapter",image_name_word="title",icon_offset="0|0",level_require="1"}
    end
    local function check(mode)
        local profile={uid=91,utid=501,level=20,revision=42}
        local panel={root=widget()}
        local live,pending,transition=true
        local reads,notices,renders=0,0,0
        local popup,scene=true
        local function valid() return live end
        local function notify() notices=notices+1 end
        local view={status="ok",level=20,revision="42",configRevision=string.rep("a",64),chapters={}}
        if mode=="revision" then view.revision="41"
        elseif mode=="level" then view.level=19
        elseif mode=="config" then view.configRevision=string.rep("x",64) end
        -- Neither array order nor largest ID gives the correct answer.
        for _,id in ipairs({1001,1002,1000,1010,1003,2001}) do
            view.chapters[#view.chapters+1]={id=id,kind=id==2001 and 2 or 1,passed=0,
                open=id~=1002 and (mode~="locked" or id==2001),stages={{id=id*10,open=true}}}
        end
        local host={log=function() end,loading={busy=function() return false end,
            switch=function(work,failed) assert(not transition);transition=mode=="switchFail" and failed or work end}}
        function host.request(method,args,sig,done)
            assert(method=="beginCampaignRead" and #args==0 and sig=="()Z" and reads==0)
            reads,pending=reads+1,done
        end
        function host.bridge(method,args,sig)
            assert(method=="campaignProgress" and #args==0 and sig=="()Ljava/lang/String;")
            if mode~="nilProgress" then return view end
        end
        function map.render(_,_,chapter,record,level,active,leave)
            renders=renders+1
            assert(chapter.id==1001 and chapter.kind==1 and chapter.open and record.id==1001 and level==20)
            scene={root=widget(),active=active,back=function()
                if popup then popup=false else leave() end
            end}
            return scene
        end
        local function forbidden() error("Link 1 cannot open the lobby selector or issue a mutation") end
        campaign.openLinked(host,forbidden,panel,valid,profile,notify,notify,function() return true end,forbidden)
        assert(reads==1 and pending and panel.dismissChapter)
        campaign.openLinked(host,forbidden,panel,valid,profile,notify,notify,function() return true end,forbidden)
        if mode=="pendingBack" then assert(panel.dismissChapter())
        elseif mode=="owner" then profile.uid=92
        elseif mode=="tab" then live=false
        elseif mode=="relogin" then live=false;profile.uid=92 end
        pending("ok")
        if mode=="transitionBack" then assert(transition and panel.dismissChapter()) end
        if mode=="transitionTab" then assert(transition);live=false end
        if mode=="transitionRevision" then assert(transition);profile.revision=43 end
        if mode=="transitionOwner" then assert(transition);profile.uid=92 end
        if transition then transition() end
        if mode=="open" then
            assert(transition and renders==1 and scene and scene.active() and notices==0)
            assert(panel.dismissChapter() and not popup and scene.active() and not scene.root.removed)
            assert(panel.dismissChapter() and scene.root.removed and not scene.active())
            assert(not panel.dismissChapter or not panel.dismissChapter())
        elseif mode=="nilProgress" or mode=="locked" or mode=="revision" or mode=="level" or mode=="config"
            or mode=="transitionRevision" or mode=="switchFail" then
            assert(renders==0 and notices>0 and not panel.dismissChapter,mode)
        else assert(renders==0 and notices==0,mode) end
        assert(not panel.root.removed and not panel.dismissChapter and reads==1,mode)
    end
    for _,mode in ipairs({"open","pendingBack","owner","tab","transitionBack","transitionTab",
        "nilProgress","locked","revision","level","config","transitionRevision","transitionOwner","switchFail","relogin"}) do
        check(mode)
    end
    """)
    print("Linked campaign: 15 LuaJIT cases for chapter priority, Back, stale owner/tab, revision and relogin")


def read_lua_overlay(archive, bundle):
    """Check the local QA overlay against the APK without repacking it. Android verifies the signature."""
    if bundle is None:
        return {}
    overlays = {}
    with ZipFile(bundle) as pack:
        payload = base64.b64decode(json.loads(pack.read("manifest"))["payload"], validate=True)
        manifest = json.loads(payload)
        assert manifest["base"] == archive.read("assets/update-base.txt").decode("ascii"), "Wrong overlay base"
        for record in manifest["files"]:
            path = record["path"]
            assert re.fullmatch(r"scripts/[A-Za-z0-9_-]+\.lua", path), "Expected Lua-only overlay"
            assert path not in overlays, path
            source = pack.read("data/" + record["sha256"])
            assert len(source) == record["size"] and hashlib.sha256(source).hexdigest() == record["sha256"], path
            overlays[path] = source.decode("utf-8")
        print("Lua overlay", manifest["sequence"], hashlib.sha256(payload).hexdigest(), sorted(overlays))
    return overlays


def verify(apk, assets, skill_fixture=None, lua_overlay=None):
    verify_stage_quotes(assets)
    verify_box_callbacks(assets)
    verify_attribute_math(assets)
    runtime = LuaRuntime()
    layout_names = {}
    with ZipFile(apk) as archive:
        entries = archive.namelist()
        assert len(entries) == len(set(entries)), "Duplicate APK entries"
        assert archive.testzip() is None, "An APK member failed CRC"
        verify_widget_return(archive)
        verify_recruitment(assets,archive.read("assets/scripts/feature_catalog_export.lua").decode("utf-8-sig"),
                           archive.read("assets/scripts/client_data.lua").decode("utf-8-sig"))
        assert "assets/scripts/ui_preview_index.lua" not in entries
        from resource_index import hud_mapping, packaged_hud, motion_digest
        from content import png, SOURCES
        hud,statuses=packaged_hud(archive,png)
        assert hud["mapping"]==hud_mapping(assets/SOURCES["runtimeUnlockExport"],SOURCES["baselineVersion"])
        assert runtime.execute(archive.read("assets/scripts/content_manifest.lua").decode("utf8"))["unlockRevision"]==hud["mapping"]["unlockRevision"]
        paths={p for row in hud["mapping"]["entries"].values() for p in row["paths"]}
        for path in paths:
            source=assets/SOURCES["processedResources"]/path
            if not source.is_file():
                source=assets/SOURCES["referenceResources"]/path
            assert archive.read("assets/res/"+path)==source.read_bytes(),path
        print(f"HUD: {len(statuses)} bindings, {len(paths)} exact files, {sum(v=='LABEL_UNRESOLVED' for v in statuses.values())} unresolved labels")
        sounds = runtime.execute(archive.read("assets/scripts/login_sounds.lua").decode("utf-8"))
        ui_audio = [p for p in (assets / "assets/res/sound").glob("UI_*.mp3")
                    if re.fullmatch(r"UI_[A-Za-z0-9_.-]+\.mp3", p.name)]
        assert ui_audio
        for source in ui_audio:
            path = "sound/" + source.name
            assert sounds[path] and archive.read("assets/res/" + path) == source.read_bytes(), path
        packaged_layouts = [n for n in entries if n.startswith("assets/res/jsonUI/") and n.endswith(".pb")]
        for path in packaged_layouts:
            assert archive.read(path) == (assets / path).read_bytes(), path
        for relative in ("database/activity.db", "database/level_limit.db", "database/priceicon.db", "database/hero_progress.db",
                         "database/equip_lv_up.db","jsonUI/uiSourcePkg/UI_cuplicate.plist",
                         "jsonUI/uiSourcePkg/UI_cuplicate.pvr.ccz",
                         "database/affix.db", "database/hero_interface.db", "database/herogift.db", "database/hero_union.db",
                         "database/hero_aura.db", "jsonUI/publicSource/word/public_word_aura.png",
                         "jsonUI/publicSource/big/public_big_dengjilibao.pvr.ccz",
                         "jsonUI/uiSourcePkg/UI_activity.plist", "jsonUI/uiSourcePkg/UI_activity.pvr.ccz",
                         "gameImage/number/bigvip.plist", "gameImage/number/bigvip.pvr.ccz",
                         "jsonUI/publicSource/bg/public_bg_gengduotanchu.png",
                         "jsonUI/publicSource/main_button/function_card.png",
                         "jsonUI/publicSource/main_button/function_card2.png",
                         "jsonUI/publicSource/main_button/function_redHero.png"):
            source = assets / "exported/res" / relative
            if not source.exists():
                source = assets / "assets/res" / relative
            assert archive.read("assets/res/" + relative) == source.read_bytes(), relative
        for relative in ("gameImage/priceIcon/herosoulicon_6.png", "gameImage/frame/item/item_fragment.png",
                         "gameImage/icon/shop/shop_tips3.png"):
            expected = (assets / "exported/res" / relative).read_bytes()
            assert expected.startswith(b"\x89PNG\r\n\x1a\n") and archive.read("assets/res/" + relative) == expected, relative
        for relative in ("gameImage/priceIcon/coppericon.png", "gameImage/priceIcon/goldicon.png",
                         "gameImage/priceIcon/execution.png", "jsonUI/publicSource/main_button/activity_activity.png"):
            assert archive.read("assets/res/" + relative).startswith(b"\x89PNG\r\n\x1a\n"), relative
        for armature in ("bag/hechenganniuTX", "copy/fubenjian"):
            for extension in ("xmlb", "plistb", "pvr.ccz"):
                path = f"res/ArmatureRes/{armature}.{extension}"
                source = assets / "exported" / path
                if not source.exists():
                    source = assets / "assets" / path
                assert archive.read("assets/" + path) == source.read_bytes(), path
        icons = list((assets / "exported/res/gameImage/functionName").glob("*.png"))
        assert icons
        for icon in icons:
            assert archive.read("assets/res/gameImage/functionName/" + icon.name) == icon.read_bytes(), icon.name
        for fallback in ("image", "button"):
            assert archive.read(f"assets/res/GUI/{fallback}.png") == (assets / f"exported/res/GUI/{fallback}.png").read_bytes()
        for name in LAYOUTS:
            path = f"jsonUI/{name}.pb"
            assert "assets/res/" + path in entries
            metadata = json.loads((assets / "exported/ui_layouts" / (path + ".json")).read_bytes())
            layout_names[name] = runtime.table_from({widget: True for widget in names(metadata["widgetTree"])})
        # These Vietnamese button textures already contain the complete caption.
        # UI_current_buy and login use blank buttons and still need their titles.
        for dialog, script, keys in (
            ("UI_Shop_Buy", "profile_controls", {"Button_cancel":"quxiao","Button_confirm":"queding"}),
            ("UI_Bag_ItemChoose", "item_choice", {"Button_confirm":"queding"}),
            ("UI_Bag_fragment_sweep_confirm", "hero_fragment_sweep", {"Button_cancel":"quxiao","Button_confirm":"queding"}),
        ):
            root = json.loads((assets / f"exported/ui_layouts/jsonUI/{dialog}.pb.json").read_bytes())["widgetTree"]
            buttons, pending = {}, [root]
            while pending:
                node = pending.pop()
                pending.extend(node.get("children", ()))
                option = node["options"]
                if option["name"] in keys:
                    assert option["name"] not in buttons
                    buttons[option["name"]] = option
            source = archive.read(f"assets/scripts/{script}.lua").decode("utf-8")
            for key, suffix in keys.items():
                resource = f"publicSource/button/public_button_{suffix}.png"
                assert buttons[key]["normalData"]["path"] == resource and not buttons[key].get("text")
                assert archive.read("assets/res/jsonUI/" + resource) == (assets / "exported/res/jsonUI" / resource).read_bytes()
                assert not re.search(r'getUIByName\(["\x27]' + key + r'["\x27]\)\s*:setTitleText\(', source), (script, key)
        lua_files = ["profile_controls", "vi_VN", "quicken_controls", "loading", "formation_controls", "formation_candidates", "formation_unions", "battle_lineup", "union_icons", "hero_view", "hero_portraits", "controller", "lobby_controls", "lobby_menu",
                     "item_bag", "item_sales", "item_boxes", "item_choice", "reward_icon", "profile_frames", "ui/TabButtonList", "client_data",
                     "owned_assets", "feature_catalog_export", "version", "growth_rewards", "hud_status", "recruitment",
                     "game/dbReader/LevelUpExpReader", "hero_star", "hero_evaluate", "hero_recycle", "hero_fragment_sweep", "hero_evolution", "hero_attributes", "hero_info", "equipment_detail",
                     "equipment_refinement", "material_guide", "campaign", "ui/UIEffectUtil"]
        lua_files.extend(["campaign_map","campaign_info","hero_shop","hero_shop_catalog","hero_shop_quick",
                          "hero_shop_owned","hero_recycle_menu","resource_bar"])
        backgrounds = sorted((assets / "assets/res/gameImage/copyBg").glob("*.jpg"))
        assert backgrounds
        for jpg in backgrounds:
            assert archive.read(jpg.relative_to(assets).as_posix()) == jpg.read_bytes(), jpg.name
        print("Campaign background files:", len(backgrounds), "byte-matched, native render pending")
        bodies=sorted((assets/"assets/res/gameImage/body").glob("*.pvr.ccz"))
        assert bodies
        for path in bodies:
            assert archive.read(path.relative_to(assets).as_posix())==path.read_bytes(),path.name
        print("Campaign portrait textures:",len(bodies),"byte-matched, native render pending")
        effects = sorted((assets / "assets/res/ArmatureRes/sceneEffect").glob("*.xmlb"))
        assert effects
        for effect in effects:
            for ext in (".pvr.ccz", ".plistb", ".xmlb"):
                source = effect.with_suffix(ext)
                assert archive.read(source.relative_to(assets).as_posix()) == source.read_bytes(), source.name
        print("Campaign scene effect triplets:", len(effects), "byte-matched")
        for db in ("mission","achievement","main_pop","link_config", "copy", "copy_small", "heroLegend", "shop", "background", "picture_offset","raffle","refine_menu"):
            path = f"res/database/{db}.db"
            original = assets / "exported" / path
            if not original.is_file():
                original = assets / "assets" / path
            assert archive.read("assets/" + path) == original.read_bytes(), path
        guide_icons = [p for p in entries if p.startswith(("assets/res/gameImage/icon/lead/",
            "assets/res/gameImage/icon/shop/", "assets/res/gameImage/icon/achieve/", "assets/res/gameImage/icon/heroLegend/"))]
        assert "assets/res/gameImage/icon/achieve/qiandilaixi.png" in guide_icons
        for icon in guide_icons:
            assert archive.read(icon) == (assets / "exported" / icon[len("assets/"):]).read_bytes()
        lua_files.extend(["content_manifest","content_assets","hero_models","hero_visuals","town_formation","hero_visibility","fashion_view","fashion_strength","bright_book","introduction"])
        for path in ("jsonUI/publicSource/big/public_big_mingjian_zuo.pvr.ccz", "database/brightBook.db"):
            assert archive.read("assets/res/"+path)==(assets/"assets/res"/path).read_bytes(),path
        for number in range(1,8):
            path=f"gameImage/icon/bright_book/line_num{number}.png"
            assert archive.read("assets/res/"+path)==(assets/"exported/res"/path).read_bytes(),path
        for key in ("Util","shaders","IntroductionPanel","FashionGiftPanel","FashionStrengthPanel","ResourcesFreeCombineUI","ResourcesCell","FashionBrightUnlockGiftPanel","FashionBrightBookData","FashionBrightBookProxy","FashionBrightBookPanel",
                    "FashionBrightBookLineCell","FashionBrightBookSlotItem","SlotDTO","LineDTO","BagItemDTO","GiftDTO"):
            assert "assets/scripts/controllers/"+key+".lua" in entries,key
        links=json.loads(archive.read("assets/layout-frames.json"))
        reward=links["jsonUI/UI_cuplicate_InfoPanel_elite.pb"]["jsonUI/uiSource/cuplicate/cuplicate_bg_reward.png"]
        assert reward["plist"]=="jsonUI/uiSourcePkg/UI_cuplicate.plist" and reward["frame"]=="cuplicate_bg_reward.png"
        for mark in ("reach","undone"):
            path=f"res/jsonUI/publicSource/word/public_word_cuplicate_icon_{mark}.png"
            assert archive.read("assets/"+path)==(assets/"exported"/path).read_bytes()
        import plistlib
        atlas=plistlib.loads(archive.read("assets/res/jsonUI/uiSourcePkg/heroFormation.plist"))
        assert "heroFormation_sketch.png" in atlas["frames"]
        for name in ("UI_main_bottom","UI_main_head","UI_main_resource"):
            refs=links["jsonUI/"+name+".pb"]
            assert len(refs)==3 and all(v["plist"]=="jsonUI/uiSourcePkg/UI_main.plist" for v in refs.values())
        visual=json.loads(archive.read("assets/hero-models.json"))
        allowed=runtime.execute(archive.read("assets/scripts/hero_visuals.lua").decode("utf8"))
        assert set(visual["models"])==set(allowed["models"].keys())
        assert set(visual["badges"])==set(allowed["badges"].keys())
        assert not set(visual["models"]).intersection(visual["pending"])
        assert {"nanzhu","nvzhu"}<=set(visual["models"])
        if "assets/content.json" in entries:
            import hashlib
            pack=archive.read("assets/content.json")
            manifest=runtime.execute(archive.read("assets/scripts/content_manifest.lua").decode("utf8"))
            assert manifest["revision"]==hashlib.sha256(pack).hexdigest()
            for index,row in enumerate(json.loads(pack)["templates"],1):
                if "motionKey" in row:
                    key=row["motionKey"]
                    assert key in visual["models"] and manifest["templates"][index]["motionKey"]==key
                    assert motion_digest(key,lambda path:archive.read("assets/res/"+path))==row["motionSha256"]
        for badge in visual["badges"]:
            path="gameImage/"+badge.split("_")[0]+"/"+badge+".png"
            assert archive.read("assets/res/"+path)==(assets/SOURCES["processedResources"]/path).read_bytes()
        for model in visual["models"]:
            for extension in ("xmlb","plistb","pvr.ccz"):
                path=f"assets/res/ArmatureRes/hero/{model}.{extension}"
                assert archive.read(path)==(assets/path).read_bytes(),path
        print("Hero models:",len(visual["models"]),"exact triplets,",len(visual["pending"]),"pending")
        reader = "assets/scripts/dev/battle_skills.lua" in entries
        assert archive.read("assets/res/database/skill.db") == (assets / "assets/res/database/skill.db").read_bytes()
        for folder in ("skill", "awakeArmSmall", "TreSmall", "spiritSmall"):
            icons = list((assets / "exported/res/gameImage/icon" / folder).glob("*.png"))
            assert icons
            for icon in icons:
                assert archive.read(f"assets/res/gameImage/icon/{folder}/" + icon.name) == icon.read_bytes(), icon.name
        assert reader == ("assets/res/database/fightBaseData.db" in entries)
        if reader:
            assert archive.read("assets/res/database/fightBaseData.db") == (assets / "assets/res/database/fightBaseData.db").read_bytes()
            lua_files.append("dev/battle_skills")
        opponents = "assets/scripts/dev/campaign_opponents.lua" in entries
        for db in ("team", "monster"):
            path = f"assets/res/database/{db}.db"
            assert opponents == (path in entries), path
            if opponents:
                assert archive.read(path) == (assets / path).read_bytes(), path
        if opponents:
            lua_files.append("dev/campaign_opponents")
        lua_files.extend(path[len("assets/scripts/"):-4] for path in entries
                         if path.startswith("assets/scripts/controllers/") and path.endswith(".lua"))
        sources = {name: archive.read(f"assets/scripts/{name}.lua").decode("utf-8") for name in lua_files}
        entry_script = archive.read("assets/scripts/entry.lua").decode("utf-8")
        for path, source in read_lua_overlay(archive, lua_overlay).items():
            runtime.compile(source)
            name = path.removeprefix("scripts/").removesuffix(".lua")
            if name == "entry":
                entry_script = source
            else:
                sources[name] = source
        modules = runtime.execute(sources["controllers/index"])
        for key in ("game.modules.bag.bagSoul.sweep.BagSoulFragmentSweepConfirmPanel",
                    "game.modules.decompose.DecomposeProxy",
                    "game.modules.decompose.refinery.RefineryCollectPanel",
                    "game.modules.decompose.refinery.RefineryCollectCell",
                    "game.modules.heroFormation.component.attr.AttrItemAura",
                    "game.modules.shop.BaseShopView", "game.modules.shop.soulShop.SoulShopView",
                    "game.modules.shop.components.quick.ShopQuickPanel",
                    "game.modules.shop.components.quick.ShopQuickChooseCell",
                    "ui.PageNavigatorUI", "game.struct.itemIcon.FragmentItemIcon",
                    "game.consts.IconTipTypeConst", "game.consts.ItemConsts", "game.consts.PriceTypeConst",
                    "game.consts.ShopConst"):
            assert modules[key] == key.rsplit(".", 1)[1], key
        for name, stem in modules.items():
            original = (assets / "assets/scripts" / (name.replace(".", "/") + ".lua")).read_text(encoding="utf-8-sig")
            assert sources["controllers/" + stem] == "return function(...)\n" + original + "\nend\n", name
        icons = [path for path in entries if path.startswith("assets/res/gameImage/icon/item/")]
        assert icons and all(archive.read(path).startswith(b"\x89PNG\r\n\x1a\n") for path in icons)
        gear = [path for path in entries if path.startswith(("assets/res/gameImage/icon/ArmSmall/",
                                                             "assets/res/gameImage/icon/EquipSmall/"))]
        assert gear and all(archive.read(path).startswith(b"\x89PNG\r\n\x1a\n") for path in gear)
        portraits = re.findall(r'= "(gameImage/icon/hero/[^"]+\.png)"', sources["hero_portraits"])
        assert portraits, "No baseline hero portraits staged"
        for path in portraits:
            with archive.open("assets/res/" + path) as entry:
                assert entry.read(8) == b"\x89PNG\r\n\x1a\n", path
    verify_treasure_guide(sources)
    verify_hero_branches(sources, layout_names)
    runtime.globals().layouts = runtime.table_from(layout_names)
    runtime.globals().starterShortcut = "Chọn chủ tướng" in sources["formation_controls"]
    for name, source in sources.items():
        runtime.execute(f'package.preload["scripts/{name}"] = assert(loadstring(...))', source)
    # Exercise the real renderer adapter with an isolated, instrumented shader sink.
    shader = entry_script[entry_script.index("local shaderUtil"):entry_script.index("local function onClick")]
    runtime.execute("""
        local savedNode,savedView=CCNode,CCEGLView
        local loaded,active=0,nil
        CCNode={create=function() return {setShaderWithVertexShaderByteArray=function(_,v,f)
            assert(type(v)=='string' and type(f)=='string'); loaded=loaded+1
        end} end}
        CCEGLView={sharedOpenGLView=function(self) return self end,
            getFrameSize=function() return {width=1600,height=900} end,
            getDesignResolutionSize=function() return {width=1136,height=640} end}
        """ + shader + """
        local node={setShaderWithVertexShaderByteArray=function(_,v,f) active=f end}
        shade(nil,node,1)
        local gray=assert(active)
        local count=loaded
        shade(nil,node,0)
        assert(count>0 and loaded==count and active~=gray)
        shade(nil,node,1)
        assert(active==gray)
        CCNode,CCEGLView=savedNode,savedView
    """)
    fashion=sources["fashion_view"]
    popup=fashion[fashion.index("    local function openGift(args)"):fashion.index("    env.panelNameConst=")]
    runtime.globals().giftAdapter=("return function(modules,reader,panel,current,closeGift,message,host)\n"
        "local giftPanel\n"+popup+"\nreturn openGift end")
    runtime.execute((Path(__file__).with_name("verify_gameplay_formation.lua")).read_text(encoding="utf-8"))
    if opponents:
        reference=Path(__file__).resolve().parents[1]/"Server/tests/GameServer.RegressionTests/Fixtures/opponent-reader.fixture.json"
        projection=runtime.globals().opponentFixture
        assert list(projection.keys())==[1]
        stage=dict(projection[1].items())
        members=stage["members"]
        assert sorted(members.keys())==[1,2]
        stage["members"]=[dict(members[i].items()) for i in (1,2)]
        assert json.loads(reference.read_text(encoding="utf-8"))=={"version":"1.4.4199","campaignOpponents":[stage]}
    if skill_fixture and not reader:
        raise ValueError("The synthetic skill fixture requires a -SkillReader build")
    if reader:
        assert dict(runtime.globals().heroAttackFixture.items()) == dict(
            templateId=500,prototypeId=501,common=12,angry=11,awakeCommon=12)
        assert json.loads(runtime.globals().skillFixture) == {"version": "1.4.4199", "battleSkills": [
            dict(id=11,type=1,before=[41,41],after=[42],phases=[4000,6000],children=[12,12],
                 initial=[[2,9],[2,-1.5]],growth=[[2,3]],executeCount=0),
            dict(id=12,type=2,before=[],after=[],phases=[],children=[],initial=[],growth=[])]}
        numeric=json.loads(runtime.globals().skillFixture)
        numeric["battleSkills"][0].update(channel=3,rageCost=120)
        assert json.loads(runtime.globals().rageFixture)==numeric
        for direct in numeric["battleSkills"]:
            direct["target"]=dict(id=101,type=1,area=1,removeCaster=0,special=0,range=[])
        assert json.loads(runtime.globals().directFixture)==numeric
        numeric["battleSkills"][0]["attack"]=dict(damageType=0,skipDodge=0,skipCrit=1,skipParry=0,special=1,replaceBase=0)
        numeric["battleSkills"][1].update(channel=1,attack=dict(damageType=2,skipDodge=1,skipCrit=0,skipParry=0,special=0,replaceBase=0))
        assert json.loads(runtime.globals().attackFixture)==numeric
        damage={k:list(v.values()) if hasattr(v,"values") else v for k,v in runtime.globals().damageFixture.items()}
        assert damage==dict(critical=[103,104,102,9100,7300,7200],hit=[101,102,100,9700,7500,7100],
            parry=[105,106,200,9500],physical=[2,3],spell=[4,5],commonTeam=[7100,4600,2300],
            rageTeam=[10000,6200,3100],floatingDamage=400,environmentLimit=700,shatterDefense=2300,dodgeReduction=3700)
        trigger=json.loads(runtime.globals().triggerFixture)["battleSkills"][0]
        assert trigger["trigger"].pop("target")==dict(id=101,type=1,area=1,removeCaster=0,special=0,range=[])
        assert trigger["type"]==3 and trigger["trigger"]==dict(condition=9,damageType=1,revive=0,motion=1,roundLimit=0)
        target=json.loads(runtime.globals().targetFixture)["battleSkills"][0]["trigger"]["target"]
        assert target==dict(id=102,type=1,area=3,removeCaster=0,special=7,number=1,range=[0]*40+[1]+[0]*40)
        payload=runtime.globals().targetFixture
        reference=Path(__file__).resolve().parents[1]/"Server/tests/GameServer.RegressionTests/Fixtures/skill-reader.fixture.json"
        if skill_fixture:
            with skill_fixture.open("x",encoding="utf-8",newline="") as output:
                output.write(payload+"\n")
        else:
            assert reference.read_text(encoding="utf-8").strip()==payload, "Skill projection changed"
    print(json.dumps({"layout_byte_matches": len(packaged_layouts), "widget_contracts": len(LAYOUTS),
                      "portrait_png_signatures": len(portraits), "equipment_png_signatures": len(gear),
                      "complete_modules": len(list(modules.keys())), "item_png_signatures": len(icons),
                      "ui_audio_byte_matches": len(ui_audio), "guide_icon_byte_matches": len(guide_icons),
                      "skill_reader_fixture": reader, "opponent_reader_fixture": opponents,
                      "lua_implementation": runtime.lua_implementation, "apk_entries_with_crc": len(entries)}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--lua-overlay", type=Path, help="Check Lua adapters with the cumulative Dev data ZIP applied")
    parser.add_argument("--menu-profiles", type=Path, help="Directory of sanitized gates-*.json HTTP responses")
    parser.add_argument("--campaign-cases", type=Path, help="Sanitized test inputs and HTTP responses")
    parser.add_argument("--skill-fixture", type=Path, help="Write a new synthetic skill contract for review")
    args = parser.parse_args()
    if args.menu_profiles:
        verify_menu(args.apk,args.assets,args.menu_profiles)
    if args.campaign_cases:
        verify_campaign(args.assets, args.campaign_cases)
    verify(args.apk, args.assets, args.skill_fixture, args.lua_overlay)
