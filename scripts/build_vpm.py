"""Build the three Alice Utils VPM archives with the Python standard library."""
import argparse
from hashlib import sha256
from html import escape
import json
from pathlib import Path
import re
import subprocess
from string import Template
from tempfile import TemporaryDirectory
from urllib.parse import urlencode, urljoin, urlsplit
from zipfile import ZIP_STORED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
CORE = "network.alice-lab.unity-utils"
AVATAR = "network.alice-lab.avatar-utils"
WORLD = "network.alice-lab.world-utils"
REQUIRED = {
    CORE: {"Editor/Workspace/WorkspaceWindow.cs", "Editor/Core/Resize/ResizeTexture.ps1",
           "Editor/Resources/ATC/Shaders/TextureComplexity.compute"},
    AVATAR: {"Editor/Window/UnityUtilsWindow.cs", "Editor/Integrations/LICENSE.txt"},
    WORLD: {"Editor/WorldUtilsWindow.cs"},
}
LISTING_ID = "network.alice-lab.utils"
EXCLUDED = {"Tests", "Samples~", "Documentation~"}
LANDING_PAGE = "site/index.html"


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode()


def write_landing_page(output, index_url, repository):
    template = Template((ROOT / LANDING_PAGE).read_text(encoding="utf-8"))
    query = urlencode({"url": index_url})
    page = template.substitute(
        listing_url=escape(index_url),
        vcc_url=escape(f"vcc://vpm/addRepo?{query}"),
        alcom_url=escape(f"alcom://vpm/addRepo?{query}"),
        repository_url=escape(f"https://github.com/{repository or 'glaz-egy/alice-utils'}"),
    )
    (output / "index.html").write_text(page, encoding="utf-8")


def package_files(package, seen_guids):
    directory = ROOT / "Packages" / package
    files = {"package.json", "LICENSE"} | REQUIRED[package]
    for section in ("Editor", "Runtime"):
        for path in (directory / section).rglob("*"):
            relative = path.relative_to(directory)
            if any(p in EXCLUDED or p.startswith(".") for p in relative.parts):
                continue
            if path.is_file() and path.suffix in {".cs", ".asmdef"}:
                files.add(relative.as_posix())

    assets = {directory / name for name in files}
    for name in files:
        assets.update(directory / parent for parent in Path(name).parents if parent != Path("."))
    for path in assets:
        meta = Path(str(path) + ".meta")
        match = re.search(rb"(?m)^guid: ([0-9a-f]{32})\r?$", meta.read_bytes())
        if not match or match[1] in seen_guids:
            raise ValueError(f"Invalid or duplicate Unity GUID: {meta}")
        seen_guids.add(match[1])
        files.add(meta.relative_to(directory).as_posix())
    return {name: (directory / name).read_bytes() for name in sorted(files)}


def build(output, index_url, email, repository=None, previous=None, check_git=False):
    if output.exists() and any(output.iterdir()):
        raise ValueError(f"Choose an empty output directory: {output}")
    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output.parent) as temp:
        staging = Path(temp) / "packages"
        staging.mkdir()
        write_packages(staging, index_url, email, repository, previous, check_git)
        if output.exists():
            output.rmdir()  # Only an empty destination can be replaced.
        staging.rename(output)


def write_packages(output, index_url, email, repository, previous, check_git):
    if urlsplit(index_url).scheme not in {"http", "https"} or not urlsplit(index_url).netloc:
        raise ValueError("Supply the full HTTP(S) URL for index.json")
    if not re.fullmatch(r"[^@\s]+@[^@\s]+", email):
        raise ValueError("Supply a public contact email")
    if repository and not re.fullmatch(r"[\w.-]+/[\w.-]+", repository):
        raise ValueError("Expected a GitHub owner/repository")
    listing = {"name": "Alice Utils", "id": LISTING_ID, "url": index_url,
               "author": email, "packages": {}}
    if previous:
        history = json.loads(previous.read_bytes())
        if history["id"] != LISTING_ID:
            raise ValueError("Previous listing has a different ID")
        listing["packages"] = history["packages"]

    seen_guids = set()
    public_files = {".gitignore", ".gitattributes", "README.md", ".github/workflows/vpm.yml",
                    "scripts/build_vpm.py", "scripts/publish_vpm.py", LANDING_PAGE}
    for package in REQUIRED:
        files = package_files(package, seen_guids)
        public_files.update(f"Packages/{package}/{name}" for name in files)
        manifest = json.loads(files["package.json"])
        version = manifest["version"]
        if manifest["name"] != package or not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?", version):
            raise ValueError(f"Invalid package identity: {package}")
        if package != CORE:
            pin = manifest["vpmDependencies"][CORE]
            if (pin != manifest["dependencies"][CORE] or
                    pin not in listing["packages"][CORE]["versions"]):
                raise ValueError(f"{package} must pin an available Core version in both dependency maps")
        tag = f"{package}-{version}"
        archive = output / f"{tag}.zip"
        manifest["url"] = (f"https://github.com/{repository}/releases/download/{tag}/{archive.name}"
                           if repository else urljoin(index_url, archive.name))
        versions = listing["packages"].setdefault(package, {"versions": {}})["versions"]
        manifest["author"]["email"] = versions[version]["author"]["email"] if version in versions else email
        files["package.json"] = json_bytes(manifest)
        # Fixed headers and stored entries keep published bytes reproducible across hosts.
        with ZipFile(archive, "x", compression=ZIP_STORED) as target:
            for name, data in files.items():
                info = ZipInfo(name, (1980, 1, 1, 0, 0, 0))
                info.create_system = 3
                info.external_attr = 0o100644 << 16
                target.writestr(info, data)
        with ZipFile(archive) as check:
            if check.namelist() != list(files) or any(check.read(k) != v for k, v in files.items()):
                raise ValueError(f"Archive does not match source: {archive}")
        manifest["zipSHA256"] = sha256(archive.read_bytes()).hexdigest()
        if version in versions and versions[version] != manifest:
            raise ValueError(f"Already published with different contents: {tag}. Increase the version.")
        versions[version] = manifest
    if check_git:
        paths = subprocess.check_output(["git", "ls-files", "-z", "--cached", "--others",
                                         "--exclude-standard"], cwd=ROOT)
        actual = set(paths.decode("utf-8").split("\0")) - {""}
        if actual != public_files:
            raise ValueError(f"Git-only files: {sorted(actual - public_files)}; "
                             f"missing from Git: {sorted(public_files - actual)}")
    listing["packages"] = {
        name: {"versions": dict(sorted(record["versions"].items()))}
        for name, record in sorted(listing["packages"].items())
    }
    (output / "index.json").write_bytes(json_bytes(listing))
    write_landing_page(output, index_url, repository)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True, help="New or empty output directory")
    parser.add_argument("--index-url", default="http://127.0.0.1:8765/index.json")
    parser.add_argument("--email", default="preview@localhost", help="Public contact; default for local preview")
    parser.add_argument("--repository", help="GitHub owner/repository for Releases, or serve ZIPs beside index.json")
    parser.add_argument("--previous", type=Path, help="Merge an earlier index and check immutable versions")
    parser.add_argument("--check-git", action="store_true", help="Verify all tracked and visible paths")
    args = parser.parse_args()
    build(args.output, args.index_url, args.email, args.repository, args.previous, args.check_git)
