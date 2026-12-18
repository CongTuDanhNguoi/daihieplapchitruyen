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
                Console.WriteLine(args[0] == "/install" ? Core.Install(args[1]) : Core.Uninstall(args[1]));
                return 0;
            }
            catch (Exception e) { Console.WriteLine("LOI: " + e.Message); return 1; }
        }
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
    // ORIG, VI: kich thuoc bundle goc va ban Viet, build.ps1 ghi vao Ver.cs
    public const long ORIG = Ver.ORIG, VI = Ver.VI;
    public const string GAME_PROC = "Wulin";
    const string BUNDLE = @"Wulin_Data\StreamingAssets\aa\StandaloneWindows64\config_assets_all.bundle";
    static string Target(string dir) { return Path.Combine(dir, BUNDLE); }

    public static Stream Res(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    static long Size(string f) { return File.Exists(f) ? new FileInfo(f).Length : -1; }

    public enum State { Empty, NoGame, Original, Installed, OldVi, WrongVersion, GameUpdated }

    public static State Check(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return State.Empty;
        string dw = Target(dir);
        if (!IsGame(dir)) return State.NoGame;
        long d = Size(dw), b = Size(dw + ".ban_goc");
        if (d < 0) return State.NoGame;
        if (d == VI) return State.Installed;
        if (d == ORIG) return State.Original;
        if (b == ORIG) return IsOurs(dw, d) ? State.OldVi : State.GameUpdated;
        return State.WrongVersion;
    }

    // File .viethoa ghi kich thuoc bundle luc cai. Lech nghia la Steam da thay bundle, .ban_goc la cua ban game cu.
    // shortcut: ban cai cu (truoc khi co file nay) khong co dau, coi nhu Viet hoa cu; bo khi khong con ai dung v0.1.
    static bool IsOurs(string dw, long d)
    {
        long m;
        return !File.Exists(dw + ".viethoa") || (long.TryParse(File.ReadAllText(dw + ".viethoa").Trim(), out m) && m == d);
    }

    static void EnsureGameClosed()
    {
        if (Process.GetProcessesByName(GAME_PROC).Length > 0)
            throw new UserError("Game đang mở. Tắt game rồi thử lại nhé.");
    }

    public static string Install(string dir)
    {
        EnsureGameClosed();
        string dw = Target(dir), bk = dw + ".ban_goc", tmp = dw + ".vi_tmp";
        // Khong chan theo kich thuoc: cu thu va, xdelta tu kiem ket qua (checksum + kich thuoc), sai thi game van nguyen.
        // Nguon va: ban sao luu neu con dung, con lai la chinh file hien tai (ban goc, hoac ban Steam vua cap nhat).
        string src = (Size(bk) == ORIG && Check(dir) != State.GameUpdated) ? bk : dw;

        string tool = Path.Combine(Path.GetTempPath(), "VietHoa_HeroAdventure");
        Directory.CreateDirectory(tool);
        string x3 = Path.Combine(tool, "xdelta3.exe"), patch = Path.Combine(tool, "vi.xdelta");
        Extract("xdelta3.exe", x3);
        Extract("vi.xdelta", patch);

        var psi = new ProcessStartInfo(x3, "-d -f -s \"" + src + "\" \"" + patch + "\" \"" + tmp + "\"");
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardError = true;
        string err; int code;
        using (var p = Process.Start(psi)) { err = p.StandardError.ReadToEnd(); p.WaitForExit(); code = p.ExitCode; }
        try { Directory.Delete(tool, true); } catch { }

        if (code != 0 || Size(tmp) != VI)
        {
            try { File.Delete(tmp); } catch { }
            throw new UserError(src == dw
                ? "File chữ của game khác bản gốc mà bản vá cần (có thể game vừa cập nhật lớn, hoặc đang là bản Việt hóa cũ mà mất file sao lưu), nên không vá được. Game vẫn nguyên như cũ. Dùng Verify integrity of game files trên Steam rồi cài lại, hoặc chờ bản Việt hóa mới."
                : "Vá không thành công, game vẫn nguyên như cũ. Chi tiết: " + (err.Trim().Length > 0 ? err.Trim() : "kích thước file sai"));
        }
        if (src == dw) File.Copy(dw, bk, true); // vá được nghĩa là dw đúng là bản gốc: giữ làm bản sao lưu
        File.Delete(dw);
        File.Move(tmp, dw);
        File.WriteAllText(dw + ".viethoa", VI.ToString());

        string self = Application.ExecutablePath, uninst = Path.Combine(dir, "Go_Viet_Hoa.exe");
        if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninst), StringComparison.OrdinalIgnoreCase))
            try { File.Copy(self, uninst, true); } catch { }
        return "Đã cài Việt hóa. Vào game, mở Cài đặt (Settings), chọn ngôn ngữ Tiếng Việt.";
    }

    public static string Uninstall(string dir)
    {
        EnsureGameClosed();
        string dw = Target(dir), bk = dw + ".ban_goc";
        if (Size(bk) != ORIG)
        {
            if (Size(dw) == ORIG) return "Game đang là bản gốc rồi.";
            throw new UserError("Không tìm thấy bản sao lưu config_assets_all.bundle.ban_goc. Trên Steam, bạn có thể dùng Verify integrity of game files để lấy lại bản gốc.");
        }
        if (Check(dir) == State.GameUpdated)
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

    static void Extract(string res, string to)
    {
        using (var s = Res(res)) using (var f = File.Create(to)) s.CopyTo(f);
    }

    const string REG = @"HKEY_CURRENT_USER\Software\VietHoaHeroAdventure";
    public static void SaveDir(string dir) { try { Registry.SetValue(REG, "LastDir", dir); } catch { } }

    // Thu muc game: co Wulin.exe va thu muc Wulin_Data
    static bool IsGame(string d)
    {
        try { return File.Exists(Path.Combine(d, "Wulin.exe")) && Directory.Exists(Path.Combine(d, "Wulin_Data")); }
        catch { return false; }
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
