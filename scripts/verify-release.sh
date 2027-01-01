#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

echo "==> [1/6] Debug build & unit tests"
dotnet build JsonSharp.slnx --no-restore -p:EnableWindowsTargeting=true
dotnet test JsonSharp.slnx --no-build -p:EnableWindowsTargeting=true

echo "==> [2/6] Release build"
dotnet build JsonSharp.slnx -c Release --no-restore -p:EnableWindowsTargeting=true

echo "==> [3/6] Pack NuGet packages -> artifacts/nupkg"
rm -rf artifacts/nupkg
dotnet pack JsonSharp.slnx -c Release --no-build -p:EnableWindowsTargeting=true -o artifacts/nupkg
ls -lh artifacts/nupkg

echo "==> [4/6] Regenerate JSON Schemas"
dotnet tools/JsonSharp.PreviewHost/bin/Debug/net11.0/JsonSharp.PreviewHost.dll --schema samples/JsonSharp.Demo/Views/jsonsharp.schema.json
dotnet tools/JsonSharp.PreviewHost/bin/Debug/net11.0/JsonSharp.PreviewHost.dll --schema tools/vscode-jsonsharp/schemas/jsonsharp.schema.json

echo "==> [5/6] Package VS Code .vsix"
python3 tools/vscode-jsonsharp/package-vsix.py

echo "==> [6/6] Headless PreviewHost render smoke test"
TMP_PNG="$(mktemp /tmp/jsonsharp-verify-XXXXXX.png)"
trap 'rm -f "$TMP_PNG"' EXIT
dotnet tools/JsonSharp.PreviewHost/bin/Debug/net11.0/JsonSharp.PreviewHost.dll \
  --render samples/JsonSharp.Demo/Views/app.jui.json \
  --out "$TMP_PNG" --width 1080 --height 740
test -s "$TMP_PNG"

echo "All JsonSharp v1.0 release checks passed!"
