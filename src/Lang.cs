// 화면 글자 한·영·중 바꾸기. 소스에는 한국어를 쓰고, 실행할 때 lang.tsv(실행 파일에 포함)로 영어·중국어로 바꿔 보여 준다.
// 윈도우 표시 언어를 따르고(자동), 설정에서 직접 고를 수도 있다. 파일 이름 · 사용자가 쓴 글은 건드리지 않는다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

public static class L
{
    public static string Lang = "ko";   // ko · en · zh
    static Dictionary<string, string> exact = new Dictionary<string, string>();
    static List<KeyValuePair<string, string>> frags = new List<KeyValuePair<string, string>>();
    static List<KeyValuePair<string, string>> afterDigit = new List<KeyValuePair<string, string>>();
    static Regex hangul = new Regex("[가-힣]");

    // setting: auto · ko · en · zh
    public static void Init(string setting)
    {
        string l = setting;
        string envLang = Environment.GetEnvironmentVariable("HU_LANG");   // 시험·강제용
        if (!string.IsNullOrEmpty(envLang)) l = envLang;
        if (string.IsNullOrEmpty(l) || l == "auto")
        {
            string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            l = c == "ko" ? "ko" : (c == "zh" ? "zh" : "en");
        }
        Lang = (l == "en" || l == "zh") ? l : "ko";
        if (Lang == "ko") return;
        int col = Lang == "en" ? 1 : 2;
        try
        {
            Assembly a = Assembly.GetExecutingAssembly();
            using (Stream s = a.GetManifestResourceStream("lang.tsv"))
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    string[] p = line.Split(new char[] { '§' });
                    if (p.Length < 3 || p[0].Length == 0) continue;
                    string k = Unesc(p[0]), v = Unesc(p[col]);
                    exact[k] = v;
                    if (k.Length <= 2 && k == k.Trim()) afterDigit.Add(new KeyValuePair<string, string>(k, v));
                    else if (FragOk(k)) frags.Add(new KeyValuePair<string, string>(k, v));
                }
            }
        }
        catch { }
        frags = frags.OrderByDescending(x => x.Key.Length).ToList();
    }

    static string Unesc(string s) { return s.Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\"); }

    // 짧은 낱말은 파일 이름을 망가뜨릴 수 있어 글 통째로 같을 때만 바꾼다
    static bool FragOk(string k)
    {
        if (k.Length >= 5 || k != k.Trim()) return true;
        char c = k[k.Length - 1];
        return !(char.IsLetterOrDigit(c) || (c >= '가' && c <= '힣'));
    }

    public static string T(string s)
    {
        if (Lang == "ko" || string.IsNullOrEmpty(s) || !hangul.IsMatch(s)) return s;
        string v;
        if (exact.TryGetValue(s, out v)) return v;
        string o = s;
        foreach (KeyValuePair<string, string> f in frags) if (o.Contains(f.Key)) o = o.Replace(f.Key, f.Value);
        if (hangul.IsMatch(o))
            foreach (KeyValuePair<string, string> f in afterDigit)
                o = Regex.Replace(o, "(?<=\\d)" + Regex.Escape(f.Key) + "(?![가-힣])", f.Value.Replace("$", "$$"));
        return o;
    }

    public static MessageBoxResult Show(string text, string caption, MessageBoxButton b, MessageBoxImage i)
    { return MessageBox.Show(T(text), T(caption), b, i); }
    public static MessageBoxResult Show(Window owner, string text, string caption, MessageBoxButton b, MessageBoxImage i)
    { return MessageBox.Show(owner, T(text), T(caption), b, i); }

    // 열려 있는 모든 창을 주기적으로 훑어 한국어 글자를 바꾼다(실행 중에 새로 생기는 글도 따라간다)
    public static void Start()
    {
        if (Lang == "ko" || Application.Current == null) return;
        DispatcherTimer t = new DispatcherTimer();
        t.Interval = TimeSpan.FromMilliseconds(250);
        t.Tick += delegate { try { foreach (Window w in Application.Current.Windows) Walk(w, 0); } catch { } };
        t.Start();
    }

    static void Tip(FrameworkElement fe)
    {
        string tip = fe.ToolTip as string;
        if (tip != null) { string n = T(tip); if (n != tip) fe.ToolTip = n; }
        if (fe.ContextMenu != null) Walk(fe.ContextMenu, 0);
    }

    static void Walk(DependencyObject o, int depth)
    {
        if (o == null || depth > 60) return;
        if (o is ListViewItem || o is ListBoxItem || o is TextBox || o is PasswordBox || o is ComboBoxItem) return;
        Window w = o as Window;
        if (w != null) { string n = T(w.Title); if (n != w.Title) w.Title = n; }
        TextBlock tb = o as TextBlock;
        if (tb != null)
        {
            if (tb.Inlines.Count <= 1) { string n = T(tb.Text); if (n != tb.Text) tb.Text = n; }
            else foreach (System.Windows.Documents.Inline inl in tb.Inlines.ToList())
            { System.Windows.Documents.Run r = inl as System.Windows.Documents.Run; if (r != null) { string n = T(r.Text); if (n != r.Text) r.Text = n; } }
        }
        TreeViewItem tvi = o as TreeViewItem;
        if (tvi != null)
        {
            string h = tvi.Header as string; string v;
            if (h != null && exact.TryGetValue(h, out v) && v != h) tvi.Header = v;
        }
        else
        {
            HeaderedItemsControl hic = o as HeaderedItemsControl;
            if (hic != null) { string h = hic.Header as string; if (h != null) { string n = T(h); if (n != h) hic.Header = n; } }
            ContentControl cc = o as ContentControl;
            if (cc != null) { string c = cc.Content as string; if (c != null) { string n = T(c); if (n != c) cc.Content = n; } }
        }
        FrameworkElement fe = o as FrameworkElement;
        if (fe != null) Tip(fe);
        if (o is ContextMenu || o is MenuItem)
        {
            foreach (object it in LogicalTreeHelper.GetChildren(o)) { DependencyObject d = it as DependencyObject; if (d != null) Walk(d, depth + 1); }
            return;
        }
        if (o is Visual || o is System.Windows.Media.Media3D.Visual3D)
        {
            int n = 0; try { n = VisualTreeHelper.GetChildrenCount(o); } catch { }
            for (int i = 0; i < n; i++) Walk(VisualTreeHelper.GetChild(o, i), depth + 1);
        }
    }
}
