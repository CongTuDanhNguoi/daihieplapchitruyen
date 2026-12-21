// Bo cai Viet hoa Hero's Adventure: Road to Passion (Dai Hiep Lap Chi Truyen). Build: csc C# 5 (.NET Framework 4), xem build.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Prog
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        // Che do dong lenh: VietHoa.exe /install "thu muc" | /uninstall "thu muc"
        if (args.Length == 2 && (args[0] == "/install" || args[0] == "/uninstall"))
        {
            AttachConsole(-1);
            try
            {
                Console.WriteLine(args[0] == "/install" ? Core.Install(Core.Resolve(args[1])) : Core.Uninstall(Core.Resolve(args[1])));
                return 0;
            }
            catch (Exception e) { Console.WriteLine("LOI: " + e.Message); return 1; }
        }
        if (args.Length == 2 && args[0] == "/unlock")  // chi de thu
        {
            AttachConsole(-1);
            try { Console.WriteLine(Core.Unlock(args[1])); return 0; }
            catch (Exception e) { Console.WriteLine("LOI: " + e.Message); return 1; }
        }
        if (args.Length >= 2 && args[0] == "/selfupdate")  // chi de thu: /selfupdate <url> [sha256]: tai ban moi, doi exe, mo ban moi
        {
            AttachConsole(-1);
            string err = Core.SelfUpdate(args[1], args.Length > 2 ? args[2] : null, null);
            Console.WriteLine(err ?? "XONG");
            return err == null ? 0 : 1;
        }
        // Ban cu (.old) sau khi tu cap nhat: ban cu con thoat cham nen thu xoa vai lan
        new Thread(() =>
        {
            string old = Application.ExecutablePath + ".old";
            for (int i = 0; i < 10 && File.Exists(old); i++) { try { File.Delete(old); } catch { Thread.Sleep(1000); } }
        }) { IsBackground = true }.Start();
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) =>
        {
            string log = Path.Combine(Path.GetTempPath(), "VietHoa_HeroAdventure_loi.txt");
            try { File.WriteAllText(log, e.Exception.ToString()); } catch { }
            MessageBox.Show("Bộ cài gặp lỗi: " + e.Exception.Message + "\n\nChi tiết đã lưu ở " + log, "Việt hóa Hero's Adventure", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        Application.Run(new MainForm());
        return 0;
    }
}

class UserError : Exception { public UserError(string m) : base(m) { } }

static class Core
{
    public const string GAME_PROC = "Wulin";
    const string BUNDLE = @"Wulin_Data\StreamingAssets\aa\StandaloneWindows64\config_assets_all.bundle";
    static string Target(string dir) { return Path.Combine(dir, BUNDLE); }

