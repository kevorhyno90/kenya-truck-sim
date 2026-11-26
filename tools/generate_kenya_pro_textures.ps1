Add-Type -AssemblyName System.Drawing

$texDir = "C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim\KenyaStreetSim\Assets\KenyaStreetSim\Textures"
New-Item -ItemType Directory -Force -Path $texDir | Out-Null

# ==============================================================================
# 1. ETS2-GRADE BACKLIT SCANIA / MAN INSTRUMENT CLUSTER + GPS DISPLAY (2048x1024)
# ==============================================================================
$W = 2048; $H = 1024
$bmp = New-Object System.Drawing.Bitmap($W, $H)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

$bgGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point(0, $H)),
    [System.Drawing.Color]::FromArgb(255, 16, 20, 28),
    [System.Drawing.Color]::FromArgb(255, 9, 12, 18)
)
$g.FillRectangle($bgGrad, 0, 0, $W, $H)

# Cluster dark brushed bezel
$brDark = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 8, 12, 18))
$penRim = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 118, 134, 152), 7)
$g.FillRectangle($brDark, 24, 42, 1320, 940)
$g.DrawRectangle($penRim, 24, 42, 1320, 940)

function Draw-Gauge($g, $cx, $cy, $rad, $title, $unit, $vals, $redFrac, $greenStart, $greenEnd) {
    $brBezel = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 36, 44, 56))
    $brFace  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 6, 9, 14))
    $penChr  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 168, 182, 198), 6)
    $penCyan = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 28, 162, 232), 5)

    $g.FillEllipse($brBezel, $cx - $rad - 14, $cy - $rad - 14, ($rad + 14) * 2, ($rad + 14) * 2)
    $g.DrawEllipse($penChr,  $cx - $rad - 14, $cy - $rad - 14, ($rad + 14) * 2, ($rad + 14) * 2)
    $g.FillEllipse($brFace,  $cx - $rad, $cy - $rad, $rad * 2, $rad * 2)
    $g.DrawArc($penCyan, $cx - $rad + 10, $cy - $rad + 10, ($rad - 10) * 2, ($rad - 10) * 2, 135, 270)

    if ([double]$greenStart -ge 0.0) {
        $penGrn = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 24, 212, 96), 18)
        $gStart = [float](135.0 + [double]$greenStart * 270.0)
        $gSweep = [float](([double]$greenEnd - [double]$greenStart) * 270.0)
        $g.DrawArc($penGrn, [float]($cx - $rad + 26), [float]($cy - $rad + 26), [float](($rad - 26) * 2), [float](($rad - 26) * 2), $gStart, $gSweep)
    }
    $penRed = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 235, 36, 36), 18)
    $g.DrawArc($penRed, [float]($cx - $rad + 26), [float]($cy - $rad + 26), [float](($rad - 26) * 2), [float](($rad - 26) * 2), [float](135.0 + [double]$redFrac * 270.0), [float]((1.0 - [double]$redFrac) * 270.0))

    $fNum = New-Object System.Drawing.Font("Segoe UI", 28, [System.Drawing.FontStyle]::Bold)
    $fSub = New-Object System.Drawing.Font("Segoe UI", 20, [System.Drawing.FontStyle]::Bold)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center

    $totalMinor = ($vals.Length - 1) * 4
    for ($m = 0; $m -le $totalMinor; $m++) {
        $frac = $m / [double]$totalMinor
        $ang = (135.0 + $frac * 270.0) * [Math]::PI / 180.0
        $isMaj = ($m % 4 -eq 0)
        $rOut = $rad - 16
        $rIn  = $rad - ($(if ($isMaj) { 48 } else { 30 }))
        $col  = if ($frac -ge $redFrac) { [System.Drawing.Color]::FromArgb(255, 248, 56, 56) } elseif ($isMaj) { [System.Drawing.Color]::FromArgb(255, 244, 250, 255) } else { [System.Drawing.Color]::FromArgb(255, 130, 152, 178) }
        $penT = New-Object System.Drawing.Pen($col, $(if ($isMaj) { 5 } else { 2 }))
        $g.DrawLine($penT, [float]($cx + [Math]::Cos($ang) * $rIn), [float]($cy + [Math]::Sin($ang) * $rIn), [float]($cx + [Math]::Cos($ang) * $rOut), [float]($cy + [Math]::Sin($ang) * $rOut))
        if ($isMaj) {
            $lbl = "$($vals[$m / 4])"
            $rt = $rad - 82
            $brTxt = New-Object System.Drawing.SolidBrush($col)
            $g.DrawString($lbl, $fNum, $brTxt, [float]($cx + [Math]::Cos($ang) * $rt), [float]($cy + [Math]::Sin($ang) * $rt), $sf)
        }
    }
    $brMuted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 176, 202, 224))
    $brAmber = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 188, 36))
    $g.DrawString($title, $fSub, $brMuted, [float]$cx, [float]($cy + 92), $sf)
    $g.DrawString($unit,  $fSub, $brAmber, [float]$cx, [float]($cy + 126), $sf)
    $g.FillEllipse($brBezel, $cx - 24, $cy - 24, 48, 48)
    $g.DrawEllipse($penChr,  $cx - 24, $cy - 24, 48, 48)
}

