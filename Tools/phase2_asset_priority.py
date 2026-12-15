"""Prioritize base-client gaps without transforming protected inputs."""
import argparse
import csv
import json
import zipfile
from collections import Counter
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('apk', type=Path)
parser.add_argument('--root', default=Path(r'C:\GameAssets'), type=Path)
parser.add_argument('--output', default=Path(r'C:\GameRebuild\Reports'), type=Path)
args = parser.parse_args()
baseline = args.root / 'reports/audit_1.4.4199_2026-12-16'

def rows(name):
    with (baseline / name).open(encoding='utf-8-sig',newline='') as f:
        yield from csv.DictReader(f)

def category(source, original):
    main_db = {'hero.db','uid.db','spine.db','common.db','current_config.db','dialog.db',
               'function_button.db','function_node.db','avatar_box.db','level_up_exp.db','fashion.db'}
    battle_db = {'battle_config.db','skill.db','buffer.db','buff_condition.db','target.db','copy.db',
                 'monster.db','monster_tmpl.db','fightBaseData.db','fight_up.db','loot.db','effect.db'}
    if source.startswith('assets/res/database/'):
        if Path(source).name in main_db:
            return 'P0 profile_and_starter_ui'
        if Path(source).name in battle_db:
            return 'P1 battle_config'
    if original in {'effect','animation','monster','character','map','battle'}:
        return 'P2 visual_dependency_candidate'
    return 'P3 other'

with zipfile.ZipFile(args.apk) as dev:
    staged={member.filename: member for member in dev.infolist() if not member.is_dir()}
    crc_invalid=dev.testzip()
    assert crc_invalid is None, crc_invalid

counts=Counter()
physical_priorities=Counter()
table_data={r['source']:r for r in rows('databases_verified.csv')}
physical_fields=('source','extension','state','priority','classification','staged_in_dev',
                 'dev_bytes_match_apk_source','sqlite_integrity','rows','marker_cells','cause')
with (args.output/'PHASE2_RESOURCE_PRIORITY.csv').open('x',encoding='utf-8-sig',newline='') as out:
    writer=csv.DictWriter(out,physical_fields)
    writer.writeheader()
    for row in rows('resource_gaps.csv'):
        source=row['source']
        if not source.startswith('assets/res/'):
            continue
        item=staged.get(source)
        db=table_data.get(source,{})
        priority=category(source,row['category'])
        counts[row['readiness']]+=1
        physical_priorities[priority]+=1
        writer.writerow(dict(source=source,extension=row['extension'],state=row['readiness'],priority=priority,
            classification=row['category'],staged_in_dev=item is not None,
            dev_bytes_match_apk_source=(item.file_size==int(row['apk_bytes']) and f'{item.CRC:08x}'==row['apk_crc']) if item else '',
            sqlite_integrity=db.get('state',''),rows=db.get('rows',''),marker_cells=db.get('fe_marker_cells',''),
            cause=row['reason']))
        if item:
            counts['staged_gap_files']+=1
            counts['staged_'+row['readiness']]+=1

inputs=['battle_config','buff_condition','buffer','hero','monster_tmpl','monster','skill','target','item_godAnimal']
codepaths=set()
with zipfile.ZipFile(args.root/'base.apk') as apk:
    codepaths.update(apk.namelist())
no_module=[]
for module in ['csv/'+name for name in inputs]+['svnversion']:
    if not any(f'assets/scripts/{module}{suffix}' in codepaths for suffix in ('.lua','.luac')):
        no_module.append(module)
stats=dict(counts=counts,priorities=physical_priorities,
           databases={k:v for k,v in table_data.items() if category(k,'')[:2] in {'P0','P1'}},
           standalone_battle_modules_not_found=no_module)
(args.output/'phase2_asset_priority.json').open('x',encoding='utf8').write(json.dumps(stats,indent=2)+'\n')
print(json.dumps(dict(counts=counts,priorities=physical_priorities,missing=no_module)))
