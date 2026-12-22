# FieldKit · 第一作者　GPT-6.3 Astra    联合作者　开个玩啸（B 站）
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$images=@()
foreach($size in 16,24,32,48,64,128,256){
 $image=[Drawing.Bitmap]::new($size,$size)
 $ctx=[Drawing.Graphics]::FromImage($image)
 $ctx.SmoothingMode='AntiAlias'
 $ctx.ScaleTransform(($size/64.0),($size/64.0))
 $bg=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#153e36'))
 $fg=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#ffca75'))
 $r=[Drawing.Drawing2D.GraphicsPath]::new()
 $r.AddArc(0,0,22,22,180,90);$r.AddArc(42,0,22,22,270,90);$r.AddArc(42,42,22,22,0,90);$r.AddArc(0,42,22,22,90,90);$r.CloseFigure()
 $ctx.FillPath($bg,$r)
 $points=[Drawing.PointF[]]@((14,15),(54,15),(47,23),(23,23),(23,29),(43,29),(36,37),(23,37),(23,51),(14,44) |ForEach-Object {[Drawing.PointF]::new($_[0],$_[1])})
 $ctx.FillPolygon($fg,$points)
 $buffer=[IO.MemoryStream]::new()
 $image.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
 $images+=@([PSCustomObject]@{Bytes=$buffer.ToArray();Size=$size})
 $ctx.Dispose();$image.Dispose();$buffer.Dispose();$fg.Dispose();$bg.Dispose();$r.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'FieldKit.ico')))
$writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$images.Count)
$offset=6+16*$images.Count
foreach($entry in $images){
 $writer.Write([byte]($entry.Size%256));$writer.Write([byte]($entry.Size%256));$writer.Write([int16]0)
 $writer.Write([int16]1);$writer.Write([int16]32);$writer.Write([int]$entry.Bytes.Length);$writer.Write([int]$offset)
 $offset+=$entry.Bytes.Length
}
foreach($entry in $images){$writer.Write([byte[]]$entry.Bytes)}
$writer.Dispose()
