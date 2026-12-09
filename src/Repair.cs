// HuZip 휴압축 2판 - 복구 · 변환 · 합치기 · 해시 · 사진 줄이기
// 복구 전략: (1) 엔진이 오류를 건너뛰며 꺼낼 수 있는 파일을 모두 꺼냄 (2) ZIP 이면 중앙 디렉터리가 없어도 파일 머리글을 직접 훑어 살림
//          (3) 꺼낸 것을 새 ZIP 으로 다시 묶음. 일부만 살린 파일은 보고서에 따로 적음.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

public class RepairReport
{
    public int Full, Partial, Lost;
    public List<string> PartialNames = new List<string>();
    public List<string> LostNames = new List<string>();
    public string Out = "";
    public string Method = "";
    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("복구한 파일: " + Full + "개 온전, " + Partial + "개 일부만");
        if (Lost > 0) sb.AppendLine("살리지 못한 것: " + Lost + "개");
        if (Method.Length > 0) sb.AppendLine("방법: " + Method);
        foreach (string n in PartialNames.Take(8)) sb.AppendLine("  일부만: " + n);
        foreach (string n in LostNames.Take(5)) sb.AppendLine("  못 살림: " + n);
        sb.AppendLine("결과: " + Out);
        return sb.ToString();
    }
}

public static class Repair
{
    static bool Match(byte[] b, int i, byte a0, byte a1, byte a2, byte a3)
    {
        return i + 3 < b.Length && b[i] == a0 && b[i + 1] == a1 && b[i + 2] == a2 && b[i + 3] == a3;
    }

    static int Find(byte[] b, int from, byte a2, byte a3)
    {
        for (int i = from; i + 3 < b.Length; i++)
            if (b[i] == 0x50 && b[i + 1] == 0x4B && b[i + 2] == a2 && b[i + 3] == a3) return i;
        return -1;
    }

    static string DecodeName(byte[] raw, bool utf8Flag)
    {
        if (utf8Flag) return Encoding.UTF8.GetString(raw);
        try { return new UTF8Encoding(false, true).GetString(raw); }
        catch { }
        try { return Encoding.GetEncoding(949).GetString(raw); }
        catch { return Encoding.GetEncoding(437).GetString(raw); }
    }

    static string SafeRel(string name)
    {
        string n = name.Replace('\\', '/');
        List<string> parts = new List<string>();
        foreach (string p in n.Split('/'))
        {
            if (p.Length == 0 || p == "." || p == "..") continue;
            string q = p;
            foreach (char c in Path.GetInvalidFileNameChars()) q = q.Replace(c, '_');
            if (q.Length > 0) parts.Add(q);
        }
        return string.Join("\\", parts.ToArray());
    }

