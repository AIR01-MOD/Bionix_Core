# Reproducible, code-drawn PNG icons for RimWorld's Graphic_Single renderer.
Add-Type -AssemblyName System.Drawing

$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$iconDir = Join-Path $projectRoot 'prod\Textures\Bionix'
New-Item -ItemType Directory -Path $iconDir -Force | Out-Null

function New-IconCanvas {
    $bitmap = New-Object System.Drawing.Bitmap 128, 128
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::Transparent)
    return @($bitmap, $graphics)
}

function New-Pen([string]$color, [int]$width) {
    $pen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml($color)), $width
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    return $pen
}

function Save-Icon($canvas, [string]$name) {
    $path = Join-Path $iconDir ($name + '.png')
    $canvas[0].Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $canvas[1].Dispose(); $canvas[0].Dispose()
}

function Draw-Core {
    $c = New-IconCanvas
    $g = $c[1]
    $points = [System.Drawing.Point[]]@(
        (New-Object System.Drawing.Point 64,9),(New-Object System.Drawing.Point 111,36),
        (New-Object System.Drawing.Point 111,91),(New-Object System.Drawing.Point 64,118),
        (New-Object System.Drawing.Point 17,91),(New-Object System.Drawing.Point 17,36))
    $fill = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#203343'))
    $rim = New-Pen '#8198AC' 8
    $glow = New-Pen '#51E0EB' 6
    $g.FillPolygon($fill, $points); $g.DrawPolygon($rim, $points)
    $g.DrawEllipse($glow, 37, 37, 54, 54)
    $g.DrawLine($glow, 64, 21, 64, 38); $g.DrawLine($glow, 64, 91, 64, 107)
    $g.DrawLine($glow, 20, 64, 37, 64); $g.DrawLine($glow, 91, 64, 108, 64)
    $center = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#B9FBFF'))
    $g.FillEllipse($center, 54, 54, 20, 20)
    $fill.Dispose(); $rim.Dispose(); $glow.Dispose(); $center.Dispose()
    Save-Icon $c 'Core'
}

function Draw-StatBadge {
    $c = New-IconCanvas
    $g = $c[1]
    $rim = New-Pen '#89AFC0' 9
    $glow = New-Pen '#55DDE8' 10
    $g.DrawEllipse($rim, 16, 16, 96, 96)
    $g.DrawArc($glow, 28, 28, 72, 72, 20, 300)
    $g.DrawLine($glow, 45, 64, 83, 64)
    $rim.Dispose(); $glow.Dispose()
    Save-Icon $c 'StatBadge'
}

function Draw-UnfinishedModule {
    $c = New-IconCanvas
    $g = $c[1]
    $rim = New-Pen '#8198AC' 9
    $inner = New-Pen '#55DDE8' 5
    $g.DrawEllipse($rim, 18, 18, 92, 92)
    $g.DrawEllipse($inner, 33, 33, 62, 62)
    $rim.Dispose(); $inner.Dispose()
    Save-Icon $c 'UnfinishedModule'
}

Draw-Core
Draw-StatBadge
Draw-UnfinishedModule
Write-Output "Generated Core, StatBadge, and UnfinishedModule icons in $iconDir"
