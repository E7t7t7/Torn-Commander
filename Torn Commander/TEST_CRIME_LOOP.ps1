$ErrorActionPreference='Stop'
$handlerSource=Get-Content (Join-Path $PSScriptRoot 'MainForm.CrimeLoop.cs') -Raw
$openAt=$handlerSource.IndexOf('if(action=="crimeOpen")',[StringComparison]::Ordinal)
$startAt=$handlerSource.IndexOf('if(action=="crimeStart")',[StringComparison]::Ordinal)
$pendingAt=$handlerSource.IndexOf('if(j.Pending.Length>0&&action!="crimeResume")',[StringComparison]::Ordinal)
if($openAt -lt 0 -or $startAt -lt 0 -or $pendingAt -lt 0 -or $openAt -gt $pendingAt -or $startAt -gt $pendingAt){throw 'Crime navigation must remain available before the unresolved-action guard.'}
$project=Join-Path $env:TEMP ('CommanderCrimeTests'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $project | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'CrimeLoop.cs') $project
Copy-Item (Join-Path $PSScriptRoot 'TEST_CRIME_LOOP.cs.txt') (Join-Path $project 'Program.cs')
Set-Content (Join-Path $project 'Tests.csproj') '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>'
dotnet run --project (Join-Path $project 'Tests.csproj') -c Release
if($LASTEXITCODE -ne 0){throw 'Crime planner tests failed.'}
