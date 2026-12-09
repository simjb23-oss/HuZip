// HuZip 휴압축 2판 - 핵심(7-Zip 엔진 호출 · 설정 · 탐색기 연동)
// 원칙: 네트워크 코드 없음 · 엔진은 engine 폴더의 7-Zip(LGPL)을 그대로 호출
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

public class ArcEntry
{
    public string Path = "";
    public bool IsDir;
    public long Size;
    public long Packed;
    public DateTime? Modified;
    public bool Encrypted;
    public string Method = "";
    public string Crc = "";
    public string Attr = "";
}

public class ArcInfo
{
    public Dictionary<string, string> Props = new Dictionary<string, string>();
    public string Get(string k) { string v; return Props.TryGetValue(k, out v) ? v : ""; }
}

public class Job
{
    public volatile bool Cancel;
    public Process Proc;
    public void Abort()
    {
        Cancel = true;
        try { if (Proc != null && !Proc.HasExited) Proc.Kill(); } catch { }
    }
}

public class RunResult
{
    public int ExitCode;
    public string Output = "";
    public string Error = "";
    public bool Cancelled;
    public bool NeedPassword
    {
        get
        {
            string all = (Output + "\n" + Error).ToLowerInvariant();
            return all.Contains("wrong password") || all.Contains("enter password") || all.Contains("cannot open encrypted archive");
        }
    }
}

public static class Seven
{
    public static string AppDir
    {
        get { return System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
    }
    public static string Exe { get { return System.IO.Path.Combine(AppDir, "engine", "7z.exe"); } }
    public static bool Exists { get { return File.Exists(Exe) && File.Exists(System.IO.Path.Combine(AppDir, "engine", "7z.dll")); } }

    public static string Q(string s)
    {
        if (s == null) s = "";
        s = s.Replace("\"", "");
        if (s.EndsWith("\\")) s += "\\";
        return "\"" + s + "\"";
    }

    // 7z 를 돌린다. onPercent: 0~100, onFile: 지금 처리 중인 파일 이름
    public static RunResult Run(Job job, string args, Action<int> onPercent, Action<string> onFile)
    {
        RunResult res = new RunResult();
        ProcessStartInfo psi = new ProcessStartInfo(Exe, args + " -sccUTF-8 -scsUTF-8 -bsp1 -y");
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.RedirectStandardInput = true;
        psi.StandardOutputEncoding = new UTF8Encoding(false);
        psi.StandardErrorEncoding = new UTF8Encoding(false);
        psi.WorkingDirectory = System.IO.Path.Combine(AppDir, "engine");
        Process p;
        try { p = Process.Start(psi); }
        catch (Exception ex) { res.ExitCode = -1; res.Error = ex.Message; return res; }
        if (job != null) job.Proc = p;
        try { p.StandardInput.Close(); } catch { }
        StringBuilder err = new StringBuilder();
        Thread te = new Thread(delegate() { try { err.Append(p.StandardError.ReadToEnd()); } catch { } });
        te.IsBackground = true; te.Start();

        StringBuilder outSb = new StringBuilder();
        StringBuilder line = new StringBuilder();
        char[] buf = new char[4096];
        int n;
        Regex pct = new Regex(@"^\s*(\d{1,3})%\s*(?:\d+\s*[+\-]?\s*)?(.*)$");
        Action flush = delegate()
        {
            if (line.Length == 0) return;
            string s = line.ToString(); line.Length = 0;
            Match m = pct.Match(s);
            if (m.Success)
            {
                int v; if (int.TryParse(m.Groups[1].Value, out v) && onPercent != null) onPercent(Math.Min(100, v));
                string f = m.Groups[2].Value.Trim();
                if (f.Length > 0 && onFile != null) onFile(f);
            }
            else outSb.Append(s).Append('\n');
        };
        try
        {
            while ((n = p.StandardOutput.Read(buf, 0, buf.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    char c = buf[i];
                    if (c == '\r' || c == '\n') flush(); else line.Append(c);
                }
            }
            flush();
        }
        catch { }
        p.WaitForExit();
        te.Join(2000);
        res.ExitCode = p.ExitCode;
        res.Output = outSb.ToString();
        res.Error = err.ToString();
        res.Cancelled = job != null && job.Cancel;
        p.Dispose();
        return res;
    }

    public static string WriteList(IEnumerable<string> items)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HuZip_" + Process.GetCurrentProcess().Id);
        Directory.CreateDirectory(dir);
        string f = System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ".lst");
        File.WriteAllText(f, string.Join("\r\n", items.ToArray()), new UTF8Encoding(false));
        return f;
    }

    public static string TempDir(string sub)
    {
        string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HuZip_" + Process.GetCurrentProcess().Id, sub);
        Directory.CreateDirectory(d);
        return d;
    }