Draw-Gauge $g 310 512 232 "SPEED" "KM/H" @(0,20,40,60,80,100,120,140) 0.72 -1 -1
Draw-Gauge $g 1062 512 232 "SCANIA DC13" "RPM x100" @(0,5,10,15,20,25,30) 0.75 0.33 0.56

# Center Multi-Function Opticruise LCD
$brLcd = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 10, 24, 42))
$penLcd = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 44, 176, 242), 5)
$g.FillRectangle($brLcd, 566, 206, 242, 608)
$g.DrawRectangle($penLcd, 566, 206, 242, 608)

$fHdr = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
$fSm  = New-Object System.Drawing.Font("Segoe UI", 15, [System.Drawing.FontStyle]::Bold)
$fBig = New-Object System.Drawing.Font("Segoe UI", 34, [System.Drawing.FontStyle]::Bold)
$brCyan  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 56, 218, 255))
$brWhite = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$brGrn   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 42, 226, 122))
$brAmb   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 188, 36))

$g.DrawString("SCANIA OPTICRUISE", $fSm, $brCyan, 586, 224)
$g.DrawString("AIR PRESSURE", $fSm, $brWhite, 588, 274)
$g.FillRectangle($brGrn, 588, 306, 188, 24)
$g.DrawString("8.6 BAR  |  OK", $fSm, $brGrn, 588, 338)
$g.DrawString("DIESEL 600L", $fSm, $brWhite, 588, 392)
$g.FillRectangle($brAmb, 588, 424, 174, 24)
$g.DrawString("TURBO BOOST", $fSm, $brWhite, 588, 478)
$g.DrawString("2.2 BAR", $fBig, $brCyan, 588, 512)
$g.DrawString("COOLANT: 86 C", $fSm, $brGrn, 588, 586)
$g.DrawString("VOLTS: 28.4V", $fSm, $brGrn, 588, 622)
$g.DrawString("AIR-RIDE: ACTIVE", $fSm, $brAmb, 588, 668)
$g.DrawString("8-SPEED + REV", $fSm, $brCyan, 588, 706)
$g.DrawString("KENYA EXPRESS", $fSm, $brWhite, 588, 756)

# Right In-Dash Kenya GPS Navigation & Media Screen
$g.FillRectangle($brLcd, 1380, 86, 636, 850)
$g.DrawRectangle($penLcd, 1380, 86, 636, 850)
$brNavBg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 16, 38, 32))
$g.FillRectangle($brNavBg, 1404, 186, 588, 490)
$g.DrawString("KENYA HIGHWAY NAV  |  46 TOWNS", $fHdr, $brAmb, 1424, 124)

