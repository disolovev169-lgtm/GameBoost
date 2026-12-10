$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw   = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$ico  = Join-Path $here 'app.ico'
$logo = Join-Path $here 'icon.png'   # своя иконка программы: квадратная картинка; из неё делается app.ico во всех размерах

# --- иконка из icon.png (если он новее app.ico) ---
if ((Test-Path $logo) -and (-not (Test-Path $ico) -or (Get-Item $logo).LastWriteTime -gt (Get-Item $ico).LastWriteTime)) {
  Add-Type -AssemblyName System.Drawing
  $src = [Drawing.Image]::FromFile($logo)
  $sizes = 256, 64, 48, 32, 24, 16
  $frames = foreach ($s in $sizes) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'; $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([Drawing.Color]::Transparent)
    $k = [Math]::Min($s / $src.Width, $s / $src.Height); $w = [int]($src.Width * $k); $h = [int]($src.Height * $k)
    $g.DrawImage($src, [int](($s - $w) / 2), [int](($s - $h) / 2), $w, $h)
    $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
    ,$ms.ToArray()
  }
  $src.Dispose()
  $fs = [IO.File]::Create($ico); $bw = New-Object IO.BinaryWriter $fs
  $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
  $offset = 6 + 16 * $sizes.Count
  for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$frames[$i].Length); $bw.Write([uint32]$offset)
    $offset += $frames[$i].Length
  }
  foreach ($f in $frames) { $bw.Write([byte[]]$f) }
  $bw.Close()
  "Иконка: app.ico собрана из icon.png"
}
[string[]]$logoRes = if (Test-Path $logo) { @("/resource:$logo,logo.png") } else { @() }

# --- иконка: молния на зелёном градиенте (PNG-кадры внутри .ico) ---
if (-not (Test-Path $ico)) {
  Add-Type -AssemblyName System.Drawing
  $sizes = 256, 64, 48, 32, 16
  $pngs = foreach ($s in $sizes) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode = 'AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
    $r = [single]($s * 0.22); $path = New-Object Drawing.Drawing2D.GraphicsPath
    $w = [single]($s - 1)
    $path.AddArc(0, 0, $r, $r, 180, 90); $path.AddArc($w - $r, 0, $r, $r, 270, 90); $path.AddArc($w - $r, $w - $r, $r, $r, 0, 90); $path.AddArc(0, $w - $r, $r, $r, 90, 90); $path.CloseFigure()
    $br = New-Object Drawing.Drawing2D.LinearGradientBrush ([Drawing.PointF]::new(0,0)), ([Drawing.PointF]::new($s,$s)), ([Drawing.Color]::FromArgb(255,75,234,133)), ([Drawing.Color]::FromArgb(255,30,201,176))
    $g.FillPath($br, $path)
    $k = $s / 100.0
    $pts = @(@(58,10),@(24,56),@(46,56),@(38,90),@(76,40),@(54,40),@(62,10)) | ForEach-Object { [Drawing.PointF]::new([single]($_[0]*$k), [single]($_[1]*$k)) }
    $g.FillPolygon((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255,5,32,15))), [Drawing.PointF[]]$pts)
    $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $g.Dispose(); $bmp.Dispose()
    ,$ms.ToArray()
  }
  $fs = [IO.File]::Create($ico); $bw = New-Object IO.BinaryWriter $fs
  $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
  $offset = 6 + 16 * $sizes.Count
  for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$offset)
    $offset += $pngs[$i].Length
  }
  foreach ($p in $pngs) { $bw.Write([byte[]]$p) }
  $bw.Close()
}

& "$fw\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"$here\GulaFast.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" @logoRes `
  /lib:"$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.ServiceProcess.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "$here\src\Core.cs" "$here\src\Shared.cs" "$here\src\Cooler.cs" "$here\src\CpuTemp.cs" "$here\src\Profile.cs" "$here\src\Agent.cs" "$here\src\Tune.cs" "$here\src\Watcher.cs" "$here\src\PerfPage.cs" "$here\src\Etw.cs" "$here\src\Telemetry.cs" "$here\src\Overlay.cs" "$here\src\Render.cs" "$here\src\FpsBench.cs" "$here\src\Sounds.cs" "$here\src\SettingsPage.cs" "$here\src\Hardware.cs" "$here\src\CanRun.cs" "$here\src\CanRunPage.cs" "$here\src\TileArt.cs" "$here\src\TilesPage.cs" "$here\src\PcTest.cs" "$here\src\PcTestPage.cs" "$here\src\PeriphTest.cs" "$here\src\OverlayPage.cs" "$here\src\Nexus.cs" "$here\src\ModInstall.cs" "$here\src\ModsPage.cs" "$here\src\Analyzer.cs" "$here\src\AnalyzePage.cs" "$here\src\Taskbar.cs" "$here\src\Hid.cs" "$here\src\Battery.cs" "$here\src\Headset.cs" "$here\src\CustomizePage.cs" "$here\src\Theme.cs" "$here\src\MainWindow.cs" "$here\src\Program.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка не удалась" }
"Собрано: $here\GulaFast.exe"

# --- помощник: отдельная маленькая служба (только код управления железом, без интерфейса) ---
& "$fw\csc.exe" /nologo /target:exe /codepage:65001 /optimize+ /out:"$here\GulaFastHelper.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" `
  /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.ServiceProcess.dll `
  "$here\src\Helper.cs" "$here\src\Agent.cs" "$here\src\Core.cs" "$here\src\Tune.cs" "$here\src\Shared.cs" "$here\src\Cooler.cs" "$here\src\CpuTemp.cs" "$here\src\Profile.cs" "$here\src\Etw.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка помощника не удалась" }
"Собрано: $here\GulaFastHelper.exe"

# --- установщик: GulaFast.exe встраивается внутрь ---
# библиотека датчиков (LibreHardwareMonitor, MPL-2.0) и установщик драйвера PawnIO лежат в third_party и едут внутри установщика
[string[]]$sensorRes = Get-ChildItem (Join-Path $here 'third_party') -Include *.dll,PawnIO_setup.exe -Recurse | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$dist = Join-Path $here 'dist'; New-Item -ItemType Directory -Force $dist | Out-Null
& "$fw\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"$dist\GulaFast-Setup.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" @logoRes `
  /lib:"$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Core.dll /r:Microsoft.CSharp.dll `
  /resource:"$here\GulaFast.exe",GulaFast.exe /resource:"$here\GulaFastHelper.exe",GulaFastHelper.exe @sensorRes `
  "$here\setup\Setup.cs" "$here\src\Theme.cs" "$here\src\Shared.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка установщика не удалась" }
Copy-Item (Join-Path $here 'README-для-друзей.txt') $dist -Force
$ver = (Get-Item "$here\GulaFast.exe").VersionInfo.FileVersion -replace '\.0\.0$','' -replace '\.0$',''
Get-ChildItem $dist -Filter 'GulaFast-*.zip' | Remove-Item
$zip = Join-Path $dist ("GulaFast-" + $ver + ".zip")
Compress-Archive -Path "$dist\GulaFast-Setup.exe", "$dist\README-для-друзей.txt" -DestinationPath $zip
"Установщик: $dist\GulaFast-Setup.exe"
"Архив для отправки: $zip"