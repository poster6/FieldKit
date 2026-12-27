"""Read BF1 data in a private NTFS deployment fixture. Never run a game or controller.

FieldKit · GPT-6.3 Astra · 开个玩啸. No game or mod payloads in source control.
"""
import argparse
import contextlib
import ctypes
import hashlib
import json
import os
from pathlib import Path
import shutil
import stat
import struct
import subprocess
import threading
import time
import uuid
import zipfile

from qa import LocalRun, digest, need

FORMATS = {
    "Effect-v5.fbmod": "83ab0a40f658d0b6511067099578fe87d17bb2904eb87252dc9d85280fd12f25",
    "MP18-QA-v4.fbmod": "6744ebf121ee6509c898ab41d28a8961d55fcf02b9c73176d650e26259cb24a3",
    "MP18-QA-v5.fbmod": "12a569938a4f9e5d8be02e3afe44b8aae001f65a7179d9ff4737d9ced4eec1b4",
}
TEXT = {
    "A.fbmod": "51455b714b11e2ebd8fb3069d0304a82bee6f1ced60f3765ecd09c17f7002209",
    "B.fbmod": "f57f4b6275097130b1e398867994d4f18a06200019306370a07f3af43fdfc429",
    "BadTarget.fbmod": "24325fc83444cc398c5f7f8900af5e6ba30c662b430695251fbc1a53be0df89b",
    "Invalid.fbmod": "82bbb9006ad547d2acf27d010124f6f310259508afd8c58405561ad89ca81d26",
    "Single.fbmod": "9e4183d9cc5ac6fc4e2fea88998338fbb51f17db573c2950444871fb544892bc",
}
# Frozen test5 reference for Single.fbmod (two original EBX and two language chunks).
# Files remain in the maintainer's private fixture directory only.
REFERENCE = {
    "fs_us_loc.base.bin":"7a573b5dff1e21caf7b69892cb0e659e86f6cf67d678ae306989dd8f2253cda1",
    "fs_zh_loc.base.bin":"dba26456f4218516818abe0faaa2514603168b753b3a7ea0c48b38cc71eb637d",
    "fs_us_loc.cas.bin":"36cc6977caefc169ad60ac7ed52d0f422bf8975c9b5536f83630bef559b1fcb5",
    "fs_zh_loc.cas.bin":"f45c826bffa586c5da2ea3af33c07093b588a5afcd6313ed40b881c8f021ecf7",
}
FROSTY = "c7cf94239bcfeb9203330debE7c68c8a02c07bb24df44dde8d69ace934c69b19".lower()
REPARSE = stat.FILE_ATTRIBUTE_REPARSE_POINT


def regular(path, may_be_absent=False):
    path = Path(os.path.abspath(path))
    need(path.drive and not str(path).startswith("\\\\"), "Local paths only")
    for p in [*reversed(path.parents), path]:
        try:
            mode = p.lstat()
        except FileNotFoundError:
            if may_be_absent:
                continue
            raise
        need(not mode.st_file_attributes & REPARSE, "Link in path refused")
    return path


def walk(path):
    for child in path.iterdir():
        s = child.lstat()
        need(not s.st_file_attributes & REPARSE, "Resource link refused")
        if child.is_dir():
            yield from walk(child)
        elif child.is_file():
            yield child


def remove_private(tree, parent, token):
    """Remove just this run's new staging directory. No following junctions or chmod."""
    base = regular(parent)
    expected = base / ("FieldKit-QA-Issue1-"+token)
    need(tree == expected and regular(tree).resolve() == expected, "Staging directory changed")
    marker = tree/"bf1.exe"
    need(regular(marker).read_bytes() == b"QA only - Not an executable", "Unknown staging directory")

    def discard(node):
        need(node.is_absolute() and node.is_relative_to(expected), "Cleanup path not in fixture")
        attrs = node.lstat().st_file_attributes
        if not attrs & stat.FILE_ATTRIBUTE_DIRECTORY:
            node.unlink()
        else:
            if not attrs & REPARSE:
                for child in node.iterdir():
                    discard(child)
            node.rmdir()
    discard(tree)


def metadata(path):
    stamp = path.stat()
    return stamp.st_size, stamp.st_mtime_ns, stamp.st_ino, stamp.st_nlink


