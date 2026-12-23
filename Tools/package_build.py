"""Create a verified Echo Mine LAN package without developer files."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from shutil import copyfile

project = Path(__file__).resolve().parents[1]
workspace = project.parent
build = workspace / "Echo Mine"
out = workspace / "Echo Mine联机版.zip"


def main():
    required = ("Echo Mine.exe", "TuanjiePlayer.dll", "TuanjieCrashHandler64.exe",
                "Echo Mine_Data/data.tj3d", "Echo Mine_Data/Managed/Assembly-CSharp.dll",
                "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll")
    for name in required:
        if not (build / name).is_file():
            raise FileNotFoundError(build / name)
    copyfile(project / "联机说明.md", build / "联机说明.md")
    staging = out.with_suffix(".zip.tmp")
    with ZipFile(staging, "w", ZIP_DEFLATED, compresslevel=6) as z:
        for name in (*required[:3], "联机说明.md", "Echo Mine_Data", "MonoBleedingEdge"):
            path = build / name
            for file in sorted(path.rglob("*")) if path.is_dir() else [path]:
                if file.is_file():
                    z.write(file, file.relative_to(workspace).as_posix())
    with ZipFile(staging) as z:
        if z.testzip() or any("Echo Mine/" + s not in z.namelist() for s in required):
            raise RuntimeError("Incomplete Echo Mine package")
    staging.replace(out)
    print("Verified", len(z.namelist()), "files,", out.stat().st_size, "bytes")


if __name__ == "__main__":
    main()
