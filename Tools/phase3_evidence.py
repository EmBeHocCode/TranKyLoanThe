"""Trace local Lua, SQLite metadata and exported Cocos layout references for phase 3."""
import argparse
import bisect
import csv
import json
import re
import sqlite3
import sys
from collections import Counter, defaultdict
from contextlib import closing
from pathlib import Path
import content

ap = argparse.ArgumentParser(description=__doc__)
ap.add_argument('--assets', type=Path, default=content.root())
ap.add_argument('--output', type=Path, required=True)
opt = ap.parse_args()
root, out = opt.assets.resolve(), opt.output.resolve()
out.mkdir(parents=True, exist_ok=False)
baseline = root / 'reports/audit_1.4.4199_2026-12-16'
sys.path.insert(0, str(root / 'tools'))
from audit_client_features import uncomment

LUA = 'assets/scripts/'
DB = 'assets/res/database/'
STR = r'''"(?:\\.|[^"\\\r\n])*"|'(?:\\.|[^'\\\r\n])*'|\[(?P<eq>=*)\[.*?\](?P=eq)\]'''
LEX = re.compile(STR + r'|(?P<block>\b(?:function|if|do|repeat|until|end)\b)', re.S)
PUNCT = re.compile(STR + r'|(?P<symbol>[(){}\[\],])|(?P<block>\b(?:function|if|do|repeat|until|end)\b)', re.S)
DEF = re.compile(r'\s*([A-Za-z_]\w*(?:[.:][A-Za-z_]\w*)*)\s*\(([^()\r\n]*)\)')
DB_LITERAL = re.compile(r'''databaseName\s*=\s*(["'])([\w.-]+)\1\s*[,;]\s*tableName\s*=\s*(["'])([\w.-]+)\3''')
DB_CALL = re.compile(r'''\bgetTable\s*\(\s*["']([\w.-]+)["']\s*,\s*["']([\w.-]+)["']''')
ALIAS = re.compile(r'''(?m)^[ \t]*(?:self\.)?(\w+)\s*=\s*(?:\w+\s+or\s+)?require\s*\(\s*["']([\w./]+)["']\s*\)\s*[:.]\s*new\s*\(\s*(?:["']([\w.-]+)["']\s*,\s*["']([\w.-]+)["'])?''')
READER = re.compile(r'\bg\.databaseManager\s*[:.]\s*(\w+)')
CONFIG_KEY = re.compile(r'''\b(?:currentConfig|g\.config)\s*(?:\[\s*["'](\w+)["']\s*\]|\.\s*(\w+))''')
FORM = re.compile(r'''["']((?:jsonUI/)?(?:UI|ui)_[A-Za-z0-9_/-]+(?:\.(?:pb|json))?)["']''')
HANDLER = re.compile(r'\b((?:Button|Panel|Image|CheckBox|Btn|ListView|ScrollView)_[A-Za-z_0-9]+)\s*=\s*(function\b|[A-Za-z_]\w*(?:[.:]\w+)*)')
ROUTE = re.compile(r'\b((?:g\.)?(?:sceneNameConst|panelNameConst))\.(\w+)')
NETWORK = re.compile(r'\b([A-Za-z_]\w*(?:\.\w+)*)\s*[:.]\s*(sendMsg|regPushCallback|removePushCallback|hasPushCallback)\s*\(')
RETURN = re.compile(r'''\b(?:ret|response|result|data|err)\s*(?:\[\s*["']([A-Za-z_]\w*)["']\s*\]|\.\s*([A-Za-z_]\w*))''')
UI_ACTION = re.compile(r'\b(addTouchEventListener|addEventListener|addEvent|registerScriptTapHandler)\s*\(')
FLOW = re.compile(r'\b(showAlert|showTip|showToast|showError|showDataLoading|hideDataLoading|sendNotification|regObserver|registerObserver|math\.floor|math\.ceil|math\.random)\s*\(')
PRIVATE = re.compile(r'token|secret|password|passwd|authorization|cookie|loginHash|apiKey|device.?id|uuid',re.I)