class IdleViewer:
    """Optional local QA guard. Only the exact previously verified UI can remain idle.

    Never closes/suspends another program or creates a lock in the user's folders.
    Nothing from the process inventory or profile is written to the evidence file.
    """
    def __init__(self,pid,previous,game,panel=None,baseline=None):
        self.pid=pid
        self.game=regular(game)
        self.panel=panel
        self.activity=threading.Event()
        if panel is not None:
            need(panel>0 and panel!=pid and baseline is not None,"Missing 0.8.1 panel baseline")
            with zipfile.ZipFile(regular(baseline)) as z:
                self.reference={name.split("/",1)[1]:hashlib.sha256(z.read(name)).hexdigest()
                                for name in z.namelist() if not name.endswith("/")}
            need(len(self.reference)==88 and "gui/server.py" in self.reference and
                 "gui/runtime/python.exe" in self.reference,"Invalid panel baseline")
        self.exe=regular(previous.parent/"FieldKit/FieldKit.exe")
        with zipfile.ZipFile(previous) as z:
            self.sha=hashlib.sha256(z.read("FieldKit/FieldKit.exe")).hexdigest()
        need(pid>0 and digest(self.exe)==self.sha,"Viewer must be from the verified rollback package")
        self.backup=regular(Path(os.environ["LOCALAPPDATA"])/"FieldKit/Backups")
        self.writer=regular(self.backup/"writer.lock")
        self.installer=regular(self.backup/"install.lock",True)
        self.locked=[self.writer]+([self.installer] if self.installer.exists() else [])
        need(all(p.is_file() and p.stat().st_size==0 and p.stat().st_nlink==1 for p in self.locked),
             "Unexpected manager lock files")
        self.stamp=self.inventory()
        self.before=live_stamps(self.game)

    def inventory(self,active_root=None):
        query=r"""
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false)
$active=@(Get-Process -Name bf1,bf1_no_drm,BF1OFFLINE,FrostyModManager,FieldKit.Build,FieldKit -ErrorAction SilentlyContinue |
   Where-Object { !($env:FK_QA_ROOT -and $_.ProcessName -in @('FieldKit','FieldKit.Build') -and $_.Path -and
      $_.Path.StartsWith($env:FK_QA_ROOT,[System.StringComparison]::OrdinalIgnoreCase)) })
if($active.Count -ne 1 -or $active[0].ProcessName -ne 'FieldKit'){exit 3}
$p=$active[0]
if(!$p.Responding -or !$p.MainWindowHandle -or $p.MainWindowTitle -notlike 'FieldKit  *    /    战地 1 离线模组管理器'){exit 4}
$panel=$null
$other=Get-CimInstance -ClassName Win32_Process -Filter "Name LIKE 'python%.exe' OR Name LIKE 'bf1%.exe'"
foreach($proc in $other){
    if($env:FK_PANEL -and $proc.ProcessId -eq [int]$env:FK_PANEL){
        if($proc.ParentProcessId -ne $p.Id -or $proc.SessionId -ne $p.SessionId -or
           $proc.CreationDate -lt $p.StartTime -or !$proc.ExecutablePath -or !$proc.CommandLine){exit 6}
        $children=@(Get-CimInstance -ClassName Win32_Process -Filter "ParentProcessId=$($proc.ProcessId)")
        $console=$null
        if($children.Count -gt 1){exit 7}
        if($children.Count -eq 1){
            $con=$children[0]
            if($con.ExecutablePath -ne [System.IO.Path]::Combine([Environment]::SystemDirectory,'conhost.exe') -or
               $con.SessionId -ne $p.SessionId -or [math]::Abs(($con.CreationDate-$proc.CreationDate).TotalSeconds) -gt 3){exit 7}
            $console=$con.ProcessId
        }
        $panel=@{pid=$proc.ProcessId;started=$proc.CreationDate.ToUniversalTime().Ticks;path=$proc.ExecutablePath;args=$proc.CommandLine;console=$console}
    }elseif($proc.Name -like 'bf1*.exe' -or $proc.CommandLine -match 'gui[\\/]server\.py|BF1BOT-AI-Patch[\\/].*\.py'){exit 5}
}
@{pid=$p.Id;started=$p.StartTime.ToUniversalTime().Ticks;path=$p.Path;window=$p.MainWindowHandle.ToInt64();panel=$panel} | ConvertTo-Json -Compress
"""
        env=dict(os.environ,FK_QA_ROOT=str(active_root)+"\\" if active_root else "",FK_PANEL=str(self.panel or ""))
        result=subprocess.run(["pwsh","-NoLogo","-NoProfile","-NonInteractive","-Command",query],
                              timeout=30,capture_output=True,env=env)
        need(result.returncode==0,"Close active apps, dialogs, games, builders and controllers")
        row=json.loads(result.stdout)
        window=ctypes.c_void_p(row["window"])
        user=ctypes.WinDLL("user32",use_last_error=True)
        owner=ctypes.c_uint32()
        user.GetWindowThreadProcessId(window,ctypes.byref(owner))
        need(owner.value==row["pid"]==self.pid and regular(row["path"])==self.exe
             and digest(self.exe)==self.sha and user.IsWindowEnabled(window) and user.IsWindowVisible(window),
             "Cannot confirm the exact idle rollback UI")
        if self.panel is not None:
            panel=row["panel"]
            need(panel and panel["pid"]==self.panel,"Pre-existing AI panel is missing")
            engine=regular(panel["path"])
            package=engine.parents[2]
            script=package/"gui/server.py"
            args=f'"{engine}" -I -B -X utf8 "{script}" --game-dir "{self.game}" --app'
            need(package.parent==self.game and engine==package/"gui/runtime/python.exe"
                 and panel["args"]==args,"Only the original idle 0.8.1 panel for this game may remain")
            if active_root is None:
                need({p.relative_to(package).as_posix():digest(p) for p in walk(package)}==self.reference,
                     "Existing panel differs from the verified 0.8.1 package")
        need(not any(regular(self.backup).glob("import-pending*.json")),
             "An existing install operation needs attention")
        md=regular(self.game/"ModData",True)
        need(not md.exists() or not any(md.glob(".fk-old-*")),"An existing deployment needs attention")
        need(self.installer.exists()==(self.installer in self.locked),"Manager installation lock changed")
        return row,[metadata(regular(p)) for p in self.locked]

    def check(self,active_root=None):
        need(not self.activity.is_set() and self.inventory(active_root)==self.stamp and live_stamps(self.game)==self.before,
             "Previous UI, installation state or manager settings changed. Stop verification.")

    @contextlib.contextmanager
    def protect(self,out):
        self.check()
        with deny_writes(self.locked,exclusive=True):
            self.check()
            done=threading.Event()
            def watch():
                while not done.wait(3):
                    try:
                        self.check(out)
                    except Exception:
                        self.activity.set()
                        return
            watcher=threading.Thread(target=watch,daemon=True)
            watcher.start()
            try:
                yield
            finally:
                done.set()
                watcher.join()
                self.check()
        self.check()


