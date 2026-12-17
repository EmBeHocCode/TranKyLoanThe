"""Exercise Dev 03 over ADB reverse. Only the dedicated fixture host and Dev package are changed."""
import argparse
import os
import json
import re
import secrets
import ssl
import sqlite3
import subprocess
import time
from contextlib import closing
from pathlib import Path
from urllib.parse import urlsplit
from urllib.request import HTTPSHandler, ProxyHandler, Request, build_opener

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--run', required=True)
parser.add_argument('--apk', required=True, type=Path)
parser.add_argument('--lan-url')
parser.add_argument('--local-url', default='http://127.0.0.1:5104')
parser.add_argument('--ca', type=Path)
parser.add_argument('--db', required=True, type=Path)
parser.add_argument('--manage-with', type=Path, help='PowerShell 7 executable. Start and restart an isolated test host.')
parser.add_argument('--server-certificate', type=Path)
parser.add_argument('--capture-rules', action='store_true')
parser.add_argument('--allow-foreground-switch', action='store_true',
                    help='Explicitly let the smoke test foreground Dev when another app is visible.')
app = parser.parse_args()
if not re.fullmatch(r'[a-zA-Z0-9-]{1,24}', app.run):
    raise ValueError('Invalid run ID.')

root = Path(__file__).resolve().parent.parent
adb_path = Path(os.environ.get("TRANKY_ADB", Path(os.environ.get("ProgramFiles",".")) / "BlueStacks_msi5/HD-Adb.exe"))
package = 'vn.trankyloan.the.localdev'
activity = package + '/vn.trankyloan.the.offline.nativeui.LoginActivity'
apk = app.apk.resolve(strict=True)
db_path = app.db.resolve()
base = app.lan_url or app.local_url
endpoint = urlsplit(base)
port = f'tcp:{endpoint.port}'
if not app.lan_url and (endpoint.scheme != 'http' or endpoint.hostname != '127.0.0.1' or not endpoint.port):
    raise ValueError('The loopback fixture needs an HTTP loopback URL and a port.')
if app.lan_url and (not app.lan_url.startswith('https://') or not app.ca):
    raise ValueError('The LAN fixture needs an HTTPS URL, public CA and matching Dev APK.')
if not db_path.is_relative_to(root/'Build') or (app.manage_with and app.lan_url and not app.server_certificate):
    raise ValueError('Managed smoke tests require a fixture database under Build and a TLS certificate for LAN.')
context = ssl.create_default_context(cafile=str(app.ca) if app.ca else None)
opener = build_opener(ProxyHandler({}),HTTPSHandler(context=context))
username = 'qa' + secrets.token_hex(6)
password = secrets.token_hex(12)
report = {'status': 'incomplete', 'transport': 'lan_https' if app.lan_url else 'adb_reverse', 'checks': {}}
run_folder = root / 'Build' / ('Phase4Msi-' + app.run)
run_folder.mkdir(exist_ok=False)

def adb(*args, timeout=10, binary=False):
    return subprocess.check_output([str(adb_path), '-s', os.environ.get('TRANKY_ADB_SERIAL', 'emulator-5554'), *args],
                                   text=not binary, timeout=timeout, stderr=subprocess.PIPE)

def http(method, path, data=None, token=None):
    headers = {'Content-Type': 'application/json'}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    request = Request(base+path, data=None if data is None else json.dumps(data).encode(),
                      headers=headers, method=method)
    with opener.open(request, timeout=5) as response:
        return json.load(response)

def manage(action):
    command = [str(app.manage_with), '-NoProfile', '-File', str(root/'Scripts'/f'{action}Server.ps1'),
               '-Port', str(endpoint.port)]
    if action == 'Run':
        command += ['-Environment', 'Testing', '-PlayerDatabase', str(db_path),
                    '-CatalogDatabase', str(db_path.with_name('catalog.sqlite3')), '-ImportBaseline']
        if app.lan_url:
            command += ['-LanIp', endpoint.hostname, '-CertificatePath', str(app.server_certificate)]
    subprocess.run(command, check=True, timeout=30)

def tap(x, y):
    adb('shell', 'input', 'tap', str(x), str(y))

def text(x, y, value):
    tap(x, y)
    time.sleep(.6)
    adb('shell', 'input', 'text', value)
    adb('shell', 'input', 'keyevent', 'KEYCODE_ENTER')
    time.sleep(.5)

def wait_marker(pid, marker, timeout=16):
    until = time.monotonic()+timeout
    while time.monotonic()<until:
        log = adb('logcat','-d','--pid='+pid,'-s','TranKyOffline:I')
        if re.search(marker, log):
            return
        time.sleep(.4)
    raise RuntimeError('Expected marker: '+marker)

def capture(name):
    (run_folder/(name+'.png')).write_bytes(adb('exec-out','screencap','-p',binary=True))

def launch():
    adb('shell','am','force-stop',package)
    adb('shell','am','start','-W','-n',activity,timeout=30)
    deadline = time.monotonic()+35
    while time.monotonic()<deadline:
        pid=adb('shell','pidof',package).strip()
        if pid.isdecimal():
            try:
                wait_marker(pid,'Original Cocos login panel and edit boxes loaded',timeout=2)
                return pid
            except RuntimeError:
                pass
        time.sleep(.4)
    raise RuntimeError('Dev did not reach the Cocos login panel after start.')

