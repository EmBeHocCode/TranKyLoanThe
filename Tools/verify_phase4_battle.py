"""Generate synthetic inputs and expected values by executing reference 1.4.4199 Lua slices."""
import argparse
import hashlib
import json
import re
from pathlib import Path
import content

from lupa.luajit21 import LuaRuntime

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--assets', type=Path, default=content.root() / content.SOURCES["referenceLua"])
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args()
lua = LuaRuntime(encoding=None)
globals = lua.globals()
source = (args.assets/'game/battle/unit/UnitCalculator.lua').read_bytes()
names = {
    'Hit':'isHitTheTarget','Critical':'isCritical','Parry':'isParry','SkillHeal':'_getActualCure',
    'BuffHeal':'getBuffActualCure','AttackerPower':'_getAttackerPower','TargetPower':'_getTargetPower',
    'KillPower':'_getKillPower','PhysicalDamage':'_getPhysicalDamage','SpellDamage':'_getSpellDamage',
}
for name in names.values():
    lua.execute(re.search(rb'^function '+name.encode()+rb'\(.*?^end\b', source, re.M|re.S)[0])
for path,name in [('utils/MathUtil.lua','getVauleInRange'),
                  ('game/modules/heroFormation/AttrCalculateUtil.lua','getFc')]:
    data = (args.assets/path).read_bytes()
    lua.execute(re.search(rb'^function '+name.encode()+rb'\(.*?^end\b',data,re.M|re.S)[0])
lua.execute(rb'''
Scale=10000
config={hit_arg2=100, dodge_arg2=100, hit_min=0, hit_max=10000,
 critical_arg2=100, anticritical_arg2=100, crtical_min=0, crtical_max=10000,
 parry_arg2=100, antiparry_arg2=100, parry_min=0, parry_max=10000,
 force_melee_arg=1, lead_melee_arg=1, intellect_magic_arg=1, lead_magic_arg=1,
 max_absolute_hit=10000,max_absolute_dodge=10000,
 max_absolute_critical=10000,max_absolute_anticritical=10000}
g={mathUtil={getVauleInRange=getVauleInRange},databaseManager={heroInterfaceReader={}}}
function unit(attrs,skip)
    return {record={skip_dodge=skip,skip_crit=skip,skip_parry=skip},getAttr=function(self,key) return attrs[key] or 0 end}
end
function heal(b) return {_getCureSkillValue=function() return b end} end
function runFc(terms)
    key_list = {}
    for i=1,#terms do key_list[i]=i end
    g.databaseManager.heroInterfaceReader.getCombatMultiValue=function(self,key) return terms[key][2] end
    return getFc({saveAttr=function() end,
       _getAttr=function(self,role,key) return math.floor(terms[key][1]),terms[key][1] end}, {})
end
''')

cases = []
def case(name, kind, a=None, t=None, s=None, value=0, rolls=(), skip=False):
    a, t, s = a or {}, t or {}, s or {}
    map_, unit = lua.table_from, globals[b'unit']
    attack, target, skill = unit(map_(a), int(skip)), unit(map_(t), 0), unit(map_(s), int(skip))
    fn = globals[names[kind].encode()]
    tags = []
    iterator = iter(rolls)
    def roll(_, lo, hi, tag):
        assert (lo,hi)==(0,10000)
        tags.append(tag.decode())
        return next(iterator)
    globals[b'fightRandomSeed'] = map_({b'next':roll})
    self = lua.table()
    if kind=='SkillHeal':
        expected = fn(globals[b'heal'](value),attack,target,skill)
    elif kind=='BuffHeal':
        expected = fn(self,value,attack,target)
    elif kind=='TargetPower':
        expected = fn(self,target,skill)
    elif kind in ('AttackerPower','KillPower'):
        expected = fn(self,attack,skill)
    elif kind in ('SpellDamage','PhysicalDamage'):
        expected = fn(self,attack,target,skill,value)
    else:
        expected = fn(self,attack,target,skill)
    assert len(tags)==len(rolls)
    cases.append(dict(name=name,kind=kind,attacker=a,target=t,skill=s,baseValue=value,
                      rolls=rolls,skip=skip,expected=expected,tags=tags))

case('hit one below','Hit',t={37:25},rolls=[7499])
case('hit equality','Hit',t={37:25},rolls=[7500])
case('hit skipped','Hit',skip=True)
case('absolute hit success','Hit',a={216:2000},rolls=[1999])
case('absolute hit fallthrough','Hit',a={216:2000},t={37:25},rolls=[2000,7500])
case('absolute dodge success','Hit',t={217:2000},rolls=[1999])
case('crit one below','Critical',a={35:30},t={38:5},rolls=[2499])
case('crit equality','Critical',a={35:30},t={38:5},rolls=[2500])
case('absolute crit falls through','Critical',a={218:2000,35:30},rolls=[2000,2999])
case('anti-crit branches first','Critical',t={219:2000},rolls=[1999])
case('parry one below','Parry',a={39:5},t={36:30},rolls=[2499])
case('parry equality','Parry',a={39:5},t={36:30},rolls=[2500])
case('negative skill heal','SkillHeal',value=-3)
case('negative buff heal','BuffHeal',value=-5.9)
case('attack power','AttackerPower',a={29:2,31:1500,30:1},s={11:3,12:2,13:5000})
case('received power','TargetPower',t={29:1,31:2000,30:2},s={14:4,15:1,16:10000})
case('kill power','KillPower',a={31:1250,30:1},s={10:6})
case('upper physical clamp','PhysicalDamage',a={7:9000},value=100)
case('lower spell clamp','SpellDamage',t={8:9000},value=100)
terms=[[1.5,2],[2.25,3],[10,0]]
fc,_=globals[b'runFc'](lua.table_from([lua.table_from(x) for x in terms]))
star_vm=LuaRuntime(encoding=None,unpack_returned_tuples=True)
transition=star_vm.execute(b"""
local bits,info=...
local bitClass
local function class(src)
    local env=setmetatable({module=function() end,seeall=function() end,super={ctor=function() end},
        require=function(name) assert(name=="lib.BitArray"); return bitClass end},{__index=_G})
    setfenv(assert(loadstring(src)),env)()
    function env:new()
        local o=setmetatable({},{__index=self})
        o:ctor()
        return o
    end
    return env
end
bitClass=class(bits)
local dto=class(info)
return function(elite,prior,value)
    local o=dto:new()
    if elite then o:resetStarNumByBitDecimal(prior) else o:resetStarNum(prior) end
    local previous=o.starNum
    if elite then o:addStarNumByBitDecimal(value) else o:resetStarNum(value) end
    return previous,o.starNum,elite and o.starStatusBitArr:getDecimalValue() or 0
end
""",(args.assets/'lib/BitArray.lua').read_bytes(),(args.assets/'game/struct/copy/CopyInfoDto.lua').read_bytes())
stars=[]
for elite,maximum in [(False,3),(True,7)]:
    for prior in range(maximum+1):
        for value in range(1,maximum+1):
            previous,count,bits=transition(elite,prior,value)
            stars.append([previous,prior if elite else 0,0 if elite else value,value if elite else 0,count,bits])
# Compare actual 4199 control flow with a synthetic active-role snapshot.
fight_vm=LuaRuntime(encoding=None)
logic=(args.assets/'game/battle/fight/FightOperateLogic.lua').read_bytes()
for fn in (b'isBattleOver',b'isFightOver',b'getFightResultData'):
    fight_vm.execute(re.search(rb'^function '+fn+rb'\(.*?^end\b',logic,re.M|re.S)[0])
