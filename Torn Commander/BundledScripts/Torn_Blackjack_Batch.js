// One verified Blackjack action per host request. No timers or network calls.
(()=>{'use strict';const request=__BLACKJACK_REQUEST__,clean=s=>String(s||'').replace(/\s+/g,' ').trim(),visible=e=>!!e&&e.getClientRects().length>0&&getComputedStyle(e).display!=='none'&&getComputedStyle(e).visibility!=='hidden',fail=note=>({ok:false,note});
 const u=new URL(location.href);if(u.protocol!=='https:'||!['www.torn.com','torn.com'].includes(u.hostname)||!['/page.php','/pda.php'].includes(u.pathname)||u.searchParams.get('sid')!=='blackjack'||document.hidden)return fail('Keep the owning Blackjack page open.');
 if(/just a moment|verify.*human|security check/i.test(document.title))return fail('A browser security check needs your attention.');
 const inChat=e=>{for(let n=e;n;n=n.parentElement){const id=n.id||'';if(id.startsWith('chat_panel:')||id.startsWith('chat_panel_button:'))return true;}return false;};
 const idOf=a=>{try{const p=new URL(a.getAttribute('href'),location.href);return p.protocol==='https:'&&['www.torn.com','torn.com'].includes(p.hostname)?Number(p.searchParams.get('XID')):0;}catch{return 0;}};
 const auth=new Set(),sidebar=new Set(),named=new Set();
 for(const s of document.querySelectorAll('script[uid][name]')){const id=Number(s.getAttribute('uid'));if(Number.isSafeInteger(id)&&id>0&&clean(s.getAttribute('name')))auth.add(id);}
 for(const a of document.querySelectorAll('a[href*="profiles.php"]')){
  if(inChat(a))continue;
  if([a.getAttribute('aria-label'),a.getAttribute('title'),a.textContent].some(t=>/^(name|username)\s*:/i.test(clean(t)))){const id=idOf(a);if(id>0)auth.add(id);}
 }
 for(const a of document.querySelectorAll('#sidebar a[href*="profiles.php"],#sidebarroot a[href*="profiles.php"],[class*="sidebar"] a[href*="profiles.php"]')){
  if(inChat(a))continue;const id=idOf(a);if(!Number.isSafeInteger(id)||id<=0)continue;sidebar.add(id);
  const label=clean(a.textContent).toLowerCase(),self=clean(request.name).toLowerCase();if(self&&(label===self||label==='name: '+self))named.add(id);
 }
 const owner=auth.size===1?[...auth][0]:auth.size>1?null:named.size===1?[...named][0]:sidebar.size===1?[...sidebar][0]:null;
 if(owner===null)return fail('Waiting for the logged-in account identity.',true);
 if(owner!==Number(request.owner))return fail('The Blackjack browser belongs to another account. No bet placed.');

 const ready=sel=>[...document.querySelectorAll(sel)].filter(e=>visible(e)&&!e.disabled&&e.getAttribute('aria-disabled')!=='true');
 const hit=ready('#hit'),stand=ready('#stand'),players=[...document.querySelectorAll('.player-cards')].filter(visible),dealers=[...document.querySelectorAll('.dealer-cards')].filter(visible);
 const ranks=root=>[...root.querySelectorAll('div[class*="card-"], [data-rank]')].filter(visible).map(e=>{const m=String(e.className).match(/(?:^|\s)card-[a-z]+-(10|[2-9TJQKA])(?:\s|$)/i);const r=(m?.[1]||e.getAttribute('data-rank')||'').toUpperCase();return r==='A'?11:/^[TJQK]$/.test(r)?10:/^(10|[2-9])$/.test(r)?Number(r):null;});
 const cards=players.length===1?ranks(players[0]):[],dealer=dealers.length===1?ranks(dealers[0]).filter(Boolean):[],active=hit.length===1&&stand.length===1;
 const inputs=ready('input#bet, input#betAmount, input[name="bet"], input[name="bet_amount"]'),deals=ready('#deal, #start, #start-game, #deal-button');
 const insurance=ready('#no-insurance, #insurance-no, #decline-insurance');
 const fingerprint=JSON.stringify([cards,dealer,active]);
 if(request.action==='inspect')return {ok:true,active,declineInsurance:insurance.length===1,cards,dealer:dealer.length===1?dealer[0]:0,fingerprint,ready:!active&&insurance.length===0&&inputs.length===1&&deals.length===1,note:players.length>1?'Split hands are unsupported by this batch.':''};
 if(request.action==='declineInsurance'){if(insurance.length!==1||active)return fail('Insurance prompt changed.');insurance[0].click();return {ok:true};}
 if(request.action==='prepare'){
  if(active||insurance.length||inputs.length!==1||deals.length!==1)return fail('One bet field and one Deal control are required. No bet placed.');
  const value=Number(request.bet),input=inputs[0];if(!Number.isSafeInteger(value)||value<1||(input.min&&value<Number(input.min))||(input.max&&value>Number(input.max)))return fail('Stake is outside the table limits.');
  const setter=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;setter.call(input,String(value));input.dispatchEvent(new Event('input',{bubbles:true}));input.dispatchEvent(new Event('change',{bubbles:true}));return {ok:true};
 }
 if(request.action==='deal'){
  if(active||insurance.length||inputs.length!==1||deals.length!==1||Number(inputs[0].value)!==Number(request.bet))return fail('Bet/Deal state changed. No repeated bet.');deals[0].click();return {ok:true};
 }
 if(!active||fingerprint!==request.fingerprint||players.length!==1||cards.length<2||cards.some(x=>!x)||dealer.length!==1)return fail('Hand changed or is not a supported player turn.');
 const button=request.action==='hit'?hit[0]:request.action==='stand'?stand[0]:null;if(!button)return fail('Unsupported action.');button.click();return {ok:true};
})()
