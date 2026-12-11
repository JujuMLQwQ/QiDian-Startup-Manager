
import io, re, sys
p = r"H:\Core\自启动管理器\src\UI\MainWindow.xaml"
raw = open(p, "rb").read()
bom = raw.startswith(b"\xef\xbb\xbf")
text = raw.decode("utf-8-sig")
if "FontMono" not in text:
    old = '    <FontFamily x:Key="FontUI">Microsoft YaHei UI, Microsoft YaHei, Segoe UI, 微软雅黑, SimSun</FontFamily>'
    assert old in text, "fontui anchor missing"
    text = text.replace(old, old + '\n    <FontFamily x:Key="FontMono">Cascadia Mono, Consolas, Microsoft YaHei UI, Courier New</FontFamily>')

styles = '''
    <!-- 输入框（Win11 圆角） -->
    <Style x:Key="FieldBox" TargetType="TextBox">
      <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
      <Setter Property="CaretBrush" Value="{DynamicResource AccentBrush}"/>
      <Setter Property="FontSize" Value="12.5"/>
      <Setter Property="Padding" Value="9,7"/>
      <Setter Property="MinHeight" Value="34"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="TextBox">
            <Border x:Name="bd" Background="{DynamicResource HoverBrush}" BorderBrush="{DynamicResource LineBrush}"
                    BorderThickness="1" CornerRadius="8" Padding="{TemplateBinding Padding}">
              <ScrollViewer x:Name="PART_ContentHost" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter TargetName="bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
              </Trigger>
              <Trigger Property="IsKeyboardFocusWithin" Value="True">
                <Setter TargetName="bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
              </Trigger>
              <Trigger Property="IsEnabled" Value="False">
                <Setter TargetName="bd" Property="Opacity" Value="0.5"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>

    <!-- 控制台过滤胶囊 -->
    <Style x:Key="ChipMono" TargetType="RadioButton">
      <Setter Property="Foreground" Value="{DynamicResource SubBrush}"/>
      <Setter Property="FontFamily" Value="{StaticResource FontMono}"/>
      <Setter Property="FontSize" Value="11.5"/>
      <Setter Property="Margin" Value="0,0,6,0"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="RadioButton">
            <Border x:Name="bd" CornerRadius="7" Padding="11,4" Background="Transparent"
                    BorderBrush="{DynamicResource LineBrush}" BorderThickness="1">
              <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter TargetName="bd" Property="Background" Value="{DynamicResource HoverBrush}"/>
              </Trigger>
              <Trigger Property="IsChecked" Value="True">
                <Setter TargetName="bd" Property="Background" Value="{DynamicResource AccentBrush}"/>
                <Setter TargetName="bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
                <Setter Property="Foreground" Value="White"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
'''
if "x:Key=\"FieldBox\"" not in text:
    anchor = "  </Window.Resources>"
    assert anchor in text, "resources end missing"
    text = text.replace(anchor, styles + anchor, 1)

