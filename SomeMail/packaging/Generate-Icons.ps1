# Genera el icono de SomeMail (.ico + PNG) y las imágenes del paquete MSIX a partir de un único diseño vectorial.
# Uso: powershell -File packaging\Generate-Icons.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

$root = Split-Path $PSScriptRoot -Parent
$assetsDir = Join-Path $root 'Assets'
$imagesDir = Join-Path $PSScriptRoot 'Images'
New-Item -ItemType Directory -Force $assetsDir, $imagesDir | Out-Null

function New-Color([string]$hex) { [System.Windows.Media.ColorConverter]::ConvertFromString($hex) }

# Diseño en un lienzo de 1024: squircle oscuro, sobre alto con marco gris rojizo, una "M" roja
# que forma los laterales y la solapa, y un aviso de anillos azul/verde/amarillo.
# Si se toca la posición del aviso, actualizar también IconFactory.CreateAppIcon.
function New-Brush([string]$from, [string]$to, [bool]$vertical) {
    $brush = New-Object System.Windows.Media.LinearGradientBrush
    $brush.StartPoint = New-Object System.Windows.Point 0, 0
    $brush.EndPoint = if ($vertical) { New-Object System.Windows.Point 0, 1 } else { New-Object System.Windows.Point 1, 1 }
    $brush.GradientStops.Add((New-Object System.Windows.Media.GradientStop (New-Color $from), 0))
    $brush.GradientStops.Add((New-Object System.Windows.Media.GradientStop (New-Color $to), 1))
    $brush
}

function New-RoundPen($brush, [double]$thickness) {
    $pen = New-Object System.Windows.Media.Pen $brush, $thickness
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $pen
}

function Add-Circle($group, [string]$color, [double]$radius) {
    $circle = New-Object System.Windows.Media.EllipseGeometry (New-Object System.Windows.Point 790, 290), $radius, $radius
    $brush = New-Object System.Windows.Media.SolidColorBrush (New-Color $color)
    $group.Children.Add((New-Object System.Windows.Media.GeometryDrawing $brush, $null, $circle))
}

function New-IconDrawing {
    $group = New-Object System.Windows.Media.DrawingGroup

    $background = New-Object System.Windows.Media.RectangleGeometry (New-Object System.Windows.Rect 0, 0, 1024, 1024), 232, 232
    $group.Children.Add((New-Object System.Windows.Media.GeometryDrawing (New-Brush '#252C3E' '#171B26' $true), $null, $background))

    $frame = New-Object System.Windows.Media.RectangleGeometry (New-Object System.Windows.Rect 214, 282, 580, 478), 84, 84
    $framePen = New-RoundPen (New-Object System.Windows.Media.SolidColorBrush (New-Color '#9C7A77')) 46
    $group.Children.Add((New-Object System.Windows.Media.GeometryDrawing $null, $framePen, $frame))

    $m = [System.Windows.Media.Geometry]::Parse('M 214,676 L 214,362 L 504,612 L 794,362 L 794,676')
    $group.Children.Add((New-Object System.Windows.Media.GeometryDrawing $null, (New-RoundPen (New-Brush '#F4433A' '#FF7A45' $false) 70), $m))

    # El círculo oscuro separa el aviso del marco del sobre
    Add-Circle $group '#1F2534' 136
    Add-Circle $group '#3B82F6' 96
    Add-Circle $group '#22C55E' 65
    Add-Circle $group '#FACC15' 35

    $group.Freeze()
    return $group
}

$drawing = New-IconDrawing

# Renderiza el icono a $size px; $iconSize permite dejar margen transparente (logos de mosaico)
function Save-Png([string]$path, [int]$size, [double]$iconScale = 1.0) {
    $visual = New-Object System.Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $iconSize = $size * $iconScale
    $offset = ($size - $iconSize) / 2
    $dc.PushTransform((New-Object System.Windows.Media.TranslateTransform $offset, $offset))
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform ($iconSize / 1024), ($iconSize / 1024)))
    $dc.DrawDrawing($drawing)
    $dc.Pop(); $dc.Pop(); $dc.Close()

    $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [System.IO.File]::Create($path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}

# .ico con entradas PNG (formato admitido desde Windows Vista para todos los tamaños)
function Save-Ico([string]$path, [int[]]$sizes) {
    $images = foreach ($size in $sizes) {
        $temp = [System.IO.Path]::GetTempFileName()
        Save-Png $temp $size
        [pscustomobject]@{ Size = $size; Bytes = [System.IO.File]::ReadAllBytes($temp) }
        Remove-Item $temp
    }

    $stream = [System.IO.File]::Create($path)
    $writer = New-Object System.IO.BinaryWriter $stream
    try {
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$images.Count)
        $offset = 6 + 16 * $images.Count
        foreach ($image in $images) {
            $dimension = if ($image.Size -ge 256) { 0 } else { $image.Size }
            $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
            $writer.Write([byte]0); $writer.Write([byte]0)
            $writer.Write([uint16]1); $writer.Write([uint16]32)
            $writer.Write([uint32]$image.Bytes.Length); $writer.Write([uint32]$offset)
            $offset += $image.Bytes.Length
        }
        foreach ($image in $images) { $writer.Write($image.Bytes) }
    } finally { $writer.Dispose() }
}

# Icono de la app (exe, ventana y bandeja)
Save-Ico (Join-Path $assetsDir 'AppIcon.ico') @(16, 20, 24, 32, 40, 48, 64, 256)
Save-Png (Join-Path $assetsDir 'AppIcon.png') 256

# Imágenes del paquete MSIX. Los sufijos (scale-*, targetsize-*, altform-unplated) los resuelve resources.pri
foreach ($scale in @(100, 200)) {
    $factor = $scale / 100
    Save-Png (Join-Path $imagesDir "StoreLogo.scale-$scale.png") (50 * $factor)
    Save-Png (Join-Path $imagesDir "Square44x44Logo.scale-$scale.png") (44 * $factor)
    Save-Png (Join-Path $imagesDir "Square150x150Logo.scale-$scale.png") (150 * $factor) 0.6
}
# Barra de tareas y menú Inicio: "unplated" evita que Windows ponga el icono sobre una placa de color
foreach ($size in @(16, 24, 32, 48, 256)) {
    Save-Png (Join-Path $imagesDir "Square44x44Logo.targetsize-$size.png") $size
    Save-Png (Join-Path $imagesDir "Square44x44Logo.targetsize-${size}_altform-unplated.png") $size
}

Write-Host "Iconos generados en $assetsDir y $imagesDir"
