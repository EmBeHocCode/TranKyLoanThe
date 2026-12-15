"""Inventory the source workspace and cross-check two existing APKs without extraction."""
import argparse
import csv
import hashlib
import json
import os
import stat
import sys
import xml.etree.ElementTree as ET
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('root', type=Path)
parser.add_argument('report', type=Path)
args = parser.parse_args()
root, report = args.root.resolve(), args.report.resolve()
baseline = root / 'reports/audit_1.4.4199_2026-12-16'
sys.path.insert(0, str(root / 'tools'))
from android_xml import decode_android_xml

def sha_file(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()

def sha_bytes(b):
    return hashlib.sha256(b).hexdigest()

def summarize_apk(apk):
    with zipfile.ZipFile(apk) as contents:
        files = [m for m in contents.infolist() if not m.is_dir()]
        names = {m.filename for m in files}
        android = '{http://schemas.android.com/apk/res/android}'
        manifest = ET.fromstring(decode_android_xml(contents.read('AndroidManifest.xml'))[0])
        app = manifest.find('application')
        launcher = next((a.get(android+'name') for a in app.findall('activity')
                         if a.find("intent-filter/action[@"+android+"name='android.intent.action.MAIN']") is not None),None)
        libraries = [n for n in sorted(names) if n.startswith('lib/') and n.endswith('.so')]
        return dict(path=apk.relative_to(root).as_posix(), sha256=sha_file(apk), files=len(files),
                    bytes=apk.stat().st_size, unpacked_bytes=sum(m.file_size for m in files),
                    zip_crc_bad_member=contents.testzip(), package=manifest.get('package'),
                    version_name=manifest.get(android+'versionName'), version_code=manifest.get(android+'versionCode'),
                    launcher=launcher, permissions=sorted(p.get(android+'name','') for p in manifest.findall('uses-permission')),
                    native_abis=sorted({n.split('/')[1] for n in libraries}), native_count=len(libraries),
                    native_library_names=sorted({n.rsplit('/',1)[-1] for n in libraries}),
                    has_assets_script_main='assets/scripts/main.lua' in names,
                    has_assets_main='assets/main.lua' in names)

def kind(name):
    parts = name.split('/')
    if not name:
        return 'archive_member'
    if parts[0] == 'TranKyLoanThe' and any(s in parts for s in ('bin','obj','out')):
        return 'old_project_build_artifact'
    if parts[0] == 'TranKyLoanThe':
        return 'old_project_input'
    if parts[0] == 'work':
        return 'work_metadata_only'
    if parts[0] == 'assets':
        return 'original_extracted'
    if parts[0] == 'exported' or parts[0].startswith('decoded_png'):
        return 'existing_export'
    return 'workspace_support'

def extension(name):
    return '.pvr.ccz' if name.lower().endswith('.pvr.ccz') else Path(name).suffix.lower()

def add(counter, key, length):
    counter[key]['files'] += 1
    counter[key]['bytes'] += length

base = root / 'base.apk'
dev = root / 'exported/TranKyLoanThe/TranKyLoanThe-Offline-Dev-06.apk'
base_summary, dev_summary = summarize_apk(base), summarize_apk(dev)
assert not base_summary['zip_crc_bad_member'] and not dev_summary['zip_crc_bad_member']
with zipfile.ZipFile(base) as az, zipfile.ZipFile(dev) as dz:
    shared_libs = {n: sha_bytes(az.read(n)) == sha_bytes(dz.read(n)) for n in dz.namelist() if n.startswith('lib/') and n.endswith('.so') and n in az.namelist()}
    common_assets = set(az.namelist()) & set(dz.namelist())
    dev_asset_matches = Counter()
    for n in sorted(common_assets):
        if n.startswith('assets/') and not n.endswith('/'):
            a, b = az.getinfo(n), dz.getinfo(n)
            key = 'matches_base_crc' if (a.file_size,a.CRC)==(b.file_size,b.CRC) else 'differs_from_base'
            dev_asset_matches[key] += 1
    for n in ('assets/main.lua','assets/scripts/main.lua'):
        if n in dz.namelist():
            dev_summary[n+'_sha256'] = sha_bytes(dz.read(n))

with (baseline/'inventory.csv').open(encoding='utf-8-sig',newline='') as stream:
    prior = {r['source']:r for r in csv.DictReader(stream)}
baseline_metrics = json.loads((baseline/'validation_summary.json').read_bytes())
top, project = defaultdict(Counter), defaultdict(Counter)
counts = Counter()
issues = []
fields = ('scope','path','bytes','extension','type','actual_format_previous_audit','apk_crc32','baseline_readiness',
          'baseline_export_paths','category','status')
with (report/'RESOURCE_INVENTORY.csv').open('x',encoding='utf-8-sig',newline='') as stream:
    out=csv.DictWriter(stream,fields)
    out.writeheader()
    for directory, subdirs, files in os.walk(root, onerror=lambda e: issues.append(str(e))):
        current=Path(directory)
        for name in list(subdirs):
            path=current/name
            if path.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                subdirs.remove(name)
                counts['reparse_points_skipped'] += 1
                out.writerow(dict(scope='workspace', path=path.relative_to(root).as_posix(), type='reparse_point',status='not_followed'))
        counts['directories'] += 1
        for name in sorted(files):
            path=current/name
            relative=path.relative_to(root).as_posix()
            try:
                metadata=path.lstat()
                if metadata.st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                    counts['reparse_points_skipped'] += 1
                    out.writerow(dict(scope='workspace', path=relative, type='reparse_point',status='not_followed'))
                    continue
            except OSError as error:
                issues.append(str(error))
                out.writerow(dict(scope='workspace',path=relative,status='metadata_error'))
                continue
            parts=relative.split('/')
            prior_row=prior.get(relative,{})
            type_name=kind(relative)
            add(top,parts[0],metadata.st_size)
            if parts[0]=='TranKyLoanThe':
                group='/'.join(parts[:3]) if len(parts)>3 and parts[1]=='client' else '/'.join(parts[:2])
                add(project,group,metadata.st_size)
                counts[type_name] += 1
            counts['physical_files'] += 1
            out.writerow(dict(scope='workspace',path=relative,bytes=metadata.st_size,extension=extension(relative),
                type=type_name,actual_format_previous_audit=prior_row.get('format',''),
                baseline_readiness=prior_row.get('readiness',''),baseline_export_paths=prior_row.get('existing_outputs',''),
                category=prior_row.get('category',''),status='metadata_read'))
    with zipfile.ZipFile(base) as archive:
        for item in archive.infolist():
            if item.is_dir():
                continue
            name=item.filename
            previous=prior.get(name,{})
            valid_prior=str(item.file_size)==previous.get('apk_bytes') and f'{item.CRC:08x}'==previous.get('apk_crc')
            counts['base_apk_entries'] += 1
            counts['base_apk_matches_prior_identity' if valid_prior else 'base_apk_changed_entry'] += 1
            out.writerow(dict(scope='base_apk',path=name,bytes=item.file_size,extension=extension(name),
                type='archive_member',actual_format_previous_audit=previous.get('format','') if valid_prior else '',
                apk_crc32=f'{item.CRC:08x}',baseline_readiness=previous.get('readiness','') if valid_prior else '',
                baseline_export_paths=previous.get('existing_outputs','') if valid_prior else '',
                category=previous.get('category','') if valid_prior else '',
                status='crc_checked_matches_prior' if valid_prior else 'crc_checked_no_prior_match'))
result=dict(counts=counts,top=top,project=project,scan_errors=issues,base_apk=base_summary,native_dev_apk=dev_summary,
            native_dev_binary_identical_to_base=shared_libs,native_dev_common_assets=dev_asset_matches,
            verified_base_resources=baseline_metrics)
with (report/'audit_facts.json').open('x',encoding='utf-8') as f:
    json.dump(result,f,indent=2,ensure_ascii=False)
print(json.dumps(dict(counts=counts,scan_errors=len(issues),top=top,project=project,
                      release=base_summary,native=dev_summary,shared_libs=shared_libs,
                      dev_asset_matches=dev_asset_matches),ensure_ascii=False))
