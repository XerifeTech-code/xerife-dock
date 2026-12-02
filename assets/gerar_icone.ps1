# Gera assets\icone.ico (PNG 256/64/48/32/16 dentro de um .ico)
Add-Type -AssemblyName System.Drawing
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path

function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

function Draw-Icon([int]$n) {
    $bmp = New-Object System.Drawing.Bitmap $n, $n
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $k = $n / 256.0
    # fundo squircle azul-escuro
    $bg = RoundRect (10*$k) (10*$k) (236*$k) (236*$k) (58*$k)
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(0, 0)), ([System.Drawing.PointF]::new(0, $n)), ([System.Drawing.Color]::FromArgb(255, 30, 60, 140)), ([System.Drawing.Color]::FromArgb(255, 8, 14, 40))
    $g.FillPath($br, $bg)
    # dock de vidro
    $dock = RoundRect (34*$k) (150*$k) (188*$k) (62*$k) (20*$k)
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 255, 255, 255))), $dock)
    $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(200, 255, 255, 255)), (3*$k)), $dock)
    # três ícones (ciano neon, verde neon, branco) — o do meio ampliado
    $cols = @([System.Drawing.Color]::FromArgb(255, 0, 229, 255), [System.Drawing.Color]::FromArgb(255, 57, 255, 120), [System.Drawing.Color]::FromArgb(255, 240, 240, 245))
    $specs = @(@(48, 160, 42), @(100, 112, 66), @(176, 160, 42))
    for ($i = 0; $i -lt 3; $i++) {
        $s = $specs[$i]
        $p = RoundRect ($s[0]*$k) ($s[1]*$k) ($s[2]*$k) ($s[2]*$k) ($s[2]*0.26*$k)
        $g.FillPath((New-Object System.Drawing.SolidBrush $cols[$i]), $p)
    }
    $g.Dispose(); return $bmp
}

$sizes = 256, 64, 48, 32, 16
$pngs = foreach ($s in $sizes) {
    $ms = New-Object System.IO.MemoryStream; (Draw-Icon $s).Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); , $ms.ToArray()
}
(Draw-Icon 256).Save((Join-Path $dir "icone.png"), [System.Drawing.Imaging.ImageFormat]::Png)

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $b = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
[System.IO.File]::WriteAllBytes((Join-Path $dir "icone.ico"), $out.ToArray())
"icone.ico gerado"
