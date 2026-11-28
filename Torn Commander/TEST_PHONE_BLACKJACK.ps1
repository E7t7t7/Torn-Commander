param([string]$Fixture="")
$ErrorActionPreference='Stop'
$project=Join-Path $env:TEMP ('CommanderPhoneTests'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $project | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'PhoneOrders.cs') $project
Copy-Item (Join-Path $PSScriptRoot 'BlackjackBatch.cs') $project
Copy-Item (Join-Path $PSScriptRoot 'TEST_PHONE_BLACKJACK.cs.txt') (Join-Path $project 'Program.cs')
Set-Content (Join-Path $project 'Tests.csproj') '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>'
if($Fixture){dotnet run --project (Join-Path $project 'Tests.csproj') -c Release -- $Fixture}else{dotnet run --project (Join-Path $project 'Tests.csproj') -c Release}
if($LASTEXITCODE -ne 0){throw 'Phone / Blackjack tests failed.'}
