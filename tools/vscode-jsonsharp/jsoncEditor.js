// @ts-check
'use strict';

/**
 * Surgical, comment-preserving JSONC editor for Two-Way Visual Editing in VS Code.
 * Supports property edits, inserting child widgets, deleting nodes, and moving siblings up/down
 * while preserving surrounding formatting and comments (with native Ctrl+Z undo via WorkspaceEdit).
 */

function findMatchingBrace(text, openIndex) {
  let depth = 0;
  let inStr = false;
  let escaped = false;
  const openCh = text[openIndex];
  const closeCh = openCh === '{' ? '}' : ']';

  for (let i = openIndex; i < text.length; i++) {
    const c = text[i];
    const n = text[i + 1];
    if (inStr) {
      if (escaped) escaped = false;
      else if (c === '\\') escaped = true;
      else if (c === '"') inStr = false;
      continue;
    }
    if (c === '/' && n === '/') {
      while (i < text.length && text[i] !== '\n') i++;
      continue;
    }
    if (c === '/' && n === '*') {
      i += 2;
      while (i < text.length && !(text[i] === '*' && text[i + 1] === '/')) i++;
      i++;
      continue;
    }
    if (c === '"') { inStr = true; continue; }
    if (c === openCh) depth++;
    else if (c === closeCh) {
      depth--;
      if (depth === 0) return i;
    }
  }
  return -1;
}

function skipWsAndComments(text, i, end) {
  while (i < end) {
    const c = text[i];
    const n = text[i + 1];
    if (/\s/.test(c)) { i++; continue; }
    if (c === '/' && n === '/') {
      while (i < end && text[i] !== '\n') i++;
      continue;
    }
    if (c === '/' && n === '*') {
      i += 2;
      while (i + 1 < end && !(text[i] === '*' && text[i + 1] === '/')) i++;
      i += 2;
      continue;
    }
    break;
  }
  return i;
}

function parseDirectProperties(text, objStart, objEnd) {
  const props = [];
  let i = skipWsAndComments(text, objStart + 1, objEnd);

  while (i < objEnd) {
    if (text[i] !== '"') break;
    let keyEnd = i + 1;
    let esc = false;
    while (keyEnd < objEnd) {
      if (esc) esc = false;
      else if (text[keyEnd] === '\\') esc = true;
      else if (text[keyEnd] === '"') break;
      keyEnd++;
    }
    const key = text.slice(i + 1, keyEnd);
    let colon = skipWsAndComments(text, keyEnd + 1, objEnd);
    if (text[colon] !== ':') break;

    const valStart = skipWsAndComments(text, colon + 1, objEnd);
    let valEnd = valStart;

    if (text[valStart] === '{' || text[valStart] === '[') {
      const m = findMatchingBrace(text, valStart);
      if (m < 0) break;
      valEnd = m + 1;
    } else if (text[valStart] === '"') {
      valEnd = valStart + 1;
      let vEsc = false;
      while (valEnd < objEnd) {
        if (vEsc) vEsc = false;
        else if (text[valEnd] === '\\') vEsc = true;
        else if (text[valEnd] === '"') { valEnd++; break; }
        valEnd++;
      }
    } else {
      while (valEnd < objEnd && !/[,}\]\r\n/]/.test(text[valEnd])) valEnd++;
      while (valEnd > valStart && /\s/.test(text[valEnd - 1])) valEnd--;
    }

    props.push({ key, keyStart: i, valStart, valEnd });
    i = skipWsAndComments(text, valEnd, objEnd);
    if (text[i] === ',') i = skipWsAndComments(text, i + 1, objEnd);
  }

  return props;
}

function parseArrayItems(text, arrStart, arrEnd) {
  const items = [];
  let i = skipWsAndComments(text, arrStart + 1, arrEnd);

  while (i < arrEnd) {
    const start = i;
    let end = start;
    if (text[start] === '{' || text[start] === '[') {
      const m = findMatchingBrace(text, start);
      if (m < 0) break;
      end = m + 1;
    } else if (text[start] === '"') {
      end = start + 1;
      let esc = false;
      while (end < arrEnd) {
        if (esc) esc = false;
        else if (text[end] === '\\') esc = true;
        else if (text[end] === '"') { end++; break; }
        end++;
      }
    } else {
      while (end < arrEnd && !/[,\]\r\n/]/.test(text[end])) end++;
      while (end > start && /\s/.test(text[end - 1])) end--;
    }

    if (end > start) items.push({ start, end });
    i = skipWsAndComments(text, end, arrEnd);
    if (text[i] === ',') i = skipWsAndComments(text, i + 1, arrEnd);
    else break;
  }

  return items;
}

