"""Build or verify the Windows download. Requires Python 3.11+ and UnityPy."""

import argparse
from collections import Counter
import hashlib
import os
from pathlib import Path, PureWindowsPath
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory, gettempdir
from time import gmtime
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

from reference.windows_player import (ASSEMBLY, GAME_DIRECTORY, check_layout, player_files,
                                      release_extras, verify_windows)


ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "game/Assets/Populous/Resources"
RESOURCE_LIST = ROOT / "tools/reference/resources.sha256"
ASSET_FILES = {
    "globalgamemanagers", "globalgamemanagers.assets", "level0", "resources.assets",
    "sharedassets0.assets", "unity default resources", "unity_builtin_extra",
}
# Standard UI elements included by Unity 6000.3.30f1.
UI_TEXTURES = {
    "UIMask", "White1px", "Font Texture", "UIFoldoutClosed", "UIFoldoutOpened",
    "UICheckMark", "UIElement8px",
}
# This stock Mono assembly contains five SystemSounds alerts. An engine update
# must be checked against the editor before changing this single-file exception.
SYSTEM_DLL = "Game/PopulousRemake_Data/Managed/System.dll"
SYSTEM_SHA256 = "7055157121382c62e458e4e3cce81642af9c17ff7a55d0f5779dc2f54f8d4643"


def cache_directory(folder):
    """Let Python remove Unity package cache paths longer than Windows MAX_PATH."""
    path = str(folder)
    if os.name != "nt" or path.startswith("\\\\?\\"):
        return path
    if path.startswith("\\\\"):
        return "\\\\?\\UNC\\" + path[2:]
    return "\\\\?\\" + path


def build_player(editor, player):
    """Build from a temporary Unity project without recording a developer's local path."""
    editor = editor.resolve(strict=True)
    player = player.resolve()
    project = ROOT / "game"
    if player.is_relative_to(project) or player.exists() and any(player.iterdir()):
        raise ValueError("Use an empty build directory outside the Unity project.")
    check_resources()
    player.mkdir(parents=True, exist_ok=True)
    log = player / "unity.log"
    # Keep Unity's package cache out of potentially deep output directories.
    temp = Path(gettempdir()).resolve()
    with TemporaryDirectory(prefix="pop-", dir=cache_directory(temp)) as staging:
        # Give Unity a normal path. Only the temporary directory manager needs
        # the extended Windows path syntax when removing the generated cache.
        source = temp / Path(staging).name
        if not source.samefile(staging):
            raise RuntimeError("Unexpected temporary build path")
        for folder in ("Assets", "Packages", "ProjectSettings"):
            shutil.copytree(project / folder, source / folder, ignore=shutil.ignore_patterns("*~"))
        # Roslyn includes the PDB path in the DLL even when the symbols stay local.
        # Apply the mapping only to this build, leaving local editor debugging intact.
        # Unity removes quotes in csc.rsp. Pass a compiler response file
        # through unchanged so paths containing spaces still form one option.
        with (source / "Assets/csc.rsp").open("a", encoding="utf-8") as response:
            print(file=response)
            print("@remake-build.rsp", file=response)
        mapped = str(source).replace(",", ",,").replace("=", "==")
        (source / "remake-build.rsp").write_text(f'-pathmap:"{mapped}=."\n', encoding="utf-8")
        print(f"Building Windows x64. Unity log: {log}", flush=True)
        result = subprocess.run([editor, "-batchmode", "-quit", "-projectPath", source,
                                 "-buildTarget", "StandaloneWindows64", "-buildWindows64Player",
                                 player / "PopulousRemake.exe", "-logFile", log])
        if result.returncode or not (player / ASSEMBLY).is_file():
            raise RuntimeError(f"Unity build failed. Check {log}")
    check_build_paths((player / ASSEMBLY).read_bytes())


def check_build_paths(data):
    """Reject absolute CodeView paths in the project's managed assembly."""
    for match in re.finditer(rb"RSDS.{20}([^\0]+)\0", data, re.DOTALL):
        path = PureWindowsPath(match[1].decode("utf-8", "replace"))
        if path.drive or path.root:
            raise ValueError("The game assembly contains a local debug path. Rebuild with --editor.")


