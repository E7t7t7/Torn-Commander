// Opaque encrypted mailboxes. No Torn/FFScouter credentials or Discord tokens.
const headers={'content-type':'application/json','cache-control':'no-store','access-control-allow-origin':'*','access-control-allow-methods':'GET, POST, OPTIONS','access-control-allow-headers':'Authorization, Content-Type, X-Relay-Key'};
const reply=(value,status=200)=>new Response(JSON.stringify(value),{status,headers});
export default {async fetch(request,env){
 try{
  if(request.method==='OPTIONS')return reply({});
  if(!env.INSTALL_KEY||request.headers.get('x-relay-key')!==env.INSTALL_KEY)return reply({error:'Installation key required'},401);
  const url=new URL(request.url),token=(request.headers.get('authorization')||'').match(/^Bearer ([A-Za-z0-9+/]{43}=)$/)?.[1];
  if(!token)return reply({error:'Unauthorized'},401);
  if(!['/queue','/receipt'].includes(url.pathname)||url.search)return reply({error:'Not found'},404);
  // The unguessable bearer selects a mailbox. Never log it or place it in URLs.
  const digest=await crypto.subtle.digest('SHA-256',new TextEncoder().encode(token));
  const id=env.MAILBOX.idFromName(Array.from(new Uint8Array(digest),b=>b.toString(16).padStart(2,'0')).join(''));
  return env.MAILBOX.get(id).fetch(request);
 }catch{return reply({error:'Relay unavailable'},503);}
}};
export class Mailbox{
 constructor(state){this.state=state;}
 async fetch(request){return this.state.blockConcurrencyWhile(async()=>{
  const now=Date.now(),url=new URL(request.url);let rows=await this.state.storage.get('rows')||[];
  rows=rows.filter(x=>x.expires>now);
  if(request.method==='GET')return reply(url.pathname==='/queue'?{orders:rows.filter(x=>!x.receipt).map(x=>x.envelope)}:{receipts:rows.filter(x=>x.receipt).map(x=>({Id:x.envelope.Id,...x.receipt}))});
  if(request.method!=='POST')return reply({error:'Method not allowed'},405);
  if(Number(request.headers.get('content-length')||0)>12000)return reply({error:'Too large'},413);
  const raw=await request.text();if(raw.length>12000)return reply({error:'Too large'},413);
  let b;try{b=JSON.parse(raw);}catch{return reply({error:'Invalid JSON'},400);}
  if(!/^[a-f0-9]{32}$/.test(b.Id||''))return reply({error:'Invalid ID'},400);
  const previous=rows.find(x=>x.envelope.Id===b.Id);
  if(url.pathname==='/queue'){
   if(!/^[A-Za-z0-9+/]{16}$/.test(b.Iv||'')||typeof b.Data!=='string'||b.Data.length<24||b.Data.length>8192||!/^[A-Za-z0-9+/]+={0,2}$/.test(b.Data))return reply({error:'Invalid envelope'},400);
   if(previous){if(previous.envelope.Iv!==b.Iv||previous.envelope.Data!==b.Data)return reply({error:'ID conflict'},409);return reply({accepted:true,duplicate:true});}
   if(rows.length>=50)return reply({error:'Mailbox full'},429);
   rows.push({envelope:{Id:b.Id,Iv:b.Iv,Data:b.Data},expires:now+3600000});
  }else{
   if(!previous)return reply({error:'Order not found'},404);
   if(typeof b.Status!=='string'||b.Status.length>80||!Number.isInteger(b.Delivered)||b.Delivered<0||b.Delivered>1000)return reply({error:'Invalid receipt'},400);
   previous.receipt={Status:b.Status,Delivered:b.Delivered};
  }
  await this.state.storage.put('rows',rows);await this.state.storage.setAlarm(now+3600000);return reply({accepted:true});
 });}
 async alarm(){const rows=(await this.state.storage.get('rows')||[]).filter(x=>x.expires>Date.now());if(rows.length){await this.state.storage.put('rows',rows);await this.state.storage.setAlarm(Math.min(...rows.map(x=>x.expires)));}else await this.state.storage.deleteAll();}
}