conclude=fight_vm.execute(b"""
IS_SERVER=true
local function noop() end
FightUtils={fightLog=noop,fightTagLog=noop}
FightReportCreater={getReport=function() return {} end}
return function(h,e,c,r,limit,boundary,more,kind,param,pvp,turn)
    local s={heroTable={},enemyTable={},roleArray={},round=r,round_limit=limit,currentEnemyID=1,
        teamArrayData={arrTeam2={[2]=more==1 and {} or nil},ret={atkTurn=turn}},
        fightConditionInfo={kind,param},undataTeamHeroAndEnemy=noop,getStatisticalDataInfo=noop,
        proxy={_isPVP=pvp==1,setStatisticalDataInfo=noop}}
    for i=1,h+c do s.heroTable[i]={health=1,hp_base=100,isMilitaryCounsellor=i>h} end
    for i=1,e do s.enemyTable[i]={} end
    if not isBattleOver(s,boundary==1) then return 0 end
    if not isFightOver(s) then return 1 end
    return getFightResultData(s).fightReport.appraisal
end
""")
endings=[]
for kind,param in [(0,0),(1,10),(2,10),(3,2),(4,5000)]:
    for h,e,c,r,boundary,more in [(1,1,0,2,0,0),(1,0,0,3,0,0),(0,1,0,3,0,0),
        (0,0,0,3,0,0),(1,0,0,3,0,1),(1,0,1,3,0,1),(0,1,1,3,0,1),
        (2,0,0,3,0,1),(2,0,0,3,0,0),(1,1,0,10,0,0),(1,1,0,10,1,0),(1,0,0,10,0,1)]:
        for pvp,turn in ([(0,1),(1,1),(1,2)] if r==10 and boundary else [(0,1)]):
            row=[h,e,c,r,10,boundary,more,kind,param,pvp,turn]
            endings.append([*row,conclude(*row)])
# Execute the actual normal copy and protagonist path on a small synthetic curve.
xp_vm=LuaRuntime(encoding=None)
for path,methods in [
    ('modules/copy/CopyProxy', ['getCopyExp']),
    ('gamedata/HeroFormationData', ['addExp2MajorHero']),
    ('struct/hero/HeroInfo', ['addExp','_calculateNewLevel','getCommonSkill','getAngrySkill']),
    ('dbReader/LevelUpExpReader', ['_getConfigById','getTotalExpByIdAndLevel',
                                   'getLevelByTotalExp','checkLevelCanUp'])]:
    code=(args.assets/'game'/(path+'.lua')).read_bytes()
    for method in methods:
        xp_vm.execute(re.search(rb'^function '+method.encode()+rb'\(.*?^end\b',code,re.M|re.S)[0])
earn=xp_vm.execute(b"""
local function noop() end
local curve={exp_0=0,exp_1=20,exp_2=35,exp_3=45}
return function(level,total,reward)
    local user={level=level,exp=total,levelMax=4,
        setExp=function(s,v) s.exp=v end,setLevel=function(s,v) s.level=v end}
    local hero=setmetatable({level=level,exp=total,record={exp_id=2},isProtagonist=true,
        _saveHistroyExpInfo=noop,heroAttrInfo={setCalculateFlag=noop},updateRecommendFc=noop},{__index=_G})
    g={mainData={userdata=user,herosData={getMajorHeroInfo=function() return hero end}},
       databaseManager={levelUpExpReader=setmetatable({getRowById=function() return curve end},{__index=_G}),
           copyReader={getCopyInfoById=function() return {exp_1=999,exp_1_hero=reward} end}}}
    local _,delta=getCopyExp({curCopyId=102})
    addExp2MajorHero({},delta)
    assert(user.level==hero.level and user.exp==hero.exp)
    return user.level,user.exp
end
""")
progress=[[level,total,reward,*earn(level,total,reward)]
          for level,total in [(1,0),(1,19),(2,20),(2,54),(3,55),(3,99),(4,100)]
          for reward in (0,1,12,20,55,200)]
hero_choice=xp_vm.execute(b"""
return function(mask)
    local function bitOn(n) return math.floor(mask/2^n)%2==1 end
    local hero={htid=999,isProtagonist=bitOn(0),is_awakeChange=bitOn(1),is_goldMax=bitOn(2),
        is_darkGoldMax=bitOn(3),record={com_atk=11,angry_atk=12,
            awake_com_atk=bitOn(4) and 13 or nil,awake_angry_atk=bitOn(5) and 14 or nil},
        heroAttrInfo={replace_common_skill=bitOn(6) and 15 or nil,replace_anger_skill=bitOn(7) and 16 or nil}}
    g={mainData={starSoulData={getAngrySkillId=function() return bitOn(8) and 17 or nil end},
        jointSkillData={getJointSkillItem=function(_,tid)
            assert(tid==999)
            if bitOn(9) then return {getCurrentSkillId=function() return 18 end} end
        end}}}
    local a,al=getCommonSkill(hero)
    local b,bl=getAngrySkill(hero)
    assert(al==1 and bl==1)
    return a,b,al
end
""")
hero_choices=hashlib.sha256(bytes(v for mask in range(1024) for v in hero_choice(mask))).hexdigest()
skills_vm=LuaRuntime(encoding=None)
for path,methods in [
    ('skill/BaseSkill',['init','initAttrs']),
    ('skill/SkillFactory',['creatSkill','_creatChildSkills','_creatPreAddBuffers',
                           '_creatFinalAddBuffers','getBuffDefaultLevel','_checkSkillFatal']),
    ('unit/BaseUnit',['initSkill','updateArrSkill'])]:
    code=(args.assets/'game/battle'/(path+'.lua')).read_bytes()
    for method in methods:
        skills_vm.execute(re.search(rb'^function '+method.encode()+rb'\(.*?^end\b',code,re.M|re.S)[0])
prepare=skills_vm.execute(b"""
local function new()
    return setmetatable({jointSkill_angry_atk_addition={},skill_damage_add={}},{__index=_G})
end
BaseSkill={new=new}
classMap={[1]=BaseSkill,[2]=BaseSkill,[3]=BaseSkill,[5]=BaseSkill}
SkillFactory={ins=function() return _G end}
Logger={showFatal=error}
return function(kind,level)
    local function record(id)
        return {id=id,type=id==11 and kind or 2,attribute_init={{1,12},{1,18},{2,7}},
            attribute_grow={{1,2.5},{2,-1},{1,1}},pre_add_buffers={41,42},final_add_buffers={43},
            child_skill_id={12},phase_coef={3000,7000}}
    end
    g={databaseManager={skillReader={getRecord=function(_,id) return record(id) end}}}
    local unit=new()
    initSkill(unit,{{11,level,{{12,4}},{{41,7}},{{44,8}},{['1']=5},{['1']=-2}}})
    local a,b,c=unpack(unit.arrSkill)
    return a.attrs[1],a.attrs[2],a.base_execute_count,a.pre_add_buffers[1][2],
           a.pre_add_buffers[3][2],a.final_add_buffers[1][2],a.final_add_buffers[2][2],
           b.level,c.level,c.pre_add_buffers[1][2],#unit.arrSkill,#unit.trigger_skills,
           #unit.passive_skills,unit.realAngry_atk and unit.realAngry_atk.id or 0,
           unit.realCom_atk and unit.realCom_atk.id or 0
end
""")
skills=[[kind,level,*prepare(kind,level)] for kind in (1,2,3,5) for level in (1,2,7,30)]
trigger_vm=LuaRuntime(encoding=None)
for path,methods in [
    ('skill/BaseSkill',['getSuccessPer']),
    ('skill/SKillTrigger',['init','getTriggerSuccess','getSkillType','getIndexByPosition','getExtraPerBySkill','delExecuteCount']),
    ('unit/BaseUnit',['checkTriggerSkills']),
    ('fight/fightManager/FightSkillManager',['sendTriggerEvent'])]:
    code=(args.assets/'game/battle'/(path+'.lua')).read_bytes()
    if path=='skill/SKillTrigger':
        trigger_vm.execute(re.search(rb'^TRIGGER_TYPE = \{.*?^\}',code,re.M|re.S)[0])
    for method in methods:
        trigger_vm.execute(re.search(rb'^function '+method.encode()+rb'\(.*?^end\b',code,re.M|re.S)[0])
