const assert = require('node:assert/strict');
const path = require('node:path');
const { chromium } = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');

(async () => {
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    await page.route('**/*', route => route.fulfill({contentType:'text/html', body:`
      <script uid="123" name="Fixture"></script><main class="crime-root"><article class="crimeOptionWrapper___test">
      <h3>Job</h3><div class="__crackhelp_panel" data-pattern="HA.."><div><span data-kind="msg">HARP</span></div></div>
      ${[...'HA..'].map(c=>'<div class="charSlot___test">'+(c==='.'?'<input maxlength="1">':c)+'</div>').join('')}
      <button aria-label="Brute force, 7 nerve">Brute force</button></article></main>`}));
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    await page.addScriptTag({path:path.join(__dirname,'BundledScripts','Torn_Crime_Loop.js')});
    const read = () => page.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture').choices[0]);
    const initial=await read();
    assert.equal(initial.action,'enter-and-crack','Visible word retained the message label');
    assert.equal(initial.suggestion,'HARP');
    await page.locator('span[data-kind]').evaluate(el=>{delete el.dataset.kind});
    assert.equal((await read()).suggestion,'HARP','Reused loading span has no kind attribute');
    const helperSpans=page.locator('.__crackhelp_panel span');
    await helperSpans.evaluate(el=>{el.textContent='(loading dictionary…)';});
    assert.equal((await read()).helperPending,true);
    assert.equal((await page.evaluate(()=>__tcCrimeLoop.start('blocked','cracking',123,'brute-force|Job #1','Fixture'))).notDispatched,true);
    await helperSpans.evaluate(el=>{el.textContent='HARP';el.insertAdjacentHTML('afterend','<span data-kind="sug">HARE</span>');});
    let choices=await read();
    assert.equal(choices.suggestion,'');
    await page.waitForTimeout(1400);
    choices=await read();
    assert.equal(choices.helperPending,false);
    assert.match(choices.helperNote,/2/);
    assert.deepEqual(choices.helperWords,['HARP','HARE']);
    assert.equal((await page.evaluate(key=>__tcCrimeLoop.start('choice','cracking',123,key,'Fixture','',true),choices.key)).notDispatched,true);
    await helperSpans.last().evaluate(el=>el.remove());
    await page.evaluate(()=>localStorage.setItem('crack_max_suggestions_size','1'));
    assert.equal((await read()).helperPending,true,'Capped single display mistaken for the only match');
    await page.evaluate(()=>localStorage.removeItem('crack_max_suggestions_size'));
    await page.locator('.__crackhelp_panel').evaluate(el=>{el.dataset.pattern='H...';});
    assert.equal((await read()).helperPending,true,'Older mask was allowed to spend nerve');
    await page.locator('.__crackhelp_panel').evaluate(el=>el.remove());
    assert.equal((await read()).helperPending,true,'A missing helper was treated as an empty result');
    console.log('PASS: visible words in reused spans, loading, multiple matches, stale mask and missing helper.');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
