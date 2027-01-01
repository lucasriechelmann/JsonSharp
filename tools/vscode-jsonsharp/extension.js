// @ts-check
'use strict';

const vscode = require('vscode');
const cp = require('child_process');
const path = require('path');
const fs = require('fs');
const readline = require('readline');
const { registerIntelliSense } = require('./intellisense');
const {
  computeJsoncEdit,
  computeRemovePropertyEdit,
  readNodeRawProps,
  computeInsertChildEdit,
  computeDeleteNodeEdit,
  computeMoveNodeEdit
} = require('./jsoncEditor');

/**
 * Persistent NDJSON client communicating with tools/JsonSharp.PreviewHost (.NET 11 + SkiaSharp).
 */
class PreviewHostClient {
  constructor(outputChannel) {
    this.output = outputChannel;
    this.proc = null;
    this.rl = null;
    this.pending = new Map();
    this.reqSeq = 1;
  }

  resolveHostCommand(workspaceRoot) {
    const configPath = vscode.workspace.getConfiguration('jsonsharp').get('previewHostPath', '').trim();
    const candidates = [];

    if (configPath) {
      candidates.push(configPath);
    }

    const roots = [
      workspaceRoot,
      path.resolve(__dirname, '..'), // tools/
      path.resolve(__dirname, '..', '..') // repo root
    ].filter(Boolean);

    for (const root of roots) {
      // Prefer pre-built DLL for instant (<150ms) startup
      candidates.push(
        path.join(root, 'tools', 'JsonSharp.PreviewHost', 'bin', 'Debug', 'net11.0', 'JsonSharp.PreviewHost.dll'),
        path.join(root, 'tools', 'JsonSharp.PreviewHost', 'bin', 'Release', 'net11.0', 'JsonSharp.PreviewHost.dll'),
        path.join(root, 'JsonSharp.PreviewHost', 'bin', 'Debug', 'net11.0', 'JsonSharp.PreviewHost.dll'),
        path.join(root, 'tools', 'JsonSharp.PreviewHost', 'JsonSharp.PreviewHost.csproj'),
        path.join(root, 'JsonSharp.PreviewHost', 'JsonSharp.PreviewHost.csproj')
      );
    }

    // Fall back to the PreviewHost bundled inside the installed VSIX
    candidates.push(path.join(__dirname, 'preview-host', 'JsonSharp.PreviewHost.dll'));

    for (const candidate of candidates) {
      if (fs.existsSync(candidate)) {
        if (candidate.endsWith('.dll')) {
          return { cmd: 'dotnet', args: [candidate], cwd: path.dirname(candidate) };
        }
        if (candidate.endsWith('.csproj')) {
          return { cmd: 'dotnet', args: ['run', '--project', candidate], cwd: path.dirname(candidate) };
        }
        return { cmd: candidate, args: [], cwd: path.dirname(candidate) };
      }
    }

    return null;
  }

  ensureStarted(workspaceRoot) {
    if (this.proc && !this.proc.killed && this.proc.exitCode === null) {
      return true;
    }

    const resolved = this.resolveHostCommand(workspaceRoot);
    if (!resolved) {
      return false;
    }

    this.output.appendLine(`[JsonSharp] Starting PreviewHost: ${resolved.cmd} ${resolved.args.join(' ')}`);
    this.proc = cp.spawn(resolved.cmd, resolved.args, {
      cwd: resolved.cwd,
      stdio: ['pipe', 'pipe', 'pipe']
    });

    this.rl = readline.createInterface({ input: this.proc.stdout });
    this.rl.on('line', (line) => {
      if (!line.trim()) return;
      try {
        const res = JSON.parse(line);
        const key = res.requestId;
        if (key && this.pending.has(key)) {
          const { resolve } = this.pending.get(key);
          this.pending.delete(key);
          resolve(res);
        }
      } catch (err) {
        this.output.appendLine(`[JsonSharp] Non-JSON stdout: ${line}`);
      }
    });

    this.proc.stderr.on('data', (chunk) => {
      this.output.appendLine(`[PreviewHost stderr] ${chunk.toString()}`);
    });

    this.proc.on('exit', (code) => {
      this.output.appendLine(`[JsonSharp] PreviewHost exited with code ${code}`);
      for (const [, { reject }] of this.pending) {
        reject(new Error(`PreviewHost exited unexpectedly (code ${code}).`));
      }
      this.pending.clear();
      this.proc = null;
    });

    return true;
  }

