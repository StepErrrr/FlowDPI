param([Parameter(Mandatory)][string]$Repository,[Parameter(Mandatory)][string]$CompilerZip,[Parameter(Mandatory)][string]$Scratch)
$ErrorActionPreference='Stop'
$m=(Get-Content "$PSScriptRoot/dependencies.json" -Raw|ConvertFrom-Json).byeDpi
function Assert-Digest($file,$expected){
    if((Get-FileHash -LiteralPath $file).Hash -ne $expected){throw "Unexpected digest for $file"}
}
Assert-Digest $CompilerZip $m.compilerSha256
$dir=(New-Item $Scratch -ItemType Directory).FullName
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $CompilerZip).Path,$dir)
$cc="$dir/zig-x86_64-windows-0.14.1/zig.exe"
Assert-Digest $cc $m.zigExe
git -C $Repository -c core.autocrlf=false archive --format=tar $m.commit -o "$dir/tree.tar"
if($LASTEXITCODE){throw 'git archive failed'}
Assert-Digest "$dir/tree.tar" $m.sourceTar
Push-Location $dir
try{
    tar -xf tree.tar
    if($LASTEXITCODE){throw 'tar failed'}
    & $cc cc -target x86_64-windows-gnu -D_DEFAULT_SOURCE -I. -std=c99 -O2 -s packets.c main.c conev.c proxy.c desync.c mpool.c extend.c win_service.c -lws2_32 -lmswsock -o ciadpi.exe
    if($LASTEXITCODE){throw 'Compilation failed'}
    Assert-Digest "$dir/ciadpi.exe" $m.sha256
    "Verified $dir/ciadpi.exe. Scan before staging."
}finally{Pop-Location}
