param([string]$Text, [string]$Font, [float]$Size = 100, [float]$X = 0, [float]$Y = 0)
# Prints SVG path data for $Text set in an installed font, top-left at ($X, $Y).
# Used to turn the wordmark into outlines for Images/X-Client.svg.
# Usage: powershell -File text-to-path.ps1 -Text "X-Client" -Font "Segoe UI Variable Display" [-Size 100] [-X 0] [-Y 0]
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'

$family = New-Object Drawing.FontFamily($Font)
$p = New-Object Drawing.Drawing2D.GraphicsPath
$p.AddString($Text, $family, [int][Drawing.FontStyle]::Regular, $Size, (New-Object Drawing.PointF($X, $Y)), [Drawing.StringFormat]::GenericTypographic)

$pts = $p.PathPoints
$types = $p.PathTypes
$inv = [Globalization.CultureInfo]::InvariantCulture
function F($v) { return ([Math]::Round($v, 3)).ToString($inv) }

$sb = New-Object Text.StringBuilder
$i = 0
while ($i -lt $pts.Length) {
    $t = $types[$i] -band 0x07
    if ($t -eq 0) {
        [void]$sb.Append("M$(F $pts[$i].X) $(F $pts[$i].Y)")
        $last = $i; $i++
    }
    elseif ($t -eq 1) {
        [void]$sb.Append("L$(F $pts[$i].X) $(F $pts[$i].Y)")
        $last = $i; $i++
    }
    else {
        [void]$sb.Append("C$(F $pts[$i].X) $(F $pts[$i].Y) $(F $pts[$i+1].X) $(F $pts[$i+1].Y) $(F $pts[$i+2].X) $(F $pts[$i+2].Y)")
        $last = $i + 2; $i += 3
    }
    if ($types[$last] -band 0x80) { [void]$sb.Append('Z') }
}
$sb.ToString()
