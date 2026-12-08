using System.Text.Json;
namespace TornCommander;
public sealed partial class MainForm{
 private readonly HashSet<string> _ffReleaseBusy=new();
 private async Task HandleFFRelease(string profile,long id){
  if(!_ffReleaseBusy.Add(profile))return;bool ownsBusy=false;var s=FFFor(profile);
  try{
   var claim=s.Claims.GetValueOrDefault(id)??throw new InvalidDataException("This claim does not belong to the selected seller account.");
   if(FFSellerData.Closed(claim.State)){s.Note="This claim is already released/ended. Refresh available contracts to choose another.";return;}
   if(s.Pending!=""&&(s.Pending!="complete"||s.PendingClaim!=id))throw new InvalidOperationException("A different seller request is still uncertain. Refresh/reconcile it before releasing this claim.");
   if(s.Pending==""&&MessageBox.Show(this,"Stop losses for claim "+id+" and release its unused slots? Verified deliveries and payment history will be kept. This does not mark payment received.","Release FFScouter claim",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   s.ReleaseRequested.Add(id);s.AutoHandled.Add(id);SaveFF(profile); // Durable no-restart guard, including interrupted releases.
   FFActivity(profile,"Release requested for claim "+id+". Blocking further fights and waiting for the current seller refresh…");
   foreach(var a in new[]{true,false}){
    var worker=a?_lossWorkerA:_lossWorkerB;
    if(worker!=null&&_medicalSessions.TryGetValue(worker,out var med)&&_lossOrders.Any(o=>o.Id==med.Order&&o.SourceService=="FFScouter"&&o.RemoteProfileId==profile&&o.RemoteClaimId==id)){
     try{await StopLossWorkerAsync(a).WaitAsync(TimeSpan.FromSeconds(5));}catch{} // Release itself must not depend on a responsive browser control.
    }
   }
   var until=DateTime.UtcNow.AddSeconds(50);
   while(_ffBusy.Contains(profile)||_ffControlBusy.Contains(profile)){
    if(DateTime.UtcNow>=until)throw new InvalidOperationException("Release was not sent because the earlier seller operation is still busy. The old claim is blocked from restarting; press Check/release again after it finishes.");
    await Task.Delay(100);
   }
   ownsBusy=_ffBusy.Add(profile);if(!ownsBusy)throw new InvalidOperationException("Seller is still busy. No release request was sent.");
   claim=s.Claims[id];string? requestIssue=null;
   if(!FFSellerData.Closed(claim.State)&&s.Pending==""){
    FFActivity(profile,"Sending release for claim "+id+" once…");
    try{await FFMutation(profile,"complete",claim.OrderNumber,0,id);}catch(Exception ex)when(ex is FFSellerException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException){requestIssue=ex is FFSellerException?ex.Message:"Completion reply was incomplete; checking the specific claim without another release POST.";}
   }
   // Never repeat an uncertain POST. Read this specific order, rather than waiting
   // for availability polling or assuming a reduced acknowledgement means released.
   for(int attempt=0;attempt<3&&!FFSellerData.Closed(s.Claims[id].State);attempt++){
    FFActivity(profile,"Checking provider release status for claim "+id+" ("+(attempt+1)+"/3)…");
    try{await FFDetail(profile,s.Claims[id]);}catch(Exception ex)when(ex is FFSellerException or InvalidDataException){requestIssue=ex.Message;break;}
    if(!FFSellerData.Closed(s.Claims[id].State)&&attempt<2)await Task.Delay(1500);
   }
   if(FFSellerData.Closed(s.Claims[id].State)){
    FFSellerData.ReconcilePending(s);SaveFF(profile);LinkFFOrders(profile);
    try{await SyncFFCore(profile);}catch{s.Contracts.Clear();} // Do not present old availability as refreshed.
    s.Note="Claim "+id+" released/ended by FFScouter ("+s.Claims[id].State+"). Delivered losses and payout history kept. Select another contract and reserve it.";
   }else s.Note="Claim "+id+" is not yet confirmed released. Its worker remains blocked. Press Check release status; no uncertain release will be repeated automatically. "+(requestIssue??"FFScouter still reports it active.");
  }catch(Exception ex){s.Note=ex is InvalidOperationException or InvalidDataException?ex.Message:"Release could not be verified. Saved deliveries/payments were kept. Check release status before reserving another contract.";}
  finally{if(ownsBusy)_ffBusy.Remove(profile);_ffReleaseBusy.Remove(profile);_ffActivity.Remove(profile);try{SaveFF(profile);}finally{PushFF();RefreshLossLedger();UpdateLossDashboardStatus();}}
 }
}
