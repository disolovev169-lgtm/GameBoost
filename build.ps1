$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw   = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$ico  = Join-Path $here 'app.ico'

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

& "$fw\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"$here\GameBoost.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" `
  /lib:"$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.ServiceProcess.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "$here\src\Core.cs" "$here\src\Shared.cs" "$here\src\Cooler.cs" "$here\src\Profile.cs" "$here\src\Agent.cs" "$here\src\PerfPage.cs" "$here\src\Etw.cs" "$here\src\Telemetry.cs" "$here\src\Overlay.cs" "$here\src\FpsBench.cs" "$here\src\Hardware.cs" "$here\src\CanRun.cs" "$here\src\CanRunPage.cs" "$here\src\PcTest.cs" "$here\src\PcTestPage.cs" "$here\src\OverlayPage.cs" "$here\src\Nexus.cs" "$here\src\ModInstall.cs" "$here\src\ModsPage.cs" "$here\src\Analyzer.cs" "$here\src\AnalyzePage.cs" "$here\src\Taskbar.cs" "$here\src\Hid.cs" "$here\src\Battery.cs" "$here\src\Headset.cs" "$here\src\CustomizePage.cs" "$here\src\Theme.cs" "$here\src\MainWindow.cs" "$here\src\Program.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка не удалась" }
"Собрано: $here\GameBoost.exe"

# --- помощник: отдельная маленькая служба (только код управления железом, без интерфейса) ---
& "$fw\csc.exe" /nologo /target:exe /codepage:65001 /optimize+ /out:"$here\GameBoostHelper.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" `
  /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.ServiceProcess.dll `
  "$here\src\Helper.cs" "$here\src\Agent.cs" "$here\src\Core.cs" "$here\src\Shared.cs" "$here\src\Cooler.cs" "$here\src\Profile.cs" "$here\src\Etw.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка помощника не удалась" }
"Собрано: $here\GameBoostHelper.exe"

# --- установщик: GameBoost.exe встраивается внутрь ---
$dist = Join-Path $here 'dist'; New-Item -ItemType Directory -Force $dist | Out-Null
& "$fw\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"$dist\GameBoost-Setup.exe" /win32icon:"$ico" /win32manifest:"$here\app.manifest" `
  /lib:"$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Core.dll /r:Microsoft.CSharp.dll `
  /resource:"$here\GameBoost.exe",GameBoost.exe /resource:"$here\GameBoostHelper.exe",GameBoostHelper.exe `
  "$here\setup\Setup.cs" "$here\src\Theme.cs" "$here\src\Shared.cs"
if ($LASTEXITCODE -ne 0) { throw "Сборка установщика не удалась" }
Copy-Item (Join-Path $here 'README-для-друзей.txt') $dist -Force
$ver = (Get-Item "$here\GameBoost.exe").VersionInfo.FileVersion -replace '\.0\.0$','' -replace '\.0$',''
Get-ChildItem $dist -Filter 'GameBoost-*.zip' | Remove-Item
$zip = Join-Path $dist ("GameBoost-" + $ver + ".zip")
Compress-Archive -Path "$dist\GameBoost-Setup.exe", "$dist\README-для-друзей.txt" -DestinationPath $zip
"Установщик: $dist\GameBoost-Setup.exe"
"Архив для отправки: $zip"