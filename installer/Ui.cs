// Giao dien tu ve: cua so khong vien, nut bo goc co hover muot, icon vector, man Ung ho mo dan.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class G
{
    public static float K = 1f;
    public static int S(float v) { return (int)Math.Round(v * K); }

    public static readonly Color BG = Color.FromArgb(13, 13, 20), FIELD = Color.FromArgb(24, 24, 36),
        LINE = Color.FromArgb(46, 46, 66), LINE_HI = Color.FromArgb(72, 72, 100),
        RED = Color.FromArgb(214, 36, 46), RED_HI = Color.FromArgb(236, 64, 72),
        SEC = Color.FromArgb(32, 32, 48), SEC_HI = Color.FromArgb(46, 46, 68),
        TXT = Color.FromArgb(238, 238, 245), MUTED = Color.FromArgb(150, 150, 172),
        OK = Color.FromArgb(76, 208, 130), WARN = Color.FromArgb(246, 186, 70), ERR = Color.FromArgb(255, 96, 100),
        PINK = Color.FromArgb(255, 128, 136);

    public static Color Lerp(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static Font F(string family, float size, string fallback)
    {
        var f = new Font(family, size);
        return f.Name == family ? f : new Font(fallback, size);
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // Duong ve kieu SVG (chi M L C Z), toa do trong o 16x16
    public static GraphicsPath Svg(string d, float x, float y, float size)
    {
        var p = new GraphicsPath();
        var tok = Regex.Matches(d, @"[MLCZ]|-?[\d.]+");
        int i = 0; char cmd = 'M'; PointF cur = PointF.Empty, start = PointF.Empty;
        Func<PointF> pt = () =>
        {
            float a = float.Parse(tok[i++].Value, CultureInfo.InvariantCulture), b = float.Parse(tok[i++].Value, CultureInfo.InvariantCulture);
            return new PointF(x + a * size / 16f, y + b * size / 16f);
        };
        while (i < tok.Count)
        {
            string t = tok[i].Value;
            if (char.IsLetter(t[0]))
            {
                cmd = t[0]; i++;
                if (cmd == 'M') { p.StartFigure(); cur = start = pt(); cmd = 'L'; }
                else if (cmd == 'Z') { p.CloseFigure(); cur = start; }
                continue;
            }
            if (cmd == 'L') { var n = pt(); p.AddLine(cur, n); cur = n; }
            else if (cmd == 'C') { var a = pt(); var b = pt(); var c = pt(); p.AddBezier(cur, a, b, c); cur = c; }
            else i++;
        }
        return p;
    }

    public enum Ico { None, Play, Heart, Folder, Undo, Copy, Back, Min, Close, Download, Check }

    static readonly Dictionary<Ico, string> IcoPath = new Dictionary<Ico, string>
    {
        { Ico.Play, "M5 2.8 L13.2 8 L5 13.2 Z" },
        { Ico.Heart, "M8 13.6 C2.6 10.2 0.9 7.1 2.5 4.6 C3.9 2.5 6.7 2.7 8 4.9 C9.3 2.7 12.1 2.5 13.5 4.6 C15.1 7.1 13.4 10.2 8 13.6 Z" },
        { Ico.Folder, "M1.5 3.8 L6 3.8 L7.6 5.4 L14.5 5.4 L14.5 12.8 L1.5 12.8 Z" },
        { Ico.Undo, "M5.5 3 L2.5 6 L5.5 9 M2.5 6 L10 6 C12.6 6 14.2 7.8 14.2 9.9 C14.2 12 12.6 13.5 10 13.5 L6.5 13.5" },
        { Ico.Copy, "M5.5 5.5 L13.5 5.5 L13.5 14 L5.5 14 Z M3.2 10.8 L2.5 10.8 L2.5 2.5 L10.5 2.5 L10.5 3.2" },
        { Ico.Back, "M13.5 8 L2.5 8 M7 3.5 L2.5 8 L7 12.5" },
        { Ico.Min, "M3.5 8 L12.5 8" },
        { Ico.Close, "M3.8 3.8 L12.2 12.2 M12.2 3.8 L3.8 12.2" },
        { Ico.Download, "M8 1.8 L8 10.2 M4.4 6.8 L8 10.2 L11.6 6.8 M2.5 13.6 L13.5 13.6" },
        { Ico.Check, "M3.2 8.4 L6.6 11.8 L12.8 4.6" },
    };

    public static void DrawIcon(Graphics g, Ico ico, float x, float y, float size, Color c, float stroke)
    {
        if (ico == Ico.None) return;
        using (var p = Svg(IcoPath[ico], x, y, size))
        {
            if (ico == Ico.Play || ico == Ico.Heart) using (var b = new SolidBrush(c)) g.FillPath(b, p);
            else using (var pen = new Pen(c, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
        }
    }

    public static void Quality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    }
}

enum Kind { Primary, Secondary, Ghost, Title, TitleClose }

class Btn : Control, IButtonControl
{
    public Kind Kd; public G.Ico Icon;
    float hov; bool over, down;
    readonly System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer { Interval = 15 };

    public Btn(Kind k, G.Ico icon, string text, Rectangle bounds)
    {
        Kd = k; Icon = icon; Text = text; Bounds = bounds;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = k != Kind.Title && k != Kind.TitleClose;
        Font = k == Kind.Primary ? G.F("Bahnschrift SemiBold", 11f, "Segoe UI Semibold") : G.F("Bahnschrift", 11f, "Segoe UI");
        tm.Tick += (s, e) =>
        {
            float target = over ? 1f : 0f;
            hov += (target - hov) * 0.3f;
            if (Math.Abs(target - hov) < 0.02f) { hov = target; tm.Stop(); }
            Invalidate();
        };
    }

    void Kick() { tm.Start(); }
    protected override void OnMouseEnter(EventArgs e) { over = true; Kick(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; down = false; Kick(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { PerformClick(); e.Handled = true; } base.OnKeyDown(e); }

    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { if (Enabled && Visible) OnClick(EventArgs.Empty); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Quality(g);
        Color fill, fillH, border = Color.Empty, fg;
        switch (Kd)
        {
            case Kind.Primary: fill = G.RED; fillH = G.RED_HI; fg = Color.White; break;
            case Kind.Secondary: fill = G.SEC; fillH = G.SEC_HI; border = G.LINE; fg = G.TXT; break;
            case Kind.Ghost: fill = Color.FromArgb(0, 255, 96, 104); fillH = Color.FromArgb(34, 255, 96, 104); border = Color.FromArgb(120, 255, 96, 104); fg = G.PINK; break;
            case Kind.TitleClose: fill = Color.FromArgb(0, 232, 17, 35); fillH = Color.FromArgb(232, 17, 35); fg = Color.White; break;
            default: fill = Color.FromArgb(0, 255, 255, 255); fillH = Color.FromArgb(46, 255, 255, 255); fg = Color.White; break;
        }
        var c = G.Lerp(fill, fillH, hov);
        if (down) c = G.Lerp(c, Color.Black, 0.18f);
        if (!Enabled)
        {
            c = Kd == Kind.Primary ? Color.FromArgb(64, 30, 36) : Kd == Kind.Secondary ? Color.FromArgb(24, 24, 36) : c;
            fg = Color.FromArgb(104, 104, 124);
            if (!border.IsEmpty) border = Color.FromArgb(36, 36, 52);
        }

        bool title = Kd == Kind.Title || Kd == Kind.TitleClose;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var p = G.Round(r, title ? G.S(6) : G.S(10)))
        {
            if (c.A > 0) using (var b = new SolidBrush(c)) g.FillPath(b, p);
            if (!border.IsEmpty) using (var pen = new Pen(G.Lerp(border, G.LINE_HI, Kd == Kind.Secondary ? hov : 0))) g.DrawPath(pen, p);
            if (Focused && ShowFocusCues) using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), G.S(2))) g.DrawPath(pen, p);
        }

        float ic = G.S(title ? 14 : 16), gap = (Icon != G.Ico.None && Text.Length > 0) ? G.S(9) : 0;
        var ts = Text.Length > 0 ? TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
        float total = (Icon != G.Ico.None ? ic : 0) + gap + ts.Width;
        float x0 = (Width - total) / 2f + (down ? 0 : 0);
        float dy = down ? 1 : 0;
        G.DrawIcon(g, Icon, x0, (Height - ic) / 2f + dy, ic, fg, Math.Max(1.5f, G.K * 1.8f));
        if (ts.Width > 0)
            TextRenderer.DrawText(g, Text, Font, new Point((int)(x0 + (Icon != G.Ico.None ? ic : 0) + gap), (int)((Height - ts.Height) / 2f + dy)), fg, TextFormatFlags.NoPadding);
    }
}

enum St { Info, Ok, Warn, Err, Busy }

class StatusLine : Control
{
    St st = St.Info; public float Angle;
    public StatusLine()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI", 10f);
    }
    public void Set(St s, string text) { st = s; Text = text; Invalidate(); }
    public bool Busy { get { return st == St.Busy; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Quality(g);
        float d = G.S(18), y = G.S(1);
        var r = new RectangleF(0, y, d, d);
        Color c = st == St.Ok ? G.OK : st == St.Warn ? G.WARN : st == St.Err ? G.ERR : G.MUTED;
        if (st == St.Busy)
        {
            using (var p = new Pen(G.LINE, G.S(2))) g.DrawEllipse(p, G.S(1), y + G.S(1), d - G.S(2), d - G.S(2));
            using (var p = new Pen(G.RED, G.S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, G.S(1), y + G.S(1), d - G.S(2), d - G.S(2), Angle, 100);
        }
        else if (st == St.Info)
        {
            using (var p = new Pen(c, G.S(1.6f))) g.DrawEllipse(p, G.S(1), y + G.S(1), d - G.S(2), d - G.S(2));
            using (var b = new SolidBrush(c)) g.FillEllipse(b, d / 2 - G.S(2), y + d / 2 - G.S(2), G.S(4), G.S(4));
        }
        else
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            var ink = G.BG; float pw = G.S(2);
            if (st == St.Ok) G.DrawIcon(g, G.Ico.Check, G.S(3), y + G.S(3), d - G.S(6), ink, pw);
            else if (st == St.Err) G.DrawIcon(g, G.Ico.Close, G.S(4), y + G.S(4), d - G.S(8), ink, pw);
            else
            {
                using (var p = new Pen(ink, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, d / 2, y + G.S(4.5f), d / 2, y + G.S(10));
                using (var b = new SolidBrush(ink)) g.FillEllipse(b, d / 2 - G.S(1.3f), y + G.S(12), G.S(2.6f), G.S(2.6f));
            }
        }
        Color tc = st == St.Ok ? Color.FromArgb(190, 240, 210) : st == St.Warn ? Color.FromArgb(252, 222, 160) : st == St.Err ? Color.FromArgb(255, 178, 178) : G.TXT;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(G.S(28), 0, Width - G.S(28), Height), tc, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
    }
}

class Field : Control
{
    public TextBox Box;
    public bool Busy; public float Phase;
    bool over;
    public Field(Rectangle bounds)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent; Bounds = bounds; Cursor = Cursors.IBeam;
        Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = G.FIELD, ForeColor = G.TXT, Font = new Font("Segoe UI", 10.5f) };
        Box.Left = G.S(42); Box.Width = Width - G.S(56);
        Controls.Add(Box);
        Box.Top = (Height - Box.Height) / 2;
        Click += (s, e) => Box.Focus();
        Box.GotFocus += (s, e) => Invalidate();
        Box.LostFocus += (s, e) => Invalidate();
        Box.MouseEnter += (s, e) => { over = true; Invalidate(); };
        Box.MouseLeave += (s, e) => { over = false; Invalidate(); };
    }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; G.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var p = G.Round(r, G.S(10)))
        {
            using (var b = new SolidBrush(G.FIELD)) g.FillPath(b, p);
            bool f = Box.Focused;
            using (var pen = new Pen(f ? G.RED : over ? G.LINE_HI : G.LINE, f ? G.S(1.6f) : 1f)) g.DrawPath(pen, p);
            if (Busy)
            {
                g.SetClip(p);
                float w = Width / 3f, x = Phase * (Width + w) - w;
                using (var lg = new LinearGradientBrush(new RectangleF(x - 1, 0, w + 2, Height), Color.FromArgb(0, G.RED), G.RED, 0f))
                {
                    var bl = new ColorBlend(3);
                    bl.Colors = new[] { Color.FromArgb(0, G.RED), G.RED, Color.FromArgb(0, G.RED) };
                    bl.Positions = new[] { 0f, 0.5f, 1f };
                    lg.InterpolationColors = bl;
                    g.FillRectangle(lg, x, Height - G.S(3), w, G.S(3));
                }
                g.ResetClip();
            }
        }
        G.DrawIcon(g, G.Ico.Folder, G.S(14), (Height - G.S(16)) / 2f, G.S(16), Box.Focused ? G.TXT : G.MUTED, Math.Max(1.4f, G.K * 1.6f));
    }
}

