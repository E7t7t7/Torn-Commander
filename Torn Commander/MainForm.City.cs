using System.Text.Json;
namespace TornCommander;
public sealed partial class MainForm {
 private readonly Dictionary<string,JsonElement> _cityScans=new();
 private readonly HashSet<string> _cityActionBusy=new();
 private object CityDashboard()=>new{profileId=CurrentProfileId,scan=_cityScans.TryGetValue(CurrentProfileId,out var value)?(object)value:null};
 private static bool IsCityMap(BrowserTab? tab){if(tab==null)return false;Uri? uri=tab.WebView.Source;if(uri!=null)return uri.Scheme=="https"&&TornRoutes.IsTornHost(uri.Host)&&uri.AbsolutePath.Equals("/city.php",StringComparison.OrdinalIgnoreCase);return Uri.TryCreate(tab.InitialUrl,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&TornRoutes.IsTornHost(uri.Host)&&uri.AbsolutePath.Equals("/city.php",StringComparison.OrdinalIgnoreCase);}
 private BrowserTab? FindCityMapTab()=>_browserTabObjects.LastOrDefault(IsCityMap);
 private async Task HandleCityAsync(string action,JsonElement root){
  var profile=ReadWorkerString(root,"profileId");if(profile!=CurrentProfileId)throw new InvalidOperationException("Selected account changed. Scan again.");
  if(action=="cityOpen"){
   var existing=FindCityMapTab();if(existing!=null)_browserTabs.SelectedTab=existing.Page;else await AddBrowserTabAsync(TornRoutes.City);
   _cityScans.Remove(profile);FlashStatus("City Map is open. Select Map if Torn has not shown it yet, then press Scan City.");UpdateModernDashboard();return;
  }
  var tab=IsCityMap(Active())?Active():FindCityMapTab();
  if(tab==null){await AddBrowserTabAsync(TornRoutes.City);_cityScans.Remove(profile);FlashStatus("Opened City Map. Let Torn finish loading, then press Scan City.");UpdateModernDashboard();return;}
  if(Active()!=tab)_browserTabs.SelectedTab=tab.Page;
  if(tab.WebView.CoreWebView2==null)throw new InvalidOperationException("City Map is still loading. Wait a moment, then press Scan City again.");
  var source=tab.WebView.Source;
  if(source==null||source.Scheme=="about"){FlashStatus("City Map is still loading. Wait a moment, then press Scan City again.");return;}
  if(source.Scheme!="https"||!TornRoutes.IsTornHost(source.Host)||!source.AbsolutePath.Equals("/city.php",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select the City Map game tab first.");
  var path=Path.Combine(AppContext.BaseDirectory,"BundledScripts","Torn_City_Scanner.js");
  await tab.ExecuteScriptAsync(await File.ReadAllTextAsync(path));
  if(profile!=CurrentProfileId||tab!=Active())return;
  if(action is "cityScan" or "cityCollect"){
   if(!_cityActionBusy.Add(profile)){FlashStatus("A city action is already running. No extra item clicked.");return;}
   string? raw=null;
   try{
    var scanCommand=action=="cityCollect"?"window.__TornCommanderCity.collectNext("+JsonSerializer.Serialize(ReadWorkerString(root,"ticket"))+")":"window.__TornCommanderCity.scan()";
    var retries=action=="cityScan"?24:1;
    for(var attempt=0;attempt<retries;attempt++){
     raw=await tab.ExecuteScriptAsync(scanCommand);
     if(profile!=CurrentProfileId||tab!=Active())return;
     if(string.IsNullOrWhiteSpace(raw)||raw=="null"||action=="cityCollect")break;
     using var probe=JsonDocument.Parse(raw);
     if(!probe.RootElement.TryGetProperty("state",out var state)||state.GetString()!="not-ready")break;
     await Task.Delay(250);
    }
   }finally{_cityActionBusy.Remove(profile);}
   using var d=JsonDocument.Parse(raw??"null");
   if(profile!=CurrentProfileId||tab!=Active())return;
   if(d.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("City scan did not return a result.");
   _cityScans[profile]=d.RootElement.Clone();FlashStatus(d.RootElement.GetProperty("note").GetString()??"City scanned.");
  }else if(action=="cityFocus"){
   int index=root.GetProperty("index").GetInt32();
   var ok=await tab.ExecuteScriptAsync("window.__TornCommanderCity.focus("+index+")");
   if(ok!="true")FlashStatus("Marker changed or was collected. Scan the current map again.");
  }else if(action=="cityClear"){await tab.ExecuteScriptAsync("window.__TornCommanderCity.clear()");_cityScans.Remove(profile);}
  UpdateModernDashboard();
 }
}
