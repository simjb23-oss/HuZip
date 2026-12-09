// HuZip 휴압축 2판 - 도구(복구 · 변환 · 일괄 풀기 · 합치기 · 해시)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

public partial class ZipWindow
{
    void ToolsMenu(Button anchor)
    {
        ContextMenu m = new ContextMenu();
        Action<string, Action> add = delegate(string t, Action a) { MenuItem mi = new MenuItem(); mi.Header = t; mi.Click += delegate { a(); }; m.Items.Add(mi); };
        add("다른 형식으로 변환 · 암호 바꾸기…", delegate { DoConvert(); });
        add("여러 압축 파일 한꺼번에 풀기…", delegate { DoBatch(); });
        add("분할 파일(.001 .002…) 하나로 합치기…", delegate { DoJoin(); });
        add("압축 파일 해시 보기 (CRC · MD5 · SHA)", delegate { DoHash(); });
        m.PlacementTarget = anchor; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true;
    }

    string PickFile(string title)
    {
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Title = title; d.Filter = L.T("모든 파일|*.*");
        return d.ShowDialog() == true ? d.FileName : null;
    }

    void DoRepair()
    {
        if (busy) return;
        string src = archivePath;
        if (src.Length == 0 || !UI.Confirm(this, "복구", "지금 열린 " + Path.GetFileName(src) + " 을(를) 복구할까요?\n(아니면 다음 창에서 다른 파일을 고릅니다)", "이 파일 복구"))
        {
            src = PickFile("복구할 깨진 압축 파일을 고르세요");
            if (src == null) return;
        }
        string outZip = Repair.DefaultOut(src);
        RepairReport rep = new RepairReport();
        string pw = pwd;
        BeginBusy("복구하는 중…");
        Thread t = new Thread(delegate()
        {
            string err = Repair.Run(job, src, outZip, pw, rep, Progress, delegate(string s) { Dispatcher.BeginInvoke(new Action(delegate { if (busy) status.Text = s; })); });
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { if (err != "취소했습니다.") UI.Info(this, "복구하지 못했어요", err + "\n\n7z 처럼 머리글이 통째로 없는 파일은 복구할 수 없는 경우가 많습니다."); return; }
                status.Text = "복구했습니다: " + rep.Out;
                UI.Info(this, "복구 결과", rep.ToString());
                try { Process.Start("explorer.exe", "/select,\"" + rep.Out + "\""); } catch { }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoConvert()
    {
        if (busy) return;
        if (!HasArchive) { UI.Info(this, "변환", "변환할 압축 파일을 먼저 여세요."); return; }
        string tmp = Seven.TempDir("conv" + Guid.NewGuid().ToString("N").Substring(0, 6));
        BeginBusy("변환 준비: 푸는 중…");
        string arc = workPath;
        Thread t = new Thread(delegate()
        {
            string err = Ops.Extract(job, arc, entries, null, tmp, new ExtractOptions { Password = pwd, Overwrite = "a", SmartFolder = false }, Progress, ProgressFile, AskPwdUi);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { if (err != "취소했습니다.") UI.Info(this, "변환하지 못했어요", err); return; }
                List<string> items = Directory.GetFileSystemEntries(tmp).ToList();
                CreateOptions o = Dlg.Create(this, items, st);
                if (o == null) return;
                BeginBusy("새 형식으로 묶는 중…");
                Thread t2 = new Thread(delegate()
                {
                    string e2 = Ops.Create(job, o, Progress, ProgressFile);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        EndBusy();
                        if (e2 != null) { if (e2 != "취소했습니다.") UI.Info(this, "변환하지 못했어요", e2); return; }
                        status.Text = "변환했습니다: " + o.Result;
                        try { Process.Start("explorer.exe", "/select,\"" + o.Result + "\""); } catch { }
                    }));
                });
                t2.IsBackground = true; t2.Start();
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoBatch()
    {
        if (busy) return;
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Multiselect = true; d.Title = L.T("한꺼번에 풀 압축 파일들");
        if (d.ShowDialog() != true) return;
        string[] files = d.FileNames;
        BeginBusy("일괄 풀기…");
        Thread t = new Thread(delegate()
        {
            int ok = 0; List<string> bad = new List<string>();
            for (int i = 0; i < files.Length; i++)
            {
                if (job.Cancel) break;
                string f = files[i]; int idx = i;
                Dispatcher.BeginInvoke(new Action(delegate { status.Text = "(" + (idx + 1) + "/" + files.Length + ")  " + Path.GetFileName(f); }));
                string e; string pw = ""; ArcInfo inf = new ArcInfo();
                List<ArcEntry> l = Ops.List(job, f, inf, ref pw, AskPwdUi, out e);
                if (l == null) { bad.Add(Path.GetFileName(f) + " — " + e); continue; }
                ExtractOptions eo = new ExtractOptions(); eo.Password = pw; eo.SmartFolder = true;
                string err = Ops.Extract(job, f, l, null, Path.GetDirectoryName(f), eo, Progress, null, AskPwdUi);
                if (err == null) ok++; else if (err != "취소했습니다.") bad.Add(Path.GetFileName(f) + " — " + err);
            }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                status.Text = "일괄 풀기 끝: " + ok + "개 성공, " + bad.Count + "개 실패";
                if (bad.Count > 0) UI.Info(this, "일괄 풀기", ok + "개를 풀었고 못 푼 것이 있어요.\n\n" + string.Join("\n", bad.Take(8).ToArray()));
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoJoin()
    {
        if (busy) return;
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog(); d.Title = L.T("첫 조각(.001)을 고르세요"); d.Filter = L.T("분할 파일 첫 조각|*.001");
        if (d.ShowDialog() != true) return;
        string first = d.FileName;
        string outFile = Ops.Unique(first.Substring(0, first.Length - 4));
        BeginBusy("이어 붙이는 중…");
        Thread t = new Thread(delegate()
        {
            string err = Repair.Join(job, first, outFile, Progress);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (err != null) { UI.Info(this, "합치지 못했어요", err); return; }
                status.Text = "합쳤습니다: " + outFile;
                try { Process.Start("explorer.exe", "/select,\"" + outFile + "\""); } catch { }
            }));
        });
        t.IsBackground = true; t.Start();
    }

    void DoHash()
    {
        if (busy) return;
        if (!HasArchive) { UI.Info(this, "해시", "압축 파일을 먼저 여세요."); return; }
        string f = archivePath;
        BeginBusy("해시 계산 중…");
        Thread t = new Thread(delegate()
        {
            string h = Repair.Hashes(f, job);
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EndBusy();
                if (h == "취소했습니다.") return;
                UI.Info(this, "압축 파일 해시", Path.GetFileName(f) + "\n\n" + h + "\n받은 파일이 맞는지 보낸 사람이 알려 준 값과 비교하세요.");
            }));
        });
        t.IsBackground = true; t.Start();
    }
}
