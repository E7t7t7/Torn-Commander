const assert = require('node:assert/strict');
const path = require('node:path');
const {chromium} = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');

async function test() {
  const browser = await chromium.launch();
  try {
    const context = await browser.newContext({offline: true, serviceWorkers: 'block'});
    const enablePuzzle = await require('./TEST_PUZZLE_PERMISSION.cjs')(context);
    const page = await context.newPage();
    const bridge = process.argv[2] || path.join(__dirname, 'BundledScripts', 'Torn_Crime_Loop.js');
    const accepted = [];
    const unexpected = [];
    let crackClicks=0;
    await page.exposeFunction('accepted', letter => accepted.push(letter));
    const attrs = ['F, Slot 1 of 6','Slot 2, no encryption','A, Slot 3','S, Slot 4','E, Slot 5','R, Slot 6 of 6'];
    await context.route('**/*', r => {
      if (new URL(r.request().url()).search === '?sid=crimesData&step=crack'){
        crackClicks++;
        return r.fulfill({json:{DB:{ID:1,timestamp:1,user:{nerve:95},outcome:{result:'success'}}}});
      }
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
              field.parentElement.setAttribute('role','group');
              field.parentElement.setAttribute('aria-label', 'R, Slot 2');
              field.parentElement.textContent = 'R';
              document.querySelector('#native').textContent = 'Crack';
            }, 350);
          };
          document.querySelector('#native').onclick = () => fetch('/page.php?sid=crimesData&step=crack');
        </script>`});
    });
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    await page.addScriptTag({path:bridge});
    const scan = () => page.evaluate(() => window.__tcCrimeLoop.read('cracking',123,'Fixture'));
    const choice = (await scan()).choices[0];
    assert.equal(choice.suggestion, 'FRASER');
    const args = ['paused','cracking',123,choice.key,'Fixture','FRASER'];
    const step = () => page.evaluate(a => window.__tcCrimeLoop.prepare(...a),args);
    assert.equal(await page.locator('[data-commander-letter]').count(),0);
    assert.equal((await scan()).answers['Neighbor #1'],'FRASER');
    assert.equal((await step()).ok,false,'A default session must never type');
    await page.evaluate(()=>{
      const second=document.createElement('article');second.dataset.jobId='two';second.innerHTML=
        '<h3>Neighbor</h3><div class="charSlot___p">D</div><div class="charSlot___p"><input aria-label="Slot 2"></div><div class="charSlot___p">G</div>'+
        '<div class="__crackhelp_panel" data-pattern="D*G"><span>DOG</span></div><button>Brute force</button>';
      document.querySelector('main').append(second);
    });
    assert.equal((await scan()).answers['Neighbor #two'],'DOG');
    await page.locator('article[data-job-id=two] .__crackhelp_panel span').evaluate(el=>el.textContent='Loading');
    const redraw=await scan();
    assert.equal(redraw.answers['Neighbor #two'],'DOG','A temporary helper redraw lost a solved job');
    assert.equal((await page.evaluate(()=>__tcCrimeLoop.start('skip','cracking',123,'brute-force|Neighbor #two','Fixture'))).notDispatched,true);
    assert.equal(await page.locator('[data-commander-letter]').count(),0);
    assert.equal(await page.locator('article[data-job-id=two] input').inputValue(),'');
    await page.locator('article[data-job-id=two]').evaluate(el=>el.remove());
    assert.equal(await page.evaluate(()=>__tcGamePasteGuard.setPuzzleEntry('incorrect',true)),false);
    assert.equal(await enablePuzzle(page),true);
    assert.equal((await step()).waitingForPlayer, true);
    await page.waitForTimeout(3300);
    const recovery = await step();
    assert.equal(recovery.waitingForPlayer, true, 'Waiting on the player must survive the old render timeout');
    assert.match(recovery.note, /Enter R in slot 2/);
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
    await step();
    assert.deepEqual(await page.evaluate(()=>{
      const field=document.querySelector('article input'),chat=document.querySelector('#chat');
      const setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;
      setter.call(field,'R');setter.call(chat,'automation');
      return [field.value,chat.value,window.__tcGamePasteGuard.enterPuzzleLetter(new MouseEvent('click'),field)];
    }),['','',false],'Ordinary scripted input must still be blocked');
    await enter.dblclick();
    await page.waitForFunction(() => document.querySelector('[data-commander-letter]')?.textContent.includes('Crack is ready'));
    assert.deepEqual(accepted,['R']);
    assert.equal(await page.locator('#chat').inputValue(),'');
    assert.equal(await page.locator('article').nth(1).locator('input').inputValue(),'');
    assert.deepEqual(unexpected, []);
    assert.equal(crackClicks,0);
    assert.equal((await step()).waitingForPlayer,true);
    await page.getByRole('button',{name:'Crack',exact:true}).click();
    await page.waitForFunction(()=>__tcCrimeLoop.get('paused').done);
    assert.equal((await step()).dispatched,true);
    assert.equal((await page.evaluate(a=>__tcCrimeLoop.finish(...a),args)).dispatched,true);
    assert.equal(crackClicks,1);
    console.log('PASS: production paste guard, single focused R, patient player handoff, one native Crack receipt, chat protected.');
  } finally { await browser.close(); }
}
test().catch(error => { console.error(error); process.exitCode=1; });