dispatch=trigger_vm.execute(b"""
local function noop() end
LuaAssert=assert
super={init=noop}
FightUtils={fightLog=noop,fightTagLog=noop}
g={buffConst={},buffManager={fireBuff=noop}}
function clone(t) local copy={} for k,v in pairs(t) do copy[k]=v end return copy end
local a={position=12,teamId=1,getAttrs=noop}
local b={position=6,teamId=2,getAttrs=noop}
local function skill(id,kind,revive,motion,limit,count)
    local s=setmetatable({id=id,record={id=id,trigger_condition=9,damage_type=kind,is_revive_skill=revive,
        motion_id=motion,round_execute=limit,execute_count=count}},{__index=_G})
    s:init()
    return s
end
local all={skill(11,1,0,nil,1,2),skill(12,101,1,42,nil,3),skill(13,5,1,nil,0,1),skill(14,2,1,nil,nil,nil)}
a.heroUnit={checkTriggerSkills=checkTriggerSkills,trigger_skills={all[1],all[2],all[3]},bingfu_skill_unPer={[11]=1000}}
b.heroUnit={checkTriggerSkills=checkTriggerSkills,trigger_skills={all[4]},bingfu_skill_unPer={[14]=6000}}
_FIGHTLOGIC={currentHeroID=1,teamArrayData={arrTeam1={{arrHero={a},arrBingFuPer={['1']=3500}}},
    arrTeam2={{arrHero={b},arrBingFuPer={['5']=3000}}}}}
return function(event,round,attack,previous,roll,blocked,outside)
    local trace={}
    fightRandomSeed={next=function(_,lo,hi,tag)
        assert(lo==0 and hi==10000 and tag=="R_5")
        table.insert(trace,tag)
        return roll
    end}
    for _,s in ipairs(all) do s.trigger_target_range_map=s.id==outside and {} or {[a]=true} end
    local f={round=round,attackRoundNum=attack,heroTable={a},enemyTable={b},triggerSkillConditionMap={[event]=true},
        undataTeamHeroAndEnemy=noop,currentTriggerMotionSkill={},currentSkillAarray={},lastSkill={record={type=previous}},
        checkBuffStates=function(_,owner,s) table.insert(trace,'B'..s.id) return s.id~=blocked end}
    sendTriggerEvent({},f,event,a,nil,nil,false)
    for _,q in ipairs({f.currentSkillAarray,f.currentTriggerMotionSkill}) do
        table.insert(trace,'Q')
        for _,info in ipairs(q) do table.insert(trace,info[2].id) end
    end
    for _,s in ipairs(all) do
        table.insert(trace,table.concat({s.execute_count,s.triggerRound or 0,s.triggerExecutedNum or 0,s.triggerAttackRound or 0},'/'))
    end
    return table.concat(trace,',')
end
""")
events=[(8,1,1,0,0,0,0),(9,1,2,0,8000,12,14),(9,1,3,6,7999,0,0),(9,1,4,7,7999,0,11),
        (9,1,5,0,7999,0,0),(9,1,6,0,0,12,0),(9,2,7,0,10000,0,0),(9,2,8,0,0,11,0),
        (9,2,9,0,7999,0,0),(9,3,10,0,0,0,0),(9,4,11,0,6999,0,0)]
triggers=[[*event,dispatch(*event).decode('ascii')] for event in events]
target_vm=LuaRuntime(encoding=None)
selector_methods=[
    ('FightConfig',['getDistancePriorityByX','getDistancePriorityByY']),
    ('FightRole',['getHPPercentage','getSkillPower','getHP','getGeneralAtkBase','getMeleeDefBase']),
    ('FightTargetsSelecter',['getTargets','sortTargets','getTargetsByBaseTargetArea','getTargetByMatrix',
        'getTargetByHealthOrAnger','getTargetByDistance','getTargetByDistance2','getTargetByRandom',
        'getTargetByRandomTowRow','getTargetByFirstColumn','getTargetByBackColumn'])]
for path,methods in selector_methods:
    code=(args.assets/'game/battle/fight'/(path+'.lua')).read_bytes()
    for method in methods:
        target_vm.execute(re.search(rb'^function '+method.encode()+rb'\(.*?^end\b',code,re.M|re.S)[0])
select_targets=target_vm.execute(b"""
FightUtils={fightLog=function() end,fightTagLog=function() end}
function clone(t) local copy={} for k,v in pairs(t) do copy[k]=v end return copy end
local point={__sub=function(a,b) return {x=a.x-b.x,y=a.y-b.y} end}
local function role(pos,x,y,hp,base,power,enemy,main,mc)
    local unit={getAttr=function(_,key) return (pos*key+7)%17 end}
    return setmetatable({position=pos,positionInGrid=setmetatable({x=x,y=y},point),
        health=hp,hp_base=base,SkillPower=power,isEnemy=enemy,record={isProtagonist=main and 1 or 0},
        isMilitaryCounsellor=mc,heroUnit=unit},{__index=_G})
end
return function(area,special,num,remove,casterIndex,scenario,mask,typeId)
    local a=role(6,4,2,60,100,3,false,true)
    local b=role(7,4,3,70,140,1,false)
    local c=role(11,3,2,20,200,3,false)
    local d=role(12,7,2,30,60,4,true)
    local e=role(13,7,3,30,100,4,true,scenario~=1)
    local f=role(16,8,4,40,80,1,true)
    local g1=role(17,8,3,90,100,2,true)
    local m1,m2=role(20,1,3,10,10,1,false,false,true),role(21,10,3,10,10,1,true,false,true)
    local live={f,b,g1,c,d,a,e}
    if scenario==2 then live={f,b,g1,c,a} end
    if scenario==3 then live={b,c,d,a,e} end
    if scenario==4 then live={a,d} end
    local dead={role(18,8,2,0,100,1,true),role(8,4,4,0,100,0,false)}
    _FIGHTLOGIC={getMilitaryCounsellor=function() return {m1,m2} end}
    local caster=({a,d,m1})[casterIndex]
    local target={id=area==1 and 101 or 102,base_target_area=area,special=special,number=num,
        is_remove_caster=remove,range={},type=typeId}
    if mask==1 then for i=1,81 do target.range[i]=(i==41 or i==42 or i==50) and 1 or 0 end end
    g={databaseManager={targetReader={getInfoById=function() return target end}}}
    local trace={}
    fightRandomSeed={next=function(_,lo,hi,tag)
        table.insert(trace,tag..'/'..lo..'/'..hi)
        return hi-1
    end}
    local results=getTargets(_G,caster,target.id,live,dead)
    table.insert(trace,'T')
    for _,role in ipairs(results) do table.insert(trace,role.position) end
    return table.concat(trace,',')
end
""")
selectors=[(area,0,2,remove,caster,1,0,1)
           for area in (1,2,3,4,7,8,9,10) for remove in (0,1) for caster in (1,2)]
selectors+=[(3,special,num,0,1,0,0,1) for special in range(1,22) for num in (1,2)]
selectors+=[(3,special,1,0,1,scenario,0,1) for special in (7,10,17,19,20,21) for scenario in (2,3,4)]
selectors+=[(1,0,1,0,caster,0,1,1) for caster in (1,2)]
selectors+=[(area,0,2,0,1,0,0,2) for area in (2,3,4)]+[(1,0,1,0,3,0,0,1)]
targets=[[*case,select_targets(*case).decode('ascii')] for case in selectors]
random_vm=LuaRuntime(encoding=None)
random_source=(args.assets/'lib/RandomSeed.lua').read_bytes()
random_vm.execute(random_source[random_source.index(b'm = math.pow'):])
random_trace=random_vm.execute(b"""
return function(seed,steps)
    local rng=setmetatable({},{__index=_G})
    rng:setSeed(seed)
    local trace={}
    for i=1,steps do
        local bounds={{1,6,'R_2'},{1,5,'R_2'},{0,10000,'R_5'},{0,10000,'R_7'},
            {2,4,'R_1'},{1,1},{-3,3,'test'},{0,10000,'R_8'}}
        local row=bounds[(i-1)%#bounds+1]
        local value=rng:next(unpack(row))
        local data=rng.randomSeed_list[i]
        assert(value==data.value and data.num==i and rng:getNum()==i)
        trace[i]=table.concat({data.num,data.temp,row[1],row[2],data.des,value},'/')
    end
    return table.concat(trace,',')
end
""")
streams=[]
for seed in (0,1,100000,123456789,2147483647,2147483648,4294967295):
    encoded=random_trace(seed,1024)
    streams.append([seed,1024,hashlib.sha256(encoded).hexdigest()])
buff_vm=LuaRuntime(encoding=None)
def slices(path,methods):
    src=(args.assets/'game'/(path+'.lua')).read_bytes()
    return b'\n'.join(re.search(rb'^(?:local )?function '+name.encode()+rb'\(.*?^end\b',src,re.M|re.S)[0]
                      for name in methods)
buff_vm.execute(slices('battle/fight/FightRole',['initBuffStates','checkBuffStates']))
buff_vm.execute(b'roleCheck=checkBuffStates')
buff_vm.execute(slices('battle/fight/FightOperateLogic',['checkBuffStates']))
buff_vm.execute(slices('battle/buffs/manualBuffs/BasicBuff',['changeState','runBuff','removeBuff','removeAndCleanup']))
buff_vm.execute(b'super={runBuff=runBuff,removeBuff=removeBuff}')
buff_vm.execute(b'local BUFF_STATE_KEY="is_force_dodge"\n'+
    slices('battle/buffs/manualBuffs/BuffForceDodge',['runBuff','removeBuff','onForceDodgeTriggered']))
