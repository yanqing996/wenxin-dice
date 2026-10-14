param([int]$Width=1920,[int]$Height=1080)
$ErrorActionPreference='Stop'
$projectRoot='D:/Unity6_Migration'
$resolutionName="$($Width)x$($Height)"
$outputFolder=Join-Path $projectRoot "Docs/验收/界面采集/$resolutionName"
New-Item -ItemType Directory -Force $outputFolder | Out-Null
$pages=@('title-reference','quiz','creation-reference','creation-jobs','creation-pasts','face-body0',
    'game','daily-travel','region-danfang-trade','attributes','journal','peers','npc-reference','npc-event',
    'zhujidan','cuigucao','random-event','scene-quiz','rescue-result','regional-bag','regional-map',
    'tasks','tasks-side','tasks-completed','settings','settings-sound','settings-saves','music','slots',
    'slots-overwrite','quit','expedition','expedition-prepared','expedition-failed','expedition-return',
    'expedition-combat','preparation','breakthrough','ending')
$identity=Get-Content -Raw "$projectRoot/Builds/WenxinMirror/WenxinMirror_Data/StreamingAssets/build-info.json" | ConvertFrom-Json
$assemblyHash=(Get-FileHash "$projectRoot/Builds/WenxinMirror/WenxinMirror_Data/Managed/Assembly-CSharp.dll" -Algorithm SHA256).Hash
$results=@()
foreach($page in $pages) {
    $screenshot="$outputFolder/$page.png"
    $log="$projectRoot/Logs/fullui-$resolutionName-$page.log"
    $playerArgs="--acceptance --capture-only --ui-preview $page --acceptance-screenshot $screenshot -screen-width $Width -screen-height $Height -screen-fullscreen 0 -logFile $log"
    $player=Start-Process -FilePath "$projectRoot/Builds/WenxinMirror/WenxinMirror.exe" -ArgumentList $playerArgs -WindowStyle Hidden -PassThru
    $finished=$player.WaitForExit(45000)
    if(-not $finished){Stop-Process -Id $player.Id; $code=-1}else{$player.Refresh();$code=$player.ExitCode}
    $logText=if(Test-Path -LiteralPath $log){Get-Content -Raw -LiteralPath $log}else{''}
    $passed=$finished -and $code -eq 0 -and (Test-Path -LiteralPath $screenshot) -and
        $logText.Contains('[Player视觉验收] PASS') -and $logText -notmatch '(NullReferenceException|MissingReferenceException|ArgumentException):|\[Player视觉验收\] FAIL'
    $results+= [pscustomobject]@{page=$page;passed=$passed;exitCode=$code;screenshot=$screenshot;log=$log}
    Write-Output "$resolutionName $page : $passed (exit $code)"
    if(-not $passed){break}
}
$report=[pscustomobject]@{resolution=$resolutionName;version=$identity.version;sourceSha256=$identity.sourceSha256;assemblySha256=$assemblyHash;expected=$pages.Count;captured=$results.Count;results=$results}
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$outputFolder/verification.json" -Encoding utf8
if($results.Count -ne $pages.Count -or ($results | Where-Object {-not $_.passed})){exit 1}
