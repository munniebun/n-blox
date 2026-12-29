Add-Type -AssemblyName System.Drawing
$images = foreach ($size in 256, 64, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $size, $size
    $g = [Drawing.Graphics]::FromImage($b)
    $cell = [Math]::Floor($size / 3)
    $left = [Math]::Floor(($size - 3 * $cell) / 2)
    $top = [Math]::Floor(($size - 2 * $cell) / 2)
    $edge = [Math]::Max(1, [Math]::Round($cell / 10))
    foreach ($c in @(0, 0), @(1, 0), @(2, 0), @(1, 1)) {
        $x = $left + $c[0] * $cell; $y = $top + $c[1] * $cell
        $fill = { param($hex, $l, $t, $r, $btm)
            $br = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($hex))
            $g.FillRectangle($br, $x + $l, $y + $t, $cell - $l - $r, $cell - $t - $btm); $br.Dispose() }
        & $fill '#333300' 0 0 0 0
        & $fill '#ffcc00' $edge $edge $edge $edge
        & $fill '#ffff99' (2 * $edge) $edge $edge (2 * $edge)
        & $fill '#ffff00' (2 * $edge) (2 * $edge) (2 * $edge) (2 * $edge)
    }
    $ms = New-Object IO.MemoryStream
    $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $b.Dispose()
    [pscustomobject]@{ Size = $size; Data = $ms.ToArray() }
}
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($i in $images) {
    $w.Write([byte]($i.Size % 256)); $w.Write([byte]($i.Size % 256)); $w.Write([uint16]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i.Data.Length); $w.Write([uint32]$offset)
    $offset += $i.Data.Length
}
foreach ($i in $images) { $w.Write([byte[]]$i.Data) }
[IO.File]::WriteAllBytes("$PSScriptRoot\..\assets\icon.ico", $out.ToArray())