buff_vm.execute(slices('manager/BuffManager',['_removeBuffFromHero','removeBuffByID']))
buff_vm.execute(slices('battle/unit/UnitCalculator',['isHitTheTarget']))
state_step=buff_vm.execute(b"""
IS_SERVER=true
local function noop() end
FightUtils={fightLog=noop,fightTagLog=noop}
removeBuffFromVisibleQue=noop
releaseBuffCount=noop
g={buffManager={removeBuffByID=removeBuffByID}}
local hero={hid=1,checkBuffStates=roleCheck,changeBuffStateByProto=noop,realCom_atk={},realAngry_atk={}}
initBuffStates(hero)
_FIGHTLOGIC={getHeroByID=function() return hero end}
config={max_absolute_hit=10000}
Scale=10000
local rolls=0
fightRandomSeed={next=function(_,lo,hi,tag) assert(tag=='R_11') rolls=rolls+1 return 0 end}
local function gate(skill) return checkBuffStates({},hero,skill) and 1 or 0 end
return function(op,key,value)
    local hit=-1
    if op=='add' or op=='dodge' then
        local dodge=op=='dodge'
        local data={id=key,effect_state=dodge and 163 or 1}
        if dodge and value>=0 then data.effect_data=value end
        local state=dodge and {is_force_dodge=1} or {is_ban_com_atk=1,is_ban_rage_atk=value,is_ban_trig_atk=1}
        local buff={RunNum=0,key_id=key,buffData=data,hero=hero,_effectStateConfig=state,
            changeAttribute=noop,changeState=changeState,getEffectData=function() return value end,
            runBuff=dodge and runBuff or super.runBuff,removeBuff=dodge and removeBuff or super.removeBuff,
            removeAndCleanup=removeAndCleanup,onForceDodgeTriggered=dodge and onForceDodgeTriggered or nil}
        hero.buffsArray[key]=buff
        table.insert(hero.buffsList,buff)
        buff:runBuff()
    elseif op=='repeat' then hero.buffsArray[key]:runBuff()
    elseif op=='remove' then removeBuffByID(hero,key)
    else
        local attacker={getAttr=function(_,k) return k==216 and 10000 or 0 end}
        local target={hid=1,getAttr=function() return 0 end}
        hit=isHitTheTarget({},attacker,target,{record={skip_dodge=value}}) and 1 or 0
    end
    local states=hero.buffStates
    return states.is_ban_com_atk,states.is_ban_rage_atk,states.is_ban_trig_atk,states.is_force_dodge,
        #hero.buffsList,gate(hero.realCom_atk),gate(hero.realAngry_atk),gate({record={type=3}}),
        gate({record={type=3,is_oppose_debuff=0}}),hit,rolls
end
""")
actions=[('add',1,2),('repeat',1,0),('add',2,0),('remove',1,0),('remove',2,0),('remove',2,0),
         ('dodge',3,2),('dodge',4,1),('hit',0,1),('hit',0,0),('repeat',3,0),('hit',0,0),
         ('hit',0,0),('hit',0,0),('dodge',5,-1),('hit',0,0),('hit',0,0),('remove',5,0),
         ('dodge',6,0),('hit',0,0),('hit',0,0)]
buffs=[[op,key,value,*state_step(op.encode(),key,value)] for op,key,value in actions]
buff_vm.execute(slices('manager/BuffManager',['chackIsHitPercent']))
buff_vm.execute(slices('battle/buffs/manualBuffs/BasicBuff',['createMaxRoundNum','undateRoundNum']))
buff_vm.execute(slices('battle/fight/FightOperateLogic',['getSkillRateByTeamId']))
manager=(args.assets/'game/manager/BuffManager.lua').read_bytes()
mapped={int(x) for x in re.findall(rb'^manualBuffsMap\[(\d+)\]',manager,re.M)}
assert not mapped.intersection({1,4,5,9,10,13}) and 163 in mapped
buff_vm.execute(re.search(rb'^MAXNUM = \d+', (args.assets/'game/battle/buffs/manualBuffs/BasicBuff.lua').read_bytes(),re.M)[0])
timed=buff_vm.execute(b"""
return function(rate,jingli,hit,weight)
    local trace={}
    _FIGHTLOGIC={getSkillRateByTeamId=getSkillRateByTeamId,skillRate={['1']=rate}}
    fightRandomSeed={next=function(_,lo,hi,tag)
        table.insert(trace,tag..'/'..lo..'/'..hi)
        return tag=='R_3' and hit or weight
    end}
    local data={last_rounds={{0,1},{2,3},{1,0},{3,2}},is_jingli_buff=jingli==1 or nil}
    if chackIsHitPercent(data,{}, {teamId=1}, {},1) then
        local buff={buffData=data,addRound=1,skillPosition=7}
        local active=true
        g.buffManager.removeBuffByID=function() active=false end
        createMaxRoundNum(buff)
        for _,tick in ipairs({{1,49},{2,6},{2,7},{5,3},{5,4},{100,1}}) do
            if active then undateRoundNum(buff,unpack(tick)) end
            table.insert(trace,buff.addRound..'/'..buff.last_rounds..'/'..(active and 1 or 0))
        end
    end
    return table.concat(trace,',')
end
""")
timings=[[rate,flag,hit,weight,timed(rate,flag,hit,weight).decode('ascii')]
         for rate,flag,hit in [(0,0,0),(4500,0,4501),(4500,0,4500),(10000,0,10000),(0,1,9999)]
         for weight in (1,2,4,5,6)]
buff_vm.execute(slices('manager/BuffManager',['chackIsimmune','chackIsAllowAdd','checkIsBan','getBuffByID',
    'getBuffByOriginalID','addBuffByOverrideRuleTwo','addBuffByOverrideRuleFour','addBuff']))
stack=buff_vm.execute(b"""
LuaAssert=assert
local function noop() end
local hero={buffsArray={},buffIDsArray={},getImmunedBuffIdById=noop,showDeclareCharacter=noop,teamId=1,
    checkBuffStates=roleCheck}
local trace,key,weight
function createManualBuff(_,_,data)
    local buff={key_id=key,buffData=data,base_count=data.base_count,changeAttribute=noop,removeBuffRes=noop}
    createMaxRoundNum(buff)
    return buff
end
function addToHero(h,buff)
    h.buffsArray[buff.key_id]=buff
    local id=buff.buffData.id
    h.buffIDsArray[id]=(h.buffIDsArray[id] or 0)+1
end
function removeBuffByID(h,k)
    local id=h.buffsArray[k].buffData.id
    h.buffIDsArray[id]=h.buffIDsArray[id]-1
    h.buffsArray[k]=nil
end
_FIGHTLOGIC={getSkillRateByTeamId=getSkillRateByTeamId}
fightRandomSeed={next=function(_,lo,hi,tag)
    table.insert(trace,tag)
    return tag=='R_3' and 10000 or weight
end}
return function(index,id,kind,prototype,priority,count,draw,immune)
    local data={id=id,same_cast_type=kind,prototype_id=prototype,overlap_piority=priority,base_count=count,
        same_type=2,type=id%2+1,effect_state=4,special_immune_buff_id=77,last_rounds={{1,1},{2,1},{3,1}}}
    g.databaseManager={bufferReader={getInfoById=function() return data end}}
    hero.immuneBuffIds=immune==3 and {{77}} or immune==4 and {{4}} or {}
    hero.immuneBuffRealIds=immune==5 and {{id}} or {}
    hero.immuneIds=immune==6 and {4} or {}
    hero.buffStates={is_ImmuneBuff=immune==1 and 1 or 0,is_ImmuneDebuff=immune==2 and 1 or 0}
    trace,key,weight={},index,draw
    addBuff(hero,hero,id,1,2,{},1)
    table.insert(trace,'A')
    for i=1,index do
        local b=hero.buffsArray[i]
        if b then table.insert(trace,table.concat({i,b.buffData.id,b.base_count,b.last_rounds},'/')) end
    end
    return table.concat(trace,',')
end
""")
attempts=[(41,1,1,0,1,1,2),(40,1,1,0,1,1,1)]
attempts+=[(40+i%2,1,1,0,1,1,i) for i in (3,4,5,6)]
attempts+=[(40,1,1,2,1,2,0),(40,1,1,2,1,2,0),(42,2,1,1,2,3,0),
           (43,2,1,2,1,1,0),(44,2,1,2,2,1,0),(45,2,1,3,1,1,0)]
