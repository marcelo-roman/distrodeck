'use strict';

const host = window.chrome.webview;
const views = new Map();
const look = {
  fontFamily: '"CaskaydiaCove Nerd Font", "Cascadia Mono", Consolas, monospace',
  cursorBlink: true,
  theme: {
    cursor: '#ffffff', selectionBackground: '#3b6ea5',
    red: '#e0565b', green: '#3fb950', yellow: '#d2a53a', blue: '#4c9be8', magenta: '#b77fe0', cyan: '#3bb5c4', white: '#cccccc',
    brightBlack: '#8b949e', brightRed: '#ff7b80', brightGreen: '#6fdd8b', brightYellow: '#f2cc60', brightBlue: '#79c0ff', brightMagenta: '#d2a8ff', brightCyan: '#76e3ea', brightWhite: '#ffffff',
  },
};
let selected = null;
let settings = {};

const send = (type, fields) => host.postMessage({ type, ...fields });
const toBytes = text => Uint8Array.from(atob(text), character => character.charCodeAt(0));

function create(id) {
  const element = document.createElement('div');
  element.className = 'view';
  element.hidden = true;
  document.body.append(element);

  const terminal = new Terminal({ ...look, ...settings });
  const fit = new FitAddon.FitAddon();
  const search = new SearchAddon.SearchAddon();
  terminal.loadAddon(fit);
  terminal.loadAddon(search);
  terminal.loadAddon(new WebLinksAddon.WebLinksAddon((event, url) => { if (event.ctrlKey) send('link', { text: url }); }));
  terminal.onData(text => send('input', { id, text }));
  terminal.onResize(({ cols, rows }) => send('resize', { id, cols, rows }));
  terminal.attachCustomKeyEventHandler(event => event.type !== 'keydown' || !runKey(event, terminal));
  element.addEventListener('contextmenu', () => copyOrPaste(terminal));

  const view = { element, terminal, fit, search, isOpen: false };
  views.set(id, view);
  return view;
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

function fitSelected() {
  const view = views.get(selected);
  if (view?.isOpen && document.body.clientWidth > 0 && document.body.clientHeight > 0) view.fit.fit();
}

const actions = {
  settings: message => {
    settings = { fontSize: message.fontSize, scrollback: message.scrollback };
    Object.assign(look.theme, { background: message.background, black: message.background, foreground: message.foreground });
    document.body.style.background = message.background;
    for (const view of views.values()) Object.assign(view.terminal.options, settings);
    fitSelected();
  },
  select: ({ id }) => {
    selected = id;
    const view = views.get(id) ?? create(id);
    for (const other of views.values()) other.element.hidden = other !== view;
    if (!view.isOpen) view.terminal.open(view.element);
    view.isOpen = true;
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
