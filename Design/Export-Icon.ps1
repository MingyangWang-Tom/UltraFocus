# Run with Windows PowerShell. The checked-in ICO makes normal builds independent of this exporter.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$design=[Windows.Markup.XamlReader]::Parse((Get-Content -LiteralPath "$PSScriptRoot\UltraFocus.xaml" -Raw))
$root=Split-Path -Parent $PSScriptRoot
$sizes=16,20,24,28,32,40,48,64,96,128,256
$frames=@{}
[void][IO.Directory]::CreateDirectory("$root\artifacts")
foreach ($size in $sizes) {
    $visual=[Windows.Media.DrawingVisual]::new()
    $context=$visual.RenderOpen()
    $context.PushTransform([Windows.Media.ScaleTransform]::new($size/256.0,$size/256.0))
    $context.DrawDrawing($design)
    $context.Pop()
    $context.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $buffer=[IO.MemoryStream]::new()
    $png.Save($buffer)
    $frames[$size]=$buffer.ToArray()
    $buffer.Dispose()
    [IO.File]::WriteAllBytes("$root\artifacts\UltraFocus-$size.png",$frames[$size])
    if ($size -in 16,32,48,128) {
        [IO.File]::WriteAllBytes("$root\Extension\icon-$size.png",$frames[$size])
    }
}

# ICONDIR followed by one ICONDIRENTRY per PNG. Width and height 0 denote 256 pixels.
$file=[IO.BinaryWriter]::new([IO.File]::Create("$root\Desktop\UltraFocus.ico"))
try {
    $file.Write([uint16]0)
    $file.Write([uint16]1)
    $file.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach ($size in $sizes) {
        $file.Write([byte]($size % 256))
        $file.Write([byte]($size % 256))
        $file.Write([uint16]0)
        $file.Write([uint16]1)
        $file.Write([uint16]32)
        $file.Write([uint32]$frames[$size].Length)
        $file.Write([uint32]$offset)
        $offset+=$frames[$size].Length
    }
    foreach ($size in $sizes) { $file.Write([byte[]]$frames[$size]) }
}
finally { $file.Dispose() }
