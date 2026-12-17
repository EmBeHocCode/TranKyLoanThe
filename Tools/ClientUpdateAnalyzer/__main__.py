"""Windows entry point. Run python -B Tools/ClientUpdateAnalyzer run."""
import argparse
from contextlib import contextmanager
from pathlib import Path
import json
import os
import sqlite3
import sys
from tempfile import TemporaryDirectory
import uuid
import zipfile

from collect import capture, describe, read
from compare import compare
from device import GAME
from snapshot import event, publish, select, snapshots, unchanged, verify

PROJECT=Path(__file__).resolve().parents[2]
# Keep snapshots separate from the game source, even with a local baseline.
sources=json.loads((PROJECT/"Resources/sources.json").read_text(encoding="utf8"))
default_root=PROJECT/Path(os.environ.get("TRANKY_ASSET_ROOT") or sources["assetRoot"])/"ClientSnapshots"
ROOT=(PROJECT/Path(os.environ.get("TRANKY_SNAPSHOT_ROOT") or default_root)).resolve()/GAME

@contextmanager
def writer(root):
    import msvcrt
    root.mkdir(parents=True,exist_ok=True)
    with (root/".writer").open("a+b") as f:
        f.seek(0)
        try:
            msvcrt.locking(f.fileno(),msvcrt.LK_NBLCK,1)
        except OSError:
            raise RuntimeError("Đang có lượt thu snapshot khác. Chờ lượt đó kết thúc.") from None
        try:
            yield
        finally:
            f.seek(0)
            msvcrt.locking(f.fileno(),msvcrt.LK_UNLCK,1)

def run(args):
    with writer(ROOT):
        history=snapshots(ROOT)
        last=history[-1] if history else None
        if last and not args.force and unchanged(args,last,PROJECT):
            event(ROOT,"verified-unchanged",last)
            print("UNCHANGED · SHA-256 OK ·",last/"reports/README.md")
            return
        # A private, unique staging directory. publish() renames it only after verification.
        with TemporaryDirectory(dir=ROOT,prefix=".pending-") as temp:
            stage=Path(temp)
            capture(args,stage,PROJECT,ROOT)
            output=publish(stage,PROJECT,ROOT,last)
        print("SNAPSHOT · SHA-256 OK ·",output/"reports/README.md")

def main():
    if hasattr(sys.stdout,"reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    parser=argparse.ArgumentParser(description="Client Update Analyzer · MSI chỉ đọc")
    sub=parser.add_subparsers(dest="command",required=True)
    for cmd,help_ in [("probe","Kiểm tra MSI, package và phạm vi Hot Update"),
                      ("run","Thu, phân tích, so sánh và kiểm SHA-256")]:
        p=sub.add_parser(cmd,help=help_)
        p.add_argument("--instance",help="Ví dụ Pie64")
        p.add_argument("--adb",type=Path,help="Đường dẫn adb.exe tương thích")
        p.add_argument("--conf",type=Path,help="Đường dẫn bluestacks.conf")
        if cmd=="run":
            p.add_argument("--aapt2",type=Path)
            p.add_argument("--force",action="store_true",help="Tạo mốc mới dù đầu vào trùng, không ghi đè")
    sub.add_parser("list",help="Liệt kê ID snapshot")
    p=sub.add_parser("verify",help="Đối chiếu tệp và SHA-256")
    p.add_argument("snapshot",nargs="?",default="latest")
    p=sub.add_parser("diff",help="So hai mốc bất kỳ, lưu vào .comparisons")
    p.add_argument("old")
    p.add_argument("new",nargs="?",default="latest")
    p.add_argument("--scope",choices=["base","dev","sources"],default="base")
    args=parser.parse_args()
    if args.command=="probe":
        print(json.dumps(describe(args),ensure_ascii=False,indent=2))
    elif args.command=="run":
        run(args)
    elif args.command=="list":
        for folder in snapshots(ROOT):
            print(folder.name)
    elif args.command=="verify":
        folder=select(ROOT,args.snapshot)
        verify(folder)
        print("SHA-256 OK ·",folder)
    else:
        a,b=select(ROOT,args.old),select(ROOT,args.new)
        for folder in {a,b}:
            verify(folder)
        target=ROOT/".comparisons"/(args.scope+"-"+uuid.uuid4().hex[:12])
        target.mkdir(parents=True)
        file=args.scope+".json"
        compare(read(a/file),read(b/file),target,old_label=a.name,new_label=b.name)
        print(target/"diff.md")

if __name__=="__main__":
    try:
        main()
    except (ValueError, OSError, RuntimeError, KeyError, sqlite3.Error, zipfile.BadZipFile) as exc:
        print("Lỗi Analyzer ·",exc,file=sys.stderr)
        sys.exit(1)
