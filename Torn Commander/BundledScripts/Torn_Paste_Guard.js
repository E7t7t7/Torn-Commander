// Block paste and scripted text writes. A player can click a numbered puzzle
// slot suggestion to enter its one visible character.
(() => {
  const host = String(location.hostname || '').toLowerCase();
  if (host !== 'torn.com' && host !== 'www.torn.com' && !host.endsWith('.torn.com')) return;
  if (window.__tcGamePasteGuard && Number(window.__tcGamePasteGuard.version) >= 2) return;

  const state = { version: 3, blocked: 0 };
  try { Object.defineProperty(window, '__tcGamePasteGuard', { value: state, configurable: false, writable: false }); }
  catch { window.__tcGamePasteGuard = state; }
  const noteBlocked = () => { state.blocked++; };
  const deny = event => {
    noteBlocked();
    try { event.preventDefault(); } catch {}
    try { event.stopImmediatePropagation(); } catch {}
    try { event.stopPropagation(); } catch {}
    return false;
  };
  const hasText = value => value != null && String(value).length > 0;
  const elementFor = node => node?.nodeType === 1 ? node : node?.parentElement || null;
  const isEditable = node => {
    let el = elementFor(node);
    for (let depth = 0; el && depth < 12; depth++, el = el.parentElement) {
      const tag = String(el.tagName || '').toUpperCase();
      if (tag === 'TEXTAREA') return true;
      if (tag === 'INPUT') {
        const type = String(el.type || el.getAttribute?.('type') || 'text').toLowerCase();
        if (!['button', 'submit', 'reset', 'checkbox', 'radio', 'file', 'image', 'range', 'color', 'hidden'].includes(type)) return true;
      }
      const editable = el.getAttribute?.('contenteditable');
      if (el.isContentEditable || editable != null && String(editable).toLowerCase() !== 'false') return true;
      if (String(el.getAttribute?.('role') || '').toLowerCase() === 'textbox') return true;
    }
    return false;
  };
  const formFor = node => {
    let el = elementFor(node);
    for (let depth = 0; el && depth < 12; depth++, el = el.parentElement) {
      if (String(el.tagName || '').toUpperCase() === 'FORM') return el;
      if (el.form) return el.form;
    }
    return null;
  };
  const hasEditableField = form => {
    try { return !!form?.querySelectorAll && [...form.querySelectorAll('input,textarea,[contenteditable],[role="textbox"]')].some(isEditable); }
    catch { return false; }
  };
  const controlFor = node => {
    let el = elementFor(node);
    for (let depth = 0; el && depth < 8; depth++, el = el.parentElement) {
      const tag = String(el.tagName || '').toUpperCase();
      if (tag === 'BUTTON' || tag === 'INPUT' && ['submit', 'image'].includes(String(el.type || '').toLowerCase()) || String(el.getAttribute?.('role') || '').toLowerCase() === 'button') return el;
    }
    return null;
  };
  const isSubmitControl = control => {
    if (!control) return false;
    const tag = String(control.tagName || '').toUpperCase();
    const type = String(control.type || control.getAttribute?.('type') || '').toLowerCase();
    if (tag === 'BUTTON' && (type === '' || type === 'submit') || tag === 'INPUT' && ['submit', 'image'].includes(type)) return true;
    const label = [control.getAttribute?.('aria-label'), control.getAttribute?.('title'), control.textContent, control.value].filter(Boolean).join(' ').replace(/\s+/g, ' ').trim();
    return /\b(send|send message|submit|reply|post)\b/i.test(label);
  };

  const submitFromTrustedClick = new WeakSet();
  const puzzleClicks = new WeakSet();
  const permissionKey = '__NATIVE_PUZZLE_KEY__';
  let puzzleEntryEnabled = false;
  Object.defineProperty(state, 'puzzleEntryEnabled', {get: () => puzzleEntryEnabled});
  Object.defineProperty(state, 'setPuzzleEntry', {value(key, enable) {
    if (enable === false) { puzzleEntryEnabled = false; return true; }
    if (enable !== true || key !== permissionKey || !/^[0-9a-f]{32}$/.test(permissionKey)) return false;
    puzzleEntryEnabled = true;
    return true;
  }});
  const inputValueSetter = globalThis.HTMLInputElement &&
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
  // Only a physical click on the job's letter button can consume this capability.
  // Derive the character from the current puzzle. Callers cannot supply text.
  Object.defineProperty(state, 'enterPuzzleLetter', {value(event, field) {
    if (!puzzleEntryEnabled || !puzzleClicks.delete(event) || !inputValueSetter ||
        event.currentTarget !== event.target || event.eventPhase !== Event.AT_TARGET ||
        document.hidden || window.top !== window || location.protocol !== 'https:' ||
        !['www.torn.com','torn.com'].includes(host) || location.pathname !== '/page.php' ||
        new URLSearchParams(location.search).get('sid') !== 'crimes' || location.hash !== '#/cracking') return false;
    const button = event.target;
    const match = /^Enter ([A-Z0-9_.]) in slot ([1-9]|1[0-6])$/.exec(button.textContent);
    const card = button.closest('[class*="crimeOptionWrapper"],[class*="virtualItem__"],article');
    if (!match || !card?.closest('.crime-root,#react-root') || !card.isConnected ||
        !(field instanceof HTMLInputElement) || field.type !== 'text' ||
        field !== document.activeElement || field.disabled || field.readOnly || field.value !== '' ||
        !card.contains(field) || !field.getClientRects().length ||
        field.closest('[contenteditable="true"],[role="log"],[id*="chat" i],[class*="chat" i]')) return false;
    const index = Number(match[2]) - 1;
    const slots = [...card.querySelectorAll('[class*="charSlot__"]:not([class*="charSlotDummy"])')];
    const slot = slots[index];
    const label = field.getAttribute('aria-label') || field.getAttribute('title') || slot?.getAttribute('aria-label') || '';
    const number = /^Slot (\d+)(?: of \d+)?(?:,|$)/i.exec(label.trim());
    if (slots.length && (!slot || !slot.contains(field))) return false;
    if (number ? Number(number[1]) !== index + 1 : !slot) return false;
    if (/encrypt|layer/i.test(label) && !/no encryption/i.test(label)) return false;
    const panel = card.querySelector('.__crackhelp_panel');
    if (!panel || !panel.getClientRects().length) return false;
    const length = panel.dataset.pattern?.length;
    if (!length || (slots.length && slots.length !== length)) return false;
    const words = new Set([...panel.querySelectorAll('span')].filter(s=>!s.children.length &&
      s.getClientRects().length && getComputedStyle(s).visibility !== 'hidden')
      .map(s=>s.textContent.trim().toUpperCase()).filter(w=>w.length===length && /^[A-Z0-9_.]+$/.test(w)));
    if (words.size !== 1 || [...words][0][index] !== match[1]) return false;
    inputValueSetter.call(field, match[1]);
    field.dispatchEvent(new InputEvent('input', {bubbles:true, composed:true, inputType:'insertText', data:match[1]}));
    return true;
  }});
  const clickHandler = event => {
    const control = controlFor(event.target);
    if (puzzleEntryEnabled && event.isTrusted && event.target === control && control?.matches('div[data-commander-letter] > button[type="button"]'))
      puzzleClicks.add(event);
    const form = formFor(control || event.target);
    if (!event.isTrusted && form && hasEditableField(form) && isSubmitControl(control)) deny(event);
    if (event.isTrusted && form && isSubmitControl(control)) {
      submitFromTrustedClick.add(form);
      setTimeout(() => submitFromTrustedClick.delete(form), 0);
    }
  };
  document.addEventListener('click', clickHandler, true);
  document.addEventListener('submit', event => {
    if (!event.isTrusted && hasEditableField(event.target) && !submitFromTrustedClick.has(event.target)) deny(event);
  }, true);

  const keyHandler = event => {
    const key = String(event.key || '').toLowerCase();
    if ((event.ctrlKey || event.metaKey) && (key === 'v' || event.keyCode === 86)
        || event.shiftKey && (key === 'insert' || event.keyCode === 45)) { deny(event); return; }
    if (event.isTrusted === false && isEditable(event.target) && (key.length === 1 || key === 'enter')) deny(event);
  };
  const inputHandler = event => {
    const kind = String(event.inputType || '').toLowerCase();
    if (kind === 'insertfrompaste' || kind === 'insertfromdrop') { deny(event); return; }
    if (event.isTrusted === false && isEditable(event.target) && kind.startsWith('insert')) deny(event);
  };
  for (const target of [window, document]) {
    target.addEventListener('keydown', keyHandler, true);
    target.addEventListener('paste', deny, true);
    target.addEventListener('drop', deny, true);
    target.addEventListener('beforeinput', inputHandler, true);
  }

  const patchSetter = (prototype, property) => {
    if (!prototype) return;
    const descriptor = Object.getOwnPropertyDescriptor(prototype, property);
    if (!descriptor?.set || descriptor.configurable === false) return;
    try {
      Object.defineProperty(prototype, property, {
        configurable: false, enumerable: descriptor.enumerable, get: descriptor.get,
        set(value) {
          const previous = descriptor.get ? descriptor.get.call(this) : undefined;
          if (isEditable(this) && hasText(value) && String(value) !== String(previous ?? '')) { noteBlocked(); return; }
          return descriptor.set.call(this, value);
        }
      });
    } catch {}
  };
  patchSetter(globalThis.HTMLInputElement?.prototype, 'value');
  patchSetter(globalThis.HTMLInputElement?.prototype, 'defaultValue');
  patchSetter(globalThis.HTMLTextAreaElement?.prototype, 'value');
  patchSetter(globalThis.HTMLTextAreaElement?.prototype, 'defaultValue');

  const patchEditableSetter = (prototype, property) => {
    if (!prototype) return;
    const descriptor = Object.getOwnPropertyDescriptor(prototype, property);
    if (!descriptor?.set || descriptor.configurable === false) return;
    try {
      Object.defineProperty(prototype, property, {
        configurable: false, enumerable: descriptor.enumerable, get: descriptor.get,
        set(value) {
          if (isEditable(this) && hasText(value)) { noteBlocked(); return; }
          return descriptor.set.call(this, value);
        }
      });
    } catch {}
  };
  patchEditableSetter(globalThis.Node?.prototype, 'textContent');
  patchEditableSetter(globalThis.Element?.prototype, 'innerHTML');
  patchEditableSetter(globalThis.HTMLElement?.prototype, 'innerText');

  const patchMethod = (prototype, name, shouldBlock) => {
    if (!prototype || typeof prototype[name] !== 'function') return;
    const original = prototype[name];
    try {
      Object.defineProperty(prototype, name, {
        configurable: false, writable: false,
        value: function (...args) {
          if (shouldBlock.call(this, args)) { noteBlocked(); return false; }
          return original.apply(this, args);
        }
      });
    } catch {}
  };
  patchMethod(globalThis.HTMLInputElement?.prototype, 'setRangeText', function (args) { return isEditable(this) && hasText(args[0]); });
  patchMethod(globalThis.Element?.prototype, 'setAttribute', function (args) {
    return String(args[0] || '').toLowerCase() === 'value' && isEditable(this) && hasText(args[1]);
  });
  patchMethod(globalThis.Element?.prototype, 'insertAdjacentText', function (args) { return isEditable(this) && hasText(args[1]); });
  patchMethod(globalThis.Element?.prototype, 'insertAdjacentHTML', function (args) { return isEditable(this) && hasText(args[1]); });
  const textNodeWouldEnter = node => {
    try { return !!node && (node.nodeType === 3 ? hasText(node.data) : node.nodeType === 1 && hasText(node.textContent)); }
    catch { return false; }
  };
  for (const method of ['appendChild', 'insertBefore', 'replaceChild']) {
    patchMethod(globalThis.Node?.prototype, method, function (args) { return isEditable(this) && textNodeWouldEnter(args[0]); });
  }
  patchMethod(globalThis.Range?.prototype, 'insertNode', function (args) { return isEditable(this.startContainer) && textNodeWouldEnter(args[0]); });
  patchMethod(globalThis.CharacterData?.prototype, 'appendData', function (args) { return isEditable(this.parentElement) && hasText(args[0]); });
  patchMethod(globalThis.CharacterData?.prototype, 'insertData', function (args) { return isEditable(this.parentElement) && hasText(args[1]); });
  patchMethod(globalThis.CharacterData?.prototype, 'replaceData', function (args) { return isEditable(this.parentElement) && hasText(args[2]); });

  patchMethod(globalThis.Document?.prototype, 'execCommand', function (args) {
    const command = String(args[0] || '').toLowerCase();
    return command === 'paste' || ['inserttext', 'inserthtml'].includes(command) && isEditable(this.activeElement);
  });
  for (const name of ['submit', 'requestSubmit']) {
    patchMethod(globalThis.HTMLFormElement?.prototype, name, function () {
      return hasEditableField(this) && !submitFromTrustedClick.has(this);
    });
  }
  try {
    const clipboard = navigator.clipboard;
    const deniedRead = () => Promise.reject(new DOMException('Clipboard access for paste is disabled in Torn Commander.', 'NotAllowedError'));
    for (const holder of [clipboard, Object.getPrototypeOf(clipboard)]) {
      if (!holder) continue;
      for (const method of ['read', 'readText']) {
        try { Object.defineProperty(holder, method, { configurable: false, writable: false, value: deniedRead }); } catch {}
      }
    }
  } catch {}
})();