def require_idle(viewer=None):
    if viewer is not None:
        viewer.check()
        return
    task = subprocess.run(["pwsh","-NoLogo","-NoProfile","-NonInteractive","-Command",
        "$ErrorActionPreference='Stop';if(Get-Process -Name bf1,bf1_no_drm,BF1OFFLINE,FrostyModManager,FieldKit.Build,FieldKit -ErrorAction SilentlyContinue){exit 3};"
        r"""if(Get-CimInstance -ClassName Win32_Process -Filter "Name LIKE 'python%.exe' OR Name LIKE 'bf1%.exe'" |
        Where-Object { $_.Name -like 'bf1*.exe' -or $_.CommandLine -match 'gui[\\/]server\.py|BF1BOT-AI-Patch[\\/].*\.py' }){exit 5};exit 0"""],
        timeout=30, capture_output=True)
    need(task.returncode==0, "Please close the game and managers before isolated deployment checks")


def live_stamps(game):
    """Hash only small deployment markers and configurations. Keep all values in RAM."""
    local = Path(os.environ["LOCALAPPDATA"])
    paths = [game/"bf1.exe", game/"Data/layout.toc", game/"Patch/layout.toc",
             game/"Patch/initfs_Win32", local/"Frosty/manager_config.json",
             local/"FieldKit/active-library.txt", local/"FieldKit/standalone.json",
             local/"BF1BOT-AI-Patch/gui/.gui_state.json"]
    index = regular(local/"FieldKit/active-library.txt", True)
    if index.is_file() and index.stat().st_size < 100:
        ident = index.read_text("utf-8-sig").strip()
        if len(ident)==32 and all(ch in "0123456789abcdef" for ch in ident):
            paths.append(local/"FieldKit/Libraries"/ident/"standalone.json")
    for sub in ["FieldKit", ".fieldkit-previous"]:
        for relative in [".fieldkit-v1.txt", "Patch/mods.json"]:
            paths.append(game/"ModData"/sub/relative)
    for base in (game,game/"BF1BOT_Alpha_Solo"):
        for name in ["config.txt","bf1stats_v2.bin","bf1stats.bin","bf1bot_names.txt","bf1bot_tweaks.ini",
                     "MapList.txt",".bf1bot-alpha-solo","bf1bot_patches.txt","bf1bot_spot.ini"]:
            paths.append(base/name)
    result = []
    for p in paths:
        p = regular(p, True)
        result.append((metadata(p), digest(p) if p.stat().st_size <= 16*2**20 else None) if p.is_file() else None)
    # Metadata only. Never open, copy, execute or hash a live third-party DLL.
    for base in (game,game/"BF1BOT_Alpha_Solo"):
        for name in ("bf1bot.dll","dinput8.dll"):
            p=regular(base/name,True)
            result.append(metadata(p) if p.is_file() else None)
    return result


