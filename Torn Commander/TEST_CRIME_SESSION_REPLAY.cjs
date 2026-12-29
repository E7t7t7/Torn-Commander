// Run with the installed helper path, Commander bridge path, and optional JSON trace path.
// The browser has a disposable profile, blocked service workers and offline networking.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { chromium } = require(process.env.COMMANDER_PLAYWRIGHT || 'playwright');
const [helperPath, bridgePath, tracePath] = process.argv.slice(2);
const words = ['KILLER', 'MASTER', 'SOCCER', 'HUNTER', 'TIGGER', 'FLOWER', 'BUSTER', 'SUMMER',
  'HUNGER', 'BUTTER', 'DAREDEVIL', 'DORMITORY', 'DIRTROADS', 'SURGERY', 'SAVGERY'];

async function seedHelperDictionary(words) {
  const db = await new Promise((resolve, reject) => {
    const request = indexedDB.open('crack', 1);
    request.onupgradeneeded = () => request.result.createObjectStore('dictionary');
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
  await new Promise((resolve, reject) => {
    const transaction = db.transaction('dictionary', 'readwrite');
    const store = transaction.objectStore('dictionary');
    for (const length of new Set(words.map(word => word.length))) {
      store.put(words.filter(word => word.length === length), 'len_' + length);
    }
    store.put(Date.now(), 'cf_last_sync_ts');
    transaction.oncomplete = resolve;
    transaction.onerror = () => reject(transaction.error);
  });
  db.close();
}

// Only the fake game's click handler can spend the fixture's nerve. The installed
// helper must independently find its answer from the fixture dictionary.
function openJob({word, id, revealOrder, initial, renderDelay}) {
  const list = document.querySelector('.virtualList___fixture');
  const card = document.createElement('article');
  card.className = 'crimeOptionWrapper___fixture';
  card.dataset.jobId = id;
  card.innerHTML = '<h3>Neighbor</h3><section></section><button>Brute force</button>';
  list.replaceChildren(card);
  const button = card.querySelector('button');
  const slots = [...word].map((letter, i) => {
    const slot = document.createElement('div');
    slot.className = 'charSlot___fixture';
    slot.setAttribute('aria-label', 'Slot ' + (i + 1) + (i === 0 ? ' of ' + word.length : ''));
    if (initial.includes(i)) slot.textContent = letter;
    else slot.innerHTML = '<input maxlength="1">';
    card.querySelector('section').append(slot);
    return slot;
  });
  function answer() {
    return slots.map(slot => slot.querySelector('input')?.value || slot.textContent || '*').join('');
  }
  card.oninput = () => {
    if (answer().includes('*')) return;
    button.disabled = true;
    setTimeout(() => { button.textContent = 'Crack'; button.disabled = false; }, renderDelay);
  };
  button.onclick = async () => {
    button.disabled = true;
    const crack = button.textContent === 'Crack';
    if (crack && answer() !== word) throw new Error('Submitted incorrect fixture word');
    if (!crack && !revealOrder.length) throw new Error('Unnecessary brute force');
    const result = await fetch('/page.php?sid=crimesData&step=' + (crack ? 'crack' : 'bruteForce'));
    const {DB} = await result.json();
    document.querySelector('#sidebar').textContent = 'Nerve: ' + DB.user.nerve;
    if (crack) card.remove();
    else {
      const index = revealOrder.shift();
      slots[index].textContent = word[index];
      button.disabled = false;
    }
  };
}

async function replay() {
  assert.ok(helperPath && bridgePath, 'Pass the installed helper and bridge file paths');
  const browser = await chromium.launch();
  try {
    const context = await browser.newContext({offline:true, serviceWorkers:'block'});
    const enablePuzzle = await require('./TEST_PUZZLE_PERMISSION.cjs')(context);
    const page = await context.newPage();
    const pageErrors = [];
    page.on('pageerror', error => pageErrors.push(error.message));
    let nerve = 321, reveals = 0, cracks = 0;
    const trace = [];
    await context.route('**/*', async route => {
      const url = new URL(route.request().url());
      if (url.origin !== 'https://www.torn.com' || url.pathname !== '/page.php') return route.abort();
      if (url.search === '?sid=crimes' && route.request().isNavigationRequest()) {
        return route.fulfill({contentType:'text/html', body:
          '<script uid="123" name="Fixture"></script><aside id="sidebar">Nerve: 321</aside>' +
          '<input id="chat"><main class="crime-root"><div class="currentCrime___fixture">' +
          '<section class="virtualList___fixture"></section></div></main>'});
      }
      const step = url.searchParams.get('step');
      if (url.searchParams.get('sid') !== 'crimesData' || !['bruteForce','crack'].includes(step)) return route.abort();
      if (step === 'crack') { cracks++; nerve -= 5; } else { reveals++; nerve -= 7; }
      return route.fulfill({json:{DB:{ID:reveals + cracks,timestamp:1700000000 + reveals + cracks,
        user:{nerve},outcome:{result:'success',rewards:[]}}}});
    });
    await page.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    assert(await enablePuzzle(page));
    await page.evaluate(seedHelperDictionary, words);
    await page.addScriptTag({path:helperPath});
    await page.addScriptTag({path:bridgePath});
    const read = () => page.evaluate(() => window.__tcCrimeLoop.read('cracking',123,'Fixture'));
    for (let job = 0; job < 18; job++) {
      const long = job >= 15;
      const surgery = job === 17;
      const word = surgery ? 'SURGERY' : long ? 'DAREDEVIL' : ['HUNTER','HUNGER','BUSTER','BUTTER'][job % 4];
      const revealOrder = surgery ? [2] : long ? [6] : [0,word.startsWith('H') ? 3 : 2];
      await page.evaluate(openJob, {word,id:job + 1,revealOrder,
        initial:surgery ? [0,3,4,5] : long ? [0,2] : [4,5],renderDelay:100 + 120 * (job % 4)});
      for (let turn = 0; turn <= revealOrder.length; turn++) {
        await page.waitForFunction(() => {
          const choice = window.__tcCrimeLoop.read('cracking',123,'Fixture').choices[0];
          return choice && !choice.helperPending;
        }, null, {timeout:5000, polling:100});
        const board = await read();
        assert.equal(board.choices.length, 1);
        const choice = board.choices[0];
        const complete = turn === revealOrder.length;
        assert.equal(choice.action,complete ? 'enter-and-crack' : 'brute-force', JSON.stringify(choice));
        assert.equal(choice.suggestion,complete ? word : '');
        const before = nerve;
        assert.equal(board.nerve, before);
        const token = 'mock-' + (trace.length + 1);
        const args = [token,'cracking',123,choice.key,'Fixture',choice.suggestion];
        if (complete) {
          for (let i = 0; ; i++) {
            const step = await page.evaluate(a => window.__tcCrimeLoop.prepare(...a), args);
            assert.ok(step.ok, step.note);
            if (step.done) break;
            assert.ok(i < word.length + 30, 'Timed out preparing ' + word);
            const letter=page.locator('[data-commander-letter] button:enabled');
            const crack=page.getByRole('button',{name:'Crack',exact:true});
            if(await crack.isEnabled({timeout:100}).catch(()=>false))await crack.click();
            else if(await letter.count())await letter.click();
            await page.waitForTimeout(100);
          }
        }
        const method = complete ? 'finish' : 'start';
        const dispatch = () => page.evaluate(({method,args}) => window.__tcCrimeLoop[method](...args), {method,args});
        const ack = await dispatch();
        assert.ok(ack.dispatched, ack.note);
        await page.waitForFunction(t => window.__tcCrimeLoop.get(t).done, token, {timeout:3000});
        const receipt = await page.evaluate(t => window.__tcCrimeLoop.get(t), token);
        assert.ok(receipt.ok);
        assert.equal(receipt.nerve, before - choice.cost);
        assert.equal(nerve, receipt.nerve);
        assert.match((await dispatch()).note, /duplicate/i);
        trace.push({board, key:choice.key,receipt});
      }
    }
    assert.equal(await page.locator('#chat').inputValue(), '');
    assert.deepEqual(pageErrors, []);
    assert.deepEqual({nerve,reveals,cracks},{nerve:0,reveals:33,cracks:18});
    if (tracePath) fs.writeFileSync(tracePath, JSON.stringify(trace));
    console.log('PASS: 321 simulated nerve, 33 reveals, 18 unique helper answers, 51 receipts, no duplicate spend.');
  } finally { await browser.close(); }
}
replay().catch(error => { console.error(error); process.exitCode = 1; });
