const fs = require('fs');
const vm = require('vm');
const assert = require('assert');
const source = fs.readFileSync(process.argv[2] || 'BundledScripts/Torn_Paste_Guard.js', 'utf8');
function target() {
  const handlers = new Map();
  return {
    addEventListener(name, fn) { const list = handlers.get(name) || []; list.push(fn); handlers.set(name, list); },
    dispatch(event) { event.preventDefault ||= () => { event.defaultPrevented = true; }; event.stopImmediatePropagation ||= () => {}; event.stopPropagation ||= () => {}; for (const fn of handlers.get(event.type) || []) fn(event); return event; }
  };
}
const win = target(), doc = target();
function FakeDocument() {}
FakeDocument.prototype.execCommand = command => command === 'copy';
const clipboard = {};
Object.setPrototypeOf(clipboard, { readText: () => Promise.resolve('secret'), read: () => Promise.resolve([]) });
const context = { window: win, document: doc, location: { hostname: 'www.torn.com' }, Document: FakeDocument, navigator: { clipboard }, DOMException, Promise };
vm.createContext(context);
vm.runInContext(source, context);
const blocked = doc.dispatch({ type: 'paste' });
assert(blocked.defaultPrevented, 'paste event was not cancelled');
const dropped = doc.dispatch({ type: 'drop' });
assert(dropped.defaultPrevented, 'drop text was not cancelled');
assert(doc.dispatch({ type: 'beforeinput', inputType: 'insertFromPaste' }).defaultPrevented, 'paste beforeinput was not cancelled');
assert(doc.dispatch({ type: 'beforeinput', inputType: 'insertText' }).defaultPrevented !== true, 'normal typing was blocked');
assert(doc.dispatch({ type: 'keydown', key: 'v', ctrlKey: true }).defaultPrevented, 'Ctrl+V was not cancelled');
assert(doc.dispatch({ type: 'keydown', key: 'v', metaKey: true }).defaultPrevented, 'Cmd+V was not cancelled');
assert(doc.dispatch({ type: 'keydown', key: 'Insert', shiftKey: true }).defaultPrevented, 'Shift+Insert was not cancelled');
assert.strictEqual(FakeDocument.prototype.execCommand('paste'), false, 'script paste command was not refused');
assert.strictEqual(FakeDocument.prototype.execCommand('copy'), true, 'copy command was unexpectedly blocked');
const otherWindow = target(), otherDocument = target();
vm.runInNewContext(source, { window: otherWindow, document: otherDocument, location: { hostname: 'chatgpt.com' }, Document: FakeDocument, navigator: { clipboard: {} }, DOMException, Promise });
assert.notStrictEqual(otherDocument.dispatch({ type: 'paste' }).defaultPrevented, true, 'external websites were blocked');
Promise.all([clipboard.readText().then(() => { throw new Error('readText remained available'); }, e => assert.strictEqual(e.name, 'NotAllowedError')), clipboard.read().then(() => { throw new Error('read remained available'); }, e => assert.strictEqual(e.name, 'NotAllowedError'))]).then(() => console.log('PASTE FIREWALL PASSED: paste/drop, keyboard shortcuts, beforeinput, execCommand and clipboard reads blocked; normal typing, copy and external browser tabs remain available.'));
