# FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
param([switch]$TestBuild)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$runtime=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sdkRoot=Join-Path $env:ProgramFiles 'dotnet\sdk'
$sdk=Get-ChildItem -LiteralPath $sdkRoot -Directory | Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'Roslyn\bincore\csc.dll')} | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$csc=Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$refs=@('mscorlib','System','System.Core','System.Xaml','System.Windows.Forms','System.Web.Extensions','System.Xml','System.Net.Http','System.Security','System.IO.Compression','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')
$options=@('/noconfig','/nostdlib+','/target:winexe','/nologo','/langversion:latest','/platform:x64','/optimize+','/codepage:65001','/resource:Main.xaml,Main.xaml','/resource:..\builder\bin\FieldKit.Build.exe,FieldKit.Build.exe','/out:..\FieldKit.exe')
foreach($name in $refs){$options+='/r:'+(Join-Path $runtime ($name+'.dll'))}
if(Test-Path -LiteralPath '.\FieldKit.ico'){$options+='/win32icon:FieldKit.ico'}
foreach($lib in @('Core','Wpf')){$options+='/r:..\Microsoft.Web.WebView2.'+$lib+'.dll'}
if($TestBuild){$options+='/define:FIELDKIT_TEST'}
dotnet $csc @options '..\builder\LocalizationPin.cs' (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName)
if($LASTEXITCODE -ne 0){throw "Compiler exit $LASTEXITCODE"}