function findObjectAtLine(docText, sourceLine) {
  let lineOffset = 0;
  let curLine = 1;
  while (curLine < sourceLine && lineOffset < docText.length) {
    const nl = docText.indexOf('\n', lineOffset);
    if (nl < 0) return null;
    lineOffset = nl + 1;
    curLine++;
  }

  const lineEnd = docText.indexOf('\n', lineOffset);
  const searchEnd = lineEnd < 0 ? docText.length : lineEnd;
  const objStart = docText.indexOf('{', lineOffset);
  if (objStart < 0 || objStart > searchEnd) return null;

  const objEnd = findMatchingBrace(docText, objStart);
  if (objEnd < 0) return null;
  return { objStart, objEnd };
}

function findEnclosingArray(docText, targetStart) {
  const stack = [];
  let inStr = false;
  let escaped = false;

  for (let i = 0; i < targetStart; i++) {
    const c = docText[i];
    const n = docText[i + 1];
    if (inStr) {
      if (escaped) escaped = false;
      else if (c === '\\') escaped = true;
      else if (c === '"') inStr = false;
      continue;
    }
    if (c === '/' && n === '/') { while (i < targetStart && docText[i] !== '\n') i++; continue; }
    if (c === '/' && n === '*') {
      i += 2;
      while (i + 1 < targetStart && !(docText[i] === '*' && docText[i + 1] === '/')) i++;
      i++;
      continue;
    }
    if (c === '"') { inStr = true; continue; }
    if (c === '{' || c === '[') stack.push({ ch: c, pos: i });
    else if (c === '}' || c === ']') stack.pop();
  }

  if (stack.length === 0) return null;
  const top = stack[stack.length - 1];
  if (top.ch !== '[') return null;

  const arrEnd = findMatchingBrace(docText, top.pos);
  if (arrEnd < 0) return null;
  return { arrStart: top.pos, arrEnd };
}

function getLineIndent(text, pos) {
  const lineStart = text.lastIndexOf('\n', pos) + 1;
  const m = text.slice(lineStart, pos).match(/^[ \t]*/);
  return m ? m[0] : '';
}

function indentBlock(jsonStr, indent) {
  return jsonStr.split('\n').map((line, idx) => (idx === 0 ? line : indent + line)).join('\n');
}

function formatJsonValue(value, valueType) {
  const trimmed = String(value).trim();
  if (trimmed.startsWith('[') && trimmed.endsWith(']')) {
    return trimmed;
  }
  if (valueType === 'number') {
    const num = Number(trimmed);
    if (trimmed !== '' && !Number.isNaN(num)) return String(num);
  }
  return JSON.stringify(String(value));
}

function unquoteRaw(raw) {
  const t = raw.trim();
  if (t.length >= 2 && t[0] === '"' && t[t.length - 1] === '"') {
    try { return JSON.parse(t); } catch { return t.slice(1, -1); }
  }
  if (t.startsWith('[') && t.endsWith(']')) {
    return t.replace(/\s+/g, ' ').replace(/\[\s+/g, '[').replace(/\s+\]/g, ']');
  }
  return t;
}

function readNodeRawProps(docText, sourceLine) {
  const loc = findObjectAtLine(docText, sourceLine);
  if (!loc) return { root: {}, style: {} };
  const root = {};
  const style = {};
  const props = parseDirectProperties(docText, loc.objStart, loc.objEnd);
  for (const p of props) {
    if (p.key.toLowerCase() === 'style' && docText[p.valStart] === '{') {
      for (const sp of parseDirectProperties(docText, p.valStart, p.valEnd - 1)) {
        style[sp.key.toLowerCase()] = unquoteRaw(docText.slice(sp.valStart, sp.valEnd));
      }
    } else {
      root[p.key.toLowerCase()] = unquoteRaw(docText.slice(p.valStart, p.valEnd));
    }
  }
  return { root, style };
}

