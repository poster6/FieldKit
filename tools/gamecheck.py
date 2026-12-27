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
import time
import uuid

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


def require_idle():
    task = subprocess.run(["pwsh","-NoLogo","-NoProfile","-NonInteractive","-Command",
        "if(Get-Process -Name bf1,bf1_no_drm,BF1OFFLINE,FrostyModManager,FieldKit.Build,FieldKit -ErrorAction SilentlyContinue){exit 3};exit 0"],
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
    result = []
    for p in paths:
        p = regular(p, True)
        result.append((metadata(p), digest(p) if p.stat().st_size <= 16*2**20 else None) if p.is_file() else None)
    return result


@contextlib.contextmanager
def deny_writes(paths):
    # Allow readers and deletion of QA link entries. Refuse in-place writes to shared CAS.
    api = ctypes.WinDLL("kernel32", use_last_error=True)
    create = api.CreateFileW
    create.argtypes = (ctypes.c_wchar_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p,
                       ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p)
    create.restype = ctypes.c_void_p
    api.CloseHandle.argtypes = (ctypes.c_void_p,)
    handles = []
    try:
        for p in paths:
            h = create(str(p), 0x80000000, 1 | 4, None, 3, 0x80, None)
            if h == ctypes.c_void_p(-1).value:
                raise ctypes.WinError(ctypes.get_last_error())
            handles.append(h)
        yield
    finally:
        for h in handles:
            api.CloseHandle(h)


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


def run(game, frosty, formats, localization, mods, out):
    need(os.name=="nt", "Requires Windows NTFS")
    require_idle()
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
    try:
        with deny_writes(shared):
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
                else:
                    shutil.copyfile(src,dest)
            run.run("--formats",scratch,timeout=1800)
            details["formats_seconds"]=round(time.monotonic()-start,1)
            details["mixed"]=patch_bytes(scratch, ["MP18-QA-v4.fbmod","Effect-v5.fbmod"])
            print("PASS both mixed deployment CAS payload sets",flush=True)
            if mods:
                run.run("--project-tests",scratch,timeout=1800)
                names=["Project-%02d.fbmod"%(i+1) for i in range(len(mods))]
                details["project"]=patch_bytes(scratch,names,project=True)
                print("PASS selected project order and generated payloads",details["project"][0]["matched"],flush=True)
            if localization:
                run.run("--resource-tests",scratch,timeout=1800)
                details["localization"]=patch_bytes(scratch,reference=reference)
                need([m["mod_count"] for m in details["localization"]]==[1,3],"unexpected localization order")
                need(all(m["generated_bytes"]>1024**2 for m in details["localization"]), "missing language output")
                need(details["localization"][0]["payloads"]!=details["localization"][1]["payloads"],"localized outputs unexpectedly identical")
                details["text_reference_verified"]=True
                print("PASS both text targets and both generated language blocks match test5 references",flush=True)
    finally:
        try:
            require_idle()
            remove_private(scratch,out,token)
        finally:
            regular(side).unlink()
            need(live_stamps(game)==before, "Live installation markers or profiles changed during test")
            need(all(original[p]==metadata(p) for p in assets), "File size, timestamp, identity or link count changed")
            for path,_,h in sources:
                need(digest(path)==h,"Original mod changed")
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
