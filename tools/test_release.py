"""Packaging regression checks. No Unity build or installed game is required."""

import hashlib
from io import BytesIO
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace
import unittest
from unittest.mock import patch
import warnings
from zipfile import ZipFile

import release
from reference.windows_player import (GAME_DIRECTORY, TITLE_LAUNCHER, check_layout, player_files,
                                      release_extras, verify_windows)


class ReleaseChecks(unittest.TestCase):
    def setUp(self):
        temporary = TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.player = self.root / "Test player"
        self.zip = self.root / "test.zip"
        layout = release.ROOT / "tools/reference/windows-files.txt"
        for name in layout.read_text(encoding="utf-8").splitlines():
            file = self.player / name
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(name.encode())

    def test_one_launcher_and_two_guides(self):
        extras = release_extras()
        self.assertEqual(set(extras), {TITLE_LAUNCHER, "Start here.txt", "Game/How to play.txt"})
        self.assertIn(b"--menu", extras[TITLE_LAUNCHER])
        self.assertIn(b"Extract All", extras[TITLE_LAUNCHER])
        for guide in ("Start here.txt", "Game/How to play.txt"):
            data = extras[guide]
            self.assertLess(data.index(b"GOG"), data.index(b"Enhanced Edition"))
            self.assertIn(TITLE_LAUNCHER.encode(), data)
            self.assertNotIn(b"\n", data.replace(b"\r\n", b""))

    def test_changed_player_layout(self):
        files = player_files(self.player)
        check_layout(files)
        files.pop("UnityPlayer.dll")
        with self.assertRaisesRegex(ValueError, "Missing"):
            check_layout(files)
        self.zip.write_bytes(b"previous release")
        (self.player / "PopulousRemake_Data/sample.ogg").write_bytes(b"unexpected")
        with self.assertRaisesRegex(ValueError, "sample.ogg"):
            release.package(self.player, self.zip)
        self.assertEqual(self.zip.read_bytes(), b"previous release")
        with self.assertRaisesRegex(ValueError, "outside"):
            release.package(self.player, self.player / "test.zip")

    def test_archive_integrity(self):
        files = player_files(self.player)
        extras = release_extras()
        expected = {**extras, **{f"{GAME_DIRECTORY}/{n}": p.read_bytes() for n, p in files.items()}}
        for edit in ("unexpected", "duplicate", "launcher", "player", "missing"):
            with self.subTest(edit=edit), ZipFile(BytesIO(), "w") as archive:
                entries = dict(expected)
                if edit == "unexpected":
                    entries["../unreviewed"] = b""
                elif edit == "launcher":
                    entries[TITLE_LAUNCHER] += b" "
                elif edit == "player":
                    entries["Game/UnityPlayer.dll"] = b"changed"
                elif edit == "missing":
                    del entries["Start here.txt"]
                for name, data in entries.items():
                    archive.writestr(name, data)
                if edit == "duplicate":
                    with warnings.catch_warnings():
                        warnings.simplefilter("ignore", UserWarning)
                        archive.writestr(TITLE_LAUNCHER, extras[TITLE_LAUNCHER])
                with self.assertRaises(ValueError):
                    verify_windows(archive, files, extras)

    def test_no_renamed_or_embedded_audio(self):
        for header in (b"OggS\x00\x02", b"RIFF\x10\x00\x00\x00WAVE", b"fLaC\x00\x00\x00\x22"):
            with self.assertRaises(ValueError):
                release.check_media(release.SYSTEM_DLL, b"payload" + header)
        folder = self.root / "installation"
        (folder / "levels").mkdir(parents=True)
        (folder / "levels/levl2001.dat").write_bytes(b"test data")
        with self.assertRaisesRegex(ValueError, "levl2001.dat"):
            release.check_installs([folder], [("renamed.bytes", hashlib.sha256(b"test data").hexdigest())])

    def test_debug_path_privacy(self):
        record = b"RSDS" + bytes(20)
        release.check_build_paths(record + b"./Library/Assembly-CSharp.pdb\0")
        for prefix in (b"D:\\work\\", b"/build/", b"\\\\server\\share\\"):
            with self.assertRaisesRegex(ValueError, "local debug path"):
                release.check_build_paths(record + prefix + b"Assembly-CSharp.pdb\0")
        with self.assertRaisesRegex(ValueError, "empty build"):
            release.build_player(Path(__file__), self.player)

    def test_profile_paths_in_release(self):
        release.check_user_paths("test", b"./Library/Assembly-CSharp.pdb")
        for separator in ("\\", "/", "\\\\"):
            path = separator.join(("D:", "Users", "private-name", "build"))
            for encoding in ("utf-8", "utf-16le"):
                with self.assertRaisesRegex(ValueError, "Windows user profile") as caught:
                    release.check_user_paths("test", b"binary\0" + path.encode(encoding))
                self.assertNotIn("private-name", str(caught.exception))

    def test_unity_cache_with_long_paths(self):
        with TemporaryDirectory(dir=release.cache_directory(self.root)) as stage:
            base = self.root / Path(stage).name
            self.assertTrue(base.samefile(stage))
            path = Path(stage) / "Library" / "PackageCache" / ("a" * 125) / ("b" * 125)
            path.mkdir(parents=True)
            (path / "generated.asset").write_text("example")
        self.assertFalse(base.exists())

    def test_serialized_clip_is_rejected(self):
        with ZipFile(BytesIO(), "w") as archive:
            archive.writestr("resources.assets", b"container")
            for kind in ("AudioClip", "VideoClip", "MovieTexture"):
                clip = SimpleNamespace(type=SimpleNamespace(name=kind))
                with patch("UnityPy.load", return_value=SimpleNamespace(objects=[clip])):
                    with self.assertRaisesRegex(ValueError, kind):
                        release.inspect_assets(archive)

    def test_resource_approval_is_by_content(self):
        resources = self.root / "game/Assets/Populous/Resources"
        resources.mkdir(parents=True)
        model = resources / "test.bytes"
        model.write_bytes(b"approved")
        manifest = self.root / "resources.sha256"
        manifest.write_text(f"{release.sha256(model)}  test.bytes\n", encoding="utf-8")
        with patch.multiple(release, ROOT=self.root, RESOURCES=resources, RESOURCE_LIST=manifest):
            self.assertEqual(release.check_resources(), {model: release.sha256(model)})
            model.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "test.bytes"):
                release.check_resources()
            (resources / "test.wav").write_bytes(b"")
            with self.assertRaisesRegex(ValueError, "test.wav"):
                release.check_resources()

    @patch("release.inspect_assets")
    def test_repeatable_zip_and_checksum(self, inspect):
        first = release.package(self.player, self.zip)
        self.assertEqual(first, release.package(self.player, self.zip))
        self.assertEqual(first, release.verify(self.zip, self.player))
        self.assertEqual(inspect.call_count, 3)
        self.zip.with_suffix(".zip.sha256").write_text("bad checksum")
        with self.assertRaisesRegex(ValueError, "checksum"):
            release.verify(self.zip, self.player)


if __name__ == "__main__":
    unittest.main()
