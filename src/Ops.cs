// HuZip 휴압축 2판 - 작업 로직(만들기 · 풀기 · 목록 · 안전 점검). 화면과 분리되어 있어 탐색기 메뉴 모드도 같이 쓴다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

public class CreateOptions
{
    public List<string> Items = new List<string>();
    public string Format = "zip";   // zip 7z tar tgz tbz2 txz wim
    public int Level = 5;           // 0 저장 1 빠름 3 5 보통 7 높음 9 최대
    public string Password = "";
    public bool EncryptNames;       // 7z 만
    public bool ZipCrypto;          // zip 암호: false=AES-256
    public int SplitMB;             // 0=분할 안 함
    public bool Sfx;                // 자동 풀기 exe(7z)
    public int ShrinkPx;            // 사진 긴 변을 이 크기로 줄여서 묶음(0=그대로)
    public string Exclude = "";
    public string Out = "";
    public string Result = "";

    public static string Ext(string fmt, bool sfx)
    {
        switch (fmt)
        {
            case "7z": return sfx ? ".exe" : ".7z";
            case "tar": return ".tar";
            case "tgz": return ".tar.gz";
            case "tbz2": return ".tar.bz2";
            case "txz": return ".tar.xz";
            case "wim": return ".wim";
            default: return ".zip";
        }
    }
}

public class ExtractOptions
{
    public string Password = "";
    public string Overwrite = "u";  // a 덮어쓰기 · s 건너뛰기 · u 새 이름 · t 기존 파일 이름 바꾸기
    public bool SmartFolder = true;
    public bool OpenAfter = true;
    public bool Scan;
    public string ScanNote = "";
    public string FinalDir = "";
    public bool NameFolder;   // 풀 곳 아래에 「압축 파일 이름」 폴더를 만들어 푼다
    public bool DeleteAfter;  // 전체 풀기에 성공하면 압축 파일을 휴지통으로
}

public static class Ops
{
    public static readonly string[] ArcExts = { ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".zst", ".iso", ".cab", ".wim", ".lzh", ".arj", ".z", ".lzma", ".cpio", ".rpm", ".deb", ".001", ".jar", ".apk", ".war", ".vhd", ".vhdx", ".img", ".msi", ".chm", ".dmg", ".squashfs", ".lz4", ".zipx", ".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst" };
    public static readonly string[] Writable = { "7z", "zip", "tar", "wim" };

    public static bool LooksLikeArchive(string path)
    {
        string p = path.ToLowerInvariant();
        foreach (string e in ArcExts) if (p.EndsWith(e)) return true;
        return false;
    }

    public static string PwArg(string pwd)
    {
        return string.IsNullOrEmpty(pwd) ? "" : " -p" + Seven.Q(pwd);
    }

    public static string BaseName(string archive)
    {
        string n = Path.GetFileName(archive);
        string l = n.ToLowerInvariant();
        string[] two = { ".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst", ".tar.lzma" };
        foreach (string t in two) if (l.EndsWith(t)) return n.Substring(0, n.Length - t.Length);
        // 분할 압축: a.7z.001 / a.zip.001
        if (Path.GetExtension(n).ToLowerInvariant() == ".001") n = Path.GetFileNameWithoutExtension(n);
        return Path.GetFileNameWithoutExtension(n);
    }

