"""Select and verify the files shipped in a Windows player archive."""

import hashlib
import stat
from pathlib import Path


COMPONENTS = ("D3D12", "MonoBleedingEdge", "PopulousRemake_Data", "PopulousRemake.exe",
              "UnityCrashHandler64.exe", "UnityPlayer.dll")
ASSEMBLY = Path("PopulousRemake_Data/Managed/Assembly-CSharp.dll")
PLAY_GUIDE = "How to play.txt"
TITLE_LAUNCHER = "Play Populous Remake.cmd"
START_HERE = "Start here.txt"
GAME_DIRECTORY = "Game"
START_COMMAND = r'''@echo off
setlocal DisableDelayedExpansion
if not exist "%~dp0Game\PopulousRemake.exe" goto extract
if not exist "%~dp0Game\UnityPlayer.dll" goto extract
if not exist "%~dp0Game\PopulousRemake_Data\Managed\Assembly-CSharp.dll" goto extract
if not exist "%~dp0Game\PopulousRemake_Data\resources.assets" goto extract
if not exist "%~dp0Game\PopulousRemake_Data\resources.assets.resS" goto extract
if not exist "%~dp0Game\MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll" goto extract
start "" /D "%~dp0Game" "%~dp0Game\PopulousRemake.exe" --menu
exit /b %errorlevel%

:extract
echo Populous Remake needs the whole folder.
echo Right-click the patch ZIP and choose Extract All into a separate folder.
echo Then double-click Play Populous Remake.cmd inside it.
echo.
echo Install the GOG game first, then Enhanced Edition in the same game folder.
echo See Start here.txt for the two download links.
pause
exit /b 1
'''.replace("\n", "\r\n").encode("ascii")


def release_extras():
    """A single entry point, a setup note and the offline controls."""
    docs = Path(__file__).resolve().parents[2] / "docs"

    def guide(name):
        return (docs / name).read_text(encoding="utf-8").replace("\n", "\r\n").encode("utf-8")

    return {
        TITLE_LAUNCHER: START_COMMAND,
        START_HERE: guide("start-here.txt"),
        f"{GAME_DIRECTORY}/{PLAY_GUIDE}": guide("coastal-play.txt"),
    }


def player_files(player):
    player = player.resolve(strict=True)
    files = {}

    def collect(path):
        info = path.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f"Linked files and folders cannot be packaged: {path.name}")
        if stat.S_ISDIR(info.st_mode):
            for child in sorted(path.iterdir()):
                collect(child)
        elif stat.S_ISREG(info.st_mode):
            files[path.relative_to(player).as_posix()] = path
        else:
            raise ValueError(f"Expected a regular player file: {path.name}")

    for name in COMPONENTS:
        collect(player / name)
    if ASSEMBLY.as_posix() not in files:
        raise ValueError(f"Missing {ASSEMBLY}")
    return files


def check_layout(files):
    """Review changes to Unity's runtime file list before they enter a release."""
    approved = set(Path(__file__).with_name("windows-files.txt").read_text(encoding="utf-8").splitlines())
    actual = set(files)
    if actual != approved:
        raise ValueError(f"Windows player layout changed. Missing {sorted(approved - actual)}, "
                         f"unexpected {sorted(actual - approved)}")


def verify_windows(packed, files, extras):
    """Check the exact download layout, launcher, guides and player bytes."""
    check_layout(files)
    content = {f"{GAME_DIRECTORY}/{name}": path for name, path in files.items()}
    names = packed.namelist()
    if len(set(names)) != len(names):
        raise ValueError("Player archive contains duplicate file names")
    if set(names) != set(extras) | set(content):
        raise ValueError("Unexpected or missing files in the Windows ZIP")
    for name in names:
        with packed.open(name) as data:
            if name in extras:
                if data.read() != extras[name]:
                    raise ValueError(f"Packaged instructions or launcher changed: {name}")
            else:
                with content[name].open("rb") as source:
                    if hashlib.file_digest(data, "sha256").digest() != hashlib.file_digest(source, "sha256").digest():
                        raise ValueError(f"Packaged file differs from the selected release: {name}")
    return len(files)
