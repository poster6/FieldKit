# FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
param([Parameter(Mandatory)][string]$Libraries)
$ErrorActionPreference='Stop'
$Libraries=(Resolve-Path -LiteralPath $Libraries).Path;Set-Location -LiteralPath $PSScriptRoot
$runtime=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sdkRoot=Join-Path $env:ProgramFiles 'dotnet\sdk'
$sdk=Get-ChildItem -LiteralPath $sdkRoot -Directory | Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'Roslyn\bincore\csc.dll')} | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$csc=Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$refs=@('mscorlib','System','System.Core','System.Xaml','System.Web.Extensions','System.Xml','System.Net.Http','System.Security','System.IO.Compression','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')
[IO.Directory]::CreateDirectory("$PSScriptRoot/bin")|Out-Null
$options=@('/noconfig','/nostdlib+','/target:exe','/nologo','/langversion:latest','/platform:x64','/optimize+','/deterministic+','/codepage:65001','/out:bin\FieldKit.Build.exe')
foreach($name in $refs){$options+='/r:'+(Join-Path $runtime ($name+'.dll'))}
foreach($name in 'FrostyControls','FrostyCore','FrostyHash','FrostySdk','Newtonsoft.Json'){$options+='/r:'+(Join-Path $Libraries ($name+'.dll'))}
dotnet $csc @options (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName)
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}
