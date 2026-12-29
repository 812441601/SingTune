# Draw the application's original five-bar vector mark at each Windows icon size.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$target = Join-Path $PSScriptRoot '..\App\SingTune.ico'
$sizes = @(16,20,24,32,40,48,64,128,256)
$writer = [IO.BinaryWriter]::new([IO.File]::Create($target))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    $images = [Collections.Generic.List[byte[]]]::new()
    foreach($size in $sizes){
        $bmp = [Drawing.Bitmap]::new($size,$size)
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.ScaleTransform($size/36.0,$size/36.0)
        $p = [Drawing.Drawing2D.GraphicsPath]::new()
        $p.AddArc(1,1,18,18,180,90);$p.AddArc(17,1,18,18,270,90)
        $p.AddArc(17,17,18,18,0,90);$p.AddArc(1,17,18,18,90,90);$p.CloseFigure()
        $paint=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(98,73,205))
        $g.FillPath($paint,$p)
        $pen=[Drawing.Pen]::new([Drawing.Color]::White,2.65)
        $pen.StartCap=$pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
        $heights=@(3,7,11,4,7)
        for($i=0;$i -lt 5;$i++){ $x=8+5*$i; $g.DrawLine($pen,$x,(18-$heights[$i]),$x,(18+$heights[$i])) }
        $stream=[IO.MemoryStream]::new()
        $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        $images.Add($stream.ToArray())
        $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0)
        $writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([uint32]$stream.Length);$writer.Write([uint32]$offset)
        $offset+=$stream.Length
        $stream.Dispose();$pen.Dispose();$paint.Dispose();$p.Dispose();$g.Dispose();$bmp.Dispose()
    }
    foreach($data in $images){ $writer.Write($data) }
} finally { $writer.Dispose() }
