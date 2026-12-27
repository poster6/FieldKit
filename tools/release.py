"""FieldKit release gates, Windows x64, local only. GPT-6.3 Astra · 开个玩啸.

Run with Python 3.11+ and -B. No publishing or automatic updates.
"""
import argparse
import ast
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import zipfile

sys.dont_write_bytecode = True
import bundle
import gamecheck
from gamecheck import regular
from qa import ROOT, LocalRun, digest, need


AUTHOR_ZIPS = {
    "frosty": gamecheck.FROSTY,
    "bot079": "ff10cec8ab0e423df3506a74ede0ae7562bdd3edcc523a65ffcf8c8d969de366",
    "bot081": "a52b17f584e38057e54bfd2014deae9e998d670e069860036942581d6a6c046d",
    "bot082": "47a766dde97ee903e0ae6319ca6e4d4f51fa716d0e33021182038ba98adafff9",
}
MINIMUM = {"guide-tests":29, "bili-tests":62, "bot-tests":181,
           "check-tests":128, "flow-tests":244, "local-groups":11}


def git(*args):
    return subprocess.check_output(["git",*args],cwd=ROOT,timeout=40).decode("utf8").strip()


def clean():
    need(not git("status","--porcelain=v1","--untracked-files=all"),"Commit reviewed changes first. Untracked files are not included.")
    git("diff","--check","HEAD")
    revision=git("rev-parse","--verify","HEAD")
    need(re.fullmatch("[a-f0-9]{40,64}",revision),"Missing local revision")
    return revision


def check_development_package(path):
    """Read only data from the pinned sample. Do not import or execute the controller."""
    prefix="BF1BOT-AI-Patch-v0.8.2-win-x64-development/"
    with zipfile.ZipFile(path) as archive:
        names=archive.namelist()
        need(len(names)==len(set(names))==88 and all(n.startswith(prefix) for n in names),
             "Unexpected development package layout")
        data={n[len(prefix):]:archive.read(n) for n in names}
    import hashlib
    manifest=json.loads(data.pop("manifest.json").decode("utf-8-sig"))
    need(manifest["files"]=={k:hashlib.sha256(v).hexdigest() for k,v in data.items()} and
         manifest["development"] is True and manifest["version"]=="0.8.2" and data["VERSION"].strip()==b"0.8.2",
         "The development manifest or the package differs")
    parsed=ast.parse(data["gui/server.py"].decode("utf-8-sig"))
    args={call.args[0].value for call in ast.walk(parsed) if isinstance(call,ast.Call)
          and isinstance(call.func,ast.Attribute) and call.func.attr=="add_argument" and call.args
          and isinstance(call.args[0],ast.Constant)}
    need({"--app","--game-dir","--prepare-alpha-solo","--launch-game"}.issubset(args),
         "Controller arguments have changed")
    need(all(token in data["gui/server.py"] for token in [b"launch_profile",b"game_dir",b".gui_state.json"]),
         "Check controller session fields")
    print("PASS 0.8.2 archive, 87 manifest hashes and static controller options",flush=True)


def inputs(args):
    need(bool(args.bot079)==bool(args.bot081) and (not args.bot082 or args.bot081),
         "Use the 0.7.9 and 0.8.1 baselines together before adding 0.8.2")
    paths={}
    for key,h in AUTHOR_ZIPS.items():
        item=getattr(args,key)
        if item is not None:
            f=regular(item)
            need(f.is_file() and digest(f)==h,"Check the original author ZIP for "+key)
            paths[key]=f
    if "bot082" in paths:
        check_development_package(paths["bot082"])
    return paths


def location(path,game=None):
    dest=regular(path,True)
    need(dest.parent!=dest and not dest.is_relative_to(ROOT) and not ROOT.is_relative_to(dest),
         "Choose a separate, new local working folder outside the source tree")
    if game is not None:
        game=regular(game)
        need(not dest.is_relative_to(game) and not game.is_relative_to(dest),
             "Output must be outside the game")
    need(not dest.exists(),"Will not reuse or overwrite an output directory: "+dest.name)
    return dest


def build(where,frosty,qa):
    for name in ("bin","bin/qa","builder/bin","builder/bin/FieldKit.Build.exe","FieldKit.exe",
                 "bin/qa/FieldKit.exe",*["bin/qa/"+n for n in bundle.WEBVIEW]):
        f=regular(where/name, True)
        if f.is_file():
            need(f.stat().st_nlink==1,"Refusing to overwrite a linked build product")
    for lib,h in bundle.WEBVIEW.items():
        need(digest(regular(where/lib))==h,"Unexpected WebView2 library")
    need(digest(regular(frosty))==gamecheck.FROSTY,"Unexpected Frosty archive")
    cmd=["pwsh","-NoLogo","-NoProfile","-NonInteractive","-File",str(regular(where/"build.ps1")),"-Archive",str(frosty)]
    if qa:
        cmd.append("-TestBuild")
    subprocess.run(cmd,cwd=where,timeout=180,check=True)
    return regular(where/("bin/qa/FieldKit.exe" if qa else "FieldKit.exe"))


