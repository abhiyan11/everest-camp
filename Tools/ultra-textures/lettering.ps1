# Draws the lettering of the game with Windows' own text engine, which joins Tibetan and Nepali letters properly:
# prayer flags, carved mani stones, the airport board and the plane's markings. White on black; lettering.py turns them into textures.
param([string]$Out)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -AssemblyName PresentationCore, WindowsBase
New-Item -ItemType Directory -Force $Out | Out-Null
$json = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'lettering.json'), [Text.Encoding]::UTF8) | ConvertFrom-Json
foreach ($s in $json) {
  $v = New-Object Windows.Media.DrawingVisual
  $dc = $v.RenderOpen()
  $dc.DrawRectangle([Windows.Media.Brushes]::Black, $null, (New-Object Windows.Rect 0, 0, $s.w, $s.h))
  $pen = New-Object Windows.Media.Pen ([Windows.Media.Brushes]::White), 1
  foreach ($r in $s.frames) { if ($r) { $p = New-Object Windows.Media.Pen ([Windows.Media.Brushes]::White), $r[4]; $dc.DrawRectangle($null, $p, (New-Object Windows.Rect $r[0], $r[1], $r[2], $r[3])) } }
  foreach ($c in $s.rings) { if ($c) { $p = New-Object Windows.Media.Pen ([Windows.Media.Brushes]::White), $c[3]; $dc.DrawEllipse($null, $p, (New-Object Windows.Point $c[0], $c[1]), $c[2], $c[2]) } }
  foreach ($t in $s.text) {
    $face = New-Object Windows.Media.Typeface ((New-Object Windows.Media.FontFamily $t.font), [Windows.FontStyles]::Normal, $(if ($t.bold) { [Windows.FontWeights]::Bold } else { [Windows.FontWeights]::Normal }), [Windows.FontStretches]::Normal)
    $f = New-Object Windows.Media.FormattedText $t.s, ([Globalization.CultureInfo]::GetCultureInfo('en-US')), ([Windows.FlowDirection]::LeftToRight), $face, $t.size, ([Windows.Media.Brushes]::White), 1.0
    $sx = if ($t.fit) { $t.fit / $f.Width } else { 1.0 }
    $x = if ($t.left) { $t.x } else { $t.x - $f.Width * $sx / 2 }
    $dc.PushTransform((New-Object Windows.Media.MatrixTransform $sx, 0, 0, 1, $x, ($t.y - $f.Height / 2)))
    $dc.DrawText($f, (New-Object Windows.Point 0, 0))
    $dc.Pop()
  }
  $dc.Close()
  $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $s.w, $s.h, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
  $b.Render($v)
  $e = New-Object Windows.Media.Imaging.PngBitmapEncoder
  $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
  $o = [IO.File]::Create((Join-Path $Out ($s.name + '.png'))); $e.Save($o); $o.Close()
  Write-Output "$($s.name) $($s.w)x$($s.h)"
}