@contextlib.contextmanager
def deny_writes(paths,exclusive=False):
    # Allow readers and deletion of QA link entries. Refuse in-place writes to shared CAS.
    api = ctypes.WinDLL("kernel32", use_last_error=True)
    create = api.CreateFileW
    create.argtypes = (ctypes.c_wchar_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p,
                       ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p)
    create.restype = ctypes.c_void_p
    api.CloseHandle.argtypes = (ctypes.c_void_p,)
    file_info=api.GetFileInformationByHandleEx
    file_info.argtypes=(ctypes.c_void_p,ctypes.c_int,ctypes.c_void_p,ctypes.c_uint32)
    identities={}
    handles = []
    try:
        for p in paths:
            h = create(str(p), 0x80000000, 0 if exclusive else 1 | 4, None, 3, 0x80, None)
            if h == ctypes.c_void_p(-1).value:
                raise ctypes.WinError(ctypes.get_last_error())
            handles.append(h)
            identity=ctypes.create_string_buffer(24)
            if not file_info(h,18,identity,24):  # FileIdInfo, volume and 128-bit NTFS file identity
                raise ctypes.WinError(ctypes.get_last_error())
            identities[p]=identity.raw
        yield identities
    finally:
        for h in handles:
            api.CloseHandle(h)


def wait_private_workers(out):
    """Wait for only this fixture's QA/builder children, even if their parent timed out."""
    code=r"""
$ErrorActionPreference='Stop'
foreach($p in @(Get-Process -Name FieldKit,FieldKit.Build -ErrorAction SilentlyContinue)){
    if($p.Path -and $p.Path.StartsWith($env:FK_PRIVATE_ROOT,[System.StringComparison]::OrdinalIgnoreCase)){
        $p.WaitForExit()
    }
}
exit 0
"""
    result=subprocess.run(["pwsh","-NoLogo","-NoProfile","-NonInteractive","-Command",code],
                          env=dict(os.environ,FK_PRIVATE_ROOT=str(regular(out))+"\\"),capture_output=True)
    need(result.returncode==0,"Unable to confirm private workers have exited")


