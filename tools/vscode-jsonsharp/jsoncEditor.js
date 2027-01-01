// @ts-check
'use strict';

/**
 * Surgical, comment-preserving JSONC editor for Two-Way Visual Editing in VS Code.
 * Finds the exact JSON object starting at a 1-based line number and updates or inserts
 * a direct property or nested "style" property while keeping formatting & comments intact.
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

function getLineIndent(text, pos) {
  const lineStart = text.lastIndexOf('\n', pos) + 1;
  const m = text.slice(lineStart, pos).match(/^[ \t]*/);
  return m ? m[0] : '';
}

function formatJsonValue(value, valueType) {
  if (valueType === 'number') {
    const num = Number(value);
    if (!Number.isNaN(num)) return String(num);
  }
  return JSON.stringify(String(value));
}

/**
 * Computes a single text replacement { start, end, text } to set a property on the
 * JSON object at 1-based `sourceLine`. Returns null if the object cannot be located.
 */
function computeJsoncEdit(docText, sourceLine, propGroup, key, value, valueType) {
  // Find byte offset of 1-based sourceLine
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

  const formattedVal = formatJsonValue(value, valueType);
  const rootProps = parseDirectProperties(docText, objStart, objEnd);

  if (propGroup === 'style') {
    const styleProp = rootProps.find((p) => p.key.toLowerCase() === 'style');
    if (styleProp && docText[styleProp.valStart] === '{') {
      return editInsideObject(docText, styleProp.valStart, styleProp.valEnd - 1, key, formattedVal);
    }
    // Insert a brand-new "style": { "key": val } property on the element
    return insertPropertyIntoObject(docText, objStart, objEnd, rootProps, 'style', `{ "${key}": ${formattedVal} }`);
  }

  return editInsideObject(docText, objStart, objEnd, key, formattedVal);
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
  // Check if there is already a trailing comma after last.valEnd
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

module.exports = { computeJsoncEdit };