attempts+=[(50+kind,kind,kind,0,1,w,0) for kind,draws in [(3,[1,2,3]),(4,[1,1,1,3,2]),(5,[1,3,3])]
           for w in draws]
stacks=[[*a,stack(i,*a).decode('ascii')] for i,a in enumerate(attempts,1)]
# Exercise the actual round and dispatch functions up to sentSkill/goNextRound.
# The harness supplies ordinary PvE roles only, with no trigger, pet or damage callbacks.
round_vm=LuaRuntime(encoding=None)
round_vm.execute(slices('battle/fight/FightOperateLogic',[
    'fightRound','undataTeamHeroAndEnemy','getNextSkillRole','reSortnomalSkillQueue','attackRound',
    'checkBuffStates','addAngrySkillToQueue','removeFromAngrySkillToQueue','updataHealthPercent']))
round_vm.execute(slices('battle/fight/fightManager/FightSkillManager',[
    'getFireHero','getRoleOfEffectSkillAndArgs','isFireRangeCureSkill']))
round_trace=round_vm.execute(b"""
IS_SERVER=true
local function noop() end
sendNotification=noop
FightUtils={fightLog=noop,fightTagLog=noop}
FightReportCreater={insertRageQueue=noop,deleteRageQueue=noop}
fightSkillManager={sendTriggerEvent=noop,addAngrySkillByRageQuene=noop,
    isFireRangeCureSkill=isFireRangeCureSkill,getRoleOfEffectSkillAndArgs=getRoleOfEffectSkillAndArgs}
g={buffConst={},fightNote={},buffManager={undateRoundNum=noop,undateBuffCount=noop}}
return function(turn,auto,health,scenario)
    local s=setmetatable({roleArray={},isReamDirty=true,round=0,round_limit=10,skillIndex=0,attackRoundNum=0,
        proxy={_fightBaseData={}},teamArrayData={ret={atkTurn=turn}},nomalSkillQueue={},angrySkillQueue={},autoAttack=auto==1,
        checkCollec=noop,_godAnimalSkillManager={nextFightRound=noop},_topAnimalManager={nextFightRound=noop},
        getNextSkillFromArray=noop,resetHeroTrigerCurRound=noop,_checkGodAnimalSkill=noop,
        isBattleOver=noop,getSkillDialogID=noop,getMilitaryCounsellor=function() return {} end,
        sentSkill=noop,goNextRound=noop,heroHealthPercentInfo={{100,health},{100,health}}},{__index=_G})
    for _,id in ipairs({4,7,2,6,3,5,1}) do
        local v={hid=id,position=id,isEnemy=id>4,maxGildedEnergy=0,SkillPower=id==7 and 99 or 100,
            fireNumOfAngerSkill=0,fireNumOfNomalSkill=0,changeRageEffectType=noop,
            isDeath=function(r) return r.dead end,
            checkBuffStates=function(r,k) return r[k] end,record={},
            realCom_atk={record={type=2,channel=1}},realAngry_atk={record={type=1,channel=id==2 and 3 or 1}}}
        if id==4 then v.record.rage_skill_limit=0 end
        if id==5 then v.record.rage_skill_limit=2 end
        if id==3 then v.is_ban_rage_atk=true end
        if id==6 then v.is_ban_com_atk=true end
        if scenario==4 and id==2 then v.realCom_atk=nil; v.realAngry_atk=nil end
        s.roleArray[id]=v
    end
    s:fightRound()
    local trace={}
    if scenario~=0 then
        getFireHero(fightSkillManager,s)
        getFireHero(fightSkillManager,s)
    end
    if scenario==1 then s.roleArray[1].dead=true end
    if scenario==2 then s.roleArray[5].dead=true end
    if scenario==3 then
        s.roleArray[1].SkillPower=99
        s.roleArray[5].is_ban_rage_atk=true
        s:removeFromAngrySkillToQueue()
    end
    if scenario==5 then s.roleArray[1].SkillPower=99; s.roleArray[5].is_ban_rage_atk=true end
    if scenario==6 then s.roleArray[2].dead=true; s.roleArray[6].dead=true end
    while s:getNextSkillRole(true) do
        local peek=s:getNextSkillRole(true)
        s:attackRound()
        local v=s.currentSkillRole
        assert(v==peek and #trace<30)
        trace[#trace+1]=table.concat({v.hid,v.prepareSkill.record.type,v.attackIndex,
            v.numOfAngerSkill,v.isFireFail and 0 or 1},':')
    end
    return table.concat(trace,',')
end
""")
turns=[[side,auto,hp,case,round_trace(side,auto,hp,case).decode('ascii')]
       for side in (1,2) for auto in (0,1) for hp in (80,81) for case in range(7)]
# End the sentSkill slice immediately after its two resetHeroTrigerCurSkill branches.
# This keeps target and cost gates intact while excluding downstream damage logic.
cast=slices('battle/fight/FightOperateLogic',['sentSkill'])
boundary=b'    if(not IS_SERVER)then\n      self.skillNeedCompleteHurtCountTable[skill]'
assert cast.count(boundary)==1
round_vm.execute(cast.split(boundary)[0]+b'\n  end\nend')
round_vm.execute(slices('battle/fight/FightRole',['changeSavePower']))
power_trace=round_vm.execute(b"""
local function noop() end
fightSkillManager.isAddChild=noop
return function(cost,override,targets,ban,delta,block)
    local hero={rage_base=200,SkillPower=135,changeRageEffectType=noop,updataProgressBar=noop,
      _invalidateAttrsCache=noop,changeSavePower=changeSavePower,realAngry_atk={record={type=1,rage_cost=cost}},
      checkBuffStates=function(_,key)
        return (key=="is_ban_rage_atk" and ban==1) or (key=="is_ban_add_rage" and block==1)
      end}
    if override>=0 then hero.rage_cost=override end
    FightTargetsSelecter={getTargets=function() return targets==0 and {} or {hero} end}
    local fired=0
    local s={isBattleOver=noop,checkBuffStates=checkBuffStates,getSkillData=noop,
        resetHeroTrigerCurSkill=function() fired=1 end}
    sentSkill(s,hero,hero.realAngry_atk)
    local after=hero.SkillPower
    local actual=hero:changeSavePower(delta)
    return table.concat({fired,after,actual,hero.SkillPower},':')
end
""")
powers=[]
for cost,override in [(120,-1),(120,40),(100,120),(100,0),(160,-1),(0,-1)]:
    for target_count,ban in [(0,0),(1,0),(1,1)]:
        for delta,block in [(95,0),(95,1),(-150,1),(0,0)]:
            args_power=[cost,override,target_count,ban,delta,block]
            powers.append([*args_power,power_trace(*args_power).decode('ascii')])
health_vm=LuaRuntime(encoding=None)
health_vm.execute(slices('battle/fight/FightRole',['changeHealth','changeGildedEnergyPower','isDeath',
    'updataNumOfBeDamage','updataNumOfDamage','updataNumOfCure']))
health_vm.execute(slices('battle/fight/FightOperateLogic',['resetHeroTrigerCurSkill','updataHealthPercent']))
health_vm.execute(slices('battle/fight/fightManager/FightTeamAttrManager',[
    'getOwnTeamAllAttrByHero','getOwnTeamAllAttr','getEnemyTeamAllAttr','changeOwnTeamAttr']))
