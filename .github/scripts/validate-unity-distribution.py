#!/usr/bin/env python3

import json
import re
import subprocess
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
DEMO = ROOT / "examples/demo"
DEMO_PROJECTS = (DEMO, ROOT / "examples/demo-no-location")
BOOTSTRAP = ROOT / "examples/demo/Assets/OneSignal"
INVENTORY = BOOTSTRAP / "Editor/Resources/OneSignalFileInventory.asset"
PACKAGE_NAMES = (
    "com.onesignal.unitysdk.core",
    "com.onesignal.unitysdk.android",
    "com.onesignal.unitysdk.ios",
)
CORE_PACKAGE = PACKAGE_NAMES[0]
ANDROID_PACKAGE = PACKAGE_NAMES[1]
IOS_PACKAGE = PACKAGE_NAMES[2]
EDM_PACKAGE = "com.unity.external-dependency-manager"
EDM_VERSION = "2.0.0"
MINIMUM_UNITY_VERSION = "6000.0"
MINIMUM_UNITY_RELEASE = "23f1"

EXCLUDED_PREFIXES = (
    "Assets/OneSignal/Attribution",
    "Assets/OneSignal/Example",
)
EXCLUDED_FILES = {
    "Assets/OneSignal/Editor/OneSignalAndroidDependencies.xml",
    "Assets/OneSignal/Editor/OneSignalAndroidDependencies.xml.meta",
    "Assets/OneSignal/Editor/OneSignaliOSDependencies.xml",
    "Assets/OneSignal/Editor/OneSignaliOSDependencies.xml.meta",
}
def fail(message: str) -> None:
    print(f"Unity distribution validation failed: {message}", file=sys.stderr)
    raise SystemExit(1)


def is_distributed(path: str) -> bool:
    if path in EXCLUDED_FILES or path.endswith("/.DS_Store"):
        return False
    return not any(
        path == prefix
        or path == f"{prefix}.meta"
        or path.startswith(f"{prefix}/")
        for prefix in EXCLUDED_PREFIXES
    )


def validate_inventory() -> None:
    actual = sorted(
        path.relative_to(DEMO).as_posix()
        for path in BOOTSTRAP.rglob("*")
        if path.is_file() and is_distributed(path.relative_to(DEMO).as_posix())
    )
    recorded = re.findall(r"^\s*-\s+(Assets/OneSignal/.+)$", INVENTORY.read_text(), re.MULTILINE)

    if actual != recorded:
        missing = sorted(set(actual) - set(recorded))
        stale = sorted(set(recorded) - set(actual))
        fail(
            "file inventory is out of date"
            + (f"; missing: {', '.join(missing)}" if missing else "")
            + (f"; stale: {', '.join(stale)}" if stale else "")
        )


def is_unity_hidden(part: str) -> bool:
    return part.startswith(".") or part.endswith("~")


# Unity imports these folders as single assets, so their contents have no .meta files.
FOLDER_ASSET_SUFFIXES = (".androidlib", ".bundle", ".framework", ".xcframework")


def is_inside_folder_asset(parts: list[str]) -> bool:
    return any(part.endswith(FOLDER_ASSET_SUFFIXES) for part in parts[:-1])


def packed_files(package: str) -> list[str]:
    output = subprocess.run(
        ["npm", "pack", "--dry-run", "--json", "--ignore-scripts"],
        cwd=ROOT / package,
        check=True,
        capture_output=True,
        text=True,
    ).stdout
    return [entry["path"] for entry in json.loads(output)[0]["files"]]


def validate_package_metas() -> None:
    # UPM packages are immutable, so Unity ignores any asset that ships without a valid .meta.
    guids: dict[str, str] = {}
    for package in PACKAGE_NAMES:
        packed = set(packed_files(package))

        assets = set()
        for path in packed:
            if path.endswith(".meta"):
                continue
            parts = path.split("/")
            if any(is_unity_hidden(part) for part in parts) or is_inside_folder_asset(parts):
                continue
            assets.add(path)
            assets.update("/".join(parts[:i]) for i in range(1, len(parts)))

        missing = sorted(f"{package}/{asset}.meta" for asset in assets if f"{asset}.meta" not in packed)
        if missing:
            fail(f"packed assets are missing .meta files: {', '.join(missing)}")

        for meta in sorted(f"{asset}.meta" for asset in assets):
            path = f"{package}/{meta}"
            match = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", (ROOT / path).read_text(), re.MULTILINE)
            if match is None:
                fail(f"{path} has no valid guid")
            guid = match.group(1)
            if guid in guids:
                fail(f"{path} reuses guid {guid} from {guids[guid]}")
            guids[guid] = path