def rows(name):
    with (baseline / name).open(encoding='utf-8-sig', newline='') as stream:
        yield from csv.DictReader(stream)

def writer(name, fields):
    f=(out/name).open('x',encoding='utf-8-sig',newline='')
    w=csv.DictWriter(f,fields.split())
    w.writeheader()
    return f,w

def scope(path):
    parts=path.removeprefix(LUA).split('/')
    for prefix, kind in ((['game','modules'],'base'),(['game','game_TM','modules_TM'],'game_TM')):
        if parts[:len(prefix)]==prefix and len(parts)>len(prefix)+1:
            tail=parts[len(prefix):]
            return kind+'/'+('/'.join(tail[:2]) if tail[0]=='activity' and len(tail)>2 else tail[0])
    return 'shared/'+'/'.join(parts[:-1][:3] or ['bootstrap'])

def lua_name(value):
    return LUA+value.replace('.','/').lstrip('/')+'.lua'

def layout_key(name):
    return Path(name.replace('\\','/')).stem

def safe_names(items):
    return sorted({x for x in items if x and not PRIVATE.search(x)})

def loc(path,line):
    return f'{path}:{line}' if line else path

def present(values,cap=None):
    return '|'.join(sorted(set(filter(None,values)))[:cap])

class Source:
    def __init__(self,path,text):
        self.path=path
        self.text=uncomment(text)
        self.newlines=[m.start() for m in re.finditer('\n',self.text)]
        self.functions=[]
        self.mismatch=0
        stack=[]
        for token in LEX.finditer(self.text):
            key=token['block']
            if key in {'function','if','do','repeat'}:
                name,params='',''
                if key=='function':
                    named=DEF.match(self.text,token.end())
                    if named:
                        name,params=named.groups()
                    else:
                        start=max(self.text.rfind('\n',0,token.start())+1, token.start()-140)
                        address=re.search(r'([A-Za-z_]\w*(?:[.:]\w+)*)\s*=\s*$',self.text[start:token.start()])
                        if address:
                            name=address[1]
                stack.append((key,name,params,token.start()))
            elif key in {'end','until'}:
                if not stack or (key=='until')!=(stack[-1][0]=='repeat'):
                    self.mismatch+=1
                    continue
                kind,name,params,start=stack.pop()
                if name:
                    self.functions.append((start,token.end(),name,params))
        self.mismatch+=len(stack)
        self.functions.sort()
        self.starts=[f[0] for f in self.functions]
        self.offsets=[0]+[x+1 for x in self.newlines]

    def line(self,pos):
        return bisect.bisect_left(self.newlines,pos)+1

    def pos(self,line):
        return self.offsets[min(len(self.offsets)-1,max(0,line-1))]

    def containing(self,pos):
        for i in range(bisect.bisect_right(self.starts,pos)-1,-1,-1):
            f=self.functions[i]
            if f[1]>pos:
                return f
        return (0,0,'','')

    def arguments(self,start):
        text=self.text
        cursor=start
        stack=['(']
        blocks=[]
        args=[]
        for match in PUNCT.finditer(text,start,min(len(text),start+18000)):
            block=match['block']
            if block in {'function','if','do','repeat'}:
                blocks.append(block)
            elif block and blocks:
                blocks.pop()
            op=match['symbol']
            if not op:
                continue
            if op in '({[':
                stack.append(op)
            elif op in ')}]':
                if not stack or '({['[')}]'.index(op)]!=stack[-1]:
                    return args
                stack.pop()
                if not stack:
                    args.append(text[cursor:match.start()].strip())
                    return args
            elif len(stack)==1 and not blocks:
                args.append(text[cursor:match.start()].strip())
                cursor=match.end()
        return []

