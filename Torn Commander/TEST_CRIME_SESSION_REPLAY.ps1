param(
    [Parameter(Mandatory)][string]$HelperPath,
    [string]$BridgePath
)
$ErrorActionPreference = 'Stop'
if (!$BridgePath) { $BridgePath = Join-Path $PSScriptRoot 'BundledScripts\Torn_Crime_Loop.js' }
$testDir = Join-Path $env:TEMP ('CommanderReplay-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDir | Out-Null
$trace = Join-Path $testDir 'trace.json'
node (Join-Path $PSScriptRoot 'TEST_CRIME_SESSION_REPLAY.cjs') $HelperPath $BridgePath $trace
if ($LASTEXITCODE -ne 0) { throw 'Browser replay failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CrimeLoop.cs') -Destination $testDir
$project = Join-Path $testDir 'Replay.csproj'
Set-Content -LiteralPath $project '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>'
@'
using System.Text.Json;
using TornCommander;
var records = JsonSerializer.Deserialize<Step[]>(File.ReadAllText(args[0]),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
foreach (var limit in new[] { 200, 14 }) {
    var journal = new CrimeLoopJournal {
        Options = new CrimeLoopOptions { Crime = "cracking", AllowCrackingLetterEntry = true, NerveBudget = 321, ActionLimit = limit },
        AvailableNerve = 321
    };
    foreach (var step in records) {
        var next = CrimeLoopPlanner.Next(step.Board, journal.Options, journal.History, journal.SessionNerve,
            journal.SessionActions, journal.AvailableNerve);
        if (next == null && journal.SessionActions == limit) break;
        if (next?.Key != step.Key || step.Board.Nerve != journal.AvailableNerve)
            throw new Exception("Planner or balance disagreement at action " + (journal.SessionActions + 1));
        journal.Pending = step.Receipt.Token;
        journal.PendingChoice = next;
        CrimeLoopPlanner.Record(journal, step.Receipt);
        if (journal.AvailableNerve != step.Receipt.Nerve) throw new Exception("Receipt balance mismatch.");
    }
    var count = Math.Min(51, limit);
    if (journal.SessionActions != count || journal.SessionNerve + journal.AvailableNerve != 321 ||
        journal.AvailableNerve != records[count-1].Receipt.Nerve || CrimeLoopPlanner.LimitReason(journal) == null)
        throw new Exception("Incorrect stop or journal totals.");
    Console.WriteLine($"Verified {count} actions, {journal.SessionNerve} simulated nerve spent, {journal.AvailableNerve} left. {CrimeLoopPlanner.LimitReason(journal)}");
}
record Step(CrimeReading Board, string Key, CrimeReceipt Receipt);
'@ | Set-Content -LiteralPath (Join-Path $testDir 'Program.cs')
dotnet run --project $project -c Release -- $trace
if ($LASTEXITCODE -ne 0) { throw 'Planner replay failed.' }
