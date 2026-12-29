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
   answers=_crimeLoopProfile==CurrentProfileId&&j.Options.Crime=="cracking"&&_crimeLoopReading?.Owner==j.Player?_crimeLoopReading.Answers:null,
   rows=rows.TakeLast(20).Reverse().Select(x=>new {action=x.Action,target=x.Target,nerve=x.Nerve,cash=x.Cash,skillGain=x.SkillGain,helperNote=x.HelperNote}),
   evidence="Recommendations rank this account's recent observed skill gain or cash rewards per nerve after three samples. With no history: closest ready burglary target, or gather/demo/win at your thresholds. Cracking normally leaves solved words for manual entry and spends reveal nerve on unfinished jobs. Cash excludes unpriced loot and is not net profit; confidence is not an exact success chance."};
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
  string profile=ReadWorkerString(request,"profileId");if(!profile.Equals(CurrentProfileId,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Crime command account mismatch. Select the matching Commander profile and retry; no action was started.");var j=CrimeJournal(profile);
  if(_crimeLoopBusy&&((action!="crimePause"&&action!="crimeStop")||profile!=_crimeLoopProfile))return;
  try{
   if(action=="crimeEntryPreference"){
    j.Options.AllowCrackingLetterEntry=request.GetProperty("options").GetProperty("allowCrackingLetterEntry").GetBoolean();
    SaveCrime(profile,j);return;
   }
   if(action=="crimePause"||action=="crimeStop"){_crimeLoopStop=true;j.State=action=="crimeStop"?"stopped":"paused";j.Note="Stopping after the pending result, if any. No next action will start.";SaveCrime(profile,j);return;}
   if(action=="crimeClear"){
    if(_crimeLoopBusy)throw new InvalidDataException("Pause and wait for the current action first.");
    // Clearing a reviewed local pending receipt must not wait on a possibly
    // stalled Torn page script. New actions use unique tokens, so an old
    // in-page receipt cannot be mistaken for the next action.
    j.Pending="";j.PendingChoice=null;j.PendingNerveBefore=null;j.State="paused";j.Note="Interrupted action cleared after your review. A fresh session is required.";SaveCrime(profile,j);return;
   }
   if(action=="crimeScan"&&j.Pending.Length>0)return;
   var options=request.TryGetProperty("options",out var o)?JsonSerializer.Deserialize<CrimeLoopOptions>(o.GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??j.Options:j.Options;options.Validate();
   if(action=="crimeResume"||j.Pending.Length>0)options=j.Options;
   if(j.Options.Crime!=options.Crime)j.LastSkill=null;j.Options=options;
   if(action=="crimeOpen"){var url=TornRoutes.Crimes+"#/"+options.Crime;if(Active()==null)await AddBrowserTabAsync(url);else NavigateActive(url);j.Note="Crime page opened. Select a burglary property or hustling game if needed. Preview is optional; Start session scans the live page.";SaveCrime(profile,j);return;}
   if(action=="crimeStart"){
    var active=Active();var current=active?.WebView.Source;
    var onCrimePage=current!=null&&current.Scheme=="https"&&TornRoutes.IsTornHost(current.Host)&&current.AbsolutePath=="/page.php"&&System.Web.HttpUtility.ParseQueryString(current.Query).Get("sid")?.Equals("crimes",StringComparison.OrdinalIgnoreCase)==true;
    if(!onCrimePage){var url=TornRoutes.Crimes+"#/"+options.Crime;if(active==null)await AddBrowserTabAsync(url);else NavigateActive(url);j.State="paused";j.Note="Opened the selected crime page. Choose a target game/property if required, then press Start session. No nerve was used.";SaveCrime(profile,j);return;}
   }
   // Opening/navigating is safe even when an earlier action is unresolved. Keep the pending lock for scans and actions after the game page is available.
   // Start is also a safe recovery entry point: the pending branch above checks
   // Torn's existing receipt and never dispatches the pending action again.
   // Requiring Resume here made Start appear inert after a timeout/restart.
   if(j.Pending.Length>0&&action!="crimeResume"&&action!="crimeStart")throw new InvalidDataException("A previous action is unverified. Press Resume / check pending result, or review Torn before clearing it.");
   var tab=Active()??throw new InvalidDataException("Open this crime in the game browser.");
   _crimeLoopTabs[profile]=tab;_crimeLoopBusy=true;_crimeLoopProfile=profile;_crimeLoopReading=null;_crimeLoopStop=false;
   bool letterEntryArmed=false;
   try{
    j.State="checking";j.Note=action=="crimeScan"?"Preview received. Checking the open Torn account and visible controls…":"Start received. Checking the open Torn account and visible controls…";SaveCrime(profile,j);
    var key=CredentialManager.LoadApiKey(profile)??throw new InvalidDataException("Save this account's Torn API key first.");
    if(j.Player<=0){using var owner=JsonDocument.Parse(await CrimeApi("user/profile",key,"Torn account verification"));j.Player=owner.RootElement.GetProperty("profile").GetProperty("id").GetInt32();j.PlayerName=owner.RootElement.GetProperty("profile").GetProperty("name").GetString()??"";}
    string code=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"BundledScripts","Torn_Crime_Loop.js"));
    await CrimeScript(tab,code);
    _crimeLoopReading=await CrimeJs<CrimeReading>(tab,"window.__tcCrimeLoop.read("+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(j.PlayerName)+")");
    if(!_crimeLoopReading.Ok||_crimeLoopReading.Owner!=j.Player)throw new InvalidDataException(_crimeLoopReading.Note.Length>0?_crimeLoopReading.Note:"Selected Torn account could not be verified on the open crime page.");
    if(j.Pending.Length>0){
     await VerifyCrimeResult(profile,tab,j,key);
     if(j.State=="paused"||_crimeLoopStop)return;
    }
    if(_crimeLoopReading.Nerve is int pageNerve)j.AvailableNerve=pageNerve;
    else{using var bars=JsonDocument.Parse(await CrimeApi("user/bars",key,"Torn nerve check"));j.AvailableNerve=bars.RootElement.GetProperty("bars").GetProperty("nerve").GetProperty("current").GetInt32();}
    if(action=="crimeScan"){j.State="idle";j.Note=_crimeLoopReading.Note+" "+_crimeLoopReading.Choices.Count+" candidate action(s).";SaveCrime(profile,j);return;}
    if(action=="crimeStart"){j.SessionActions=0;j.SessionNerve=0;j.LastSkill=null;}
    j.State="running";
    var helperWait=new System.Diagnostics.Stopwatch();
    while(!_crimeLoopStop&&profile==CurrentProfileId&&Active()==tab){
     _crimeLoopReading=await CrimeJs<CrimeReading>(tab,"window.__tcCrimeLoop.read("+JsonSerializer.Serialize(options.Crime)+","+j.Player+","+JsonSerializer.Serialize(j.PlayerName)+")");
     if(!_crimeLoopReading.Ok)throw new InvalidDataException(_crimeLoopReading.Note);
     var next=CrimeLoopPlanner.Next(_crimeLoopReading,options,j.History,j.SessionNerve,j.SessionActions,j.AvailableNerve);
     if(next==null){j.State="complete";j.Note=CrimeLoopPlanner.LimitReason(j)??(options.Crime=="cracking"&&_crimeLoopReading.Answers.Count>0?"No more eligible reveals. Your answers are listed below for manual entry.":_crimeLoopReading.Choices.Count==0&&j.SessionActions==0?"Open an eligible target on the selected crime page, then press Start session.":"Stopped at your nerve reserve, budget/action limit, or no eligible visible target.");break;}
     if(next.Action=="brute-force"&&next.HelperPending){
      if(!helperWait.IsRunning){helperWait.Start();j.Note=next.Target+": "+next.HelperNote;SaveCrime(profile,j);}
      if(helperWait.Elapsed>=TimeSpan.FromSeconds(5))
       throw new InvalidDataException(next.Target+": "+next.HelperNote+" Check the helper panel in Torn, then resume. No additional nerve spent.");
      await Task.Delay(300);
      continue;
     }
     if(options.PauseOnMultipleWords&&next.Action=="brute-force"&&next.HelperWords.Count>1){
      j.State="paused";j.Note=next.Target+" has several suggestions: "+string.Join(", ",next.HelperWords)+". Choose a word on the Torn page before resuming.";
      break;
     }
     helperWait.Reset();
     string token=Guid.NewGuid().ToString("N");
     string arguments=string.Join(",",JsonSerializer.Serialize(token),JsonSerializer.Serialize(options.Crime),
      j.Player.ToString(System.Globalization.CultureInfo.InvariantCulture),JsonSerializer.Serialize(next.Key),
      JsonSerializer.Serialize(j.PlayerName),JsonSerializer.Serialize(next.Suggestion),JsonSerializer.Serialize(options.PauseOnMultipleWords),
      JsonSerializer.Serialize(options.AllowCrackingLetterEntry));
     bool playerDispatched=false;
     if(next.Action=="enter-and-crack"){
      int length=next.Length??0;
      if(length is <1 or >16)throw new InvalidDataException("Unexpected number of cracking slots.");
      if(!options.AllowCrackingLetterEntry)throw new InvalidDataException("Manual entry is enabled for this account.");
      letterEntryArmed=true;
      await WebViewPasteGuard.SetPuzzleEntryAsync(tab.WebView,true);
      while(true){
       if(_crimeLoopStop||CurrentProfileId!=profile||Active()!=tab)break;
       var step=await CrimeJs<CrimeInputStep>(tab,"window.__tcCrimeLoop.prepare("+arguments+")");
       if(!step.Ok)throw new InvalidDataException(step.Note);
       if(step.Done){playerDispatched=step.Dispatched;break;}
       if(!step.WaitingForPlayer)throw new InvalidDataException("The job returned an unrecognized letter-entry state. Check its current board.");
       if(j.Note!=step.Note){j.Note=step.Note;SaveCrime(profile,j);}
       await Task.Delay(400);
      }
      await WebViewPasteGuard.SetPuzzleEntryAsync(tab.WebView,false);
      letterEntryArmed=false;
     }
     if(_crimeLoopStop||CurrentProfileId!=profile||Active()!=tab){
      if(next.Action=="enter-and-crack"&&!playerDispatched){
       var cancelled=await CrimeJs<CrimeInputStep>(tab,"window.__tcCrimeLoop.endLetterEntry("+JsonSerializer.Serialize(token)+")");
       playerDispatched=cancelled.Dispatched;
      }
      if(!playerDispatched)break;
     }
     // A player-clicked Crack already has a browser receipt token. Persist it
     // here as well before asking for its result or dispatching another action.
     j.Pending=token;j.PendingChoice=next;j.PendingNerveBefore=j.AvailableNerve;
     j.Note="Submitting "+next.Action+" for "+next.Target+" ("+next.Cost+" nerve).";SaveCrime(profile,j);
     var method=next.Action=="enter-and-crack"?"finish":"start";
     var ack=await CrimeJs<CrimeReceipt>(tab,"window.__tcCrimeLoop."+method+"("+arguments+")");
     if(!ack.Ok){
      if(ack.NotDispatched){j.Pending="";j.PendingChoice=null;j.PendingNerveBefore=null;}
      if(ack.NotDispatched&&ack.Replan){await Task.Delay(300);continue;}
      throw new InvalidDataException(ack.Note);
     }
     await VerifyCrimeResult(profile,tab,j,key);
     if(j.State=="paused")break;
     await Task.Delay(650);
    }
    if(j.State=="running"){j.State="paused";j.Note="Paused. The next action has not started.";}
   }finally{
    try{
     if(letterEntryArmed)await WebViewPasteGuard.SetPuzzleEntryAsync(tab.WebView,false);
     if(action is "crimeStart" or "crimeResume")await CrimeScript(tab,"window.__tcCrimeLoop?.endLetterEntry?.()");
    }
    catch when(tab.WebView.IsDisposed){/* The tab closed along with its letter controls. */}
    finally{_crimeLoopBusy=false;SaveCrime(profile,j);}
   }
  }catch(Exception ex){j.State="paused";j.Note=ex is InvalidDataException?ex.Message:"Crime check failed. Check API access or page loading. No pending action was retried.";SaveCrime(profile,j);}
 }
 private async Task VerifyCrimeResult(string profile,BrowserTab tab,CrimeLoopJournal j,string key){
  var until=DateTime.UtcNow.AddSeconds(25);var nerveFallbackAt=DateTime.UtcNow.AddSeconds(3);bool nerveFallbackChecked=false;
  while(DateTime.UtcNow<until){
   if(profile!=CurrentProfileId||Active()!=tab)throw new InvalidDataException("Account or game tab changed. Pending crime was not repeated.");
   var receipt=await CrimeJs<CrimeReceipt>(tab,"window.__tcCrimeLoop?.get("+JsonSerializer.Serialize(j.Pending)+")");
   if(receipt.Done){
    if(!receipt.Ok)throw new InvalidDataException(string.IsNullOrWhiteSpace(receipt.Note)?"Torn reported that the action could not be completed. The pending action remains locked; no repeat click was made.":receipt.Note);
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