def arg_shape(value):
    if not value: return 'none'
    if PRIVATE.search(value): return 'auth_or_device_arg_redacted'
    if value.startswith('{'):
        keys=set(re.findall(r'\b([A-Za-z_]\w*)\s*=(?!=)',value))
        if keys:
            return 'table_keys:'+','.join(safe_names(keys))
        terms=[v.strip() for v in value[1:].split(',')]
        clean=[v for v in terms if re.fullmatch(r'(?:[\w.]+|\d+)\s*\}?',v)]
        return 'positional_table:'+','.join(v.removesuffix('}').strip() for v in clean) if clean else 'positional_table'
    if re.fullmatch(r'[\w.]+',value): return 'identifier:'+value
    return 'expression'

lua={}
stats=Counter()
base_rows=list(rows('lua_files.csv'))
for item in base_rows:
    path=item['source']
    try:
        data=(root/path).read_text(encoding='utf-8-sig')
    except (OSError,UnicodeError):
        stats['lua_read_errors']+=1
        continue
    src=Source(path,data)
    lua[path]=src
    stats['lua_files']+=1
    stats['named_functions']+=len(src.functions)
    stats['files_with_unbalanced_scan']+=bool(src.mismatch)

resources={r['source']:r for r in rows('inventory.csv') if r['source'].startswith('assets/res/')}
features=list(rows('features/features.csv'))
tabledata={(r['source'],r['table']):r for r in rows('database_tables_verified.csv')}
dbfiles={r['source']:r for r in rows('databases_verified.csv')}
db_dirs={Path(p).stem:p for p in dbfiles}
previous_rpc=defaultdict(list)
const_methods=defaultdict(dict)
for branch, path in [('base',LUA+'game/consts/NetConst.lua'),('game_TM',LUA+'game/game_TM/consts_TM/NetConst.lua')]:
    const_methods[branch]=dict(re.findall(r'''(?m)^\s*(\w+)\s*=\s*["']([\w.]+)["']''',lua[path].text))
for row in rows('rpc_bindings.csv'):
    previous_rpc[row['source'],int(row['line']),row['operation']].append(row)

pairs_by_src=defaultdict(list)
alias_records=defaultdict(list)
def db_name(name):
    return db_dirs.get(name, DB+name+'.db')

for path,src in lua.items():
    for pattern,rule in ((DB_LITERAL,'reader_returns_literal_names'),(DB_CALL,'literal_getTable')):
        for m in pattern.finditer(src.text):
            db,table=(m[2],m[4]) if pattern==DB_LITERAL else (m[1],m[2])
            pairs_by_src[path].append((db_name(db),table,src.line(m.start()),rule))
    if re.search(r'DatabaseManager(?:_TM)?\.lua$',path):
        for m in ALIAS.finditer(src.text):
            alias, reader, db, table=m.groups()
            target=lua_name(reader)
            if db and table:
                mapping=[(db_name(db),table,src.line(m.start()),'manager_ctor_literal_pair')]
                pairs_by_src[path].extend(mapping)
            else:
                mapping=pairs_by_src[target]
            alias_records[alias].append((target,path,src.line(m.start()),mapping))
# Resolve reader definitions after all files have been indexed.
for alias, matches in alias_records.items():
    alias_records[alias]=[(target,s,line,mapping or pairs_by_src[target])
                          for target,s,line,mapping in matches]

by_scope=defaultdict(lambda: defaultdict(set))
resource_refs=defaultdict(list)
for r in rows('review_lua_references.csv'):
    if r['source'] in lua and r['line']:
        resource_refs[r['source']].append(r)
token_map=defaultdict(list)
for r in features:
    if r['kind'] in {'panel','scene'}:
        for t in (r['key'],r['label']):
            if t:
                token_map[t.split('.')[-1]].append(r)
layout_paths=defaultdict(list)
for path in resources:
    if path.startswith('assets/res/jsonUI/') and path.endswith('.pb'):
        layout_paths[layout_key(path)].append(path)
