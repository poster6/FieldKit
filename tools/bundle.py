"""Local-only candidate verification. FieldKit · GPT-6.3 Astra · 开个玩啸."""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import stat
import subprocess
import zipfile

from qa import ROOT, digest, need
from gamecheck import regular, walk

WEBVIEW = {
    "Microsoft.Web.WebView2.Core.dll":"e0d7ce1a7cd11f5ba3ca15986eef8fee405b40b72aa69d0fa98030baa910b9e7",
    "Microsoft.Web.WebView2.Wpf.dll":"da9582c0b67b8b787ac66717c7d795bd36553f42bc0b76ce3e8d339a519a69f5",
    "WebView2Loader.dll":"aab9cedc175f7c4173a864e4d8b5708ccde7a2bd5fd07ea7365e85944e6aaff3",
}
CREDITS=("GPT-6.3 Astra","开个玩啸")
NOTES=("README.md","AUTHORS.txt","使用说明.txt","01 第一次启动请先看.txt","02 故障排查与版本核对.txt")
MANDATORY={"src/Release.cs","src/Main.xaml","builder/LICENSE.txt","builder/FrostyModExecutor.cs",
           "third-party/WebView2/LICENSE.txt","third-party/WebView2/NOTICE.txt",
           "build.ps1","builder/build.ps1","src/build.ps1","AGENTS.md",
           "docs/更新工作流.md","docs/开发复盘.md","docs/更新记录模板.md","tools/package-files.txt",
           "tools/bundle.py","tools/release.py","tools/qa.py","tools/gamecheck.py",*WEBVIEW,*NOTES}
SOURCE_SUFFIX={".cs",".xaml",".md",".txt",".ps1",".py",".ico",".png"}
DISALLOWED={"bin","obj","qa-tools","logs","backups","mods","moddata","biliweb",".git","__pycache__"}
DEBUG=["--formats","--flow-tests","--project-tests","--resource-tests","--deployment","--bili-tests","--stop-fixture",
       "--bot-tests","--check-tests","--guide-tests","--cli-analysis","--test-fetch","--screen",
       "--check-published","--bot-fetch","--cli-status","--cli-catalog","--web","--probe","--test"]
LIMIT=40*1024*1024


def version(root=ROOT):
    data=(root/"src/Release.cs").read_text("utf-8-sig")
    label=re.findall(r'\bconst string Name="([0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.]+)?)"',data)
    binary=re.findall(r'AssemblyFileVersion\("(\d+\.\d+\.\d+\.\d+)"\)',data)
    need(len(label)==len(binary)==1,"Central version marker missing")
    need(label[0].split("-")[0]==binary[0].rsplit(".",1)[0],"Mismatched file version")
    if "-test" in label[0]:
        need(label[0].endswith("-test"+binary[0].rsplit(".",1)[1]),"Mismatched test number")
    return label[0],binary[0]


def allowed(name):
    parts=PurePosixPath(name).parts
    need(parts and not name.startswith("/") and name=="/".join(parts) and
         all(p.lower() not in DISALLOWED and p not in {".",".."} and p.rstrip(" .")==p
             and not re.fullmatch(r"(?i)(?:con|prn|aux|nul|com\d|lpt\d)(?:\..*)?",p)
             and not re.search(r'[\\:*?"<>|\x00-\x1f]',p) for p in parts), "Invalid package path: "+name)
    need(name in WEBVIEW or name in {".gitattributes",".gitignore"} or
         PurePosixPath(name).suffix in SOURCE_SUFFIX,"Unexpected package file: "+name)


def reviewed_names(root=ROOT):
    names=regular(root/"tools/package-files.txt").read_text("utf8").splitlines()
    need(len(names)==len(set(x.casefold() for x in names)) and sorted(names)==names,"Duplicate or unsorted allowlist")
    for name in names:
        allowed(name)
    for sub in ["src","builder"]:
        for code in regular(root/sub).glob("*.cs"):
            need(code.relative_to(root).as_posix() in names,"Build input not reviewed: "+code.name)
            regular(code)
    return names


def sources(root=ROOT):
    names=reviewed_names(root)
    for name in names:
        f=regular(root/name)
        need(f.is_file() and f.stat().st_size<=LIMIT,"Missing or oversize file: "+name)
        if name in WEBVIEW:
            need(digest(f)==WEBVIEW[name],"Unrecognized WebView2 dependency")
        elif f.suffix not in (".png",".ico"):
            s=f.read_text("utf-8-sig")
            need(not re.search(r'(?im)[a-z]:[\\/](?:Users|CodexProjects)[\\/]|sk-[A-Za-z0-9_-]{24,}|BEGIN (?:RSA |OPENSSH )?PRIVATE KEY',s),
                 "Potentially private data in "+name)
    label,_=version(root)
    record="docs/iterations/"+label+".md"
    need(MANDATORY.union({record}).issubset(names),"Missing release documents, source or notices")
    for f in [*NOTES,record]:
        data=(root/f).read_text("utf-8-sig")
        need(label in data and all(creator in data for creator in CREDITS) and data.index(CREDITS[0])<data.index(CREDITS[1]),
             "Check credits and version in "+f)
    need(record in (root/"AGENTS.md").read_text("utf-8-sig"),"Iteration record not linked")
    need(label in (root/"src/Main.xaml").read_text("utf-8-sig"),"Stale title")
    return {name:digest(root/name) for name in names}