health_vm.execute(slices('battle/buffs/manualBuffs/BuffNumShield',['updataShieldNum']))
health_trace=health_vm.execute(b"""
IS_SERVER=true
local function noop() end
sendNotification=noop
FightUtils={fightLog=noop,fightTagLog=noop}
g={buffConst={},fightNote={},fightConst={FTT_SELF=1,FST_DEATH=2,armatureAction={}},
   buffManager={removeBuffByID=function(hero,id) assert(hero.numshields[1].key_id==id); table.remove(hero.numshields,1) end}}
local flags={"is_super","is_bless","is_curse","is_ban_damage","is_ban_heal","is_ign_ignore_super",
    "is_ignore_shield","is_undead"}
local function wrap(t) return setmetatable(t,{__index=_G}) end
return function(amount,mask,mode,protect,cap,callback)
    local hero=wrap({health=60,hp_base=100,teamId=1,isEnemy=false,damageLimit={},cureLimit={},
        checkBuffStates=function(r,k) return r[k] end,showDeclareCharacter=noop,beAttack=noop,
        _invalidateAttrsCache=noop,deathAction=noop,updataProgressBar=noop,numOfBeDamage=0,numshields={},
        curGildedEnergy=0,maxGildedEnergy=0,changeGildedEnergyArr={}})
    local source=wrap({hid=9,numOfDamage=0,numOfCure=0,checkBuffStates=function(_,k)
        return k=="is_ignore_super" and (mode==1 or mode==2) end})
    for i,k in ipairs(flags) do hero[k]=bit.band(mask,2^(i-1))~=0 end
    if cap==1 then hero.damageLimit={{numLimit=35}}; hero.cureLimit={{numLimit=15}} end
    FightTeamAttrManager=wrap({_ownTeamAttrs={all_shield=0},updateAllTeamEffect=noop})
    if protect==1 or protect==2 then
        FightTeamAttrManager._ownTeamAttrs.all_shield=15
        for i,n in ipairs({12,30}) do
            hero.numshields[i]=wrap({key_id=i,shieldNum=n,hero=hero})
        end
    end
    if protect>=2 then hero.curGildedEnergy=20; hero.maxGildedEnergy=50 end
    local calls=0
    _FIGHTLOGIC=wrap({round=1,hasGildTable={{hero},{}},heroHealthPercentInfo={{100,60}},
        fightSkillManager={sendTriggerEvent=function()
            calls=calls+1
            if callback==1 then hero.is_undead=true end
        end}})
    local trace={}
    for i,amountNow in ipairs({amount,-5,-7}) do
        if i==3 then source.hid=10 end
        _FIGHTLOGIC:resetHeroTrigerCurSkill(source)
        local result=hero:changeHealth(amountNow,false,false,mode~=3 and source or nil,nil,true,mode==2)
        local dead=hero:isDeath()
        trace[i]=table.concat({result,hero.health,hero.hpChangeCount or 0,hero.numOfBeDamage,
            source.numOfDamage,source.numOfCure,FightTeamAttrManager._ownTeamAttrs.all_shield,
            hero.numshields[1] and hero.numshields[1].shieldNum or 0,#hero.numshields,
            hero.curGildedEnergy,calls,dead and 1 or 0},':')
        if dead then break end
    end
    return table.concat(trace,',')
end
""")
health_inputs=[(d,m,mode,0,0,0) for d in (-85,70) for m in (0,1,2,4,6,8,16,24,40,128)
               for mode in (0,1,2,3)]
health_inputs+=[(d,m,0,p,0,0) for d in (-8,-15,-20,-21,-27,-42,-57,-77,-90,-150,70)
                for m in (0,64) for p in (1,2,3)]
health_inputs+=[(d,m,0,0,1,0) for d in (-120,120) for m in (0,2,4,6)]
health_inputs+=[(-60,0,0,0,0,1),(-180,0,0,1,0,1),(-12.5,0,0,1,0,0),(-60.5,0,0,1,0,0)]
health_cases=[[*vals,health_trace(*vals).decode('ascii')] for vals in health_inputs]
health_vm.execute(slices('battle/fight/FightUtils',['damageCalculate']))
phase_trace=health_vm.execute(b"""
andBit=bit.band
return function(total,weights,server,simple)
    IS_SERVER=server
    g.isSimpleShow=simple
    local parts={}
    local skill={record={channel=1,phase_coef=weights,shock={}},phase_coef_sum=10000,skillData={atk=1}}
    local info={hp=total,phaseNum=#weights,reType=0}
    local logic={getHeroByID=function() return {isEnemy=false} end}
    local role={changeHealth=function(_,hp) parts[#parts+1]=hp; return hp end}
    local hits=(server or simple) and 1 or math.max(1,#weights)
    for i=1,hits do damageCalculate(nil,logic,role,skill,info,i) end
    assert(info.realHp==total and skill.skillData.realHp==total)
    return table.concat(parts,',')
end
""")
phase_cases=[]
for weights in ([],[10000],[4000,6000],[3333,3333,3334],[0,5000,5000],[2500,7500,0]):
    for total in (-101,-3,-1,0,1,29,101):
        traces=[phase_trace(total,health_vm.table_from(weights),server,simple).decode('ascii')
                for server,simple in [(True,False),(False,True),(False,False)]]
        phase_cases.append([weights,total,*traces])
health_vm.execute(slices('battle/fight/FightRole',['initStateLimit','changeStateLimit','checkStateLimit',
    'checkBuffStates','getLeftGildEnergy','getHasGildedIgnore']))
health_vm.execute(slices('battle/fight/FightOperateLogic',['resetHeroTrigerCurRound']))
health_vm.execute(slices('battle/buffs/manualBuffs/BuffGildedEnergy',['runBuff','removeBuff']))
energy_trace=health_vm.execute(b"""
IS_SERVER=true
local function noop() end
super={runBuff=function() return true end,removeBuff=noop}
local function wrap(t) return setmetatable(t,{__index=_G}) end
return function(limit,ignore,damage,stack)
    local function role(id)
        return wrap({health=1000,hp_base=1000,hid=id,teamId=1,isEnemy=false,damageLimit={},cureLimit={},
            showDeclareCharacter=noop,beAttack=noop,_invalidateAttrsCache=noop,updataProgressBar=noop,
            numOfBeDamage=0,numOfDamage=0,numOfCure=0,numshields={},is_gilded_limit_arr={},
            buffStates={is_gilded_limit=0,is_gilded_super_ignore=0},curGildedEnergy=100,
            maxGildedEnergy=100,changeGildedEnergyArr={}})
    end
    local hero,attacker=role(1),role(2)
    hero:initStateLimit()
    FightTeamAttrManager=wrap({_ownTeamAttrs={},updateAllTeamEffect=noop})
    _FIGHTLOGIC=wrap({round=1,hasGildTable={{hero},{}},heroHealthPercentInfo={{1000,1000}}})
    local function add(target,id,state,value)
        local buff=wrap({key_id=id,RunNum=1,hero=target,buffData={effect_state=state},
            getEffectData=function() return value end})
        assert(buff:runBuff())
        return buff
    end
    add(hero,1,139,limit)
    if ignore>=0 then add(attacker,1,141,ignore) end
    local extra,other
    if stack==1 then extra=add(hero,2,139,1500); other=add(attacker,2,141,2500) end
    local result={}
    for i,d in ipairs({-damage,-15,-11,-20,-31}) do
        if i==3 then
            _FIGHTLOGIC.round=2
            _FIGHTLOGIC:resetHeroTrigerCurRound()
            if extra then extra:removeBuff(); other:removeBuff() end
        end
        local skill={record={id=i<4 and 11 or 12}}
        _FIGHTLOGIC:resetHeroTrigerCurSkill(attacker)
        local delta=hero:changeHealth(d,false,false,attacker,nil,true,false,skill)
        result[i]=table.concat({delta,hero.health,hero.curGildedEnergy,hero.changeGildedEnergyArr[_FIGHTLOGIC.round] or 0,
            hero.hasTrigerGild and 1 or 0,hero.stateLimit.is_hasTrigerGildRound},':')
    end
    return table.concat(result,',')
end
""")
energy_cases=[[cap,ignore,hit,stack,energy_trace(cap,ignore,hit,stack).decode('ascii')]
              for cap in (0,2500,3333,10000) for ignore in (-1,0,5000,15000)
              for hit in (10,25,70,180) for stack in (0,1)]
# A synthetic driver supplies resolved reactions. The reference controls turn
# selection, costs, health and end conditions. It does not choose target IDs.
round_vm.execute(slices('battle/fight/FightOperateLogic',[
    'isBattleOver','isFightOver','getFightResultData','resetHeroTrigerCurRound','resetHeroTrigerCurSkill']))
round_vm.execute(slices('battle/fight/FightRole',['changeHealth','changeGildedEnergyPower','isDeath',
    'updataNumOfBeDamage','updataNumOfDamage','updataNumOfCure']))
for path,methods in selector_methods:
    round_vm.execute(slices('battle/fight/'+path,methods))
