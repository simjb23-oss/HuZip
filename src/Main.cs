// HuZip 휴압축 2판 - 메인 창과 진입점
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("HuZip")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyCompany("Hurom")]
[assembly: AssemblyProduct("HuZip 휴압축")]

public class ZipApp : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        ZipApp app = new ZipApp();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Settings st = new Settings();
        L.Init(st.Get("lang", "auto")); L.Start();
        Theme.Init(st.Bool("dark", false));
        Ops.SoftConfirm = delegate(string msg)
        {
            return (bool)app.Dispatcher.Invoke(new Func<bool>(delegate { return UI.Confirm(null, "확인", msg, "계속 풀기"); }));
        };
        if (!Seven.Exists)
        {
            L.Show("압축 엔진(engine\\7z.exe, 7z.dll)을 찾지 못했습니다. 휴압축 폴더째로 복사했는지 확인해 주세요.", "휴압축", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        string verb = args.Length > 0 ? args[0] : "";
        try
        {
            if (verb == "/register") { ShellReg.RegisterAssoc(); ShellReg.RegisterMenu(); if (args.Length < 2 || args[1] != "/quiet") ShellReg.OpenDefaultAppsSettings(); return; }
            if (verb == "/unregister") { ShellReg.UnregisterAssoc(); ShellReg.UnregisterMenu(); return; }
            if ((verb == "c" || verb == "x" || verb == "xh") && args.Length > 1)
            {
                List<string> paths = ShellReg.Gather(verb, args[1]);
                if (paths == null) return; // 다른 인스턴스가 대신 처리
                QuickMode.Run(app, verb, paths, st);
                Seven.CleanTemp();
                return;
            }
            string open = (args.Length > 0 && File.Exists(args[0])) ? args[0] : null;
            ZipWindow win = new ZipWindow(st, open);
            win.Closed += delegate { app.Shutdown(); };
            win.Show();
            app.Run();
        }
        finally { Seven.CleanTemp(); }
    }
}

// 탐색기 오른쪽 클릭 메뉴(c: 압축, x: 폴더에 풀기, xh: 여기에 풀기)
public static class QuickMode
{
    public static void Run(Application app, string verb, List<string> paths, Settings st)
    {
        if (verb == "c")
        {
            CreateOptions o = Dlg.Create(null, paths, st);
            if (o == null) return;
            ProgressWindow pw = new ProgressWindow("압축하는 중…");
            pw.Show();
            string err = null;
            Thread t = new Thread(delegate()
            {
                err = Ops.Create(pw.Job, o, p => pw.Report(p, null), f => pw.Report(-1, f));
                pw.Dispatcher.BeginInvoke(new Action(delegate { pw.Close(); }));
            });
            t.SetApartmentState(ApartmentState.MTA); t.Start();
            Dispatcher_Wait(pw, t);
            if (err != null && err != "취소했습니다.") UI.Info(null, "압축 실패", err);
            else if (err == null) Process.Start("explorer.exe", "/select,\"" + o.Result + "\"");
            return;
        }
        foreach (string arc in paths)
        {
            ProgressWindow pw = new ProgressWindow("압축 푸는 중…  " + Path.GetFileName(arc));
            pw.Show();
            string err = null; ExtractOptions eo = new ExtractOptions(); eo.SmartFolder = true;
            string pwd = "";
            Func<string> ask = delegate
            {
                return (string)pw.Dispatcher.Invoke(new Func<string>(delegate { return UI.Prompt(pw, "암호", "암호를 입력하세요.", true); }));
            };
            Thread t = new Thread(delegate()
            {
                ArcInfo info = new ArcInfo();
                string e2;
                List<ArcEntry> list = Ops.List(pw.Job, arc, info, ref pwd, ask, out e2);
                if (list == null) err = e2;
                else
                {
                    eo.Password = pwd;
                    string dest = Path.GetDirectoryName(arc);
                    if (verb == "x")
                    {
                        eo.SmartFolder = false;
                        dest = Ops.Unique(Path.Combine(dest, Ops.BaseName(arc)));
                    }
                    err = Ops.Extract(pw.Job, arc, list, null, dest, eo, p => pw.Report(p, null), f => pw.Report(-1, f), ask);
                }
                pw.Dispatcher.BeginInvoke(new Action(delegate { pw.Close(); }));
            });
            t.SetApartmentState(ApartmentState.MTA); t.Start();
            Dispatcher_Wait(pw, t);
            if (err != null && err != "취소했습니다.") UI.Info(null, "풀기 실패", err);
            else if (err == null && !string.IsNullOrEmpty(eo.FinalDir)) Process.Start("explorer.exe", "\"" + eo.FinalDir + "\"");
        }
    }

    static void Dispatcher_Wait(Window w, Thread t)
    {
        w.ShowDialog();
        t.Join();
    }
}

public class Row
{
    public ArcEntry E;
    public string Name { get; set; }
    public string FullPath;
    public bool IsDir;
    public string Glyph { get; set; }
    public Brush GlyphBrush { get; set; }
    public string Lock { get; set; }
    public string SizeText { get; set; }
    public string PackedText { get; set; }
    public string RatioText { get; set; }
    public string DateText { get; set; }
    public long SortSize, SortPacked;
    public DateTime SortDate;
}

public partial class ZipWindow : Window
{
    Settings st;
    string archivePath = "";     // 사용자가 연 파일
    string workPath = "";        // 7z 에 실제로 넘기는 파일(tar.gz 속 tar 는 임시 파일)
    bool innerTar;
    string pwd = "";
    ArcInfo info = new ArcInfo();
    List<ArcEntry> entries = new List<ArcEntry>();
    Dictionary<string, long[]> dirTotals = new Dictionary<string, long[]>();
    string cwd = "";              // 지금 보는 폴더("" = 맨 위)
    string sortKey = "name"; bool sortAsc = true;
    ObservableCollection<Row> rows = new ObservableCollection<Row>();
    ListView list = new ListView();
    TextBox search = new TextBox();
    WrapPanel crumbs = new WrapPanel();
    TextBlock status = new TextBlock(), banner = new TextBlock();
    Border bannerBox = new Border();
    ProgressBar bar = new ProgressBar();
    Button cancelBtn;
    Border empty = new Border(), previewBox = new Border();
    Image prevImg = new Image(); TextBox prevText = new TextBox(); TextBlock prevInfo = new TextBlock();
    ColumnDefinition prevCol = new ColumnDefinition();
    List<Button> needArc = new List<Button>();
    Button addBtn, delBtn;
    Job job; bool busy;
    DispatcherTimer prevTimer = new DispatcherTimer();
    Point dragStart; bool dragArmed;
    TextBlock themeGlyph;