    public static Stream Res(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    static long Size(string f) { return File.Exists(f) ? new FileInfo(f).Length : -1; }

    public enum State { Empty, NoGame, Original, Installed, OldVi, WrongVersion, GameUpdated }

    // File .viethoa ghi "4 <kich thuoc bundle luc cai> <kich thuoc ban dich nhung trong exe>".
    // Kich thuoc bundle lech: Steam da thay bundle (.ban_goc la cua ban game cu). Kich thuoc ban dich lech: exe nay co ban dich khac, can cai lai.
    // shortcut: dau cu (v0.1 ... v0.3) khong ghi ban dich nen coi la Viet hoa cu (OldVi); bo khi khong con ai dung.
    static long ResLen(string n) { using (var s = Res(n)) return s == null ? 0 : s.Length; }
    static string ViId() { return ResLen("vi.bin.gz") + "-" + ResLen("anh.bin.gz"); }
    public static State Check(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return State.Empty;
        string dw = Target(dir);
        if (!IsGame(dir)) return State.NoGame;
        long d = Size(dw), b = Size(dw + ".ban_goc");
        if (d < 0) return State.NoGame;
        if (b < 0) return State.Original;
        string mark = File.Exists(dw + ".viethoa") ? File.ReadAllText(dw + ".viethoa").Trim() : "";
        long m;
        var w = mark.Split(' ');
        if (w.Length == 3 && w[0] == "4" && long.TryParse(w[1], out m)) return m != d ? State.GameUpdated : w[2] == ViId() ? State.Installed : State.OldVi;
        if (w.Length == 2 && w[0] == "3" && long.TryParse(w[1], out m)) return m == d ? State.OldVi : State.GameUpdated;
        if (long.TryParse(mark, out m)) return m == d ? State.OldVi : State.GameUpdated;
        return State.OldVi;
    }

    static void EnsureGameClosed()
    {
        if (Process.GetProcessesByName(GAME_PROC).Length > 0)
            throw new UserError("Tắt game rồi bấm lại nhé.");
    }

    // Mo khoa thanh tuu + do giam: de 2 file save Global (nhung trong exe) vao moi thu muc Global* cua tung tai khoan; file cu luu .truoc_mokhoa (chi lan dau)
    static readonly string[] UNLOCK = { "SaveObjectGameGlobal.save", "SaveObjectIllustratedHandbook.save" };
    public static bool HasUnlock { get { foreach (var f in UNLOCK) { using (var s = Res(f)) if (s == null) return false; } return true; } }
    public static string Unlock(string root = null)  // root chi de thu
    {
        EnsureGameClosed();
        if (root == null) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\DefaultCompany\Wulin");
        int n = 0;
        if (Directory.Exists(root))
            foreach (var acc in Directory.GetDirectories(root))
                foreach (var g in Directory.GetDirectories(acc))
                {
                    if (!Path.GetFileName(g).StartsWith("Global", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var f in UNLOCK)
                    {
                        string dst = Path.Combine(g, f);
                        if (File.Exists(dst) && !File.Exists(dst + ".truoc_mokhoa")) File.Copy(dst, dst + ".truoc_mokhoa");
                        using (var s = Res(f)) using (var o = File.Create(dst)) s.CopyTo(o);
                    }
                    n++;
                }
        if (n == 0) throw new UserError("Chưa thấy thư mục save Global của game. Mở game, vào chơi một lần rồi thoát, sau đó bấm lại.");
        return "Đã mở khóa thành tựu và đồ giám (" + n + " thư mục save). File cũ giữ lại với đuôi .truoc_mokhoa.";
    }

    const string BUNDLE2 =@"Wulin_Data\StreamingAssets\aa\StandaloneWindows64\defaultlocalgroup_assets_all.bundle";

    // Va anh (nhan do kho, vong gio) trong defaultlocalgroup_assets_all.bundle. Nguon la .ban_goc neu file hien tai dung la ban ta da va
    // (dau .viethoa ghi kich thuoc), con lai (chua va, hoac Steam vua doi file) lay chinh file hien tai. Khong thay texture nao thi bo qua.
    static void PatchImages(string dir)
    {
        string dw = Path.Combine(dir, BUNDLE2), bk = dw + ".ban_goc", mk = dw + ".viethoa", tmp = dw + ".vi_tmp";
        if (!File.Exists(dw)) return;
        bool ours = File.Exists(bk) && File.Exists(mk) && File.ReadAllText(mk).Trim() == Size(dw).ToString();
        try { if (Patcher.BuildTex(ours ? bk : dw, tmp, Patcher.LoadImgs()) == 0) { File.Delete(tmp); return; } }
        catch { try { File.Delete(tmp); } catch { } throw; }
        if (!ours) File.Copy(dw, bk, true);
        File.Delete(dw); File.Move(tmp, dw);
        File.WriteAllText(mk, Size(dw).ToString());
    }

    static void RestoreImages(string dir)
    {
        string dw = Path.Combine(dir, BUNDLE2), bk = dw + ".ban_goc", mk = dw + ".viethoa";
        if (!File.Exists(bk)) return;
        bool ours = File.Exists(mk) && File.ReadAllText(mk).Trim() == Size(dw).ToString();
        if (ours) { File.Delete(dw); File.Move(bk, dw); } else File.Delete(bk);  // khong khop: Steam da thay file, sao luu cu vo nghia
        File.Delete(mk);
    }

    public static string Install(string dir)
    {
        EnsureGameClosed();
        string dw = Target(dir), bk = dw + ".ban_goc", tmp = dw + ".vi_tmp";
        // Nguon va: ban sao luu neu con dung (da cai truoc do va game chua doi), con lai la chinh file hien tai (ban goc hoac ban Steam moi).
        var st = Check(dir);
        bool fromBackup = st == State.Installed || st == State.OldVi;
        string src = fromBackup ? bk : dw;
        long vlen;
        try { Patcher.Build(src, tmp, Patcher.LoadVi()); vlen = Size(tmp); }
        catch (Exception e)
        {
            try { File.Delete(tmp); } catch { }
            throw new UserError("Vá không thành công, game vẫn nguyên như cũ. Chi tiết: " + (e is UserError ? e.Message : e.GetType().Name + ": " + e.Message));
        }
        if (!fromBackup) File.Copy(dw, bk, true);
        File.Delete(dw);
        File.Move(tmp, dw);
        File.WriteAllText(dw + ".viethoa", "4 " + vlen + " " + ViId());

        string self = Application.ExecutablePath, uninst = Path.Combine(dir, "Go_Viet_Hoa.exe");
        if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninst), StringComparison.OrdinalIgnoreCase))
            try { File.Copy(self, uninst, true); } catch { }
        string note = "";
        try { PatchImages(dir); }
        catch (Exception e) { note = " (Chưa vá được ảnh nhãn độ khó, vòng giờ: " + e.Message + ")"; }
        return "Đã cài Việt hóa. Vào game, mở Cài đặt (Settings), chọn ngôn ngữ Tiếng Việt." + note;
    }

    public static string Uninstall(string dir)
    {
        EnsureGameClosed();
        try { RestoreImages(dir); } catch { }
        string dw = Target(dir), bk = dw + ".ban_goc";
        var st = Check(dir);
        if (st == State.Original) return "Game đang là bản gốc rồi.";
        if (st == State.GameUpdated)
        {
            // Bundle hien tai la ban moi cua Steam, khong co Viet hoa: chi xoa sao luu cu, khong ghi de
            File.Delete(bk); File.Delete(dw + ".viethoa");
            return "Game đã là bản mới của Steam, không còn Việt hóa. Đã xóa bản sao lưu cũ.";
        }
        if (File.Exists(dw)) File.Delete(dw);
        File.Move(bk, dw);
        File.Delete(dw + ".viethoa");
        return "Đã gỡ Việt hóa, game về bản gốc.";
    }

    // Tai ban moi, doi ten exe dang chay thanh .old (Windows cho doi ten file dang chay), chep ban moi vao cho cu, mo no.
    // Tra ve null neu xong (nguoi goi thoat ngay), con lai la thong bao loi; loi thi exe cu van nguyen.
    // sha (neu co) la SHA-256 cua file tren GitHub, de kiem tra file tai ve.
    public static string SelfUpdate(string url, string sha, Action<int> progress)
    {
        string self = Application.ExecutablePath, tmp = Path.Combine(Path.GetTempPath(), "VietHoa_HeroAdventure_moi.exe"), old = self + ".old";
        try
        {
            System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072;
            var rq = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            rq.UserAgent = "VietHoa-HeroAdventure"; rq.Timeout = 20000; rq.ReadWriteTimeout = 20000;
            using (var r = rq.GetResponse()) using (var s = r.GetResponseStream()) using (var o = File.Create(tmp))
            {
                long total = r.ContentLength, got = 0; var buf = new byte[65536]; int n, last = -1;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    o.Write(buf, 0, n); got += n;
                    int pc = total > 0 ? (int)(got * 100 / total) : 0;
                    if (progress != null && pc != last) { last = pc; progress(pc); }
                }
            }
            byte[] b = File.ReadAllBytes(tmp);
            if (b.Length < 1000000 || b[0] != 'M' || b[1] != 'Z') throw new UserError("file tải về không đúng");
            if (!string.IsNullOrEmpty(sha))
            {
                string h = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(b)).Replace("-", "").ToLowerInvariant();
                if (h != sha.ToLowerInvariant()) throw new UserError("file tải về không khớp mã kiểm tra");
            }
        }
        catch (Exception e) { try { File.Delete(tmp); } catch { } return "Không tải được bản mới: " + e.Message + "."; }
        try
        {
            if (File.Exists(old)) File.Delete(old);
            File.Move(self, old);
            try { File.Copy(tmp, self); }
            catch { try { File.Delete(self); } catch { } File.Move(old, self); throw; }
            try { File.Delete(tmp); } catch { }
            Process.Start(new ProcessStartInfo(self) { UseShellExecute = false });
        }
        catch (Exception e) { return "Không thay được file bộ cài: " + e.Message + "."; }
        return null;
    }

    static void Extract(string res, string to)
    {
        using (var s = Res(res)) using (var f = File.Create(to)) s.CopyTo(f);
    }

    const string REG = @"HKEY_CURRENT_USER\Software\VietHoaHeroAdventure";
    public static void SaveDir(string dir) { try { Registry.SetValue(REG, "LastDir", dir); } catch { } }

    // Thu muc game: co file chu (config_assets_all.bundle) o dung cho cua no. Khong doi Wulin.exe, ten exe doi cung duoc.
    static bool IsGame(string d)
    {
        try { return File.Exists(Target(d)); }
        catch { return false; }
    }

    // Nguoi dung chon thu muc nao cung duoc: chinh thu muc game, Wulin_Data, file Wulin.exe... leo len toi da 6 cap de tim thu muc game.
    public static string Resolve(string path)
    {
        try
        {
            string d = (path ?? "").Trim().Trim('"');
            if (d.Length == 0) return d;
            if (File.Exists(d)) d = Path.GetDirectoryName(d);
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(d); i++, d = Path.GetDirectoryName(d))
                if (IsGame(d)) return d;
        }
        catch { }
        return path;
    }

    // Do nhanh: thu muc lan truoc, cho dat bo cai, cac thu vien Steam
    public static string FindGame()
    {
        var last = Registry.GetValue(REG, "LastDir", null) as string;
        if (last != null && IsGame(last)) return last;
        string here = Path.GetDirectoryName(Application.ExecutablePath);
        if (IsGame(here)) return here;
        try
        {
            var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam != null)
            {
                var libs = new System.Collections.Generic.List<string> { steam };
                string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (var lib in libs)
                {
                    string common = Path.Combine(lib, @"steamapps\common");
                    if (!Directory.Exists(common)) continue;
                    foreach (var d in Directory.GetDirectories(common))
                        if (IsGame(d)) return d;
                }
            }
        }
        catch { }
        return "";
    }

    // Do sau (chay ngam): duyet theo chieu rong thu muc nguoi dung va goc cac o dia, sau 3 cap
    public static string DeepFind()
    {
        var skip = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Windows", "$Recycle.Bin", "System Volume Information", "ProgramData", "AppData", "Recovery", "node_modules", ".git", "WindowsApps", "$WinREAgent" };
        var q = new System.Collections.Generic.Queue<KeyValuePair<string, int>>();
        q.Enqueue(new KeyValuePair<string, int>(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), 3));
        foreach (var dr in DriveInfo.GetDrives())
            if (dr.DriveType == DriveType.Fixed && dr.IsReady) q.Enqueue(new KeyValuePair<string, int>(dr.RootDirectory.FullName, 3));
        while (q.Count > 0)
        {
            var cur = q.Dequeue();
            if (IsGame(cur.Key)) return cur.Key;
            if (cur.Value == 0) continue;
            try
            {
                foreach (var sub in Directory.EnumerateDirectories(cur.Key))
                    if (!skip.Contains(Path.GetFileName(sub))) q.Enqueue(new KeyValuePair<string, int>(sub, cur.Value - 1));
            }
            catch { }
        }
        return "";
    }
}
