"""Builds the release files: the plugin zip, the plugin repository manifest (the install list Jellyfin reads) and the release notes.

Run by the release workflow, from this repository's own files:

    python3 .github/scripts/package_release.py --out dist --repository <owner>/<repo> [--previous-manifest previous/manifest.json]

It builds the plugin, writes <out>/dust-jacket_<version>.zip (the DLL, LICENSE and the picture), <out>/manifest.json (this version added to the
versions of the previous release, if there is a previous manifest) and <out>/notes.md (the CHANGELOG.md notes of this version). Before it writes
anything it scans the zip and the manifest for home-folder paths, email addresses, keys and assistant-session links, and stops on a finding.
Nothing is uploaded here: the workflow does that.
"""
import argparse
import datetime
import hashlib
import json
import pathlib
import re
import subprocess
import sys
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Jellyfin.Plugin.DustJacket"
ASSEMBLY = "Jellyfin.Plugin.DustJacket.dll"
PICTURE = ROOT / "assets" / "dust-jacket.png"
PLUGIN = {
    "guid": "45f5cbd2-66a2-483a-82e1-3d017459e2da",
    "name": "Dust Jacket",
    "description": "Adds series, book number, narrators, summary, year, genres, publisher, rating and covers to audiobooks, "
                   "from your own metadata.json files, Audnexus and Audible's catalogue.",
    "overview": "Series, narrators and covers for your audiobooks",
    "owner": "Dust Jacket contributors",
    "category": "Metadata",
}

