#requires -Version 7.4
param([Parameter(Mandatory)][string]$NewDirectory)
$ErrorActionPreference='Stop'
foreach($key in (Get-ChildItem "$PSScriptRoot/UpdateKeys/*.spki" -File -ErrorAction SilentlyContinue)){
    $rsa=[Security.Cryptography.RSA]::Create()
    try{
        $data=[IO.File]::ReadAllBytes($key.FullName)
        $read=0
        $rsa.ImportSubjectPublicKeyInfo($data,[ref]$read)
        if($read -ne $data.Length -or $rsa.KeySize -lt 3072){throw 'Invalid public key'}
    }finally{$rsa.Dispose()}
}
$dir=(New-Item $NewDirectory -ItemType Directory).FullName
$app=Join-Path $dir 'FlowDPI'
$m=Get-Content "$PSScriptRoot/dependencies.json" -Raw|ConvertFrom-Json
if((Get-FileHash "$PSScriptRoot/engine/ciadpi.exe").Hash -cne $m.byeDpi.sha256){throw 'Unexpected ByeDPI digest'}
dotnet publish "$PSScriptRoot/FlowDPI.csproj" -c Release -r win-x64 --self-contained -p:RuntimeFrameworkVersion=$($m.runtime.version) -o $app
if($LASTEXITCODE){throw 'Publish failed'}
foreach($doc in 'README.md','README-RU.md','COPYRIGHT','LICENSE','SECURITY.md','THIRD_PARTY_NOTICES.md','LICENSE-RU.md','COMMERCIAL.md','TRADEMARK.md','CONTRIBUTING.md','INSTALL.md','TROUBLESHOOTING.md'){
    Copy-Item "$PSScriptRoot/$doc" $app
}
Copy-Item "$PSScriptRoot/licenses" $app -Recurse
& "$PSScriptRoot/Check-Payload.ps1" -Payload $app -NativeKit
$files=Get-ChildItem $app -Recurse -File -Force
$files|Sort-Object FullName -CaseSensitive -Culture en-US|ForEach-Object {
    "$((Get-FileHash -LiteralPath $_.FullName).Hash)  $([IO.Path]::GetRelativePath($app,$_.FullName))"
}|Set-Content "$app/MANIFEST.sha256" -Encoding utf8
Copy-Item "$PSScriptRoot/START.cmd" $dir