def check_user_paths(name, data):
    """Check all packaged files, including escaped JSON and Windows wide strings."""
    lower = data.lower()
    for marker in (":\\users\\", ":/users/", ":\\\\users\\\\"):
        if marker.encode("ascii") in lower or marker.encode("utf-16le") in lower:
            # Do not repeat a private path in a potentially shared build log.
            raise ValueError(f"Windows user profile path in {name}")


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def check_media(name, data):
    """Catch renamed files and common audio streams embedded in other files."""
    if name == SYSTEM_DLL and hashlib.sha256(data).hexdigest() == SYSTEM_SHA256:
        return
    if data.startswith((b"ID3", b"OggS", b"fLaC", b"RIFF", b"FSB4", b"FSB5", b"MThd", b"FORM")):
        raise ValueError(f"Possible media file: {name}")
    # UnityPlayer.dll has literal RIFF/WAVE and OggS format identifiers.
    # A WAVE needs a nonempty payload. An Ogg stream starts with a BOS page.
    start = data.find(b"RIFF")
    while start >= 0:
        if (data[start + 8:start + 12] in {b"WAVE", b"sfbk", b"AVI "}
                and int.from_bytes(data[start + 4:start + 8], "little") > 4):
            raise ValueError(f"RIFF media in {name}")
        start = data.find(b"RIFF", start + 4)
    for marker in (b"OggS\x00\x02", b"fLaC\x00\x00\x00\x22", b"FSB5\x01\x00\x00\x00",
                   b"MThd\x00\x00\x00\x06"):
        if marker in data:
            raise ValueError(f"Possible embedded audio in {name}")


def check_resources():
    """Only ship reviewed art, including when a new resource reuses an old name."""
    records = RESOURCE_LIST.read_text(encoding="utf-8").splitlines()
    expected = {}
    for line in records:
        digest, name = line.split("  ", 1)
        path = RESOURCES / name
        if (not re.fullmatch("[a-f0-9]{64}", digest) or path.resolve() != path
                or not path.is_relative_to(RESOURCES) or path.suffix not in {".bytes", ".png"}):
            raise ValueError(f"Invalid resource record: {name}")
        expected[path] = digest
    assets = ROOT / "game/Assets"
    actual = {}
    for path in assets.rglob("*"):
        if not path.is_file():
            continue
        name = path.relative_to(ROOT).as_posix()
        ext = path.suffix.lower()
        if ext in {".wav", ".ogg", ".mp3", ".flac", ".sdt", ".sf2", ".aiff", ".aif", ".dat", ".hdr", ".mp4",
                   ".mkv", ".avi", ".webm", ".mov", ".m4a", ".zip", ".7z", ".poprec"} or any(
                       part.lower() == "streamingassets" for part in path.parts):
            raise ValueError(f"Unexpected game data or media: {name}")
        if ext in {".bytes", ".png"}:
            actual[path] = sha256(path)
    changed = sorted(p.relative_to(ROOT).as_posix() for p in actual.keys() | expected.keys()
                     if actual.get(p) != expected.get(p))
    if not expected or len(expected) != len(records) or changed:
        raise ValueError(f"Review the project resources and their hashes: {changed}")
    return expected


def inspect_assets(packed):
    """Inspect serialized Unity objects without exporting game data."""
    try:
        import UnityPy
    except ImportError as error:
        raise RuntimeError("Install tools/release-requirements.txt to audit Unity assets.") from error

    reviewed = check_resources()
    expected = Counter((p.stem, digest) for p, digest in reviewed.items() if p.suffix == ".bytes")
    textures = Counter(p.stem for p in reviewed if p.suffix == ".png")
    textures.update(UI_TEXTURES)
    embedded = Counter()
    seen_textures = Counter()
    containers = set()
    for entry in packed.infolist():
        name = entry.filename
        data = packed.read(entry)
        check_media(name, data)
        check_user_paths(name, data)
        if name == f"{GAME_DIRECTORY}/{ASSEMBLY.as_posix()}":
            check_build_paths(data)
        short = Path(name).name
        if short not in ASSET_FILES:
            continue
        assets = UnityPy.load(data)
        if not assets.objects:
            raise ValueError(f"Could not inspect {name}")
        containers.add(short)
        for obj in assets.objects:
            kind = obj.type.name
            if kind in {"AudioClip", "VideoClip", "MovieTexture"}:
                raise ValueError(f"{kind} packed in {name}")
            if kind == "TextAsset":
                item = obj.read()
                binary = item.m_Script.encode("utf-8", "surrogateescape")
                embedded[item.m_Name, hashlib.sha256(binary).hexdigest()] += 1
            if kind == "Texture2D" and short == "resources.assets":
                seen_textures[obj.peek_name()] += 1
    if containers != ASSET_FILES or not expected or embedded != expected:
        raise ValueError("Unity containers or binary resources differ from the project.")
    if seen_textures != textures:
        raise ValueError(f"Unexpected texture inventory. Added {seen_textures - textures}, "
                         f"missing {textures - seen_textures}")
    print(f"Checked {len(containers)} Unity containers and {embedded.total()} binary resources. "
          "No Unity audio or video clips.")


