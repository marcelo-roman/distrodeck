'use strict';

const host = window.chrome.webview;
const views = new Map();
const cursors = { bar: 'bar', underscore: 'underline', doubleUnderscore: 'underline', vintage: 'underline', filledBox: 'block', emptyBox: 'block' };
const canvas = document.createElement('canvas').getContext('2d');
let selected = null;

const send = (type, fields) => host.postMessage({ type, ...fields });
const toBytes = text => Uint8Array.from(atob(text), character => character.charCodeAt(0));

const toFontFamily = look => [...look.fontFace.split(',').map(name => `"${name.trim().replace(/["\\]/g, '')}"`), 'monospace'].join(', ');

function toOptions(look) {
  const { purple, brightPurple, cursorColor, ...colors } = look.colors;
  return {
    fontFamily: toFontFamily(look),
    fontSize: look.fontPixels,
    fontWeight: look.fontWeight,
    fontWeightBold: look.boldIsThick ? Math.max(look.fontWeight, 700) : look.fontWeight,
    drawBoldTextInBrightColors: look.boldIsBright,
    cursorStyle: cursors[look.cursorShape] ?? 'bar',
    cursorBlink: look.cursorBlinks,
    scrollback: look.historyLines,
    ...(look.wordDelimiters && { wordSeparator: look.wordDelimiters }),
    theme: { ...colors, magenta: purple, brightMagenta: brightPurple, cursor: cursorColor, cursorAccent: colors.background, selectionForeground: pickReadable(colors.selectionBackground) },
  };
}

// Windows Terminal rounds the size of a cell to the nearest pixel of the screen. xterm.js rounds it down.
function sizeCell({ terminal, look, isDrawnByCard }) {
  canvas.font = `${look.fontWeight} ${look.fontPixels}px ${toFontFamily(look)}`;
  const { width, fontBoundingBoxAscent, fontBoundingBoxDescent } = canvas.measureText('0');
  const scale = window.devicePixelRatio;
  const natural = { width: isDrawnByCard ? Math.floor(width * scale) : width * scale, height: Math.ceil((fontBoundingBoxAscent + fontBoundingBoxDescent) * scale) };
  const wanted = { width: Math.round((toPixels(look.cellWidth, look.fontPixels) ?? width) * scale), height: Math.round((toPixels(look.cellHeight, look.fontPixels) ?? 0) * scale) };
  terminal.options.letterSpacing = Math.round(wanted.width - natural.width);
  terminal.options.lineHeight = Math.max(1, (wanted.height + 0.01) / natural.height);
}

function toPixels(size, fontPixels) {
  const [, number, unit] = /^\s*([\d.]+)\s*(px|pt|%)?\s*$/.exec(size ?? '') ?? [];
  if (!number) return null;
  return number * ({ px: 1, pt: 96 / 72, '%': fontPixels / 100 }[unit] ?? fontPixels);
}

