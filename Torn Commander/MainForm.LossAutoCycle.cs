using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using System.Text.Json;

namespace TornCommander;

public sealed partial class MainForm
{
    private readonly object _webEnvironmentGate = new();
    private readonly Dictionary<string, Task<CoreWebView2Environment>> _webEnvironmentTasks = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lossClaimGate = new();
    private readonly Dictionary<string, LossClaimLease> _lossClaims = new(StringComparer.OrdinalIgnoreCase);

    private bool _lossStartBusy;
    private LossAutoCycleWorker? _lossWorkerA;
    private LossAutoCycleWorker? _lossWorkerB;
    private Panel _lossWorkerHostA = null!;
    private Panel _lossWorkerHostB = null!;
    private NumericUpDown _lossMaxKits = null!;
    private NumericUpDown _lossAttackDelay = null!;

    private sealed class LossClaimLease
    {
        public string Id { get; init; } = Guid.NewGuid().ToString("N");
        public string OrderId { get; init; } = "";
        public string TargetId { get; init; } = "";
        public string Slot { get; init; } = "";
        public string ProfileId { get; init; } = "";
        public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
        public DateTime LastSeen { get; set; } = DateTime.UtcNow;
    }

    private Task<CoreWebView2Environment> GetWebEnvironmentAsync(string profileId)
    {
        var id = string.IsNullOrWhiteSpace(profileId) ? "main" : profileId;
        lock (_webEnvironmentGate)
        {
            if (_webEnvironmentTasks.TryGetValue(id, out var existing)) return existing;
            var created = CoreWebView2Environment.CreateAsync(null, Storage.BrowserDataPathFor(id));
            _webEnvironmentTasks[id] = created;
            return created;
        }
    }

