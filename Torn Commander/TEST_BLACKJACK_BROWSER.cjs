const {chromium}=require(process.env.COMMANDER_PLAYWRIGHT||'playwright'),fs=require('node:fs'),assert=require('node:assert/strict');
(async()=>{const browser=await chromium.launch({headless:true,...(process.env.COMMANDER_EDGE?{executablePath:process.env.COMMANDER_EDGE}:{})});try{
 const p=await browser.newPage(),code=fs.readFileSync('Torn Commander/BundledScripts/Torn_Blackjack_Batch.js','utf8');
 // Every URL is fulfilled locally. No live Torn connection or account.
 await p.route('**/*',r=>r.fulfill({contentType:'text/html',body:`<script uid="123" name="Fixture"></script><div id="sidebar"><a href="/profiles.php?XID=123">Fixture</a></div><input id="bet" type="number" min="100" max="100000" value="1000"><button id="deal" onclick="window.deals=(window.deals||0)+1">Deal</button><div class="player-cards"><div class="card-spades-10"></div><div class="card-hearts-6"></div></div><div class="dealer-cards"><div class="card-clubs-10"></div><div class="card-back"></div></div><button id="hit" style="display:none" onclick="window.hits=(window.hits||0)+1">Hit</button><button id="stand" style="display:none" onclick="window.stands=(window.stands||0)+1">Stand</button>`}));
 await p.goto('https://www.torn.com/page.php?sid=blackjack');
 const run=(action,extra={})=>p.evaluate(code.replace('__BLACKJACK_REQUEST__',JSON.stringify({action,owner:123,name:'Fixture',...extra})));
 assert.equal((await run('inspect')).ready,true);assert.equal((await run('deal',{bet:2000})).ok,false);assert.equal(await p.evaluate(()=>window.deals||0),0);
 assert.equal((await run('prepare',{bet:2000})).ok,true);assert.equal((await run('deal',{bet:2000})).ok,true);assert.equal(await p.evaluate(()=>window.deals),1);
 await p.evaluate(()=>{document.querySelector('#hit').style.display='';document.querySelector('#stand').style.display='';});
 let v=await run('inspect');assert.deepEqual(v.cards,[10,6]);assert.equal(v.dealer,10);assert.equal(v.active,true);
 assert.equal((await run('hit',{fingerprint:'stale'})).ok,false);assert.equal(await p.evaluate(()=>window.hits||0),0);
 assert.equal((await run('hit',{fingerprint:v.fingerprint})).ok,true);assert.equal(await p.evaluate(()=>window.hits),1);
 assert.equal((await run('hit',{owner:999,fingerprint:v.fingerprint})).ok,false);
 await p.evaluate(()=>document.querySelector('.player-cards').insertAdjacentHTML('beforeend','<div class="card-clubs-2"></div>'));
 assert.equal((await run('hit',{fingerprint:v.fingerprint})).ok,false);v=await run('inspect');assert.equal(v.cards.length,3);
 await p.evaluate(()=>document.body.append(document.querySelector('.player-cards').cloneNode(true)));assert.equal((await run('stand',{fingerprint:v.fingerprint})).ok,false);
 assert.equal(await p.evaluate(()=>window.stands||0),0);
 console.log('BLACKJACK BROWSER PASSED: exact account, bet validation/preparation, one Deal, readable cards, stale-hand rejection, one decision and split-layout rejection. Local fixtures only.');
}finally{await browser.close();}})().catch(e=>{console.error(e);process.exitCode=1});
