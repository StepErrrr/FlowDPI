# Read-only snapshots. Never launches a worker, tests, UAC, or clients.
param([ValidateRange(1,390)][int]$Seconds=1,[switch]$RouteCheck,[switch]$SelfTest,[switch]$PortableCheck,[switch]$Independent)
$ErrorActionPreference='Stop'
function Test-LocalPath($counts,[bool]$expectTunnel){
    if(!$counts.processes -or !($counts.physicalTCP+$counts.tunnelTCP+$counts.otherTCP)){return 'UNOBSERVED'}
    if($counts.otherTCP -or ($expectTunnel -and $counts.physicalTCP) -or (!$expectTunnel -and $counts.tunnelTCP)){return 'FAIL'}
    return 'PASS'
}
if($SelfTest){
    $sample=@{processes=1;physicalTCP=0;tunnelTCP=1;otherTCP=0}
    if((Test-LocalPath $sample $true) -ne 'PASS' -or (Test-LocalPath $sample $false) -ne 'FAIL'){throw 'Tunnel'}
    $sample.physicalTCP=1
    if((Test-LocalPath $sample $true) -ne 'FAIL' -or (Test-LocalPath $sample $false) -ne 'FAIL'){throw 'Mixed'}
    $sample.tunnelTCP=0
    if((Test-LocalPath $sample $false) -ne 'PASS'){throw 'Ethernet'}
    $sample.otherTCP=1
    if((Test-LocalPath $sample $false) -ne 'FAIL'){throw 'Ambiguous'}
    $sample.physicalTCP=$sample.otherTCP=0
    if((Test-LocalPath $sample $false) -ne 'UNOBSERVED'){throw 'Idle'}
    'PASS tunnel, mixed, physical, ambiguous, idle';return
}
if($PortableCheck){
    $app=Join-Path $PSScriptRoot 'FlowDPI'
    $manifest=Join-Path $app 'MANIFEST.sha256'
    if((Get-FileHash -LiteralPath $manifest).Hash -ne '8B31E4035DF45E7BE4DD6DD6816AA8CB6C96313E5FB88B839D8F640C9666DBB8'){throw 'Unrecognized portable manifest'}
    $entries=Get-Content -LiteralPath $manifest -Encoding UTF8
    $items=@(Get-ChildItem -LiteralPath $app -Force -Recurse)
    if(@($items|Where-Object {$_.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)}).Count -or
       @($items|Where-Object {!$_.PSIsContainer}).Count -ne $entries.Count+1){throw 'Unexpected portable contents'}
    foreach($line in $entries){
        $pin,$rel=$line -split '  ',2
        if((Get-FileHash -LiteralPath (Join-Path $app $rel)).Hash -ne $pin){throw "Changed file $rel"}
    }
    "PASS portable $($entries.Count) files"
    $archive=Join-Path $PSScriptRoot 'zapret-discord-youtube-2.0.0.zip'
    $issues=0
    function Check-Condition([bool]$ok,$label){
        if($ok){"PASS $label"}else{$script:issues++;"FAIL $label"}
    }
    Check-Condition ((Test-Path -LiteralPath $archive -PathType Leaf) -and (Get-FileHash -LiteralPath $archive).Hash -eq 'D684DD566FF286A4C4FC5615E06455058859F01E98142E2853468A9509AC3D70') 'Official Flowseal 2.0.0 ZIP'
    Check-Condition ([Environment]::Is64BitProcess -and (Get-CimInstance Win32_Processor|Select-Object -First 1).Architecture -eq 9 -and [Environment]::OSVersion.Version.Build -ge 17763 -and $PSVersionTable.PSVersion -ge [version]'5.1') 'Windows x64 and PowerShell'
    Check-Condition ((Test-Path "$env:SystemRoot\System32\winsqlite3.dll") -and $archive.Length -le 245 -and (Join-Path $app 'trial\Test-Flowseal.ps1').Length -le 245 -and ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($PSScriptRoot))).DriveType -eq 'Fixed') 'SQLite and short local path'
    $worker=Join-Path $app 'trial\Test-Flowseal.ps1'
    $policy=Get-ExecutionPolicy
    $zone=Get-Item -LiteralPath $worker -Stream Zone.Identifier -ErrorAction SilentlyContinue
    Check-Condition ($policy -notin 'Restricted','AllSigned' -and !($policy -eq 'RemoteSigned' -and $zone)) 'Local policy allows worker'
    try{$mp=Get-MpComputerStatus;Check-Condition ($mp.AntivirusEnabled -and $mp.RealTimeProtectionEnabled) 'Defender active'}catch{Check-Condition $false 'Defender status unavailable'}
    $up=@(Get-NetAdapter -Physical|Where-Object Status -eq Up)
    $defaults=@(Get-NetRoute -PolicyStore ActiveStore|Where-Object DestinationPrefix -match '/[01]$')
    $tun=@(Get-NetAdapter|Where-Object {$_.Status -eq 'Up' -and $_.InterfaceDescription -match 'VPN|Wintun|TAP-Windows|WireGuard'})
    Check-Condition ($up.Count -eq 1 -and $up[0].InterfaceType -eq 6 -and !$tun.Count -and $defaults.Count -gt 0 -and
        !@($defaults|Where-Object {$_.InterfaceIndex -ne $up[0].ifIndex -or $_.DestinationPrefix -match '/1$'}).Count) 'Single Ethernet and local default routes'
    $proxy=Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
    Check-Condition (!$proxy.ProxyEnable -and !$proxy.AutoConfigURL -and !$env:HTTP_PROXY -and !$env:HTTPS_PROXY -and !$env:ALL_PROXY) 'No explicit user or environment proxy'
    Check-Condition (!(Get-Process winws,winws2,ciadpi,FlowDPI -ErrorAction SilentlyContinue) -and !(Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'")) 'No competing engine or driver'
    Check-Condition (!(Get-ChildItem -LiteralPath $env:ProgramFiles -Directory -Filter 'FlowDPI-Test-*')) 'No earlier staging folders'
    $browsers=@(foreach($base in $env:ProgramFiles,${env:ProgramFiles(x86)}){
        foreach($relative in 'Google\Chrome\Application\chrome.exe','Microsoft\Edge\Application\msedge.exe'){
            if(Test-Path -LiteralPath (Join-Path $base $relative)){ $relative }
        }
    })
    Check-Condition ($browsers.Count -gt 0) 'Chrome or Edge installed'
    Check-Condition ([bool](Get-ChildItem "$env:LOCALAPPDATA\Discord\app-*\Discord.exe" -File -ErrorAction SilentlyContinue)) 'Discord desktop installed'
    if(Test-Path "$env:LOCALAPPDATA\StepErrrr\FlowDPI\profiles.db"){'NOTE existing per-user profiles.db'}
    'Manual check required: WinHTTP, automatic proxy discovery, upstream VPN, physical egress and UDP.'
    if($issues){throw "$issues prerequisite(s) failed. Do not start the trial."}
    return
}
if($Independent){$RouteCheck=$true}
$clock=[Diagnostics.Stopwatch]::StartNew()
$log=Join-Path ([IO.Path]::GetTempPath()) ('FlowDPI-Observe-'+[guid]::NewGuid().ToString('N')+'.jsonl')
"Log $log"
do{
    $adapters=Get-NetAdapter
    $physical=@($adapters|Where-Object {$_.HardwareInterface -and $_.Status -eq 'Up'})
    $tunnel=@($adapters|Where-Object {$_.Status -eq 'Up' -and $_.InterfaceDescription -match 'Wintun|TAP-Windows|WireGuard'})
    $addresses=@(Get-NetIPAddress)
    $direct=@($addresses|Where-Object InterfaceIndex -in $physical.ifIndex|ForEach-Object IPAddress)
    $vpn=@($addresses|Where-Object InterfaceIndex -in $tunnel.ifIndex|ForEach-Object IPAddress)
    $state=[ordered]@{utc=[DateTime]::UtcNow.ToString('o');physical=$physical.Count;tunnels=$tunnel.Count}
    $state.drivers=@(Get-CimInstance Win32_SystemDriver -Filter "Name LIKE 'WinDivert%'"|ForEach-Object State)
    $state.stages=@(Get-ChildItem -LiteralPath ([Environment]::GetFolderPath('ProgramFiles')) -Directory -Filter 'FlowDPI-Test-*'|Where-Object Name -Match '^FlowDPI-Test-[a-f0-9]{32}$').Count
    $tcp=@(Get-NetTCPConnection|Where-Object {$_.State -eq 'Established' -and $_.LocalAddress -notin '127.0.0.1','::1'})
    $udp=@(Get-NetUDPEndpoint|Where-Object LocalAddress -notin '127.0.0.1','::1')
    $names=@('FlowDPI','winws2','ciadpi','Discord','chrome','msedge')
    if(!$Independent){$names+='Codex','incy'}
    foreach($name in $names){
        $ids=@(Get-Process -Name $name -ErrorAction SilentlyContinue|ForEach-Object Id)
        $rows=@($tcp|Where-Object OwningProcess -in $ids)
        $state[$name]=[ordered]@{
            processes=$ids.Count
            physicalTCP=@($rows|Where-Object LocalAddress -in $direct).Count
            tunnelTCP=@($rows|Where-Object LocalAddress -in $vpn).Count
            otherTCP=@($rows|Where-Object {$_.LocalAddress -notin $direct -and $_.LocalAddress -notin $vpn}).Count
            udpBinds=@($udp|Where-Object OwningProcess -in $ids).Count
        }
    }
    if($RouteCheck){
        $state.localTcpOnly=[ordered]@{}
        foreach($app in $names){
            $state.localTcpOnly[$app]=Test-LocalPath $state[$app] ($app -eq 'Codex')
        }
        $state.externalEgress='UNVERIFIED'
        $state.udpPath='UNVERIFIED'
        $table=@(Get-NetRoute -PolicyStore ActiveStore|Where-Object {$_.DestinationPrefix -match '/[01]$'}|
            ForEach-Object {"$($_.InterfaceIndex)|$($_.DestinationPrefix)|$($_.NextHop)|$($_.RouteMetric)|$($_.InterfaceMetric)"}|Sort-Object)
        $sha=[Security.Cryptography.SHA256]::Create()
        try{$state.defaultRouteHash=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($table -join ';')))).Replace('-','')}
        finally{$sha.Dispose()}
    }
    $json=$state|ConvertTo-Json -Compress -Depth 4
    [IO.File]::AppendAllText($log,$json+[Environment]::NewLine)
    if($Seconds -eq 1){$json;break}
    Start-Sleep -Seconds 3
}while($clock.Elapsed.TotalSeconds -lt $Seconds)
