$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$reviewRoot='D:/Unity6_Migration'
$reviewOut=Join-Path $reviewRoot 'Docs/验收/立绘检查'
New-Item -ItemType Directory -Path $reviewOut -Force | Out-Null
$reviewFont=[System.Drawing.Font]::new('Microsoft YaHei',18)
$reviewSmall=[System.Drawing.Font]::new('Microsoft YaHei',13)
$reviewBrush=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(239,226,201))
$reviewDim=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(172,184,178))
$reviewNames=@{'hero_0'='蓝衣主角';'hero_1'='棕衣主角';'hero_2'='深蓝主角';'erogue'='散修';'edemon'='魔修';'ewolf'='饿狼';'esoul'='妖魂';'egolem'='丹房傀儡'}
$reviewPoses=@{'idle'='等待';'attack'='攻击';'defend'='防御'}
$reviewManifest=@()
function New-ReviewSheet([string]$reviewTitle,[string]$reviewFile,[object[]]$reviewEntries,[bool]$reviewDetail=$false){
    $reviewColumns=3;$reviewCellW=600;$reviewCellH=if($reviewDetail){380}else{530}
    $reviewRows=[int][Math]::Ceiling($reviewEntries.Count/3.0)
    $reviewBitmap=[System.Drawing.Bitmap]::new(1800,70+$reviewRows*$reviewCellH)
    $reviewG=[System.Drawing.Graphics]::FromImage($reviewBitmap)
    $reviewG.Clear([System.Drawing.Color]::FromArgb(47,55,51))
    $reviewG.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $reviewG.DrawString($reviewTitle,$reviewFont,$reviewBrush,18,15)
    for($reviewI=0;$reviewI -lt $reviewEntries.Count;$reviewI++){
        $reviewEntry=$reviewEntries[$reviewI]
        $reviewPath=Join-Path $reviewRoot $reviewEntry.Path
        $reviewImage=[System.Drawing.Image]::FromFile($reviewPath)
        $reviewX=($reviewI%3)*$reviewCellW;$reviewY=70+[Math]::Floor($reviewI/3.0)*$reviewCellH
        $reviewG.FillRectangle([System.Drawing.Brushes]::DimGray,[int]$reviewX,[int]$reviewY,$reviewCellW-2,1)
        $reviewG.DrawString($reviewEntry.Label,$reviewFont,$reviewBrush,[single]($reviewX+12),[single]($reviewY+9))
        $reviewG.DrawString([System.IO.Path]::GetFileName($reviewEntry.Path),$reviewSmall,$reviewDim,[single]($reviewX+12),[single]($reviewY+40))
        $reviewRect=[System.Drawing.RectangleF]::new(0,0,$reviewImage.Width,$reviewImage.Height)
        if($reviewDetail){
            $reviewCrop=$reviewEntry.Crop
            $reviewRect=[System.Drawing.RectangleF]::new([single]($reviewCrop[0]*$reviewImage.Width),[single]($reviewCrop[1]*$reviewImage.Height),[single]($reviewCrop[2]*$reviewImage.Width),[single]($reviewCrop[3]*$reviewImage.Height))
        }
        $reviewScale=[Math]::Min(($reviewCellW-24)/$reviewRect.Width,($reviewCellH-82)/$reviewRect.Height)
        $reviewW=[single]($reviewRect.Width*$reviewScale);$reviewH=[single]($reviewRect.Height*$reviewScale)
        $reviewDest=[System.Drawing.RectangleF]::new([single]($reviewX+($reviewCellW-$reviewW)/2),[single]($reviewY+74+($reviewCellH-82-$reviewH)/2),$reviewW,$reviewH)
        $reviewG.DrawImage($reviewImage,$reviewDest,$reviewRect,[System.Drawing.GraphicsUnit]::Pixel)
        $reviewImage.Dispose()
    }
    $reviewBitmap.Save((Join-Path $reviewOut $reviewFile),[System.Drawing.Imaging.ImageFormat]::Png)
    $reviewG.Dispose();$reviewBitmap.Dispose()
    Write-Output $reviewFile
}
function Get-BattleEntries([string[]]$reviewIds){
    foreach($reviewId in $reviewIds){foreach($reviewPose in @('idle','attack','defend')){
        $reviewPath=if($reviewPose -eq 'attack'){"Assets/Resources/Art/BattleAttack01/$reviewId.png"}else{"Assets/Resources/Art/BattleTurn02/$reviewId"+"_$reviewPose.png"}
        $reviewCrop=if($reviewId.StartsWith('hero')){@(.04,.18,.76,.38)}elseif($reviewId -in @('edemon','erogue')){@(.28,.20,.71,.36)}else{@(.02,.18,.76,.65)}
        [pscustomobject]@{Path=$reviewPath;Label="$($reviewNames[$reviewId]) · $($reviewPoses[$reviewPose])";Crop=$reviewCrop}
    }}
}
$reviewHeroes=@(Get-BattleEntries @('hero_0','hero_1','hero_2'))
$reviewHuman=@(Get-BattleEntries @('erogue','edemon'))
$reviewBeasts=@(Get-BattleEntries @('ewolf','esoul','egolem'))
$reviewPortraitNames=@('av_player_0','av_player_1','av_player_2','av_chenmo','av_liqing','av_qinxiaoman','av_sun7','av_wushuang','av_zhouyan')
$reviewPortraitLabels=@('蓝衣主角','棕衣主角','深蓝主角','陈默','李青','秦小满','孙七','吴霜','周炎')
$reviewPortraits=@(for($reviewI=0;$reviewI -lt 9;$reviewI++){[pscustomobject]@{Path="Assets/Resources/Art/$($reviewPortraitNames[$reviewI]).png";Label=$reviewPortraitLabels[$reviewI]}})
New-ReviewSheet '01 / 主角战斗立绘：每行一套主角，列为等待／攻击／防御' '01-主角九姿态.png' $reviewHeroes
New-ReviewSheet '02 / 人形敌人：每行一类，列为等待／攻击／防御' '02-人形敌人六姿态.png' $reviewHuman
New-ReviewSheet '03 / 非人形敌人：每行一类，列为等待／攻击／防御' '03-妖兽傀儡九姿态.png' $reviewBeasts
New-ReviewSheet '04 / 战斗外立绘：3套主角与6名NPC' '04-主角与NPC九立绘.png' $reviewPortraits
New-ReviewSheet '05 / 主角肩肘手部放大：裁切用于复查，原资源未改动' '05-主角手部放大.png' $reviewHeroes $true
New-ReviewSheet '06 / 人形敌人肩肘手部放大：裁切用于复查，原资源未改动' '06-敌人手部放大.png' $reviewHuman $true
$reviewAll=@($reviewHeroes)+@($reviewHuman)+@($reviewBeasts)+@($reviewPortraits)
foreach($reviewEntry in $reviewAll){$reviewItem=Get-Item -LiteralPath (Join-Path $reviewRoot $reviewEntry.Path);$reviewManifest+=[pscustomobject]@{Label=$reviewEntry.Label;Path=$reviewEntry.Path;SHA256=(Get-FileHash -LiteralPath $reviewItem.FullName -Algorithm SHA256).Hash;ModifiedUtc=$reviewItem.LastWriteTimeUtc.ToString('o')}}
$reviewManifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $reviewOut '资源清单.json') -Encoding utf8
$reviewFont.Dispose();$reviewSmall.Dispose();$reviewBrush.Dispose();$reviewDim.Dispose()
Write-Output "Reviewed snapshots: $($reviewManifest.Count)"