function pickReadable(background) {
  const digits = background.length === 4 ? background.replace(/[^#]/g, '$&$&') : background;
  const [red, green, blue] = [1, 3, 5].map(start => parseInt(digits.slice(start, start + 2), 16));
  return red * 0.299 + green * 0.587 + blue * 0.114 > 128 ? '#000000' : '#ffffff';
}

function create(id) {
  const element = document.createElement('div');
  element.className = 'view';
  element.hidden = true;
  document.body.append(element);

  const terminal = new Terminal();
  const fit = new FitAddon.FitAddon();
  const search = new SearchAddon.SearchAddon();
  terminal.loadAddon(fit);
  terminal.loadAddon(search);
  terminal.loadAddon(new WebLinksAddon.WebLinksAddon((event, url) => { if (event.ctrlKey) send('link', { text: url }); }));
  terminal.onData(text => send('input', { id, text }));
  terminal.onResize(({ cols, rows }) => send('resize', { id, cols, rows }));
  terminal.attachCustomKeyEventHandler(event => event.type !== 'keydown' || !runKey(event, terminal));
  element.addEventListener('contextmenu', () => copyOrPaste(terminal));

  element.addEventListener('mouseup', () => { if (view.look?.copiesOnSelect && terminal.hasSelection()) send('copy', { text: terminal.getSelection() }); });

  const view = { element, terminal, fit, search, isOpen: false, isDrawnByCard: false, look: null };
  views.set(id, view);
  return view;
}

function open(view) {
  view.terminal.open(view.element);
  view.isOpen = true;
  // Draws lines, blocks and the separators of prompts by itself, like Windows Terminal, because most fonts do not have them.
  try {
    const graphics = new WebglAddon.WebglAddon();
    graphics.onContextLoss(() => {
      graphics.dispose();
      view.isDrawnByCard = false;
      fitSelected();
    });
    view.terminal.loadAddon(graphics);
    view.isDrawnByCard = true;
  } catch {
    // Without a graphics card, the browser draws the text.
  }
}

function runKey(event, terminal) {
  if (!event.ctrlKey || event.altKey) return false;
  const key = event.key.toLowerCase();
  const isCopy = key === 'c' && (event.shiftKey || terminal.hasSelection());
  if (isCopy) copy(terminal);
  else if (key === 'v') send('paste');
  else if (key === 'j') send('toggle');
  else if (key === 'f' && event.shiftKey) send('find');
  else return false;
  event.preventDefault();
  return true;
}

function copy(terminal) {
  if (terminal.hasSelection()) send('copy', { text: terminal.getSelection() });
  terminal.clearSelection();
}

function copyOrPaste(terminal) {
  if (terminal.hasSelection()) copy(terminal);
  else send('paste');
}

function readAll(terminal) {
  const buffer = terminal.buffer.active;
  const lines = [];
  for (let i = 0; i < buffer.length; i++) {
    const line = buffer.getLine(i);
    const text = line.translateToString(!buffer.getLine(i + 1)?.isWrapped);
    if (line.isWrapped && lines.length > 0) lines[lines.length - 1] += text;
    else lines.push(text);
  }
  return lines.join('\n').trimEnd() + '\n';
}

function fit(view) {
  if (view.look) sizeCell(view);
  view.fit.fit();
}

function fitSelected() {
  const view = views.get(selected);
  if (view?.isOpen && document.body.clientWidth > 0 && document.body.clientHeight > 0) fit(view);
}

const actions = {
  look: ({ id, look }) => {
    const view = views.get(id) ?? create(id);
    const { left, top, right, bottom } = look.padding;
    Object.assign(view.terminal.options, toOptions(look));
    view.look = look;
    view.element.style.inset = `${top}px ${right}px ${bottom}px ${left}px`;
    if (id !== selected) return;
    document.body.style.background = view.look?.colors.background ?? '';
    fitSelected();
  },
  select: ({ id }) => {
    selected = id;
    const view = views.get(id) ?? create(id);
    for (const other of views.values()) other.element.hidden = other !== view;
    document.body.style.background = view.look?.colors.background ?? '';
    if (!view.isOpen) open(view);
    fitSelected();
    view.terminal.focus();
  },
  write: ({ id, data, isReset }) => {
    const { terminal } = views.get(id) ?? create(id);
    if (isReset) terminal.reset();
    terminal.write(toBytes(data), () => send('written', { id }));
  },
  remove: ({ id }) => {
    const view = views.get(id);
    if (!view) return;
    view.terminal.dispose();
    view.element.remove();
    views.delete(id);
  },
  paste: ({ text }) => views.get(selected)?.terminal.paste(text),
  clear: () => views.get(selected)?.terminal.clear(),
  read: () => { if (views.has(selected)) send('text', { text: readAll(views.get(selected).terminal) }); },
  find: ({ text, isBackwards }) => {
    const search = views.get(selected)?.search;
    if (isBackwards) search?.findPrevious(text);
    else search?.findNext(text);
  },
};

host.addEventListener('message', event => actions[event.data.type]?.(event.data));
new ResizeObserver(fitSelected).observe(document.body);
send('ready');
