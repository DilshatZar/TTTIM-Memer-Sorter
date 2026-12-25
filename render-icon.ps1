$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$drawing = [Windows.Markup.XamlReader]::Parse((Get-Content (Join-Path $PSScriptRoot 'MemberSorter.xaml') -Raw))
function Export-SorterDrawing([string]$Path, [int]$Width, [int]$Height, [scriptblock]$Draw) {
    $visual = New-Object Windows.Media.DrawingVisual
    [Windows.Media.RenderOptions]::SetBitmapScalingMode($visual, [Windows.Media.BitmapScalingMode]::HighQuality)
    $context = $visual.RenderOpen()
    try { & $Draw $context } finally { $context.Close() }
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($Width,$Height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create((Join-Path $PSScriptRoot $Path))
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
Export-SorterDrawing 'MemberSorter.png' 128 128 {
    param($dc)
    $dc.PushTransform([Windows.Media.ScaleTransform]::new(4,4))
    $dc.DrawDrawing($drawing)
    $dc.Pop()
}
$icon = [Windows.Media.Imaging.BitmapImage]::new([Uri](Join-Path $PSScriptRoot 'MemberSorter.png'))
New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'bin') | Out-Null
Export-SorterDrawing 'bin\icon-themes.png' 480 168 {
    param($dc)
    for ($i=0; $i -lt 2; $i++) {
        $left = 240 * $i
        $color = [Windows.Media.ColorConverter]::ConvertFromString(@('#FFFFFF','#1E1E1E')[$i])
        $dc.DrawRectangle([Windows.Media.SolidColorBrush]::new($color),$null,[Windows.Rect]::new($left,0,240,168))
        $dc.DrawImage($icon,[Windows.Rect]::new(($left+72),12,96,96))
        $x = $left + 36
        foreach ($size in 16,24,32,48) {
            $dc.DrawImage($icon,[Windows.Rect]::new($x,(136-$size/2),$size,$size))
            $x += $size + 16
        }
    }
}
