"""Publish versioned ZIPs and build a Pages listing from this repository's Releases."""
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
from shutil import copyfile
import subprocess
from tempfile import TemporaryDirectory
from zipfile import ZipFile

from build_vpm import LISTING_ID, REQUIRED, build, json_bytes


def gh(*args):
    return subprocess.check_output(["gh", *args])


def release_history(repository):
    pages = json.loads(gh("api", "--paginate", "--slurp",
                          f"repos/{repository}/releases?per_page=100"))
    packages, drafts = {}, {}
    for page in pages:
        for release in page:
            tag = release["tag_name"]
            package = next((p for p in REQUIRED if tag.startswith(p + "-")), None)
            if not package:
                continue
            if release["draft"]:
                drafts[tag] = release
                continue
            asset, = [a for a in release["assets"] if a["name"] == tag + ".zip"]
            raw = gh("api", "-H", "Accept: application/octet-stream", asset["url"])
            with ZipFile(BytesIO(raw)) as archive:
                manifest = json.loads(archive.read("package.json"))
            version = manifest["version"]
            if (manifest["name"] != package or tag != f"{package}-{version}"
                    or manifest["url"] != asset["browser_download_url"]):
                raise ValueError(f"Release manifest disagrees with its ZIP or URL: {tag}")
            manifest["zipSHA256"] = sha256(raw).hexdigest()
            packages.setdefault(package, {"versions": {}})["versions"][version] = manifest
    return packages, drafts


def publish():
    repo = os.environ["GITHUB_REPOSITORY"]
    email = os.environ["VPM_CONTACT_EMAIL"]
    packages, drafts = release_history(repo)
    with TemporaryDirectory() as temp:
        previous = Path(temp) / "previous.json"
        previous.write_bytes(json_bytes({"id": LISTING_ID, "packages": packages}))
        output = Path(temp) / "release"
        build(output, os.environ["PAGES_URL"].rstrip("/") + "/index.json", email,
              repo, previous, check_git=True)
        listing = json.loads((output / "index.json").read_bytes())
        for archive in sorted(output.glob("*.zip")):
            with ZipFile(archive) as package:
                manifest = json.loads(package.read("package.json"))
            name, version = manifest["name"], manifest["version"]
            if version in packages.get(name, {}).get("versions", {}):
                continue
            tag = archive.stem
            draft = drafts.get(tag)
            if draft is None:
                gh("release", "create", tag, "--draft", "--target", os.environ["GITHUB_SHA"],
                   "--title", tag, "--notes", manifest["displayName"] + " " + version)
            existing = next((a for a in draft["assets"] if a["name"] == archive.name), None) if draft else None
            if existing:
                remote = gh("api", "-H", "Accept: application/octet-stream", existing["url"])
                if sha256(remote).hexdigest() != listing["packages"][name]["versions"][version]["zipSHA256"]:
                    raise ValueError(f"Draft already contains a different ZIP: {tag}")
            else:
                gh("release", "upload", tag, str(archive))
            gh("release", "edit", tag, "--draft=false")
        site = Path("dist/pages")
        site.mkdir(parents=True, exist_ok=True)
        for name in ("index.html", "index.json"):
            copyfile(output / name, site / name)


if __name__ == "__main__":
    publish()
