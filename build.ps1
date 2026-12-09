# Builds MediaConverter.exe (uses the C# compiler that ships with Windows, no installs needed).
Add-Type -AssemblyName System.Drawing
$root = $PSScriptRoot
$icoPath = Join-Path $root 'src\icon.ico'

# --- icon: rounded gradient square with a white play triangle
$sz = 256
$bmp = New-Object Drawing.Bitmap $sz, $sz
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.Clear([Drawing.Color]::Transparent)
$rect = New-Object Drawing.RectangleF 8, 8, 240, 240
$path = New-Object Drawing.Drawing2D.GraphicsPath
$d = 100
$path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
$path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
$path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
$path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
$path.CloseFigure()
$br = New-Object Drawing.Drawing2D.LinearGradientBrush $rect, ([Drawing.Color]::FromArgb(124, 92, 255)), ([Drawing.Color]::FromArgb(45, 190, 245)), 45
$g.FillPath($br, $path)
$tri = [Drawing.PointF[]]@((New-Object Drawing.PointF 100, 74), (New-Object Drawing.PointF 100, 182), (New-Object Drawing.PointF 190, 128))
$g.FillPolygon([Drawing.Brushes]::White, $tri)
$g.Dispose()
$ms = New-Object IO.MemoryStream
$bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
$png = $ms.ToArray()
$fs = [IO.File]::Create($icoPath)
$bw = New-Object IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
$bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
$bw.Write([uint16]1); $bw.Write([uint16]32)
$bw.Write([uint32]$png.Length); $bw.Write([uint32]22)
$bw.Write($png)
$bw.Close()

# --- compile
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $root 'MediaConverter.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/out:$exe" "/win32icon:$icoPath" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" "/r:C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" /r:System.Xaml.dll (Join-Path $root 'src\App.cs') (Join-Path $root 'src\Engine.cs') (Join-Path $root 'src\Images.cs')
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
"Built: $exe"


