"""Checks for package_release.py: python3 -m unittest discover -s .github/scripts -p 'test_*.py' -v"""
import datetime
import importlib.util
import io
import json
import pathlib
import sys
import tempfile
import unittest
import zipfile

HERE = pathlib.Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("package_release", HERE / "package_release.py")
release = importlib.util.module_from_spec(spec)
sys.modules["package_release"] = release
spec.loader.exec_module(release)

NOW = datetime.datetime(2026, 1, 2, 3, 4, 5, tzinfo=datetime.timezone.utc)
BACKSLASH = chr(92)


def zip_with(name, data):
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr(name, data)
    path = pathlib.Path(tempfile.mkdtemp()) / "x.zip"
    path.write_bytes(buffer.getvalue())
    return path


class LeakCheck(unittest.TestCase):
    def kinds(self, data):
        return [f.split(": ", 1)[1] for f in release.leak_findings(data, "f")]

    def test_home_folder_paths_are_found(self):
        self.assertEqual(["Windows home folder path"], self.kinds(("C:" + BACKSLASH + "Users" + BACKSLASH + "someoneelse" + BACKSLASH + "src").encode()))
        self.assertEqual(["home folder path"], self.kinds(b"/Us" b"ers/jo/project/"))
        self.assertEqual(["home folder path"], self.kinds(b"/ho" b"me/jo/project/"))

    def test_the_build_machine_and_example_paths_are_not_a_finding(self):
        self.assertEqual([], self.kinds(b"/home/runner/work/x"))
        self.assertEqual([], self.kinds(("C:" + BACKSLASH + "Users" + BACKSLASH + "Example" + BACKSLASH + "x").encode()))
        self.assertEqual([], self.kinds(b"/src/Jellyfin.Plugin.DustJacket/obj/Release/net10.0/x.pdb"))

    def test_email_addresses_are_found_unless_they_are_examples_or_no_reply(self):
        self.assertEqual(["email address"], self.kinds(b"write to jo" b"@gmail.com please"))
        self.assertEqual([], self.kinds(b"jo@example.com and 1+bot@users.noreply.github.com and a@test"))

    def test_session_links_keys_and_tokens_are_found(self):
        self.assertEqual(["link to an assistant session"], self.kinds(b"see https://claude.ai/code/" b"session_abc"))
        self.assertEqual(["session trailer"], self.kinds(b"Claude-" b"Session: x"))
        self.assertEqual(["GitHub token"], self.kinds(("gh" + "p_" + "a" * 36).encode()))
        self.assertEqual(["private key block"], self.kinds(b"-----BEGIN RSA PRIV" b"ATE KEY-----"))
        self.assertEqual(["AWS access key"], self.kinds(b"AKIA" + b"A" * 16))

    def test_text_is_found_in_utf16_at_any_byte_position(self):
        for pad in (b"", b"x", b"xy"):
            self.assertEqual(["link to an assistant session"], self.kinds(pad + ("claude.ai/code/" "session_1").encode("utf-16-le")), pad)
            self.assertEqual(["link to an assistant session"], self.kinds(pad + ("claude.ai/code/" "session_1").encode("utf-16-be")), pad)

    def test_text_inside_a_compressed_zip_member_is_found(self):
        path = zip_with("a.dll", "x" * 500 + "contact jo" + "@gmail.com")
        self.assertEqual(["x.zip/a.dll: email address"], release.archive_findings(path))

    def test_a_clean_zip_passes_and_findings_never_print_the_text(self):
        self.assertEqual([], release.archive_findings(zip_with("a.dll", "nothing here")))
        for finding in release.leak_findings(b"jo" b"@gmail.com", "f"):
            self.assertNotIn("jo@gmail", finding)


class Manifest(unittest.TestCase):
    def entry(self, version):
        return {"version": version, "changelog": "c", "targetAbi": "12.4.0.0", "sourceUrl": "u", "checksum": "m", "timestamp": "t"}

    def test_the_entry_names_the_release_zip_of_this_repository(self):
        entry = release.manifest_entry("0.1.0.0", "notes", "an-org/a-repo", "abc", NOW)
        self.assertEqual("https://github.com/an-org/a-repo/releases/download/v0.1.0.0/dust-jacket_0.1.0.0.zip", entry["sourceUrl"])
        self.assertEqual(("abc", "2026-01-02T03:04:05Z", "notes"), (entry["checksum"], entry["timestamp"], entry["changelog"]))
        self.assertRegex(entry["targetAbi"], r"^\d+\.\d+\.\d+\.0$")

    def test_a_first_release_lists_one_version_with_a_neutral_owner(self):
        plugin = release.merge_manifest(None, self.entry("0.1.0.0"), "an-org/a-repo")[0]
        self.assertEqual(["0.1.0.0"], [v["version"] for v in plugin["versions"]])
        self.assertEqual("Dust Jacket contributors", plugin["owner"])
        self.assertEqual("https://raw.githubusercontent.com/an-org/a-repo/main/assets/dust-jacket.png", plugin["imageUrl"])

    def test_older_versions_are_kept_newest_first_and_a_version_is_never_listed_twice(self):
        previous = [dict(release.PLUGIN, versions=[self.entry("0.1.0.0"), self.entry("0.9.0.0")])]
        plugin = release.merge_manifest(previous, self.entry("0.10.0.0"), "o/r")[0]
        self.assertEqual(["0.10.0.0", "0.9.0.0", "0.1.0.0"], [v["version"] for v in plugin["versions"]])
        again = release.merge_manifest(previous, self.entry("0.9.0.0"), "o/r")[0]
        self.assertEqual(["0.9.0.0", "0.1.0.0"], [v["version"] for v in again["versions"]])

    def test_another_plugins_entries_in_the_previous_manifest_are_not_carried_over(self):
        previous = [dict(release.PLUGIN, guid="someone-else", versions=[self.entry("9.9.9.9")])]
        plugin = release.merge_manifest(previous, self.entry("0.1.0.0"), "o/r")[0]
        self.assertEqual(["0.1.0.0"], [v["version"] for v in plugin["versions"]])

    def test_the_release_text_itself_is_clean(self):
        text = json.dumps(release.merge_manifest(None, release.manifest_entry("0.1.0.0", "n", "o/r", "m", NOW), "o/r"))
        self.assertEqual([], release.leak_findings(text.encode(), "manifest.json"))


class Notes(unittest.TestCase):
    def test_the_notes_of_a_version_are_the_text_under_its_heading(self):
        path = pathlib.Path(tempfile.mkdtemp()) / "CHANGELOG.md"
        path.write_text("# Changelog\n\n## 0.2.0.0 (2026-02-01)\n\nSecond.\n\n## 0.1.0.0 (2026-01-01)\n\nFirst line.\nSecond line.\n", encoding="utf-8")
        self.assertEqual("First line.\nSecond line.", release.changelog_notes(path, "0.1.0.0"))
        self.assertEqual("Second.", release.changelog_notes(path, "0.2.0.0"))

    def test_a_version_without_notes_stops_the_release(self):
        path = pathlib.Path(tempfile.mkdtemp()) / "CHANGELOG.md"
        path.write_text("## 0.1.0.0 (x)\n\nText.\n", encoding="utf-8")
        with self.assertRaises(SystemExit):
            release.changelog_notes(path, "9.9.9.9")

    def test_this_repositorys_changelog_has_notes_for_the_projects_version(self):
        notes = release.changelog_notes(release.ROOT / "CHANGELOG.md", release.project_value("AssemblyVersion"))
        self.assertEqual([], release.leak_findings(notes.encode(), "notes"))


if __name__ == "__main__":
    unittest.main()
