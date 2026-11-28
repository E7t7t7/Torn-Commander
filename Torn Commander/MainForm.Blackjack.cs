using System.Text.Json;
namespace TornCommander;
public sealed partial class MainForm{
 private bool _blackjackBusy,_blackjackPause;
 private static bool IsBlackjack(BrowserTab? tab){var u=tab?.WebView.Source;return u!=null&&u.Scheme=="https"&&TornRoutes.IsTornHost(u.Host)&&(u.AbsolutePath is "/page.php" or "/pda.php")&&u.Query.Split('&','?').Contains("sid=blackjack");}
 private void SaveBlackjack(CasinoSession s){var b=s.Blackjack!;s.Active=b.EndedUtc==null;s.EndedUtc=b.EndedUtc;s.Notes=b.Note;s.EndBankroll=s.StartBankroll+b.Net;Storage.SaveAtomic(Storage.CasinoPath,_casino);UpdateModernDashboard();}
 private async Task HandleBlackjack(string action,JsonElement r){
  string profile=ReadWorkerString(r,"profileId");if(profile!=CurrentProfileId)return;
  var session=_casino.SingleOrDefault(x=>x.ProfileId==profile&&x.Active);var batch=session?.Blackjack;
  if(action=="bjReset"){
   if(batch==null)return;
   if(batch.Pending&&MessageBox.Show(this,"Close this batch with an unverified hand? Its confirmed results are kept, but any pending result remains unknown. Finish/review the table before starting another batch.","Close uncertain Blackjack batch",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   _blackjackPause=true;batch.StopRequested=true;batch.EndedUtc=DateTime.UtcNow;batch.Status=batch.Pending?"Closed — pending result unknown":"Closed";batch.Note=batch.Pending?"Closed by user with an unverified hand. Totals include confirmed receipts only; no extra click was sent.":"Batch closed by user.";SaveBlackjack(session!);return;
  }
  if(action=="bjPause"||action=="bjStop"){
   _blackjackPause=true;if(batch!=null){if(action=="bjStop")batch.StopRequested=true;batch.Status=action=="bjStop"?"Stopped":"Paused";batch.Note=batch.Pending?"Paused with an unsettled hand. Resume finishes/checks this hand before another bet.":"Batch paused. No further bet.";if(action=="bjStop"&&!batch.Pending)batch.EndedUtc=DateTime.UtcNow;SaveBlackjack(session!);}return;
  }
  if(_blackjackBusy||_slotsBusy){_casinoNotes[profile]="Another casino operation is active.";UpdateModernDashboard();return;}
  _blackjackBusy=true;_blackjackPause=false;
  try{
   var tab=Active();if(!IsBlackjack(tab)||tab?.WebView.CoreWebView2==null)throw new InvalidDataException("Open Blackjack in the main browser first, then Start batch.");
   var key=CredentialManager.LoadApiKey(profile)??throw new InvalidDataException("Save this account's Full-access Torn API key first.");
   var account=SlotsData.Account(await _api.FetchEndpointAsync("user?selections=profile,casino,money",key,fresh:true));
   using var categories=JsonDocument.Parse(await _api.FetchEndpointAsync("torn/logcategories",key));
   int category=categories.RootElement.GetProperty("logcategories").EnumerateArray().Single(x=>string.Equals(x.GetProperty("title").GetString(),"Blackjack",StringComparison.OrdinalIgnoreCase)).GetProperty("id").GetInt32();
   async Task<string> Logs()=>await _api.FetchEndpointAsync("user/log?cat="+category+"&limit=100",key,fresh:true);
   var initial=await Logs();using var baseline=JsonDocument.Parse(initial);
   bool Current()=>!IsDisposed&&profile==CurrentProfileId&&Active()==tab&&IsBlackjack(tab)&&!_blackjackPause;
   string code=await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"BundledScripts","Torn_Blackjack_Batch.js"));
   async Task<JsonElement> Page(string operation,decimal bet=0,string fingerprint=""){
    if(!Current())throw new InvalidDataException("Browser/account changed or batch paused.");
    string raw=await tab.ExecuteScriptAsync(code.Replace("__BLACKJACK_REQUEST__",JsonSerializer.Serialize(new{action=operation,owner=account.Owner,name=CurrentProfile.Name,bet,fingerprint})))??"null";
    using var d=JsonDocument.Parse(raw);var v=d.RootElement.Clone();if(v.ValueKind!=JsonValueKind.Object||!v.TryGetProperty("ok",out var ok)||!ok.GetBoolean())throw new InvalidDataException(v.ValueKind==JsonValueKind.Object&&v.TryGetProperty("note",out var n)?n.GetString():"Blackjack page unavailable.");return v;
   }
   if(action=="bjStart"){
    if(session!=null)throw new InvalidDataException("Finish the existing casino session first.");var board=await Page("inspect");if(board.GetProperty("active").GetBoolean())throw new InvalidDataException("Finish the existing hand manually before starting a new batch.");
    int count=SlotsData.CountField(r);bool all=r.GetProperty("all").GetBoolean();
    batch=new(){Profile=profile,Owner=account.Owner,Limit=Math.Min(account.Tokens,all?10000:count),StartTokens=account.Tokens,BaseBet=SlotsData.MoneyField(r,"bet"),MaxBet=SlotsData.MoneyField(r,"maxBet"),Percent=SlotsData.MoneyField(r,"percent"),StopLoss=SlotsData.MoneyField(r,"stopLoss"),Target=SlotsData.MoneyField(r,"target"),StartWallet=account.Wallet,LastWallet=account.Wallet,Known=baseline.RootElement.GetProperty("log").EnumerateArray().Select(x=>x.GetProperty("id").GetString()!).ToList()};
    if(batch.Limit<1||BlackjackPolicy.Stake(batch,account.Wallet)<batch.BaseBet)throw new InvalidDataException("Not enough starting tokens or cash.");
    session=new(){ProfileId=profile,Game="Blackjack",Date=DateTime.UtcNow,StartBankroll=account.Wallet,EndBankroll=account.Wallet,Active=true,Blackjack=batch};_casino.Add(session);SaveBlackjack(session);
   }else if(action!="bjResume"||batch==null)throw new InvalidDataException("No active Blackjack batch for this account.");
   if(batch!.Owner!=account.Owner)throw new InvalidDataException("Batch owner differs from the current API key.");
   while(Current()&&batch.EndedUtc==null){
    if(!batch.Pending){
     if(batch.StopRequested||batch.Completed>=batch.Limit||batch.StopLoss>0&&batch.Net<=-batch.StopLoss||batch.Target>0&&batch.Net>=batch.Target){batch.EndedUtc=DateTime.UtcNow;batch.Status="Complete";batch.Note="Token/hand or money limit reached.";break;}
     account=SlotsData.Account(await _api.FetchEndpointAsync("user?selections=profile,casino,money",key,fresh:true));if(account.Owner!=batch.Owner||account.Tokens<1)throw new InvalidDataException("No tokens or account changed.");
     var board=await Page("inspect");if(!board.GetProperty("ready").GetBoolean())throw new InvalidDataException("Cannot identify one supported bet field and Deal button. No bet placed.");
     decimal stake=BlackjackPolicy.Stake(batch,account.Wallet);if(stake<batch.BaseBet)throw new InvalidDataException("Insufficient cash for the base stake. No withdrawal made.");
     await Page("prepare",stake);batch.Pending=true;batch.PendingBet=stake;batch.PendingAt=DateTime.UtcNow;batch.LastDecision="";batch.Status="Playing";batch.Note="Hand saved before Deal. One wager only; no double-down, split or insurance.";SaveBlackjack(session!);await Page("deal",stake);
    }
    var deadline=DateTime.UtcNow.AddSeconds(90);var nextReceipt=DateTime.MinValue;bool settled=false;
    while(Current()&&DateTime.UtcNow<deadline){
     var board=await Page("inspect");
     if(board.GetProperty("declineInsurance").GetBoolean()){
      if(batch.LastDecision!="declineInsurance"){batch.LastDecision="declineInsurance";SaveBlackjack(session!);await Page("declineInsurance");}
     }else if(board.GetProperty("active").GetBoolean()){
      var cards=board.GetProperty("cards").EnumerateArray().Select(x=>x.GetInt32()).ToArray();int dealer=board.GetProperty("dealer").GetInt32();string fingerprint=board.GetProperty("fingerprint").GetString()!;
      if(fingerprint!=batch.LastDecision){string move=BlackjackPolicy.Move(cards,dealer);batch.LastDecision=fingerprint;batch.Note="Playing: "+move+". Stake $"+batch.PendingBet.ToString("N0")+".";SaveBlackjack(session!);await Page(move,fingerprint:fingerprint);}
     }else if(DateTime.UtcNow>=nextReceipt){
      nextReceipt=DateTime.UtcNow.AddSeconds(5);var receipts=BlackjackPolicy.Receipts(await Logs()).Where(x=>!batch.Known.Contains(x.Id)).ToList();
      if(receipts.Count>1||receipts.Count==1&&receipts[0].Bet!=batch.PendingBet)throw new InvalidDataException("Multiple/unexpected Blackjack receipts. Check other devices; no new bet.");
      if(receipts.Count==1){var receipt=receipts[0];batch.Known.Add(receipt.Id);batch.Staked+=receipt.Bet;batch.Won+=receipt.Won;batch.Completed++;batch.Pending=false;batch.Status="Running";batch.Note="Settled hand "+batch.Completed+"; net $"+batch.Net.ToString("N0")+".";SaveBlackjack(session!);settled=true;break;}
     }
     await Task.Delay(600);
    }
    if(!settled)throw new InvalidDataException("Hand/result not verified yet. Paused; Resume checks this hand without placing a second wager.");
   }
  }catch(Exception ex){_casinoNotes[profile]=ex is InvalidDataException?ex.Message:"Blackjack batch paused. Check API permission, connection and table layout. No repeated wager.";if(batch!=null&&batch.EndedUtc==null){batch.Status="Paused";batch.Note=_casinoNotes[profile];}}
  finally{try{if(session?.Blackjack!=null)SaveBlackjack(session);}finally{_blackjackBusy=false;UpdateModernDashboard();}}
 }
}
