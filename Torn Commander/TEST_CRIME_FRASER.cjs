const assert = require('node:assert/strict');
const path = require('node:path');
const {chromium} = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');

async function test() {
  const browser = await chromium.launch();
  try {
    const context = await browser.newContext({offline: true, serviceWorkers: 'block'});
    const page = await context.newPage();
    const bridge = process.argv[2] || path.join(__dirname, 'BundledScripts', 'Torn_Crime_Loop.js');
    const accepted = [];
    const unexpected = [];
    await page.exposeFunction('accepted', letter => accepted.push(letter));
    const attrs = ['F, Slot 1 of 6','Slot 2, no encryption','A, Slot 3','S, Slot 4','E, Slot 5','R, Slot 6 of 6'];
    await context.route('**/*', r => {
      if (!r.request().isNavigationRequest()) { unexpected.push(r.request().url()); return r.abort(); }
      return r.fulfill({contentType:'text/html', body:`
        <script uid="123" name="Fixture"></script><input id="chat"><main class="crime-root">
        <article class="crimeOptionWrapper___job"><h3>Neighbor</h3>
        <div class="__crackhelp_panel" data-pattern="F*ASER"><span>FRASER</span></div>
        ${attrs.map((a,i) => i === 1
          ? '<div class="charSlot___job" role="textbox"><input type="text" aria-label="'+a+'"></div>'
          : '<div class="charSlot___job" role="group" aria-label="'+a+'">'+a[0]+'</div>').join('')}
        <button id="native">Brute force</button></article>
        <article><h3>Informant</h3><input aria-label="Slot 2, no encryption"></article></main>
        <script>
          const field = document.querySelector('article input');
          // A typed value can be cleared by the controlled editor. Acceptance
          // is represented on the board by a revealed group and a Crack button.
          field.oninput = e => {
            const letter = field.value;
            field.value = '';
            if (document.activeElement !== field || !e.composed || letter !== 'R') return;
            window.accepted(letter);
            setTimeout(() => {
              field.parentElement.setAttribute('aria-label', 'R, Slot 2');
              field.parentElement.textContent = 'R';
              document.querySelector('#native').textContent = 'Crack';
            }, 350);
          };
          document.querySelector('#native').onclick = () => fetch('/unexpected-attempt');
        </script>`});
    });
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    await page.addScriptTag({path:bridge});
    const scan = () => page.evaluate(() => window.__tcCrimeLoop.read('cracking',123,'Fixture'));
    const choice = (await scan()).choices[0];
    assert.equal(choice.suggestion, 'FRASER');
    const args = ['paused','cracking',123,choice.key,'Fixture','FRASER'];
    const step = () => page.evaluate(a => window.__tcCrimeLoop.prepare(...a),args);
    await step();
    assert.equal((await step()).waiting, true);
    await page.waitForTimeout(2100);
    const recovery = await step();
    assert.match(recovery.note, /Enter R in slot 2/, 'The paused session must offer the exact letter');
    const enter = page.getByRole('button', {name:'Enter R in slot 2',exact:true});
    await enter.evaluate(b => b.click());
    assert.deepEqual(accepted, [], 'Programmatic clicks cannot send guesses');
    await page.locator('script[uid]').evaluate(s => s.setAttribute('uid','456'));
    await enter.click();
    assert.deepEqual(accepted, [], 'Changed account accepted a click');
    await page.locator('script[uid]').evaluate(s => s.setAttribute('uid','123'));
    await page.addScriptTag({path:bridge});
    await scan();
    await page.locator('.__crackhelp_panel span').evaluate(s => s.textContent='FLASER');
    await enter.click();
    assert.deepEqual(accepted, [], 'Stale suggestion accepted a click');
    await page.locator('.__crackhelp_panel span').evaluate(s => s.textContent='FRASER');
    await page.addScriptTag({path:bridge});
    await scan();
    await enter.dblclick();
    await page.waitForFunction(() => document.querySelector('[data-commander-letter]')?.textContent.includes('Crack is ready'));
    assert.deepEqual(accepted,['R']);
    assert.equal(await page.locator('#chat').inputValue(),'');
    assert.equal(await page.locator('article').nth(1).locator('input').inputValue(),'');
    assert.deepEqual(unexpected, []);
    console.log('PASS: F_ASER recovered in the original row, one confirmed R, no duplicate guess or automatic submission.');
  } finally { await browser.close(); }
}
test().catch(error => { console.error(error); process.exitCode=1; });