    public static void CleanTemp()
    {
        try { Directory.Delete(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HuZip_" + Process.GetCurrentProcess().Id), true); } catch { }
    }

    public static List<ArcEntry> ParseList(string output, ArcInfo info)
    {
        List<ArcEntry> list = new List<ArcEntry>();
        bool body = false;
        Dictionary<string, string> cur = new Dictionary<string, string>();
        Dictionary<string, string> head = new Dictionary<string, string>();
        Action commit = delegate()
        {
            if (!cur.ContainsKey("Path") && cur.ContainsKey("Size"))
            {
                // xz · bz2 처럼 이름이 없는 단일 스트림: 압축 파일 이름에서 확장자를 뗀 이름
                string hp = Get(head, "Path");
                string bn = System.IO.Path.GetFileName(hp.Replace('/', '\\'));
                string lo = bn.ToLowerInvariant();
                if (lo.EndsWith(".tbz2") || lo.EndsWith(".txz") || lo.EndsWith(".tgz")) bn = bn.Substring(0, bn.LastIndexOf('.')) + ".tar";
                else if (bn.LastIndexOf('.') > 0) bn = bn.Substring(0, bn.LastIndexOf('.'));
                if (bn.Length > 0) cur["Path"] = bn;
            }
            if (cur.ContainsKey("Path"))
            {
                ArcEntry e = new ArcEntry();
                e.Path = cur["Path"].Replace('\\', '/');
                string a = Get(cur, "Attributes");
                e.IsDir = Get(cur, "Folder") == "+" || a.StartsWith("D");
                long v;
                if (long.TryParse(Get(cur, "Size"), out v)) e.Size = v;
                if (long.TryParse(Get(cur, "Packed Size"), out v)) e.Packed = v;
                string md = Get(cur, "Modified");
                DateTime dt;
                if (md.Length >= 19 && DateTime.TryParse(md.Substring(0, 19), out dt)) e.Modified = dt;
                e.Encrypted = Get(cur, "Encrypted") == "+";
                e.Method = Get(cur, "Method");
                e.Crc = Get(cur, "CRC");
                e.Attr = a;
                if (e.Path.Length > 0) list.Add(e);
            }
            cur.Clear();
        };
        foreach (string raw in output.Split('\n'))
        {
            string ln = raw.TrimEnd('\r');
            if (!body)
            {
                if (ln.StartsWith("----------")) { body = true; continue; }
                int ix = ln.IndexOf(" = ");
                if (ix > 0 && !head.ContainsKey(ln.Substring(0, ix))) head[ln.Substring(0, ix)] = ln.Substring(ix + 3);
                if (ix > 0 && info != null && !info.Props.ContainsKey(ln.Substring(0, ix))) info.Props[ln.Substring(0, ix)] = ln.Substring(ix + 3);
                continue;
            }
            if (ln.Length == 0) { commit(); continue; }
            int k = ln.IndexOf(" = ");
            if (k > 0)
            {
                string key = ln.Substring(0, k);
                if (key == "Path" && cur.ContainsKey("Path")) commit();   // 빈 줄이 없어도 새 항목 시작
                cur[key] = ln.Substring(k + 3);
            }
        }
        commit();
        return list;
    }

    static string Get(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }
}

public static class Fmt
{
    public static string Size(long b)
    {
        if (b < 1024) return b + " B";
        double v = b; string[] u = { "KB", "MB", "GB", "TB" };
        int i = -1;
        while (v >= 1024 && i < 3) { v /= 1024; i++; }
        return v.ToString(v >= 100 ? "0" : "0.0") + " " + u[i];
    }
}

public class Settings
{
    static string file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HuZip", "settings.ini");
    Dictionary<string, string> d = new Dictionary<string, string>();
    public Settings()
    {
        try
        {
            foreach (string l in File.ReadAllLines(file, Encoding.UTF8))
            {
                int i = l.IndexOf('=');
                if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1);
            }
        }
        catch { }
    }
    public string Get(string k, string def) { string v; return d.TryGetValue(k, out v) ? v : def; }
    public bool Bool(string k, bool def) { return Get(k, def ? "1" : "0") == "1"; }
    public void Set(string k, string v)
    {
        d[k] = v;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllLines(file, d.Select(kv => kv.Key + "=" + kv.Value).ToArray(), Encoding.UTF8);
        }
        catch { }
    }
    public void Set(string k, bool v) { Set(k, v ? "1" : "0"); }
}

