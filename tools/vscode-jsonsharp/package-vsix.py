#!/usr/bin/env python3
"""Packages tools/vscode-jsonsharp into a standard .vsix archive (no npm/vsce required)."""
import json
import os
import sys
import zipfile
from pathlib import Path

EXT_DIR = Path(__file__).resolve().parent
PKG = json.loads((EXT_DIR / "package.json").read_text(encoding="utf-8"))

PUBLISHER = PKG["publisher"]
NAME = PKG["name"]
VERSION = PKG["version"]
DISPLAY_NAME = PKG["displayName"]
DESCRIPTION = PKG["description"]
OUT_VSIX = EXT_DIR / f"{PUBLISHER}.{NAME}-{VERSION}.vsix"

CONTENT_TYPES_XML = """<?xml version="1.0" encoding="utf-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension=".json" ContentType="application/json" />
  <Default Extension=".code-snippets" ContentType="application/json" />
  <Default Extension=".js" ContentType="application/javascript" />
  <Default Extension=".html" ContentType="text/html" />
  <Default Extension=".md" ContentType="text/markdown" />
  <Default Extension=".vsixmanifest" ContentType="text/xml" />
</Types>
"""

MANIFEST_XML = f"""<?xml version="1.0" encoding="utf-8"?>
<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011" xmlns:d="http://schemas.microsoft.com/developer/vsx-schema-design/2011">
  <Metadata>
    <Identity Language="en-US" Id="{NAME}" Version="{VERSION}" Publisher="{PUBLISHER}" />
    <DisplayName>{DISPLAY_NAME}</DisplayName>
    <Description xml:space="preserve">{DESCRIPTION}</Description>
    <Tags>jsonsharp,ui,visualizer,skiasharp</Tags>
    <Categories>Visualization,Programming Languages</Categories>
    <GalleryFlags>Public</GalleryFlags>
    <Properties>
      <Property Id="Microsoft.VisualStudio.Code.Engine" Value="{PKG['engines']['vscode']}" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionDependencies" Value="" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionPack" Value="" />
      <Property Id="Microsoft.VisualStudio.Code.ExtensionKind" Value="workspace" />
    </Properties>
  </Metadata>
  <Installation>
    <InstallationTarget Id="Microsoft.VisualStudio.Code" />
  </Installation>
  <Dependencies />
  <Assets>
    <Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true" />
    <Asset Type="Microsoft.VisualStudio.Services.Content.Details" Path="extension/README.md" Addressable="true" />
  </Assets>
</PackageManifest>
"""

INCLUDE_FILES = [
    "package.json",
    "extension.js",
    "intellisense.js",
    "jsoncEditor.js",
    "README.md",
    "media/visualizer.html",
    "schemas/jsonsharp.schema.json",
    "snippets/jui.code-snippets",
]

with zipfile.ZipFile(OUT_VSIX, "w", zipfile.ZIP_DEFLATED) as zf:
    zf.writestr("[Content_Types].xml", CONTENT_TYPES_XML)
    zf.writestr("extension.vsixmanifest", MANIFEST_XML)
    for rel in INCLUDE_FILES:
        src = EXT_DIR / rel
        if not src.exists():
            print(f"Missing required extension file: {src}", file=sys.stderr)
            sys.exit(1)
        zf.write(src, f"extension/{rel}")

print(str(OUT_VSIX))
