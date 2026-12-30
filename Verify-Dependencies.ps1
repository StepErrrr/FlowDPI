# Offline, read-only Stage A. Never accepts or extracts an engine archive.
param([Parameter(Mandatory)][string]$WinDivertZip,
      [Parameter(Mandatory)][string]$X64Directory,
      [Parameter(Mandatory)][string]$ZapretChecksums)
$ErrorActionPreference='Stop'
$manifest=Get-Content "$PSScriptRoot/dependencies.json" -Raw | ConvertFrom-Json
$z=$manifest.zapret
$wd=$manifest.winDivert
function Assert-FileDigest($Path,$Expected){
    if((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -cne $Expected){throw 'Digest mismatch'}
}
function Test-DriverSignature($Signature){
    return $Signature.Status -eq 'Valid' -and $Signature.SignerCertificate.Thumbprint -ceq $wd.driverSignerThumbprint -and $null -ne $Signature.TimeStamperCertificate
}
if($z.state -ne 'BLOCKED' -or $z.bundled -or $wd.bundled){throw 'Invalid distribution policy'}
Assert-FileDigest "$PSScriptRoot/licenses/Zapret-reference.txt" $z.licenseSha256
Assert-FileDigest "$PSScriptRoot/licenses/WinDivert-2.2.2-A.txt" $wd.licenseSha256
Assert-FileDigest $ZapretChecksums $z.checksumsSha256
Assert-FileDigest $WinDivertZip $wd.zipSha256
$lines=Get-Content -LiteralPath $ZapretChecksums
foreach($item in @($wd.expectedX64.PSObject.Properties)+@($z.expectedX64.PSObject.Properties)){
    $expected="$($item.Value.ToLowerInvariant())  zapret-v72.13/binaries/windows-x86_64/$($item.Name)"
    if($lines -cnotcontains $expected){throw "Unexpected upstream digest for $($item.Name)"}
    if(!(Select-String -Path "$PSScriptRoot/Engine.cs" -SimpleMatch $item.Value)){throw 'Adapter pin mismatch'}
}
$X64Directory=(Resolve-Path -LiteralPath $X64Directory).Path
$files=@(Get-ChildItem -LiteralPath $X64Directory -Force)
if($files.Count -ne 2){throw 'Expect only the DLL and driver in the audit directory'}
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $WinDivertZip).Path)
try{
    $prefix='WinDivert-2.2.2-A/'
    $names=@('','README','include/','include/windivert.h','VERSION','doc/','doc/WinDivert.html','LICENSE','CHANGELOG','x86/WinDivert32.sys')
    foreach($arch in 'x86','x64'){
        foreach($leaf in '','netdump.exe','windivertctl.exe','WinDivert64.sys','passthru.exe','test.exe','socketdump.exe','streamdump.exe','netfilter.exe','webfilter.exe','WinDivert.dll','flowtrack.exe','WinDivert.lib'){
            $names+="$arch/$leaf"
        }
    }
    if($zip.Entries.Count -ne $names.Count){throw 'Unexpected entry count'}
    foreach($name in $names){if(!$zip.GetEntry($prefix+$name)){throw 'Unexpected entry set'}}
    foreach($name in 'LICENSE','x64/WinDivert64.sys','x64/WinDivert.dll'){
        $stream=$zip.GetEntry($prefix+$name).Open()
        try{$hash=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
        if($name -eq 'LICENSE'){if($hash -cne $wd.licenseSha256){throw 'Invalid license'};continue}
        $leaf=Split-Path $name -Leaf
        if($hash -cne $wd.expectedX64.$leaf){throw 'Unexpected component'}
        $path=Join-Path $X64Directory $leaf
        Assert-FileDigest $path $hash
        $reader=[IO.BinaryReader]::new([IO.File]::OpenRead($path))
        try{
            $reader.BaseStream.Position=60
            $reader.BaseStream.Position=$reader.ReadUInt32()
            if($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664){throw 'Not AMD64 PE'}
        }finally{$reader.Dispose()}
    }
    "Validated $($names.Count) ZIP entries, x64 headers, hashes and license pins"
}finally{$zip.Dispose()}
$driver=Get-AuthenticodeSignature -LiteralPath (Join-Path $X64Directory 'WinDivert64.sys')
$dll=Get-AuthenticodeSignature -LiteralPath (Join-Path $X64Directory 'WinDivert.dll')
if(!(Test-DriverSignature $driver)){throw 'Invalid driver signature'}
if($dll.Status -ne 'NotSigned' -or (Test-DriverSignature $dll)){throw 'Unsigned file policy failed'}
if(Test-DriverSignature ([pscustomobject]@{Status='HashMismatch';SignerCertificate=$driver.SignerCertificate;TimeStamperCertificate=$driver.TimeStamperCertificate})){throw 'Invalid signature accepted'}
if(Test-DriverSignature ([pscustomobject]@{Status='Valid';SignerCertificate=@{Thumbprint='00'};TimeStamperCertificate=$driver.TimeStamperCertificate})){throw 'Wrong signer accepted'}
'Driver signature valid. Rejected unsigned DLL as driver, simulated hash mismatch and wrong signer. Zapret remains BLOCKED.'