class MainForm : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

    const string ACC = "109874900994", NAME = "NGUYEN VO THANH BAO";
    int W, H, ArtH;
    Bitmap artCache, donateLayer;
    Image qr = Image.FromStream(Core.Res("qr.png"));
    Field field; StatusLine status;
    Btn bBrowse, bMain, bUninst, bUnlock, bDonate, bMin, bClose, bCopy, bBack, bNew;
    const string REPO = "CongTuDanhNguoi/daihieplapchitruyen";
    Control[] mainCtl, donateCtl;
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 16 }, fadeTm = new System.Windows.Forms.Timer { Interval = 15 };
    bool busy, donate; float fade = 1f;
    Font fLabel = G.F("Bahnschrift SemiBold", 9f, "Segoe UI Semibold"), fHint = new Font("Segoe UI", 9f);

    public MainForm()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) G.K = g.DpiX / 96f; // khong dung CreateGraphics: no tao handle truoc khi co control
        Func<float, int> S = G.S;
        W = S(760); H = S(632); ArtH = S(436);
        Text = "Việt hóa Hero's Adventure: Road to Passion";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(W, H);
        BackColor = G.BG; ForeColor = G.TXT;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 10f);
        BuildArt();

        bMin = new Btn(Kind.Title, G.Ico.Min, "", new Rectangle(W - S(96), S(10), S(40), S(32)));
        bMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
        bClose = new Btn(Kind.TitleClose, G.Ico.Close, "", new Rectangle(W - S(52), S(10), S(40), S(32)));
        bClose.Click += (s, e) => Close();

        bNew = new Btn(Kind.Secondary, G.Ico.Download, "", new Rectangle(S(196), S(10), S(210), S(32))) { Visible = false };
        bNew.Click += (s, e) => UpdateSelf();

        field = new Field(new Rectangle(S(32), S(468), S(562), S(46)));
        field.Box.TextChanged += (s, e) => Refresh2();
        bBrowse = new Btn(Kind.Secondary, G.Ico.Folder, "Chọn", new Rectangle(S(604), S(468), S(124), S(46)));
        bBrowse.Click += (s, e) => Browse();
        status = new StatusLine { Bounds = new Rectangle(S(32), S(526), S(696), S(40)) };

        bDonate = new Btn(Kind.Ghost, G.Ico.Heart, "Ủng hộ", new Rectangle(S(32), S(570), S(136), S(46)));
        bDonate.Click += (s, e) => ShowDonate(true);
        bUnlock = new Btn(Kind.Secondary, G.Ico.Check, "Mở khóa thành tựu", new Rectangle(S(180), S(570), S(228), S(46))) { Visible = Core.HasUnlock };
        bUnlock.Click += (s, e) => Unlock();
        bUninst = new Btn(Kind.Secondary, G.Ico.Undo, "Gỡ Việt hóa", new Rectangle(S(420), S(570), S(150), S(46)));
        bUninst.Click += (s, e) => Run(false);
        bMain = new Btn(Kind.Primary, G.Ico.Download, "Cài Việt hóa", new Rectangle(S(580), S(570), S(148), S(46)));
        bMain.Click += (s, e) => { if (Core.Check(Dir) == Core.State.Installed) Close(); else Run(true); };

        bCopy = new Btn(Kind.Primary, G.Ico.Copy, "Chép số tài khoản", new Rectangle(S(48), S(402), S(206), S(46)));
        bCopy.Click += (s, e) => CopyAcc();
        bBack = new Btn(Kind.Secondary, G.Ico.Back, "Quay lại", new Rectangle(S(264), S(402), S(126), S(46)));
        bBack.Click += (s, e) => ShowDonate(false);

        mainCtl = new Control[] { field, bBrowse, status, bDonate, bUninst, bMain };
        donateCtl = new Control[] { bCopy, bBack };
        foreach (var c in donateCtl) c.Visible = false;
        Controls.AddRange(new Control[] { bMin, bClose, bNew, field, bBrowse, status, bDonate, bUnlock, bUninst, bMain, bCopy, bBack });
        AcceptButton = bMain;
        ActiveControl = bMain;

        anim.Tick += (s, e) =>
        {
            field.Phase = (field.Phase + 0.012f) % 1f; field.Invalidate();
            status.Angle = (status.Angle + 9) % 360; status.Invalidate();
        };
        fadeTm.Tick += (s, e) =>
        {
            fade = Math.Min(1f, fade + 0.14f);
            if (fade >= 1f) { fadeTm.Stop(); foreach (var c in donateCtl) c.Visible = true; bCopy.Focus(); }
            Invalidate();
        };

        AllowDrop = true; field.AllowDrop = true; field.Box.AllowDrop = true;
        foreach (Control c in new Control[] { this, field, field.Box })
        {
            c.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && !busy ? DragDropEffects.Copy : DragDropEffects.None;
            c.DragDrop += (s, e) =>
            {
                var f = ((string[])e.Data.GetData(DataFormats.FileDrop))[0];
                field.Box.Text = Directory.Exists(f) ? f : Path.GetDirectoryName(f);
            };
        }

        field.Box.Text = Core.FindGame();
        Refresh2();
        if (Dir.Length == 0) StartSearch();
        CheckUpdate();
    }

    string newTag = "", newSha = ""; bool updating;
    const string DL = "https://github.com/" + REPO + "/releases/latest/download/VietHoa_HeroAdventure.exe";

    // Bam "Co ban moi": tai va thay exe ngay trong cua so, mo ban moi. Loi thi bao va mo trinh duyet de tai tay.
    void UpdateSelf()
    {
        if (updating) return;
        updating = true; bNew.Text = "Đang tải 0%"; bNew.Invalidate();
        new Thread(() =>
        {
            string err = Core.SelfUpdate(DL, newSha, pc => BeginInvoke((Action)(() => { bNew.Text = "Đang tải " + pc + "%"; bNew.Invalidate(); })));
            BeginInvoke((Action)(() =>
            {
                if (err == null) { Application.Exit(); return; }
                updating = false; bNew.Text = "Có bản mới " + newTag; bNew.Invalidate();
                status.Set(St.Err, err + " Mở trang tải để tải tay.");
                try { Process.Start(new ProcessStartInfo(DL) { UseShellExecute = true }); } catch { }
            }));
        }) { IsBackground = true }.Start();
    }

    // Hoi GitHub ban Release moi nhat. Offline, loi mang hay bi gioi han luot goi thi im lang bo qua, khong bao loi.
    void CheckUpdate()
    {
        new Thread(() =>
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; // TLS 1.2, .NET 4 chua bat san
                var rq = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/" + REPO + "/releases/latest");
                rq.UserAgent = "VietHoa-HeroAdventure"; rq.Timeout = 6000;
                string json;
                using (var r = rq.GetResponse()) using (var sr = new StreamReader(r.GetResponseStream())) json = sr.ReadToEnd();
                var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (!m.Success || !Newer(m.Groups[1].Value, Ver.TAG)) return;
                string tag = m.Groups[1].Value;
                var dg = Regex.Match(json, "\"digest\"\\s*:\\s*\"sha256:([0-9a-fA-F]{64})\"");
                newTag = tag; newSha = dg.Success ? dg.Groups[1].Value : "";
                BeginInvoke((Action)(() => { bNew.Text = "Có bản mới " + tag; bNew.Visible = !donate; bNew.Invalidate(); }));
            }
            catch { }
        }) { IsBackground = true }.Start();
    }

    // "v0.10" > "v0.9": so tung so, khong so chuoi
    static bool Newer(string a, string b)
    {
        var x = Regex.Matches(a, "\\d+"); var y = Regex.Matches(b, "\\d+");
        for (int i = 0; i < Math.Max(x.Count, y.Count); i++)
        {
            long p = i < x.Count ? long.Parse(x[i].Value) : 0, q = i < y.Count ? long.Parse(y[i].Value) : 0;
            if (p != q) return p > q;
        }
        return false;
    }

    void StartSearch()
    {
        status.Set(St.Busy, "Đang tìm thư mục game trên máy…");
        anim.Start();
        new Thread(() =>
        {
            string d = Core.DeepFind();
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (!busy) anim.Stop();
                    if (Dir.Length > 0) return; // nguoi dung da tu nhap trong luc tim
                    if (d.Length > 0) field.Box.Text = d;
                    else status.Set(St.Info, "Không tự tìm thấy game. Bấm Chọn để chỉ tới thư mục game.");
                }));
            }
            catch (InvalidOperationException) { } // cua so da dong
        }) { IsBackground = true }.Start();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x20000;            // CS_DROPSHADOW
            cp.Style |= 0x20000 | 0x80000;       // WS_MINIMIZEBOX | WS_SYSMENU: thu nho tu taskbar
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int v = 2;
        try { DwmSetWindowAttribute(Handle, 33, ref v, 4); } catch { } // bo goc cua so (Win11)
        if (field != null) SendMessage(field.Box.Handle, 0x1501, (IntPtr)1, "Dán đường dẫn thư mục game vào đây");
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1)
        {
            var p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF)));
            if (donate || p.Y < ArtH) m.Result = (IntPtr)2; // keo tha cua so bang anh nen
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && donate) { ShowDonate(false); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void BuildArt()
    {
        var art = Image.FromStream(Core.Res("bg.png"));
        artCache = new Bitmap(W, H);
        using (var g = Graphics.FromImage(artCache))
        {
            G.Quality(g);
            g.Clear(G.BG);
            g.DrawImage(art, 0, 0, W, ArtH);
            var top = new Rectangle(0, 0, W, G.S(80));
            using (var lg = new LinearGradientBrush(top, Color.FromArgb(150, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f)) g.FillRectangle(lg, top);
            var fadeR = new Rectangle(0, G.S(392), W, ArtH - G.S(392) + 2);
            using (var lg = new LinearGradientBrush(fadeR, Color.FromArgb(0, G.BG), G.BG, 90f)) g.FillRectangle(lg, fadeR);

            // nhan "Ban Viet hoa"
            using (var f = G.F("Bahnschrift SemiBold", 9.5f, "Segoe UI Semibold"))
            {
                string t = "BẢN VIỆT HÓA";
                var sz = TextRenderer.MeasureText(t, f, Size.Empty, TextFormatFlags.NoPadding);
                var r = new RectangleF(G.S(16), G.S(14), sz.Width + G.S(34), sz.Height + G.S(14));
                using (var p = G.Round(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(Color.FromArgb(200, G.BG))) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawPath(pen, p);
                }
                using (var b = new SolidBrush(G.RED)) g.FillEllipse(b, r.X + G.S(12), r.Y + r.Height / 2 - G.S(4), G.S(8), G.S(8));
                TextRenderer.DrawText(g, t, f, new Point((int)r.X + G.S(26), (int)(r.Y + (r.Height - sz.Height) / 2)), Color.White, TextFormatFlags.NoPadding);
            }
        }
        art.Dispose();
    }

    void BuildDonate()
    {
        donateLayer = new Bitmap(W, H);
        using (var g = Graphics.FromImage(donateLayer))
        {
            G.Quality(g);
            g.DrawImage(artCache, 0, 0);
            using (var b = new SolidBrush(Color.FromArgb(232, G.BG))) g.FillRectangle(b, 0, 0, W, H);

            var card = new RectangleF(G.S(412), G.S(106), G.S(304), G.S(382));
            var glowR = RectangleF.Inflate(card, G.S(90), G.S(70));
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(glowR);
                using (var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(90, G.RED), SurroundColors = new[] { Color.FromArgb(0, G.RED) } })
                    g.FillEllipse(pb, glowR);
            }
            using (var p = G.Round(card, G.S(18)))
            {
                g.SetClip(p); g.DrawImage(qr, card); g.ResetClip();
                using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255))) g.DrawPath(pen, p);
            }
            using (var f = new Font("Segoe UI", 9.5f))
                TextRenderer.DrawText(g, "Quét bằng app ngân hàng bất kỳ", f, new Rectangle((int)card.X, (int)card.Bottom + G.S(12), (int)card.Width, G.S(22)), G.MUTED, TextFormatFlags.HorizontalCenter);

            int x = G.S(48), w = G.S(342);
            using (var f = G.F("Bahnschrift SemiBold", 10f, "Segoe UI Semibold"))
            {
                using (var b = new SolidBrush(G.PINK)) g.FillEllipse(b, x, G.S(120), G.S(8), G.S(8));
                TextRenderer.DrawText(g, "ỦNG HỘ NGƯỜI DỊCH", f, new Point(x + G.S(16), G.S(114)), G.PINK, TextFormatFlags.NoPadding);
            }
            using (var f = G.F("Bahnschrift SemiBold", 27f, "Segoe UI Semibold"))
                TextRenderer.DrawText(g, "Mời mình ly cà phê", f, new Point(x - G.S(2), G.S(138)), Color.White, TextFormatFlags.NoPadding);
            using (var f = new Font("Segoe UI", 10.5f))
                TextRenderer.DrawText(g, "Bản Việt hóa này miễn phí. Nếu nó giúp bạn chơi vui hơn, gửi mình ít tiền để mình Việt hóa tiếp game khác nhé. Bao nhiêu cũng quý.",
                    f, new Rectangle(x, G.S(194), w, G.S(84)), Color.FromArgb(205, 205, 220), TextFormatFlags.WordBreak);

            var acc = new RectangleF(x, G.S(292), w, G.S(92));
            using (var p = G.Round(acc, G.S(12)))
            {
                using (var b = new SolidBrush(G.FIELD)) g.FillPath(b, p);
                using (var pen = new Pen(G.LINE)) g.DrawPath(pen, p);
            }
            using (var f = new Font("Segoe UI", 9f))
            {
                TextRenderer.DrawText(g, "VietinBank  ·  Số tài khoản", f, new Point(x + G.S(18), G.S(306)), G.MUTED, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, NAME, f, new Point(x + G.S(18), G.S(358)), G.MUTED, TextFormatFlags.NoPadding);
            }
            using (var f = G.F("Bahnschrift SemiBold", 19f, "Segoe UI Semibold"))
                TextRenderer.DrawText(g, "1098 7490 0994", f, new Point(x + G.S(16), G.S(324)), Color.White, TextFormatFlags.NoPadding);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (!donate || fade < 1f)
        {
            g.DrawImageUnscaled(artCache, 0, 0);
            TextRenderer.DrawText(g, "THƯ MỤC GAME", fLabel, new Point(G.S(34), G.S(444)), G.MUTED, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Kéo thả thư mục vào cửa sổ cũng được", fHint, new Rectangle(G.S(300), G.S(442), G.S(428), G.S(20)), Color.FromArgb(110, 110, 132), TextFormatFlags.Right | TextFormatFlags.NoPadding);
        }
        if (!donate) return;
        if (fade >= 1f) { g.DrawImageUnscaled(donateLayer, 0, 0); return; }
        var cm = new ColorMatrix { Matrix33 = fade };
        using (var ia = new ImageAttributes())
        {
            ia.SetColorMatrix(cm);
            int dy = (int)((1 - fade) * G.S(10));
            g.DrawImage(donateLayer, new Rectangle(0, dy, W, H), 0, 0, W, H, GraphicsUnit.Pixel, ia);
        }
    }

    void ShowDonate(bool on)
    {
        if (busy && on) return;
        donate = on;
        foreach (var c in mainCtl) c.Visible = !on;
        bUnlock.Visible = !on && Core.HasUnlock;
        bNew.Visible = !on && bNew.Text.Length > 0;
        foreach (var c in donateCtl) c.Visible = false;
        if (on)
        {
            if (donateLayer == null) BuildDonate();
            fade = 0f; fadeTm.Start();
        }
        else { fadeTm.Stop(); fade = 1f; bDonate.Focus(); }
        Invalidate();
    }

    void CopyAcc()
    {
        try { Clipboard.SetText(ACC); } catch { return; }
        bCopy.Text = "Đã chép"; bCopy.Icon = G.Ico.Check;
        var t = new System.Windows.Forms.Timer { Interval = 1600 };
        t.Tick += (a, b) => { bCopy.Text = "Chép số tài khoản"; bCopy.Icon = G.Ico.Copy; t.Dispose(); };
        t.Start();
    }

    string Dir { get { return Core.Resolve(field.Box.Text); } }

    void Refresh2()
    {
        if (busy) return;
        var st = Core.Check(Dir);
        bool hasBk = st != Core.State.Empty && File.Exists(Path.Combine(Dir, @"Wulin_Data\StreamingAssets\aa\StandaloneWindows64\config_assets_all.bundle.ban_goc"));
        bool ok = st != Core.State.Empty && st != Core.State.NoGame;
        bMain.Text = st == Core.State.Installed ? "Xong" : "Cài Việt hóa";
        bMain.Icon = st == Core.State.Installed ? G.Ico.Check : G.Ico.Download;
        bMain.Enabled = ok;
        bUninst.Enabled = hasBk && ok;
        switch (st)
        {
            case Core.State.Empty: status.Set(St.Info, "Chọn thư mục game để bắt đầu."); break;
            case Core.State.NoGame: status.Set(St.Err, "Không thấy file chữ của game ở thư mục này. Bản Steam: chuột phải vào game, chọn Manage → Browse local files rồi chép đường dẫn vào ô trên."); break;
            case Core.State.Installed: status.Set(St.Ok, "Đã cài Việt hóa. Vào game, mở Cài đặt (Settings), chọn ngôn ngữ Tiếng Việt."); break;
            default: status.Set(St.Ok, "Tìm thấy game. Sẵn sàng cài."); break;
        }
    }

    void Browse()
    {
        using (var d = new OpenFileDialog { Title = "Chọn một file bất kỳ trong thư mục game (ví dụ Wulin.exe)", Filter = "Mọi file|*.*" })
        {
            if (Directory.Exists(Dir)) d.InitialDirectory = Dir;
            if (d.ShowDialog(this) == DialogResult.OK) field.Box.Text = Path.GetDirectoryName(d.FileName);
        }
    }

    void Unlock()
    {
        if (MessageBox.Show(this, "Mở khóa toàn bộ thành tựu và đồ giám?\n\nBộ cài thay 2 file save Global (GameGlobal, IllustratedHandbook) bằng bản đã mở khóa. File cũ của bạn được giữ lại với đuôi .truoc_mokhoa. Nhớ tắt game trước.", "Mở khóa thành tựu", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try { status.Set(St.Ok, Core.Unlock()); }
        catch (UserError e) { status.Set(St.Err, e.Message); }
        catch (Exception e) { status.Set(St.Err, "Không mở khóa được: " + e.Message); }
    }

    void Run(bool install)
    {
        if (!install && MessageBox.Show(this, "Gỡ Việt hóa và đưa game về bản gốc?", "Gỡ Việt hóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string dir = Dir;
        busy = true;
        foreach (var b in new[] { bMain, bUninst, bBrowse, bUnlock }) b.Enabled = false;
        field.Box.ReadOnly = true;
        status.Set(St.Busy, install ? "Đang vá dữ liệu chữ của game, chờ chừng một phút…" : "Đang trả game về bản gốc…");
        field.Busy = true; anim.Start();
        new Thread(() =>
        {
            string msg = null, err = null;
            try { msg = install ? Core.Install(dir) : Core.Uninstall(dir); }
            catch (UserError e) { err = e.Message; }
            catch (UnauthorizedAccessException) { err = "Không ghi được vào thư mục game. Chuột phải bộ cài, chọn Run as administrator rồi thử lại."; }
            catch (IOException e) { err = "Lỗi đọc ghi file (game đang mở hoặc ổ đầy?): " + e.Message; }
            catch (Exception e) { err = e.Message; }
            BeginInvoke((Action)(() =>
            {
                busy = false; anim.Stop(); field.Busy = false; field.Invalidate();
                field.Box.ReadOnly = false; bBrowse.Enabled = true; bUnlock.Enabled = true;
                Refresh2();
                if (err == null) Core.SaveDir(dir);
                if (err != null) status.Set(St.Err, err);
                else status.Set(St.Ok, msg);
                bMain.Focus();
            }));
        }) { IsBackground = true }.Start();
    }
}