config_source=(args.assets/'game/battle/fight/FightConfig.lua').read_bytes()
round_vm.execute(slices('battle/fight/FightConfig',['fightPoint']))
round_vm.execute(re.search(rb'^fightPositionInGrid = \{\}.*?^end\b',config_source,re.M|re.S)[0])
grid_setup=re.search(rb'    self.positionInGrid = fightPositionInGrid.*?^    end\b',
    (args.assets/'game/battle/fight/FightRole.lua').read_bytes(),re.M|re.S)[0]
round_vm.execute(b'function place(self)\n'+grid_setup+b'\nend')
round_vm.execute(b'local next\n'+random_source[random_source.index(b'm = math.pow'):]+
    b'\nfightRandomSeed={setSeed=setSeed,next=next,_doNext=_doNext}')
wave_trace=round_vm.execute(b"""
local function noop() end
local function wrap(t) return setmetatable(t,{__index=_G}) end
FightReportCreater.getReport=function() return {} end
FightTeamAttrManager={getOwnTeamAllAttrByHero=function() return 0 end}
g.fightConst={FST_DEATH=2,FTT_SELF=1}
return function(turn,auto,limit,more,damage,special,seed,channel,count)
    local s=wrap({roleArray={},isReamDirty=true,round=0,round_limit=limit,skillIndex=0,attackRoundNum=0,
        teamArrayData={ret={atkTurn=turn},arrTeam2={[2]=more==1 and {} or nil}},currentEnemyID=1,
        fightConditionInfo={0,0},nomalSkillQueue={},angrySkillQueue={},autoAttack=auto==1,
        proxy={_fightBaseData={},setStatisticalDataInfo=noop},getStatisticalDataInfo=noop,
        checkCollec=noop,_godAnimalSkillManager={nextFightRound=noop},_topAnimalManager={nextFightRound=noop},
        getNextSkillFromArray=noop,_checkGodAnimalSkill=noop,getSkillDialogID=noop,getSkillData=noop,
        getMilitaryCounsellor=function() return {} end,goNextRound=noop,fightSkillManager=fightSkillManager,
        heroHealthPercentInfo={{200,200},{200,200}}})
    _FIGHTLOGIC=s
    local selected
    FightTargetsSelecter={getTargets=function() return {selected} end}
    if special then
        fightRandomSeed:setSeed(seed)
        local rule={id=102,base_target_area=3,special=special,number=count or 1,is_remove_caster=0,range={},type=1}
        g.databaseManager={targetReader={getInfoById=function(_,id) assert(id==102); return rule end}}
        FightTargetsSelecter.getTargets=function(_,hero,id,live,dead,skill)
            local found=getTargets(_G,hero,id,live,dead,skill)
            assert(#found>=1 and #found<=(count or 1))
            selected=found[1]
            return found
        end
    end
    for id=1,4 do
        local v=wrap({hid=id,position=id,isEnemy=id>2,maxGildedEnergy=0,SkillPower=id%2==1 and 100 or 0,
            fireNumOfAngerSkill=0,fireNumOfNomalSkill=0,changeRageEffectType=noop,health=100,hp_base=100,
            rage_base=100,damageLimit={},cureLimit={},updataProgressBar=noop,numOfDamage=0,numOfBeDamage=0,
            numshields={},_invalidateAttrsCache=noop,checkBuffStates=noop,record={},victory=noop,
            deathAction=function(r) s.roleArray[r.hid]=nil; s.isReamDirty=true end,removeTotalDemegeLabel=noop,
            realCom_atk={record={id=12,type=2,channel=1}},
            realAngry_atk={record={id=11,type=1,channel=1,rage_cost=100}}})
        if special then
            v.position=({6,12,8,13})[id]
            v.teamId=id<=2 and 1 or 2
            place(v)
            v.heroUnit={getAttr=function(_,key) return (v.position*key+7)%17 end}
            v.realCom_atk.record.target_id=102
            v.realAngry_atk.record.target_id=102
        end
        s.roleArray[id]=v
    end
    if channel then prepareDirect(s,channel) end
    local trace={}
    s:fightRound()
    while not s:isBattleOver(false) do
        getFireHero(fightSkillManager,s)
        if not s:getNextSkillRole(true) then
            if s:isBattleOver(true) then break end
            s:fightRound()
            getFireHero(fightSkillManager,s)
        end
        selected=s:getNextSkillRole(true).isEnemy and s.heroTable[1] or s.enemyTable[1]
        s:attackRound()
        local v=s.currentSkillRole
        local target=0
        if not v.isFireFail then
            v.isWaiting=false
            target=selected.hid
            if channel then
                local skill=v.prepareSkill
                s.skillNeedCompleteHurtCountTable[skill]=#skill.skillData.arrReaction
                FightUtils:endAttck(s,skill,1)
                local hits={}
                for _,info in ipairs(skill.skillData.arrReaction) do
                    hits[#hits+1]=table.concat({info.def,info.reType,info.hp},'~')
                end
                target=table.concat(hits,'+')
            else
                selected:changeHealth(-damage,false,false,v,nil,true,false,v.prepareSkill)
                selected:isDeath()
            end
        end
        trace[#trace+1]=table.concat({s.round,v.hid,v.prepareSkill.record.id,v.attackIndex,target,
            v.SkillPower,s.heroHealthPercentInfo[1][2],s.heroHealthPercentInfo[2][2]},':')
        if channel then
            for _,r in ipairs(s.all) do trace[#trace]=trace[#trace]..':'..r.health..':'..r.SkillPower end
        end
        assert(#trace<50)
    end
    local result=s:isFightOver() and s:getFightResultData().fightReport.appraisal or 1
    local out=table.concat(trace,',')..'/'..result
    if special then
        for _,d in ipairs(fightRandomSeed.randomSeed_list) do out=out..'/'..d.des..':'..d.value end
    end
    return out
end
""")
waves=[[turn,auto,limit,more,damage,wave_trace(turn,auto,limit,more,damage).decode('ascii')]
       for turn in (1,2) for auto in (0,1) for limit in (1,3) for more in (0,1) for damage in (15,55,110)]
direct_waves=[[turn,special,seed,wave_trace(turn,1,3,0,55,special,seed).decode('ascii')]
              for turn in (1,2) for special in (1,2,3,4,5,6,7,8,9,11,12,13,14,15,16,17,18,19,20,21)
              for seed in ((0,1,2147483647,4294967295) if special==7 else (7,))]
# Execute the complete numeric UnitCalculator path on synthetic role attributes.
# Preserve the sequence across channels, including a guaranteed-hit revive.
attack_vm=LuaRuntime(encoding=None)
attack_vm.execute(source[source.index(b'country_anti_map ='):source.index(b'function ins(')])
attack_vm.execute(source[source.index(b'function determineAttack('):])
attack_vm.execute(b'local next\n'+random_source[random_source.index(b'm = math.pow'):]+
    b'\nfightRandomSeed={setSeed=setSeed,next=next,_doNext=_doNext}')
attack_vm.execute(re.search(rb'^function getVauleInRange\(.*?^end\b',
    (args.assets/'utils/MathUtil.lua').read_bytes(),re.M|re.S)[0])
