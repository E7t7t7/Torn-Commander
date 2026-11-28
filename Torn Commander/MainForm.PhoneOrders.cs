using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace TornCommander;
public sealed partial class MainForm{
 private readonly HashSet<string> _phoneArmed=new();private bool _phoneBusy;private DateTime _phoneNext;
 private readonly Dictionary<string,string> _phoneNotes=new();
 private static readonly HttpClient PhoneHttp=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15)};
 private PhonePair? PhonePairFor(string profile){try{var text=CredentialManager.LoadPhonePair(profile);return text==null?null:JsonSerializer.Deserialize<PhonePair>(text);}catch{return null;}}
 private object PhoneDashboard(){var p=PhonePairFor(CurrentProfileId);return new{paired=p!=null,owner=p?.Owner,armed=_phoneArmed.Contains(CurrentProfileId),note=_phoneNotes.GetValueOrDefault(CurrentProfileId,"Pair once, then arm this account while Commander is open. Arming resets when Commander closes. Orders expire after one hour."),orders=_lossOrders.Where(o=>o.SourceService=="Phone manual order"&&o.RemoteProfileId==CurrentProfileId).Take(15).Select(o=>new{o.Id,o.BuyerName,o.TargetPlayerId,o.RequestedLosses,delivered=o.CompletedTotal,o.Status})};}
 private async Task HandlePhone(string action,JsonElement r){
  string profile=ReadWorkerString(r,"profileId");if(profile!=CurrentProfileId)throw new InvalidDataException("Selected profile changed.");
  try{
   if(action=="phoneForget"){_phoneArmed.Remove(profile);CredentialManager.ForgetPhonePair(profile);_phoneNotes[profile]="Pairing removed from this PC. Create a new pairing to revoke the old phone's access to this PC.";return;}
   if(action=="phonePair"){
    var key=CredentialManager.LoadApiKey(profile)??throw new InvalidDataException("Save this account's Torn API key first.");
    using var owner=JsonDocument.Parse(await _api.FetchEndpointAsync("user/profile",key,fresh:true));if(profile!=CurrentProfileId)return;
    var p=new PhonePair(ReadWorkerString(r,"url").Trim().TrimEnd('/')+"/",Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),owner.RootElement.GetProperty("profile").GetProperty("id").GetInt32(),ReadWorkerString(r,"access").Trim());p.Validate();
    // The secret is shown only in this explicit dialog, never in dashboard state or logs.
    _phoneArmed.Remove(profile);CredentialManager.SavePhonePair(profile,JsonSerializer.Serialize(p));
    using var dialog=new Form{Text="Phone pairing — keep private",Width=580,Height=260,StartPosition=FormStartPosition.CenterParent};
    var box=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,Text=JsonSerializer.Serialize(p)};dialog.Controls.Add(box);dialog.Controls.Add(new Label{Dock=DockStyle.Top,Height=55,Text="Copy this pairing into FFContractor > Home PC on your phone. It contains a private key. Do not post it in Discord or GitHub."});dialog.ShowDialog(this);_phoneNotes[profile]="Pairing created. Paste it on your phone, then arm this account here.";
   }else if(action=="phoneArm"){
    var p=PhonePairFor(profile)??throw new InvalidDataException("Pair this account first.");p.Validate();
    if(r.GetProperty("armed").GetBoolean())_phoneArmed.Add(profile);else _phoneArmed.Remove(profile);
    _phoneNext=DateTime.MinValue;_phoneNotes[profile]=_phoneArmed.Contains(profile)?"Armed: fresh manually joined phone orders can start this account's loss worker. No Discord join is performed.":"Disarmed. Existing workers are controlled separately with Pause / Stop.";
   }
  }catch(Exception ex){_phoneNotes[profile]=ex is InvalidDataException?ex.Message:"Phone setup failed. Check relay address, Torn API access and local credentials.";}
  finally{UpdateModernDashboard();}
 }
 private static async Task<JsonDocument> PhoneRequest(PhonePair p,string path,object? body=null){
  using var request=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,new Uri(new Uri(p.Url),path));request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",p.Auth);request.Headers.Add("X-Relay-Key",p.Access);
  if(body!=null)request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
  using var reply=await PhoneHttp.SendAsync(request);if(!reply.IsSuccessStatusCode)throw new InvalidDataException("Relay unavailable (HTTP "+(int)reply.StatusCode+"). No new worker started.");
  if(reply.Content.Headers.ContentLength>65536)throw new InvalidDataException("Oversized relay response.");var bytes=await reply.Content.ReadAsByteArrayAsync();if(bytes.Length>65536)throw new InvalidDataException("Oversized relay response.");return JsonDocument.Parse(bytes);
 }
 private async void TickPhoneOrders(){
  if(_phoneBusy||DateTime.UtcNow<_phoneNext||_phoneArmed.Count==0)return;_phoneBusy=true;_phoneNext=DateTime.UtcNow.AddSeconds(15);
  try{foreach(var profile in _phoneArmed.ToList()){
   if(_lossStartBusy||new[]{_lossWorkerA,_lossWorkerB}.Any(w=>w?.IsArmed==true&&w.ProfileId==profile)||(_lossWorkerA?.IsArmed==true&&_lossWorkerB?.IsArmed==true))continue;
   var p=PhonePairFor(profile);if(p==null)continue;
   try{
    p.Validate();using var data=await PhoneRequest(p,"queue");
    foreach(var row in data.RootElement.GetProperty("orders").EnumerateArray()){
     PhoneOrder o;try{o=PhoneCrypto.Open(p,JsonSerializer.Deserialize<PhoneEnvelope>(row.GetRawText())!,DateTime.UtcNow);}catch{_phoneNotes[profile]="Ignored an invalid or expired encrypted order. No fight started.";continue;}
     var local=_lossOrders.FirstOrDefault(x=>x.PhoneOrderId==o.Id&&x.RemoteProfileId==profile);
     if(local==null){
      var key=CredentialManager.LoadApiKey(profile)??throw new InvalidDataException("Torn key unavailable.");using var identity=JsonDocument.Parse(await _api.FetchEndpointAsync("user/profile",key,fresh:true));
      if(identity.RootElement.GetProperty("profile").GetProperty("id").GetInt32()!=p.Owner)throw new InvalidDataException("Paired owner differs from this profile's Torn key.");
      if(!_phoneArmed.Contains(profile))break;
      local=new LossOrder{Id=Guid.NewGuid().ToString("N"),PhoneOrderId=o.Id,SourceService="Phone manual order",RemoteProfileId=profile,RemoteOwner=p.Owner,RemoteDeadline=new DateTimeOffset(o.ExpiresUtc).ToUnixTimeSeconds(),ProfileAId=profile,ProfileBId="",TargetPlayerId=o.Target.ToString(),RequestedLosses=o.Count,PayPerLoss=o.Pay,BuyerName="Phone / "+o.Reference,Notes="User reports joining externally. No remote reservation or payment confirmation. Phone order "+o.Id};
      var next=_lossOrders.ToList();next.Insert(0,local);Storage.SaveAtomic(Storage.LossOrdersPath,next);_lossOrders=next;RebindLossOrders();RefreshLossLedger();
     }
     // Durable import is the automatic-start guard: crash/timeout never starts it again.
     if(!local.PhoneStartAttempted&&!local.IsClosed&&local.Remaining>0&&local.RemoteDeadline>DateTimeOffset.UtcNow.ToUnixTimeSeconds()&&_phoneArmed.Contains(profile)){
      local.PhoneStartAttempted=true;SaveLossOrders();bool slotA=_lossWorkerA?.IsArmed!=true;local.ProfileAId=slotA?profile:"";local.ProfileBId=slotA?"":profile;SaveLossOrders();RebindLossOrders();var previous=SelectedLossOrder()?.Id;SelectLossOrder(local.Id);_lossStartBusy=true;
      try{await StartLossWorkerCoreAsync(slotA,true);}finally{_lossStartBusy=false;if(previous!=null)SelectLossOrder(previous);}
     }
     using var ack=await PhoneRequest(p,"receipt",new{Id=o.Id,Status=local.IsClosed?local.Status:local.PhoneStartAttempted?"Imported — check PC worker":"Imported",Delivered=local.CompletedTotal});
     _phoneNotes[profile]="Received phone order for "+o.Target+" · "+o.Count+" losses. Use Loss Desk Pause / Resume / Stop for its worker.";break;
    }
   }catch{_phoneNotes[profile]="Relay check failed or account could not be verified. No retry of a previously started order. Check relay deployment and this account's API access.";_phoneNext=DateTime.UtcNow.AddSeconds(45);}
  }}finally{_phoneBusy=false;UpdateModernDashboard();}
 }
}