  render(request, workspaceRoot) {
    return new Promise((resolve, reject) => {
      if (!this.ensureStarted(workspaceRoot)) {
        reject(new Error(
          'Could not locate JsonSharp.PreviewHost. Build the JsonSharp solution first (dotnet build) or configure "jsonsharp.previewHostPath".'
        ));
        return;
      }

      const requestId = String(this.reqSeq++);
      const payload = JSON.stringify({ ...request, requestId }) + '\n';

      const timer = setTimeout(() => {
        if (this.pending.has(requestId)) {
          this.pending.delete(requestId);
          reject(new Error('PreviewHost render timed out.'));
        }
      }, 15000);

      this.pending.set(requestId, {
        resolve: (res) => { clearTimeout(timer); resolve(res); },
        reject: (err) => { clearTimeout(timer); reject(err); }
      });

      this.proc.stdin.write(payload, 'utf8');
    });
  }

  dispose() {
    if (this.rl) {
      this.rl.close();
      this.rl = null;
    }
    if (this.proc && !this.proc.killed) {
      this.proc.kill();
    }
    this.proc = null;
    this.pending.clear();
  }
}

class VisualizerPanelManager {
  constructor(context, hostClient, output) {
    this.context = context;
    this.hostClient = hostClient;
    this.output = output;
    this.panel = null;
    this.currentDocUri = null;
    this.viewport = { width: 960, height: 720, scale: 1.0 };
    this.themePalette = 'dark';
    this.customMockState = null;
    this.debounceTimer = null;
    this.lastRenderSeq = 0;
  }

  async openForUri(uri) {
    const targetUri = uri || vscode.window.activeTextEditor?.document.uri;
    if (!targetUri || !targetUri.fsPath.toLowerCase().endsWith('.jui.json')) {
      vscode.window.showWarningMessage('Open a .jui.json file to launch the JsonSharp Live Visualizer.');
      return;
    }

    const doc = await vscode.workspace.openTextDocument(targetUri);
    this.currentDocUri = doc.uri;

    if (!this.panel) {
      this.panel = vscode.window.createWebviewPanel(
        'jsonsharpVisualizer',
        `Preview: ${path.basename(doc.fileName)}`,
        { viewColumn: vscode.ViewColumn.Beside, preserveFocus: true },
        {
          enableScripts: true,
          retainContextWhenHidden: true
        }
      );

      this.panel.webview.html = this.loadWebviewHtml();

      this.panel.onDidDispose(() => {
        this.panel = null;
      }, null, this.context.subscriptions);

      this.panel.webview.onDidReceiveMessage(async (msg) => {
        switch (msg.type) {
          case 'ready':
          case 'refresh':
            this.scheduleRender(0);
            break;
          case 'viewport':
            this.viewport = {
              width: Number(msg.width) || 960,
              height: Number(msg.height) || 720,
              scale: Number(msg.scale) || 1.0
            };
            this.scheduleRender(50);
            break;
          case 'mockState':
            this.customMockState = typeof msg.json === 'string' && msg.json.trim().length > 0
              ? msg.json
              : null;
            this.scheduleRender(80);
            break;
          case 'theme':
            this.themePalette = msg.palette === 'light' ? 'light' : 'dark';
            this.scheduleRender(30);
            break;
          case 'jumpToLine':
            await this.jumpToSourceLine(Number(msg.line));
            break;
          case 'editNodeProperty':
            await this.applyVisualPropertyEdit(msg);
            break;
          case 'insertWidget':
            await this.applyInsertWidget(msg);
            break;
          case 'deleteNode':
            await this.applyDeleteNode(Number(msg.sourceLine));
            break;
          case 'moveNode':
            await this.applyMoveNode(Number(msg.sourceLine), Number(msg.direction));
            break;
        }
      }, null, this.context.subscriptions);
    } else {
      this.panel.title = `Preview: ${path.basename(doc.fileName)}`;
      this.panel.reveal(vscode.ViewColumn.Beside, true);
    }

    this.customMockState = null;
    this.scheduleRender(0);
  }