public static class ShellReg
{
    public static readonly string[] Exts = { ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".zst", ".iso", ".cab", ".wim", ".lzh", ".arj", ".z", ".lzma", ".cpio", ".rpm", ".deb", ".001" };
    const string ProgId = "HuZip.Archive";
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);

    static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

    static void Cmd(string key, string label, string args)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key))
        {
            k.SetValue("MUIVerb", L.T(label));
            k.SetValue("Icon", "\"" + Exe + "\",0");
        }
        using (RegistryKey c = Registry.CurrentUser.CreateSubKey(key + "\\command"))
            c.SetValue("", "\"" + Exe + "\" " + args);
    }

    public static void RegisterMenu()
    {
        string cls = @"Software\Classes\";
        Cmd(cls + @"*\shell\HuZip.Add", "휴압축으로 압축하기", "c \"%1\"");
        Cmd(cls + @"Directory\shell\HuZip.Add", "휴압축으로 압축하기", "c \"%1\"");
        foreach (string e in Exts)
        {
            Cmd(cls + @"SystemFileAssociations\" + e + @"\shell\HuZip.Extract", "휴압축: 폴더에 풀기", "x \"%1\"");
            Cmd(cls + @"SystemFileAssociations\" + e + @"\shell\HuZip.Here", "휴압축: 여기에 풀기", "xh \"%1\"");
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static void UnregisterMenu()
    {
        string cls = @"Software\Classes\";
        Del(cls + @"*\shell\HuZip.Add"); Del(cls + @"Directory\shell\HuZip.Add");
        foreach (string e in Exts)
        {
            Del(cls + @"SystemFileAssociations\" + e + @"\shell\HuZip.Extract");
            Del(cls + @"SystemFileAssociations\" + e + @"\shell\HuZip.Here");
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool MenuRegistered()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\*\shell\HuZip.Add")) return k != null;
    }

    public static void RegisterAssoc()
    {
        string cls = @"Software\Classes\";
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cls + ProgId)) k.SetValue("", "휴압축 압축 파일");
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cls + ProgId + @"\DefaultIcon")) k.SetValue("", "\"" + Exe + "\",0");
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cls + ProgId + @"\shell\open\command")) k.SetValue("", "\"" + Exe + "\" \"%1\"");
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\HuZip\Capabilities"))
        {
            k.SetValue("ApplicationName", "휴압축");
            k.SetValue("ApplicationDescription", "휴롬 사내용 압축 프로그램");
        }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\HuZip\Capabilities\FileAssociations"))
            foreach (string e in Exts) k.SetValue(e, ProgId);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            k.SetValue("HuZip", @"Software\HuZip\Capabilities");
        foreach (string e in Exts)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cls + e + @"\OpenWithProgids")) k.SetValue(ProgId, new byte[0], RegistryValueKind.None);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(cls + e)) k.SetValue("", ProgId);
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static void UnregisterAssoc()
    {
        string cls = @"Software\Classes\";
        foreach (string e in Exts)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(cls + e, true))
                    if (k != null && (k.GetValue("") as string) == ProgId) k.DeleteValue("");
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(cls + e + @"\OpenWithProgids", true))
                    if (k != null) k.DeleteValue(ProgId, false);
            }
            catch { }
        }
        Del(cls + ProgId); Del(@"Software\HuZip");
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true)) if (k != null) k.DeleteValue("HuZip", false); } catch { }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool AssocRegistered()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\HuZip\Capabilities")) return k != null;
    }

    static void Del(string key) { try { Registry.CurrentUser.DeleteSubKeyTree(key, false); } catch { } }

    public static void OpenDefaultAppsSettings()
    {
        try { Process.Start("ms-settings:defaultapps?registeredAppUser=HuZip"); }
        catch { try { Process.Start("ms-settings:defaultapps"); } catch { } }
    }

    // 탐색기가 파일마다 따로 프로그램을 띄우므로, 먼저 뜬 하나가 모아서 처리한다.
    public static List<string> Gather(string verb, string path)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HuZipQ_" + verb);
        Directory.CreateDirectory(dir);
        File.WriteAllText(System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ".q"), path, new UTF8Encoding(false));
        bool created;
        Mutex m = new Mutex(true, "Local\\HuZipGather_" + verb, out created);
        if (!created) { m.Dispose(); return null; }
        Thread.Sleep(900);
        List<string> res = new List<string>();
        foreach (string f in Directory.GetFiles(dir, "*.q"))
        {
            try { res.Add(File.ReadAllText(f, Encoding.UTF8)); File.Delete(f); } catch { }
        }
        m.ReleaseMutex(); m.Dispose();
        return res.Distinct().OrderBy(s => s).ToList();
    }

    public static string FindDefender()
    {
        string p = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        if (File.Exists(p)) return p;
        try
        {
            string plat = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender", "Platform");
            foreach (string d in Directory.GetDirectories(plat).OrderByDescending(s => s))
            {
                string q = System.IO.Path.Combine(d, "MpCmdRun.exe");
                if (File.Exists(q)) return q;
            }
        }
        catch { }
        return null;
    }

    // 0 = 안전, 1 = 위협 발견, -1 = 검사 못 함
    public static int DefenderScan(string path, Job job)
    {
        string exe = FindDefender();
        if (exe == null) return -1;
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, "-Scan -ScanType 3 -DisableRemediation -File " + Seven.Q(path));
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            Process p = Process.Start(psi);
            if (job != null) job.Proc = p;
            p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(180000)) { try { p.Kill(); } catch { } return -1; }
            return p.ExitCode == 0 ? 0 : (p.ExitCode == 2 ? 1 : -1);
        }
        catch { return -1; }
    }
}
