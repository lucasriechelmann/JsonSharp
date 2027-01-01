#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Remove any old manual symlinks so VS Code installs the VSIX cleanly
for OLD_LINK in "$HOME/.vscode/extensions/jsonsharp.vscode-jsonsharp-"*; do
  if [ -L "$OLD_LINK" ]; then
    rm -f "$OLD_LINK"
  fi
done

VSIX_PATH="$(python3 "$SCRIPT_DIR/package-vsix.py")"
echo "Packaged VSIX: $VSIX_PATH"

code --install-extension "$VSIX_PATH" --force
echo ""
echo "Done! Reload VS Code (Ctrl+Shift+P -> Developer: Reload Window),"
echo "open samples/JsonSharp.Demo/Views/app.jui.json, and click the preview icon in the top-right editor bar!"
