// Game WebViews never accept text from the system clipboard.
(() => {
  const host = String(location.hostname || '').toLowerCase();
  if (host !== 'torn.com' && host !== 'www.torn.com' && !host.endsWith('.torn.com')) return;
  if (window.__tcGamePasteGuard) return;
  window.__tcGamePasteGuard = true;
  const deny = event => {
    event.preventDefault();
    event.stopImmediatePropagation();
    event.stopPropagation();
    return false;
  };
  const keyHandler = event => {
    const key = String(event.key || '').toLowerCase();
    if ((event.ctrlKey || event.metaKey) && (key === 'v' || event.keyCode === 86)
        || event.shiftKey && (key === 'insert' || event.keyCode === 45)) deny(event);
  };
  for (const target of [window, document]) {
    target.addEventListener('keydown', keyHandler, true);
    target.addEventListener('paste', deny, true);
    target.addEventListener('drop', deny, true);
    target.addEventListener('beforeinput', event => {
      if (event.inputType === 'insertFromPaste' || event.inputType === 'insertFromDrop') deny(event);
    }, true);
  }
  try {
    const exec = Document.prototype.execCommand;
    if (exec) Document.prototype.execCommand = function (command, ...args) {
      if (String(command).toLowerCase() === 'paste') return false;
      return exec.call(this, command, ...args);
    };
  } catch {}
  try {
    const clipboard = navigator.clipboard;
    const deniedRead = () => Promise.reject(new DOMException('Clipboard paste is disabled in Torn Commander.', 'NotAllowedError'));
    for (const holder of [clipboard, Object.getPrototypeOf(clipboard)]) {
      if (!holder) continue;
      for (const method of ['read', 'readText']) {
        try { Object.defineProperty(holder, method, { configurable: true, writable: false, value: deniedRead }); } catch {}
      }
    }
  } catch {}
})();
