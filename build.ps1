param([switch]$Integration,[switch]$DiagnosticOnly,[switch]$Both,[string]$SmartArchive)
if($Both -and $DiagnosticOnly){throw 'Select one packaging mode'}
$variant=if($DiagnosticOnly){'diagnostics'}else{'portable'}
$prop="-p:DiagnosticOnly=$($DiagnosticOnly.IsPresent)"
if(!$DiagnosticOnly -and !(Test-Path "$PSScriptRoot/engine/ciadpi.exe")){throw 'Stage verified engine or use -DiagnosticOnly'}
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$tests=Join-Path $PSScriptRoot "bin\qa-$variant"
$payload=Join-Path $PSScriptRoot "bin\$variant"
$dist=Join-Path $PSScriptRoot 'dist'
$smart=[bool]$SmartArchive
$props=@($prop)
if($smart){
    if($Both -or $DiagnosticOnly){throw 'Use a separate Smart build'}
    $archive=(Resolve-Path -LiteralPath $SmartArchive).Path
    if((Get-FileHash -LiteralPath $archive).Hash -ne 'D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70'){throw 'Flowseal archive mismatch'}
    $props+='-p:NativeKit=true','-p:YouTubeAlt12=true','-p:Deterministic=true','-p:IncludeSourceRevisionInInformationalVersion=false'
    $env:FLOWDPI_TEST_ZIP=$archive
    $stage=Join-Path $PSScriptRoot 'bin/smart'
    if(Test-Path $stage){throw 'Use a clean bin/smart staging directory'}
    $payload=Join-Path $stage 'FlowDPI'
    $tests=Join-Path $PSScriptRoot 'bin/qa-smart'
}
dotnet build FlowDPI.csproj -c Release --self-contained @props -p:FlowTests=true -o $tests
if ($LASTEXITCODE) {throw 'Test build failed'}
$flags=@('--test')
if($Integration){$flags+='--integration';if(!$DiagnosticOnly){$flags+='--proxy'}}
& "$tests\FlowDPI.exe" @flags | Tee-Object -FilePath "$tests/results.txt" | Out-Host
if ($LASTEXITCODE) {throw 'Test failure'}
if(Test-Path $payload){throw 'Use a clean bin/portable directory'}
dotnet publish FlowDPI.csproj -c Release --self-contained @props -p:FlowTests=false -p:DebugType=None -o $payload
if ($LASTEXITCODE) {throw 'Publish failed'}
Copy-Item BENCHMARK_METHODOLOGY.md,APPLICATION_COMPATIBILITY.md,TEST_EVIDENCE_FORMAT.md,REAL_NETWORK_VALIDATION.md,SMART_ROUTING.md,ADAPTIVE_ENGINE.md,NETWORK_DNA.md,BYEDPI_INTEGRATION.md,ROUTING_RESEARCH.md,DEVELOPMENT_STATE.md,CHANGELOG.md,ENGINE_COMPARISON.md,ENGINE_ROADMAP.md,ARCHITECTURE.md,dependencies.json,README.md,THIRD_PARTY_NOTICES.md,SECURITY.md,LICENSE,QA.md -Destination $payload
Copy-Item licenses -Destination $payload -Recurse
function Write-PortableArchive($payload,$variant,[bool]$DiagnosticOnly){
& "$PSScriptRoot/Check-Payload.ps1" -Payload $payload -DiagnosticOnly:$DiagnosticOnly -NativeKit:$smart
$files=Get-ChildItem $payload -Force -File -Recurse
$files | Sort-Object FullName -CaseSensitive -Culture en-US | ForEach-Object {
    $relative=[IO.Path]::GetRelativePath($payload,$_.FullName)
    "$((Get-FileHash -LiteralPath $_.FullName).Hash)  $relative"
} | Set-Content "$payload\MANIFEST.sha256" -Encoding utf8
New-Item $dist -ItemType Directory -Force | Out-Null
$name=if($DiagnosticOnly){'FlowDPI-0.8.0-preview-diagnostics-win-x64.zip'}else{'FlowDPI-0.8.0-preview-win-x64.zip'}
if($smart){
    Copy-Item START.cmd,START-HERE-RU.txt -Destination $stage
    $pinned=Join-Path $stage 'zapret-discord-youtube-2.0.0.zip'
    Copy-Item -LiteralPath $archive -Destination $pinned
    if((Get-FileHash $pinned).Hash -ne 'D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70'){throw 'Staged archive mismatch'}
    $zip=[IO.Compression.ZipFile]::Open("$dist\$name",[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($file in Get-ChildItem $stage -File -Recurse -Force | Sort-Object FullName -CaseSensitive -Culture en-US){
            $entry=[IO.Path]::GetRelativePath($stage,$file.FullName).Replace('\','/')
            $item=$zip.CreateEntry($entry)
            $item.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $inputFile=$file.OpenRead()
            try{$outFile=$item.Open();try{$inputFile.CopyTo($outFile)}finally{$outFile.Dispose()}}finally{$inputFile.Dispose()}
        }
    }finally{$zip.Dispose()}
}else{[IO.Compression.ZipFile]::CreateFromDirectory($payload,"$dist\$name")}
"$((Get-FileHash "$dist\$name").Hash)  $name" | Set-Content "$dist\$variant-SHA256SUMS.txt" -Encoding ascii
}
if($Both){
    $diag=(New-Item (Join-Path $PSScriptRoot 'bin/diagnostics') -ItemType Directory).FullName
    Get-ChildItem $payload -Force | Where-Object Name -notin 'engine','trial' | Copy-Item -Destination $diag -Recurse
    Write-PortableArchive $diag 'diagnostics' $true
}
Write-PortableArchive $payload $variant $DiagnosticOnly.IsPresent