def patch_bytes(game, expected=None, project=False, reference=None):
    target = game / "ModData/FieldKit/Patch"
    previous = game / "ModData/.fieldkit-previous/Patch"
    marks = []
    for folder in ([target] if project else [target,previous]):
        regular(folder)
        selected = [entry["file_name"] for entry in json.loads((folder/"mods.json").read_text("utf-8-sig"))]
        files = [f for f in walk(folder) if f.suffix.lower()==".cas" and f.stat().st_nlink==1]
        size = sum(f.stat().st_size for f in files)
        need(files and 0<size<128*2**20, "Unexpected generated CAS size")
        blocks = [f.read_bytes() for f in files]
        if reference is not None and folder==target:
            need(selected==["Single.fbmod"] and size==sum(map(len,reference)) and
                 all(any(ref in stream for stream in blocks) for ref in reference),
                 "Language data differs from the known two-language reference")
        matched=[]
        if expected:
            order=expected if folder==target else list(reversed(expected))
            need(selected==order, "Unexpected active package order")
            for name in expected:
                data = (game/"Mods"/name).read_bytes()
                offset, count = struct.unpack_from("<qi", data, 12)
                found=0
                for i in range(count):
                    begin, length = struct.unpack_from("<qq", data, offset+16*i)
                    begin += offset+count*16
                    if length>0 and any(data[begin:begin+length] in stream for stream in blocks):
                        found+=1
                # Workload packages can contain screenshots, unused or overridden
                # entries. Verify a real payload from each, not every raw slot.
                need(found>0 and (project or found==count),"Expected mod payload missing in generated CAS: "+name)
                matched.append(found)
        marks.append(dict(mod_count=len(selected), new_cas=len(files), generated_bytes=size,
                          matched=matched,payloads=sorted(hashlib.sha256(d).hexdigest() for d in blocks)))
    return marks


def run(game, frosty, formats, localization, mods, out,viewer=None):
    if viewer is not None:
        need(viewer.game==regular(game),"Viewer guard must cover the selected game")
    with viewer.protect(regular(out,True)) if viewer is not None else contextlib.nullcontext():
        return _isolated(game,frosty,formats,localization,mods,out,viewer)