    private void BuildLossAutoCycleSection(FlowLayoutPanel p)
    {
        p.Controls.Add(Separator());
        p.Controls.Add(Heading("AUTO CYCLE - INTEGRATED"));
        p.Controls.Add(Body("This ports the old Loss Desk attack → Pillow → visible-loss detection → First Aid Kit recovery → repeat state machine directly into Commander. No browser extension or reteaching is required. Account A and B use their isolated Commander browser profiles and a shared target lease so they cannot both hit the same buyer at once."));
        p.Controls.Add(Muted("IMPORTANT: this mode performs repeated Torn browser actions automatically. That can violate Torn's scripting rules and can risk the accounts. Use it only if you accept that risk. Cloudflare / verification screens, ambiguous controls, unexpected results, missing Pillow, or uncertain healing pause the worker instead of guessing."));

        var settingsRow = new FlowLayoutPanel { AutoSize = true, BackColor = PanelBg, WrapContents = true };
        settingsRow.Controls.Add(new Label { Text = "Max First Aid Kits / loss:", Width = 155, Height = 28, TextAlign = ContentAlignment.MiddleLeft, ForeColor = TextMain });
        _lossMaxKits = Num(4, 1, 8);
        _lossMaxKits.Width = 70;
        settingsRow.Controls.Add(_lossMaxKits);
        var timingRow = new FlowLayoutPanel { AutoSize = true, BackColor = PanelBg, WrapContents = true };
        timingRow.Controls.Add(new Label { Text = "Pillow delay (ms):", Width = 110, Height = 28, TextAlign = ContentAlignment.MiddleLeft, ForeColor = TextMain });
        _lossAttackDelay = Num(Math.Clamp(_settings.LossAttackDelayMs, 500, 5000), 500, 5000);
        _lossAttackDelay.Width = 85; _lossAttackDelay.Increment = 100;
        timingRow.Controls.Add(_lossAttackDelay);
        timingRow.Controls.Add(MakeButton("Apply timing", async (_, _) => {
            try { await SaveLossAttackTimingAsync((int)_lossAttackDelay.Value); }
            catch (Exception ex) { FlashStatus("Timing not applied: " + ex.Message); }
        }, 100));
        settingsRow.Controls.Add(MakeButton("Initialize A", async (_, _) => await InitializeLossWorkerAsync(true), 92));
        settingsRow.Controls.Add(MakeButton("Initialize B", async (_, _) => await InitializeLossWorkerAsync(false), 92));
        p.Controls.Add(settingsRow);
        p.Controls.Add(timingRow);

        var startRow = new FlowLayoutPanel { AutoSize = true, BackColor = PanelBg, WrapContents = true };
        startRow.Controls.Add(MakeButton("START AUTO A", async (_, _) => await StartLossAutoCycleAsync(true), 105));
        startRow.Controls.Add(MakeButton("START AUTO B", async (_, _) => await StartLossAutoCycleAsync(false), 105));
        startRow.Controls.Add(MakeButton("Start Both", async (_, _) => await StartBothLossWorkersAsync(), 105));
        startRow.Controls.Add(MakeButton("Resume A", async (_, _) => await ResumeLossWorkerAsync(true), 82));
        startRow.Controls.Add(MakeButton("Resume B", async (_, _) => await ResumeLossWorkerAsync(false), 82));
        p.Controls.Add(startRow);

        var stopRow = new FlowLayoutPanel { AutoSize = true, BackColor = PanelBg, WrapContents = true };
        stopRow.Controls.Add(MakeButton("Pause A", async (_, _) => await PauseLossWorkerAsync(true), 78));
        stopRow.Controls.Add(MakeButton("Pause B", async (_, _) => await PauseLossWorkerAsync(false), 78));
        stopRow.Controls.Add(MakeButton("PAUSE BOTH", async (_, _) => await PauseBothLossWorkersAsync(), 98));
        stopRow.Controls.Add(MakeButton("RESUME BOTH", async (_, _) => await ResumeBothLossWorkersAsync(), 102));
        stopRow.Controls.Add(MakeButton("STOP A", async (_, _) => await StopLossWorkerAsync(true), 72));
        stopRow.Controls.Add(MakeButton("STOP B", async (_, _) => await StopLossWorkerAsync(false), 72));
        stopRow.Controls.Add(MakeButton("STOP BOTH", async (_, _) => await StopBothLossWorkersAsync(), 88));
        p.Controls.Add(stopRow);

        p.Controls.Add(Muted("START AUTO uses the selected Loss Desk order. For a shared order, A and B dynamically claim one loss at a time. Only one claim can hold the target lease, so the second account waits instead of attacking the same player simultaneously. A visible loss commits exactly once to the shared ledger; wins or unclear results pause without incrementing."));

        _lossWorkerHostA = new Panel { Width = 475, Height = 290, BackColor = PanelBg };
        _lossWorkerHostB = new Panel { Width = 475, Height = 290, BackColor = PanelBg };
        _lossWorkerHostA.Controls.Add(WorkerPlaceholder("Account A worker not initialized."));
        _lossWorkerHostB.Controls.Add(WorkerPlaceholder("Account B worker not initialized."));
        foreach(var entry in new[]{(Name:"Worker A",Host:_lossWorkerHostA),(Name:"Worker B",Host:_lossWorkerHostB)})
        {
            entry.Host.Dock=DockStyle.Fill;
            var page=new TabPage(entry.Name){BackColor=PanelBg};
            page.Controls.Add(entry.Host);
            _lossWorkerDeck.TabPages.Add(page);
        }
        p.Controls.Add(MakeButton("Show worker browsers", (_,_) => ShowLossWorkerBrowser(true), 170));
        p.Controls.Add(Muted("Worker browsers appear under the Commander dashboard. Select their A/B tabs to inspect the actual attack/healing page; the main Torn tab is separate."));
    }

