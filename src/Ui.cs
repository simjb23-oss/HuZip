// HuZip 휴압축 2판 - 디자인(테마 · 스타일 · 공용 컨트롤)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

public static class Theme
{
    static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
    static void Put(string key, string hex) { Application.Current.Resources[key] = new SolidColorBrush(C(hex)); }

    public static void Apply(bool dark)
    {
        if (dark)
        {
            Put("Bg", "#13161B"); Put("Panel", "#1B1F26"); Put("Panel2", "#222731"); Put("Text", "#E8ECF1"); Put("Sub", "#8D97A6");
            Put("Accent", "#5B9DFF"); Put("AccentText", "#0B1220"); Put("Line", "#2B313C"); Put("Hover", "#262C36"); Put("Sel", "#25395A");
            Put("Warn", "#FFB84D"); Put("Folder", "#F2C14E");
        }
        else
        {
            Put("Bg", "#F3F5F8"); Put("Panel", "#FFFFFF"); Put("Panel2", "#F7F9FB"); Put("Text", "#1F2933"); Put("Sub", "#6B7785");
            Put("Accent", "#2F6BFF"); Put("AccentText", "#FFFFFF"); Put("Line", "#E2E7EE"); Put("Hover", "#EDF1F6"); Put("Sel", "#DCE8FF");
            Put("Warn", "#D9822B"); Put("Folder", "#F0B429");
        }
    }

    const string Styles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style x:Key='Tb' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Background' Value='Transparent'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Focusable' Value='False'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
   <Border x:Name='b' CornerRadius='10' Background='{TemplateBinding Background}' Padding='11,7' Margin='1,0'><ContentPresenter HorizontalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Sel}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.35'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Pri' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource AccentText}'/><Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FontWeight' Value='SemiBold'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
   <Border x:Name='b' CornerRadius='9' Background='{TemplateBinding Background}' Padding='20,9'><ContentPresenter HorizontalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.88'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Sec' TargetType='Button'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Background' Value='{DynamicResource Panel2}'/><Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
   <Border x:Name='b' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='16,8'><ContentPresenter HorizontalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style x:Key='Chip' TargetType='RadioButton'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,0,6,6'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>
   <Border x:Name='b' CornerRadius='8' Background='{DynamicResource Panel2}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='12,6'><ContentPresenter x:Name='cp' TextElement.Foreground='{TemplateBinding Foreground}'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/><Setter TargetName='cp' Property='TextElement.Foreground' Value='{DynamicResource AccentText}'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='CheckBox'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,4,0,4'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
   <StackPanel Orientation='Horizontal' Background='Transparent'>
    <Border x:Name='bx' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource Panel2}' BorderBrush='{DynamicResource Line}' BorderThickness='1.5'>
     <TextBlock x:Name='ck' Text='&#xE73E;' FontFamily='Segoe MDL2 Assets' FontSize='11' Foreground='{DynamicResource AccentText}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/></Border>
    <ContentPresenter Margin='9,0,0,0' VerticalAlignment='Center'/></StackPanel>
   <ControlTemplate.Triggers>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='bx' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='bx' Property='BorderBrush' Value='{DynamicResource Accent}'/><Setter TargetName='ck' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='TextBox'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='CaretBrush' Value='{DynamicResource Text}'/><Setter Property='SelectionBrush' Value='{DynamicResource Accent}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
   <Border x:Name='b' CornerRadius='8' Background='{DynamicResource Panel2}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='9,6'><ScrollViewer x:Name='PART_ContentHost'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='PasswordBox'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='CaretBrush' Value='{DynamicResource Text}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='PasswordBox'>
   <Border x:Name='b' CornerRadius='8' Background='{DynamicResource Panel2}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='9,6'><ScrollViewer x:Name='PART_ContentHost'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ListViewItem'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Padding' Value='4,0'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListViewItem'>
   <Border x:Name='b' Background='Transparent' CornerRadius='6' Margin='4,1' Padding='2,6'><GridViewRowPresenter Columns='{TemplateBinding GridView.ColumnCollection}' Content='{TemplateBinding Content}'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Sel}'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='GridViewColumnHeader'>
  <Setter Property='Foreground' Value='{DynamicResource Sub}'/><Setter Property='FontSize' Value='12'/><Setter Property='HorizontalContentAlignment' Value='Left'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='GridViewColumnHeader'>
   <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Line}' BorderThickness='0,0,0,1' Padding='10,8'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ScrollBar'>
  <Setter Property='Background' Value='Transparent'/><Setter Property='Width' Value='11'/><Setter Property='Height' Value='Auto'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
   <Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'>
    <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='2' CornerRadius='4' Background='{DynamicResource Sub}' Opacity='0.45'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track></Grid>
  </ControlTemplate></Setter.Value></Setter>
  <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='11'/>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
   <Grid Background='Transparent'><Track x:Name='PART_Track'>
    <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='2' CornerRadius='4' Background='{DynamicResource Sub}' Opacity='0.45'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers>
 </Style>
 <Style TargetType='ProgressBar'>
  <Setter Property='Height' Value='6'/><Setter Property='Foreground' Value='{DynamicResource Accent}'/><Setter Property='Background' Value='{DynamicResource Line}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ProgressBar'>
   <Grid><Border CornerRadius='3' Background='{TemplateBinding Background}'/><Border x:Name='PART_Track'><Border x:Name='PART_Indicator' HorizontalAlignment='Left' CornerRadius='3' Background='{TemplateBinding Foreground}'/></Border></Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ContextMenu'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
   <Border Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='10' Padding='4'><StackPanel IsItemsHost='True'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='MenuItem'>
  <Setter Property='Foreground' Value='{DynamicResource Text}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
   <Border x:Name='b' CornerRadius='6' Padding='14,7' Background='Transparent'><ContentPresenter ContentSource='Header'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ToolTip'>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
   <Border Background='{DynamicResource Panel2}' BorderBrush='{DynamicResource Line}' BorderThickness='1' CornerRadius='6' Padding='8,4'><ContentPresenter TextElement.Foreground='{DynamicResource Text}'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