def must_reject(call, reason):
    try:
        call()
    except (RuntimeError,FileExistsError,zipfile.BadZipFile):
        return
    raise RuntimeError("Negative test did not reject "+reason)


def packaging_checks(folder,qa_exe):
    # Tiny disposable inputs only, no extraction of hostile names.
    must_reject(lambda: bundle.no_debug(qa_exe.read_bytes()),"QA executable")
    must_reject(lambda: location(folder),"directory reuse")
    bad=["../notes.txt","bin/qa/FK.cs","src\\evil.cs","mods/foo.fbmod","Foo.txt:bar",
         "CON.txt","/path/readme.md","Logs/paths.txt","release.zip","src/../ok.txt"]
    for path in bad:
        must_reject(lambda: bundle.allowed(path),path)
    z=folder/"negative.zip"
    with zipfile.ZipFile(z,"x") as archive:
        archive.writestr("FieldKit/README.md","tampered")
    fake={"README.md":"0"*64}
    must_reject(lambda: bundle.verify_zip(z,fake),"incorrect source digest")
    with zipfile.ZipFile(z,"a") as archive:
        archive.writestr("FieldKit/../outside.txt","unexpected")
    must_reject(lambda: bundle.verify_zip(z,fake),"unreviewed archive contents")
    probe=folder/"unpacked-negative"
    probe.mkdir()
    (probe/"README.md").write_bytes(b"sample")
    files={"README.md":digest(probe/"README.md")}
    bundle.verify_unpacked(probe,files)
    (probe/"FieldKit.exe.config").write_bytes(b"unexpected")
    must_reject(lambda: bundle.verify_unpacked(probe,files),"extra unpacked configuration")
    count=5+len(bad)
    print("PASS",count,"packaging rejection checks",flush=True)
    return count


def suite(scratch,paths):
    qa_exe=build(ROOT,paths["frosty"],True)
    sandbox=LocalRun(scratch)
    numbers=sandbox.suite(**paths,ui=True)
    for key,count in MINIMUM.items():
        if key=="bot-tests" and "bot081" not in paths:
            continue
        if key=="bot-tests" and "bot082" not in paths:
            count=72  # check allows the older public baseline alone. candidate requires all three.
        need(numbers.get(key,0)>=count,"Missing or reduced coverage in "+key)
    screens=["ui/first-use","diagnosis/dark","diagnosis/light"]
    for theme in ["modern","front"]:
        screens.extend("ui/"+theme+"-"+suffix for suffix in
                       ["home","route1","route2","mods","guide","discover","appearance","ai","play","patch",
                        "play82","patch82","small-play82","small-patch82",
                        "small-home","small-mods","small-play","small-patch","small-scaled","small-ai","small-discover"])
    for name in screens:
        screen=regular(scratch/(name+".png"))
        need(screen.stat().st_size>10000 and screen.read_bytes()[:8]==b"\x89PNG\r\n\x1a\n","Missing screenshot "+name)
    numbers["screens"]=len(screens)
    numbers["package-negative"]=packaging_checks(scratch,qa_exe)
    (scratch/"summary.json").write_text(json.dumps(numbers,indent=2),encoding="utf8")
    print("PASS",numbers,flush=True)
    return numbers


def release_record(label):
    note=regular(ROOT/"docs/iterations"/(label+".md")).read_text("utf8")
    markers=re.findall(r"<!-- fieldkit-gate: (.+?) -->",note)
    need(len(markers)==1,"Fill in the gate record in docs/iterations")
    data=json.loads(markers[0])
    need(data["reviewed"] is True and data["publication"]=="local-only" and type(data["deployment"]) is bool,
         "Review and local scope must be recorded")
    need(type(data["min_workload"]) is int and data["min_workload"]>=0 and
         (data["deployment"] or data["min_workload"]==0),"Check deployment requirements")
    need(re.fullmatch("[0-9a-f]{64}",data["previous"]), "Missing previous ZIP SHA-256")
    return data


