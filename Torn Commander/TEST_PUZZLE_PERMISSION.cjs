// Simulate the native per-WebView opt-in on an offline browser fixture.
const fs = require('node:fs');
const path = require('node:path');
const {randomUUID} = require('node:crypto');
module.exports = async function installGuard(surface) {
  const key = randomUUID().replaceAll('-', '');
  const source = fs.readFileSync(path.join(__dirname,'BundledScripts','Torn_Paste_Guard.js'),'utf8');
  await surface.addInitScript({content:source.replace('__NATIVE_PUZZLE_KEY__',key)});
  return page => page.evaluate(key => window.__tcGamePasteGuard.setPuzzleEntry(key,true),key);
};
