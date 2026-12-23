# Dessine l'icone du logiciel (icone.ico).
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$image = New-Object System.Drawing.Bitmap 256, 256
$g = [System.Drawing.Graphics]::FromImage($image)
$g.SmoothingMode = "AntiAlias"
$forme = New-Object System.Drawing.Drawing2D.GraphicsPath
$forme.AddArc(8, 8, 120, 120, 180, 90); $forme.AddArc(128, 8, 120, 120, 270, 90)
$forme.AddArc(128, 128, 120, 120, 0, 90); $forme.AddArc(8, 128, 120, 120, 90, 90); $forme.CloseFigure()
$degrade = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Rectangle 0, 0, 256, 256), ([System.Drawing.Color]::FromArgb(108, 112, 255)), ([System.Drawing.Color]::FromArgb(176, 92, 255)), 45.0
$g.FillPath($degrade, $forme)
# Une enceinte et ses ondes.
$blanc = [System.Drawing.Brushes]::White
$g.FillPolygon($blanc, [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point 52, 100), (New-Object System.Drawing.Point 86, 100), (New-Object System.Drawing.Point 130, 62),
    (New-Object System.Drawing.Point 130, 194), (New-Object System.Drawing.Point 86, 156), (New-Object System.Drawing.Point 52, 156)))
$stylo = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 15
$stylo.StartCap = "Round"; $stylo.EndCap = "Round"
$g.DrawArc($stylo, 108, 90, 66, 76, -48, 96)
$g.DrawArc($stylo, 106, 58, 108, 140, -48, 96)
$g.Dispose()

$png = New-Object System.IO.MemoryStream
$image.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$octets = $png.ToArray()
$flux = [System.IO.File]::Create("$PSScriptRoot\icone.ico")
$e = New-Object System.IO.BinaryWriter $flux
$e.Write([uint16]0); $e.Write([uint16]1); $e.Write([uint16]1)
$e.Write([byte]0); $e.Write([byte]0); $e.Write([byte]0); $e.Write([byte]0)
$e.Write([uint16]1); $e.Write([uint16]32); $e.Write([uint32]$octets.Length); $e.Write([uint32]22)
$e.Write($octets)
$e.Close()
$image.Dispose()
"icone.ico cree."
