// Local browser regression. All URLs, including the native result, are intercepted.
const { chromium } = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');
const assert = require('node:assert/strict');
const path = require('node:path');

(async () => {
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    const enablePuzzle = await require('./TEST_PUZZLE_PERMISSION.cjs')(page);
    let clicks = 0;
    await page.route('**/*', async route => {
      if (new URL(route.request().url()).searchParams.get('sid') === 'crimesData') {
        clicks++;
        return route.fulfill({json:{DB:{ID:1,user:{nerve:417},outcome:{result:'success'}}}});
      }
      return route.fulfill({contentType:'text/html',body:`
        <script uid="123" name="Fixture"></script><input id="chat"><main class="crime-root">
        <article data-job-id="42"><h3>Job</h3>
        ${[...'HAN...'].map((x,i)=>'<input aria-label="Slot '+(i+1)+' of 6" maxlength="1" value="'+(x==='.'?'':x)+'">').join('')}
        <div class="__crackhelp_panel" data-pattern="HAN..."><div><span data-kind="msg">(loading dictionary…)</span></div></div>
        <button aria-label="Brute force, 7 nerve">Brute force</button></article></main>
        <script>const card=document.querySelector('article'),btn=card.querySelector('button');
        card.oninput=()=>{if([...card.querySelectorAll('input')].every(f=>f.value)) {
          btn.disabled=true;
          window.enableCrack=()=>{btn.setAttribute('aria-label','Crack, 5 nerve');btn.textContent='Crack';btn.disabled=false;};
          card.querySelector('.__crackhelp_panel')?.remove();}};
        btn.onclick=()=>fetch('/page.php?sid=crimesData&step=crack');</script>`});
    });
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    assert(await enablePuzzle(page));
    await page.addScriptTag({path:path.join(__dirname,'BundledScripts','Torn_Crime_Loop.js')});
    assert.equal(await page.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture').choices[0].helperPending),true);
    await page.locator('[data-kind="msg"]').evaluate(el=>{el.textContent='HANSOL'});
    const candidate = await page.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture').choices[0]);
    assert.equal(candidate.action,'enter-and-crack');
    const args = ['test-token','cracking',123,candidate.key,'Fixture',candidate.suggestion];
    const step = () => page.evaluate(a=>__tcCrimeLoop.prepare(...a),args);
    for (const [i,char] of [...'SOL'].entries()) {
      const result = await step();
      assert.ok(result.ok && !result.done,'Could not prepare slot '+(4+i));
      await page.getByRole('button',{name:'Enter '+char+' in slot '+(4+i),exact:true}).click();
      assert.equal(await page.locator('article input').nth(i+3).inputValue(),char);
    }
    assert.equal((await step()).waitingForPlayer,true,'The final letter may render before the enabled button');
    assert.equal(clicks,0);
    await page.evaluate(()=>window.enableCrack());
    assert.match((await step()).note,/Click Crack/,'Final letter changed the control and preparation lost the job');
    assert.equal(clicks,0,'Preparation spent nerve');
    assert.equal(await page.locator('#chat').inputValue(),'');
    await page.locator('article input').last().fill('X');
    assert.equal((await page.evaluate(a=>__tcCrimeLoop.finish(...a),args)).notDispatched,true);
    assert.equal(clicks,0,'A changed answer was submitted');
    await page.locator('article input').last().fill('L');
    await page.evaluate(()=>window.enableCrack());
    await page.getByRole('button',{name:'Crack, 5 nerve'}).click();
    assert.equal((await page.evaluate(a=>__tcCrimeLoop.finish(...a),args)).dispatched,true);
    await page.waitForFunction(()=>__tcCrimeLoop.get('test-token').done);
    await page.evaluate(a=>__tcCrimeLoop.finish(...a),args);
    assert.equal(clicks,1,'Crack must be dispatched exactly once');
    console.log('PASS: three missing letters, native control replacement, one five-nerve receipt, duplicate suppressed.');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1});
