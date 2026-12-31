param([Parameter(Mandatory)][string]$Payload,[switch]$DiagnosticOnly,[switch]$NativeKit)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Payload).Path
$m=Get-Content "$PSScriptRoot/dependencies.json" -Raw|ConvertFrom-Json
$packages=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget/packages'}
$map=@{}
foreach($pair in $m.runtime.packages.PSObject.Properties){
    $id=$pair.Name
    $v=$m.runtime.version
    $file=Join-Path $packages "$id/$v/$id.$v.nupkg"
    if((Get-FileHash $file).Hash -cne $pair.Value){throw 'Runtime package changed'}
    dotnet nuget verify $file --all | Out-Null
    if($LASTEXITCODE){throw 'Runtime signature verification failed'}
    $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $file).Path)
    try{
        foreach($entry in $zip.Entries){
            if($entry.FullName -notmatch '^runtimes/win-x64/(?:native|lib/net10\.0)/((?:ru/)?[^/]+\.(?:dll|exe))$'){continue}
            $name=$Matches[1]
            $stream=$entry.Open()
            try{$map[$name]=@($map[$name])+(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
        }
    }finally{$zip.Dispose()}
}
$core=@('FlowDPI.dll','FlowDPI.exe','FlowDPI.runtimeconfig.json','FlowDPI.deps.json')
$docs=@('README.md','README-RU.md','LICENSE','COPYRIGHT','SECURITY.md','THIRD_PARTY_NOTICES.md','LICENSE-RU.md','COMMERCIAL.md','TRADEMARK.md','CONTRIBUTING.md','INSTALL.md','TROUBLESHOOTING.md','licenses/ByeDPI.txt','licenses/Cygwin-COPYING.LIB.txt','licenses/Cygwin-COPYING.txt','licenses/Cygwin-CYGWIN_LICENSE.txt','licenses/Flowseal-2.0.0.txt','licenses/kavl.txt','licenses/LuaJIT-reference.txt','licenses/MinGW-file-notices.txt','licenses/MinGW-w64.txt','licenses/NET.txt','licenses/THIRD-PARTY-NOTICES.TXT','licenses/WinDivert-2.2.2-A.txt','licenses/WindowsDesktop.txt','licenses/Zapret2-v1.0.7.txt','licenses/Zig.txt')
foreach($rel in $core+$docs){if(!(Test-Path -LiteralPath "$root/$rel" -PathType Leaf)){throw "Missing $rel"}}
if(!$DiagnosticOnly -and !(Test-Path "$root/engine/ciadpi.exe" -PathType Leaf)){throw 'Missing proxy'}
if(!$NativeKit -and !$DiagnosticOnly -and !(Test-Path "$root/trial/Test-Flowseal.ps1" -PathType Leaf)){throw 'Missing trial script'}
$count=0
foreach($item in Get-ChildItem -LiteralPath $root -Force -Recurse){
    if($item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Unexpected link'}
    if($item.PSIsContainer){continue}
    $name=[IO.Path]::GetRelativePath($root,$item.FullName).Replace('\','/')
    if($core -ccontains $name){continue}
    $hash=(Get-FileHash -LiteralPath $item.FullName).Hash
    if(!$DiagnosticOnly -and $name -ceq 'engine/ciadpi.exe' -and $hash -ceq $m.byeDpi.sha256){continue}
    if(!$NativeKit -and !$DiagnosticOnly -and $name -ceq 'trial/Test-Flowseal.ps1' -and $hash -ceq (Get-FileHash "$PSScriptRoot/Test-Flowseal.ps1").Hash){continue}
    if($docs -ccontains $name){
        if($hash -ne (Get-FileHash -LiteralPath "$PSScriptRoot/$name").Hash){throw "Changed document $name"}
    }elseif($map.ContainsKey($name) -and $map[$name] -contains $hash){$count++}
    else{throw "Unknown or modified payload file: $name"}
}
$assembly=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$root/FlowDPI.dll"))
if($assembly -match 'UpdatePublicKey|UpdateRoots|RunNative|OwnJob|<Bench>|<Smoke>|Kestrel|\bFake\b'){throw 'Test or legacy launch code present'}
if((Get-Item "$root/FlowDPI.exe").VersionInfo.ProductVersion -notlike '1.0.0-portable-review.1*'){throw 'Version mismatch'}
"Verified $count runtime files against signed packages"