attack_vm.execute(slices('battle/fight/FightOperateLogic',['getSkillRateByTeamId']))
combat_constants=b"""
Scale=10000
config={hit_arg2=100,dodge_arg2=100,hit_min=100,hit_max=9700,
    critical_arg2=100,anticritical_arg2=100,crtical_min=100,crtical_max=9100,
    parry_arg2=100,antiparry_arg2=100,parry_min=200,parry_max=9500,
    force_melee_arg=2,lead_melee_arg=3,intellect_magic_arg=4,lead_magic_arg=5,
    max_absolute_hit=7500,max_absolute_dodge=7100,max_absolute_critical=7300,max_absolute_anticritical=7200,
    floating_damage=400,shatter_defense=2300,PVPEfloat=700,dodge_reduction_factor=3700,
    Absolute_Damage_nugong={10000,6200,3100},Absolute_Damage_pugong={7100,4600,2300}}
"""
attack_trace=attack_vm.execute(combat_constants+b"""
FightUtils={fightLog=function() end,fightTagLog=function() end}
g={mathUtil={getVauleInRange=getVauleInRange}}
local function unit(n,offset)
    local base=n+offset
    local v={teamId=1,numOfLastSkillDamage=n%2==0 and 910.25 or 0,
        record={country=base%6,isProtagonist=base%5==0 and 1 or 0,is_reserve_hero=base%7==0 or nil}}
    function v:getAttr(i)
        if i>=216 then return (base*811+i*297)%11000 end
        if i>=34 and i<=39 then return (base*13+i*17)%101 end
        if i==109 and n%8==0 then return 0 end
        if i==4 or i==5 then return (base*79+i*113)%2200 end
        if i==9 or i==2 or i==3 then return (base*127+i*283)%1900 end
        if i==7 or i==6 or i==8 then return (base*17+i*53)%400 end
        return (base*307+i*733)%6500-500
    end
    return v
end
return function(n)
    fightRandomSeed:setSeed(n*991)
    _FIGHTLOGIC={getHeroByID=function() end,getSkillRateByTeamId=getSkillRateByTeamId,skillRate={["1"]=8200+n*11}}
    FightTeamAttrManager={getOwnTeamAllAttrByHero=function() return n%3==0 and 170 or 0 end}
    local a,t=unit(n,1),unit(n,4)
    local out={}
    for channel=1,6 do
        local rec={type=n%2+1,channel=channel,damage_type=({0,1,2,3,4,101,102,103})[n%8+1],
            skip_crit=n%5==0 and 1 or 0,skip_parry=n%7==0 and 1 or 0,
            skip_dodge=n%4==0 and 1 or 0,is_replace_baseNum=n%11==0 or nil}
        local skill={record=rec,getAttr=function(_,i)
            if i>=7 and i<=9 then return n%13 end
            return (n*113+i*283)%11000
        end}
        local r=determineAttack(_G,a,t,skill,false,n%3+1)
        out[channel]=table.concat({(r.isHitTheTarget and 1 or 0)+(r.isParry and 2 or 0)+(r.isCrit and 4 or 0),
            r.damage,r.cure_value,r.attackerPower,r.targetPower,r.killPower,r.vampirismNum},':')
    end
    for _,d in ipairs(fightRandomSeed.randomSeed_list) do out[#out+1]=d.des..':'..d.value end
    return table.concat(out,',')
end
""")
attacks=[[n,attack_trace(n).decode('ascii')] for n in range(1,65)]
# Combine the original selector, calculator, report, HP and end-of-cast routines.
# Isolate UI notifications, substitutes and buff callbacks absent from these teams.
round_vm.execute(combat_constants)
round_vm.execute(source[source.index(b'country_anti_map ='):source.index(b'function ins(')])
round_vm.execute(source[source.index(b'function determineAttack('):])
round_vm.execute(re.search(rb'^function getVauleInRange\(.*?^end\b',
    (args.assets/'utils/MathUtil.lua').read_bytes(),re.M|re.S)[0])
round_vm.execute(slices('battle/fight/FightOperateLogic',['getSkillData','addDamageFinalAttr','reduceDamageFinalAttr',
    'getSkillRateByTeamId','heroBeAttcked']))
round_vm.execute(slices('battle/fight/FightReportCreater',['createSkillData']))
round_vm.execute(slices('battle/fight/FightUtils',['damageCalculate','heroBeAttckedComplete','endAttck']))
round_vm.execute(slices('battle/fight/fightManager/FightSkillManager',['handleFinalBuffer','buffsEvents','triggerAttackOverEvents','addAngrySkill']))
round_vm.execute(b"""
local function noop() end
andBit=bit.band
LuaAssert=assert
UnitCalculator=_G
g.mathUtil={getVauleInRange=getVauleInRange}
FightTeamAttrManager.checkAttrModifiedAndNotify=noop
FightUtils.endAttck=endAttck
FightUtils.damageCalculate=damageCalculate
FightUtils.heroBeAttckedComplete=heroBeAttckedComplete
FightReportCreater.createSkillData=createSkillData
fightSkillManager.addAngrySkill=addAngrySkill
fightSkillManager.getFireHero=getFireHero
fightSkillManager.handleFinalBuffer=handleFinalBuffer
fightSkillManager.buffsEvents=buffsEvents
fightSkillManager.triggerAttackOverEvents=triggerAttackOverEvents
fightSkillManager.addBuff=noop
fightSkillManager.removeBuff=noop
fightSkillManager.beforeBuffsEvents=noop
function prepareDirect(s,channel)
    s.getSkillData=getSkillData
    s.isHasSubHero=noop
    s.subHeroShowEnter=noop
    s.checkCanSubstituteHero=noop
    s.corpseArray={}
    s.all={}
    s.getHeroByID=function(self,id) return self.all[id] end
    for id,v in ipairs(s.roleArray) do
        s.all[id]=v
        v.showDeclareCharacter=noop
        v.updataNumOfKill=noop
        v.showDeleteBleedAndPowerAction=noop
        v.getChangeGildedEnergy=function() return 0 end
        v.numOfCure=0
        local changes={}
        v.heroUnit={hid=id,teamId=v.teamId,record={country=id,isProtagonist=0},
            getAbilityType=function() return id%2+1 end,
            getAbilityAttrs=function() return {[51]=2700,[52]=900} end,
            changeAttr=function(_,k,value) changes[k]=(changes[k] or 0)+value end,
            setLastSkillDamage=function(self,n) self.numOfLastSkillDamage=n end,
            getAttr=function(_,k)
                local n=({[7]=id*20,[8]=100-id*20,[109]=27,[42]=5000,[40]=3300,
                    [35]=30,[36]=33,[37]=25})[k] or 0
                return n+(changes[k] or 0)
            end}
        for _,skill in ipairs({v.realCom_atk,v.realAngry_atk}) do
            local r=skill.record
            r.channel=channel
            r.phase_coef={}
            r.shock={}
            r.damage_type=1
            r.is_special_atk=id%2==0 or nil
            r.is_replace_baseNum=channel==2 and r.type==2 or nil
            local a={[1]=r.type==1 and 56 or 37,[10]=67,[11]=35,[13]=10000,[14]=15,
                [16]=10000,[21]=2500,[22]=15000}
            skill.getAttr=function(_,k) return a[k] or 0 end
        end
    end
end
""")
calculated=[[turn,channel,count,seed,wave_trace(turn,1,3,0,None,7,seed,channel,count).decode('ascii')]
            for turn in (1,2) for channel in (1,2,6) for count in (1,2) for seed in (0,39,991)]
with args.output.open('x',encoding='utf8') as file:
    json.dump({'data_kind':'synthetic_inputs_original_luajit_outputs','cases':cases,
               'power':{'terms':terms,'expected':fc},'chapterStars':stars,'endings':endings,
               'playerProgress':progress,'heroAttackChoicesSha256':hero_choices,
               'skillSetup':skills,'triggerEvents':triggers,'targetSelection':targets,
               'randomStreams':streams,'buffStates':buffs,'buffTiming':timings,'buffStack':stacks,
               'pveRounds':turns,'rageChanges':powers,'healthChanges':health_cases,'phases':phase_cases,
               'gildedEnergy':energy_cases,'pveWaves':waves,'directWaves':direct_waves,
               'pveAttacks':attacks,'calculatedWaves':calculated},file,indent=2)
    file.write('\n')
print(f'{len(cases)+1} formula cases, {len(stars)} chapter transitions, {len(endings)} endings, {len(progress)} player EXP cases')
print(f'{len(skills)} skill initialization cases with synthetic rows')
print('1024 hero attack choices across synthetic overrides')
print(f'{len(triggers)} consecutive trigger events with synthetic teams')
print(f'{len(targets)} target selection cases with synthetic roles')
print(f'{len(streams)} streams of 1024 original LuaJIT draws')
print(f'{len(buffs)} buff transitions with synthetic effect data')
print(f'{len(timings)} independent buff hit and duration cases')
print(f'{len(stacks)} sequential immunity and replacement attempts')
print(f'{len(turns)} PvE dispatch traces with synthetic roles')
print(f'{len(powers)} rage cast and power changes with synthetic roles')
print(f'{len(health_cases)} health, shield and lethal traces with synthetic roles')
print(f'{len(phase_cases)} server, simple and multi-phase client comparisons')
print(f'{len(energy_cases)} two-round energy and bypass traces')
print(f'{len(waves)} ordinary PvE waves with synthetic reactions')
print(f'{len(direct_waves)} PvE waves using the Lua selector and random seed')
print(f'{len(attacks)*6} UnitCalculator reactions across six channels')
print(f'{len(calculated)} calculated waves with synthetic teams')