    // ZIP 머리글을 직접 훑어 dir 에 파일을 만든다. 이미 있는 파일은 덮어쓰지 않는다.
    public static void ZipSalvage(string src, string dir, RepairReport rep, Job job, Action<int> pct)
    {
        FileInfo fi = new FileInfo(src);
        if (fi.Length > 1500L * 1024 * 1024) return; // 메모리에 올려 훑으므로 1.5GB 까지
        byte[] b = File.ReadAllBytes(src);
        int pos = 0;
        while (true)
        {
            if (job != null && job.Cancel) return;
            pos = Find(b, pos, 3, 4);
            if (pos < 0) break;
            if (pct != null) pct((int)(100L * pos / Math.Max(1, b.Length)));
            if (pos + 30 > b.Length) break;
            int flags = BitConverter.ToUInt16(b, pos + 6);
            int method = BitConverter.ToUInt16(b, pos + 8);
            uint crc = BitConverter.ToUInt32(b, pos + 14);
            long csize = BitConverter.ToUInt32(b, pos + 18);
            long usize = BitConverter.ToUInt32(b, pos + 22);
            int nlen = BitConverter.ToUInt16(b, pos + 26);
            int elen = BitConverter.ToUInt16(b, pos + 28);
            if (nlen == 0 || nlen > 1024 || pos + 30 + nlen > b.Length) { pos += 4; continue; }
            byte[] rawName = new byte[nlen]; Array.Copy(b, pos + 30, rawName, 0, nlen);
            string name = DecodeName(rawName, (flags & 0x800) != 0);
            int dataStart = pos + 30 + nlen + elen;
            if (dataStart > b.Length) { rep.Lost++; rep.LostNames.Add(name); break; }
            // ZIP64
            if ((csize == 0xFFFFFFFFL || usize == 0xFFFFFFFFL) && elen >= 4)
            {
                int ep = pos + 30 + nlen, ee = ep + elen;
                while (ep + 4 <= ee && ep + 4 <= b.Length)
                {
                    int id = BitConverter.ToUInt16(b, ep), sz = BitConverter.ToUInt16(b, ep + 2);
                    if (id == 1 && ep + 4 + 16 <= b.Length) { usize = BitConverter.ToInt64(b, ep + 4); csize = BitConverter.ToInt64(b, ep + 12); break; }
                    ep += 4 + sz;
                }
            }
            string rel = SafeRel(name);
            bool isDir = name.EndsWith("/") || name.EndsWith("\\");
            if (rel.Length == 0) { pos = dataStart; continue; }
            string target = Path.Combine(dir, rel);
            if (isDir) { try { Directory.CreateDirectory(target); } catch { } pos = dataStart; continue; }
            if ((flags & 1) != 0) { rep.Lost++; rep.LostNames.Add(name + " (암호 걸림)"); pos = dataStart; continue; }
            if (File.Exists(target)) { pos = dataStart; continue; }

            bool hasDescriptor = (flags & 8) != 0 || csize == 0;
            int end;
            if (!hasDescriptor && dataStart + csize <= b.Length) end = (int)(dataStart + csize);
            else
            {
                int n1 = Find(b, dataStart, 3, 4), n2 = Find(b, dataStart, 1, 2), n3 = Find(b, dataStart, 5, 6);
                end = b.Length;
                foreach (int c in new int[] { n1, n2, n3 }) if (c >= 0 && c < end) end = c;
            }
            if (end < dataStart) end = dataStart;
            int len = end - dataStart;
            byte[] outData = null; bool whole = false;
            try
            {
                if (method == 0)
                {
                    int take = len;
                    if (hasDescriptor && usize > 0 && usize < len) take = (int)usize;
                    outData = new byte[take]; Array.Copy(b, dataStart, outData, 0, take);
                    whole = true;
                }
                else if (method == 8)
                {
                    MemoryStream ms = new MemoryStream(b, dataStart, len, false);
                    MemoryStream res = new MemoryStream();
                    try
                    {
                        using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress))
                        {
                            byte[] buf = new byte[65536]; int r;
                            while ((r = ds.Read(buf, 0, buf.Length)) > 0) res.Write(buf, 0, r);
                        }
                        whole = true;
                    }
                    catch { whole = false; }
                    outData = res.ToArray();
                }
                else { rep.Lost++; rep.LostNames.Add(name + " (지원하지 않는 방식 " + method + ")"); pos = dataStart; continue; }
            }
            catch { outData = null; }
            if (outData == null || (outData.Length == 0 && !whole)) { rep.Lost++; rep.LostNames.Add(name); pos = Math.Max(pos + 4, end); continue; }
            if (whole && !hasDescriptor && crc != 0)
            {
                uint got = Crc32(outData);
                if (got != crc) whole = false;
            }
            else if (whole && usize > 0 && usize != 0xFFFFFFFFL && outData.Length != usize) whole = false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, outData);
            }
            catch { rep.Lost++; rep.LostNames.Add(name); pos = Math.Max(pos + 4, end); continue; }
            if (whole) rep.Full++; else { rep.Partial++; rep.PartialNames.Add(name); }
            pos = Math.Max(pos + 4, end);
        }
    }

    static uint[] crcTable;
    public static uint Crc32(byte[] data)
    {
        if (crcTable == null)
        {
            crcTable = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                crcTable[i] = c;
            }
        }
        uint crc = 0xFFFFFFFFu;
        foreach (byte x in data) crc = crcTable[(crc ^ x) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    static bool LooksZip(string src)
    {
        try
        {
            using (FileStream fs = File.OpenRead(src))
            {
                byte[] h = new byte[4]; int n = fs.Read(h, 0, 4);
                if (n == 4 && h[0] == 0x50 && h[1] == 0x4B) return true;
            }
        }
        catch { }
        return src.ToLowerInvariant().EndsWith(".zip");
    }

    // 복구해서 새 ZIP 을 만든다. 성공이면 null.
    public static string Run(Job job, string src, string outZip, string pwd, RepairReport rep, Action<int> pct, Action<string> say)
    {
        string tmp = Seven.TempDir("repair" + Guid.NewGuid().ToString("N").Substring(0, 8));
        if (say != null) say("엔진으로 꺼낼 수 있는 것을 꺼내는 중…");
        string pw = string.IsNullOrEmpty(pwd) ? "" : " -p" + Seven.Q(pwd);
        RunResult r = Seven.Run(job, "x " + Seven.Q(src) + " -o" + Seven.Q(tmp) + " -aou -mmt=on" + pw, delegate(int p) { if (pct != null) pct(p / 3); }, null);
        if (r.Cancelled) return "취소했습니다.";
        rep.Method = r.ExitCode == 0 ? "엔진이 문제없이 풂" : "엔진이 오류를 건너뛰며 꺼냄";
        int engineFiles = CountFiles(tmp);
        // .tar.gz 처럼 겹쳐 있으면 안쪽 tar 도 오류를 건너뛰며 푼다
        string[] topFiles = Directory.GetFiles(tmp);
        if (topFiles.Length == 1 && topFiles[0].ToLowerInvariant().EndsWith(".tar") && Directory.GetDirectories(tmp).Length == 0 && !src.ToLowerInvariant().EndsWith(".tar"))
        {
            string tarf = topFiles[0];
            RunResult r2 = Seven.Run(job, "x " + Seven.Q(tarf) + " -o" + Seven.Q(tmp) + " -aou -mmt=on", null, null);
            if (r2.ExitCode != 0) { r = r2; rep.Method += " (안쪽 TAR 포함)"; }
            try { File.Delete(tarf); } catch { }
            engineFiles = CountFiles(tmp);
        }
        rep.Full = engineFiles;
        if (r.ExitCode != 0)
        {
            // 엔진이 알려 주는 문제 파일: "ERROR: Data Error : 경로" 꼴
            foreach (string ln in (r.Output + "\n" + r.Error).Split('\n'))
            {
                string t = ln.Trim();
                if (!t.StartsWith("ERROR:")) continue;
                int ix = t.LastIndexOf(" : ");
                if (ix < 0) continue;
                string nm = t.Substring(ix + 3).Trim();
                string rel = SafeRel(nm.Replace('/', '\\'));
                if (rel.Length == 0) continue;
                if (File.Exists(Path.Combine(tmp, rel))) { if (!rep.PartialNames.Contains(nm)) { rep.PartialNames.Add(nm); rep.Partial++; rep.Full = Math.Max(0, rep.Full - 1); } }
                else if (!rep.LostNames.Contains(nm)) { rep.LostNames.Add(nm); rep.Lost++; }
            }
        }
        if (LooksZip(src) && (r.ExitCode != 0 || engineFiles == 0))
        {
            if (say != null) say("ZIP 머리글을 직접 훑어 살리는 중…");
            ZipSalvage(src, tmp, rep, job, delegate(int p) { if (pct != null) pct(33 + p / 3); });
            rep.Method += (engineFiles > 0 ? " + " : "") + "ZIP 머리글 직접 복구";
        }
        if (job != null && job.Cancel) return "취소했습니다.";
        int total = CountFiles(tmp);
        if (total == 0) return "살릴 수 있는 파일을 찾지 못했습니다.\n" + Ops.ErrorSummary(r);
        if (say != null) say("복구한 파일을 새 ZIP 으로 묶는 중…");
        CreateOptions o = new CreateOptions(); o.Format = "zip"; o.Level = 5; o.Out = outZip;
        foreach (string f in Directory.GetFileSystemEntries(tmp)) o.Items.Add(f);
        string err = Ops.Create(job, o, delegate(int p) { if (pct != null) pct(66 + p / 3); }, null);
        if (err != null) return err;
        rep.Out = o.Result;
        return null;
    }

    static int CountFiles(string d)
    {
        try { return Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length; } catch { return 0; }
    }

    public static string DefaultOut(string src)
    {
        string dir = Path.GetDirectoryName(src);
        return Ops.Unique(Path.Combine(dir, Ops.BaseName(src) + "_복구됨.zip"));
    }

    // 분할 파일(.001 .002 …)을 한 파일로 이어 붙인다.
    public static string Join(Job job, string firstPart, string outFile, Action<int> pct)
    {
        string baseName = firstPart.Substring(0, firstPart.Length - 4);
        List<string> parts = new List<string>();
        for (int i = 1; i < 10000; i++)
        {
            string p = baseName + "." + i.ToString("000");
            if (!File.Exists(p)) break;
            parts.Add(p);
        }
        if (parts.Count == 0) return "이어 붙일 조각(.001 .002 …)을 찾지 못했습니다.";
        long total = parts.Sum(p => new FileInfo(p).Length), done = 0;
        try
        {
            using (FileStream o = File.Create(outFile))
            {
                byte[] buf = new byte[1 << 20];
                foreach (string p in parts)
                    using (FileStream s = File.OpenRead(p))
                    {
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (job != null && job.Cancel) return "취소했습니다.";
                            o.Write(buf, 0, n); done += n;
                            if (pct != null) pct((int)(100 * done / Math.Max(1, total)));
                        }
                    }
            }
        }
        catch (Exception ex) { return ex.Message; }
        return null;
    }

    public static string Hashes(string file, Job job)
    {
        StringBuilder sb = new StringBuilder();
        using (FileStream fs = File.OpenRead(file))
        {
            MD5 md5 = MD5.Create(); SHA1 sha1 = SHA1.Create(); SHA256 s256 = SHA256.Create();
            byte[] buf = new byte[1 << 20]; int n; uint crc = 0xFFFFFFFFu;
            uint[] tab = new uint[256];
            for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; tab[i] = c; }
            while ((n = fs.Read(buf, 0, buf.Length)) > 0)
            {
                if (job != null && job.Cancel) return "취소했습니다.";
                md5.TransformBlock(buf, 0, n, null, 0); sha1.TransformBlock(buf, 0, n, null, 0); s256.TransformBlock(buf, 0, n, null, 0);
                for (int i = 0; i < n; i++) crc = tab[(crc ^ buf[i]) & 0xFF] ^ (crc >> 8);
            }
            md5.TransformFinalBlock(buf, 0, 0); sha1.TransformFinalBlock(buf, 0, 0); s256.TransformFinalBlock(buf, 0, 0);
            Func<byte[], string> hex = h => BitConverter.ToString(h).Replace("-", "").ToLowerInvariant();
            sb.AppendLine("CRC32   " + (crc ^ 0xFFFFFFFFu).ToString("x8"));
            sb.AppendLine("MD5     " + hex(md5.Hash));
            sb.AppendLine("SHA-1   " + hex(sha1.Hash));
            sb.AppendLine("SHA-256 " + hex(s256.Hash));
        }
        return sb.ToString();
    }

    // 사진 크기 줄이기: 긴 변이 maxSide 보다 크면 줄인 사본을 temp 에 만들고 그 경로 목록을 돌려준다.
    public static List<string> ShrinkImages(List<string> items, int maxSide, int quality, Action<string> say)
    {
        string root = Seven.TempDir("shrink" + Guid.NewGuid().ToString("N").Substring(0, 6));
        List<string> outItems = new List<string>();
        foreach (string it in items)
        {
            string name = Path.GetFileName(it.TrimEnd('\\'));
            string dst = Path.Combine(root, name);
            if (Directory.Exists(it)) CopyDir(it, dst, maxSide, quality);
            else CopyOne(it, dst, maxSide, quality);
            outItems.Add(dst);
        }
        return outItems;
    }

    static void CopyDir(string src, string dst, int maxSide, int q)
    {
        Directory.CreateDirectory(dst);
        foreach (string f in Directory.GetFiles(src)) CopyOne(f, Path.Combine(dst, Path.GetFileName(f)), maxSide, q);
        foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)), maxSide, q);
    }

    static void CopyOne(string src, string dst, int maxSide, int q)
    {
        string x = Path.GetExtension(src).ToLowerInvariant();
        if (x == ".jpg" || x == ".jpeg" || x == ".png" || x == ".bmp")
        {
            try
            {
                using (Image im = Image.FromFile(src))
                {
                    int w = im.Width, h = im.Height, m = Math.Max(w, h);
                    if (m > maxSide)
                    {
                        double s = (double)maxSide / m;
                        int nw = Math.Max(1, (int)(w * s)), nh = Math.Max(1, (int)(h * s));
                        using (Bitmap bm = new Bitmap(nw, nh))
                        {
                            using (Graphics g = Graphics.FromImage(bm))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(im, 0, 0, nw, nh);
                            }
                            if (x == ".png") bm.Save(dst, ImageFormat.Png);
                            else
                            {
                                ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                                EncoderParameters ep = new EncoderParameters(1);
                                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)q);
                                bm.Save(dst, codec, ep);
                            }
                            return;
                        }
                    }
                }
            }
            catch { }
        }
        File.Copy(src, dst, true);
    }
}