# Neutral patterns: no names or words of any person are listed here. They find home-folder paths, email addresses outside example domains,
# assistant-session links and keys or tokens, which have no business in a release.
ALLOWED_EMAIL_DOMAINS = {
    "example.com", "example.org", "example.net", "example", "test", "invalid", "localhost",
    "users.noreply.github.com", "noreply.github.com", "anthropic.com",
}
EMAIL = re.compile(r"(?<![A-Za-z0-9._%+-])(?!(?:this|super)@)[A-Za-z0-9._%+-]+@([A-Za-z0-9.-]+\.[A-Za-z]{2,})")
ERROR_PATTERNS = [
    ("Windows home folder path", re.compile(r"[A-Za-z]:[\\/]+Users[\\/]+(?!(?:Someone|Example|User|Username|You|Name|Public|Default|Admin)[\\/\s\"'])[A-Za-z0-9][^\\/\s\"']*")),
    ("home folder path", re.compile(r"(?:/Users/|/home/)(?!runner/)[a-z][a-z0-9._-]*/")),
    ("link to an assistant session", re.compile(r"claude\.ai/code/session")),
    ("session trailer", re.compile("Claude-" "Session:")),   # written in two parts so this file does not match itself
    ("GitHub token", re.compile(r"gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}")),
    ("private key block", re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----")),
    ("AWS access key", re.compile(r"AKIA[0-9A-Z]{16}")),
    ("Slack token", re.compile(r"xox[abprs]-[A-Za-z0-9-]{10,}")),
]


def readable_forms(data):
    """The bytes read as latin-1 and as UTF-16 from either byte position (a DLL keeps its strings as UTF-16 at any position)."""
    return [data.decode("latin-1")] + [data[start:].decode(codec, errors="ignore") for start in (0, 1) for codec in ("utf-16-le", "utf-16-be")]


def leak_findings(data, where):
    """What in these bytes should not be in a release. Only the kind of finding is named, never the text."""
    found = []
    for text in readable_forms(data):
        for name, pattern in ERROR_PATTERNS:
            if pattern.search(text) and f"{where}: {name}" not in found:
                found.append(f"{where}: {name}")
        for match in EMAIL.finditer(text):
            if match.group(1).lower() not in ALLOWED_EMAIL_DOMAINS and f"{where}: email address" not in found:
                found.append(f"{where}: email address")
    return found


def archive_findings(archive):
    """The same for every file inside the zip (the zip's own bytes are compressed, so each member is read)."""
    with zipfile.ZipFile(archive) as package:
        return [finding for member in package.infolist() for finding in leak_findings(package.read(member), f"{archive.name}/{member.filename}")]


def project_value(name):
    text = (PROJECT / (PROJECT.name + ".csproj")).read_text(encoding="utf-8")
    match = re.search(rf"<{name}>([^<]+)</{name}>", text)
    if not match:
        sys.exit(f"{name} is missing from the project file")
    return match.group(1).strip()


def target_abi():
    """The server must be at least as new as the Jellyfin libraries the plugin is compiled against."""
    text = (PROJECT / (PROJECT.name + ".csproj")).read_text(encoding="utf-8")
    match = re.search(r'Include="Jellyfin\.Controller" Version="(\d+\.\d+\.\d+)"', text)
    if not match:
        sys.exit("the Jellyfin.Controller reference was not found")
    return match.group(1) + ".0"


def changelog_notes(changelog, version):
    """The text under '## 0.1.0.0 (date)' or '## [0.1.0.0] (date)'."""
    lines, on = [], False
    for line in changelog.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            parts = line.split()
            on = len(parts) > 1 and parts[1] in (version, f"[{version}]")
            continue
        if on:
            lines.append(line)
    notes = "\n".join(lines).strip()
    if not notes:
        sys.exit(f"CHANGELOG.md has no notes under '## {version}'")
    return notes


def manifest_entry(version, changelog, repository, checksum, now):
    return {
        "version": version,
        "changelog": changelog,
        "targetAbi": target_abi(),
        "sourceUrl": f"https://github.com/{repository}/releases/download/v{version}/dust-jacket_{version}.zip",
        "checksum": checksum,
        "timestamp": now.strftime("%Y-%m-%dT%H:%M:%SZ"),
    }


def merge_manifest(previous, entry, repository):
    """The install list: this version first, then the versions of the previous manifest (this version replaces its own old entry)."""
    older = []
    for plugin in previous or []:
        if plugin.get("guid") == PLUGIN["guid"]:
            older = [v for v in plugin.get("versions", []) if v.get("version") != entry["version"]]
    versions = sorted([entry] + older, key=lambda v: [int(part) for part in v["version"].split(".")], reverse=True)
    image = f"https://raw.githubusercontent.com/{repository}/main/assets/{PICTURE.name}"
    return [dict(PLUGIN, imageUrl=image, versions=versions)]


def build():
    subprocess.run(["dotnet", "build", str(PROJECT), "-c", "Release", "-warnaserror", "--nologo", "-v", "quiet"], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", default="dist", help="output folder")
    parser.add_argument("--repository", required=True, help="owner/name of this repository, for the addresses in the manifest")
    parser.add_argument("--previous-manifest", help="the manifest of the previous release, if there is one")
    parser.add_argument("--skip-build", action="store_true", help="use the DLL that is already built (for a test run)")
    args = parser.parse_args()

    version = project_value("AssemblyVersion")
    notes = changelog_notes(ROOT / "CHANGELOG.md", version)
    if not args.skip_build:
        build()
    dll = PROJECT / "bin" / "Release" / "net10.0" / ASSEMBLY
    out = pathlib.Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    archive = out / f"dust-jacket_{version}.zip"
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as package:
        package.write(dll, ASSEMBLY)
        package.write(ROOT / "LICENSE", "LICENSE")
        package.write(PICTURE, PICTURE.name)
    findings = archive_findings(archive)
    if findings:
        archive.unlink()
        sys.exit("the zip carries something that does not belong in a release, so it was deleted:\n  " + "\n  ".join(findings))

    checksum = hashlib.md5(archive.read_bytes()).hexdigest()
    previous = None
    if args.previous_manifest and pathlib.Path(args.previous_manifest).exists():
        previous = json.loads(pathlib.Path(args.previous_manifest).read_text(encoding="utf-8"))
    entry = manifest_entry(version, notes, args.repository, checksum, datetime.datetime.now(datetime.timezone.utc))
    manifest_text = json.dumps(merge_manifest(previous, entry, args.repository), indent=2) + "\n"
    findings = leak_findings(manifest_text.encode("utf-8"), "manifest.json") + leak_findings(notes.encode("utf-8"), "release notes")
    if findings:
        archive.unlink()
        sys.exit("the manifest or the notes carry something that does not belong in a release, so nothing was written:\n  " + "\n  ".join(findings))

    (out / "manifest.json").write_text(manifest_text, encoding="utf-8", newline="\n")
    (out / "notes.md").write_text(notes + "\n", encoding="utf-8", newline="\n")
    print(f"{archive}  ({archive.stat().st_size} bytes, md5 {checksum})")
    print(f"{out / 'manifest.json'}  (needs Jellyfin {entry['targetAbi']} or later)")
    print(f"zip address in the manifest: {entry['sourceUrl']}")


if __name__ == "__main__":
    main()