function removeFromObject(docText, objStart, objEnd, key) {
  const props = parseDirectProperties(docText, objStart, objEnd);
  const idx = props.findIndex((p) => p.key.toLowerCase() === key.toLowerCase());
  if (idx < 0) return null;

  const isSingleLine = !docText.slice(objStart, objEnd + 1).includes('\n');
  if (props.length === 1) {
    return { start: objStart + 1, end: objEnd, text: isSingleLine ? ' ' : '' };
  }

  if (idx < props.length - 1) {
    const afterVal = skipWsAndComments(docText, props[idx].valEnd, objEnd);
    let endCut = docText[afterVal] === ',' ? afterVal + 1 : props[idx].valEnd;
    if (!isSingleLine) {
      const curLineStart = docText.lastIndexOf('\n', props[idx].keyStart) + 1;
      const nextLineStart = docText.lastIndexOf('\n', props[idx + 1].keyStart) + 1;
      return { start: curLineStart, end: nextLineStart, text: '' };
    }
    while (endCut < objEnd && docText[endCut] === ' ') endCut++;
    return { start: props[idx].keyStart, end: endCut, text: '' };
  }

  const prevEnd = props[idx - 1].valEnd;
  const afterLast = skipWsAndComments(docText, props[idx].valEnd, objEnd);
  const cutEnd = docText[afterLast] === ',' ? afterLast + 1 : props[idx].valEnd;
  return { start: prevEnd, end: cutEnd, text: '' };
}

function computeRemovePropertyEdit(docText, sourceLine, propGroup, key) {
  const loc = findObjectAtLine(docText, sourceLine);
  if (!loc) return null;
  const { objStart, objEnd } = loc;
  const rootProps = parseDirectProperties(docText, objStart, objEnd);

  if (propGroup === 'style') {
    const styleProp = rootProps.find((p) => p.key.toLowerCase() === 'style');
    if (!styleProp || docText[styleProp.valStart] !== '{') return null;
    return removeFromObject(docText, styleProp.valStart, styleProp.valEnd - 1, key);
  }
  return removeFromObject(docText, objStart, objEnd, key);
}

function computeJsoncEdit(docText, sourceLine, propGroup, key, value, valueType) {
  const loc = findObjectAtLine(docText, sourceLine);
  if (!loc) return null;
  const { objStart, objEnd } = loc;

  const formattedVal = formatJsonValue(value, valueType);
  const rootProps = parseDirectProperties(docText, objStart, objEnd);

  if (propGroup === 'style') {
    const styleProp = rootProps.find((p) => p.key.toLowerCase() === 'style');
    if (styleProp && docText[styleProp.valStart] === '{') {
      return editInsideObject(docText, styleProp.valStart, styleProp.valEnd - 1, key, formattedVal);
    }
    return insertPropertyIntoObject(docText, objStart, objEnd, rootProps, 'style', `{ "${key}": ${formattedVal} }`);
  }

  return editInsideObject(docText, objStart, objEnd, key, formattedVal);
}

function computeInsertChildEdit(docText, containerSourceLine, widgetObj) {
  const loc = findObjectAtLine(docText, containerSourceLine || 1);
  if (!loc) return null;
  const { objStart, objEnd } = loc;

  const rootProps = parseDirectProperties(docText, objStart, objEnd);
  const childrenProp = rootProps.find((p) => p.key.toLowerCase() === 'children');
  const rawWidget = JSON.stringify(widgetObj, null, 2);

  if (childrenProp && docText[childrenProp.valStart] === '[') {
    const arrStart = childrenProp.valStart;
    const arrEnd = childrenProp.valEnd - 1;
    const items = parseArrayItems(docText, arrStart, arrEnd);
    const arrIndent = getLineIndent(docText, childrenProp.keyStart);
    const itemIndent = items.length > 0
      ? getLineIndent(docText, items[items.length - 1].start)
      : arrIndent + '  ';

    const formatted = indentBlock(rawWidget, itemIndent);

    if (items.length === 0) {
      return {
        start: arrStart + 1,
        end: arrEnd,
        text: `\n${itemIndent}${formatted}\n${arrIndent}`
      };
    }

    const last = items[items.length - 1];
    const afterLast = skipWsAndComments(docText, last.end, arrEnd);
    const hasComma = docText[afterLast] === ',';
    const insertPos = hasComma ? afterLast + 1 : last.end;
    const prefix = hasComma ? '' : ',';
    return {
      start: insertPos,
      end: insertPos,
      text: `${prefix}\n${itemIndent}${formatted}`
    };
  }

  // Container has no "children" array yet — insert one
  const propIndent = rootProps.length > 0
    ? getLineIndent(docText, rootProps[rootProps.length - 1].keyStart)
    : getLineIndent(docText, objStart) + '  ';
  const itemIndent = propIndent + '  ';
  const formatted = indentBlock(rawWidget, itemIndent);
  const arrayLiteral = `[\n${itemIndent}${formatted}\n${propIndent}]`;
  return insertPropertyIntoObject(docText, objStart, objEnd, rootProps, 'children', arrayLiteral);
}

