# Local, explicitly approved Windows x64 test only. Does not install a persistent service.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive,[switch]$Preflight,[ValidatePattern('^[0-9a-f]{32}$')][string]$SessionId,[int]$ParentId)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=[Environment]::GetFolderPath('ProgramFiles')
$stage=Join-Path $root ('FlowDPI-Test-'+[guid]::NewGuid().ToString('N'))
$inputFile=[IO.File]::OpenRead($Archive)
# Only accept the old build's exact 38-file payload. Never follow links or
# delete unrecognized content, even after an interrupted trial.
function Remove-PreviousStage($folder,$legacy){
    if($folder.Name -cnotmatch '^FlowDPI-Test-[a-f0-9]{32}$' -or $folder.Parent.FullName -ne $root -or $folder.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){return}
    if((Get-Acl -LiteralPath $folder.FullName).GetOwner([Security.Principal.SecurityIdentifier]).Value -ne 'S-1-5-32-544'){return}
    $dirs=@(Get-ChildItem -LiteralPath $folder.FullName -Force)
    if($dirs.Count -ne 3){return}
    $files=@()
    foreach($dir in $dirs){
        if(!$dir.PSIsContainer -or $dir.Name -notin 'bin','lists','lua' -or $dir.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){return}
        foreach($file in Get-ChildItem -LiteralPath $dir.FullName -Force){
            $name=$dir.Name+'\'+$file.Name
            if($file.PSIsContainer -or $file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or !$legacy.ContainsKey($name)){return}
            $entry=$legacy[$name]
            if($file.Length -ne $entry.Length){return}
            $stream=$entry.Open()
            try{$expected=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
            if((Get-FileHash -LiteralPath $file.FullName).Hash -ne $expected){return}
            $files+=$file
        }
    }
    if($files.Count -ne 38){return}
    foreach($file in $files){[IO.File]::Delete($file.FullName)}
    foreach($dir in $dirs){[IO.Directory]::Delete($dir.FullName,$false)}
    [IO.Directory]::Delete($folder.FullName,$false)
}
function Remove-OwnedStage([string]$root,[string]$stage,$owned){
    if((Split-Path $stage) -ne $root -or (Split-Path $stage -Leaf) -cnotmatch '^FlowDPI-Test-[a-f0-9]{32}$'){throw 'Stage ownership unclear'}
    if(![IO.Directory]::Exists($stage)){return}
    if((Get-Item -LiteralPath $stage -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Stage link'}
    $dirs=@(Get-ChildItem -LiteralPath $stage -Force)
    $files=@()
    foreach($dir in $dirs){
        if(!$dir.PSIsContainer -or $dir.Name -notin 'bin','lists','lua' -or $dir.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Unknown stage item'}
        foreach($file in Get-ChildItem -LiteralPath $dir.FullName -Force){
            $relative=$dir.Name+'\'+$file.Name
            if($file.PSIsContainer -or $file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or !$owned.ContainsKey($relative)){throw 'Unowned file'}
            $files+=$file
        }
    }
    foreach($file in $files){[IO.File]::Delete($file.FullName)}
    foreach($dir in $dirs){[IO.Directory]::Delete($dir.FullName,$false)}
    [IO.Directory]::Delete($stage,$false)
}
$owned=@{}
$created=$false
$child=$null
try{
    $sha=(Get-FileHash -InputStream $inputFile -Algorithm SHA256).Hash
    if($sha -ne 'D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70'){throw 'Not the reviewed Flowseal 2.0.0 ZIP'}
    $inputFile.Position=0
    $zip=[IO.Compression.ZipArchive]::new($inputFile,[IO.Compression.ZipArchiveMode]::Read,$true)
    try{
        $reader=[IO.StreamReader]::new($zip.GetEntry('zapret-discord-youtube-2.0.0/general.bat').Open())
        try{$profile=$reader.ReadToEnd()}finally{$reader.Dispose()}
        # Interpret only the stock defaults from this hash-pinned release. Never run batch code.
        $reader=[IO.StreamReader]::new($zip.GetEntry('zapret-discord-youtube-2.0.0/service.bat').Open())
        try{$serviceText=$reader.ReadToEnd()}finally{$reader.Dispose()}
        function Field([string]$pattern){
            $hits=[regex]::Matches($serviceText,$pattern)
            if($hits.Count -ne 1){throw 'Unexpected Flowseal defaults'}
            $hits[0].Groups[1].Value
        }
        $actions=Field '(?m)^call :youtube_ws_mode ws-disorder "([^"]+)"'
        $ws=Field '(?m)^set "YoutubeWSOptions=(--wf-[^\r\n]+)"\r?$'
        $wsProfile=(Field '(?m)^set "YoutubeWSProfile=(--name=[^\r\n]+)"\r?$').Replace('%YoutubeWSActions%',$actions)
        $rules=($profile.Substring($profile.IndexOf('--wf-tcp-out=')) -replace '\^\s*\r?\n',' ' -replace '\s+',' ').Trim()
        $rules=$rules.Replace('%GameFilterTCP%','12').Replace('%GameFilterUDP%','12').Replace('%YoutubeWSOptions%',$ws).Replace('%YoutubeWSProfile%',$wsProfile).Replace('%LISTS%','..\lists\').Replace('%LUA%','..\lua\')
        if($rules.Contains('%') -or ($rules -split '--name=').Count -ne 11 -or
           !$rules.StartsWith('--wf-tcp-out=80,443,2053,2083,2087,2096,8443,12 --wf-udp-out=443,19294-19344,50000-50100,12 ') -or
           !$rules.Contains('--name=GooglevideoWS') -or !$rules.Contains('--import=h') -or !$rules.Contains('--import=i')){throw 'Profile mismatch'}
        $defaults=@{'ipset-exclude-user.txt'='203.0.113.113/32';'list-general-user.txt'='domain.example.abc';'list-exclude-user.txt'='domain.example.abc'}
        $payload=@{}
        foreach($entry in $zip.Entries){
            if($entry.FullName -match '^zapret-discord-youtube-2\.0\.0/(bin/[\w.-]+|lua/(blobs|zapret-lib|zapret-antidpi|wssize-compensate|wssize-retry)\.lua|lists/(list-general|list-google|list-exclude|ipset-all|ipset-exclude)\.txt)$'){
                $payload.Add($Matches[1].Replace('/','\'),$entry)
            }
        }
        if($payload.Count -ne 41){throw 'Payload mismatch'}
        foreach($ref in [regex]::Matches($rules,'\.\.\\((?:lists|lua)\\([\w.-]+))')){
            if(!$payload.ContainsKey($ref.Groups[1].Value) -and !$defaults.ContainsKey($ref.Groups[2].Value)){throw 'Missing profile dependency'}
        }
        if($Preflight){'Flowseal 2.0.0 / general / ws-disorder / 10 rules / TCP + UDP / 41 files + 3 defaults';return}
        if(!$SessionId -or $ParentId -le 0){throw 'Missing session'}
        $parent=[Diagnostics.Process]::GetProcessById($ParentId)
        $stop=[Threading.EventWaitHandle]::OpenExisting("Local\FlowDPI-$SessionId-stop")
        $ready=[Threading.EventWaitHandle]::OpenExisting("Local\FlowDPI-$SessionId-ready")
        $dirty=[Threading.EventWaitHandle]::OpenExisting("Local\FlowDPI-$SessionId-dirty")
        if($stop.WaitOne(0)){return}
        if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Administrator approval required'}
        if(-not [Environment]::Is64BitProcess){throw 'x64 required'}
        $status=Get-MpComputerStatus
        if(!$status.AntivirusEnabled -or !$status.RealTimeProtectionEnabled){throw 'Protection unavailable'}
        if((Get-Process winws,winws2,ciadpi -ErrorAction SilentlyContinue) -or (Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'")){throw 'Engine or driver already active'}
        $nic=@(Get-NetAdapter -Physical | Where-Object Status -eq Up)
        if($nic.Count -ne 1){throw 'Ambiguous physical route'}
        # Limit the official port filters to the physical NIC. No DNS snapshot,
        # proxy or route changes. Exclude current Codex and tunnel transport peers.
        $filter="ifIdx==$($nic[0].ifIndex) and !loopback"
        $protected=@(Get-Process -Name incy,Codex -ErrorAction SilentlyContinue|ForEach-Object Id)
        if($protected.Count){
            $peers=@(Get-NetTCPConnection -State Established|Where-Object OwningProcess -in $protected|Select-Object -ExpandProperty RemoteAddress -Unique)
            foreach($address in $peers){
                $ip=[Net.IPAddress]::Parse($address)
                if([Net.IPAddress]::IsLoopback($ip)){continue}
                if($ip.AddressFamily -eq 'InterNetwork'){$filter+=" and !(ip and (ip.SrcAddr==$ip or ip.DstAddr==$ip))"}
                elseif(!$ip.IsIPv6LinkLocal){$filter+=" and !(ipv6 and (ipv6.SrcAddr==$ip or ipv6.DstAddr==$ip))"}
            }
            $ports=@(Get-NetUDPEndpoint|Where-Object OwningProcess -in $protected|Select-Object -ExpandProperty LocalPort -Unique)
            foreach($port in $ports){$filter+=" and !(udp and ((outbound and udp.SrcPort==$port) or (inbound and udp.DstPort==$port)))"}
        }
        if($filter.Length -gt 3500){throw 'Too many protected endpoints'}
        if($parent.HasExited -or $stop.WaitOne(0)){return}
        $null=$dirty.Set()
        $legacy=$payload.Clone()
        foreach($name in 'lua\wssize-compensate.lua','lua\wssize-retry.lua','lists\ipset-all.txt'){$legacy.Remove($name)}
        $oldPath=Join-Path $root 'FlowDPI-Test-6f60ad0e19a340e29bf370b211935f5a'
        if(Test-Path -LiteralPath $oldPath){
            Remove-PreviousStage (Get-Item -LiteralPath $oldPath -Force) $legacy
            if(Test-Path -LiteralPath $oldPath){throw 'Unverified previous folder retained'}
        }
        New-Item -ItemType Directory -Path $stage|Out-Null
        $created=$true
        foreach($name in 'bin','lua','lists'){New-Item -ItemType Directory -Path (Join-Path $stage $name)|Out-Null}
        foreach($item in $payload.GetEnumerator()){
            $owned.Add($item.Key,$true)
            [IO.Compression.ZipFileExtensions]::ExtractToFile($item.Value,(Join-Path $stage $item.Key))
        }
        foreach($item in $defaults.GetEnumerator()){
            $owned.Add('lists\'+$item.Key,$true)
            [IO.File]::WriteAllText((Join-Path "$stage\lists" $item.Key),$item.Value+[Environment]::NewLine,[Text.Encoding]::ASCII)
        }
    }finally{$zip.Dispose()}
    $bin=Join-Path $stage bin
    $driver=Join-Path $bin WinDivert64.sys
    if((Get-FileHash -LiteralPath $driver).Hash -ne '8DA085332782708D8767BCACE5327A6EC7283C17CFB85E40B03CD2323A90DDC2' -or (Get-AuthenticodeSignature -LiteralPath $driver).Status -ne 'Valid'){throw 'Driver signature'}
    $engine=Join-Path $bin winws2.exe
    if((Get-FileHash -LiteralPath $engine).Hash -ne '9F25492575FF7C3F9E0D6211DAAC85704C309A0CA695423F0276D9EBDE3156AA'){throw 'Engine hash'}
    $psi=[Diagnostics.ProcessStartInfo]::new($engine)
    $psi.UseShellExecute=$false
    $psi.CreateNoWindow=$true
    $psi.WorkingDirectory=$bin
    $psi.Arguments='--wf-raw-filter="'+$filter+'" '+$rules
    $psi.EnvironmentVariables.Clear()
    foreach($key in 'windir','ProgramData','SystemDrive','COMSPEC'){
        $value=[Environment]::GetEnvironmentVariable($key,'Machine')
        if($value){$psi.EnvironmentVariables[$key]=$value}
    }
    $psi.EnvironmentVariables['SystemRoot']=[Environment]::GetFolderPath('Windows')
    $psi.EnvironmentVariables['PATH']=[Environment]::SystemDirectory
    $psi.EnvironmentVariables['TEMP']=$stage
    $psi.EnvironmentVariables['TMP']=$stage
    if(Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'"){throw 'Driver conflict'}
    if($parent.HasExited -or $stop.WaitOne(0)){return}
    $child=[Diagnostics.Process]::Start($psi)
    $clock=[Diagnostics.Stopwatch]::StartNew()
    if($child.WaitForExit(1200)){throw 'Startup failed'}
    $live=@(Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'" | Where-Object {$_.State -eq 'Running' -and $_.PathName.Trim('"') -in @($driver,"\??\$driver")})
    if($live.Count -ne 1 -or $child.HasExited){throw 'Driver ownership not confirmed'}
    $null=$ready.Set()
    while($clock.Elapsed.TotalSeconds -lt 300 -and !$parent.HasExited -and !$stop.WaitOne(250)){
        if($child.HasExited){throw 'Engine exited early'}
    }
}finally{
    $inputFile.Dispose()
    if($child){
        try{
            if(!$child.HasExited){try{$child.Kill()}catch{if(!$child.HasExited){throw}}}
            if(!$child.WaitForExit(4000)){throw 'Shutdown not confirmed'}
        }finally{$child.Dispose()}
    }
    if($created){
        # WinDivert can unregister while the process exits. Recheck the exact path
        # before each operation and allow SCM time to finish pending deletion.
        if($child){
            for($i=0;$i -lt 32;$i++){
                $own=@(Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'" | Where-Object {
                    if(!$_.PathName){throw 'Unknown driver path'}
                    $_.PathName.Trim('"') -in @($driver,"\??\$driver")
                })
                if(!$own.Count){break}
                foreach($service in $own){
                    if($service.State -eq 'Running'){& "$env:SystemRoot\System32\sc.exe" stop $service.Name | Out-Null}
                    elseif($service.State -eq 'Stopped'){& "$env:SystemRoot\System32\sc.exe" delete $service.Name | Out-Null}
                }
                Start-Sleep -Milliseconds 200
            }
            if($own.Count){throw 'Driver cleanup not confirmed'}
        }
        if($child -and (Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'")){throw 'Driver shutdown not confirmed'}
        for($i=0;$i -lt 12;$i++){
            try{Remove-OwnedStage $root $stage $owned;break}
            catch [IO.IOException]{if($i -eq 11){throw};Start-Sleep -Milliseconds 200}
        }
        if(Test-Path -LiteralPath $stage){throw 'Temporary folder cleanup not confirmed'}
        $null=$dirty.Reset()
    }
}
