// Torn Commander city-map scanner. One original pickup event per explicit user command; never loops or requests pickup endpoints.
(() => {
 'use strict';
 const key='__TornCommanderCity';
 const version=19;
 if(window[key]?.version===version)return;
 try{window[key]?.clear?.();}catch(_){}
 let entries=[],highlights=null,lastMap=null,styled=[],pending=null,ticket="";
 const attempted=new WeakSet();
 const alive=e=>e.marker?!!(e.map&&typeof e.map.hasLayer==="function"&&e.map.hasLayer(e.marker)):!!(e.el&&e.el.isConnected);
 const here=()=>location.protocol==='https:'&&['www.torn.com','torn.com'].includes(location.hostname)&&location.pathname==='/city.php';
 function clear(){
  ticket="";
  if(highlights&&lastMap){try{lastMap.removeLayer(highlights);}catch(_){}}
  highlights=null;lastMap=null;
  for(const [el,old] of styled){if(el&&el.style)el.style.outline=old;}styled=[];entries=[];
 }
 function idFrom(value,city){
  try{const u=new URL(String(value),location.href);if(!['www.torn.com','torn.com'].includes(u.hostname))return 0;
   const m=u.pathname.match(city?/\/city_items\/([0-9]+)\//:/\/images\/items\/([0-9]+)\//);
   const id=m?Number(m[1]):0;return Number.isSafeInteger(id)&&id>0&&id<=2147483647?id:0;
  }catch(_){return 0;}
 }
 function numericId(value){
  const n=Number(value);return Number.isSafeInteger(n)&&n>0&&n<=2147483647?n:0;
 }
 function nodeItemId(node){
  if(!node)return 0;
  for(const key of ['data-item-id','data-itemid','data-city-item-id']){
   const value=node.getAttribute?.(key);const id=numericId(value);if(id)return id;
  }
  return 0;
 }
 function nodeUrls(node){
  const urls=[];if(!node)return urls;
  const add=value=>{
   if(!value)return;
   const text=String(value);urls.push(text);
   const start=text.indexOf('url(');
   if(start>=0){let inner=text.slice(start+4).split(')')[0].trim();if((inner.startsWith(String.fromCharCode(34))&&inner.endsWith(String.fromCharCode(34)))||(inner.startsWith(String.fromCharCode(39))&&inner.endsWith(String.fromCharCode(39))))inner=inner.slice(1,-1);if(inner)urls.push(inner);}
  };
  for(const value of [node.currentSrc,node.src,node.href,node.getAttribute?.('src'),node.getAttribute?.('href'),node.getAttribute?.('style'),node.style?.backgroundImage])add(value);
  try{const bg=getComputedStyle(node).backgroundImage;if(bg&&bg!=='none')add(bg);}catch(_){}
  for(const image of node.querySelectorAll?.('img, [style*="city_items"], [style*="/images/items/"]')||[]){
   for(const value of [image.currentSrc,image.src,image.getAttribute?.('src'),image.getAttribute?.('style'),image.style?.backgroundImage])add(value);
   try{const bg=getComputedStyle(image).backgroundImage;if(bg&&bg!=='none')add(bg);}catch(_){}
  }
  return urls;
 }
 function mapCandidate(){
  const candidates=[window.torn?.map?.lmap,window.torn?.map?.map,window.cityMap,window.city_map,window.map];
  for(const container of document.querySelectorAll('.leaflet-container')||[])
   candidates.push(container?._leaflet_map,container?._map,container?.__leafletMap);
  return candidates.find(value=>value&&typeof value.eachLayer==='function')||null;
 }
 function scan(){
  clear();
  if(!here())return {state:'wrong-page',note:'Open City Map in the selected account, then press Scan City.',items:[]};
  const map=mapCandidate();
  const addMarker=(layer,ownerMap)=>{
   if(!layer||typeof layer.getLatLng!=='function')return;
   const options=layer.options||{},icon=options.icon?.options||{};
   const itemId=[options.itemId,options.item_id,options.cityItemId,layer.itemId,layer._itemId,nodeItemId(layer._icon),...nodeUrls(layer._icon).map(u=>idFrom(u,true)||idFrom(u,false))].map(numericId).find(Boolean);
   const urls=[];
   if(Array.isArray(options.iconUrls))urls.push(...options.iconUrls);
   if(options.iconUrl)urls.push(options.iconUrl);
   if(icon.iconUrl)urls.push(icon.iconUrl);
   urls.push(...nodeUrls(layer._icon));
   const id=itemId||urls.map(u=>idFrom(u,true)||idFrom(u,false)).find(Boolean);
   if(!id||entries.some(e=>e.marker===layer))return;
   const pos=layer.getLatLng();
   if(!pos||!Number.isFinite(pos.lat)||!Number.isFinite(pos.lng))return;
   entries.push({id,marker:layer,map:ownerMap,pos,name:String(options.title||options.alt||'').slice(0,100)});
  };
  if(map){
   map.eachLayer(layer=>addMarker(layer,map));
   lastMap=map;
   if(window.L&&typeof L.layerGroup==='function'&&typeof L.circleMarker==='function'){
    highlights=L.layerGroup().addTo(map);
    for(const e of entries)L.circleMarker(e.pos,{radius:18,color:'#54d6c1',weight:3,fillOpacity:0.12,interactive:false}).addTo(highlights);
   }
  }
  const selectors='.leaflet-container img, .leaflet-marker-icon, img.map-user-item-icon, img[src*="/images/city_items/"], [data-item-id], [data-itemid], [data-city-item-id], [style*="/images/city_items/"], [style*="/city_items/"]';
  for(const el of document.querySelectorAll(selectors)){
   const id=nodeItemId(el)||nodeUrls(el).map(u=>idFrom(u,true)||idFrom(u,false)).find(Boolean);
   if(!id||!el.isConnected||entries.some(e=>e.marker===el||e.el===el))continue;
   entries.push({id,el,name:String(el.alt||el.title||el.getAttribute?.('aria-label')||'').slice(0,100)});
   if(el.style){styled.push([el,el.style.outline]);el.style.outline='3px solid #54d6c1';}
  }
  const container=document.querySelector('.leaflet-container');
  const ready=!!map||!!container||entries.length>0;
  ticket='city_'+Date.now()+'_'+Math.random().toString(36).slice(2);
  if(pending&&!alive(pending))pending=null;
  return {state:ready?'scanned':'not-ready',pending:!!pending,ticket,note:!ready?'City map is still loading. Leave Map selected and Commander will retry briefly.':pending?'Pickup still pending. If Torn shows a confirmation, complete it manually. Press again after the marker disappears; it will not be clicked twice.':entries.length?'Press Collect next item once for one original item action. Each next item needs another press; any Torn confirmation stays manual.':'The map loaded, but no city-item markers are visible yet. Scan again after the map finishes rendering.',observedUtc:new Date().toISOString(),items:entries.map((e,index)=>({index,id:e.id,name:e.name||'Item #'+e.id}))};
 }
 function focus(index){
  if(!here()||!Number.isInteger(index)||!entries[index])return false;
  const e=entries[index];
  if(e.marker){if(!lastMap||typeof lastMap.hasLayer!=='function'||!lastMap.hasLayer(e.marker))return false;lastMap.panTo(e.pos);return true;}
  if(!e.el||!e.el.isConnected)return false;e.el.scrollIntoView({block:'center',inline:'center'});return true;
 }
 function collectNext(expectedTicket){
  if(!here()||document.hidden)return {state:'blocked',note:'Keep the selected City Map visible before collecting.',items:[]};
  if(!expectedTicket||expectedTicket!==ticket)return {state:'stale',note:'This click belongs to an old scan. Scan City again; no item was clicked.',items:[]};
  ticket=''; // Consume the command before any page event; rapid duplicate messages cannot repeat it.
  if(pending&&alive(pending)){const result=scan();result.state='waiting';return result;}
  pending=null;
  const next=entries.find(e=>alive(e)&&!attempted.has(e.marker||e.el));
  if(!next){const result=scan();result.note='No unattempted item remains in the scanned map. Scan again or check Torn’s visible result.';return result;}
  const control=next.marker||next.el;
  if(next.marker&&typeof next.marker.fire!=='function'||next.el&&typeof next.el.click!=='function'){const result=scan();result.note='This marker has no supported pickup action. Use Show on map and click it manually.';return result;}
  pending=next;attempted.add(control);
  try{
   if(next.marker)next.marker.fire('click');else next.el.click();
  }catch(_){const result=scan();result.state='uncertain';result.note='The item action did not finish normally. Check Torn’s result manually; it will not be retried automatically.';return result;}
  const result=scan();
  result.state=pending?'waiting':'dispatched';
  result.note=pending?'One item action sent. Wait for Torn; complete any visible confirmation manually. Press again to check and move to the next item.':'One item action sent; its marker disappeared. Check Torn’s receipt. Press again for the next item.';
  return result;
 }
 window[key]={version,scan,focus,clear,collectNext};
})();
