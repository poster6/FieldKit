"""FieldKit / GPT-6.3 Astra · 开个玩啸 — isolated, local QA for Windows x64."""
from pathlib import Path
import hashlib
import http.server
import json
import os
import shutil
import struct
import subprocess
import sys
import threading

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT / "tests"))
from fieldmock import Demo


def need(condition, message):
    if not condition:
        raise RuntimeError(message)


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def fixture(path, number):
    """Small original metadata fixture. It is never sent to a game."""
    def pack(fmt, *values):
        return struct.pack("<"+fmt, *values)
    blob = ("QA %03d" % number).encode()
    metadata = b"BF1 QA\0FieldKit QA\0Gameplay\0" + b"1.0\0Local test fixture\0\0"
    slots = b"".join(pack("Bi", 0, -1) + title + b"\0" + pack("i", 0)
                     for title in [b"Icon", b"Screenshot0", b"Screenshot1", b"Screenshot2", b"Screenshot3"])
    item = pack("Bi", 1, 0) + f"qa/data{number}\0".encode()
    item += hashlib.sha1(blob).digest() + pack("qBI", len(blob), 0, 0) + b"\0" + pack("i", 0)
    table = b"\x03bf1" + pack("i", 1386013) + metadata + pack("i", 6) + slots + item
    path.write_bytes(b"FROSTY\0\1"+pack("iqi", 5, 24+len(table), 1)+table+pack("qq", 0, len(blob))+blob)


def config(root, count=9, enabled=3):
    mods = root / "FrostyModManager/Mods/bf1"
    mods.mkdir(parents=True)
    files = ["训练场光照", "载具涂装", "装备名称", "地图标识", "小队界面", "战地电台", "冬季迷彩", "步兵装备", "天空与云层"]
    for i, name in enumerate(files[:count]):
        fixture(mods / (name+".fbmod"), i+1)
    for f in ("bf1.exe", "Data/layout.toc", "Patch/layout.toc", "Patch/initfs_Win32"):
        p = root / f
        p.parent.mkdir(exist_ok=True)
        p.write_text("test fixture only", encoding="utf8")
    scheme = "|".join(name+".fbmod:True" for name in files[:enabled])
    doc = dict(Games=dict(bf1=dict(GamePath=str(root), Options=dict(SelectedPack="FieldKit"), Packs=dict(FieldKit=scheme))))
    out = root / "test.json"
    out.write_text(json.dumps(doc), encoding="utf8")
    return out


class LocalRun:
    def __init__(self, root):
        self.root = root
        root.mkdir(parents=True, exist_ok=False)
        sandbox = root/"program"
        sandbox.mkdir()
        for name in ("FieldKit.exe", "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll", "WebView2Loader.dll"):
            shutil.copyfile(ROOT/"bin/qa"/name, sandbox/name)
        self.exe = sandbox/"FieldKit.exe"
        self.env = {k:v for k, v in os.environ.items() if not k.startswith("FIELDKIT_")}
        self.passed = {}

    def run(self, *args, timeout=150):
        key = args[0].lstrip("-")
        job = subprocess.run([str(self.exe), *map(str,args)], cwd=self.exe.parent, env=self.env,
                             capture_output=True, timeout=timeout)
        log = (job.stderr+job.stdout).decode("utf-8-sig", "replace").replace("\r\n","\n")
        (self.root/(key+".log")).write_text(log, encoding="utf8")
        need(job.returncode==0, key+" failed\n"+log[-1600:])
        count = sum(line.startswith("PASS") for line in log.splitlines())
        if key.endswith("-tests"):
            need(count>0, key+" returned no results")
            self.passed[key] = count
        print(key, "PASS", count if count else "", flush=True)

    def suite(self, frosty, bot079=None, bot081=None, ui=False, bot082=None):
        sample = self.root/"Example.fbmod"
        fixture(sample, 1)
        guide = self.root/"guide"
        self.run("--guide-tests", guide, sample)
        conf = (guide/"fixture.txt").read_text(encoding="utf-8-sig").strip()
        need(Path(conf).resolve().is_relative_to(self.root.resolve()), "Only fixture configs are accepted")
        self.env["FIELDKIT_TEST_CONFIG"] = conf
        self.run("--bili-tests")
        if bot079 and bot081:
            game = guide/"游戏 BF1"
            profile = dict(GamePath=str(game), Options=dict(SelectedPack="FieldKit"), Packs=dict(FieldKit=""))
            (game/"standalone.json").write_text(json.dumps(dict(Games=dict(bf1=profile))), encoding="utf8")
            if not bot082:
                print("SKIP temporary AI Patch 0.8.2 sample")
            self.run("--bot-tests", game, bot079, bot081, "-", *([bot082] if bot082 else []), timeout=300)
        else:
            print("SKIP bot-tests · supply all three reference archives for release checks")
        self.run("--check-tests", self.root/"diagnosis", frosty, conf)
        self.env["FIELDKIT_TEST_CONFIG"] = str(config(self.root/"demo"))
        self.run("--screen", "0", "-", self.root/"list.png")
        if ui:
            self.run("--flow-tests", self.root/"ui", self.root/"demo/test.json", timeout=240)
        self.env["FIELDKIT_TEST_CONFIG"] = str(config(self.root/"regression"))
        with http.server.HTTPServer(("127.0.0.1",0),Demo) as mock:
            self.env["FIELDKIT_TEST_PORT"] = str(mock.server_port)
            mock.timeout = 30
            thread = threading.Thread(target=mock.handle_request, daemon=True)
            thread.start()
            self.run("--test", self.root/"local")
            thread.join(2)
        report = (self.root/"local/result.txt").read_text(encoding="utf-8-sig")
        need("PASS: empty library" in report and "PASS: download URL" in report, "Local suite did not complete")
        self.passed["local-groups"]=sum(line.startswith("PASS:") for line in report.splitlines())
        print("PASS local workflows and loopback service")
        return self.passed
