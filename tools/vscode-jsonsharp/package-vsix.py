#!/usr/bin/env python3
"""Packages tools/vscode-jsonsharp into a Marketplace-ready .vsix archive (no npm/vsce required)."""
import json
import sys
import zipfile
from pathlib import Path
from xml.sax.saxutils import escape

EXT_DIR = Path(__file__).resolve().parent
REPO_ROOT = EXT_DIR.parent.parent
PREVIEW_HOST_DIR = REPO_ROOT / "artifacts" / "preview-host"

PKG = json.loads((EXT_DIR / "package.json").read_text(encoding="utf-8"))

PUBLISHER = PKG["publisher"]
NAME = PKG["name"]
VERSION = PKG["version"]
DISPLAY_NAME = PKG["displayName"]
DESCRIPTION = PKG["description"]
TAGS = ",".join(PKG.get("keywords", ["jsonsharp", "ui", "visualizer", "skiasharp"]))
CATEGORIES = ",".join(PKG.get("categories", ["Visualization", "Programming Languages"]))
REPO_URL = PKG.get("repository", {}).get("url", "https://github.com/lucasriechelmann/JsonSharp.git")
BUGS_URL = PKG.get("bugs", {}).get("url", "https://github.com/lucasriechelmann/JsonSharp/issues")
HOMEPAGE_URL = PKG.get("homepage", "https://github.com/lucasriechelmann/JsonSharp#readme")
OUT_VSIX = EXT_DIR / f"{PUBLISHER}.{NAME}-{VERSION}.vsix"

# Mainstream desktop RIDs bundled for Windows, macOS, and Linux (keeps VSIX compact)
ALLOWED_RIDS = {
    "win-x64",
    "win-arm64",
    "osx",
    "osx-x64",
    "osx-arm64",
    "linux-x64",
    "linux-arm64",
}

INCLUDE_FILES = [
    "package.json",
    "extension.js",
    "intellisense.js",
    "jsoncEditor.js",
    "README.md",
    "LICENSE.md",
    "media/icon.png",
    "media/visualizer.html",
    "schemas/jsonsharp.schema.json",
    "snippets/jui.code-snippets",
]

KNOWN_CONTENT_TYPES = {
    "json": "application/json",
    "code-snippets": "application/json",
    "js": "application/javascript",
    "html": "text/html",
    "md": "text/markdown",
    "png": "image/png",
    "vsixmanifest": "text/xml",
}


def collect_preview_host_files():
    """Collect published JsonSharp.PreviewHost files, skipping PDBs and exotic RIDs."""
    if not PREVIEW_HOST_DIR.exists():
        return []

    collected = []
    for file_path in sorted(PREVIEW_HOST_DIR.rglob("*")):
        if not file_path.is_file():
            continue
        if file_path.suffix.lower() == ".pdb":
            continue
        rel = file_path.relative_to(PREVIEW_HOST_DIR)
        parts = rel.parts
        if len(parts) >= 2 and parts[0].lower() == "runtimes":
            if parts[1].lower() not in ALLOWED_RIDS:
                continue
        collected.append((file_path, f"extension/preview-host/{rel.as_posix()}"))
    return collected


def build_content_types_xml(archive_paths):
    exts = {"vsixmanifest"}
    for p in archive_paths:
        ext = Path(p).suffix.lstrip(".").lower()
        if ext:
            exts.add(ext)

    lines = [
        '<?xml version="1.0" encoding="utf-8"?>',
        '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">',
    ]
    for ext in sorted(exts):
        ct = KNOWN_CONTENT_TYPES.get(ext, "application/octet-stream")
        lines.append(f'  <Default Extension="{ext}" ContentType="{ct}" />')
    lines.append("</Types>")
    return "\n".join(lines) + "\n"


MANIFEST_XML = f"""<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011" xmlns:d="http://schemas.microsoft.com/developer/vsx-schema-design/2011">
  <Metadata>
    <Identity Language="en-US" Id="{escape(NAME)}" Version="{escape(VERSION)}" Publisher="{escape(PUBLISHER)}" />
    <DisplayName>{escape(DISPLAY_NAME)}</DisplayName>
    <Description xml:space="preserve">{escape(DESCRIPTION)}</Description>
    <Tags>{escape(TAGS)}</Tags>
    <Categories>{escape(CATEGORIES)}</Categories>
    <GalleryFlags>Public</GalleryFlags>
    <Properties>
      <Property Id="Microsoft.VisualStudio.Code.Engine" Value="{escape(PKG['engines']['vscode'])}" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionDependencies" Value="" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionPack" Value="" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionKind" Value="workspace" />
      <Property Id="Microsoft.VisualStudio.Services.Links.Source" Value="{escape(REPO_URL)}" />
      <Property Id="Microsoft.VisualStudio.Services.Links.Getstarted" Value="{escape(REPO_URL)}" />
      <Property Id="Microsoft.VisualStudio.Services.Links.GitHub" Value="{escape(REPO_URL)}" />
      <Property Id="Microsoft.VisualStudio.Services.Links.Support" Value="{escape(BUGS_URL)}" />
      <Property Id="Microsoft.VisualStudio.Services.Links.Learn" Value="{escape(HOMEPAGE_URL)}" />
      <Property Id="Microsoft.VisualStudio.Services.GitHubFlavoredMarkdown" Value="true" />
    </Properties>
    <License>extension/LICENSE.md</License>
    <Icon>extension/media/icon.png</Icon>
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Code" />
  </Installation>
  <Dependencies />
  <Assets>
    <Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true" />
    <Asset Type="Microsoft.VisualStudio.Services.Content.Details" Path="extension/README.md" Addressable="true" />
    <Asset Type="Microsoft.VisualStudio.Services.Content.License" Path="extension/LICENSE.md" Addressable="true" />
    <Asset Type="Microsoft.VisualStudio.Services.Icons.Default" Path="extension/media/icon.png" Addressable="true" />
  </Assets>
</PackageManifest>
"""

entries = []
for rel in INCLUDE_FILES:
    src = EXT_DIR / rel
    if not src.exists():
        print(f"Missing required extension file: {src}", file=sys.stderr)
        sys.exit(1)
    entries.append((src, f"extension/{rel}"))

preview_entries = collect_preview_host_files()
if not preview_entries:
    print(
        f"Warning: {PREVIEW_HOST_DIR} not found; run `dotnet publish tools/JsonSharp.PreviewHost -c Release -o artifacts/preview-host` to bundle PreviewHost.",
        file=sys.stderr,
    )
entries.extend(preview_entries)

content_types_xml = build_content_types_xml([arc for _, arc in entries])

with zipfile.ZipFile(OUT_VSIX, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
    zf.writestr("[Content_Types].xml", content_types_xml)
    zf.writestr("extension.vsixmanifest", MANIFEST_XML)
    for src, arc in entries:
        zf.write(src, arc)

size_mb = OUT_VSIX.stat().st_size / (1024 * 1024)
print(f"{OUT_VSIX} ({size_mb:.2f} MB, {len(entries)} files)")