function computeDeleteNodeEdit(docText, nodeSourceLine) {
  const loc = findObjectAtLine(docText, nodeSourceLine);
  if (!loc) return null;
  const { objStart } = loc;

  const arr = findEnclosingArray(docText, objStart);
  if (!arr) return null; // Never delete root element

  const items = parseArrayItems(docText, arr.arrStart, arr.arrEnd);
  const idx = items.findIndex((it) => it.start === objStart);
  if (idx < 0) return null;

  if (items.length === 1) {
    return { start: arr.arrStart + 1, end: arr.arrEnd, text: '' };
  }

  if (idx < items.length - 1) {
    // Delete from this item's line start up to the next item's line start
    const curLineStart = docText.lastIndexOf('\n', items[idx].start) + 1;
    const nextLineStart = docText.lastIndexOf('\n', items[idx + 1].start) + 1;
    return { start: curLineStart, end: nextLineStart, text: '' };
  }

  // Last item in array: cut from end of previous item (including separating comma) to end of this item
  const prevEnd = items[idx - 1].end;
  const afterCur = skipWsAndComments(docText, items[idx].end, arr.arrEnd);
  const endCut = docText[afterCur] === ',' ? afterCur + 1 : items[idx].end;
  return { start: prevEnd, end: endCut, text: '' };
}

function computeMoveNodeEdit(docText, nodeSourceLine, direction) {
  const loc = findObjectAtLine(docText, nodeSourceLine);
  if (!loc) return null;
  const { objStart } = loc;

  const arr = findEnclosingArray(docText, objStart);
  if (!arr) return null;

  const items = parseArrayItems(docText, arr.arrStart, arr.arrEnd);
  const idx = items.findIndex((it) => it.start === objStart);
  const targetIdx = idx + (direction < 0 ? -1 : 1);
  if (idx < 0 || targetIdx < 0 || targetIdx >= items.length) return null;

  const first = items[Math.min(idx, targetIdx)];
  const second = items[Math.max(idx, targetIdx)];

  const firstText = docText.slice(first.start, first.end);
  const betweenText = docText.slice(first.end, second.start);
  const secondText = docText.slice(second.start, second.end);

  return {
    start: first.start,
    end: second.end,
    text: secondText + betweenText + firstText
  };
}

function editInsideObject(docText, objStart, objEnd, key, formattedVal) {
  const props = parseDirectProperties(docText, objStart, objEnd);
  const existing = props.find((p) => p.key.toLowerCase() === key.toLowerCase());
  if (existing) {
    return { start: existing.valStart, end: existing.valEnd, text: formattedVal };
  }
  return insertPropertyIntoObject(docText, objStart, objEnd, props, key, formattedVal);
}

function insertPropertyIntoObject(docText, objStart, objEnd, props, key, formattedVal) {
  const objText = docText.slice(objStart, objEnd + 1);
  const isSingleLine = !objText.includes('\n');

  if (props.length === 0) {
    if (isSingleLine) {
      return { start: objStart + 1, end: objEnd, text: ` "${key}": ${formattedVal} ` };
    }
    const baseIndent = getLineIndent(docText, objStart);
    const childIndent = baseIndent + '  ';
    return { start: objStart + 1, end: objEnd, text: `\n${childIndent}"${key}": ${formattedVal}\n${baseIndent}` };
  }

  const last = props[props.length - 1];
  if (isSingleLine) {
    return { start: last.valEnd, end: last.valEnd, text: `, "${key}": ${formattedVal}` };
  }

  const propIndent = getLineIndent(docText, last.keyStart);
  const afterLast = skipWsAndComments(docText, last.valEnd, objEnd);
  const hasComma = docText[afterLast] === ',';
  const insertPos = hasComma ? afterLast + 1 : last.valEnd;
  const prefix = hasComma ? '' : ',';
  return {
    start: insertPos,
    end: insertPos,
    text: `${prefix}\n${propIndent}"${key}": ${formattedVal}`
  };
}

module.exports = {
  computeJsoncEdit,
  computeRemovePropertyEdit,
  readNodeRawProps,
  computeInsertChildEdit,
  computeDeleteNodeEdit,
  computeMoveNodeEdit
};