def distribution(exe, expected):
    """Only called on a freshly built local program, never on a supplied ZIP."""
    env={**os.environ,"FIELDKIT_VERSION_PATH":str(regular(exe))}
    p=subprocess.run(["pwsh","-NoLogo","-NoProfile","-NonInteractive","-Command",
        "$v=[Diagnostics.FileVersionInfo]::GetVersionInfo($env:FIELDKIT_VERSION_PATH);$v.ProductVersion;$v.FileVersion"],
        env=env,check=True,capture_output=True,timeout=45)
    lines=p.stdout.decode("utf-8-sig").strip().splitlines()
    need(tuple(lines[-2:])==expected,"Assembly and release versions differ")
    no_debug(exe.read_bytes())
    for args in [["--bili-tests"],["--formats","absent"],["--flow-tests","absent","absent"]]:
        p=subprocess.run([str(exe),*args],cwd=exe.parent,capture_output=True,timeout=20)
        need(p.returncode==2,"Test command enabled in player build")
    return digest(exe)


def no_debug(binary):
    need(binary[:2]==b"MZ" and all(flag.encode("utf-16le") not in binary for flag in DEBUG),
         "Expected a distribution executable without test switches")


def make_zip(target, files):
    with zipfile.ZipFile(target,"x",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        for name in sorted(files):
            path=regular(ROOT/name)
            need(digest(path)==files[name],"File changed while packaging: "+name)
            entry=zipfile.ZipInfo("FieldKit/"+name,(2020,1,1,0,0,0))
            entry.create_system=0
            entry.external_attr=32
            z.writestr(entry,path.read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)


def verify_zip(target,files,extract=None):
    """No extractall, no traversal or execution, and no trusting ZIP names."""
    need(len(files)==len(set(x.casefold() for x in files)), "Duplicate paths")
    for name in files:
        if name!="FieldKit.exe":
            allowed(name)
    if extract is not None:
        regular(extract,True).mkdir(parents=True,exist_ok=False)
    with zipfile.ZipFile(regular(target),"r") as z:
        wanted=["FieldKit/"+name for name in sorted(files)]
        need(z.namelist()==wanted,"Missing, unexpected or duplicate entries")
        need(sum(f.file_size for f in z.infolist())<LIMIT,"Bundle exceeds size policy")
        for f in z.infolist():
            name=f.filename[len("FieldKit/"):]
            need(not f.is_dir() and not stat.S_ISLNK(f.external_attr>>16) and not f.flag_bits&1,
                 "Link or encrypted entry refused")
            raw=z.read(f)
            need(hashlib.sha256(raw).hexdigest()==files[name],"Hash mismatch: "+name)
            if name=="FieldKit.exe":
                no_debug(raw)
            if extract is not None:
                path=regular(extract/name,True)
                need(path.is_relative_to(extract),"Destination outside staging area")
                path.parent.mkdir(parents=True,exist_ok=True)
                with path.open("xb") as out:
                    out.write(raw)
                need(digest(path)==files[name],"Extracted file mismatch")


def verify_unpacked(root,files):
    root=regular(root)
    actual={f.relative_to(root).as_posix() for f in walk(root)}
    need(actual==set(files),"Extra or missing files in unpacked copy")
    for name,h in files.items():
        need(digest(regular(root/name))==h,"Unpacked copy changed: "+name)


def verify(folder):
    """Validate the local receipt and match the files against this reviewed source tree."""
    folder=regular(folder)
    record=json.loads(regular(folder/"build-record.json").read_text("utf8"))
    label,_=version()
    need(record["version"]==label and record["publication"]=="local-only","Unexpected version or distribution scope")
    zipname="FieldKit-"+label+"-win-x64.zip"
    target=regular(folder/zipname)
    need(digest(target)==record["sha256"],"ZIP digest mismatch")
    need(regular(folder/"SHA256SUMS.txt").read_text("utf8").strip()==record["sha256"]+"  "+zipname,"Checksum file mismatch")
    expected=sources()
    need(expected=={k:v for k,v in record["files"].items() if k!="FieldKit.exe"},"Receipt does not match reviewed source and dependencies")
    need(record["files"]["FieldKit.exe"]==record["repeat_build_sha256"],"Player binary could not be reproduced")
    local=ROOT/"FieldKit.exe"
    if local.exists():
        need(digest(regular(local))==record["files"]["FieldKit.exe"],"Local distribution executable changed")
    verify_zip(target,record["files"])
    if regular(folder/"FieldKit",True).exists():
        verify_unpacked(folder/"FieldKit",record["files"])
    print("PASS",len(record["files"]),"entries and SHA-256",record["sha256"],flush=True)
    return record
