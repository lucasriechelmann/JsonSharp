#!/usr/bin/env bash
set -euo pipefail

# JsonSharp One-Command App Packager
# Usage:
#   bash scripts/publish-app.sh                                     # NativeAOT stripped linux-x64 of JsonSharp.Demo
#   bash scripts/publish-app.sh --mode self-contained --rid win-x64 # Windows WinExe bundle (no console window)
#   bash scripts/publish-app.sh --project path/to/App.csproj --mode aot --archive

PROJECT="samples/JsonSharp.Demo/JsonSharp.Demo.csproj"
MODE="aot"
RID=""
OUT_DIR=""
ARCHIVE="false"
NO_RESTORE=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --project|-p) PROJECT="$2"; shift 2 ;;
    --mode|-m) MODE="$2"; shift 2 ;;
    --rid|-r) RID="$2"; shift 2 ;;
    --out|-o) OUT_DIR="$2"; shift 2 ;;
    --archive|-a) ARCHIVE="true"; shift ;;
    --no-restore) NO_RESTORE="--no-restore"; shift ;;
    --help|-h)
      echo "Usage: $0 [--project <csproj>] [--mode aot|self-contained|release] [--rid linux-x64|win-x64|osx-arm64] [--out <dir>] [--archive] [--no-restore]"
      exit 0 ;;
    *) echo "Unknown option: $1"; exit 1 ;;
  esac
done

APP_NAME="$(basename "$PROJECT" .csproj)"
if [[ -z "$RID" ]]; then
  case "$(uname -s)-$(uname -m)" in
    Linux-x86_64) RID="linux-x64" ;;
    Linux-aarch64) RID="linux-arm64" ;;
    Darwin-arm64) RID="osx-arm64" ;;
    Darwin-x86_64) RID="osx-x64" ;;
    *) RID="win-x64" ;;
  esac
fi

if [[ -z "$OUT_DIR" ]]; then
  OUT_DIR="artifacts/dist/${APP_NAME}-${MODE}-${RID}"
fi

rm -rf "$OUT_DIR"
EXTRA_PROPS=(-p:DebugType=none -p:DebugSymbols=false)
if [[ -n "$NO_RESTORE" ]]; then
  EXTRA_PROPS+=(--no-restore)
fi

if [[ "$RID" == win-* ]]; then
  EXTRA_PROPS+=(-p:OutputType=WinExe)
fi

echo "==> Packaging $APP_NAME ($MODE / $RID) -> $OUT_DIR"

case "$MODE" in
  aot)
    dotnet publish "$PROJECT" -c Release -r "$RID" -p:EnableAot=true -p:StripSymbols=true "${EXTRA_PROPS[@]}" -o "$OUT_DIR"
    rm -f "$OUT_DIR"/*.dbg "$OUT_DIR"/*.pdb
    ;;
  self-contained)
    dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true "${EXTRA_PROPS[@]}" -o "$OUT_DIR"
    rm -f "$OUT_DIR"/*.pdb
    ;;
  release)
    dotnet publish "$PROJECT" -c Release "${EXTRA_PROPS[@]}" -o "$OUT_DIR"
    rm -f "$OUT_DIR"/*.pdb
    ;;
  *)
    echo "Unsupported mode '$MODE'. Use: aot, self-contained, or release."
    exit 1 ;;
esac

echo "==> Package contents ($OUT_DIR):"
ls -lh "$OUT_DIR"

if [[ "$ARCHIVE" == "true" ]]; then
  mkdir -p artifacts/dist
  if [[ "$RID" == win-* ]]; then
    ARC_PATH="artifacts/dist/${APP_NAME}-${MODE}-${RID}.zip"
    (cd "$(dirname "$OUT_DIR")" && zip -qr "$(basename "$ARC_PATH")" "$(basename "$OUT_DIR")")
  else
    ARC_PATH="artifacts/dist/${APP_NAME}-${MODE}-${RID}.tar.gz"
    tar -czf "$ARC_PATH" -C "$(dirname "$OUT_DIR")" "$(basename "$OUT_DIR")"
  fi
  echo "==> Created distribution archive: $ARC_PATH ($(du -h "$ARC_PATH" | cut -f1))"
fi