for k, v in layout_paths.items():
    v.sort()
layout_users=defaultdict(set)
deps=defaultdict(set)
db_users=defaultdict(set)
f_fn,w_fn=writer('LUA_FUNCTION_INDEX.csv','scope source start_line end_line function parameters')
f_ui,w_ui=writer('UI_LINKS.csv','scope source line function kind value known_layout_paths')
f_rpc,w_rpc=writer('CLIENT_SERVER_MAPPING.csv','scope source line function function_line action receiver method status request_shape callback observed_response_fields responsibility')
f_cfg,w_cfg=writer('CONFIG_MAPPING.csv','kind scope source line function reader reader_source db table rows columns schema_pk schema_fk id_min id_max fe_marker_cells state config_key')
f_flow,w_flow=writer('FLOW_EVIDENCE.csv','scope source line function kind symbol nearby_condition_symbols')
f_res,w_res=writer('RESOURCE_LINKS.csv','scope source line function context reference resolved_source readiness evidence')
def put_resource(scope_name,path,line,fn,ctx,ref,target,evidence):
    w_res.writerow(dict(scope=scope_name,source=path,line=line,function=fn,context=ctx,reference=ref,
                        resolved_source=target,readiness=resources.get(target,{}).get('readiness',''),evidence=evidence))