$penA109 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 24, 228, 255), 11)
$penA104 = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 248, 174, 34), 8)
$penB3   = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 236, 78, 72), 8)
$g.DrawLine($penA109, 1640, 410, 1945, 625)
$g.DrawLine($penA104, 1640, 410, 1440, 235)
$g.DrawLine($penB3,   1640, 410, 1435, 580)
foreach ($pt in @(@(1640,410,"NAIROBI"), @(1935,620,"MOMBASA"), @(1485,275,"ELDORET"), @(1465,545,"NAROK"))) {
    $g.FillEllipse($brWhite, $pt[0]-9, $pt[1]-9, 18, 18)
    $g.DrawString($pt[2], $fSm, $brWhite, $pt[0]-38, $pt[1]-34)
}
$g.DrawString("AC: 21 C  |  AUDIO: SCANIA PRO  |  DOORS OK", $fSm, $brGrn, 1428, 718)
$g.DrawString("SCANIA MF 1200  /  MAN LION'S COACH", $fHdr, $brCyan, 1428, 774)
$g.DrawString("LIVE TELEMETRY  |  SAVANNA ROYAL SACCO", $fSm, $brWhite, 1428, 834)

$dashPath = Join-Path $texDir "ETS2_Scania_Dashboard_Atlas.png"
$bmp.Save($dashPath, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Write-Host "[Texture] Saved $dashPath"

# ==============================================================================
# 2. SLEEK MODERN METALLIC KENYAN EXECUTIVE COACH LIVERY (2048x1024)
# ==============================================================================
$bmp2 = New-Object System.Drawing.Bitmap(2048, 1024)
$g2 = [System.Drawing.Graphics]::FromImage($bmp2)
$g2.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g2.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

$pearlGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point(0, 1024)),
    [System.Drawing.Color]::FromArgb(255, 246, 248, 252),
    [System.Drawing.Color]::FromArgb(255, 214, 222, 232)
)
$g2.FillRectangle($pearlGrad, 0, 0, 2048, 1024)

$brNavy = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 16, 36, 74))
$brRed  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 188, 22, 34))
$brGold = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 242, 186, 34))

$polyNavy = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point(0, 560)),
    (New-Object System.Drawing.Point(2048, 460)),
    (New-Object System.Drawing.Point(2048, 1024)),
    (New-Object System.Drawing.Point(0, 1024))
)
$polyRed = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point(0, 620)),
    (New-Object System.Drawing.Point(2048, 515)),
    (New-Object System.Drawing.Point(2048, 760)),
    (New-Object System.Drawing.Point(0, 865))
)
$polyGold1 = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point(0, 534)),
    (New-Object System.Drawing.Point(2048, 434)),
    (New-Object System.Drawing.Point(2048, 466)),
    (New-Object System.Drawing.Point(0, 566))
)
$polyGold2 = [System.Drawing.Point[]]@(
    (New-Object System.Drawing.Point(0, 862)),
    (New-Object System.Drawing.Point(2048, 758)),
    (New-Object System.Drawing.Point(2048, 782)),
    (New-Object System.Drawing.Point(0, 886))
)
$g2.FillPolygon($brNavy,  $polyNavy)
$g2.FillPolygon($brRed,   $polyRed)
$g2.FillPolygon($brGold,  $polyGold1)
$g2.FillPolygon($brGold,  $polyGold2)

$fLivBig = New-Object System.Drawing.Font("Segoe UI", 86, [System.Drawing.FontStyle]::Bold)
$fLivSub = New-Object System.Drawing.Font("Segoe UI", 34, [System.Drawing.FontStyle]::Bold)
$brW = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$brG = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 224, 128))
$g2.DrawString("SAVANNA ROYAL EXPRESS", $fLivBig, $brW, 180, 622)
$g2.DrawString("NAIROBI  |  NAROK  |  KISUMU  |  ELDORET  |  MOMBASA  |  VIP COACH", $fLivSub, $brG, 188, 748)

$livPath = Join-Path $texDir "Kenya_Modern_Coach_Livery.png"
$bmp2.Save($livPath, [System.Drawing.Imaging.ImageFormat]::Png)
$g2.Dispose(); $bmp2.Dispose()
Write-Host "[Texture] Saved $livPath"