</ResourceDictionary>";

    public static void Init(bool dark)
    {
        Apply(dark);
        ResourceDictionary rd = (ResourceDictionary)XamlReader.Parse(Styles);
        Application.Current.Resources.MergedDictionaries.Add(rd);
    }
}

public static class UI
{
    public static readonly FontFamily Icon = new FontFamily("Segoe MDL2 Assets");

    public static Brush B(string key) { return (Brush)Application.Current.Resources[key]; }
    public static Style S(string key) { return (Style)Application.Current.Resources[key]; }

    public static TextBlock Txt(string text, double size, string brushKey, FontWeight? w)
    {
        TextBlock t = new TextBlock();
        t.Text = text; t.FontSize = size; t.TextWrapping = TextWrapping.Wrap;
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        if (w.HasValue) t.FontWeight = w.Value;
        return t;
    }

    public static Button ToolBtn(string glyph, string label, RoutedEventHandler click)
    {
        Button b = new Button();
        b.Style = S("Tb");
        StackPanel sp = new StackPanel();
        TextBlock g = new TextBlock();
        g.Text = glyph; g.FontFamily = Icon; g.FontSize = 20; g.HorizontalAlignment = HorizontalAlignment.Center;
        g.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        TextBlock l = new TextBlock();
        l.Text = label; l.FontSize = 11.5; l.Margin = new Thickness(0, 3, 0, 0); l.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(g); sp.Children.Add(l);
        b.Content = sp;
        b.MinWidth = 54;
        if (click != null) b.Click += click;
        return b;
    }

    public static Button Btn(string text, string style, RoutedEventHandler click)
    {
        Button b = new Button();
        b.Content = text; b.Style = S(style); b.Margin = new Thickness(6, 0, 0, 0);
        if (click != null) b.Click += click;
        return b;
    }

