param([string]$OutputExe='ScreenTime.exe')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    Add-Type -AssemblyName System.Drawing
    $bmp=New-Object System.Drawing.Bitmap 64,64
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode='AntiAlias'
    $blue=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(54,95,233))
    $g.FillEllipse($blue,0,0,64,64)
    $pen=New-Object Drawing.Pen ([Drawing.Color]::White),6
    $pen.StartCap='Round'
    $pen.EndCap='Round'
    $g.DrawLine($pen,19,43,19,33)
    $g.DrawLine($pen,32,43,32,17)
    $g.DrawLine($pen,45,43,45,26)
    $g.Dispose()
    $ms=New-Object IO.MemoryStream
    $bmp.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
    $w=New-Object IO.BinaryWriter ([IO.File]::Create((Join-Path $PSScriptRoot "ScreenTime.ico")))
    $w.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
    $w.Write([int]$ms.Length)
    $w.Write([int]22)
    $w.Write($ms.ToArray())
    $w.Dispose()
    $bmp.Dispose()
    $fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    & "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:$OutputExe /win32icon:ScreenTime.ico /resource:Window.xaml,Window.xaml /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\PresentationFramework.dll" /r:"$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll Tracker.cs App.cs Review.cs ReviewUI.cs Timeline.cs Questions.cs Chat.cs Checks.cs
    if($LASTEXITCODE -ne 0){throw 'Build failed'}
} finally {Pop-Location}