def _isolated(game, frosty, formats, localization, mods, out,viewer):
    need(os.name=="nt", "Requires Windows NTFS")
    require_idle(viewer)
    start = time.monotonic()
    game, frosty, formats = map(regular, [game,frosty,formats])
    out = regular(out, True)
    need(os.path.normcase(game.drive)==os.path.normcase(out.drive) and not out.is_relative_to(game)
         and not game.is_relative_to(out), "Select a separate test directory on the same NTFS volume")
    need(len(str(out))<118, "Use a shorter test path")
    need(digest(frosty)==FROSTY, "Frosty distribution does not match the pinned archive")
    sources = [(regular(formats/name),name,h) for name,h in FORMATS.items()]
    if localization:
        sources += [(regular(Path(localization)/name),name,h) for name,h in TEXT.items()]
        reference=[]
        for name,h in REFERENCE.items():
            sample=regular(Path(localization)/name)
            need(sample.stat().st_size<8*2**20 and digest(sample)==h,"Check the private test5 text references")
            reference.append(sample.read_bytes())
    for i,m in enumerate(mods):
        m=regular(m)
        need(m.suffix.lower()==".fbmod" and 0<m.stat().st_size<32*2**20, "Use small trusted local workload samples")
        sources.append((m,"Project-%02d.fbmod"%(i+1),digest(m)))
    need(len({h for _,name,h in sources if name.startswith("Project-")})==len(mods), "Use distinct project samples")
    for path,_,h in sources:
        need(digest(path)==h, "Unexpected test sample: "+path.name)
    before = live_stamps(game)
    for essential in ["bf1.exe","Data/layout.toc","Patch/layout.toc","Patch/initfs_Win32"]:
        need(regular(game/essential).is_file(), "Expected a complete BF1 installation")
    assets = [f for title in ["Data","Patch","Update"] if (game/title).exists()
              for f in walk(regular(game/title))]
    shared = [f for f in assets if f.suffix.lower()==".cas"]
    need(shared and all(not f.stat().st_file_attributes & stat.FILE_ATTRIBUTE_READONLY for f in shared),
         "Cannot safely clean link entries. Original attributes must be preserved.")
    original = {f:metadata(f) for f in assets}
    copied = sum(record[0] for f,record in original.items() if f.suffix.lower()!=".cas")
    need(shutil.disk_usage(game).free > 12*2**30+copied*5, "Insufficient staging space")
    run = LocalRun(out)
    token = uuid.uuid4().hex[:10]
    scratch = out/("FieldKit-QA-Issue1-"+token)
    scratch.mkdir()
    (scratch/"bf1.exe").write_bytes(b"QA only - Not an executable")
    side = run.exe.parent/"FrostyModManager.zip"
    shutil.copyfile(frosty,side)
    details = dict(resources=len(assets),linked_cas=len(shared),copied_bytes=copied,workload_packages=len(mods))
    print("Isolated deployment with",len(assets),"assets,",len(shared),"write-protected CAS references",flush=True)
    with deny_writes(shared) as locked:
        try:
            (scratch/"Mods").mkdir()
            for path,name,h in sources:
                f=scratch/"Mods"/name
                shutil.copyfile(path,f)
                need(digest(f)==h,"Sample changed during copy")
            for src in assets:
                dest=scratch/src.relative_to(game)
                dest.parent.mkdir(parents=True,exist_ok=True)
                if src.suffix.lower()==".cas":
                    os.link(src,dest)
                    with deny_writes([regular(dest)]) as linked:
                        need(linked[dest]==locked[src] and os.path.samefile(src,dest) and
                             original[src][:3]==metadata(dest)[:3],"Shared object identity changed")
                else:
                    shutil.copyfile(src,dest)
            require_idle(viewer)
            run.run("--formats",scratch,timeout=1800)
            details["formats_seconds"]=round(time.monotonic()-start,1)
            details["mixed"]=patch_bytes(scratch, ["MP18-QA-v4.fbmod","Effect-v5.fbmod"])
            print("PASS both mixed deployment CAS payload sets",flush=True)
            if mods:
                require_idle(viewer)
                run.run("--project-tests",scratch,timeout=1800)
                names=["Project-%02d.fbmod"%(i+1) for i in range(len(mods))]
                details["project"]=patch_bytes(scratch,names,project=True)
                print("PASS selected project order and generated payloads",details["project"][0]["matched"],flush=True)
            if localization:
                require_idle(viewer)
                run.run("--resource-tests",scratch,timeout=1800)
                details["localization"]=patch_bytes(scratch,reference=reference)
                need([m["mod_count"] for m in details["localization"]]==[1,3],"unexpected localization order")
                need(all(m["generated_bytes"]>1024**2 for m in details["localization"]), "missing language output")
                need(details["localization"][0]["payloads"]!=details["localization"][1]["payloads"],"localized outputs unexpectedly identical")
                details["text_reference_verified"]=True
                print("PASS both text targets and both generated language blocks match test5 references",flush=True)
        finally:
            try:
                wait_private_workers(out)
                remove_private(scratch,out,token)
            finally:
                regular(side).unlink()
                need(live_stamps(game)==before, "Live installation markers or profiles changed during test")
                need(all(original[p]==metadata(p) for p in assets), "File size, timestamp, identity or link count changed")
                for path,_,h in sources:
                    need(digest(path)==h,"Original mod changed")
    require_idle(viewer)
    if viewer is not None:
        details["verified_idle_viewer"]=True
        details["preexisting_panel_observed"]=viewer.panel is not None
    details["original_state_verified"]=True
    details["total_seconds"]=round(time.monotonic()-start,1)
    log="\n".join((out/(key+".log")).read_text(encoding="utf8") for key in ["formats",*run.passed])
    details["checks"]=[line for line in log.splitlines() if line.startswith("PASS ")]
    need(len(details["checks"])>=14,"Incomplete format checks")
    if mods:
        need(any("WPF one-click" in line for line in details["checks"]),"UI deployment coverage missing")
    if localization:
        for label in ["LOC_MISSING","LOC_DATA","restored single localized"]:
            need(any(label in line for line in details["checks"]),"Missing localization check")
    (out/"deployment-evidence.json").write_text(json.dumps(details,indent=2),encoding="utf8")
    print("PASS no live changes detected; private game tree removed and link counts restored",flush=True)
    return details


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    for arg in ["game","frosty","formats","out"]:
        parser.add_argument("--"+arg,required=True,type=Path)
    parser.add_argument("--localization",type=Path)
    parser.add_argument("--mod",action="append",dest="mods",default=[],type=Path)
    run(**vars(parser.parse_args()))