    public static string Unique(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path);
        string name = Path.GetFileName(path);
        string stem = name, ext = "";
        string l = name.ToLowerInvariant();
        string[] two = { ".tar.gz", ".tar.bz2", ".tar.xz" };
        bool done = false;
        foreach (string t in two) if (l.EndsWith(t)) { stem = name.Substring(0, name.Length - t.Length); ext = name.Substring(name.Length - t.Length); done = true; break; }
        if (!done) { ext = Path.GetExtension(name); stem = Path.GetFileNameWithoutExtension(name); }
        for (int i = 2; i < 1000; i++)
        {
            string c = Path.Combine(dir, stem + " (" + i + ")" + ext);
            if (!File.Exists(c) && !Directory.Exists(c)) return c;
        }
        return path;
    }

    public static string ErrorSummary(RunResult r)
    {
        List<string> keep = new List<string>();
        string all = r.Output + "\n" + r.Error;
        foreach (string ln in all.Split('\n'))
        {
            string t = ln.Trim();
            if (t.Length == 0) continue;
            string u = t.ToUpperInvariant();
            if (u.StartsWith("ERROR") || u.Contains("WRONG PASSWORD") || u.Contains("DATA ERROR") || u.Contains("CRC FAILED") || u.Contains("UNSUPPORTED") || u.Contains("CANNOT OPEN") || u.Contains("CAN NOT") || u.Contains("NO SUCH") || u.Contains("ACCESS IS DENIED") || u.Contains("NOT ENOUGH") || u.Contains("DISK FULL"))
                if (!keep.Contains(t)) keep.Add(t);
        }
        if (keep.Count == 0)
            foreach (string ln in all.Split('\n').Reverse().Take(4).Reverse()) if (ln.Trim().Length > 0) keep.Add(ln.Trim());
        string s = string.Join("\n", keep.Take(6).ToArray());
        if (s.Length > 600) s = s.Substring(0, 600) + "…";
        return s.Length == 0 ? "알 수 없는 오류 (코드 " + r.ExitCode + ")" : s;
    }

    // 목록. 실패하면 null 과 err. 암호가 필요하면 askPwd 로 묻는다(null 이면 취소).
    public static List<ArcEntry> List(Job job, string path, ArcInfo info, ref string pwd, Func<string> askPwd, out string err)
    {
        err = null;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            RunResult r = Seven.Run(job, "l -slt " + Seven.Q(path) + PwArg(pwd), null, null);
            if (r.Cancelled) { err = "취소했습니다."; return null; }
            ArcInfo local = new ArcInfo();
            List<ArcEntry> list = Seven.ParseList(r.Output, local);
            bool bad = r.ExitCode > 1 || (list.Count == 0 && r.ExitCode != 0);
            if (bad && r.NeedPassword && askPwd != null)
            {
                string p = askPwd();
                if (p == null) { err = "암호를 입력하지 않아 열지 못했습니다."; return null; }
                pwd = p; continue;
            }
            if (bad || (list.Count == 0 && !local.Props.ContainsKey("Type"))) { err = ErrorSummary(r); return null; }
            if (info != null) foreach (KeyValuePair<string, string> kv in local.Props) info.Props[kv.Key] = kv.Value;
            return list;
        }
        err = "암호가 맞지 않습니다.";
        return null;
    }

    // 안전 점검: 반환 null=문제없음. hard=true 면 막는다.
    public static string Safety(List<ArcEntry> entries, string destDir, out bool hard)
    {
        hard = false;
        long total = 0; int n = 0;
        foreach (ArcEntry e in entries)
        {
            total += e.Size; n++;
            string p = e.Path;
            bool rooted = p.StartsWith("/") || (p.Length > 1 && p[1] == ':');
            bool dots = p == ".." || p.StartsWith("../") || p.Contains("/../") || p.EndsWith("/..");
            if (rooted || dots)
            {
                hard = true;
                return "압축 파일 안에 풀 폴더 밖을 가리키는 경로가 있어 풀지 않았습니다(zip-slip 공격 의심).\n" + p;
            }
        }
        if (n > 200000) return "파일이 " + n.ToString("N0") + "개로 너무 많습니다. 그래도 풀까요?";
        if (total > 20L * 1024 * 1024 * 1024) return "풀면 " + Fmt.Size(total) + " 입니다(압축 폭탄일 수 있어요). 그래도 풀까요?";
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(destDir));
            DriveInfo di = new DriveInfo(root);
            if (di.AvailableFreeSpace < total)
            {
                hard = true;
                return "저장 공간이 모자랍니다. 필요 " + Fmt.Size(total) + " / 남은 공간 " + Fmt.Size(di.AvailableFreeSpace);
            }
        }
        catch { }
        return null;
    }

    static string Top(string p)
    {
        int i = p.IndexOf('/');
        return i < 0 ? p : p.Substring(0, i);
    }

    // 풀기. selPaths==null 이면 전체. 성공이면 null, 아니면 오류 글.
    public static string Extract(Job job, string arc, List<ArcEntry> all, List<ArcEntry> sel, string dest, ExtractOptions o, Action<int> pct, Action<string> file, Func<string> askPwd)
    {
        List<ArcEntry> scope = sel ?? all;
        bool hard;
        string warn = Safety(scope, dest, out hard);
        if (warn != null && hard) return warn;
        if (warn != null) { bool go = false; Func<string, bool> ask = SoftConfirm; if (ask != null) go = ask(warn); if (!go) return "취소했습니다."; }

        string finalDir = dest;
        if (sel == null && o.SmartFolder)
        {
            HashSet<string> tops = new HashSet<string>();
            foreach (ArcEntry e in all) tops.Add(Top(e.Path));
            bool singleDir = tops.Count == 1 && all.Any(e => e.IsDir || e.Path.Contains("/"));
            if (!singleDir) finalDir = Unique(Path.Combine(dest, BaseName(arc)));
            else finalDir = dest;
            o.ScanNote = singleDir ? Path.Combine(dest, tops.First()) : finalDir;
        }
        else o.ScanNote = "";
        if (o.NameFolder) { finalDir = Unique(Path.Combine(dest, BaseName(arc))); o.ScanNote = finalDir; }
        try { Directory.CreateDirectory(finalDir); } catch (Exception ex) { return "폴더를 만들 수 없습니다: " + ex.Message; }
        o.FinalDir = finalDir;

        string args = "x " + Seven.Q(arc) + " -o" + Seven.Q(finalDir) + " -ao" + o.Overwrite + " -mmt=on";
        if (sel != null)
        {
            List<string> lines = new List<string>();
            foreach (ArcEntry e in sel)
            {
                lines.Add(e.Path);
                if (e.IsDir) lines.Add(e.Path + "/*");
            }
            args += " @" + Seven.Q(Seven.WriteList(lines));
        }
        string pwd = o.Password;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            RunResult r = Seven.Run(job, args + PwArg(pwd), pct, file);
            if (r.Cancelled) return "취소했습니다.";
            if (r.ExitCode == 0 || r.ExitCode == 1)
            {
                o.Password = pwd;
                // .tar.gz 처럼 겹쳐 있으면 안쪽 tar 도 이어서 푼다
                string la = arc.ToLowerInvariant();
                bool stream = la.EndsWith(".gz") || la.EndsWith(".tgz") || la.EndsWith(".bz2") || la.EndsWith(".tbz2") || la.EndsWith(".xz") || la.EndsWith(".txz") || la.EndsWith(".zst") || la.EndsWith(".lzma") || la.EndsWith(".z");
                if (stream && sel == null && all.Count == 1 && !all[0].IsDir && all[0].Path.ToLowerInvariant().EndsWith(".tar"))
                {
                    string tarFile = Path.Combine(finalDir, all[0].Path.Replace('/', '\\'));
                    if (File.Exists(tarFile))
                    {
                        RunResult r2 = Seven.Run(job, "x " + Seven.Q(tarFile) + " -o" + Seven.Q(finalDir) + " -ao" + o.Overwrite + " -mmt=on", pct, file);
                        if (r2.Cancelled) return "취소했습니다.";
                        if (r2.ExitCode > 1) return ErrorSummary(r2);
                        try { File.Delete(tarFile); } catch { }
                    }
                }
                return AfterOk(arc, sel, o);
            }
            if (r.NeedPassword && askPwd != null)
            {
                string p = askPwd();
                if (p == null) return "암호를 입력하지 않아 풀지 못했습니다.";
                pwd = p; continue;
            }
            return ErrorSummary(r);
        }
        return "암호가 맞지 않습니다.";
    }

    static string AfterOk(string arc, List<ArcEntry> sel, ExtractOptions o)
    {
        if (o.DeleteAfter && sel == null)
        {
            try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(arc, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
            catch { }
        }
        return null;
    }

    // 화면이 없는 모드에서도 쓰도록 바깥에서 꽂는다(경고를 사용자에게 묻는 함수).
    public static Func<string, bool> SoftConfirm;

    public static string Create(Job job, CreateOptions o, Action<int> pct, Action<string> file)
    {
        if (o.Items.Count == 0) return "압축할 파일이 없습니다.";
        string fmt = o.Format;
        if (string.IsNullOrEmpty(o.Out)) return "저장할 이름이 없습니다.";
        if (fmt == "zip" && o.Password.Any(c => c > 127))
            return "ZIP 암호에는 한글을 쓸 수 없습니다(영문·숫자·기호만). 한글 암호는 7z 형식을 고르세요.";
        string outPath = Unique(o.Out);
        string outDir = Path.GetDirectoryName(outPath);
        try { Directory.CreateDirectory(outDir); } catch (Exception ex) { return "저장 폴더를 만들 수 없습니다: " + ex.Message; }

        // 자기 자신을 압축 안에 넣는 일 방지
        foreach (string it in o.Items)
        {
            try
            {
                if (Directory.Exists(it))
                {
                    string full = Path.GetFullPath(it).TrimEnd('\\') + "\\";
                    if (Path.GetFullPath(outPath).StartsWith(full, StringComparison.OrdinalIgnoreCase))
                        return "저장 위치가 압축하려는 폴더 안입니다. 다른 곳을 고르세요.";
                }
            }
            catch { }
        }

        List<string> srcItems = o.Items;
        if (o.ShrinkPx > 0) srcItems = Repair.ShrinkImages(o.Items, o.ShrinkPx, 82, null);
        string list = Seven.Q(Seven.WriteList(srcItems));
        string excl = "";
        foreach (string tok in o.Exclude.Split(new char[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            excl += " \"-xr!" + tok.Replace("\"", "") + "\"";
        string mx = " -mx=" + o.Level + " -mmt=on";
        string pw = string.IsNullOrEmpty(o.Password) ? "" : " -p" + Seven.Q(o.Password);

        List<string> cmds = new List<string>();
        string tmpTar = null;
        string finalOut = outPath;
        switch (fmt)
        {
            case "zip":
                {
                    string enc = string.IsNullOrEmpty(o.Password) ? "" : (pw + (o.ZipCrypto ? " -mem=ZipCrypto" : " -mem=AES256"));
                    string vol = o.SplitMB > 0 ? " -v" + o.SplitMB + "m" : "";
                    cmds.Add("a -tzip " + Seven.Q(outPath) + " @" + list + mx + " -mcu=on" + enc + vol + excl);
                    if (o.SplitMB > 0) finalOut = outPath + ".001";
                    break;
                }
            case "7z":
                {
                    string enc = string.IsNullOrEmpty(o.Password) ? "" : (pw + (o.EncryptNames ? " -mhe=on" : ""));
                    string vol = (o.SplitMB > 0 && !o.Sfx) ? " -v" + o.SplitMB + "m" : "";
                    string sfx = "";
                    if (o.Sfx)
                    {
                        sfx = " -sfx" + Seven.Q(Path.Combine(Seven.AppDir, "engine", "7z.sfx"));
                        if (!outPath.ToLowerInvariant().EndsWith(".exe")) { outPath = Unique(Path.ChangeExtension(outPath, ".exe")); finalOut = outPath; }
                    }
                    cmds.Add("a -t7z " + Seven.Q(outPath) + " @" + list + mx + " -ms=on" + enc + vol + sfx + excl);
                    if (o.SplitMB > 0 && !o.Sfx) finalOut = outPath + ".001";
                    break;
                }
            case "wim":
                cmds.Add("a -twim " + Seven.Q(outPath) + " @" + list + " -mmt=on" + excl);
                break;
            case "tar":
                cmds.Add("a -ttar " + Seven.Q(outPath) + " @" + list + excl);
                break;
            default: // tgz tbz2 txz
                {
                    tmpTar = Path.Combine(outDir, "~huzip_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tar");
                    string t2 = fmt == "tgz" ? "gzip" : (fmt == "tbz2" ? "bzip2" : "xz");
                    cmds.Add("a -ttar " + Seven.Q(tmpTar) + " @" + list + excl);
                    cmds.Add("a -t" + t2 + " " + Seven.Q(outPath) + " " + Seven.Q(tmpTar) + mx);
                    break;
                }
        }
        try
        {
            for (int i = 0; i < cmds.Count; i++)
            {
                int idx = i, cnt = cmds.Count;
                RunResult r = Seven.Run(job, cmds[i], delegate(int p) { if (pct != null) pct((idx * 100 + p) / cnt); }, file);
                if (r.Cancelled)
                {
                    try { if (File.Exists(outPath)) File.Delete(outPath); } catch { }
                    return "취소했습니다.";
                }
                if (r.ExitCode > 1) return ErrorSummary(r);
            }
        }
        finally
        {
            if (tmpTar != null) { try { File.Delete(tmpTar); } catch { } }
        }
        if (!File.Exists(finalOut)) return "압축 파일이 만들어지지 않았습니다.";
        o.Result = finalOut;
        return null;
    }

    public static string DefaultOutName(List<string> items, string fmt, bool sfx)
    {
        string first = items[0];
        string dir = Path.GetDirectoryName(first.TrimEnd('\\'));
        string stem;
        if (items.Count == 1) stem = Path.GetFileNameWithoutExtension(first.TrimEnd('\\'));
        else stem = new DirectoryInfo(dir ?? ".").Name;
        if (string.IsNullOrEmpty(stem)) stem = "압축";
        if (items.Count == 1 && Directory.Exists(first)) stem = new DirectoryInfo(first).Name;
        return Path.Combine(dir ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop), stem + CreateOptions.Ext(fmt, sfx));
    }
}