with f_fn,f_ui,f_rpc,f_cfg,f_flow,f_res:
    for path,src in lua.items():
        s=scope(path)
        g=by_scope[s]
        g['sources'].add(path)
        for start,end,fn,params in src.functions:
            w_fn.writerow(dict(scope=s,source=path,start_line=src.line(start),end_line=src.line(end),
                               function=fn,parameters=','.join(safe_names(re.findall(r'\b[A-Za-z_]\w*\b',params)))))
        for match in NETWORK.finditer(src.text):
            receiver,action=match.groups()
            args=src.arguments(match.end())
            f=src.containing(match.start())
            line=src.line(match.start())
            method=''
            evidence='dynamic_method'
            if args:
                constant=re.fullmatch(r'g\.netConst\.(\w+)',args[0])
                literal=re.fullmatch(r'''["']([\w.]+)["']''',args[0])
                if literal:
                    method=literal[1]
                    evidence='literal'
                elif constant:
                    branch='game_TM' if '/game_TM/' in path else 'base'
                    method=const_methods[branch].get(constant[1],'')
                    evidence='netconst_resolved' if method else 'netconst_unresolved'
            if not method:
                prior=previous_rpc[path,line,action]
                if len(prior)==1 and prior[0]['resolved_method']:
                    method=prior[0]['resolved_method']
                    evidence='prior_index'
            callback=args[1] if len(args)>1 else ''
            callback_label=''
            response=''
            if callback.startswith('function'):
                callback_label='inline_lua_function'
                response=present(safe_names((a or b for a,b in RETURN.findall(callback))))
            elif re.fullmatch(r'\w+',callback):
                callback_label=callback
                possible=[r for r in src.functions if r[2]==callback and r[0]<match.start()
                          and (not f[1] or f[0]<r[0]<f[1])]
                if possible:
                    nearest=possible[-1]
                    response=present(safe_names((a or b for a,b in RETURN.findall(src.text[nearest[0]:nearest[1]]))))
            if method: g['rpc'].add(method)
            g['rpc_calls'].add(loc(path,line))
            stats['network_calls']+=1
            stats[f'network_{evidence}']+=1
            w_rpc.writerow(dict(scope=s,source=path,line=line,function=f[2],function_line=src.line(f[0]) if f[2] else '',
                                action=action,receiver=receiver,method=method,status=evidence,
                                request_shape=arg_shape(args[2]) if action=='sendMsg' and len(args)>2 else '',
                                callback=callback_label,observed_response_fields=response,
                                responsibility=('client_request_server_contract' if action=='sendMsg'
                                                else 'client_subscription_server_push_contract')))
        for m in FORM.finditer(src.text):
            key=layout_key(m[1])
            line=src.line(m.start())
            g['layouts'].add(key)
            layout_users[key].add(s)
            w_ui.writerow(dict(scope=s,source=path,line=line,function=src.containing(m.start())[2],
                               kind='layout_literal',value=key,known_layout_paths=present(layout_paths[key])))
        for pattern,kind in ((HANDLER,'widget_handler_candidate'),(UI_ACTION,'cocos_event_api'),(ROUTE,'named_route_reference')):
            for m in pattern.finditer(src.text):
                f=src.containing(m.start())
                if kind=='named_route_reference':
                    value=m[1]+'.'+m[2]
                    for r in token_map[m[2]]:
                        target=r['source']
                        if target in lua and scope(target)!=s:
                            deps[s,scope(target)].add(loc(path,src.line(m.start())))
                    g['routes'].add(value)
                elif kind=='widget_handler_candidate':
                    value=f'{m[1]} → {m[2]}'
                    g['actions'].add(m[1])
                else:
                    value=m[1]
                w_ui.writerow(dict(scope=s,source=path,line=src.line(m.start()),function=f[2],kind=kind,value=value))
        for m in FLOW.finditer(src.text):
            f=src.containing(m.start())
            if f[2]:
                line=src.line(m.start())
                near=src.text[max(f[0],m.start()-380):m.start()]
                conditions=safe_names(x for x in re.findall(r'\b(?:[a-zA-Z_]\w*[.:])*(?:isOpen|can\w+|getLevel|getVip\w*|require_\w+|isEnough|isFull|has\w+)\b',near))
                w_flow.writerow(dict(scope=s,source=path,line=line,function=f[2],kind='source_signal',
                                     symbol=m[1],nearby_condition_symbols=present(conditions)))
        for m in READER.finditer(src.text):
            alias=m[1]
            if alias not in alias_records: continue
            line=src.line(m.start())
            f=src.containing(m.start())
            g['readers'].add(alias)
            preferred=[v for v in alias_records[alias] if ('/game_TM/' in v[1])==('/game_TM/' in path)]
            for reader, source, declaration, tables in (preferred or alias_records[alias]):
                for db,table,config_line,rule in (tables or [('', '', 0, 'reader_has_dynamic_table')]):
                    if db:
                        g['databases'].add(db+':'+table)
                        db_users[db,table].add(s)
                    w_cfg.writerow(dict(kind='feature_reader_call',scope=s,source=path,line=line,function=f[2],
                                        reader=alias,reader_source=loc(reader,config_line if rule!='manager_ctor_literal_pair' else None)
                                        if reader in lua else loc(source,declaration),db=db,table=table,
                                        state=(rule if (db,table) in tabledata else 'table_unverified_or_dynamic')))
        for m in CONFIG_KEY.finditer(src.text):
            key=m[1] or m[2]
            if PRIVATE.search(key):continue
            g['config_keys'].add(key)
            w_cfg.writerow(dict(kind='lua_config_key',scope=s,source=path,line=src.line(m.start()),
                                function=src.containing(m.start())[2],config_key=key,state='source_reference_only'))
        for r in resource_refs[path]:
            line=int(r['line'])
            targets=r['candidates'].split('|') if r['candidates'] else ['']
            for target in targets:
                target=target if target.startswith(('assets/','res/')) or not target else 'assets/res/'+target
                put_resource(s,path,line,src.containing(src.pos(line))[2],r['context'],r['reference'],target,r['status'])
                if target in resources:
                    g['asset_states'].add(resources[target]['readiness'])
        for required in re.findall(r'''\brequire\s*\(?\s*["']([\w./]+)["']''',src.text):
            dst=lua_name(required)
            if dst in lua and scope(dst)!=s:
                deps[s,scope(dst)].add(path)
    for path, mappings in pairs_by_src.items():
        for db,table,line,rule in set(mappings):
            w_cfg.writerow(dict(kind='reader_table_definition',source=path,line=line,db=db,table=table,
                                state=rule if (db,table) in tabledata else 'table_unverified_or_dynamic'))
    for db, r in dbfiles.items():
        w_cfg.writerow(dict(kind='sqlite_container',db=db,rows=r['rows'],fe_marker_cells=r['fe_marker_cells'],
                            state=r['state']+('_opaque_cells' if int(r['fe_marker_cells'] or 0) else '')))
    for db in sorted(dbfiles):
        if dbfiles[db]['state']!='sqlite_ok':continue
        file=root/db
        with closing(sqlite3.connect(file.as_uri()+'?mode=ro&immutable=1',uri=True)) as conn:
            conn.execute('PRAGMA trusted_schema=OFF')
            for (d,name), r in tabledata.items():
                if d!=db: continue
                quoted='"'+name.replace('"','""')+'"'
                cols=conn.execute(f'PRAGMA table_info({quoted})').fetchall()
                fks=conn.execute(f'PRAGMA foreign_key_list({quoted})').fetchall()
                ids=('','')
                if any(c[1].lower()=='id' for c in cols):
                    ids=conn.execute(f'SELECT min("id"), max("id") FROM {quoted}').fetchone()
                w_cfg.writerow(dict(kind='sqlite_table',scope=present(db_users[db,name]),db=db,table=name,
                                    rows=r['rows'],columns='|'.join(f'{c[1]}:{c[2]}' for c in cols),
                                    schema_pk=present(c[1] for c in cols if c[5]),
                                    schema_fk=present(f'{fk[3]} → {fk[2]}.{fk[4]}' for fk in fks),
                                    id_min=ids[0],id_max=ids[1],fe_marker_cells=r['fe_marker_cells'],
                                    state='schema_only_values_wrapped' if int(r['fe_marker_cells']) else 'schema_and_visible_values'))
                stats['sqlite_tables']+=1
    for file in sorted((root/'assets/res').rglob('*.json')):
        path=file.relative_to(root).as_posix()
        signature=resources.get(path,{}).get('format','')
        try:
            if signature in {'FEFEFEFE','F0F0 wrapper (unidentified payload)'}:
                columns,state='','wrapped_payload'
            else:
                obj=json.loads(file.read_bytes())
                sample=obj[0] if isinstance(obj,list) and obj else obj
                columns=present(sample.keys()) if isinstance(sample,dict) else ''
                state='json_parsed'
        except (ValueError,OSError):
            columns,state='','not_json_or_parse_error'
        w_cfg.writerow(dict(kind='json_asset_schema',source=path,columns=columns,state=state))
        stats['json_config_'+state]+=1
    for file in sorted((root/'exported/ui_layouts/jsonUI').rglob('*.pb.json')):
        key=file.name.removesuffix('.pb.json')
        candidates=layout_paths[key]
        try:
            parsed=json.loads(file.read_bytes())
        except (ValueError,OSError):
            stats['layout_parse_errors']+=1
            continue
        stats['parsed_layouts']+=1
        node=parsed.get('widgetTree',{})
        pending=[node]
        seen=set()
        while pending:
            node=pending.pop()
            if not isinstance(node,dict):continue
            pending.extend(node.get('children',[]))
            for field,obj in node.get('options',{}).items():
                if isinstance(obj,dict) and isinstance(obj.get('path'),str):
                    ref=obj['path']
                    options=[f'assets/res/jsonUI/{ref}',f'assets/res/{ref}']
                    resolved=next((target for target in options if target in resources),'')
                    marker=(field,ref,resolved)
                    if marker in seen:continue
                    seen.add(marker)
                    evidence='path_in_apk' if resolved else ('atlas_frame_candidate' if obj.get('resourceType')==1 else 'unresolved_layout_reference')
                    put_resource(present(layout_users[key]),candidates[0] if candidates else file.relative_to(root).as_posix(),
                                 '', '', field,ref,resolved,evidence)
                    stats['layout_ref_'+evidence]+=1