def enter():
    pid=launch()
    text(650,360,username)
    text(650,478,password)
    tap(971,623)
    wait_marker(pid,'Local authentication result: signed_in')
    tap(799,752)
    wait_marker(pid,'Local Dev lobby loaded from server profile')
    time.sleep(4)
    # The Phase 2 image is byte-identical when the optional intro is in its stable frame.
    intro=root/'Build/localdev-after-guide.png'
    if intro.is_file() and adb('exec-out','screencap','-p',binary=True)==intro.read_bytes():
        tap(62,43)
        time.sleep(1.3)
    return pid

def open_formation(pid, revision):
    marker = rf'Local Dev formation loaded, revision {revision}\b'
    for x,y in ((73,806), (708,555), (73,806)):
        tap(x,y)
        try:
            wait_marker(pid,marker,timeout=4)
            return
        except RuntimeError:
            pass
    raise RuntimeError('Expected marker: '+marker)

def row():
    with closing(sqlite3.connect(db_path.as_uri()+'?mode=ro',uri=True)) as db:
        assert db.execute('PRAGMA integrity_check').fetchone()==('ok',)
        assert not db.execute('PRAGMA foreign_key_check').fetchall()
        return db.execute("""
            SELECT c.id,f.slot,c.revision FROM characters c JOIN players p ON c.account_id=p.id
            LEFT JOIN formation_slots f ON f.character_id=c.id AND f.mode='main'
            WHERE p.username=?
            """,(username,)).fetchone()

created_reverse = False
active_host = False
device_changed = False
try:
    focus=adb('shell','dumpsys','window')
    found=re.search(r'mCurrentFocus=Window\{[^\n]*? u0 ([^\s}]+)',focus)
    if not app.allow_foreground_switch and (not found or not found[1].startswith(package+'/')):
        raise RuntimeError('Bring Local Dev to the foreground before running this smoke test.')
    if app.manage_with:
        assert not db_path.exists(), 'Use a fresh fixture database for the first boot.'
        manage('Run')
        active_host=True
    assert http('GET','/health')['rules']=='local-dev'
    assert 'Physical size: 1600x900' in adb('shell','wm','size')
    if not app.lan_url:
        assert port not in adb('reverse','--list'), 'Fixture ADB port is already mapped.'
    adb('install','-r',str(apk),timeout=45)
    device_changed = True
    assert 'versionCode=3 ' in adb('shell','dumpsys','package',package), 'Dev 03 is not installed.'
    report['checks']['installed_dev_only']=True
    if not app.lan_url:
        adb('reverse',port,port)
        created_reverse=True

    auth={'username':username,'password':password}
    http('POST','/api/accounts',auth)
    bearer=http('POST','/api/sessions',auth)['token']
    initial=http('POST','/api/local-dev/v1/profile',
                 {'templateId':1,'name':secrets.token_hex(3)},bearer)
    assert initial['formation_slot'] is None
    pid=enter()
    report['checks']['msi_login_and_lobby']=True
    if app.capture_rules:
        log = adb('logcat','-d','--pid='+pid,'-s','TranKyOffline:I')
        fields = dict(re.findall(r'Phase4Policy (name_change_cost|battle_number_limit|discharge_level_limit)=([0-9,|]+)',log))
        assert 'name_change_cost' in fields, 'No verified rename fee from the Dev catalog probe.'
        with (run_folder/'client-policy.json').open('x',encoding='utf-8') as handle:
            json.dump({'baseline':'1.4.4199', 'record':1, 'table':'current_config', 'fields':fields},handle,indent=2)
    open_formation(pid,1)
    tap(106,829)
    wait_marker(pid,'Local Dev formation saved by server')
    assert row()==(initial['uid'],1,2)
    report['checks']['msi_wrote_formation_and_sqlite_verified']=True
    capture('formation-written')

    if app.manage_with:
        manage('Stop')
        active_host=False
        manage('Run')
        active_host=True
        assert http('GET','/health')['rules']=='local-dev'
        assert row()==(initial['uid'],1,2)
        rule=http('GET','/api/local-dev/v1/config/unlocks/106',token=bearer)
        assert rule['requiredLevel']==60
        report['checks']['persistence_and_catalog_after_server_restart']=True

    # Restart the Cocos process separately to validate a fresh client snapshot.
    pid=enter()
    open_formation(pid,2)
    report['checks']['formation_loaded_after_android_restart']=True
    capture('formation-after-restart')
    # The main hero slot acts as a link to the original roster panel.
    tap(96,200)
    try:
        wait_marker(pid,'Local Dev roster loaded from server, entries 1',timeout=5)
    except RuntimeError:
        capture('roster-needs-position')
        raise
    report['checks']['roster_from_server']=True
    capture('roster')
    report['status']='passed'
except (AssertionError, OSError, subprocess.SubprocessError, RuntimeError) as error:
    report['error']=str(error) if isinstance(error,(AssertionError,RuntimeError)) else type(error).__name__
    if device_changed:
        try:
            capture('failed')
        except (OSError,subprocess.SubprocessError):
            pass
    raise
finally:
    if active_host:
        manage('Stop')
    if created_reverse:
        adb('reverse','--remove',port)
    with (run_folder/'result.json').open('x',encoding='utf8') as handle:
        json.dump(report,handle,indent=2)
    print(json.dumps(report))
