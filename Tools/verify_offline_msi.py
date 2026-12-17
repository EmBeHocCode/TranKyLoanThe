"""Run the Local Dev MSI fixture while Windows has no default uplink route."""
import json
import os
import re
import sqlite3
import subprocess
import time
from contextlib import closing
from pathlib import Path
from urllib.request import ProxyHandler, build_opener

ROOT = Path(__file__).resolve().parents[1]
ADB = Path(os.environ.get("TRANKY_ADB", Path(os.environ["ProgramFiles"]) / "BlueStacks_msi5/HD-Adb.exe"))
DOTNET = Path(os.environ["LOCALAPPDATA"]) / "TranKyLoanThe/dotnet/dotnet.exe"
SERVER = ROOT / "Build/Phase2Artifacts/bin/TranKyLoanThe.Server/release/TranKyLoanThe.Server.dll"
DB = ROOT / "Data/phase2-msi.sqlite3"
RUN_ID = os.environ.get("TRANKY_OFFLINE_RUN_ID", "local")
USERNAME = os.environ.get("TRANKY_MSI_FIXTURE_USERNAME", "msifixture")
if not re.fullmatch(r"[A-Za-z0-9_-]{1,32}", RUN_ID):
    raise ValueError("Invalid test run ID.")
if not re.fullmatch(r"[A-Za-z0-9_]{3,24}", USERNAME):
    raise ValueError("Invalid fixture username.")
REPORT = ROOT / f"Reports/PHASE2_OFFLINE_{RUN_ID}.json"
PACKAGE = "vn.trankyloan.the.localdev"
ACTIVITY = PACKAGE + "/vn.trankyloan.the.offline.nativeui.LoginActivity"
PASSWORD = os.environ.pop("TRANKY_MSI_FIXTURE_PASSWORD")
result = {"status": "not_completed", "route_checks": [], "app_checks": {}}
if not PASSWORD.isalnum():
    raise ValueError("The fixture password must be ASCII alphanumeric")


def adb(*args):
    return subprocess.check_output([str(ADB), "-s", os.environ.get("TRANKY_ADB_SERIAL", "emulator-5554"), *args], text=True, timeout=10)


def tap(x, y):
    adb("shell", "input", "tap", str(x), str(y))


def type_committed(x, y, text):
    tap(x, y)
    time.sleep(0.6)
    adb("shell", "input", "text", text)
    adb("shell", "input", "keyevent", "KEYCODE_ENTER")
    time.sleep(0.5)


def route_count():
    command = (
        "$ErrorActionPreference='Stop'; "
        "@(Get-NetRoute | Where-Object { $_.DestinationPrefix -in '0.0.0.0/0','::/0' "
        "-and $_.State -ne 'Dead' }).Count"
    )
    value = subprocess.check_output(
        ["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command],
        timeout=8, text=True, creationflags=subprocess.CREATE_NO_WINDOW
    )
    return int(value.strip())


def check_routes(stage):
    count = route_count()
    result["route_checks"].append({"stage": stage, "default_ipv4_ipv6_routes": count})
    if stage != "preflight" and count != 0:
        raise RuntimeError("A Windows default route returned before the ca thu ended.")
    return count


def wait_marker(pid, pattern, timeout=7):
    until = time.monotonic() + timeout
    while time.monotonic() < until:
        lines = adb("logcat", "-d", "--pid=" + pid, "-s", "TranKyOffline:I")
        if re.search(pattern, lines):
            return
        time.sleep(0.3)
    raise RuntimeError("Missing MSI marker: " + pattern)


def formation_row():
    with closing(sqlite3.connect(DB.as_uri() + "?mode=ro", uri=True)) as db:
        return db.execute("""
            SELECT c.uid, c.formation_slot, c.revision
            FROM local_dev_characters c JOIN players p ON p.id=c.account_id
            WHERE p.username=?
        """, (USERNAME,)).fetchone()


def wait_health():
    opener = build_opener(ProxyHandler({}))
    until = time.monotonic() + 10
    while time.monotonic() < until:
        try:
            with opener.open("http://127.0.0.1:5097/health", timeout=1) as reply:
                if json.load(reply).get("status") == "ready":
                    return
        except OSError:
            time.sleep(0.2)
    raise RuntimeError("Loopback host did not respond.")


def run():
    check_routes("preflight")
    expected = formation_row()
    assert expected is not None and expected[1] == 1, "Place the starter in slot one before the offline fixture."
    forwards = [line.split()[-2:] for line in adb("reverse", "--list").splitlines() if line.strip()]
    if ["tcp:5097", "tcp:5097"] not in forwards:
        raise RuntimeError("Expected ADB reverse mapping is not present.")

    with (ROOT / f"Logs/offline-fixture-server-{RUN_ID}.log").open("xb") as log:
        host = subprocess.Popen([str(DOTNET), str(SERVER), "--LocalDev:Enabled", "true",
            "--Storage:Path", str(DB)], cwd=ROOT, stdout=log, stderr=subprocess.STDOUT,
            creationflags=subprocess.CREATE_NEW_PROCESS_GROUP | subprocess.CREATE_NO_WINDOW)
        try:
            wait_health()
            print("ARMED: waiting for Windows to lose its default uplink route.", flush=True)
            until = time.monotonic() + 300
            while route_count() != 0:
                if time.monotonic() > until:
                    raise RuntimeError("No offline window was detected.")
                time.sleep(0.5)

            check_routes("before_android_restart")
            adb("shell", "am", "force-stop", PACKAGE)
            adb("shell", "am", "start", "-W", "-n", ACTIVITY)
            pid = adb("shell", "pidof", PACKAGE).strip()
            if not pid.isdecimal():
                raise RuntimeError("Could not identify the Local Dev process.")
            wait_marker(pid, "Original Cocos login panel and edit boxes loaded")
            type_committed(650, 360, USERNAME)
            type_committed(650, 478, PASSWORD)
            tap(971, 623)
            wait_marker(pid, "Local authentication result: signed_in")
            result["app_checks"]["authenticated_from_msi"] = True
            check_routes("after_msi_login")
            tap(799, 752)
            wait_marker(pid, "Local Dev lobby loaded from server profile")
            result["app_checks"]["lobby_hydrated_from_restarted_server"] = True
            time.sleep(4.5)
            tap(62, 43)
            time.sleep(0.7)
            tap(73, 806)
            wait_marker(pid, rf"Local Dev formation loaded, revision {expected[2]}\b")
            tap(106, 829)
            wait_marker(pid, "Local Dev formation saved by server")
            check_routes("after_msi_formation")
            with closing(sqlite3.connect(DB.as_uri() + "?mode=ro", uri=True)) as db:
                assert db.execute("PRAGMA integrity_check").fetchone() == ("ok",)
            row = formation_row()
            assert row == expected, row
            result["app_checks"]["formation_save_idempotent"] = True
            result["persisted_test_record"] = {"uid": row[0], "slot": row[1], "revision": row[2]}
            result["status"] = "passed"
        finally:
            host.terminate()
            host.wait(timeout=8)

try:
    run()
except (AssertionError, RuntimeError, OSError, subprocess.SubprocessError) as failure:
    result["error"] = type(failure).__name__ if isinstance(failure, subprocess.SubprocessError) else str(failure)
    raise
finally:
    with REPORT.open("x", encoding="utf-8") as report:
        json.dump(result, report, indent=2)
        report.write("\n")
    print(result["status"], flush=True)
