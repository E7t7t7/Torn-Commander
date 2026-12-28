$ErrorActionPreference='Stop'
$handlerSource=Get-Content (Join-Path $PSScriptRoot 'MainForm.CrimeLoop.cs') -Raw
$openAt=$handlerSource.IndexOf('if(action=="crimeOpen")',[StringComparison]::Ordinal)
$startAt=$handlerSource.IndexOf('if(action=="crimeStart")',[StringComparison]::Ordinal)
$pendingAt=$handlerSource.IndexOf('if(j.Pending.Length>0&&action!="crimeResume"&&action!="crimeStart")',[StringComparison]::Ordinal)
if($openAt -lt 0 -or $startAt -lt 0 -or $pendingAt -lt 0 -or $openAt -gt $pendingAt -or $startAt -gt $pendingAt){throw 'Crime navigation and safe Start recovery must remain available before the unresolved-action guard.'}
if(-not $handlerSource.Contains('Start is also a safe recovery entry point')){throw 'Start must check the saved receipt without dispatching an uncertain action again.'}
$oldRestartGuard='if(action=="crimeResume"&&j.Pending.Length>0&&(!_crimeLoopTabs.TryGetValue(profile,out var pendingTab)||pendingTab!=tab))'
if($handlerSource.Contains($oldRestartGuard)){throw 'A saved pending action must be recoverable after an app restart.'}
$identityCheck=$handlerSource.IndexOf('_crimeLoopReading=await CrimeJs<CrimeReading>',[StringComparison]::Ordinal)
$receiptCheck=$handlerSource.IndexOf('await VerifyCrimeResult(profile,tab,j,key)',[StringComparison]::Ordinal)
if($identityCheck -lt 0 -or $receiptCheck -lt 0 -or $identityCheck -gt $receiptCheck){throw 'Torn account identity must be rechecked before pending receipt recovery.'}
if(-not $handlerSource.Contains('Start received. Checking the open Torn account and visible controls')){throw 'Crime Start must acknowledge the click before waiting on page/API checks.'}
if(-not $handlerSource.Contains('if(_crimeLoopReading.Nerve is int pageNerve)j.AvailableNerve=pageNerve')){throw 'Crime runner must use the visible Torn nerve bar before queuing an API fallback.'}
if(-not $handlerSource.Contains('ExecuteScriptAsync(expression).WaitAsync(TimeSpan.FromSeconds(8))') -or
   -not $handlerSource.Contains('CancellationTokenSource(TimeSpan.FromSeconds(8))') -or
   -not $handlerSource.Contains('ExecuteScriptAsync(code).WaitAsync(TimeSpan.FromSeconds(8))')){
 throw 'Crime page reads, API reads and script injection must have bounded waits so Start cannot retain the busy lock indefinitely.'
}
$project=Join-Path $env:TEMP ('CommanderCrimeTests'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $project | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'CrimeLoop.cs') $project
Copy-Item (Join-Path $PSScriptRoot 'TEST_CRIME_LOOP.cs.txt') (Join-Path $project 'Program.cs')
Set-Content (Join-Path $project 'Tests.csproj') '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>'
dotnet run --project (Join-Path $project 'Tests.csproj') -c Release
if($LASTEXITCODE -ne 0){throw 'Crime planner tests failed.'}
