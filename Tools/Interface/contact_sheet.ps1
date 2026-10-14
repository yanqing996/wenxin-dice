param([string]$Resolution='1920x1080',[int]$Start=0)
Add-Type -AssemblyName System.Drawing
$folder="D:/Unity6_Migration/Docs/验收/界面采集/$Resolution"
$identity=Get-Content -Raw 'D:/Unity6_Migration/Builds/WenxinMirror/WenxinMirror_Data/StreamingAssets/build-info.json' | ConvertFrom-Json
$cutoff=[DateTime]::Parse($identity.createdUtc).ToUniversalTime()
$files=@(Get-ChildItem -LiteralPath $folder -Filter '*.png' | Where-Object {$_.LastWriteTimeUtc -ge $cutoff} | Sort-Object LastWriteTimeUtc | Select-Object -Skip $Start -First 20)
if($files.Count -eq 0){exit 1}
$rows=[Math]::Ceiling($files.Count/4.0)
$bitmap=[System.Drawing.Bitmap]::new(1920,[int]($rows*300))
$graphics=[System.Drawing.Graphics]::FromImage($bitmap)
$graphics.Clear([System.Drawing.Color]::FromArgb(28,34,32))
$font=[System.Drawing.Font]::new('Microsoft YaHei',14)
$brush=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(233,221,187))
for($i=0;$i -lt $files.Count;$i++) {
    $image=[System.Drawing.Image]::FromFile($files[$i].FullName)
    $scale=[Math]::Min(472.0/$image.Width,266.0/$image.Height)
    $w=[int]($image.Width*$scale);$h=[int]($image.Height*$scale)
    $x=($i%4)*480+4;$y=[Math]::Floor($i/4.0)*300+30
    $graphics.DrawString($files[$i].BaseName,$font,$brush,[single]$x,[single]($y-27))
    $graphics.DrawImage($image,[int]($x+(472-$w)/2),[int]($y+(266-$h)/2),$w,$h)
    $image.Dispose()
}
$path="D:/Unity6_Migration/Docs/验收/界面采集/contact-$Resolution-$Start.png"
$bitmap.Save($path,[System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose();$bitmap.Dispose();$font.Dispose();$brush.Dispose()
Write-Output $path
