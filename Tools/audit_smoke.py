"""Check the copied C# prototype with synthetic identities and loopback-only HTTP."""
import json
import secrets
import sqlite3
import subprocess
import os
import time
import re
from contextlib import contextmanager, closing
from http.cookiejar import CookieJar
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import HTTPCookieProcessor, ProxyHandler, Request, build_opener

workspace = Path(__file__).resolve().parents[1]
audit = workspace / 'Build/Audit'
copied = audit / 'source-copy'
dotnet = Path(os.environ['LOCALAPPDATA']) / 'TranKyLoanThe/dotnet/dotnet.exe'
trial = copied / 'src/OfflineTrial/bin/Release/net10.0/TranKyLoanThe.OfflineTrial.dll'
server = copied / 'server/TranKyLoanThe.Server/bin/Release/net10.0/TranKyLoanThe.Server.dll'
sandbox = audit / 'smoke'
sandbox.mkdir()
db_trial = sandbox / 'trial.sqlite3'
db_server = sandbox / 'server.sqlite3'
report_file = workspace / 'Reports/audit_smoke.json'
test_status = {}

def success(key, detail=True):
    test_status[key] = detail

def trial_call(operation, run=None):
    args = [str(dotnet), str(trial), operation, str(db_trial)]
    if run is not None:
        args.append(run)
    result = subprocess.run(args, cwd=sandbox, capture_output=True, encoding='utf-8', timeout=15, check=True)
    return json.loads(result.stdout)

@contextmanager
def running_server(number):
    logfile = sandbox / f'host-{number}.log'
    with logfile.open('xb') as output:
        proc = subprocess.Popen(
            [str(dotnet), str(server), '--urls', 'http://127.0.0.1:0', '--Storage:Path', str(db_server),
             '--PreviewUi:Enabled', 'false', '--Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics', 'Warning'],
            cwd=sandbox, stdout=output, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW
        )
        try:
            until = time.monotonic() + 20
            while time.monotonic() < until:
                match = re.search(r'Now listening on: http://127\.0\.0\.1:(\d+)', logfile.read_text(encoding='utf-8',errors='replace'))
                if match:
                    yield 'http://127.0.0.1:' + match[1]
                    return
                if proc.poll() is not None:
                    raise RuntimeError(f'Audit host exited before listening. Inspect {logfile.name}')
                time.sleep(0.2)
            raise RuntimeError('Audit host did not become ready')
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=10)

def client(base):
    opener = build_opener(ProxyHandler({}), HTTPCookieProcessor(CookieJar()))
    def exchange(route, expected=200, method='GET', value=None, bearer=None):
        if not route.startswith('/') or route.startswith('//'):
            raise ValueError('Invalid test route')
        headers = {'X-Tran-Ky-Client': '1'}
        if bearer:
            headers['Authorization'] = 'Bearer ' + bearer
        body = None
        if value is not None:
            headers['Content-Type'] = 'application/json'
            body = json.dumps(value).encode()
        request = Request(base + route, data=body, headers=headers, method=method)
        try:
            result = opener.open(request, timeout=5)
        except HTTPError as error:
            result = error
        with result:
            code = result.getcode()
            payload = result.read()
        assert code == expected, f'{method} {route}: expected HTTP {expected}, got {code}'
        return json.loads(payload) if payload else None
    return exchange

def integrity(path):
    with closing(sqlite3.connect(path.as_uri() + '?mode=ro', uri=True)) as db:
        assert db.execute('PRAGMA integrity_check').fetchall() == [('ok',)]
        return db.execute('PRAGMA user_version').fetchone()[0]

def run():
    before = trial_call('status')
    first = trial_call('play','audit-run')
    second = trial_call('play','audit-run')
    record = trial_call('replay','audit-run')
    assert first['profile']['stamina'] < before['stamina']
    assert not first['alreadyRecorded'] and second['alreadyRecorded']
    assert second['profile'] == first['profile'] == trial_call('status')
    assert record == first['run'] == second['run']
    success('offline_trial_save_replay_idempotency', dict(rules=record['replay']['rulesVersion'],
          events=len(record['replay']['events']), one_stamina_deduction=before['stamina']-first['profile']['stamina']))
    integrity(db_trial)
    success('prototype_trial_sqlite_integrity')

    host_identity = {'username': 'audit_host', 'password': secrets.token_urlsafe(20)}
    guest_identity = {'username': 'audit_guest', 'password': secrets.token_urlsafe(20)}
    with running_server(1) as base:
        host, guest = client(base), client(base)
        assert host('/health')['status'] == 'ready'
        realm = host('/api/client/servers')[0]
        assert realm['status'] == 'open'
        host('/api/me', 401)
        host('/api/accounts', 201, 'POST', host_identity)
        guest('/api/accounts', 201, 'POST', guest_identity)
        player = host('/api/client/session', 200, 'POST', host_identity)
        assert player['username'] == host_identity['username']
        entered = host('/api/client/session/enter', 200, 'POST', {'serverId': realm['id']})
        assert entered['id'] == player['id']
        renamed = host('/api/client/session/profile', 200, 'PUT', {'displayName': 'Audit Fixture'})
        assert renamed['displayName'] == 'Audit Fixture'
        host_cookie = host('/api/client/session')
        assert host_cookie['displayName'] == renamed['displayName']
        success('http_local_profile_cookie_enter_rename')
        host_auth = host('/api/sessions', 200, 'POST', host_identity)['token']
        guest_auth = guest('/api/sessions', 200, 'POST', guest_identity)['token']
        lineup = [hero['id'] for hero in host('/api/roster', bearer=host_auth)]
        assert len(lineup) == 3
        reordered = lineup[::-1]
        line = host('/api/lineup', 200, 'PUT', {'heroIds': reordered}, host_auth)
        assert line['lineup'] == reordered
        room = host('/api/rooms', 201, 'POST', bearer=host_auth)
        joined = guest('/api/rooms/join', 200, 'POST', {'code': room['code']}, guest_auth)
        assert joined['id'] == room['id']
        result = host(f"/api/rooms/{room['id']}/start", 200, 'POST', bearer=host_auth)
        rewarded_host = host('/api/me', bearer=host_auth)
        rewarded_guest = guest('/api/me', bearer=guest_auth)
        duplicate = host(f"/api/rooms/{room['id']}/start", 200, 'POST', bearer=host_auth)
        assert result['state'] == 'finished' and result['replay'] == duplicate['replay']
        assert host('/api/me', bearer=host_auth)['coins'] == rewarded_host['coins']
        assert guest('/api/me', bearer=guest_auth)['coins'] == rewarded_guest['coins']
        success('http_sample_lineup_room_replay_no_double_reward',
                dict(rules=result['replay']['rulesVersion'], events=len(result['replay']['events'])))
    with running_server(2) as base:
        host = client(base)
        login = host('/api/sessions', 200, 'POST', host_identity)
        saved = host('/api/me', bearer=login['token'])
        assert saved['displayName'] == 'Audit Fixture' and saved['lineup'] == reordered
        assert saved['coins'] == rewarded_host['coins']
        persisted_room = host(f"/api/rooms/{room['id']}", bearer=login['token'])
        assert persisted_room['replay'] == result['replay']
    success('restart_restores_profile_lineup_coins_replay', dict(sqlite_version=integrity(db_server)))

try:
    run()
finally:
    with report_file.open('x',encoding='utf-8') as report:
        json.dump(test_status, report, indent=2)
    print(json.dumps(test_status))