print('Scanned all Lua, configs and layouts.',flush=True)
# Existing registry projections are preserved as distinct evidence rows, not additional unique features.
registry_scope=defaultdict(set)
def paths_from(row):
    values=[row['source']]+row['routes'].split('|')
    expanded = []
    for value in values:
        if value in lua:
            expanded.append(scope(value))
        elif value.startswith((LUA+'game/modules/',LUA+'game/game_TM/modules_TM/')):
            if value.endswith('.lua'):
                continue
            expanded.append(scope(value+'/index.lua'))
    return sorted(set(expanded))

f_feat,w_feat=writer('FEATURE_MATRIX.csv','id record_type scope name_en name_vi source line evidence gate_level gate_vip gate_stage gate_task route layout icon ui_action_candidates config_tables config_reader_ids rpc_actions sample_source_links lifecycle implementation_state not_proven')
with f_feat:
    for r in features:
        scopes=paths_from(r)
        for key in scopes: registry_scope[key].add(r['id'])
        w_feat.writerow(dict(id=r['id'],record_type=r['kind'],scope=present(scopes),name_en=r['key'],name_vi='',
                             source=r['source'],line=r['line'],evidence=r['evidence'],gate_level=r['required_level'],
                             gate_vip=r['required_vip'],gate_stage=r['required_stage'],gate_task=r['required_task'],
                             route=r['routes'] or r['link_handler'],layout=r['layouts'],icon=r['icon'],
                             lifecycle='configured_entry' if r['kind'] in {'button','unlock','menu_key'} else 'declared',
                             implementation_state='audit_only',not_proven='availability_for_current_account_or_server_rules'))
    for slug,g in sorted(by_scope.items()):
        w_feat.writerow(dict(id='scope:'+slug,record_type='source_scope',scope=slug,name_en=slug.split('/')[-1],
                             source=present(g['sources'],4),sample_source_links=present(g['rpc_calls'],8),
                             evidence=f"{len(g['sources'])} Lua; {len(g['actions'])} widget IDs; {len(g['rpc_calls'])} network call sites",
                             layout=present(g['layouts']),ui_action_candidates=present(g['actions']),
                             config_tables=present(g['databases']),config_reader_ids=present(g['readers']),
                             rpc_actions=present(g['rpc']),route=present(g['routes']),
                             lifecycle='reachable_candidates' if registry_scope[slug] else 'no_registry_anchor_found',
                             implementation_state='audit_only',not_proven='server_formulas_events_and_defaults'))
