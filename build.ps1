# FieldKit · 第一作者 GPT-6.3 Astra  联合作者 开个玩啸（B 站）
param([string]$Archive="$PSScriptRoot\FrostyModManager.zip",[switch]$TestBuild)
$ErrorActionPreference='Stop'
$Archive=(Resolve-Path -LiteralPath $Archive).Path
Add-Type -AssemblyName System.IO.Compression
$stream=[IO.File]::OpenRead($Archive)
$temp=Join-Path ([IO.Path]::GetTempPath()) ('FieldKit-ref-'+[guid]::NewGuid().ToString('N'))
Push-Location
try {
    $expected='C7CF94239BCFEB9203330DEBE7C68C8A02C07BB24DF44DDE8D69ACE934C69B19'
    if((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $expected){throw 'Expected official FrostyModManager.zip v1.0.6.3'}
    $stream.Position=0
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Read)
    [IO.Directory]::CreateDirectory($temp)|Out-Null
    foreach($name in 'FrostyCore','FrostyHash','FrostySdk','FrostyControls','ThirdParty/Newtonsoft.Json'){
        $entry=$zip.Entries | Where-Object {$_.FullName.Replace('\','/') -eq "FrostyModManager/$name.dll"}
        $inputFile=$entry.Open()
        $output=[IO.File]::Open((Join-Path $temp $entry.Name),[IO.FileMode]::CreateNew)
        try{$inputFile.CopyTo($output)}finally{$output.Dispose();$inputFile.Dispose()}
    }
    & "$PSScriptRoot\builder\build.ps1" -Libraries $temp
    & "$PSScriptRoot\src\build.ps1" -TestBuild:$TestBuild
    if($TestBuild){Write-Host 'Test executable: bin\qa\FieldKit.exe'}else{Write-Host 'Distribution executable: FieldKit.exe'}
} finally {
    Pop-Location
    if($zip){$zip.Dispose()}
    $stream.Dispose()
    if([IO.Directory]::Exists($temp)){
        foreach($name in 'FrostyCore','FrostyHash','FrostySdk','FrostyControls','Newtonsoft.Json'){
            [IO.File]::Delete((Join-Path $temp "$name.dll"))
        }
        [IO.Directory]::Delete($temp,$false)
    }
}