    // 둥근 카드 모양 창(대화상자) 만들기
    public static Window Dialog(Window owner, string title, double width)
    {
        Window w = new Window();
        w.Title = title; w.Width = width; w.SizeToContent = SizeToContent.Height;
        w.WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        if (owner != null) w.Owner = owner;
        w.ResizeMode = ResizeMode.NoResize; w.ShowInTaskbar = owner == null;
        w.FontFamily = new FontFamily("Malgun Gothic");
        w.SetResourceReference(Window.BackgroundProperty, "Bg");
        w.SetResourceReference(Window.ForegroundProperty, "Text");
        return w;
    }

    public static Border Card(UIElement child)
    {
        Border b = new Border();
        b.CornerRadius = new CornerRadius(12); b.Padding = new Thickness(16); b.Margin = new Thickness(0, 0, 0, 12);
        b.BorderThickness = new Thickness(1);
        b.SetResourceReference(Border.BackgroundProperty, "Panel");
        b.SetResourceReference(Border.BorderBrushProperty, "Line");
        b.Child = child;
        return b;
    }

    public static StackPanel Row(params UIElement[] els)
    {
        StackPanel s = new StackPanel(); s.Orientation = Orientation.Horizontal;
        foreach (UIElement e in els) s.Children.Add(e);
        return s;
    }

    // 칩(라디오 단추) 줄: 선택값은 Tag 로 읽는다
    public static WrapPanel Chips(string group, string[] labels, string[] values, int selected, Action<string> changed)
    {
        WrapPanel wp = new WrapPanel();
        for (int i = 0; i < labels.Length; i++)
        {
            RadioButton r = new RadioButton();
            r.GroupName = group; r.Content = labels[i]; r.Tag = values[i]; r.Style = S("Chip");
            r.IsChecked = (i == selected);
            string v = values[i];
            r.Checked += delegate { if (changed != null) changed(v); };
            wp.Children.Add(r);
        }
        return wp;
    }

    public static string Prompt(Window owner, string title, string message, bool password)
    {
        Window w = Dialog(owner, title, 380);
        StackPanel sp = new StackPanel(); sp.Margin = new Thickness(18);
        sp.Children.Add(Txt(message, 13, "Text", null));
        Control input;
        if (password) { PasswordBox pb = new PasswordBox(); input = pb; } else { TextBox tb = new TextBox(); input = tb; }
        input.Margin = new Thickness(0, 12, 0, 14);
        sp.Children.Add(input);
        string result = null;
        StackPanel bar = Row(Btn("취소", "Sec", delegate { w.Close(); }), Btn("확인", "Pri", delegate
        {
            result = password ? ((PasswordBox)input).Password : ((TextBox)input).Text;
            w.Close();
        }));
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        sp.Children.Add(bar);
        w.Content = sp;
        w.Loaded += delegate { input.Focus(); };
        w.KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                result = password ? ((PasswordBox)input).Password : ((TextBox)input).Text; w.Close();
            }
            if (e.Key == Key.Escape) w.Close();
        };
        w.ShowDialog();
        return result;
    }

    public static void Info(Window owner, string title, string text)
    {
        Window w = Dialog(owner, title, 440);
        StackPanel sp = new StackPanel(); sp.Margin = new Thickness(18);
        sp.Children.Add(Txt(text, 13, "Text", null));
        StackPanel bar = Row(Btn("확인", "Pri", delegate { w.Close(); }));
        bar.HorizontalAlignment = HorizontalAlignment.Right; bar.Margin = new Thickness(0, 14, 0, 0);
        sp.Children.Add(bar);
        w.Content = sp;
        w.ShowDialog();
    }

    public static bool Confirm(Window owner, string title, string text, string okText)
    {
        Window w = Dialog(owner, title, 420);
        bool ok = false;
        StackPanel sp = new StackPanel(); sp.Margin = new Thickness(18);
        sp.Children.Add(Txt(text, 13, "Text", null));
        StackPanel bar = Row(Btn("취소", "Sec", delegate { w.Close(); }), Btn(okText, "Pri", delegate { ok = true; w.Close(); }));
        bar.HorizontalAlignment = HorizontalAlignment.Right; bar.Margin = new Thickness(0, 14, 0, 0);
        sp.Children.Add(bar);
        w.Content = sp;
        w.ShowDialog();
        return ok;
    }
}