f_dep,w_dep=writer('DEPENDENCY_EDGES.csv','consumer provider kind evidence observation_count')
with f_dep:
    for (origin,dst), ev in sorted(deps.items()):
        w_dep.writerow(dict(consumer=origin,provider=dst,kind='lua_import_or_named_route',evidence=present(ev,8),observation_count=len(ev)))
    for (db,table), viewers in sorted(db_users.items()):
        for s in sorted(viewers):
            w_dep.writerow(dict(consumer=s,provider=db+':'+table,kind='database_reader'))
stats.update(registry_records=len(features),source_scopes=len(by_scope),db_files=len(dbfiles),
             db_files_with_wrapped=int(sum(bool(int(r['fe_marker_cells'] or 0)) for r in dbfiles.values())),
             discovered_layout_names=len(layout_users),registry_linked_scopes=sum(bool(ids) for ids in registry_scope.values()),
             lua_dependency_pairs=len(deps),table_dependency_pairs=sum(len(v) for v in db_users.values()))
summary=dict(stats=stats,registry_records_by_type=Counter(r['kind'] for r in features),
             scope_activity={s:{k:len(v) for k,v in g.items()} for s,g in sorted(by_scope.items())})
(out/'phase3_evidence_summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
print(json.dumps(stats,ensure_ascii=False),flush=True)