  onDocumentChanged(doc) {
    if (!this.panel || !this.currentDocUri) return;
    const changedPath = doc.uri.fsPath;
    const currentPath = this.currentDocUri.fsPath;

    // Live-update when editing the active .jui.json OR sibling components / styles.json / theme.json / preview.json
    const lower = changedPath.toLowerCase();
    if (changedPath === currentPath ||
        lower.endsWith('.jui.json') ||
        lower.endsWith('.preview.json') ||
        lower.endsWith('styles.json') ||
        lower.endsWith('.styles.json') ||
        lower.endsWith('theme.json')) {
      this.scheduleRender(110);
    }
  }

  onActiveEditorChanged(editor) {
    if (!this.panel || !editor) return;
    if (editor.document.uri.fsPath.toLowerCase().endsWith('.jui.json')) {
      this.currentDocUri = editor.document.uri;
      this.customMockState = null;
      this.panel.title = `Preview: ${path.basename(editor.document.fileName)}`;
      this.scheduleRender(40);
    }
  }

  scheduleRender(delayMs) {
    if (this.debounceTimer) clearTimeout(this.debounceTimer);
    this.debounceTimer = setTimeout(() => this.renderNow(), delayMs);
  }

  async renderNow() {
    if (!this.panel || !this.currentDocUri) return;

    const seq = ++this.lastRenderSeq;
    let doc;
    try {
      doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    } catch {
      return;
    }

    const folder = vscode.workspace.getWorkspaceFolder(doc.uri);
    const workspaceRoot = folder?.uri.fsPath || path.dirname(doc.fileName);

    try {
      const response = await this.hostClient.render({
        markup: doc.getText(),
        filePath: doc.fileName,
        mockStateJson: this.customMockState,
        width: this.viewport.width,
        height: this.viewport.height,
        scale: this.viewport.scale,
        themePalette: this.themePalette
      }, workspaceRoot);

      if (seq !== this.lastRenderSeq || !this.panel) return;

      const rawPropsByLine = {};
      const docText = doc.getText();
      const collectRaw = (n) => {
        if (!n) return;
        if (n.sourceLine && !rawPropsByLine[n.sourceLine]) {
          rawPropsByLine[n.sourceLine] = readNodeRawProps(docText, n.sourceLine);
        }
        if (Array.isArray(n.children)) {
          for (const ch of n.children) collectRaw(ch);
        }
      };
      if (response && response.tree) collectRaw(response.tree);

      this.panel.webview.postMessage({
        type: 'renderResult',
        fileName: path.basename(doc.fileName),
        result: response,
        rawPropsByLine
      });
    } catch (err) {
      if (seq !== this.lastRenderSeq || !this.panel) return;
      this.panel.webview.postMessage({
        type: 'renderResult',
        fileName: path.basename(doc.fileName),
        result: {
          ok: false,
          error: err instanceof Error ? err.message : String(err)
        }
      });
    }
  }

