"""Verify isolated, observed Lua formula branches with synthetic values."""
import argparse
import json
import re
from pathlib import Path
import content
from lupa.luajit21 import LuaRuntime

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--assets', type=Path, default=content.root() / content.SOURCES["referenceLua"])
parser.add_argument('--output', type=Path, required=True)
options = parser.parse_args()
assets, output = options.assets, options.output
lua=LuaRuntime(encoding=None)
source='game/battle/unit/UnitCalculator.lua'
paths={
    source: ['isHitTheTarget', 'isCritical', 'isParry', '_getActualCure',
             'getBuffActualCure', '_getAttackerPower', '_getTargetPower', '_getPhysicalDamage'],
    'game/modules/heroFormation/AttrCalculateUtil.lua': ['getFc'],
}
for path, methods in paths.items():
    data=(assets/path).read_bytes()
    for n in methods:
        match=re.search(rb'^function '+n.encode()+rb'\(.*?^end\b',data,re.S|re.M)
        if not match:
            raise RuntimeError(path+':'+n)
        lua.execute(match[0])
lua.execute(rb'''
Scale=10000
config={hit_arg2=100, dodge_arg2=100, hit_min=0, hit_max=10000,
 critical_arg2=100, anticritical_arg2=100, crtical_min=0, crtical_max=10000,
 parry_arg2=100, antiparry_arg2=100, parry_min=0, parry_max=10000,
 force_melee_arg=1, lead_melee_arg=1,
 max_absolute_hit=10000,max_absolute_dodge=10000,
 max_absolute_critical=10000,max_absolute_anticritical=10000}
fightRandomSeed={next=function(self,lo,hi,label) return self.roll end}
g={mathUtil={getVauleInRange=function(self,lo,hi,v) return math.max(lo,math.min(hi,v)) end},
 databaseManager={heroInterfaceReader={getCombatMultiValue=function(self,key) return ({[1]=2,[2]=3})[key] end}}}
function unit(attrs, record) return {record=record or {}, getAttr=function(self,key) return attrs[key] or 0 end} end
''')

cases = [
    ('dodge_equality_boundary','isHitTheTarget',rb'''
        local a,b,k=unit({}),unit({[37]=25}),unit({})
        fightRandomSeed.roll=7499; local low=isHitTheTarget({},a,b,k)
        fightRandomSeed.roll=7500; return low and not isHitTheTarget({},a,b,k)
    '''),
    ('skip_dodge_branch','isHitTheTarget',rb'''
        fightRandomSeed.roll=10000; return isHitTheTarget({},unit({}),unit({}),unit({}, {skip_dodge=1}))
    '''),
    ('critical_equality_boundary','isCritical',rb'''
        local a,b,k=unit({[35]=30}),unit({[38]=5}),unit({})
        fightRandomSeed.roll=2499; local low=isCritical({},a,b,k)
        fightRandomSeed.roll=2500; return low and not isCritical({},a,b,k)
    '''),
    ('parry_equality_boundary','isParry',rb'''
        local a,b,k=unit({[39]=5}),unit({[36]=30}),unit({})
        fightRandomSeed.roll=2499; local low=isParry({},a,b,k)
        fightRandomSeed.roll=2500; return low and not isParry({},a,b,k)
    '''),
    ('negative_skill_heal','_getActualCure',rb'''return _getActualCure({_getCureSkillValue=function() return -3 end},unit({}),unit({}),unit({}))==1'''),
    ('buff_heal_truncates_toward_zero','getBuffActualCure',rb'''return getBuffActualCure({},-5.9,unit({}),unit({}))==-5'''),
    ('attack_rage_floor','_getAttackerPower',rb'''return _getAttackerPower({},unit({[29]=2,[31]=1500,[30]=1}),unit({[11]=3,[12]=2,[13]=5000}))==5'''),
    ('target_rage_formula','_getTargetPower',rb'''return _getTargetPower({},unit({[29]=1,[31]=2000,[30]=2}),unit({[14]=4,[15]=1,[16]=10000}))==9'''),
    ('physical_factor_clamps','_getPhysicalDamage',rb'''return _getPhysicalDamage({},unit({[7]=9000}),unit({}),unit({}),100)==150'''),
    ('combat_power_uses_unrounded_attributes','getFc',rb'''
        key_list={1,2,3}
        local utility={_getAttr=function(self,hero,key) if key==1 then return 1,1.5 end; return 2,2.25 end,
                       saveAttr=function() end}
        local fc,attrs=getFc(utility,{})
        return fc==9.75 and attrs[1]==1 and attrs[2]==2
    '''),
]
results=[dict(case=name,source=method,status='passed' if lua.execute(script) is True else 'failed') for name,method,script in cases]
with output.open('x',encoding='utf8') as f:
    json.dump(dict(values='synthetic_only', results=results),f,indent=2)
print(json.dumps(results))
assert all(r['status']=='passed' for r in results)
