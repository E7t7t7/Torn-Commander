const {chromium}=require(process.env.COMMANDER_PLAYWRIGHT||'playwright'),fs=require('fs'),assert=require('assert');
(async()=>{
const browser=await chromium.launch({headless:true,...(process.env.COMMANDER_EDGE?{executablePath:process.env.COMMANDER_EDGE}:{})});
const p=await browser.newPage();let requests=0,delay=0;
await p.route('https://www.torn.com/**',async route=>{
 if(route.request().url().includes('sid=crimesData')){requests++;if(delay)await new Promise(r=>setTimeout(r,delay));await route.fulfill({contentType:'application/json',body:JSON.stringify({DB:{ID:1,timestamp:Date.now(),skillLevelTotal:20.1,user:{nerve:98,money:1000},outcome:{result:'success',story:['You succeed'],rewards:[{type:'money',value:50}]}}})});}
 else await route.fulfill({contentType:'text/html',body:'<!doctype html><script uid="123" name="Fixture"></script><main class="crime-root"><article><h3>Apartment</h3><div>Confidence: 40%</div><button onclick="fetch(\'/page.php?sid=crimesData&step=attempt\')" aria-label="Case, 2 nerve">Case</button><button onclick="fetch(\'/page.php?sid=crimesData&step=attempt\')" aria-label="Burglarize, 6 nerve">Burglarize</button></article></main>'});
});
await p.goto('https://www.torn.com/page.php?sid=crimes#/burglary');await p.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
const reading=await p.evaluate(()=>__tcCrimeLoop.read('burglary',123));assert(reading.ok&&reading.choices.length===2&&reading.choices[0].confidence===40,'Native scoped controls not parsed');
assert(!(await p.evaluate(()=>__tcCrimeLoop.read('burglary',456))).ok,'Wrong account allowed');
assert((await p.evaluate(()=>__tcCrimeLoop.start('token','burglary',123,'case|Apartment'))).dispatched);
assert((await p.evaluate(()=>__tcCrimeLoop.start('token','burglary',123,'case|Apartment'))).dispatched);
await p.waitForFunction(()=>__tcCrimeLoop.get('token').done);const receipt=await p.evaluate(()=>__tcCrimeLoop.get('token'));
assert(requests===1&&receipt.ok&&receipt.nerve===98&&receipt.cash===50&&receipt.skill===20.1,'Receipt mismatch or duplicate click');
await p.evaluate(()=>__tcCrimeLoop.start('token','burglary',123,'case|Apartment'));assert.equal(requests,1);
delay=100;await p.evaluate(()=>{document.querySelector('button').onclick=()=>{const x=new XMLHttpRequest();x.open('POST','/page.php?sid=crimesData&step=attempt');x.send();};__tcCrimeLoop.start('xhr','burglary',123,'case|Apartment');});
assert(!(await p.evaluate(()=>__tcCrimeLoop.start('other','burglary',123,'case|Apartment'))).ok,'Parallel action allowed');
await p.waitForFunction(()=>__tcCrimeLoop.get('xhr').done);assert.equal(requests,2);
await p.evaluate(()=>{document.querySelector('button').onclick=()=>{};__tcCrimeLoop.start('uncertain','burglary',123,'case|Apartment');});
assert(!(await p.evaluate(()=>__tcCrimeLoop.get('uncertain'))).done);assert(!(await p.evaluate(()=>__tcCrimeLoop.start('again','burglary',123,'case|Apartment'))).ok,'Uncertain action repeated');
await p.evaluate(()=>__tcCrimeLoop.acknowledge('uncertain'));assert((await p.evaluate(()=>__tcCrimeLoop.start('reviewed','burglary',123,'case|Apartment'))).dispatched,'Explicit recovery did not release lease');
const h=await browser.newPage();await h.route('https://www.torn.com/**',r=>r.fulfill({contentType:'text/html',body:'<!doctype html><script uid="123" name="Fixture"></script><main class="crime-root"><div class="interest"><span style="width:65%"></span></div><div class="suspicion"><span style="width:20%"></span></div><article><h3>Cornhole</h3><button aria-label="Demo, 2 nerve">Demo</button><button aria-label="Winning, 2 nerve">Winning</button></article><section><button aria-label="Gather, 4 nerve">Gather</button></section></main>'}));
await h.goto('https://www.torn.com/page.php?sid=crimes#/hustling');await h.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
const hustle=await h.evaluate(()=>__tcCrimeLoop.read('hustling',123));assert(hustle.ok&&hustle.choices.length===3&&hustle.choices[0].interest===65&&hustle.choices[0].suspicion===20,'Native game/audience bars unreadable');
const crack=await browser.newPage();let crackAttempts=0;await crack.route('https://www.torn.com/**',route=>{const u=new URL(route.request().url());if(u.searchParams.get('sid')==='crimesData'){crackAttempts++;return route.fulfill({contentType:'application/json',body:JSON.stringify({DB:{ID:10,timestamp:crackAttempts,user:{nerve:100-crackAttempts*7},skillLevelTotal:10.5,outcome:{result:'success',rewards:[]}}})});}return route.fulfill({contentType:'text/html',body:`<!doctype html><script uid="123" name="Fixture"></script><main class="crime-root"><div class="heat" aria-label="Heat: 20%"></div><article data-job-id="one"><h3>Friend</h3><div class="__crackhelp_panel" data-pattern="A*"><span>(no matches)</span></div><input maxlength="1" aria-label="Slot 1 of 2" value="A"><input maxlength="1" aria-label="Slot 2" value=""><button onclick="fetch('/page.php?sid=crimesData&step=bruteForce')" aria-label="Brute force, 7 nerve">Brute force 7</button><button disabled aria-label="Crack, 5 nerve">Crack 5</button><button>Abandon</button></article><article data-job-id="two"><h3>Friend</h3><button aria-label="Brute force, 7 nerve">Brute force 7</button></article></main>`});});await crack.goto('https://www.torn.com/page.php?sid=crimes#/cracking');await crack.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
let cr=await crack.evaluate(()=>__tcCrimeLoop.read('cracking',123));assert(cr.ok&&cr.choices.length===2&&cr.heat===20&&cr.choices[0].started&&cr.choices[0].cost===7,'Cracking job scan failed');assert(cr.choices[0].key!==cr.choices[1].key,'Same-named jobs collided');assert(!cr.choices.some(c=>c.action==='abandon'),'Abandon became a runner action');await crack.evaluate(()=>document.querySelector('.crime-root').insertAdjacentHTML('afterbegin','<div aria-label="Heat: 95%"></div>'));assert.equal((await crack.evaluate(()=>__tcCrimeLoop.read('cracking',123))).heat,95,'Hottest component was ignored');await crack.evaluate(()=>document.querySelector('[aria-label="Heat: 95%"]').remove());await crack.waitForFunction(()=>!__tcCrimeLoop.read('cracking',123).choices[0].helperPending);
const revealAck=await crack.evaluate(key=>__tcCrimeLoop.start('crack-step','cracking',123,key),cr.choices[0].key);
assert(revealAck.dispatched,revealAck.note);await crack.waitForFunction(()=>__tcCrimeLoop.get('crack-step').done);assert.equal(crackAttempts,1);await crack.evaluate(key=>__tcCrimeLoop.start('crack-step','cracking',123,key),cr.choices[0].key);assert.equal(crackAttempts,1,'Cracking step repeated');
await crack.evaluate(()=>{document.querySelector('button[disabled]').disabled=false;});cr=await crack.evaluate(()=>__tcCrimeLoop.read('cracking',123));assert(cr.choices.some(c=>c.action==='crack'&&c.cost===5),'Completed-password control unavailable');
await crack.evaluate(()=>{document.querySelector('script[uid]').remove();document.querySelector('main').className='';document.querySelector('main').id='react-root';document.body.insertAdjacentHTML('afterbegin','<aside id="sidebar"><div><span>Name:</span><a href="/profiles.php?XID=123">Fixture</a></div><div id="chat_panel:4"><a href="/profiles.php?XID=456">Other</a></div></aside>');});
assert((await crack.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture'))).choices.length>0,'Responsive Name row/react-root not recognized');
assert(!(await crack.evaluate(()=>__tcCrimeLoop.read('cracking',456,'Other'))).ok,'Expected ID overrode actual Name row');
await crack.evaluate(()=>document.querySelector('#react-root').innerHTML='<h2>Cracking</h2><p>Personal Computer or Laptop required</p><p>Introduction to Computing module required</p>');
assert((await crack.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture'))).note.includes('prerequisites'),'Missing prerequisites not explained');
await crack.evaluate(()=>{document.querySelector('#react-root').innerHTML='<div>Scout for targets <select><option>Any Residential</option></select><button aria-label="Scout, 3 nerve">SCOUT</button></div>';location.hash='#/burglary';});
const scouting=await crack.evaluate(()=>__tcCrimeLoop.read('burglary',123,'Fixture'));assert(scouting.ok&&scouting.choices.length===1&&scouting.choices[0].action==='scout'&&scouting.choices[0].cost===3,'Actual heading-free Scout for targets row was excluded');
await crack.evaluate(()=>{document.querySelector('#react-root').innerHTML='<div class="crime-option"><div class="crimeOptionSection___native flexGrow___native">Beach Hut<button aria-label="Abandon target">x</button></div><div class="confidenceMeter___native"><div aria-label="Confidence 90%"></div></div><div><button aria-label="Case, 2 nerve"><span>2</span></button><button aria-label="Burgle, 1 unique outcome, 6 nerve"><span>6</span></button></div></div><div class="crime-option"><div class="crimeOptionSection___native flexGrow___native">Beach Hut<button aria-label="Abandon target">x</button></div><div class="confidenceMeter___native"><div aria-label="Confidence 0%"></div></div><div><button aria-label="Case, 2 nerve"><span>2</span></button><button aria-disabled="true" aria-label="Burgle, 6 nerve"><span>6</span></button></div></div>';});
const properties=await crack.evaluate(()=>__tcCrimeLoop.read('burglary',123,'Fixture'));assert(properties.ok&&properties.choices.length===4,'Native property sections not parsed');assert(properties.choices.some(c=>c.action==='burglarize'&&c.confidence===90&&c.target==='Beach Hut'),'Burgle unique-outcome control or confidence mismatch');assert(new Set(properties.choices.map(c=>c.key)).size===4,'Same-named properties collided');assert(properties.choices.some(c=>c.action==='burglarize'&&c.confidence===0&&c.dangerous),'Disabled property control was not blocked');
const blocked=properties.choices.find(c=>c.action==='burglarize'&&c.dangerous);assert(!(await crack.evaluate(key=>__tcCrimeLoop.start('disabled-property','burglary',123,key,'Fixture'),blocked.key)).ok,'Disabled Burgle dispatched');
const helper=await browser.newPage();let helperAttempts=0;
await helper.route('https://www.torn.com/**',route=>{
 const u=new URL(route.request().url());
 if(u.searchParams.get('sid')==='crimesData'){helperAttempts++;return route.fulfill({contentType:'application/json',body:JSON.stringify({DB:{ID:12,timestamp:1,user:{nerve:95},skillLevelTotal:1,outcome:{result:'success',rewards:[]}}})});}
 return route.fulfill({contentType:'text/html',body:'<!doctype html><script uid="123" name="Fixture"></script><main class="crime-root"><article data-job-id="one"><h3>Friend</h3><input aria-label="Slot 1 of 3" value="D" readonly><input aria-label="Slot 2 of 3" maxlength="1"><input aria-label="Slot 3 of 3" maxlength="1"><div class="__crackhelp_panel" data-pattern="D**"><span data-kind="sug">DOG</span></div><button aria-label="Brute force, 7 nerve">Brute force</button><button disabled aria-label="Crack, 5 nerve">Crack</button></article></main>'});
});
const enablePuzzle = await require('./TEST_PUZZLE_PERMISSION.cjs')(helper);
await helper.goto('https://www.torn.com/page.php?sid=crimes#/cracking');
    assert(await enablePuzzle(helper));
await helper.evaluate(()=>{const card=document.querySelector('article'),fields=[...card.querySelectorAll('input')],button=card.querySelector('button[disabled]');card.addEventListener('input',()=>{button.disabled=!fields.every(f=>f.value.length===1);});button.onclick=()=>fetch('/page.php?sid=crimesData&step=crack');});
await helper.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
const suggested=await helper.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture'));
assert(suggested.choices.some(c=>c.action==='enter-and-crack'&&c.suggestion==='DOG'&&c.known===1),'Unique helper answer not recognized');
async function completeSuggested(page,token,choice){
 const args=[token,'cracking',123,choice.key,'Fixture',choice.suggestion];
 for(let i=0;i<=choice.length;i++){
  const step=await page.evaluate(a=>__tcCrimeLoop.prepare(...a),args);
  assert(step.ok,step.note);if(step.done)break;
  const letter=page.locator('[data-commander-letter] button:enabled');
  if(await letter.count()&&!await page.locator('button[aria-label="Crack, 5 nerve"]:enabled').count())await letter.click();
  else await page.locator('button[aria-label="Crack, 5 nerve"]:enabled').click();
 }
 const result=await page.evaluate(a=>__tcCrimeLoop.finish(...a),args);
 assert(result.dispatched,result.note);
}
await completeSuggested(helper,'helper',suggested.choices.find(c=>c.action==='enter-and-crack'));
await helper.waitForFunction(()=>__tcCrimeLoop.get('helper').done);
assert((await helper.evaluate(()=>__tcCrimeLoop.get('helper'))).ok&&helperAttempts===1,'Helper answer did not complete once');
assert.deepEqual(await helper.locator('article input').evaluateAll(fields=>fields.map(f=>f.value)),['D','O','G']);
const cachedMask=await browser.newPage();let cachedCracks=0;
await cachedMask.route('https://www.torn.com/**',route=>{const u=new URL(route.request().url());if(u.searchParams.get('sid')==='crimesData'){cachedCracks++;return route.fulfill({contentType:'application/json',body:JSON.stringify({DB:{ID:14,timestamp:1,user:{nerve:95},skillLevelTotal:1,outcome:{result:'success',rewards:[]}}})});}return route.fulfill({contentType:'text/html',body:'<!doctype html><script uid="123" name="Fixture"></script><main class="crime-root"><article data-job-id="cached"><h3>Ex-wife</h3><div class="charSlot___a">S</div><div class="charSlot___a">T</div><div class="charSlot___a">A</div><div class="charSlot___a">R</div><div class="charSlot___a">F</div><div class="charSlot___a">I</div><div class="charSlot___a">R</div><div class="charSlot___a">E</div><div class="__crackhelp_panel" data-pattern="STARFIR."><span data-kind="sug">STARFIRE</span></div><button aria-label="Crack, 5 nerve" onclick="fetch(\'/page.php?sid=crimesData&step=crack\')">Crack</button></article></main>'});});
await cachedMask.goto('https://www.torn.com/page.php?sid=crimes#/cracking');await cachedMask.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
const cached=await cachedMask.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture'));assert(cached.choices.some(c=>c.action==='crack'&&c.known===8&&c.length===8),'Dot placeholder in Lazy Crimes cached mask blocked the completed answer');
const cachedChoice=cached.choices.find(c=>c.action==='crack'&&c.known===c.length);
assert((await cachedMask.evaluate(key=>__tcCrimeLoop.start('manual','cracking',123,key,'Fixture'),cachedChoice.key)).notDispatched);
assert.equal(cachedCracks,0,'Manual entry must leave the completed job on the board');
await cachedMask.evaluate(key=>__tcCrimeLoop.start('cached','cracking',123,key,'Fixture','',false,true),cachedChoice.key);
await cachedMask.waitForFunction(()=>__tcCrimeLoop.get('cached').done);assert.equal(cachedCracks,1,'Cached-mask answer did not click Crack exactly once');
const keyboard=await browser.newPage();let keyboardAttempts=0;
await keyboard.route('https://www.torn.com/**',route=>{
 const u=new URL(route.request().url());
 if(u.searchParams.get('sid')==='crimesData'){keyboardAttempts++;return route.fulfill({contentType:'application/json',body:JSON.stringify({DB:{ID:13,timestamp:1,user:{nerve:95},skillLevelTotal:1,outcome:{result:'success',rewards:[]}}})});}
 return route.fulfill({contentType:'text/html',body:'<!doctype html><style>[class^=charSlot]{display:inline-block;width:20px;height:20px}</style><script uid="123" name="Fixture"></script><main class="crime-root"><article data-job-id="one"><h3>Friend</h3><div class="charSlot___a">D</div><div class="charSlot___a"></div><div class="charSlot___a"></div><div class="__crackhelp_panel" data-pattern="D**"><span data-kind="sug">DOG</span></div><button aria-label="Brute force, 7 nerve">Brute force</button><button disabled aria-label="Crack, 5 nerve">Crack</button></article></main><script>const card=document.querySelector("article"), fields=[...card.querySelectorAll("[class^=charSlot]")], button=card.querySelector("button[disabled]");document.addEventListener("keydown",e=>{if(e.target.matches("[class^=charSlot]")){e.target.textContent=e.key;button.disabled=!fields.every(f=>f.textContent.length===1);}});button.onclick=()=>fetch("/page.php?sid=crimesData&step=crack");</script>'});
});
await keyboard.goto('https://www.torn.com/page.php?sid=crimes#/cracking');await keyboard.addScriptTag({content:fs.readFileSync('Torn Commander/BundledScripts/Torn_Crime_Loop.js','utf8')});
const kb=await keyboard.evaluate(()=>__tcCrimeLoop.read('cracking',123,'Fixture'));const kbChoice=kb.choices.find(c=>c.action==='enter-and-crack');assert(kbChoice,'Keyboard-only helper answer missing');
const unavailable=await keyboard.evaluate(c=>__tcCrimeLoop.prepare('keyboard','cracking',123,c.key,'Fixture',c.suggestion),kbChoice);
assert(!unavailable.ok&&keyboardAttempts===0,'An unguarded page accepted scripted keyboard input');
const ui=await browser.newPage({viewport:{width:900,height:950}}),errors=[];ui.on('pageerror',e=>errors.push(e.message));await ui.route('**/*',r=>r.abort());
const source=fs.readFileSync('Torn Commander/MainForm.ModernDashboard.cs','utf8'),coach=fs.readFileSync('Torn Commander/CasinoCoachScript.cs','utf8').split('"""')[1];
await ui.setContent(source.slice(source.indexOf('<!doctype html>'),source.indexOf('<script>')));
await ui.evaluate(()=>{window.__requests=[];window.chrome=window.chrome||{};window.chrome.webview={addEventListener(){},postMessage:m=>__requests.push(m)};});
await ui.addScriptTag({content:source.slice(source.indexOf('<script>')+8,source.indexOf('</script>')).replace('/*CASINO_COACH*/',()=>coach)});
await ui.evaluate(()=>{S.profileId='main';renderCrimeLoop({profileId:'main',options:{crime:'burglary',confidence:70,nerveBudget:100,actionLimit:30}});page('crimes');});
await ui.locator('#clConfidence').fill('75');await ui.getByRole('button',{name:'Start session',exact:true}).click();
const cmd=await ui.evaluate(()=>__requests.find(x=>x.cmd==='crimeStart'));assert(cmd.profileId==='main'&&cmd.options.confidence===75&&cmd.options.nerveBudget===100);
await ui.getByRole('button',{name:'Pause',exact:true}).click();assert(await ui.evaluate(()=>__requests.some(x=>x.cmd==='crimePause')));
await ui.evaluate(()=>renderCrimeLoop({profileId:'main',options:{confidence:70}}));assert.equal(await ui.locator('#clConfidence').inputValue(),'75','Heartbeat erased draft');
await ui.evaluate(()=>{S.profileId='wife';renderCrimeLoop({profileId:S.profileId,options:{confidence:100},rows:[]})});assert.equal(await ui.locator('#clConfidence').inputValue(),'100','Account settings retained');
await ui.locator('#clCrime').selectOption('cracking');
assert(!(await ui.locator('#clLetterEntry').isChecked()));
await ui.locator('#clLetterEntry').check();
assert(await ui.evaluate(()=>__requests.some(x=>x.cmd==='crimeEntryPreference'&&x.profileId==='wife'&&x.options.allowCrackingLetterEntry)));
await ui.evaluate(()=>renderCrimeLoop({profileId:'main',options:{crime:'cracking'},answers:{'Neighbor #1':'FRASER','Neighbor #2':'SURGERY'}}));
assert(!(await ui.locator('#clLetterEntry').isChecked()),'Permission leaked to another profile');
assert.match(await ui.locator('#clAnswers').innerText(),/FRASER[\s\S]*SURGERY/);
for(const width of [900,600,390]){await ui.setViewportSize({width,height:950});assert(await ui.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+2),'Crime UI overflows '+width);}
assert(!errors.length,errors.join(';'));await browser.close();
console.log('CRIME BROWSER PASSED: native scoped controls and identity, fetch/XHR receipts, duplicate/parallel/uncertain refusal, actual GUI options/pause, draft/profile isolation and responsive layout. Local fixtures; no live nerve spent.');
})().catch(e=>{console.error(e);process.exit(1)});