def candidate(args):
    revision=clean()
    label,binary=bundle.version()
    gate=release_record(label)
    previous=regular(args.previous)
    need(digest(previous)==gate["previous"],"Rollback ZIP differs from the reviewed record")
    paths=inputs(args)
    need(args.idle_panel is None or args.idle_viewer is not None,"An idle panel requires the verified parent UI")
    viewer=None
    if args.idle_viewer is not None:
        need(args.game and gate["deployment"],"Idle viewer only applies to an isolated deployment candidate")
        viewer=gamecheck.IdleViewer(args.idle_viewer,previous,args.game,args.idle_panel,paths["bot081"])
    if gate["deployment"] or args.game or args.formats or args.localization or args.mod:
        need(args.game and args.formats and args.localization,"Game, format fixtures and text fixtures are required together")
        need(len({regular(p) for p in args.mod})>=gate["min_workload"],"Not enough distinct workload samples")
        gamecheck.require_idle(viewer)
    dest=location(args.out/("FieldKit-"+label),args.game)
    scratch=location(args.scratch,args.game)
    need(not dest.is_relative_to(scratch) and not scratch.is_relative_to(dest),"Keep QA separate from delivery")
    files=bundle.sources()
    tracked=set(git("ls-files","-z").rstrip("\x00").split("\x00"))
    need(set(files)<=tracked,"An allowlisted file is not tracked")
    print("Testing commit",revision,"version",label,flush=True)
    results=suite(scratch,paths)
    evidence=None
    if args.game:
        proof=gamecheck.run(args.game,paths["frosty"],args.formats,args.localization,args.mod,scratch/"game",viewer)
        evidence={k:proof[k] for k in ("resources","linked_cas","copied_bytes","workload_packages",
                                      "original_state_verified","total_seconds","checks")}
        evidence["generated_bytes"]={k:[x["generated_bytes"] for x in proof[k]] for k in ["mixed","project","localization"] if k in proof}
        if "project" in proof:
            evidence["matched_project_blobs"]=proof["project"][0]["matched"]
        if "localization" in proof:
            evidence["text_reference_verified"]=proof["text_reference_verified"]
        if viewer is not None:
            evidence["verified_idle_viewer"]=proof["verified_idle_viewer"]
            evidence["preexisting_panel_observed"]=proof["preexisting_panel_observed"]
    need(clean()==revision and files==bundle.sources(),"Source changed during checks")
    exe=build(ROOT,paths["frosty"],False)
    player=bundle.distribution(exe,(label,binary))
    staged=scratch/"verified"
    staged.mkdir()
    zipname="FieldKit-"+label+"-win-x64.zip"
    package=staged/zipname
    files["FieldKit.exe"]=player
    bundle.make_zip(package,files)
    rebuilding=scratch/"rebuild"
    bundle.verify_zip(package,files,rebuilding)
    repeat=bundle.distribution(build(rebuilding,paths["frosty"],False),(label,binary))
    need(repeat==player,"Rebuilt executable differs from the package")
    h=digest(package)
    receipt=dict(version=label,file_version=binary,commit=revision,publication="local-only",
                 created_utc=datetime.now(timezone.utc).isoformat(timespec="seconds"),previous_sha256=gate["previous"],
                 files=files,sha256=h,repeat_build_sha256=repeat,checks=results,deployment=evidence,
                 real_game_started=False,real_controller_started=False,external_network_tests=False)
    (staged/"build-record.json").write_text(json.dumps(receipt,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
    (staged/"SHA256SUMS.txt").write_bytes((h+"  "+zipname+"\n").encode("ascii"))
    bundle.verify(staged)
    need(clean()==revision and digest(previous)==gate["previous"],"Baseline changed while building")
    dest.mkdir(parents=True,exist_ok=False)
    for name in (zipname,"build-record.json","SHA256SUMS.txt"):
        with (staged/name).open("rb") as src,regular(dest/name,True).open("xb") as out:
            shutil.copyfileobj(src,out)
    bundle.verify_zip(dest/zipname,files,dest/"FieldKit")
    bundle.verify(dest)
    print("Local-only candidate:",dest/zipname)


def main():
    need(os.name=="nt" and sys.version_info>=(3,11),"Use Python 3.11+ on Windows")
    parser=argparse.ArgumentParser(description=__doc__)
    sub=parser.add_subparsers(dest="command",required=True)
    for op in ["check","candidate"]:
        item=sub.add_parser(op)
        item.add_argument("--out",type=Path,required=True)
        for name in AUTHOR_ZIPS:
            item.add_argument("--"+name,type=Path,required=name=="frosty" or op=="candidate")
        if op=="candidate":
            item.add_argument("--scratch",type=Path,required=True)
            item.add_argument("--previous",type=Path,required=True)
            item.add_argument("--idle-viewer",type=int,help="PID of the single idle, previously verified rollback UI")
            item.add_argument("--idle-panel",type=int,help="PID of its pre-existing, verified 0.8.1 --app panel")
            for arg in ["game","formats","localization"]:
                item.add_argument("--"+arg,type=Path)
            item.add_argument("--mod",action="append",type=Path,default=[])
    sub.add_parser("verify").add_argument("--folder",type=Path,required=True)
    args=parser.parse_args()
    if args.command=="check":
        suite(location(args.out),inputs(args))
    elif args.command=="candidate":
        candidate(args)
    else:
        bundle.verify(args.folder)


if __name__=="__main__":
    main()
