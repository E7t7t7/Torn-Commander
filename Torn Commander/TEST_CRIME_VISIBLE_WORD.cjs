const assert = require('node:assert/strict');
const path = require('node:path');
const {chromium} = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');

(async () => {
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    await page.route('**/*', r=>r.fulfill({contentType:'text/html',body:`
      <script uid="123" name="Fixture"></script><main class="crime-root"><article>
      <h3>Neighbor</h3><input aria-label="Slot 1 of 6, no encryption">
      <input aria-label="Slot 2, no encryption"><input aria-label="Slot 3, no encryption">
      <input aria-label="Slot 4, no encryption"><div role="group" aria-label="E, Slot 5"></div>
      <div role="group" aria-label="R, Slot 6 of 6"></div>
      <div class="__crackhelp_panel" data-pattern="....ER"><div><span>AB_CER</span></div></div>
      <button aria-label="Brute force, 7 nerve">Brute force</button></article></main>`}));
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    await page.addScriptTag({path:path.join(__dirname,'BundledScripts','Torn_Crime_Loop.js')});
    const scan=()=>page.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture').choices[0]);
    let choice=await scan();
    assert.equal(choice.length,6,'Include both revealed and editable slots');
    assert.equal(choice.known,2);
    assert.equal(choice.suggestion,'AB_CER','Read the same dictionary alphabet as the helper');
    await page.locator('input').first().fill('A');
    choice=await scan();
    assert.equal(choice.suggestion,'AB_CER','The helper indexes revealed text but Torn also shows typed letters');
    const helperSpans=page.locator('.__crackhelp_panel span');
    await helperSpans.evaluate(el=>el.insertAdjacentHTML('afterend','<span>XY_ZER</span>'));
    assert.equal((await scan()).suggestion,'','Never infer uniqueness by filtering a truncated shortlist');
    await helperSpans.last().evaluate(el=>el.remove());
    await page.locator('input').first().fill('X');
    assert.equal((await scan()).suggestion,'','Conflicting typed character must block submission');
    await page.locator('input').first().fill('A');
    await page.locator('input').nth(1).evaluate(el=>el.remove());
    const incomplete=await scan();
    assert.equal(incomplete.helperPending,true,'Do not plan brute force from incomplete slot numbering');
    console.log('PASS: real slot labels, partial input, punctuation, ambiguous list and missing slot.');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
