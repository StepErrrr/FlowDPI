param([switch]$Integration,[switch]$DiagnosticOnly,[switch]$Both)
if($Both -and $DiagnosticOnly){throw 'Select one packaging mode'}
$variant=if($DiagnosticOnly){'diagnostics'}else{'portable'}
$prop="-p:DiagnosticOnly=$($DiagnosticOnly.IsPresent)"
if(!$DiagnosticOnly -and !(Test-Path "$PSScriptRoot/engine/ciadpi.exe")){throw 'Stage verified engine or use -DiagnosticOnly'}
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$tests=Join-Path $PSScriptRoot "bin\qa-$variant"
$payload=Join-Path $PSScriptRoot "bin\$variant"
$dist=Join-Path $PSScriptRoot 'dist'
dotnet build FlowDPI.csproj -c Release --self-contained $prop -p:FlowTests=true -o $tests
if ($LASTEXITCODE) {throw 'Test build failed'}
$flags=@('--test')
if($Integration){$flags+='--integration';if(!$DiagnosticOnly){$flags+='--proxy'}}
& "$tests\FlowDPI.exe" @flags | Tee-Object -FilePath "$tests/results.txt" | Out-Host
if ($LASTEXITCODE) {throw 'Test failure'}
if(Test-Path $payload){throw 'Use a clean bin/portable directory'}
dotnet publish FlowDPI.csproj -c Release --self-contained $prop -p:FlowTests=false -p:DebugType=None -o $payload
if ($LASTEXITCODE) {throw 'Publish failed'}
Copy-Item BENCHMARK_METHODOLOGY.md,APPLICATION_COMPATIBILITY.md,TEST_EVIDENCE_FORMAT.md,REAL_NETWORK_VALIDATION.md,SMART_ROUTING.md,ADAPTIVE_ENGINE.md,NETWORK_DNA.md,BYEDPI_INTEGRATION.md,ROUTING_RESEARCH.md,DEVELOPMENT_STATE.md,CHANGELOG.md,ENGINE_COMPARISON.md,ENGINE_ROADMAP.md,ARCHITECTURE.md,dependencies.json,README.md,THIRD_PARTY_NOTICES.md,SECURITY.md,LICENSE,QA.md -Destination $payload
Copy-Item licenses -Destination $payload -Recurse
function Write-PortableArchive($payload,$variant,[bool]$DiagnosticOnly){
& "$PSScriptRoot/Check-Payload.ps1" -Payload $payload -DiagnosticOnly:$DiagnosticOnly
$files=Get-ChildItem $payload -Force -File -Recurse
$files | ForEach-Object {
    $relative=[IO.Path]::GetRelativePath($payload,$_.FullName)
    "$((Get-FileHash -LiteralPath $_.FullName).Hash)  $relative"
} | Set-Content "$payload\MANIFEST.sha256" -Encoding utf8
New-Item $dist -ItemType Directory -Force | Out-Null
$name=if($DiagnosticOnly){'FlowDPI-0.7.0-preview-diagnostics-win-x64.zip'}else{'FlowDPI-0.7.0-preview-win-x64.zip'}
[IO.Compression.ZipFile]::CreateFromDirectory($payload,"$dist\$name")
"$((Get-FileHash "$dist\$name").Hash)  $name" | Set-Content "$dist\$variant-SHA256SUMS.txt" -Encoding ascii
}
if($Both){
    $diag=(New-Item (Join-Path $PSScriptRoot 'bin/diagnostics') -ItemType Directory).FullName
    Get-ChildItem $payload -Force | Where-Object Name -notin 'engine','trial' | Copy-Item -Destination $diag -Recurse
    Write-PortableArchive $diag 'diagnostics' $true
}
Write-PortableArchive $payload $variant $DiagnosticOnly.IsPresent