start = text.index('<Grid x:Name="PageLog" Visibility="Collapsed">')
endm = re.search(r"\n        </Grid>\n\n      </Grid>", text[start:])
assert endm, "pagelog end not found"
end = start + endm.start() + len("\n        </Grid>")
block = '''<Grid x:Name="PageLog" Visibility="Collapsed">
          <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
          </Grid.RowDefinitions>

          <Grid Grid.Row="0" Margin="2,4,0,14">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="*"/>
              <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <StackPanel>
              <TextBlock Text="操作日志" FontSize="20" FontWeight="Bold" Foreground="{DynamicResource TextBrush}"/>
              <TextBlock x:Name="LogSub" Text="启用、禁用、删除、编辑都会记录在这里" FontSize="12" Foreground="{DynamicResource MutedBrush}" Margin="0,5,0,0"/>
            </StackPanel>
            <StackPanel Grid.Column="1" Orientation="Horizontal" VerticalAlignment="Top">
              <Button x:Name="BtnLogRefresh" Style="{StaticResource GhostBtn}" Content="刷新"/>
              <Button x:Name="BtnLogOpen" Style="{StaticResource GhostBtn}" Content="打开日志文件" Margin="8,0,0,0"/>
              <Button x:Name="BtnLogCopy" Style="{StaticResource GhostBtn}" Content="复制全部" Margin="8,0,0,0"/>
              <Button x:Name="BtnLogClear" Style="{StaticResource GhostBtn}" Content="清空" Margin="8,0,0,0"/>
            </StackPanel>
          </Grid>

          <Grid Grid.Row="1" Margin="2,0,0,12">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="Auto"/>
              <ColumnDefinition Width="*"/>
              <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
              <RadioButton x:Name="LogChipAll" Style="{StaticResource ChipMono}" GroupName="logchip" Content="全部" IsChecked="True"/>
              <RadioButton x:Name="LogChipCmd" Style="{StaticResource ChipMono}" GroupName="logchip" Content="命令"/>
              <RadioButton x:Name="LogChipOp" Style="{StaticResource ChipMono}" GroupName="logchip" Content="操作"/>
              <RadioButton x:Name="LogChipErr" Style="{StaticResource ChipMono}" GroupName="logchip" Content="错误"/>
            </StackPanel>
            <Border Grid.Column="1" Height="30" Width="300" HorizontalAlignment="Left" Margin="8,0,0,0"
                    Background="{DynamicResource CardBrush}" CornerRadius="8"
                    BorderBrush="{DynamicResource LineBrush}" BorderThickness="1">
              <Grid>
                <TextBox x:Name="LogSearch" Background="Transparent" BorderThickness="0" FontSize="11.5"
                         FontFamily="{StaticResource FontMono}"
                         Foreground="{DynamicResource TextBrush}" CaretBrush="{DynamicResource AccentBrush}"
                         VerticalContentAlignment="Center" Margin="10,0" Padding="0"/>
                <TextBlock x:Name="LogSearchHint" Text="搜索命令、路径或关键字…" IsHitTestVisible="False"
                           FontSize="11" Foreground="{DynamicResource MutedBrush}" VerticalAlignment="Center" Margin="12,0,0,0"/>
              </Grid>
            </Border>
            <StackPanel Grid.Column="2" Orientation="Horizontal" VerticalAlignment="Center">
              <TextBlock x:Name="LogCount" Text="" FontSize="11" Margin="10,0,10,0" FontFamily="{StaticResource FontMono}"
                         Foreground="{DynamicResource MutedBrush}" VerticalAlignment="Center"/>
              <Button x:Name="BtnLogFollow" Style="{StaticResource GhostBtn}" Content="跟随最新" FontSize="11.5" Padding="10,4"/>
            </StackPanel>
          </Grid>

          <Border Grid.Row="2" Background="{DynamicResource ConsoleBgBrush}" CornerRadius="10" Margin="0,0,0,12"
                  BorderBrush="{DynamicResource LineBrush}" BorderThickness="1">
            <Grid>
              <Grid.RowDefinitions>
                <RowDefinition Height="34"/>
                <RowDefinition Height="*"/>
              </Grid.RowDefinitions>
              <Border Grid.Row="0" Background="{DynamicResource ConsoleHeadBrush}" CornerRadius="9,9,0,0"
                      BorderBrush="{DynamicResource LineBrush}" BorderThickness="0,0,0,1">
                <Grid Margin="12,0">
                  <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                    <Ellipse Width="8" Height="8" Fill="{DynamicResource RiskBrush}" Opacity="0.8" VerticalAlignment="Center"/>
                    <Ellipse Width="8" Height="8" Fill="{DynamicResource WarnBrush}" Opacity="0.8" Margin="6,0,0,0" VerticalAlignment="Center"/>
                    <Ellipse Width="8" Height="8" Fill="{DynamicResource OkBrush}" Opacity="0.8" Margin="6,0,0,0" VerticalAlignment="Center"/>
                    <TextBlock Text="qidian.log" FontFamily="{StaticResource FontMono}" FontSize="11.5"
                               Foreground="{DynamicResource SubBrush}" Margin="12,0,0,0" VerticalAlignment="Center"/>
                  </StackPanel>
                  <TextBlock x:Name="LogPath" Text="" FontFamily="{StaticResource FontMono}" FontSize="10.5"
                             Foreground="{DynamicResource MutedBrush}" HorizontalAlignment="Right" VerticalAlignment="Center"
                             TextTrimming="CharacterEllipsis" MaxWidth="520"/>
                </Grid>
              </Border>
              <ScrollViewer x:Name="LogScroll" Grid.Row="1" VerticalScrollBarVisibility="Auto"
                            HorizontalScrollBarVisibility="Disabled" Padding="14,10,10,12">
                <StackPanel x:Name="LogList"/>
              </ScrollViewer>
            </Grid>
          </Border>
        </Grid>'''
text = text[:start] + block + text[end:]
out = text.encode("utf-8")
if bom: out = b"\xef\xbb\xbf" + out
open(p, "wb").write(out)
print("patched", len(out))