  async applyVisualPropertyEdit(msg) {
    if (!this.currentDocUri || !msg || !Number.isFinite(Number(msg.sourceLine))) return;
    const doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    const propGroup = msg.propGroup === 'style' ? 'style' : 'root';
    const key = String(msg.key || '');
    const isEmpty = msg.value === null || msg.value === undefined || String(msg.value).trim() === '';
    const editSpec = isEmpty
      ? computeRemovePropertyEdit(doc.getText(), Number(msg.sourceLine), propGroup, key)
      : computeJsoncEdit(
          doc.getText(),
          Number(msg.sourceLine),
          propGroup,
          key,
          msg.value,
          msg.valueType === 'number' ? 'number' : 'string'
        );
    if (!editSpec) return;

    const wsEdit = new vscode.WorkspaceEdit();
    const range = new vscode.Range(doc.positionAt(editSpec.start), doc.positionAt(editSpec.end));
    wsEdit.replace(doc.uri, range, editSpec.text);
    await vscode.workspace.applyEdit(wsEdit);
  }

  async applyInsertWidget(msg) {
    if (!this.currentDocUri || !msg || !msg.widget) return;
    const doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    const editSpec = computeInsertChildEdit(
      doc.getText(),
      Number(msg.containerLine) || 1,
      msg.widget
    );
    if (!editSpec) return;

    const wsEdit = new vscode.WorkspaceEdit();
    const range = new vscode.Range(doc.positionAt(editSpec.start), doc.positionAt(editSpec.end));
    wsEdit.replace(doc.uri, range, editSpec.text);
    await vscode.workspace.applyEdit(wsEdit);
  }

  async applyDeleteNode(sourceLine) {
    if (!this.currentDocUri || !Number.isFinite(sourceLine)) return;
    const doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    const editSpec = computeDeleteNodeEdit(doc.getText(), sourceLine);
    if (!editSpec) {
      vscode.window.showInformationMessage('Cannot delete the root element.');
      return;
    }

    const wsEdit = new vscode.WorkspaceEdit();
    const range = new vscode.Range(doc.positionAt(editSpec.start), doc.positionAt(editSpec.end));
    wsEdit.replace(doc.uri, range, editSpec.text);
    await vscode.workspace.applyEdit(wsEdit);
  }

  async applyMoveNode(sourceLine, direction) {
    if (!this.currentDocUri || !Number.isFinite(sourceLine)) return;
    const doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    const editSpec = computeMoveNodeEdit(doc.getText(), sourceLine, direction);
    if (!editSpec) return;

    const wsEdit = new vscode.WorkspaceEdit();
    const range = new vscode.Range(doc.positionAt(editSpec.start), doc.positionAt(editSpec.end));
    wsEdit.replace(doc.uri, range, editSpec.text);
    await vscode.workspace.applyEdit(wsEdit);
  }

  async jumpToSourceLine(line) {
    if (!this.currentDocUri || !Number.isFinite(line) || line < 1) return;
    const doc = await vscode.workspace.openTextDocument(this.currentDocUri);
    const editor = await vscode.window.showTextDocument(doc, {
      viewColumn: vscode.ViewColumn.One,
      preserveFocus: false
    });
    const zeroLine = Math.min(Math.max(0, line - 1), doc.lineCount - 1);
    const lineRange = doc.lineAt(zeroLine).range;
    editor.selection = new vscode.Selection(lineRange.start, lineRange.end);
    editor.revealRange(lineRange, vscode.TextEditorRevealType.InCenter);
  }

  loadWebviewHtml() {
    const htmlPath = path.join(this.context.extensionPath, 'media', 'visualizer.html');
    return fs.readFileSync(htmlPath, 'utf8');
  }
}

function activate(context) {
  const output = vscode.window.createOutputChannel('JsonSharp Visualizer');
  const hostClient = new PreviewHostClient(output);
  const manager = new VisualizerPanelManager(context, hostClient, output);

  registerIntelliSense(context);

  context.subscriptions.push(
    output,
    { dispose: () => hostClient.dispose() },
    vscode.commands.registerCommand('jsonsharp.openVisualizer', (uri) => manager.openForUri(uri)),
    vscode.workspace.onDidChangeTextDocument((e) => manager.onDocumentChanged(e.document)),
    vscode.window.onDidChangeActiveTextEditor((ed) => manager.onActiveEditorChanged(ed))
  );
}

function deactivate() {}

module.exports = { activate, deactivate };
