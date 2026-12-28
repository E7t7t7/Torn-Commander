using System.Text.Json;
namespace TornCommander;
public sealed partial class MainForm {
 private readonly Dictionary<string,CrimeLoopJournal> _crimeJournals=new();
 private bool _crimeLoopBusy,_crimeLoopStop;private string _crimeLoopProfile="";
 private readonly Dictionary<string,BrowserTab> _crimeLoopTabs=new();
 private CrimeReading? _crimeLoopReading;
 private CrimeLoopJournal CrimeJournal(string profile){
  if(!_crimeJournals.TryGetValue(profile,out var j)){j=IntelStore.Load(profile,"crime-loop",new CrimeLoopJournal());if(j.State=="running")j.State="paused";_crimeJournals[profile]=j;}return j;
 }
 private void SaveCrime(string profile,CrimeLoopJournal j){IntelStore.Save(profile,"crime-loop",j);UpdateModernDashboard();}
 private object CrimeLoopDashboard(){
  var j=CrimeJournal(CurrentProfileId);var rows=j.History.Where(x=>x.Crime==j.Options.Crime).ToList();
  return new{profileId=CurrentProfileId,busy=_crimeLoopBusy,state=j.State,note=j.Note,options=j.Options,heat=_crimeLoopProfile==CurrentProfileId?_crimeLoopReading?.Heat:null,pending=j.Pending.Length>0,
   actions=j.SessionActions,nerveSpent=j.SessionNerve,nerve=j.AvailableNerve,cash=rows.Sum(x=>x.Cash),
   rows=rows.TakeLast(20).Reverse(),
   evidence="Recommendations rank this account's recent observed skill gain or cash rewards per nerve after three samples. With no history: closest ready burglary target, or gather/demo/win at your thresholds. Cracking prioritizes completed passwords, then started jobs; it does not guess characters or claim guaranteed profits. Cash excludes unpriced loot and is not net profit; confidence is not an exact success chance."};
 }
 private async Task<T> CrimeJs<T>(BrowserTab tab,string expression){
  string? raw;
  try{raw=await tab.ExecuteScriptAsync(expression).WaitAsync(TimeSpan.FromSeconds(8));}
  catch(TimeoutException){throw new InvalidDataException("Torn crime page stopped responding. The session was released; any pending action remains unverified and will not be repeated.");}
  return JsonSerializer.Deserialize<T>(raw??"null",new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Crime page did not respond.");
 }
 private async Task<string> CrimeApi(string path,string key,string operation){
  using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));
  try{return await _api.FetchEndpointAsync(path,key,deadline.Token,fresh:true);}
  catch(OperationCanceledException) when(deadline.IsCancellationRequested){throw new InvalidDataException(operation+" timed out. The session was released; any pending action remains unverified and will not be repeated.");}
 }
 private async Task CrimeScript(BrowserTab tab,string code){
  try{await tab.ExecuteScriptAsync(code).WaitAsync(TimeSpan.FromSeconds(8));}
  catch(TimeoutException){throw new InvalidDataException("Torn crime page injection timed out. The session was released; no pending action was retried.");}
 }
 private async Task HandleCrimeLoop(string action,JsonElement request){
  string profile=ReadWorkerString(request,"profileId");if(profile!=CurrentProfileId)return;var j=CrimeJournal(profile);
  try{
   if(action=="crimePause"||action=="crimeStop"){_crimeLoopStop=true;j.State=action=="crimeStop"?"stopped":"paused";j.Note="Stopping after the pending result, if any. No next action will start.";SaveCrime(profile,j);return;}
   if(action=="crimeClear"){
    if(_crimeLoopBusy)throw new InvalidDataException("Pause and wait for the current action first.");
    if(_crimeLoopTabs.TryGetValue(profile,out var recoveryTab)&&_browserTabObjects.Contains(recoveryTab))await recoveryTab.ExecuteScriptAsync("window.__tcCrimeLoop?.acknowledge("+JsonSerializer.Serialize(j.Pending)+")");
    j.Pending="";j.PendingChoice=null;j.PendingNerveBefore=null;j.State="paused";j.Note="Interrupted action cleared after your review. A fresh session is required.";SaveCrime(profile,j);return;
   }
   if(_crimeLoopBusy)throw new InvalidDataException("A crime session is already checking an action.");
   var options=request.TryGetProperty("options",out var o)?JsonSerializer.Deserialize<CrimeLoopOptions>(o.GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??j.Options:j.Options;options.Validate();
   if(action=="crimeResume")options=j.Options;
   if(j.Options.Crime!=options.Crime)j.LastSkill=null;j.Options=options;
   if(action=="crimeOpen"){var url=TornRoutes.Crimes+"#/"+options.Crime;if(Active()==null)await AddBrowserTabAsync(url);else NavigateActive(url);j.Note="Crime page opened. Select a burglary property or hustling game if needed. Preview is optional; Start session scans the live page.";SaveCrime(profile,j);return;}
   if(action=="crimeStart"){
    var active=Active();var current=active?.WebView.Source;
    var onCrimePage=current!=null&&current.Scheme=="https"&&TornRoutes.IsTornHost(current.Host)&&current.AbsolutePath=="/page.php"&&System.Web.HttpUtility.ParseQueryString(current.Query).Get("sid")?.Equals("crimes",StringComparison.OrdinalIgnoreCase)==true;
    if(!onCrimePage){var url=TornRoutes.Crimes+"#/"+options.Crime;if(active==null)await AddBrowserTabAsync(url);else NavigateActive(url);j.State="paused";j.Note="Opened the selected crime page. Choose a target game/property if required, then press Start session. No nerve was used.";SaveCrime(profile,j);return;}
   }
   // Opening/navigating is safe even when an earlier action is unresolved. Keep the pending lock for scans and actions after the game page is available.
   if(j.Pending.Length>0&&action!="crimeResume")throw new InvalidDataException("A previous action is unverified. Resume to check its receipt or review Torn before clearing it.");
   var tab=Active()??throw new InvalidDataException("Open this crime in the game browser.");
   _crimeLoopTabs[profile]=tab;_crimeLoopBusy=true;_crimeLoopProfile=profile;_crimeLoopStop=false;
   try{
    var key=CredentialManager.LoadApiKey(profile)??throw new InvalidDataException("Save this account's Torn API key first.");
    using var owner=JsonDocument.Parse(await CrimeApi("user/profile",key,"Torn account verification"));j.Player=owner.RootElement.GetProperty("profile").GetProperty("id").GetInt32();j.PlayerName=owner.RootElement.GetProperty("profile").GetProperty("name").GetString()??"";
    string code=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"BundledScripts","Torn_Crime_Loop.js"));
    await CrimeScript(tab,code);
    if(j.Pending.Length>0){
     var pendingPage=await CrimeJs<CrimeReading>(tab,"window.__tcCrimeLoop.read("+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(j.PlayerName)+")");
     if(!pendingPage.Ok||pendingPage.Owner!=j.Player)throw new InvalidDataException(pendingPage.Note.Length>0?pendingPage.Note:"Selected Torn account could not be verified for the pending action.");
     await VerifyCrimeResult(profile,tab,j,key);
    }
    using var bars=JsonDocument.Parse(await CrimeApi("user/bars",key,"Torn nerve check"));j.AvailableNerve=bars.RootElement.GetProperty("bars").GetProperty("nerve").GetProperty("current").GetInt32();
    _crimeLoopReading=await CrimeJs<CrimeReading>(tab,"window.__tcCrimeLoop.read("+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(j.PlayerName)+")");
    if(!_crimeLoopReading.Ok)throw new InvalidDataException(_crimeLoopReading.Note);
    if(action=="crimeScan"){j.Note=_crimeLoopReading.Note+" "+_crimeLoopReading.Choices.Count+" candidate action(s).";SaveCrime(profile,j);return;}
    if(action=="crimeStart"){j.SessionActions=0;j.SessionNerve=0;j.LastSkill=null;}
    j.State="running";
    while(!_crimeLoopStop&&profile==CurrentProfileId&&Active()==tab){
     _crimeLoopReading=await CrimeJs<CrimeReading>(tab,"window.__tcCrimeLoop.read("+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(j.PlayerName)+")");
     if(!_crimeLoopReading.Ok)throw new InvalidDataException(_crimeLoopReading.Note);
     var next=CrimeLoopPlanner.Next(_crimeLoopReading,options,j.History,j.SessionNerve,j.SessionActions,j.AvailableNerve);
     if(next==null){j.State="complete";var suggested=options.Crime=="cracking"?_crimeLoopReading.Choices.Where(c=>!string.IsNullOrEmpty(c.Suggestion)).Select(c=>c.Target+" -> "+c.Suggestion).ToList():new List<string>();j.Note=suggested.Count>0?"Unique helper suggestion available. Review the word in Torn before further brute force. "+string.Join("; ",suggested):_crimeLoopReading.Choices.Count==0&&j.SessionActions==0?"No eligible game or target is open. Select a burglary property or hustling game, then press Start session again. No nerve was used.":"Stopped at your nerve reserve, budget/action limit, or no eligible visible target. Open another target/game and scan if needed.";break;}
     j.Pending=Guid.NewGuid().ToString("N");j.PendingChoice=next;j.PendingNerveBefore=j.AvailableNerve;j.Note="Next: "+next.Action+" â€” "+next.Target+" ("+next.Cost+" nerve). Waiting for one result.";SaveCrime(profile,j);
     var ack=await CrimeJs<CrimeReceipt>(tab,"window.__tcCrimeLoop.start("+JsonSerializer.Serialize(j.Pending)+","+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(next.Key)+","+JsonSerializer.Serialize(j.PlayerName)+")");
     if(!ack.Ok)throw new InvalidDataException(ack.Note);
     await VerifyCrimeResult(profile,tab,j,key);
     if(j.State=="paused")break;
     await Task.Delay(650);
    }
    if(j.State=="running"){j.State="paused";j.Note="Paused. The next action has not started.";}
   }finally{_crimeLoopBusy=false;SaveCrime(profile,j);}
  }catch(Exception ex){j.State="paused";j.Note=ex is InvalidDataException?ex.Message:"Crime check failed. Check API access or page loading. No pending action was retried.";SaveCrime(profile,j);}
 }
 private async Task VerifyCrimeResult(string profile,BrowserTab tab,CrimeLoopJournal j,string key){
  var until=DateTime.UtcNow.AddSeconds(25);var nerveFallbackAt=DateTime.UtcNow.AddSeconds(3);bool nerveFallbackChecked=false;
  while(DateTime.UtcNow<until){
   if(profile!=CurrentProfileId||Active()!=tab)throw new InvalidDataException("Account or game tab changed. Pending crime was not repeated.");
   var receipt=await CrimeJs<CrimeReceipt>(tab,"window.__tcCrimeLoop?.get("+JsonSerializer.Serialize(j.Pending)+")");
   if(receipt.Done){
    CrimeLoopPlanner.Record(j,receipt);j.Note=receipt.Note;
    if(receipt.Critical){j.State="paused";j.Note="Torn reports a critical/blocked result. Review the game before resuming.";}
    SaveCrime(profile,j);return;
   }
   if(!nerveFallbackChecked&&DateTime.UtcNow>=nerveFallbackAt){
    nerveFallbackChecked=true;var expected=j.PendingChoice?.Cost??0;var before=j.PendingNerveBefore??j.AvailableNerve;
    if(expected>0){
     try{
      using var bars=JsonDocument.Parse(await CrimeApi("user/bars",key,"Pending-action nerve check"));
      int after=bars.RootElement.GetProperty("bars").GetProperty("nerve").GetProperty("current").GetInt32();
      if(before-after==expected){
       var fallback=new CrimeReceipt{Done=true,Ok=true,Token=j.Pending,Nerve=after,Detailed=false,Note="Torn’s nerve balance confirmed this action; the detailed game receipt was missed."};
       CrimeLoopPlanner.Record(j,fallback);j.Note="Action confirmed by the exact nerve cost from Torn. Result details were unavailable, so no earnings or skill reward was recorded.";
       SaveCrime(profile,j);return;
      }
     }catch{}
    }
   }
   await Task.Delay(200);
  }
  throw new InvalidDataException("Crime result was not verified within 25 seconds. Torn’s nerve check did not match the one action cost, so no repeat click was made. Resume checks the same pending receipt; review Torn before clearing it.");
 }
}