def validate_packages() -> None:
    packages = {
        name: json.loads((ROOT / name / "package.json").read_text())
        for name in PACKAGE_NAMES
    }
    core_version = packages[CORE_PACKAGE]["version"]

    for name, package in packages.items():
        if package.get("name") != name:
            fail(f"{name}/package.json name does not match its folder")
        if package.get("version") != core_version:
            fail(f"{name} version does not match {CORE_PACKAGE}")
        if package.get("unity") != MINIMUM_UNITY_VERSION:
            fail(f"{name} does not support Unity {MINIMUM_UNITY_VERSION}")
        if package.get("unityRelease") != MINIMUM_UNITY_RELEASE:
            fail(
                f"{name} does not support Unity "
                f"{MINIMUM_UNITY_VERSION}.{MINIMUM_UNITY_RELEASE}"
            )
        if package.get("license") != "SEE LICENSE IN LICENSE.md":
            fail(f"{name} does not reference its package license")
        if not package.get("documentationUrl", "").startswith("https://"):
            fail(f"{name} does not have an HTTPS documentation URL")
        if not package.get("repository", {}).get("url", "").startswith("https://"):
            fail(f"{name} does not have an HTTPS repository URL")
        if package.get("samples"):
            fail(f"{name} must not contain samples")
        if name != CORE_PACKAGE:
            if package.get("dependencies", {}).get(CORE_PACKAGE) != core_version:
                fail(f"{name} does not depend on {CORE_PACKAGE}@{core_version}")

    if packages[ANDROID_PACKAGE].get("dependencies", {}).get(EDM_PACKAGE) != EDM_VERSION:
        fail(f"{ANDROID_PACKAGE} does not depend on {EDM_PACKAGE}@{EDM_VERSION}")
    if EDM_PACKAGE in packages[IOS_PACKAGE].get("dependencies", {}):
        fail(f"{IOS_PACKAGE} uses the OneSignal Swift package, not {EDM_PACKAGE}")

    legacy_installer = ROOT / CORE_PACKAGE / "Editor/SetupSteps/InstallEdm4uStep.cs"
    if legacy_installer.exists():
        fail(f"{legacy_installer.relative_to(ROOT)} installs unsupported Google EDM4U")

    for project in DEMO_PROJECTS:
        project_name = project.relative_to(ROOT)
        manifest = json.loads((project / "Packages/manifest.json").read_text())
        if manifest.get("scopedRegistries"):
            fail(f"{project_name} must not declare a scoped registry")
        for name in PACKAGE_NAMES:
            expected_path = f"file:../../../{name}"
            if manifest["dependencies"].get(name) != expected_path:
                fail(f"{project_name} does not reference {name} at {expected_path}")


def main() -> None:
    for project in DEMO_PROJECTS:
        legacy_edm = project / "Assets/ExternalDependencyManager"
        if legacy_edm.exists():
            fail(f"{legacy_edm.relative_to(ROOT)} bundles unsupported Google EDM4U")
        settings_path = project / "ProjectSettings/ExternalDependencyManagerSettings.json"
        if not settings_path.is_file():
            fail(f"{settings_path.relative_to(ROOT)} is missing")
        settings = json.loads(settings_path.read_text())
        if not settings.get("edmEnabled"):
            fail(f"{settings_path.relative_to(ROOT)} does not enable Unity EDM")
    if (BOOTSTRAP / "Example").exists() or (BOOTSTRAP / "Example.meta").exists():
        fail("empty legacy Asset Store Example path still exists")
    if (BOOTSTRAP / "Documentation~").exists():
        fail("Documentation~ is hidden from Unity and cannot be exported")
    if not (BOOTSTRAP / "Documentation").is_dir():
        fail("exportable bootstrap documentation is missing")
    validate_inventory()
    validate_packages()
    validate_package_metas()
    print("Unity distribution layout is valid.")


if __name__ == "__main__":
    main()
