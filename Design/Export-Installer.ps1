# Draw the welcome and completion panel at three times the wizard's base size.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$logo=[Windows.Markup.XamlReader]::Parse((Get-Content "$PSScriptRoot\UltraFocus.xaml" -Raw))
$panel=[Windows.Markup.XamlReader]::Parse(@'
<Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="492" Height="942" ClipToBounds="True">
  <Canvas.Background>
    <LinearGradientBrush StartPoint="0.35,0" EndPoint="0.55,1">
      <GradientStop Color="#151539" Offset="0"/>
      <GradientStop Color="#5149B8" Offset="0.53"/>
      <GradientStop Color="#AD9AFB" Offset="0.76"/>
      <GradientStop Color="#7567EE" Offset="1"/>
    </LinearGradientBrush>
  </Canvas.Background>
  <Ellipse Canvas.Left="-64" Canvas.Top="26" Width="620" Height="620" Stroke="#28D4CAFF" StrokeThickness="2"/>
  <Ellipse Canvas.Left="21" Canvas.Top="111" Width="450" Height="450" Stroke="#42D4CAFF" StrokeThickness="2"/>
  <Ellipse Canvas.Left="106" Canvas.Top="196" Width="280" Height="280" Fill="#24CDC6FF" Stroke="#50E9E6FF" StrokeThickness="2"/>
  <Ellipse Canvas.Left="54" Canvas.Top="194" Width="21" Height="21" Fill="#7EF6DB"/>
  <Ellipse Canvas.Left="420" Canvas.Top="578" Width="12" Height="12" Fill="#D6D3FF"/>
  <Image Width="172" Height="172" Canvas.Left="160" Canvas.Top="250"/>
  <TextBlock Canvas.Top="564" Width="492" TextAlignment="Center" Text="UltraFocus" FontFamily="Segoe UI" FontSize="48" FontWeight="SemiBold" Foreground="White"/>
  <Path Fill="#7568DB" Data="M0 668 Q118 594 260 694 T492 668 V942 H0 Z"/>
  <Path Fill="#5246B1" Data="M0 745 C210 811 254 654 492 728 V942 H0 Z"/>
  <Path Fill="#35308A" Data="M0 737 C150 692 288 903 492 795 V942 H0 Z"/>
  <Path Fill="#211F5C" Data="M0 868 C192 921 305 760 492 795 V942 H0 Z"/>
</Canvas>
'@)
($panel.Children | Where-Object { $_ -is [Windows.Controls.Image] }).Source=[Windows.Media.DrawingImage]::new($logo)
$panel.Measure([Windows.Size]::new(492,942))
$panel.Arrange([Windows.Rect]::new(0,0,492,942))
$panel.UpdateLayout()
$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(492,942,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$bitmap.Render($panel)
$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
$file=[IO.File]::Create("$PSScriptRoot\..\Installer\Welcome.png")
try { $encoder.Save($file) } finally { $file.Dispose() }
