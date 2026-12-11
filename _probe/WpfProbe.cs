using System;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class WpfProbe
{
    [STAThread]
    static void Main()
    {
        var xaml = @"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
            xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
            Title='Probe' Width='560' Height='380' WindowStartupLocation='CenterScreen'
            Background='#12141A' FontFamily='Microsoft YaHei UI'>
            <Window.Resources>
              <Style TargetType='Button'>
                <Setter Property='Background' Value='#6C5CE7'/>
                <Setter Property='Foreground' Value='White'/>
                <Setter Property='Padding' Value='14,8'/>
                <Setter Property='BorderThickness' Value='0'/>
              </Style>
            </Window.Resources>
            <StackPanel Margin='32'>
              <TextBlock Text='启点 · 启动管理器' Foreground='White' FontSize='28' FontWeight='SemiBold'/>
              <TextBlock Text='XAML runtime load OK' Foreground='#9AA4B2' Margin='0,8,0,20'/>
              <Button Content='按钮 Button' HorizontalAlignment='Left'/>
              <Border Margin='0,20,0,0' CornerRadius='12' Background='#1C2030' Padding='16'>
                 <TextBlock Text='Card sample / 卡片示例' Foreground='#E6EAF2'/>
              </Border>
            </StackPanel>
          </Window>";
        try
        {
            var w = (Window)XamlReader.Parse(xaml);
            w.Show();
            w.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(w);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create("probe.png")) enc.Save(fs);
            Console.WriteLine("OK size=" + w.ActualWidth + "x" + w.ActualHeight);
            w.Close();
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL: " + ex);
        }
    }
}