    private Control WorkerPlaceholder(string text)
        => new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = TextMuted,
            BackColor = FieldBg,
            TextAlign = ContentAlignment.MiddleCenter
        };

    private void ShowLossWorkerBrowser(bool accountA)
    {
        _lossWorkerSplit.Panel2Collapsed=false;
        if(!_lossWorkerSized && _lossWorkerSplit.Height>160){_lossWorkerSplit.SplitterDistance=Math.Max(60,_lossWorkerSplit.Height-Math.Min(380,_lossWorkerSplit.Height/2));_lossWorkerSized=true;}
        _lossWorkerPanel.Visible=true;
        _lossWorkerDeck.Visible=true;
        _lossWorkerDeck.SelectedIndex=accountA?0:1;
        _companionShell.SelectedIndex=0;
    }

    private void HideLossWorkerBrowsers()
    {
        if (_lossWorkerPanel != null) _lossWorkerPanel.Visible = false;
        if(_lossWorkerSplit!=null){_lossWorkerSplit.Panel1Collapsed=false;_lossWorkerSplit.Panel2Collapsed=true;}
        FlashStatus("Worker browsers hidden. Running workers keep their state; use Show Workers to reopen.");
    }

    private async Task<LossAutoCycleWorker> InitializeLossWorkerAsync(bool accountA, string? forcedProfileId = null)
    {
        ShowLossWorkerBrowser(accountA);
        var order = SelectedLossOrder();
        var profileId = forcedProfileId;
        if (string.IsNullOrWhiteSpace(profileId))
        {
            profileId = order is not null
                ? (accountA ? order.ProfileAId : order.ProfileBId)
                : ProfileIdFromCombo(accountA ? _lossProfileACombo : _lossProfileBCombo);
        }

        var existing = accountA ? _lossWorkerA : _lossWorkerB;
        if (existing is not null && existing.ProfileId.Equals(profileId, StringComparison.OrdinalIgnoreCase) && existing.IsInitialized)
            return existing;

        if (existing is not null)
        {
            ReleaseClaimsForWorker(existing);
            if(_levelingRuns.TryGetValue(existing,out var oldLevelRun))oldLevelRun.Active=false;
            if(_missionRuns.TryGetValue(existing,out var oldMissionRun)){oldMissionRun.Active=false;oldMissionRun.Finished.TrySetResult(false);}
            _medicalSessions.Remove(existing);
            existing.Dispose();
        }

        var profile = _settings.Profiles.FirstOrDefault(x => x.Id.Equals(profileId, StringComparison.OrdinalIgnoreCase));
        if (profile is null) throw new InvalidOperationException($"Commander profile '{profileId}' no longer exists.");

        var host = accountA ? _lossWorkerHostA : _lossWorkerHostB;
        host.Controls.Clear();
        host.Controls.Add(WorkerPlaceholder($"Initializing {profile.Name}…"));

        var env = await GetWebEnvironmentAsync(profile.Id);
        var worker = new LossAutoCycleWorker(accountA ? "A" : "B", profile.Id, profile.Name)
        {
            MessageHandler = HandleLossWorkerMessageAsync
        };
        host.Controls.Clear();
        worker.View.Dock = DockStyle.Fill;
        host.Controls.Add(worker.View);
        await worker.InitializeAsync(env);

        if (accountA) _lossWorkerA = worker; else _lossWorkerB = worker;
        FlashStatus($"Loss worker {(accountA ? "A" : "B")} initialized for {profile.Name}.");
        return worker;
    }

    private async Task StartLossAutoCycleAsync(bool accountA)
    {
        if (_lossStartBusy) return;
        _lossStartBusy = true;
        try { await StartLossWorkerCoreAsync(accountA); }
        finally { _lossStartBusy = false; }
    }

    private async Task StartBothLossWorkersAsync()
    {
        if (_lossStartBusy) return;
        var order = SelectedLossOrder();
        if (order is null) { MessageBox.Show("Create or select a Loss Desk order first.", "Loss Desk"); return; }
        if (order.ProfileAId.Equals(order.ProfileBId, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Start Both needs two different profiles. Use Start A or Start B for a solo contract.", "Loss Desk");
            return;
        }
        _lossStartBusy = true;
        try
        {
            if (!await StartLossWorkerCoreAsync(true)) return;
            if (!await StartLossWorkerCoreAsync(false))
            {
                await PauseLossWorkerAsync(true);
                FlashStatus("Start Both could not start B; A was paused. Review settings before resuming.");
            }
        }
        finally { _lossStartBusy = false; }
    }

    private async Task<bool> StartLossWorkerCoreAsync(bool accountA,bool unattended=false)
    {
        void StartMessage(string message,string title="Loss Auto Cycle"){if(unattended)FlashStatus(message);else MessageBox.Show(message,title);}
        var order = SelectedLossOrder();
        if (order is null)
        {
            StartMessage("Create or select a Loss Desk order first.", "Loss Auto Cycle");
            return false;
        }
        if(order.IsClosed||_closingLossOrders.Contains(order.Id)){FlashStatus("This order is closed or closing. Create/select an active order.");return false;}
        if (order.Status == "Paused")
        {
            StartMessage("The selected order is paused. Resume the order first.", "Loss Auto Cycle");
            return false;
        }
        if (order.Remaining <= 0)
        {
            StartMessage("The selected order has no losses remaining.", "Loss Auto Cycle");
            return false;
        }

        var profileId = accountA ? order.ProfileAId : order.ProfileBId;
        if(order.SourceService==GorillaContracts.Service&&GorillaContracts.RunBlock(order.RemoteProfileId,profileId,order.DiscordJoined,order.DiscordCopiedUtc,DateTime.UtcNow) is { } gorillaBlock){StartMessage(gorillaBlock);return false;}
        if(order.SourceService=="Phone manual order"&&(order.RemoteProfileId!=profileId||order.RemoteDeadline<=DateTimeOffset.UtcNow.ToUnixTimeSeconds())){StartMessage("Phone order expired or belongs to a different account.");return false;}
        var other = accountA ? _lossWorkerB : _lossWorkerA;
        var current = accountA ? _lossWorkerA : _lossWorkerB;
        if (current?.IsArmed == true || (other?.IsArmed == true && other.ProfileId.Equals(profileId, StringComparison.OrdinalIgnoreCase)))
        {
            StartMessage("This profile already has an active worker. Resume it or stop it before starting a new cycle.", "Loss Desk");
            return false;
        }
        var key = CredentialManager.LoadApiKey(profileId);
        if (string.IsNullOrWhiteSpace(key))
        {
            StartMessage($"Profile {(accountA ? "A" : "B")} does not have a saved Torn API key yet. Switch to that profile once and save/test its key in Settings.", "Loss Auto Cycle");
            return false;
        }

        TornSnapshot profileSnapshot;
        try
        {
            if(order.SourceService=="FFScouter")FFActivity(profileId,"Checking Torn account identity before opening the worker…");
            using var identityDeadline=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            var identityJson=await MedicalSnapshotReader.ReadIdentityAsync((route,ct)=>_api.FetchEndpointAsync(route,key,ct,fresh:true),identityDeadline.Token);
            using var identity=JsonDocument.Parse(identityJson);
            var player=identity.RootElement.GetProperty("profile");
            profileSnapshot=new TornSnapshot{PlayerId=player.GetProperty("id").GetInt32(),PlayerName=player.GetProperty("name").GetString()??""};
        }
        catch (Exception ex)
        {
            StartMessage("Could not identify the account from Torn API:\n\n" + ex.Message, "Loss Auto Cycle");
            return false;
        }
        if (string.IsNullOrWhiteSpace(profileSnapshot.PlayerName) || profileSnapshot.PlayerId is null)
        {
            StartMessage("The saved API key did not return the profile name/player ID. Auto-cycle did not start.", "Loss Auto Cycle");
            return false;
        }
        if (profileSnapshot.PlayerId.Value.ToString() == order.TargetPlayerId)
        {
            StartMessage("The loss-selling target cannot be the same account as the selected worker profile.", "Loss Auto Cycle");
            return false;
        }

        if(order.SourceService=="Phone manual order"&&profileSnapshot.PlayerId!=order.RemoteOwner){StartMessage("Phone order owner differs from this Torn account.");return false;}
        if(order.SourceService==GorillaContracts.Service&&profileSnapshot.PlayerId!=order.RemoteOwner){StartMessage("The Torn key owner changed. Preview and confirm this Gorilla contract for the correct account again.");return false;}
        if(order.SourceService=="FFScouter"&&(!FFExecutable(order,profileId)||profileSnapshot.PlayerId!=order.RemoteOwner)){StartMessage("Refresh the owning FFScouter claim/account before starting.");return false;}
        if(order.SourceService=="FFScouter")FFActivity(profileId,"Opening the isolated worker browser…");
        var worker = await InitializeLossWorkerAsync(accountA, profileId);
        ReleaseClaimsForWorker(worker);
        order.Status = "Auto cycling";
        SaveLossOrders();
        RebindLossOrders();

        await worker.StartAsync(new
        {
            requireOfficialLoss=false,localLossTracking=order.SourceService=="FFScouter",externalDeadline=order.SourceService=="FFScouter"?order.RemoteDeadline*1000:0,
            profileId,
            slot = accountA ? "A" : "B",
            orderId = order.Id,
            targetId = order.TargetPlayerId,
            selfName = profileSnapshot.PlayerName,
            smartMedical = true,
            playerId = profileSnapshot.PlayerId.Value,
            medicalSession = BeginMedicalSession(worker,profileSnapshot.PlayerId.Value,order.Id),
            maxKits = (int)_lossMaxKits.Value,
            attackDelayMs = Math.Clamp(_settings.LossAttackDelayMs, 500, 5000)
        });
        FlashStatus($"Auto-cycle {(accountA ? "A" : "B")} armed for order {order.Id}. The worker will pause on ambiguous Torn UI instead of guessing.");
        return true;
    }

    private async Task SaveLossAttackTimingAsync(int milliseconds)
    {
        if (milliseconds is < 500 or > 5000) throw new InvalidDataException("Pillow delay must be 500–5000 milliseconds.");
        int previous = _settings.LossAttackDelayMs;
        _settings.LossAttackDelayMs = milliseconds;
        try { Storage.SaveSettings(_settings); }
        catch { _settings.LossAttackDelayMs = previous; throw; }
        if (_lossAttackDelay != null) _lossAttackDelay.Value = milliseconds;
        var warnings = new List<string>();
        foreach (var worker in new[] { _lossWorkerA, _lossWorkerB })
            if (worker?.IsInitialized == true && worker.IsArmed)
                try { await worker.SetAttackDelayAsync(milliseconds); }
                catch { warnings.Add(worker.Slot); }
        UpdateModernDashboard();
        FlashStatus(warnings.Count == 0 ? "Pillow delay saved and applied: " + milliseconds + " ms."
            : "Delay saved. Pause/restart worker " + string.Join(", ", warnings) + " to apply it.");
    }

    private async Task PauseLossWorkerAsync(bool accountA)
    {
        var worker = accountA ? _lossWorkerA : _lossWorkerB;
        if (worker is null) return;
        await worker.PauseAsync();
        FlashStatus($"Loss auto-cycle {(accountA ? "A" : "B")} paused.");
    }

    private async Task ResumeLossWorkerAsync(bool accountA)
    {
        var worker = accountA ? _lossWorkerA : _lossWorkerB;
        if (worker?.IsArmed != true) { await StartLossAutoCycleAsync(accountA); return; }
        await worker.ResumeAsync();
        FlashStatus($"Loss auto-cycle {(accountA ? "A" : "B")} resume requested.");
    }

    private async Task StopLossWorkerAsync(bool accountA)
    {
        var worker = accountA ? _lossWorkerA : _lossWorkerB;
        if (worker is null) return;
        await worker.StopAsync();
        ReleaseClaimsForWorker(worker);
        if(_levelingRuns.TryGetValue(worker,out var levelRun))levelRun.Active=false;
        FlashStatus($"Loss auto-cycle {(accountA ? "A" : "B")} stopped.");
    }

    private async Task PauseBothLossWorkersAsync()
    {
        var tasks = new List<Task>();
        if (_lossWorkerA is not null) tasks.Add(_lossWorkerA.PauseAsync());
        if (_lossWorkerB is not null) tasks.Add(_lossWorkerB.PauseAsync());
        if (tasks.Count > 0) await Task.WhenAll(tasks);
        FlashStatus("Both loss auto-cycle workers paused.");
    }

    private async Task ResumeBothLossWorkersAsync()
    {
        var tasks = new List<Task>();
        if (_lossWorkerA?.IsArmed == true) tasks.Add(_lossWorkerA.ResumeAsync());
        if (_lossWorkerB?.IsArmed == true) tasks.Add(_lossWorkerB.ResumeAsync());
        if (tasks.Count > 0) await Task.WhenAll(tasks);
        FlashStatus("Resume requested for both initialized loss workers.");
    }

    private async Task StopBothLossWorkersAsync()
    {
        var tasks = new List<Task>();
        if (_lossWorkerA is not null) tasks.Add(_lossWorkerA.StopAsync());
        if (_lossWorkerB is not null) tasks.Add(_lossWorkerB.StopAsync());
        if (tasks.Count > 0) await Task.WhenAll(tasks);
        if (_lossWorkerA is not null) ReleaseClaimsForWorker(_lossWorkerA);
        if (_lossWorkerB is not null) ReleaseClaimsForWorker(_lossWorkerB);
        foreach(var run in _levelingRuns.Values)run.Active=false;
        FlashStatus("Both loss auto-cycle workers stopped.");
    }

    private async Task HandleLossWorkerMessageAsync(LossAutoCycleWorker worker, JsonElement root)
    {
        var type = ReadWorkerString(root, "type");
        if (string.IsNullOrWhiteSpace(type)) return;

        if(type.StartsWith("tc-level-",StringComparison.Ordinal)){await HandleLevelingWorkerAsync(worker,root);return;}
        if(type.StartsWith("tc-medical-",StringComparison.Ordinal)){await HandleMedicalMessageAsync(worker,root);return;}
        if (type == "tc-loss-status")
        {
            var claimId = ReadWorkerString(root, "claimId");
            if (!string.IsNullOrWhiteSpace(claimId))
            {
                lock (_lossClaimGate)
                {
                    if (_lossClaims.TryGetValue(claimId, out var lease)) lease.LastSeen = DateTime.UtcNow;
                }
            }
            UpdateLossDashboardStatus();
            return;
        }

        if (type == "tc-loss-claim")
        {
            var requestId = ReadWorkerString(root, "requestId");
            var orderId = ReadWorkerString(root, "orderId");
            if(!await FFBeforeClaimAsync(worker,orderId)){
             var pendingOrder=_lossOrders.FirstOrDefault(o=>o.Id==orderId);
             string note=pendingOrder==null?"Order no longer exists.":pendingOrder.IsClosed||pendingOrder.RemoteDeadline<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()?"External claim finished or expired. No further attack authorized.":pendingOrder.Remaining<=0?"No remaining authorized losses; verified local receipts await provider reconciliation.":"Waiting for the owning FFScouter claim refresh (not another Pillow click). "+FFFor(worker.ProfileId).Note;
             await worker.ReplyClaimAsync(requestId,false,"",note);return;
            }
            var result = RequestLossClaim(worker, orderId);
            await worker.ReplyClaimAsync(requestId, result.Ok, result.ClaimId, result.Message);
            return;
        }

        if(type=="tc-loss-terminal"){await VerifyLossTerminalAsync(worker,root);return;}
        if (type == "tc-loss-commit")
        {
            var orderId = ReadWorkerString(root, "orderId");
            var claimId = ReadWorkerString(root, "claimId");
            DateTime? visibleStarted=null,visibleEnded=null;
            if(root.TryGetProperty("visibleOutcome",out var outcome)&&outcome.GetString()=="loss"&&root.TryGetProperty("fightStartedAt",out var fs)&&fs.TryGetInt64(out var startMs)&&root.TryGetProperty("lossObservedAt",out var fe)&&fe.TryGetInt64(out var endMs)){
             visibleStarted=DateTimeOffset.FromUnixTimeMilliseconds(startMs).UtcDateTime;visibleEnded=DateTimeOffset.FromUnixTimeMilliseconds(endMs).UtcDateTime;
            }
            var result = CommitLossClaim(worker, orderId, claimId,visibleStarted:visibleStarted,visibleEnded:visibleEnded);
            await worker.ReplyCommitAsync(claimId, result.Ok, result.Remaining, result.Message);
            UpdateLossDashboardStatus();
            return;
        }

        if (type == "tc-loss-abandon")
        {
            var claimId = ReadWorkerString(root, "claimId");
            AbandonLossClaim(worker, claimId);
            return;
        }

        if (type == "tc-loss-finished")
        {
            var orderId = ReadWorkerString(root, "orderId");
            var order = _lossOrders.FirstOrDefault(x => x.Id.Equals(orderId, StringComparison.OrdinalIgnoreCase));
            if (order is not null && order.Remaining <= 0 &&
                (worker.Slot == "A" ? order.ProfileAId : order.ProfileBId).Equals(worker.ProfileId, StringComparison.OrdinalIgnoreCase))
            {
                worker.MarkFinished();
                if (LossAccounting.NormalizeCompletion(order)) SaveLossOrders();
                if(order.SourceService=="FFScouter")_=ReconcileFFBatch(worker.ProfileId,order.RemoteClaimId);
                RebindLossOrders();
                FlashStatus($"Loss order {order.Id} completed after final recovery. Gross tracked: ${order.Gross:N0}.");
            }
        }
    }

    private void UpdateLossDashboardStatus()
    {
        if(!_modernDashboardReady||_modernDashboard.CoreWebView2 is null)return;
        var order=SelectedLossOrder();
        var data=new{
            ffSeller=FFDashboard(),
            lossLedger=LossLedgerDashboard(),
            medical=MedicalDashboard(),
            leveling=LevelingDashboard(),
            lossAttackDelayMs = Math.Clamp(_settings.LossAttackDelayMs, 500, 5000),
            workers=new{a=_lossWorkerA?.LastStatus??"Not initialized",b=_lossWorkerB?.LastStatus??"Not initialized"},
            loss=order is null?null:new{id=order.Id,buyer=order.BuyerName,target=order.TargetPlayerId,completed=order.TrackedTotal,localPending=order.VisiblePending,requested=order.RequestedLosses,remaining=order.Remaining,gross=order.Gross,accountA=LossProfileLabel(order.ProfileAId),accountB=string.IsNullOrEmpty(order.ProfileBId)?null:LossProfileLabel(order.ProfileBId),source=order.SourceService,closed=order.IsClosed,cash=order.SourceService=="FFScouter"?order.RemotePaidCash:order.CashReceived,xanax=order.XanaxReceived,payoutUpdated=order.PayoutUpdatedUtc,status=order.Status}
        };
        _modernDashboard.CoreWebView2.PostWebMessageAsJson(DashboardJson.Serialize(new{type="lossStatus",data}));
    }

    private (bool Ok, string ClaimId, string Message) RequestLossClaim(LossAutoCycleWorker worker, string orderId)
    {
        var order = _lossOrders.FirstOrDefault(x => x.Id.Equals(orderId, StringComparison.OrdinalIgnoreCase));
        if (order is null) return (false, "", "Order no longer exists.");
        if(order.IsClosed||_closingLossOrders.Contains(order.Id))return(false,"","Order closed or closing; no new fight permitted.");
        if(order.SourceService=="Phone manual order"&&(order.RemoteProfileId!=worker.ProfileId||order.RemoteDeadline<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()))return(false,"","Phone order expired or account differs. Check the contract before creating another order.");
        if(order.SourceService==GorillaContracts.Service&&GorillaContracts.RunBlock(order.RemoteProfileId,worker.ProfileId,order.DiscordJoined,order.DiscordCopiedUtc,DateTime.UtcNow) is { } gorillaBlock)return(false,"",gorillaBlock);
        if (order.Status == "Paused") return (false, "", "Order is paused.");
        if (order.Status == "Complete" || order.Remaining <= 0) return (false, "", "Order complete — no remaining losses.");

        var expectedProfile = worker.Slot == "A" ? order.ProfileAId : order.ProfileBId;
        if (!expectedProfile.Equals(worker.ProfileId, StringComparison.OrdinalIgnoreCase))
            return (false, "", $"Account {worker.Slot} is assigned to profile '{expectedProfile}', not '{worker.ProfileId}'.");

        lock (_lossClaimGate)
        {
            PruneLossClaimsLocked();

            var existingForWorker = _lossClaims.Values.FirstOrDefault(x => x.OrderId == order.Id && x.Slot == worker.Slot && x.ProfileId == worker.ProfileId);
            if (existingForWorker is not null)
            {
                existingForWorker.LastSeen = DateTime.UtcNow;
                return (true, existingForWorker.Id, "Existing loss slot restored.");
            }

            if (_lossClaims.Values.Any(x => x.TargetId == order.TargetPlayerId))
                return (false, "", "Target is busy on the other loss worker; waiting for the target lease.");

            var inFlightForOrder = _lossClaims.Values.Count(x => x.OrderId == order.Id);
            if (order.TrackedTotal + inFlightForOrder >= order.RequestedLosses)
                return (false, "", "No remaining unclaimed losses.");

            var lease = new LossClaimLease
            {
                OrderId = order.Id,
                TargetId = order.TargetPlayerId,
                Slot = worker.Slot,
                ProfileId = worker.ProfileId
            };
            _lossClaims[lease.Id] = lease;
            return (true, lease.Id, "Loss slot granted.");
        }
    }

    private (bool Ok, int Remaining, string Message) CommitLossClaim(LossAutoCycleWorker worker, string orderId, string claimId,long attackId=0,DateTime? visibleStarted=null,DateTime? visibleEnded=null)
    {
        if (string.IsNullOrWhiteSpace(claimId)) return (false, 0, "Worker had no active claim to commit.");

        var order = _lossOrders.FirstOrDefault(x => x.Id.Equals(orderId, StringComparison.OrdinalIgnoreCase));
        if (order is null) return (false, 0, "Order no longer exists.");
        var replay = LossAccounting.Replay(order, claimId, worker.ProfileId, worker.Slot);
        if (replay is not null) return (replay.Ok, replay.Remaining, replay.Message);
        if((order.IsClosed&&!(order.SourceService=="FFScouter"&&order.RemoteAttackIds.Contains(attackId)))||_closingLossOrders.Contains(order.Id))return(false,order.Remaining,"Order closed or closing; no new loss counted.");
        lock (_lossClaimGate)
        {
            PruneLossClaimsLocked();
            if (!_lossClaims.TryGetValue(claimId, out var lease)) return (false, order.Remaining, "Loss claim expired or was released. Review the actual fight result.");
            if (!lease.OrderId.Equals(orderId, StringComparison.OrdinalIgnoreCase) || lease.Slot != worker.Slot || lease.ProfileId != worker.ProfileId)
                return (false, order.Remaining, "Loss claim did not match this account/order.");
            LossCommitResult result;
            try {
                if(order.SourceService=="FFScouter"&&attackId==0&&visibleStarted.HasValue&&visibleEnded.HasValue){
                 if(visibleStarted.Value<lease.CreatedAt.AddSeconds(-2)||visibleEnded.Value>DateTime.UtcNow.AddSeconds(5)||!worker.IsArmed||!_medicalSessions.TryGetValue(worker,out var medical)||medical.Player!=order.RemoteOwner)
                  return(false,order.Remaining,"Visible fight result did not match this worker/session.");
                 result=LossAccounting.CommitVisible(order,claimId,worker.ProfileId,worker.Slot,visibleStarted.Value,visibleEnded.Value,SaveLossOrders);
                }else result = LossAccounting.Commit(order, claimId, worker.ProfileId, worker.Slot, SaveLossOrders,attackId);
            }
            catch (Exception ex) { return (false, order.Remaining, "Loss was not saved; count and claim retained. " + ex.Message); }
            if (!result.Ok) return (false, result.Remaining, result.Message);
            _lossClaims.Remove(claimId);
            RebindLossOrders();
            FlashStatus($"Auto-cycle {worker.Slot} confirmed visible loss. {order.TrackedTotal}/{order.RequestedLosses} tracked.");
            return (true, result.Remaining, result.Message);
        }
    }

    private void AbandonLossClaim(LossAutoCycleWorker worker, string claimId)
    {
        if (string.IsNullOrWhiteSpace(claimId)) return;
        lock (_lossClaimGate)
        {
            if (_lossClaims.TryGetValue(claimId, out var lease) && lease.Slot == worker.Slot && lease.ProfileId == worker.ProfileId)
                _lossClaims.Remove(claimId);
        }
    }

    private void ReleaseClaimsForWorker(LossAutoCycleWorker worker)
    {
        if(_missionRuns.TryGetValue(worker,out var mission)){
            mission.Active=false;mission.Status="Stopped from worker controls";mission.Finished.TrySetResult(false);
            if(_missionJobProfile==worker.ProfileId)_missionStop=true;
        }
        lock (_lossClaimGate)
        {
            foreach (var id in _lossClaims.Values.Where(x => x.Slot == worker.Slot && x.ProfileId == worker.ProfileId).Select(x => x.Id).ToList())
                _lossClaims.Remove(id);
        }
    }

    private void PruneLossClaimsLocked()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-15);
        foreach (var id in _lossClaims.Values.Where(x => x.LastSeen < cutoff).Select(x => x.Id).ToList())
            _lossClaims.Remove(id);
    }

    private static string ReadWorkerString(JsonElement root, string name)
        => root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() ?? "" : "";

    private void DisposeLossWorkers()
    {
        try { if (_lossWorkerA is not null) { ReleaseClaimsForWorker(_lossWorkerA); _lossWorkerA.Dispose(); } } catch { }
        try { if (_lossWorkerB is not null) { ReleaseClaimsForWorker(_lossWorkerB); _lossWorkerB.Dispose(); } } catch { }
        _lossWorkerA = null;
        _lossWorkerB = null;
    }
}
