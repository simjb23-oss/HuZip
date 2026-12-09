// HuZip 휴압축 2판 - 대화상자(새 압축 · 풀기 · 설정 · 진행)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WF = System.Windows.Forms;

public static class Dlg
{
    public static string PickFolder(string start)
    {
        using (WF.FolderBrowserDialog d = new WF.FolderBrowserDialog())
        {
            d.Description = L.T("폴더를 고르세요");
            if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) d.SelectedPath = start;
            return d.ShowDialog() == WF.DialogResult.OK ? d.SelectedPath : null;
        }
    }

    static TextBlock Label(string t)
    {
        TextBlock l = UI.Txt(t, 12, "Sub", FontWeights.SemiBold);
        l.Margin = new Thickness(0, 0, 0, 6);
        return l;
    }

    // ───────── 새 압축 ─────────
    public static CreateOptions Create(Window owner, List<string> items, Settings st)
    {
        CreateOptions o = new CreateOptions();
        o.Items.AddRange(items);
        o.Format = st.Get("fmt", "zip");
        int lv; o.Level = int.TryParse(st.Get("lvl", "5"), out lv) ? lv : 5;

        Window w = UI.Dialog(owner, "새 압축 만들기", 560);
        StackPanel root = new StackPanel(); root.Margin = new Thickness(18);
        ScrollViewer sv = new ScrollViewer(); sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; sv.MaxHeight = 640; sv.Content = root;

        TextBlock head = UI.Txt("새 압축 만들기", 19, "Text", FontWeights.Bold); head.Margin = new Thickness(0, 0, 0, 12);
        root.Children.Add(head);

        // 대상 목록
        TextBlock itemsTxt = UI.Txt("", 12.5, "Text", null);
        Action refreshItems = delegate()
        {
            string names = string.Join(", ", o.Items.Take(3).Select(p => Path.GetFileName(p.TrimEnd('\\'))).ToArray());
            itemsTxt.Text = o.Items.Count + "개 항목  ·  " + names + (o.Items.Count > 3 ? " 외" : "");
        };
        refreshItems();
        StackPanel itemBar = UI.Row(
            UI.Btn("파일 추가", "Sec", delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Multiselect = true;
                if (d.ShowDialog() == true) { o.Items.AddRange(d.FileNames.Where(f => !o.Items.Contains(f))); refreshItems(); }
            }),
            UI.Btn("폴더 추가", "Sec", delegate
            {
                string f = PickFolder(null); if (f != null && !o.Items.Contains(f)) { o.Items.Add(f); refreshItems(); }
            }),
            UI.Btn("비우기", "Sec", delegate { o.Items.Clear(); refreshItems(); }));
        ((Button)itemBar.Children[0]).Margin = new Thickness(0);
        StackPanel itemPanel = new StackPanel();
        itemPanel.Children.Add(Label("압축할 것")); itemPanel.Children.Add(itemsTxt);
        itemBar.Margin = new Thickness(0, 10, 0, 0); itemPanel.Children.Add(itemBar);
        root.Children.Add(UI.Card(itemPanel));

        // 형식
        TextBox outBox = new TextBox();
        Action<bool> refreshOut = null;
        CheckBox sfxChk = new CheckBox(); sfxChk.Content = "자동 풀기 EXE로 만들기 (받는 사람이 프로그램 없이 실행해 풀기, 7z)";
        sfxChk.IsEnabled = o.Format == "7z";
        string[] fl = { "ZIP", "7z", "TAR", "TAR.GZ", "TAR.BZ2", "TAR.XZ", "WIM" };
        string[] fv = { "zip", "7z", "tar", "tgz", "tbz2", "txz", "wim" };
        int fsel = Array.IndexOf(fv, o.Format); if (fsel < 0) fsel = 0;
        StackPanel fmtPanel = new StackPanel();
        fmtPanel.Children.Add(Label("형식"));
        // 암호 칸은 아래에서 만들어 참조해야 하므로 먼저 선언
        PasswordBox pw1 = new PasswordBox(), pw2 = new PasswordBox();
        CheckBox encNames = new CheckBox(); encNames.Content = "파일 이름까지 암호로 숨기기 (7z)";
        StackPanel zipEncRow = new StackPanel();
        string zipEnc = "aes";
        zipEncRow.Children.Add(UI.Chips("zenc", new string[] { "AES-256 (안전, 권장)", "ZipCrypto (윈도우 탐색기 호환, 약함)" }, new string[] { "aes", "zc" }, 0, v => zipEnc = v));
        StackPanel splitPanel = new StackPanel();
        Action syncFmt = delegate()
        {
            bool is7 = o.Format == "7z", isz = o.Format == "zip";
            sfxChk.IsEnabled = is7; if (!is7) sfxChk.IsChecked = false;
            encNames.IsEnabled = is7; if (!is7) encNames.IsChecked = false;
            zipEncRow.Visibility = isz ? Visibility.Visible : Visibility.Collapsed;
            bool pwOk = is7 || isz;
            pw1.IsEnabled = pwOk; pw2.IsEnabled = pwOk;
            if (!pwOk) { pw1.Password = ""; pw2.Password = ""; }
            splitPanel.IsEnabled = is7 || isz;
        };
        fmtPanel.Children.Add(UI.Chips("fmt", fl, fv, fsel, delegate(string v)
        {
            o.Format = v; syncFmt();
            if (refreshOut != null) refreshOut(true);
        }));
        fmtPanel.Children.Add(sfxChk);
        root.Children.Add(UI.Card(fmtPanel));

        // 압축 정도
        StackPanel lvPanel = new StackPanel();
        lvPanel.Children.Add(Label("압축 정도"));
        string[] ll = { "저장만", "빠름", "보통", "높음", "최대" };
        string[] lvv = { "0", "1", "5", "7", "9" };
        int lsel = Array.IndexOf(lvv, o.Level.ToString()); if (lsel < 0) lsel = 2;
        lvPanel.Children.Add(UI.Chips("lvl", ll, lvv, lsel, v => o.Level = int.Parse(v)));
        root.Children.Add(UI.Card(lvPanel));

        // 암호
        StackPanel pwPanel = new StackPanel();
        pwPanel.Children.Add(Label("암호 (ZIP · 7z)"));
        Grid pg = new Grid(); pg.ColumnDefinitions.Add(new ColumnDefinition()); pg.ColumnDefinitions.Add(new ColumnDefinition());
        pw2.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(pw2, 1); pg.Children.Add(pw1); pg.Children.Add(pw2);
        pwPanel.Children.Add(pg);
        pwPanel.Children.Add(UI.Txt("왼쪽에 암호, 오른쪽에 한 번 더 입력합니다. 비워 두면 암호 없이 만듭니다. 잃어버리면 복구할 수 없어요.", 11.5, "Sub", null));
        zipEncRow.Margin = new Thickness(0, 8, 0, 0); pwPanel.Children.Add(zipEncRow);
        pwPanel.Children.Add(encNames);
        root.Children.Add(UI.Card(pwPanel));

        // 분할 · 제외
        splitPanel.Children.Add(Label("나누어 저장 (메일 첨부 · USB용)"));
        splitPanel.Children.Add(UI.Chips("split", new string[] { "나누지 않음", "10 MB", "25 MB", "100 MB", "700 MB (CD)", "4 GB (FAT32)" }, new string[] { "0", "10", "25", "100", "700", "4000" }, 0, v => o.SplitMB = int.Parse(v)));
        splitPanel.Children.Add(Label("사진 크기 줄여서 묶기 (JPG · PNG, 원본은 그대로)"));
        splitPanel.Children.Add(UI.Chips("shrink", new string[] { "줄이지 않음", "긴 변 2560", "1920", "1280", "800" }, new string[] { "0", "2560", "1920", "1280", "800" }, 0, v => o.ShrinkPx = int.Parse(v)));
        TextBox exBox = new TextBox(); exBox.ToolTip = "예: *.tmp *.log node_modules";
        StackPanel exPanel = new StackPanel();
        exPanel.Children.Add(splitPanel);
        TextBlock exl = Label("뺄 파일 (공백으로 구분, 예: *.tmp *.log)"); exl.Margin = new Thickness(0, 6, 0, 6);
        exPanel.Children.Add(exl); exPanel.Children.Add(exBox);
        root.Children.Add(UI.Card(exPanel));

        // 저장 위치
        StackPanel outPanel = new StackPanel();
        outPanel.Children.Add(Label("저장할 곳과 이름"));
        Grid og = new Grid(); og.ColumnDefinitions.Add(new ColumnDefinition()); og.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Button browse = UI.Btn("찾아보기", "Sec", delegate
        {
            Microsoft.Win32.SaveFileDialog sd = new Microsoft.Win32.SaveFileDialog();
            sd.FileName = Path.GetFileName(outBox.Text); sd.InitialDirectory = Path.GetDirectoryName(outBox.Text);
            if (sd.ShowDialog() == true) outBox.Text = sd.FileName;
        });
        Grid.SetColumn(browse, 1); og.Children.Add(outBox); og.Children.Add(browse);
        outPanel.Children.Add(og);
        root.Children.Add(UI.Card(outPanel));
        refreshOut = delegate(bool fromFormat)
        {
            if (o.Items.Count == 0) return;
            string cur = outBox.Text;
            string dflt = Ops.DefaultOutName(o.Items, o.Format, sfxChk.IsChecked == true);
            if (string.IsNullOrEmpty(cur)) { outBox.Text = dflt; return; }
            string dir = Path.GetDirectoryName(cur);
            string name = Path.GetFileName(cur);
            // 확장자만 바꿔 준다
            foreach (string e in new string[] { ".tar.gz", ".tar.bz2", ".tar.xz", ".zip", ".7z", ".tar", ".wim", ".exe" })
                if (name.ToLowerInvariant().EndsWith(e)) { name = name.Substring(0, name.Length - e.Length); break; }
            outBox.Text = Path.Combine(dir, name + CreateOptions.Ext(o.Format, sfxChk.IsChecked == true));
        };
        sfxChk.Click += delegate { refreshOut(true); };
        refreshOut(false);
        syncFmt();

        bool ok = false;
        TextBlock err = UI.Txt("", 12, "Warn", null); err.Margin = new Thickness(0, 0, 0, 8);
        root.Children.Add(err);
        Button go = UI.Btn("압축하기", "Pri", null);
        go.Click += delegate
        {
            if (o.Items.Count == 0) { err.Text = "압축할 파일을 넣어 주세요."; return; }
            if (pw1.Password != pw2.Password) { err.Text = "암호 두 칸이 서로 다릅니다."; return; }
            if (outBox.Text.Trim().Length == 0) { err.Text = "저장할 이름을 적어 주세요."; return; }
            if (o.Format == "zip" && pw1.Password.Any(c => c > 127)) { err.Text = "ZIP 암호에는 한글을 쓸 수 없어요(영문·숫자·기호만). 한글 암호는 7z 형식으로."; return; }
            o.Password = pw1.Password; o.EncryptNames = encNames.IsChecked == true && !string.IsNullOrEmpty(o.Password);
            o.Out = outBox.Text.Trim();
            st.Set("fmt", o.Format); st.Set("lvl", o.Level.ToString());
            ok = true; w.Close();
        };
        StackPanel bar = UI.Row(UI.Btn("취소", "Sec", delegate { w.Close(); }), go);
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        root.Children.Add(bar);
        w.Content = sv;
        w.ShowDialog();
        return ok ? o : null;
    }

    // ───────── 풀기 ─────────
    static void LoadFolderNode(TreeViewItem t)
    {
        if (t.Items.Count != 1 || !(t.Items[0] is string)) return;
        t.Items.Clear();
        try
        {
            foreach (string d in Directory.GetDirectories((string)t.Tag).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                try { if ((File.GetAttributes(d) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                t.Items.Add(FolderNode(Path.GetFileName(d), d));
            }
        }
        catch { }
    }

    static TreeViewItem FolderNode(string label, string path)
    {
        TreeViewItem t = new TreeViewItem(); t.Header = label; t.Tag = path; t.Items.Add("…");
        t.Expanded += delegate { LoadFolderNode(t); };
        return t;
    }

    static TreeViewItem FindChild(TreeViewItem t, string path)
    {
        foreach (object o in t.Items)
        {
            TreeViewItem c = o as TreeViewItem;
            if (c != null && string.Equals((string)c.Tag, path, StringComparison.OrdinalIgnoreCase)) return c;
        }
        return null;
    }

    // 폴더 트리에서 path 를 찾아 펼치고 고른다
    static void SelectFolder(TreeView tree, string path)
    {
        try
        {
            string full = Path.GetFullPath(path).TrimEnd('\\');
            string rootName = Path.GetPathRoot(Path.GetFullPath(path)).TrimEnd('\\');
            TreeViewItem cur = null;
            foreach (object o in tree.Items)
            {
                TreeViewItem r = o as TreeViewItem;
                if (r != null && string.Equals(((string)r.Tag).TrimEnd('\\'), rootName, StringComparison.OrdinalIgnoreCase)) cur = r;
            }
            if (cur == null) return;
            string acc = rootName;
            foreach (string part in full.Substring(rootName.Length).Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                LoadFolderNode(cur); cur.IsExpanded = true;
                acc = acc + "\\" + part;
                TreeViewItem next = FindChild(cur, acc);
                if (next == null) break;
                cur = next;
            }
            cur.IsSelected = true; cur.BringIntoView();
        }
        catch { }
    }

    public static string Extract(Window owner, string archive, bool selection, string startDir, ExtractOptions o, Settings st, string knownPwd)
    {
        bool remember = st.Bool("ex.remember", false);
        if (remember)
        {
            o.NameFolder = st.Bool("ex.name", false); o.DeleteAfter = st.Bool("ex.del", false);
            string saved = st.Get("ex.dest", ""); if (saved.Length > 0 && Directory.Exists(saved)) startDir = saved;
        }
        Window w = UI.Dialog(owner, "압축 풀 폴더 선택", 600);
        StackPanel root = new StackPanel(); root.Margin = new Thickness(18);
        TextBlock head = UI.Txt("압축 풀 폴더 선택", 19, "Text", FontWeights.Bold); head.Margin = new Thickness(0, 0, 0, 4);
        root.Children.Add(head);
        TextBlock sub = UI.Txt(Path.GetFileName(archive) + (selection ? "  ·  선택한 항목만" : "  ·  전체 파일"), 12, "Sub", null); sub.Margin = new Thickness(0, 0, 0, 12);
        root.Children.Add(sub);

        TextBox dest = new TextBox(); dest.Text = startDir;
        Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Button br = UI.Btn("찾아보기", "Sec", delegate { string f = PickFolder(dest.Text); if (f != null) dest.Text = f; });
        Grid.SetColumn(br, 1); g.Children.Add(dest); g.Children.Add(br);
        StackPanel p1 = new StackPanel(); p1.Children.Add(Label("대상 폴더")); p1.Children.Add(g);

        TreeView tree = new TreeView(); tree.Height = 190; tree.Margin = new Thickness(0, 8, 0, 0);
        string[] quickNames = { "바탕 화면", "문서", "다운로드" };
        string[] quickPaths = { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads") };
        for (int i = 0; i < quickNames.Length; i++) if (Directory.Exists(quickPaths[i])) tree.Items.Add(FolderNode(quickNames[i], quickPaths[i]));
        foreach (DriveInfo di in DriveInfo.GetDrives())
        {
            try { if (di.IsReady && di.DriveType != DriveType.CDRom) tree.Items.Add(FolderNode(di.Name.TrimEnd('\\') + "  (" + (string.IsNullOrEmpty(di.VolumeLabel) ? "로컬 디스크" : di.VolumeLabel) + ")", di.Name)); } catch { }
        }
        bool fromTree = false;
        tree.SelectedItemChanged += delegate
        {
            TreeViewItem t = tree.SelectedItem as TreeViewItem;
            if (t != null) { fromTree = true; dest.Text = (string)t.Tag; fromTree = false; }
        };
        dest.LostFocus += delegate { if (!fromTree && Directory.Exists(dest.Text.Trim())) SelectFolder(tree, dest.Text.Trim()); };
        p1.Children.Add(tree);

        Button nf = UI.Btn("새 폴더", "Sec", delegate
        {
            string baseDir = dest.Text.Trim();
            if (!Directory.Exists(baseDir)) { UI.Info(w, "새 폴더", "먼저 폴더를 골라 주세요."); return; }
            string nm = UI.Prompt(w, "새 폴더", "만들 폴더 이름 (" + baseDir + " 아래)", false);
            if (string.IsNullOrWhiteSpace(nm)) return;
            if (nm.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { UI.Info(w, "새 폴더", "이름에 쓸 수 없는 글자가 있습니다."); return; }
            string np = Path.Combine(baseDir, nm.Trim());
            try { Directory.CreateDirectory(np); } catch (Exception ex) { UI.Info(w, "새 폴더", "만들 수 없습니다: " + ex.Message); return; }
            TreeViewItem sel = tree.SelectedItem as TreeViewItem;
            if (sel != null) { sel.Items.Clear(); sel.Items.Add("…"); LoadFolderNode(sel); sel.IsExpanded = true; }
            SelectFolder(tree, np);
        });
        nf.Margin = new Thickness(0, 8, 0, 0); nf.HorizontalAlignment = HorizontalAlignment.Left;
        p1.Children.Add(nf);

        CheckBox nameF = new CheckBox(); nameF.Content = "대상 폴더의 하위에 「" + Ops.BaseName(archive) + "」 폴더를 만들어 풀기"; nameF.IsChecked = o.NameFolder; nameF.Margin = new Thickness(0, 10, 0, 0);
        CheckBox smart = new CheckBox(); smart.Content = "알아서 폴더 만들기 (여러 파일이면 압축 이름의 새 폴더에)"; smart.IsChecked = o.SmartFolder; smart.Margin = new Thickness(0, 6, 0, 0);
        smart.IsEnabled = !selection && nameF.IsChecked != true;
        nameF.Click += delegate { smart.IsEnabled = !selection && nameF.IsChecked != true; };
        CheckBox del = new CheckBox(); del.Content = "전체 풀기에 성공하면 압축 파일 삭제 (휴지통으로)"; del.IsChecked = o.DeleteAfter; del.Margin = new Thickness(0, 6, 0, 0);
        del.IsEnabled = !selection;
        CheckBox rem = new CheckBox(); rem.Content = "설정 기억"; rem.IsChecked = remember; rem.Margin = new Thickness(0, 6, 0, 0);
        p1.Children.Add(nameF); p1.Children.Add(smart); p1.Children.Add(del); p1.Children.Add(rem);
        root.Children.Add(UI.Card(p1));

        StackPanel p2 = new StackPanel(); p2.Children.Add(Label("같은 이름의 파일이 있으면"));
        string ow = "u";
        p2.Children.Add(UI.Chips("ow", new string[] { "새 이름으로 (안전)", "덮어쓰기", "건너뛰기", "기존 파일 이름 바꾸기" }, new string[] { "u", "a", "s", "t" }, 0, v => ow = v));
        root.Children.Add(UI.Card(p2));

        StackPanel p3 = new StackPanel(); p3.Children.Add(Label("암호 (필요할 때만)"));
        PasswordBox pb = new PasswordBox(); pb.Password = knownPwd ?? "";
        p3.Children.Add(pb);
        CheckBox open = new CheckBox(); open.Content = "다 풀면 폴더 열기"; open.IsChecked = o.OpenAfter; open.Margin = new Thickness(0, 10, 0, 0);
        CheckBox scan = new CheckBox(); scan.Content = "다 풀고 Windows Defender 로 검사 (보안)"; scan.IsChecked = st.Bool("scan", false);
        scan.IsEnabled = ShellReg.FindDefender() != null;
        p3.Children.Add(open); p3.Children.Add(scan);
        root.Children.Add(UI.Card(p3));

        string result = null;
        Button go = UI.Btn("확인", "Pri", null);
        go.Click += delegate
        {
            if (dest.Text.Trim().Length == 0) return;
            o.Overwrite = ow; o.SmartFolder = smart.IsChecked == true; o.OpenAfter = open.IsChecked == true; o.Scan = scan.IsChecked == true;
            o.NameFolder = nameF.IsChecked == true; o.DeleteAfter = del.IsChecked == true && !selection;
            o.Password = pb.Password; st.Set("scan", o.Scan);
            st.Set("ex.remember", rem.IsChecked == true);
            if (rem.IsChecked == true) { st.Set("ex.name", o.NameFolder); st.Set("ex.del", o.DeleteAfter); st.Set("ex.dest", dest.Text.Trim()); }
            result = dest.Text.Trim(); w.Close();
        };
        StackPanel bar = UI.Row(UI.Btn("취소", "Sec", delegate { w.Close(); }), go);
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        root.Children.Add(bar);
        ScrollViewer sv = new ScrollViewer(); sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; sv.Content = root;
        w.Content = sv; w.MaxHeight = SystemParameters.WorkArea.Height - 40;
        w.Loaded += delegate { SelectFolder(tree, startDir); };
        w.ShowDialog();
        return result;
    }

    // ───────── 설정 ─────────
    public static void SettingsDialog(Window owner, Settings st, Action<bool> themeChanged)
    {
        Window w = UI.Dialog(owner, "설정", 520);
        StackPanel root = new StackPanel(); root.Margin = new Thickness(18);
        TextBlock head = UI.Txt("설정", 19, "Text", FontWeights.Bold); head.Margin = new Thickness(0, 0, 0, 12);
        root.Children.Add(head);

        StackPanel a = new StackPanel(); a.Children.Add(Label("화면"));
        CheckBox dark = new CheckBox(); dark.Content = "어두운 화면"; dark.IsChecked = st.Bool("dark", false);
        dark.Click += delegate { st.Set("dark", dark.IsChecked == true); themeChanged(dark.IsChecked == true); };
        a.Children.Add(dark);
        a.Children.Add(Label("언어 / Language"));
        a.Children.Add(UI.Chips("lang", new string[] { "자동", "한국어", "English", "中文" }, new string[] { "auto", "ko", "en", "zh" },
            Array.IndexOf(new string[] { "auto", "ko", "en", "zh" }, st.Get("lang", "auto")) < 0 ? 0 : Array.IndexOf(new string[] { "auto", "ko", "en", "zh" }, st.Get("lang", "auto")),
            delegate(string v) { if (st.Get("lang", "auto") != v) { st.Set("lang", v); UI.Info(w, "언어", "언어를 바꾸면 휴압축을 다시 열 때 적용됩니다."); } }));
        root.Children.Add(UI.Card(a));

        StackPanel b = new StackPanel(); b.Children.Add(Label("기본 프로그램 · 탐색기"));
        TextBlock stat = UI.Txt("", 12, "Sub", null); stat.Margin = new Thickness(0, 0, 0, 8);
        Action refresh = delegate()
        {
            stat.Text = "기본 프로그램 등록: " + (ShellReg.AssocRegistered() ? "됨" : "안 됨") + "   ·   오른쪽 클릭 메뉴: " + (ShellReg.MenuRegistered() ? "됨" : "안 됨");
        };
        refresh();
        b.Children.Add(stat);
        WrapPanel bw = new WrapPanel();
        Button b1 = UI.Btn("휴압축을 기본 프로그램으로", "Pri", delegate
        {
            ShellReg.RegisterAssoc(); refresh();
            ShellReg.OpenDefaultAppsSettings();
            UI.Info(w, "기본 프로그램", "휴압축을 압축 파일 열기 프로그램으로 등록했습니다.\n\nWindows 설정 창이 열리면 .zip · .7z 등 형식에서 「휴압축」을 골라 주세요. 윈도우 정책상 마지막 선택은 사용자가 직접 눌러야 합니다.");
        });
        b1.Margin = new Thickness(0, 0, 8, 8);
        Button b2 = UI.Btn("등록 해제", "Sec", delegate { ShellReg.UnregisterAssoc(); refresh(); }); b2.Margin = new Thickness(0, 0, 8, 8);
        Button b3 = UI.Btn("오른쪽 클릭 메뉴 넣기", "Sec", delegate { ShellReg.RegisterMenu(); refresh(); UI.Info(w, "오른쪽 클릭 메뉴", "넣었습니다. 윈도우 11에서는 「더 많은 옵션 표시」(Shift+F10) 안에 보입니다."); });
        b3.Margin = new Thickness(0, 0, 8, 8);
        Button b4 = UI.Btn("메뉴 빼기", "Sec", delegate { ShellReg.UnregisterMenu(); refresh(); }); b4.Margin = new Thickness(0, 0, 8, 8);
        bw.Children.Add(b1); bw.Children.Add(b2); bw.Children.Add(b3); bw.Children.Add(b4);
        b.Children.Add(bw);
        b.Children.Add(UI.Txt("관리자 권한이 필요 없고, 이 사용자 계정에만 적용됩니다.", 11.5, "Sub", null));
        root.Children.Add(UI.Card(b));

        StackPanel c = new StackPanel(); c.Children.Add(Label("정보"));
        string ver = "";
        try { ver = FileVersionInfo.GetVersionInfo(Seven.Exe).ProductVersion; } catch { }
        c.Children.Add(UI.Txt("휴압축 HuZip 2.0  ·  압축 엔진: 7-Zip " + ver + " (GNU LGPL, engine\\License.txt)\n읽기: 7z ZIP RAR RAR5 TAR GZ BZ2 XZ ZSTD ISO CAB WIM ARJ LZH CPIO RPM DEB DMG VHD 외 70여 형식\n쓰기: ZIP 7z TAR TAR.GZ TAR.BZ2 TAR.XZ WIM, 자동 풀기 EXE\n네트워크 코드가 없으며 설정은 %APPDATA%\\HuZip 에만 저장됩니다.", 12, "Text", null));
        root.Children.Add(UI.Card(c));

        StackPanel bar = UI.Row(UI.Btn("닫기", "Pri", delegate { w.Close(); }));
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        root.Children.Add(bar);
        w.Content = root;
        w.ShowDialog();
    }
}

// 탐색기 메뉴 모드에서 쓰는 작은 진행 창
public class ProgressWindow : Window
{
    TextBlock title, fileTxt, pctTxt;
    ProgressBar bar = new ProgressBar();
    public Job Job = new Job();
    public ProgressWindow(string head)
    {
        Width = 460; Height = 190; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "휴압축"; FontFamily = new FontFamily("Malgun Gothic"); Topmost = true;
        SetResourceReference(BackgroundProperty, "Bg");
        StackPanel sp = new StackPanel(); sp.Margin = new Thickness(22);
        title = UI.Txt(head, 16, "Text", FontWeights.Bold);
        fileTxt = UI.Txt("준비 중…", 12, "Sub", null); fileTxt.TextTrimming = TextTrimming.CharacterEllipsis; fileTxt.TextWrapping = TextWrapping.NoWrap; fileTxt.Margin = new Thickness(0, 6, 0, 12);
        bar.Maximum = 100;
        pctTxt = UI.Txt("0%", 12, "Sub", null); pctTxt.Margin = new Thickness(0, 8, 0, 0);
        Button cancel = UI.Btn("취소", "Sec", delegate { Job.Abort(); });
        cancel.HorizontalAlignment = HorizontalAlignment.Right; cancel.Margin = new Thickness(0, 6, 0, 0);
        Grid g = new Grid(); g.Children.Add(pctTxt); g.Children.Add(cancel);
        sp.Children.Add(title); sp.Children.Add(fileTxt); sp.Children.Add(bar); sp.Children.Add(g);
        Content = sp;
        Closing += delegate { Job.Cancel = true; };
    }
    public void Report(int p, string f)
    {
        Dispatcher.BeginInvoke(new Action(delegate
        {
            if (p >= 0) { bar.Value = p; pctTxt.Text = p + "%"; }
            if (f != null) fileTxt.Text = f;
        }));
    }
    public void Say(string t) { Dispatcher.BeginInvoke(new Action(delegate { fileTxt.Text = t; })); }
}