    public ZipWindow(Settings settings, string openPath)
    {
        st = settings;
        Title = "휴압축 HuZip";
        try {
            using (System.Drawing.Icon ic = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location))
                Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        } catch { }
        Width = 1020; Height = 680; MinWidth = 720; MinHeight = 440;
        FontFamily = new FontFamily("Malgun Gothic");
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(ForegroundProperty, "Text");
        AllowDrop = true;
        Drop += OnDrop;
        BuildUi();
        Loaded += delegate { if (openPath != null) OpenArchive(openPath, ""); };
        Closing += delegate { if (busy && job != null) job.Abort(); };
        PreviewKeyDown += OnKey;
        prevTimer.Interval = TimeSpan.FromMilliseconds(260);
        prevTimer.Tick += delegate { prevTimer.Stop(); UpdatePreview(); };
        UpdateState();
    }

    // ───────── 화면 짜기 ─────────
    void BuildUi()
    {
        Grid root = new Grid(); root.Margin = new Thickness(14, 10, 14, 10);
        for (int i = 0; i < 4; i++) root.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 머리글
        Grid head = new Grid(); head.Margin = new Thickness(2, 0, 2, 10);
        head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel brand = new StackPanel(); brand.Orientation = Orientation.Horizontal;
        Border logo = new Border(); logo.Width = 38; logo.Height = 38; logo.CornerRadius = new CornerRadius(11);
        logo.Background = new LinearGradientBrush(Color.FromRgb(0x4F, 0x8A, 0xFF), Color.FromRgb(0x2B, 0x4F, 0xE0), 45);
        TextBlock lg = new TextBlock(); lg.Text = "압"; lg.Foreground = Brushes.White; lg.FontSize = 20; lg.FontWeight = FontWeights.Bold; lg.HorizontalAlignment = HorizontalAlignment.Center; lg.VerticalAlignment = VerticalAlignment.Center;
        logo.Child = lg;
        StackPanel names = new StackPanel(); names.Margin = new Thickness(11, 0, 0, 0); names.VerticalAlignment = VerticalAlignment.Center;
        names.Children.Add(UI.Txt("휴압축", 18, "Text", FontWeights.Bold));
        TextBlock sub = UI.Txt("HuZip  ·  ZIP · 7z · RAR · TAR · ISO 외 70여 형식", 11.5, "Sub", null); sub.Name = "subTitle";
        names.Children.Add(sub);
        brand.Children.Add(logo); brand.Children.Add(names);
        head.Children.Add(brand);
        StackPanel hr = new StackPanel(); hr.Orientation = Orientation.Horizontal; hr.VerticalAlignment = VerticalAlignment.Center;
        Button theme = new Button(); theme.Style = UI.S("Tb"); theme.ToolTip = "밝은/어두운 화면";
        themeGlyph = new TextBlock(); themeGlyph.FontFamily = UI.Icon; themeGlyph.FontSize = 17; themeGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        themeGlyph.Text = ""; theme.Content = themeGlyph;
        theme.Click += delegate { bool d = !st.Bool("dark", false); st.Set("dark", d); Theme.Apply(d); Rebuild(); };
        Button gear = new Button(); gear.Style = UI.S("Tb"); gear.ToolTip = "설정 · 기본 프로그램";
        TextBlock gg = new TextBlock(); gg.Text = ""; gg.FontFamily = UI.Icon; gg.FontSize = 17; gg.SetResourceReference(TextBlock.ForegroundProperty, "Sub"); gear.Content = gg;
        gear.Click += delegate { Dlg.SettingsDialog(this, st, d => { Theme.Apply(d); Rebuild(); }); };
        hr.Children.Add(theme); hr.Children.Add(gear);
        Grid.SetColumn(hr, 1); head.Children.Add(hr);
        root.Children.Add(head);

        // 도구 모음
        Border tb = new Border(); tb.CornerRadius = new CornerRadius(12); tb.Padding = new Thickness(8, 6, 8, 6); tb.Margin = new Thickness(0, 0, 0, 10);
        tb.BorderThickness = new Thickness(1);
        tb.SetResourceReference(Border.BackgroundProperty, "Panel"); tb.SetResourceReference(Border.BorderBrushProperty, "Line");
        Grid tg = new Grid(); tg.ColumnDefinitions.Add(new ColumnDefinition()); tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        StackPanel left = new StackPanel(); left.Orientation = Orientation.Horizontal;
        left.Children.Add(UI.ToolBtn("", "열기", delegate { DoOpen(); }));
        left.Children.Add(UI.ToolBtn("", "새 압축", delegate { DoNew(); }));
        left.Children.Add(Sep());
        Button ex = UI.ToolBtn("", "풀기", delegate { DoExtract(false); }); needArc.Add(ex); left.Children.Add(ex);
        Button exs = UI.ToolBtn("", "선택 풀기", delegate { DoExtract(true); }); needArc.Add(exs); left.Children.Add(exs);
        left.Children.Add(Sep());
        addBtn = UI.ToolBtn("", "추가", delegate { DoAdd(); }); left.Children.Add(addBtn);
        delBtn = UI.ToolBtn("", "삭제", delegate { DoDelete(); }); left.Children.Add(delBtn);
        left.Children.Add(Sep());
        Button tst = UI.ToolBtn("", "검사", delegate { DoTest(); }); needArc.Add(tst); left.Children.Add(tst);
        Button inf = UI.ToolBtn("", "정보", delegate { DoInfo(); }); needArc.Add(inf); left.Children.Add(inf);
        Button prv = UI.ToolBtn("", "미리보기", delegate { TogglePreview(); }); left.Children.Add(prv);
        left.Children.Add(Sep());
        left.Children.Add(UI.ToolBtn("", "복구", delegate { DoRepair(); }));
        Button tools = null;
        tools = UI.ToolBtn("", "도구", delegate { ToolsMenu(tools); }); left.Children.Add(tools);
        tg.Children.Add(left);
        search.Width = 200; search.VerticalAlignment = VerticalAlignment.Center; search.ToolTip = "파일 이름 검색 (Ctrl+F)";
        search.TextChanged += delegate { RefreshView(); };
        Grid.SetColumn(search, 1); tg.Children.Add(search);
        tb.Child = tg; Grid.SetRow(tb, 1); root.Children.Add(tb);

        // 본문 영역(길 막대 + 목록 + 미리보기)
        Grid body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 2);

        Border pathBar = new Border(); pathBar.Margin = new Thickness(2, 0, 2, 8);
        StackPanel pb = new StackPanel(); pb.Orientation = Orientation.Horizontal;
        Button up = new Button(); up.Style = UI.S("Tb"); up.ToolTip = "위 폴더 (Backspace)";
        TextBlock ug = new TextBlock(); ug.Text = ""; ug.FontFamily = UI.Icon; ug.FontSize = 14; ug.SetResourceReference(TextBlock.ForegroundProperty, "Accent"); up.Content = ug;
        up.Click += delegate { GoUp(); };
        pb.Children.Add(up); pb.Children.Add(crumbs);
        crumbs.VerticalAlignment = VerticalAlignment.Center;
        pathBar.Child = pb; body.Children.Add(pathBar);

        bannerBox.CornerRadius = new CornerRadius(8); bannerBox.Padding = new Thickness(12, 8, 12, 8); bannerBox.Margin = new Thickness(0, 0, 0, 8); bannerBox.Visibility = Visibility.Collapsed;
        bannerBox.SetResourceReference(Border.BackgroundProperty, "Panel2"); bannerBox.SetResourceReference(Border.BorderBrushProperty, "Warn"); bannerBox.BorderThickness = new Thickness(1);
        banner.TextWrapping = TextWrapping.Wrap; banner.FontSize = 12; banner.SetResourceReference(TextBlock.ForegroundProperty, "Warn");
        bannerBox.Child = banner; Grid.SetRow(bannerBox, 1); body.Children.Add(bannerBox);

        Grid cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(prevCol); prevCol.Width = new GridLength(0);
        Grid.SetRow(cols, 2);

        Border lb = new Border(); lb.CornerRadius = new CornerRadius(12); lb.BorderThickness = new Thickness(1); lb.ClipToBounds = true;
        lb.SetResourceReference(Border.BackgroundProperty, "Panel"); lb.SetResourceReference(Border.BorderBrushProperty, "Line");
        Grid lg2 = new Grid();
        list.BorderThickness = new Thickness(0); list.Background = Brushes.Transparent; list.ItemsSource = rows;
        list.SelectionMode = SelectionMode.Extended;
        list.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        list.SetValue(VirtualizingStackPanel.IsVirtualizingProperty, true);
        list.SetValue(VirtualizingStackPanel.VirtualizationModeProperty, VirtualizationMode.Recycling);
        GridView gv = new GridView(); gv.AllowsColumnReorder = false;
        gv.Columns.Add(MakeNameCol());
        gv.Columns.Add(MakeCol("크기", "SizeText", 90, "size", true));
        gv.Columns.Add(MakeCol("압축 후", "PackedText", 90, "packed", true));
        gv.Columns.Add(MakeCol("비율", "RatioText", 60, "ratio", true));
        gv.Columns.Add(MakeCol("수정한 날짜", "DateText", 140, "date", false));
        list.View = gv;
        list.MouseDoubleClick += delegate(object s, MouseButtonEventArgs e) { if (list.SelectedItem != null && IsOnItem(e)) OpenRow((Row)list.SelectedItem); };
        list.SelectionChanged += delegate { UpdateState(); prevTimer.Stop(); if (prevCol.Width.Value > 0) prevTimer.Start(); };
        list.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { dragStart = e.GetPosition(list); dragArmed = IsOnItem(e) && !busy; };
        list.PreviewMouseMove += OnListMove;
        list.PreviewMouseLeftButtonUp += delegate { dragArmed = false; };
        list.ContextMenu = BuildMenu();
        GridViewHeaderRowPresenterHook();
        lg2.Children.Add(list);

        // 비었을 때 안내
        empty.Background = Brushes.Transparent;
        StackPanel es = new StackPanel(); es.HorizontalAlignment = HorizontalAlignment.Center; es.VerticalAlignment = VerticalAlignment.Center;
        TextBlock eg = new TextBlock(); eg.Text = ""; eg.FontFamily = UI.Icon; eg.FontSize = 54; eg.HorizontalAlignment = HorizontalAlignment.Center; eg.SetResourceReference(TextBlock.ForegroundProperty, "Accent"); eg.Opacity = 0.8;
        es.Children.Add(eg);
        TextBlock e1 = UI.Txt("압축 파일을 여기로 끌어다 놓으세요", 16, "Text", FontWeights.SemiBold); e1.Margin = new Thickness(0, 12, 0, 4); e1.HorizontalAlignment = HorizontalAlignment.Center; es.Children.Add(e1);
        TextBlock e2 = UI.Txt("파일이나 폴더를 놓으면 바로 새 압축을 만듭니다", 12.5, "Sub", null); e2.HorizontalAlignment = HorizontalAlignment.Center; e2.Margin = new Thickness(0, 0, 0, 16); es.Children.Add(e2);
        StackPanel eb = UI.Row(UI.Btn("압축 파일 열기", "Pri", delegate { DoOpen(); }), UI.Btn("새 압축 만들기", "Sec", delegate { DoNew(); }));
        eb.HorizontalAlignment = HorizontalAlignment.Center; ((Button)eb.Children[0]).Margin = new Thickness(0); es.Children.Add(eb);
        empty.Child = es; lg2.Children.Add(empty);
        lb.Child = lg2; cols.Children.Add(lb);

        // 미리보기
        previewBox.CornerRadius = new CornerRadius(12); previewBox.BorderThickness = new Thickness(1); previewBox.Margin = new Thickness(10, 0, 0, 0); previewBox.Padding = new Thickness(12);
        previewBox.SetResourceReference(Border.BackgroundProperty, "Panel"); previewBox.SetResourceReference(Border.BorderBrushProperty, "Line");
        Grid pg = new Grid(); pg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); pg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        prevImg.Stretch = Stretch.Uniform; prevImg.Visibility = Visibility.Collapsed; prevImg.StretchDirection = StretchDirection.DownOnly;
        prevText.IsReadOnly = true; prevText.TextWrapping = TextWrapping.Wrap; prevText.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; prevText.FontFamily = new FontFamily("Consolas, Malgun Gothic"); prevText.FontSize = 12; prevText.Visibility = Visibility.Collapsed;
        prevText.BorderThickness = new Thickness(0); prevText.Background = Brushes.Transparent; prevText.Template = null;
        prevText.SetResourceReference(Control.ForegroundProperty, "Text");
        prevInfo.TextWrapping = TextWrapping.Wrap; prevInfo.FontSize = 12; prevInfo.SetResourceReference(TextBlock.ForegroundProperty, "Sub"); prevInfo.VerticalAlignment = VerticalAlignment.Bottom; prevInfo.Margin = new Thickness(0, 8, 0, 0);
        pg.Children.Add(prevImg); pg.Children.Add(prevText); Grid.SetRow(prevInfo, 1); pg.Children.Add(prevInfo);
        previewBox.Child = pg; Grid.SetColumn(previewBox, 1); cols.Children.Add(previewBox);
        body.Children.Add(cols);
        root.Children.Add(body);

        // 상태줄
        Grid sg = new Grid(); sg.Margin = new Thickness(4, 10, 4, 0);
        sg.ColumnDefinitions.Add(new ColumnDefinition()); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) }); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        status.FontSize = 12; status.SetResourceReference(TextBlock.ForegroundProperty, "Sub"); status.VerticalAlignment = VerticalAlignment.Center; status.TextTrimming = TextTrimming.CharacterEllipsis;
        bar.Maximum = 100; bar.Visibility = Visibility.Collapsed; bar.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(bar, 1);
        cancelBtn = UI.Btn("취소", "Sec", delegate { if (job != null) job.Abort(); }); cancelBtn.Visibility = Visibility.Collapsed; cancelBtn.Padding = new Thickness(0);
        Grid.SetColumn(cancelBtn, 2);
        sg.Children.Add(status); sg.Children.Add(bar); sg.Children.Add(cancelBtn);
        Grid.SetRow(sg, 4); root.Children.Add(sg);
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Border ad = HuromAd.Make(false); ad.Margin = new Thickness(-root.Margin.Left, 10, -root.Margin.Right, -root.Margin.Bottom); Grid.SetRow(ad, 5); root.Children.Add(ad);

        Content = root;
        Rebuild();
    }

    void GridViewHeaderRowPresenterHook() { }

    FrameworkElement Sep()
    {
        Border b = new Border(); b.Width = 1; b.Margin = new Thickness(6, 6, 6, 6);
        b.SetResourceReference(Border.BackgroundProperty, "Line");
        return b;
    }

    GridViewColumn MakeCol(string header, string path, double width, string key, bool right)
    {
        GridViewColumn c = new GridViewColumn();
        GridViewColumnHeader h = new GridViewColumnHeader(); h.Content = header; h.Tag = key; h.Click += OnHeader;
        c.Header = h; c.Width = width;
        DataTemplate dt = new DataTemplate();
        FrameworkElementFactory f = new FrameworkElementFactory(typeof(TextBlock));
        f.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(path));
        f.SetValue(TextBlock.FontSizeProperty, 12.5);
        f.SetValue(TextBlock.MarginProperty, new Thickness(10, 0, 4, 0));
        if (right) f.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);
        f.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        dt.VisualTree = f;
        c.CellTemplate = dt;
        return c;
    }

    GridViewColumn MakeNameCol()
    {
        GridViewColumn c = new GridViewColumn();
        GridViewColumnHeader h = new GridViewColumnHeader(); h.Content = "이름"; h.Tag = "name"; h.Click += OnHeader;
        c.Header = h; c.Width = 380;
        DataTemplate dt = new DataTemplate();
        FrameworkElementFactory sp = new FrameworkElementFactory(typeof(StackPanel));
        sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        sp.SetValue(StackPanel.MarginProperty, new Thickness(10, 0, 0, 0));
        FrameworkElementFactory g = new FrameworkElementFactory(typeof(TextBlock));
        g.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Glyph"));
        g.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("GlyphBrush"));
        g.SetValue(TextBlock.FontFamilyProperty, UI.Icon);
        g.SetValue(TextBlock.FontSizeProperty, 16.0);
        g.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        g.SetValue(TextBlock.WidthProperty, 24.0);
        FrameworkElementFactory n = new FrameworkElementFactory(typeof(TextBlock));
        n.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
        n.SetValue(TextBlock.FontSizeProperty, 13.0);
        n.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        n.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        n.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        FrameworkElementFactory l = new FrameworkElementFactory(typeof(TextBlock));
        l.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Lock"));
        l.SetValue(TextBlock.FontFamilyProperty, UI.Icon);
        l.SetValue(TextBlock.FontSizeProperty, 12.0);
        l.SetValue(TextBlock.MarginProperty, new Thickness(8, 0, 0, 0));
        l.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        l.SetResourceReference(TextBlock.ForegroundProperty, "Warn");
        sp.AppendChild(g); sp.AppendChild(n); sp.AppendChild(l);
        dt.VisualTree = sp;
        c.CellTemplate = dt;
        return c;
    }

    ContextMenu BuildMenu()
    {
        ContextMenu m = new ContextMenu();
        Action<string, Action> add = delegate(string t, Action a)
        {
            MenuItem mi = new MenuItem(); mi.Header = t; mi.Click += delegate { a(); }; m.Items.Add(mi);
        };
        add("열기", delegate { if (list.SelectedItem != null) OpenRow((Row)list.SelectedItem); });
        add("선택 항목 풀기…", delegate { DoExtract(true); });
        add("여기에 바로 풀기", delegate { QuickExtractHere(); });
        add("이름 바꾸기 (F2)", delegate { DoRename(); });
        add("삭제 (Del)", delegate { DoDelete(); });
        add("전체 선택 (Ctrl+A)", delegate { list.SelectAll(); });
        return m;
    }

    void Rebuild()
    {
        themeGlyph.Text = st.Bool("dark", false) ? "" : "";
        RefreshView();
    }

    bool IsOnItem(MouseEventArgs e)
    {
        DependencyObject d = e.OriginalSource as DependencyObject;
        while (d != null) { if (d is ListViewItem) return true; if (d is GridViewColumnHeader) return false; d = VisualTreeHelper.GetParent(d); }
        return false;
    }

    // ───────── 상태 ─────────
    bool HasArchive { get { return archivePath.Length > 0; } }
    bool CanWrite { get { return HasArchive && !innerTar && Ops.Writable.Contains((info.Get("Type") ?? "").ToLowerInvariant()); } }

    void UpdateState()
    {
        bool enabled = !busy;
        foreach (Button b in needArc) b.IsEnabled = enabled && HasArchive;
        addBtn.IsEnabled = enabled && HasArchive && CanWrite;
        delBtn.IsEnabled = enabled && HasArchive && CanWrite && list.SelectedItems.Count > 0;
        empty.Visibility = HasArchive ? Visibility.Collapsed : Visibility.Visible;
        list.Visibility = HasArchive ? Visibility.Visible : Visibility.Hidden;
        if (!busy)
        {
            if (!HasArchive) status.Text = "준비됨";
            else
            {
                int files = entries.Count(e => !e.IsDir);
                long tot = entries.Where(e => !e.IsDir).Sum(e => e.Size);
                string sel = list.SelectedItems.Count > 0 ? "  ·  " + list.SelectedItems.Count + "개 선택" : "";
                status.Text = "파일 " + files.ToString("N0") + "개  ·  풀면 " + Fmt.Size(tot) + sel + (CanWrite ? "" : "  ·  읽기 전용 형식");
            }
        }
    }

    void BeginBusy(string msg)
    {
        busy = true; job = new Job();
        status.Text = msg; bar.Value = 0; bar.Visibility = Visibility.Visible; cancelBtn.Visibility = Visibility.Visible;
        Cursor = Cursors.Wait; UpdateState();
    }

    void EndBusy()
    {
        busy = false; bar.Visibility = Visibility.Collapsed; cancelBtn.Visibility = Visibility.Collapsed;
        Cursor = null; UpdateState();
    }

    int lastPct = -1; string lastFile = "";
    void Progress(int p) { if (p == lastPct) return; lastPct = p; Dispatcher.BeginInvoke(new Action(delegate { bar.Value = p; })); }
    void ProgressFile(string f) { if (f == lastFile) return; lastFile = f; Dispatcher.BeginInvoke(new Action(delegate { if (busy) status.Text = f; })); }

    string AskPwdUi()
    {
        return (string)Dispatcher.Invoke(new Func<string>(delegate { return UI.Prompt(this, "암호가 필요해요", "이 압축 파일은 암호가 걸려 있습니다. 암호를 입력하세요.", true); }));
    }

    // ───────── 열기 ─────────
    void DoOpen()
    {
        if (busy) return;
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
        d.Filter = L.T("압축 파일|*.zip;*.7z;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.tbz2;*.xz;*.txz;*.zst;*.iso;*.cab;*.wim;*.lzh;*.arj;*.z;*.lzma;*.cpio;*.rpm;*.deb;*.001;*.jar;*.vhd|모든 파일|*.*");
        if (d.ShowDialog() == true) OpenArchive(d.FileName, "");
    }

    void OpenArchive(string path, string password)
    {
        if (busy) return;
        BeginBusy("여는 중…  " + Path.GetFileName(path));
        string pw = password;
        Thread t = new Thread(delegate()
        {
            string err;
            ArcInfo inf = new ArcInfo();
            List<ArcEntry> l = Ops.List(job, path, inf, ref pw, AskPwdUi, out err);
            string work = path; bool inner = false;
            if (l != null)
            {
                string type = (inf.Get("Type") ?? "").ToLowerInvariant();
                if (l.Count == 1 && !l[0].IsDir && l[0].Path.ToLowerInvariant().EndsWith(".tar") && type != "tar")
                {
                    string tmp = Seven.TempDir("inner");
                    RunResult r = Seven.Run(job, "x " + Seven.Q(path) + " -o" + Seven.Q(tmp) + " -aoa" + Ops.PwArg(pw), Progress, ProgressFile);
                    string tarFile = Path.Combine(tmp, l[0].Path.Replace('/', '\\'));
                    if (File.Exists(tarFile))
                    {
                        string e2; ArcInfo inf2 = new ArcInfo(); string p2 = "";
                        List<ArcEntry> l2 = Ops.List(job, tarFile, inf2, ref p2, null, out e2);
                        if (l2 != null) { l = l2; inf = inf2; work = tarFile; inner = true; }
                    }
                }
            }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (l == null) { if (err != "취소했습니다.") UI.Info(this, "열 수 없어요", Path.GetFileName(path) + "\n\n" + err); return; }
                archivePath = path; workPath = work; innerTar = inner; pwd = pw; info = inf; entries = l; cwd = "";
                search.Text = "";
                ComputeTotals();
                Title = Path.GetFileName(path) + " - 휴압축";
                CheckBanner();
                RefreshView(); UpdateState();
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void ComputeTotals()
    {
        dirTotals.Clear();
        foreach (ArcEntry e in entries)
        {
            if (e.IsDir) continue;
            string p = e.Path; int i;
            while ((i = p.LastIndexOf('/')) > 0)
            {
                p = p.Substring(0, i);
                long[] v; if (!dirTotals.TryGetValue(p, out v)) { v = new long[3]; dirTotals[p] = v; }
                v[0] += e.Size; v[1] += e.Packed; v[2]++;
            }
        }
    }

    void CheckBanner()
    {
        bool hard; string w = Ops.Safety(entries, Path.GetTempPath(), out hard);
        List<string> notes = new List<string>();
        if (w != null) notes.Add(w);
        if (innerTar) notes.Add("TAR 묶음 안을 보고 있어요(읽기 전용).");
        if (entries.Any(e => e.Encrypted)) notes.Add("암호가 걸린 파일이 있습니다. 풀 때 암호를 묻습니다.");
        banner.Text = string.Join("\n", notes.ToArray());
        bannerBox.Visibility = notes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ───────── 보기 ─────────
    string Glyph(string name, bool dir)
    {
        if (dir) return "";
        string x = Path.GetExtension(name).ToLowerInvariant();
        string[] img = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff", ".svg" };
        string[] arc = { ".zip", ".7z", ".rar", ".tar", ".gz", ".xz", ".bz2", ".iso", ".cab" };
        string[] exe = { ".exe", ".dll", ".msi", ".bat", ".cmd", ".ps1" };
        if (img.Contains(x)) return "";
        if (arc.Contains(x)) return "";
        if (exe.Contains(x)) return "";
        return "";
    }

    void RefreshView()
    {
        rows.Clear();
        BuildCrumbs();
        if (!HasArchive) return;
        string q = search.Text.Trim().ToLowerInvariant();
        Brush folderB = UI.B("Folder"), fileB = UI.B("Sub");
        List<Row> res = new List<Row>();
        if (q.Length > 0)
        {
            foreach (ArcEntry e in entries)
            {
                if (e.IsDir || !e.Path.ToLowerInvariant().Contains(q)) continue;
                res.Add(MakeRow(e, e.Path, folderB, fileB));
                if (res.Count >= 5000) break;
            }
        }
        else
        {
            string prefix = cwd.Length == 0 ? "" : cwd + "/";
            HashSet<string> seenDirs = new HashSet<string>();
            foreach (ArcEntry e in entries)
            {
                if (prefix.Length > 0 && !e.Path.StartsWith(prefix)) continue;
                string rel = e.Path.Substring(prefix.Length);
                if (rel.Length == 0) continue;
                int i = rel.IndexOf('/');
                if (i > 0 || e.IsDir)
                {
                    string seg = i > 0 ? rel.Substring(0, i) : rel;
                    if (!seenDirs.Add(seg)) continue;
                    string full = prefix + seg;
                    ArcEntry de = new ArcEntry(); de.Path = full; de.IsDir = true; de.Modified = e.Modified;
                    long[] tot; if (dirTotals.TryGetValue(full, out tot)) { de.Size = tot[0]; de.Packed = tot[1]; }
                    if (i < 0) de.Modified = e.Modified;
                    res.Add(MakeRow(de, seg, folderB, fileB));
                }
                else res.Add(MakeRow(e, rel, folderB, fileB));
            }
        }
        IEnumerable<Row> sorted = res.OrderByDescending(r => r.IsDir && q.Length == 0);
        Func<Row, object> key;
        switch (sortKey)
        {
            case "size": key = r => r.SortSize; break;
            case "packed": key = r => r.SortPacked; break;
            case "date": key = r => r.SortDate; break;
            case "ratio": key = r => r.SortSize == 0 ? 0.0 : (double)r.SortPacked / r.SortSize; break;
            default: key = r => r.Name.ToLowerInvariant(); break;
        }
        sorted = sortAsc ? ((IOrderedEnumerable<Row>)sorted).ThenBy(key) : ((IOrderedEnumerable<Row>)sorted).ThenByDescending(key);
        foreach (Row r in sorted) rows.Add(r);
    }

    Row MakeRow(ArcEntry e, string display, Brush folderB, Brush fileB)
    {
        Row r = new Row();
        r.E = e; r.Name = display; r.FullPath = e.Path; r.IsDir = e.IsDir;
        r.Glyph = Glyph(display, e.IsDir); r.GlyphBrush = e.IsDir ? folderB : fileB;
        r.Lock = e.Encrypted ? "" : "";
        r.SizeText = (e.IsDir && e.Size == 0) ? "" : Fmt.Size(e.Size);
        r.PackedText = (e.IsDir && e.Packed == 0) ? "" : Fmt.Size(e.Packed);
        r.RatioText = (e.Size > 0 && e.Packed > 0) ? Math.Max(0, 100 - (int)(100.0 * e.Packed / e.Size)) + "%" : "";
        r.DateText = e.Modified.HasValue ? e.Modified.Value.ToString("yyyy-MM-dd HH:mm") : "";
        r.SortSize = e.Size; r.SortPacked = e.Packed; r.SortDate = e.Modified ?? DateTime.MinValue;
        return r;
    }

    void BuildCrumbs()
    {
        crumbs.Children.Clear();
        string label = HasArchive ? Path.GetFileName(archivePath) : "압축 파일을 열면 여기에 길이 보입니다";
        AddCrumb(label, "", HasArchive);
        if (cwd.Length > 0)
        {
            string acc = "";
            foreach (string seg in cwd.Split('/'))
            {
                acc = acc.Length == 0 ? seg : acc + "/" + seg;
                TextBlock sep = new TextBlock(); sep.Text = "›"; sep.Margin = new Thickness(2, 0, 2, 0); sep.VerticalAlignment = VerticalAlignment.Center; sep.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
                crumbs.Children.Add(sep);
                AddCrumb(seg, acc, true);
            }
        }
    }

    void AddCrumb(string text, string path, bool clickable)
    {
        Button b = new Button(); b.Style = UI.S("Tb"); b.Content = text; b.FontSize = 13; b.Padding = new Thickness(0);
        b.IsEnabled = clickable;
        b.Click += delegate { search.Text = ""; cwd = path; RefreshView(); };
        crumbs.Children.Add(b);
    }

    void GoUp()
    {
        if (cwd.Length == 0) return;
        int i = cwd.LastIndexOf('/');
        cwd = i < 0 ? "" : cwd.Substring(0, i);
        RefreshView();
    }

    void OnHeader(object sender, RoutedEventArgs e)
    {
        GridViewColumnHeader h = sender as GridViewColumnHeader;
        if (h == null || h.Tag == null) return;
        string k = (string)h.Tag;
        if (k == sortKey) sortAsc = !sortAsc; else { sortKey = k; sortAsc = true; }
        RefreshView();
    }

    // ───────── 선택 ─────────
    List<Row> SelRows() { return list.SelectedItems.Cast<Row>().ToList(); }

    List<ArcEntry> SelEntries()
    {
        List<ArcEntry> res = new List<ArcEntry>();
        foreach (Row r in SelRows())
        {
            if (r.IsDir)
            {
                // 폴더는 안의 실제 항목까지 모두
                string pre = r.FullPath + "/";
                ArcEntry d = entries.FirstOrDefault(x => x.Path == r.FullPath && x.IsDir);
                ArcEntry de = d ?? new ArcEntry { Path = r.FullPath, IsDir = true };
                res.Add(de);
                foreach (ArcEntry x in entries) if (x.Path.StartsWith(pre) && !res.Contains(x)) res.Add(x);
            }
            else res.Add(r.E);
        }
        return res;
    }

    // ───────── 풀기 ─────────
    string StartDir()
    {
        string d = st.Get("lastDest", "");
        if (d.Length > 0 && Directory.Exists(d)) return d;
        return HasArchive ? Path.GetDirectoryName(archivePath) : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    }

    void DoExtract(bool selectedOnly)
    {
        if (busy || !HasArchive) return;
        List<ArcEntry> sel = null;
        if (selectedOnly)
        {
            if (list.SelectedItems.Count == 0) { UI.Info(this, "선택 풀기", "풀 파일을 먼저 골라 주세요."); return; }
            sel = SelEntries();
        }
        ExtractOptions o = new ExtractOptions(); o.SmartFolder = true;
        string dest = Dlg.Extract(this, archivePath, selectedOnly, Path.GetDirectoryName(archivePath), o, st, pwd);
        if (dest == null) return;
        st.Set("lastDest", dest);
        RunExtract(sel, dest, o);
    }

    void QuickExtractHere()
    {
        if (busy || !HasArchive || list.SelectedItems.Count == 0) return;
        ExtractOptions o = new ExtractOptions(); o.Password = pwd; o.OpenAfter = true;
        RunExtract(SelEntries(), Path.GetDirectoryName(archivePath), o);
    }

    void RunExtract(List<ArcEntry> sel, string dest, ExtractOptions o)
    {
        BeginBusy("푸는 중…");
        string arc = workPath;
        Thread t = new Thread(delegate()
        {
            string err = Ops.Extract(job, arc, entries, sel, dest, o, Progress, ProgressFile, AskPwdUi);
            string scanMsg = "";
            if (err == null && o.Scan)
            {
                string target = o.ScanNote.Length > 0 ? o.ScanNote : (sel != null ? o.FinalDir : "");
                if (target.Length > 0 && Directory.Exists(target))
                {
                    Dispatcher.BeginInvoke(new Action(delegate { status.Text = "Windows Defender 검사 중…"; }));
                    int r = ShellReg.DefenderScan(target, job);
                    scanMsg = r == 0 ? "검사 결과: 위협 없음" : (r == 1 ? "⚠ Windows Defender 가 위협을 찾았습니다. 풀린 파일을 열지 마세요." : "검사는 하지 못했습니다.");
                }
                else scanMsg = "검사는 새 폴더에 풀 때만 합니다.";
            }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { if (err != "취소했습니다.") UI.Info(this, "풀지 못했어요", err); else status.Text = "취소했습니다."; return; }
                pwd = o.Password;
                status.Text = "다 풀었습니다.  " + scanMsg;
                if (scanMsg.StartsWith("⚠")) UI.Info(this, "보안 경고", scanMsg);
                if (o.OpenAfter) try { Process.Start("explorer.exe", "\"" + o.FinalDir + "\""); } catch { }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    // ───────── 새 압축 ─────────
    void DoNew()
    {
        if (busy) return;
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
        d.Multiselect = true; d.Title = L.T("압축할 파일을 고르세요 (폴더는 다음 창에서 추가)");
        d.CheckFileExists = true;
        List<string> items = new List<string>();
        if (d.ShowDialog() == true) items.AddRange(d.FileNames);
        StartCreate(items);
    }

    void StartCreate(List<string> items)
    {
        if (busy) return;
        CreateOptions o = Dlg.Create(this, items, st);
        if (o == null) return;
        BeginBusy("압축하는 중…");
        Thread t = new Thread(delegate()
        {
            string err = Ops.Create(job, o, Progress, ProgressFile);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { if (err != "취소했습니다.") UI.Info(this, "압축하지 못했어요", err); else status.Text = "취소했습니다."; return; }
                long sz = 0; try { sz = new FileInfo(o.Result).Length; } catch { }
                status.Text = "만들었습니다: " + o.Result + "  (" + Fmt.Size(sz) + ")";
                try { Process.Start("explorer.exe", "/select,\"" + o.Result + "\""); } catch { }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    // ───────── 추가 · 삭제 · 이름 · 검사 · 정보 ─────────
    void DoAdd()
    {
        if (busy || !CanWrite) return;
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Multiselect = true; d.Title = L.T("압축 파일에 넣을 파일");
        if (d.ShowDialog() != true) return;
        AddItems(d.FileNames.ToList());
    }

    void AddItems(List<string> items)
    {
        if (busy || !CanWrite) return;
        BeginBusy("추가하는 중…");
        string lst = Seven.WriteList(items);
        Thread t = new Thread(delegate()
        {
            RunResult r = Seven.Run(job, "a " + Seven.Q(workPath) + " @" + Seven.Q(lst) + " -mmt=on" + Ops.PwArg(pwd), Progress, ProgressFile);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (r.ExitCode > 1) UI.Info(this, "추가하지 못했어요", Ops.ErrorSummary(r));
                else { status.Text = "넣었습니다 (맨 위 폴더에)."; Reload(); }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoDelete()
    {
        if (busy || !CanWrite || list.SelectedItems.Count == 0) return;
        List<ArcEntry> sel = SelEntries();
        if (!UI.Confirm(this, "압축 파일에서 삭제", "선택한 " + list.SelectedItems.Count + "개 항목을 압축 파일 안에서 지웁니다. 되돌릴 수 없어요.", "삭제")) return;
        List<string> lines = new List<string>();
        foreach (ArcEntry e in sel) { lines.Add(e.Path); if (e.IsDir) lines.Add(e.Path + "/*"); }
        string lst = Seven.WriteList(lines);
        BeginBusy("지우는 중…");
        Thread t = new Thread(delegate()
        {
            RunResult r = Seven.Run(job, "d " + Seven.Q(workPath) + " @" + Seven.Q(lst) + Ops.PwArg(pwd), Progress, ProgressFile);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (r.ExitCode > 1) UI.Info(this, "지우지 못했어요", Ops.ErrorSummary(r)); else Reload();
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoRename()
    {
        if (busy || !CanWrite || list.SelectedItems.Count != 1) return;
        Row r = (Row)list.SelectedItem;
        string nn = UI.Prompt(this, "이름 바꾸기", "새 이름을 적어 주세요.", false);
        if (string.IsNullOrWhiteSpace(nn) || nn.Contains("/") || nn.Contains("\\")) return;
        int i = r.FullPath.LastIndexOf('/');
        string np = (i < 0 ? "" : r.FullPath.Substring(0, i + 1)) + nn.Trim();
        BeginBusy("이름 바꾸는 중…");
        Thread t = new Thread(delegate()
        {
            RunResult rr = Seven.Run(job, "rn " + Seven.Q(workPath) + " " + Seven.Q(r.FullPath) + " " + Seven.Q(np) + Ops.PwArg(pwd), Progress, ProgressFile);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (rr.ExitCode > 1) UI.Info(this, "이름을 바꾸지 못했어요", Ops.ErrorSummary(rr)); else Reload();
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void Reload()
    {
        string keep = cwd;
        string path = archivePath;
        // 같은 파일을 다시 연 뒤 보던 폴더로 돌아간다
        BeginBusy("다시 읽는 중…");
        string pw = pwd;
        Thread t = new Thread(delegate()
        {
            string err; ArcInfo inf = new ArcInfo();
            List<ArcEntry> l = Ops.List(job, workPath, inf, ref pw, AskPwdUi, out err);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (l == null) { UI.Info(this, "다시 읽지 못했어요", err); return; }
                info = inf; entries = l; pwd = pw; ComputeTotals(); CheckBanner();
                cwd = keep; if (cwd.Length > 0 && !dirTotals.ContainsKey(cwd)) cwd = "";
                RefreshView(); UpdateState();
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoTest()
    {
        if (busy || !HasArchive) return;
        BeginBusy("검사하는 중…");
        Thread t = new Thread(delegate()
        {
            RunResult r = Seven.Run(job, "t " + Seven.Q(workPath) + Ops.PwArg(pwd) + " -mmt=on", Progress, ProgressFile);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (r.Cancelled) return;
                if (r.ExitCode == 0) UI.Info(this, "검사 결과", "이상이 없습니다. 모든 파일이 온전합니다.");
                else UI.Info(this, "검사 결과", "문제가 있습니다.\n\n" + Ops.ErrorSummary(r));
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoInfo()
    {
        if (!HasArchive) return;
        long tot = entries.Where(e => !e.IsDir).Sum(e => e.Size);
        long pk = 0; try { pk = new FileInfo(archivePath).Length; } catch { }
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("파일: " + archivePath);
        sb.AppendLine("형식: " + info.Get("Type") + (innerTar ? " → TAR" : ""));
        if (info.Get("Method").Length > 0) sb.AppendLine("방식: " + info.Get("Method"));
        if (info.Get("Solid").Length > 0) sb.AppendLine("솔리드: " + info.Get("Solid"));
        if (info.Get("Blocks").Length > 0) sb.AppendLine("블록: " + info.Get("Blocks"));
        if (info.Get("Multivolume").Length > 0) sb.AppendLine("분할 압축: " + info.Get("Multivolume"));
        sb.AppendLine("압축 파일 크기: " + Fmt.Size(pk));
        sb.AppendLine("풀면: " + Fmt.Size(tot) + (tot > 0 && pk > 0 ? "  (" + Math.Max(0, 100 - (int)(100.0 * pk / tot)) + "% 줄어듦)" : ""));
        sb.AppendLine("파일 " + entries.Count(e => !e.IsDir).ToString("N0") + "개 · 폴더 " + entries.Count(e => e.IsDir).ToString("N0") + "개");
        sb.AppendLine("암호: " + (entries.Any(e => e.Encrypted) ? "있음" : "없음"));
        if (info.Get("Comment").Length > 0) sb.AppendLine("주석: " + info.Get("Comment"));
        if (list.SelectedItems.Count == 1 && !((Row)list.SelectedItem).IsDir && ((Row)list.SelectedItem).E.Crc.Length > 0) sb.AppendLine("선택한 파일 CRC: " + ((Row)list.SelectedItem).E.Crc);
        sb.AppendLine("쓰기(추가·삭제): " + (CanWrite ? "가능" : "불가(읽기 전용 형식)"));
        UI.Info(this, "압축 파일 정보", sb.ToString());
    }

    // ───────── 열기(더블클릭) · 끌어놓기 ─────────
    void OpenRow(Row r)
    {
        if (busy) return;
        if (r.IsDir) { search.Text = ""; cwd = r.FullPath; RefreshView(); return; }
        BeginBusy("꺼내는 중…  " + r.Name);
        string tmp = Seven.TempDir("open" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Thread t = new Thread(delegate()
        {
            string err = Ops.Extract(job, workPath, entries, new List<ArcEntry> { r.E }, tmp, new ExtractOptions { Password = pwd, Overwrite = "a", SmartFolder = false }, Progress, ProgressFile, AskPwdUi);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { if (err != "취소했습니다.") UI.Info(this, "열지 못했어요", err); return; }
                string f = Path.Combine(tmp, r.FullPath.Replace('/', '\\'));
                if (!File.Exists(f)) return;
                if (Ops.LooksLikeArchive(f)) { OpenArchive(f, ""); return; }
                try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception ex) { UI.Info(this, "열 프로그램이 없어요", ex.Message); }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || busy) return;
        string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (files.Length == 0) return;
        bool arcLike = files.Length == 1 && File.Exists(files[0]) && Ops.LooksLikeArchive(files[0]);
        if (!HasArchive)
        {
            if (arcLike) OpenArchive(files[0], ""); else StartCreate(files.ToList());
            return;
        }
        // 이미 열려 있음: 새로 열기 / 추가 / 새 압축
        Window w = UI.Dialog(this, "어떻게 할까요?", 440);
        StackPanel sp = new StackPanel(); sp.Margin = new Thickness(18);
        sp.Children.Add(UI.Txt("끌어다 놓은 " + files.Length + "개를 어떻게 할까요?", 14, "Text", FontWeights.SemiBold));
        string choice = "";
        StackPanel bar = new StackPanel(); bar.Margin = new Thickness(0, 14, 0, 0);
        Action<string, string, string> mk = delegate(string txt, string style, string c)
        {
            Button b = UI.Btn(txt, style, delegate { choice = c; w.Close(); }); b.Margin = new Thickness(0, 0, 0, 8); bar.Children.Add(b);
        };
        if (arcLike) mk("이 압축 파일을 새로 열기", "Pri", "open");
        if (CanWrite) mk("지금 열린 압축 파일에 넣기", arcLike ? "Sec" : "Pri", "add");
        mk("새 압축 파일 만들기", "Sec", "new");
        mk("취소", "Sec", "");
        sp.Children.Add(bar); w.Content = sp; w.ShowDialog();
        if (choice == "open") OpenArchive(files[0], "");
        else if (choice == "add") AddItems(files.ToList());
        else if (choice == "new") StartCreate(files.ToList());
    }

    // 목록에서 탐색기로 끌어 꺼내기
    void OnListMove(object sender, MouseEventArgs e)
    {
        if (!dragArmed || e.LeftButton != MouseButtonState.Pressed || busy || list.SelectedItems.Count == 0) return;
        Point p = e.GetPosition(list);
        if (Math.Abs(p.X - dragStart.X) < 10 && Math.Abs(p.Y - dragStart.Y) < 10) return;
        dragArmed = false;
        List<ArcEntry> sel = SelEntries();
        long total = sel.Where(x => !x.IsDir).Sum(x => x.Size);
        if (total > 1024L * 1024 * 1024) { UI.Info(this, "끌어 꺼내기", "1GB 가 넘으면 「풀기」를 쓰세요."); return; }
        string tmp = Seven.TempDir("drag" + Guid.NewGuid().ToString("N").Substring(0, 6));
        Job j = new Job();
        Cursor = Cursors.Wait;
        string err = Ops.Extract(j, workPath, entries, sel, tmp, new ExtractOptions { Password = pwd, Overwrite = "a", SmartFolder = false }, null, null, AskPwdUi);
        Cursor = null;
        if (err != null) { UI.Info(this, "꺼내지 못했어요", err); return; }
        List<string> tops = new List<string>();
        foreach (Row r in SelRows())
        {
            string path = Path.Combine(tmp, r.FullPath.Replace('/', '\\'));
            if (File.Exists(path) || Directory.Exists(path)) tops.Add(path);
        }
        if (tops.Count == 0) return;
        DataObject d = new DataObject(DataFormats.FileDrop, tops.ToArray());
        DragDrop.DoDragDrop(list, d, DragDropEffects.Copy);
    }

    // ───────── 미리보기 ─────────
    void TogglePreview()
    {
        prevCol.Width = prevCol.Width.Value > 0 ? new GridLength(0) : new GridLength(310);
        if (prevCol.Width.Value > 0) UpdatePreview();
    }

    void UpdatePreview()
    {
        prevImg.Visibility = Visibility.Collapsed; prevText.Visibility = Visibility.Collapsed; prevImg.Source = null; prevText.Text = "";
        if (prevCol.Width.Value <= 0 || !HasArchive) return;
        if (list.SelectedItems.Count != 1) { prevInfo.Text = list.SelectedItems.Count > 1 ? list.SelectedItems.Count + "개 선택" : "파일을 고르면 여기에 미리 보입니다."; return; }
        Row r = (Row)list.SelectedItem;
        if (r.IsDir) { prevInfo.Text = "폴더  ·  " + r.SizeText; return; }
        string x = Path.GetExtension(r.Name).ToLowerInvariant();
        string[] img = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".tif", ".tiff", ".webp" };
        string[] txt = { ".txt", ".md", ".log", ".csv", ".json", ".xml", ".ini", ".cfg", ".yml", ".yaml", ".html", ".htm", ".css", ".js", ".ts", ".cs", ".py", ".java", ".c", ".cpp", ".h", ".sql", ".bat", ".ps1", ".sh", ".tsv", ".conf", ".properties" };
        prevInfo.Text = r.Name + "\n" + r.SizeText + (r.DateText.Length > 0 ? "  ·  " + r.DateText : "");
        bool isImg = img.Contains(x), isTxt = txt.Contains(x);
        if ((!isImg && !isTxt) || r.E.Size > 8L * 1024 * 1024 || r.E.Encrypted && pwd.Length == 0) return;
        string tmp = Seven.TempDir("prev" + Guid.NewGuid().ToString("N").Substring(0, 6));
        string arc = workPath; ArcEntry en = r.E; string pw = pwd;
        Thread t = new Thread(delegate()
        {
            RunResult rr = Seven.Run(new Job(), "x " + Seven.Q(arc) + " -o" + Seven.Q(tmp) + " -aoa" + Ops.PwArg(pw) + " " + Seven.Q(en.Path), null, null);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (list.SelectedItem != r) return;
                string f = Path.Combine(tmp, en.Path.Replace('/', '\\'));
                if (!File.Exists(f)) return;
                try
                {
                    if (isImg)
                    {
                        BitmapImage bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.DecodePixelWidth = 600; bi.EndInit();
                        prevImg.Source = bi; prevImg.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        byte[] b = File.ReadAllBytes(f);
                        string s = DecodeText(b);
                        prevText.Text = s.Length > 20000 ? s.Substring(0, 20000) + "\n…" : s; prevText.Visibility = Visibility.Visible;
                    }
                }
                catch { }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    static string DecodeText(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        try { return new UTF8Encoding(false, true).GetString(b); }
        catch { return Encoding.GetEncoding(949).GetString(b); }
    }

    // ───────── 키보드 ─────────
    void OnKey(object sender, KeyEventArgs e)
    {
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool typing = e.OriginalSource is TextBox || e.OriginalSource is PasswordBox;
        if (ctrl && e.Key == Key.O) { DoOpen(); e.Handled = true; }
        else if (ctrl && e.Key == Key.N) { DoNew(); e.Handled = true; }
        else if (ctrl && e.Key == Key.F) { search.Focus(); search.SelectAll(); e.Handled = true; }
        else if (e.Key == Key.Escape && busy && job != null) { job.Abort(); e.Handled = true; }
        else if (!typing && e.Key == Key.Delete) { DoDelete(); e.Handled = true; }
        else if (!typing && e.Key == Key.F2) { DoRename(); e.Handled = true; }
        else if (!typing && e.Key == Key.Back) { GoUp(); e.Handled = true; }
        else if (!typing && e.Key == Key.Enter && list.SelectedItem != null) { OpenRow((Row)list.SelectedItem); e.Handled = true; }
        else if (!typing && ctrl && e.Key == Key.A) { list.SelectAll(); e.Handled = true; }
    }
}