def check_installs(installs, candidates):
    """Compare complete files by content, including differently named copies."""
    if not installs:
        return
    matches = {}
    count = 0
    for folder in installs:
        folder = folder.resolve(strict=True)
        if not (folder / "levels/levl2001.dat").is_file():
            raise ValueError(f"Expected a game installation in {folder}")
        for file in folder.rglob("*"):
            if file.is_file() and file.stat().st_size:
                matches[sha256(file)] = file.name
                count += 1
    for name, digest in candidates:
        if digest in matches:
            raise ValueError(f"{name} matches installed file {matches[digest]}")
    print(f"No whole-file matches against {count} nonempty installed files.")


def verify(archive, player, installs=()):
    with ZipFile(archive) as packed:
        extras = release_extras()
        count = verify_windows(packed, player_files(player), extras)
        inspect_assets(packed)
        check_installs(installs, ((entry.filename, hashlib.sha256(packed.read(entry)).hexdigest())
                                  for entry in packed.infolist()))
        print(f"Verified {count} player files and {len(extras)} launchers and guides.")
    digest = sha256(archive)
    checksum = archive.with_suffix(".zip.sha256")
    if checksum.exists() and checksum.read_text(encoding="utf-8").strip() != f"{digest}  {archive.name}":
        raise ValueError(f"Incorrect checksum in {checksum.name}")
    return digest


def package(player, archive, installs=()):
    player = player.resolve(strict=True)
    archive = archive.resolve()
    if archive.suffix.lower() != ".zip" or archive.is_relative_to(player):
        raise ValueError("Choose a .zip destination outside the player folder.")
    files = player_files(player)
    check_layout(files)
    archive.parent.mkdir(parents=True, exist_ok=True)
    # Use a common timestamp so rebuilding the ZIP from the same player and
    # instructions does not depend on the packaging machine's local clock.
    timestamp = gmtime(int(os.environ.get("SOURCE_DATE_EPOCH", (player / ASSEMBLY).stat().st_mtime)))[:6]
    with TemporaryDirectory(dir=archive.parent) as staging:
        pending = Path(staging) / archive.name
        with ZipFile(pending, "w", ZIP_DEFLATED) as out:
            for name, data in release_extras().items():
                out.writestr(ZipInfo(name, timestamp), data, ZIP_DEFLATED)
            for name, path in sorted(files.items()):
                out.writestr(ZipInfo(f"{GAME_DIRECTORY}/{name}", timestamp), path.read_bytes(), ZIP_DEFLATED)
        digest = verify(pending, player, installs)
        checksum = pending.with_suffix(".zip.sha256")
        checksum.write_text(f"{digest}  {archive.name}\n", encoding="utf-8", newline="\n")
        os.replace(pending, archive)
        os.replace(checksum, archive.with_suffix(".zip.sha256"))
    print(f"{digest}  {archive.name}")
    return digest


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path, help="Directory containing PopulousRemake.exe")
    parser.add_argument("archive", type=Path, help="Windows ZIP outside the player directory")
    parser.add_argument("--installed", action="append", type=Path, default=[],
                        help="Compare every ZIP entry against a local game folder. Repeat for other installs.")
    action = parser.add_mutually_exclusive_group()
    action.add_argument("--editor", type=Path, help="Build a fresh player with this Unity.exe before packaging")
    action.add_argument("--verify", action="store_true", help="Check an existing ZIP without writing files")
    args = parser.parse_args()
    if args.verify:
        print(f"{verify(args.archive, args.player, args.installed)}  {args.archive.name}")
    else:
        if args.editor:
            build_player(args.editor, args.player)
        package(args.player, args.archive, args.installed)
