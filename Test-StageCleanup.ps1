# Execute only the cleanup function over private fixtures. No worker entry point.
$ErrorActionPreference='Stop'
$tokens=$null
$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\Test-Flowseal.ps1",[ref]$tokens,[ref]$errors)
if($errors.Count){throw 'Worker parse failed'}
$fn=$ast.Find({param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq 'Remove-OwnedStage'},$false)
. ([scriptblock]::Create($fn.Extent.Text))
$root=Join-Path ([IO.Path]::GetTempPath()) ('FlowDPI-QA-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($root)
$owned=@{'bin\sample.txt'=$true}
foreach($mode in 'empty','partial','repeat','unknown','nested'){
    $stage=Join-Path $root ('FlowDPI-Test-'+[guid]::NewGuid().ToString('N'))
    $null=[IO.Directory]::CreateDirectory($stage)
    $known=Join-Path $stage 'bin\sample.txt'
    if($mode -ne 'empty'){
        $null=[IO.Directory]::CreateDirectory((Join-Path $stage 'bin'))
        [IO.File]::WriteAllText($known,'sample')
    }
    if($mode -in 'unknown','nested'){
        $other=Join-Path $stage 'bin\unrelated'
        if($mode -eq 'unknown'){[IO.File]::WriteAllText($other,'keep')}
        else{$null=[IO.Directory]::CreateDirectory($other)}
        $refused=$false
        try{Remove-OwnedStage $root $stage $owned}catch{$refused=$_.Exception.Message -eq 'Unowned file'}
        if(!$refused -or !(Test-Path -LiteralPath $known) -or !(Test-Path -LiteralPath $other)){throw 'Unrelated entry not protected'}
        if($mode -eq 'unknown'){[IO.File]::Delete($other)}else{[IO.Directory]::Delete($other,$false)}
    }
    Remove-OwnedStage $root $stage $owned
    Remove-OwnedStage $root $stage $owned
    if(Test-Path -LiteralPath $stage){throw 'Cleanup incomplete'}
    "PASS $mode"
}
[IO.Directory]::Delete($root,$false)
