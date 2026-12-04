// Balance G / D  -  (c) TechVibe
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// ---------------------------------------------------------------- Audio (Core Audio COM)

[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    int RegisterControlChangeNotify(IntPtr p);
    int UnregisterControlChangeNotify(IntPtr p);
    int GetChannelCount(out uint count);
    int SetMasterVolumeLevel(float level, ref Guid ctx);
    int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
    int GetMasterVolumeLevel(out float level);
    int GetMasterVolumeLevelScalar(out float level);
    int SetChannelVolumeLevel(uint ch, float level, ref Guid ctx);
    int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
    int GetChannelVolumeLevel(uint ch, out float level);
    int GetChannelVolumeLevelScalar(uint ch, out float level);
}

[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    int Activate(ref Guid iid, uint clsCtx, IntPtr pParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumeratorCom { }

static class StereoBalance
{
    static IAudioEndpointVolume cached;

    static IAudioEndpointVolume Create()
    {
        IMMDeviceEnumerator en = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
        IMMDevice dev;
        Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(0, 1, out dev));
        Guid iid = typeof(IAudioEndpointVolume).GUID;
        object o;
        Marshal.ThrowExceptionForHR(dev.Activate(ref iid, 23, IntPtr.Zero, out o));
        return (IAudioEndpointVolume)o;
    }

    static IAudioEndpointVolume Vol()
    {
        if (cached == null) cached = Create();
        return cached;
    }

    public static void Reset() { cached = null; }

    static int GetCore(uint ch)
    {
        float v;
        Marshal.ThrowExceptionForHR(Vol().GetChannelVolumeLevelScalar(ch, out v));
        return (int)Math.Round(v * 100);
    }

    static void SetCore(uint ch, int percent)
    {
        Guid g = Guid.Empty;
        Marshal.ThrowExceptionForHR(Vol().SetChannelVolumeLevelScalar(ch, percent / 100f, ref g));
    }

    public static int Get(uint ch)
    {
        try { return GetCore(ch); }
        catch (Exception) { cached = null; return GetCore(ch); }
    }

    public static void Set(uint ch, int percent)
    {
        try { SetCore(ch, percent); }
        catch (Exception) { cached = null; SetCore(ch, percent); }
    }
}

static class Native
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}

// ---------------------------------------------------------------- Drawing helpers

static class Gfx
{
    public static GraphicsPath Round(Rectangle r, int rad)
    {
        GraphicsPath p = new GraphicsPath();
        int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Text with soft neon glow + dark shadow so it stays readable on any background
    public static void GlowText(Graphics g, string text, Font f, RectangleF r, Color c, Color glow)
    {
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.None;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            using (SolidBrush gb = new SolidBrush(Color.FromArgb(38, glow)))
            {
                for (int dx = -3; dx <= 3; dx += 3)
                    for (int dy = -3; dy <= 3; dy += 3)
                        if (dx != 0 || dy != 0)
                            g.DrawString(text, f, gb, new RectangleF(r.X + dx, r.Y + dy, r.Width, r.Height), sf);
            }
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                g.DrawString(text, f, sh, new RectangleF(r.X + 2, r.Y + 2, r.Width, r.Height), sf);
            using (SolidBrush mb = new SolidBrush(c))
                g.DrawString(text, f, mb, r, sf);
        }
    }

    public static void PlainText(Graphics g, string text, Font f, RectangleF r, Color c)
    {
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            using (SolidBrush mb = new SolidBrush(c))
                g.DrawString(text, f, mb, r, sf);
        }
    }
}

// ---------------------------------------------------------------- Settings (hotkeys)

class Settings
{
    public const int Count = 7;
    public static readonly string[] Ids = new string[] { "gup", "gdown", "dup", "ddown", "gmute", "dmute", "show" };
    public static readonly string[] Labels = new string[] {
        "Gauche : augmenter le volume",
        "Gauche : diminuer le volume",
        "Droit : augmenter le volume",
        "Droit : diminuer le volume",
        "Gauche : muet / réactiver",
        "Droit : muet / réactiver",
        "Afficher la fenêtre"
    };

    public int Step = 5;
    public bool OsdVertical;
    public bool OsdLocked;
    public int OsdX = -10000;
    public int OsdY = -10000;
    public uint[] Mods = new uint[Count];
    public uint[] Vks = new uint[Count];

    static string FilePath
    {
        get
        {
            return Path.Combine(Path.Combine(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TechVibe"), "BalanceGD"), "settings.ini");
        }
    }

    public static Settings Defaults()
    {
        Settings s = new Settings();
        for (int i = 0; i < Count; i++)
        {
            s.Mods[i] = 2 | 4; // Ctrl + Shift
            s.Vks[i] = (uint)Keys.F1 + (uint)i;
        }
        return s;
    }

    public static Settings Load()
    {
        Settings s = Defaults();
        try
        {
            if (File.Exists(FilePath))
            {
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1).Trim();
                    if (k == "step")
                    {
                        int n;
                        if (int.TryParse(v, out n) && n >= 1 && n <= 25) s.Step = n;
                    }
                    else if (k == "osdv") s.OsdVertical = (v == "1");
                    else if (k == "osdl") s.OsdLocked = (v == "1");
                    else if (k == "osdx") { int px; if (int.TryParse(v, out px)) s.OsdX = px; }
                    else if (k == "osdy") { int py; if (int.TryParse(v, out py)) s.OsdY = py; }
                    else
                    {
                        int idx = Array.IndexOf(Ids, k);
                        if (idx >= 0)
                        {
                            string[] p = v.Split(',');
                            uint m, vk;
                            if (p.Length == 2 && uint.TryParse(p[0], out m) && uint.TryParse(p[1], out vk))
                            {
                                s.Mods[idx] = m;
                                s.Vks[idx] = vk;
                            }
                        }
                    }
                }
            }
        }
        catch (Exception) { }
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            List<string> lines = new List<string>();
            lines.Add("step=" + Step);
            lines.Add("osdv=" + (OsdVertical ? "1" : "0"));
            lines.Add("osdl=" + (OsdLocked ? "1" : "0"));
            lines.Add("osdx=" + OsdX);
            lines.Add("osdy=" + OsdY);
            for (int i = 0; i < Count; i++)
                lines.Add(Ids[i] + "=" + Mods[i] + "," + Vks[i]);
            File.WriteAllLines(FilePath, lines.ToArray());
        }
        catch (Exception) { }
    }

    public static string Describe(uint mods, uint vk)
    {
        List<string> parts = new List<string>();
        if ((mods & 2) != 0) parts.Add("Ctrl");
        if ((mods & 1) != 0) parts.Add("Alt");
        if ((mods & 4) != 0) parts.Add("Shift");
        if ((mods & 8) != 0) parts.Add("Win");
        string k = ((Keys)vk).ToString();
        if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) k = k.Substring(1);
        parts.Add(k);
        return string.Join(" + ", parts.ToArray());
    }
}

// ---------------------------------------------------------------- On-screen display (for hotkeys)

class OsdForm : Form
{
    public Action<int, int> OnAdjust;   // (channel, +1 / -1)
    public Action<int> OnMute;          // (channel)
    public Action OnStateChanged;       // orientation / lock / position changed
    public bool Vertical;
    public bool Locked;
    public Point? SavedLocation;

    int[] v = new int[2];
    bool[] m = new bool[2];
    int active = -1;
    int hot = -1;
    Rectangle[] btn = new Rectangle[8];     // 0..5 = (-, +, mute) x (G, D) ; 6 = orientation ; 7 = lock
    Rectangle[] bars = new Rectangle[2];
    Rectangle[] letters = new Rectangle[2];
    Rectangle[] pcts = new Rectangle[2];
    Rectangle[] zones = new Rectangle[2];
    System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
    Font fLetter = new Font("Segoe UI", 16, FontStyle.Bold);
    Font fPct = new Font("Segoe UI", 12, FontStyle.Bold);
    Font fTitle = new Font("Segoe UI", 9, FontStyle.Bold);
    Font fBtn = new Font("Segoe UI", 9, FontStyle.Bold);
    Font fSign = new Font("Segoe UI", 14, FontStyle.Bold);

    public OsdForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(6, 16, 8);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        t.Interval = 2500;
        t.Tick += OnTick;
        ApplyLayout();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080; // NOACTIVATE | TOOLWINDOW
            return cp;
        }
    }

    public void ApplyLayout()
    {
        if (!Vertical)
        {
            ClientSize = new Size(420, 190);
            for (int i = 0; i < 2; i++)
            {
                int y = 30 + i * 52;
                zones[i] = new Rectangle(6, y - 4, 408, 52);
                letters[i] = new Rectangle(14, y, 28, 40);
                bars[i] = new Rectangle(50, y + 14, 118, 12);
                btn[i * 3 + 0] = new Rectangle(178, y + 4, 32, 32);
                btn[i * 3 + 1] = new Rectangle(214, y + 4, 32, 32);
                btn[i * 3 + 2] = new Rectangle(252, y + 4, 76, 32);
                pcts[i] = new Rectangle(332, y, 78, 40);
            }
            btn[6] = new Rectangle(14, 142, 192, 34);
            btn[7] = new Rectangle(214, 142, 192, 34);
        }
        else
        {
            ClientSize = new Size(246, 336);
            for (int i = 0; i < 2; i++)
            {
                int x = 10 + i * 118;
                zones[i] = new Rectangle(x - 4, 26, 116, 252);
                letters[i] = new Rectangle(x, 28, 108, 30);
                bars[i] = new Rectangle(x + 47, 64, 14, 86);
                pcts[i] = new Rectangle(x, 154, 108, 24);
                btn[i * 3 + 1] = new Rectangle(x + 4, 184, 100, 28);
                btn[i * 3 + 0] = new Rectangle(x + 4, 216, 100, 28);
                btn[i * 3 + 2] = new Rectangle(x + 4, 248, 100, 28);
            }
            btn[6] = new Rectangle(10, 292, 108, 32);
            btn[7] = new Rectangle(128, 292, 108, 32);
        }
        using (GraphicsPath p = Gfx.Round(new Rectangle(0, 0, Width, Height), 22))
        {
            Region old = Region;
            Region = new Region(p);
            if (old != null) old.Dispose();
        }
    }

    void KeepOnScreen()
    {
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        int x = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
        int y = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
        Location = new Point(x, y);
    }

    void ResetHide() { t.Stop(); t.Start(); }

    void OnTick(object sender, EventArgs e)
    {
        // never hide while the mouse is on the widget
        if (ClientRectangle.Contains(PointToClient(Cursor.Position))) return;
        t.Stop();
        hot = -1;
        Hide();
    }

    public void ShowLevels(int g, int d, bool mg, bool md, int act)
    {
        v[0] = g; v[1] = d; m[0] = mg; m[1] = md; active = act;
        if (!Visible)
        {
            Point loc;
            if (SavedLocation.HasValue) loc = SavedLocation.Value;
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                loc = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 70);
            }
            Location = loc;
            KeepOnScreen();
            Show();
        }
        Invalidate();
        ResetHide();
    }

    public void UpdateLevels(int g, int d, bool mg, bool md)
    {
        v[0] = g; v[1] = d; m[0] = mg; m[1] = md;
        Invalidate();
        ResetHide();
    }

    void Changed() { if (OnStateChanged != null) OnStateChanged(); }

    int Hit(Point p)
    {
        for (int i = 0; i < btn.Length; i++)
            if (btn[i].Contains(p)) return i;
        return -1;
    }

    void ClickButton(int id)
    {
        if (id < 6)
        {
            int ch = id / 3;
            int k = id % 3;
            active = ch;
            if (k == 0) { if (OnAdjust != null) OnAdjust(ch, -1); }
            else if (k == 1) { if (OnAdjust != null) OnAdjust(ch, 1); }
            else { if (OnMute != null) OnMute(ch); }
            Invalidate();
        }
        else if (id == 6)
        {
            Vertical = !Vertical;
            ApplyLayout();
            KeepOnScreen();
            SavedLocation = Location;
            Invalidate();
            Changed();
        }
        else
        {
            Locked = !Locked;
            Invalidate();
            Changed();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        ResetHide();
        int id = Hit(e.Location);
        if (id >= 0) { ClickButton(id); return; }
        if (!Locked)
        {
            // drag the window by any empty area (returns when the drag is finished)
            Native.ReleaseCapture();
            Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
            SavedLocation = Location;
            Changed();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int id = Hit(e.Location);
        if (id != hot) { hot = id; Invalidate(); }
        Cursor = (id >= 0) ? Cursors.Hand : (Locked ? Cursors.Default : Cursors.SizeAll);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hot != -1) { hot = -1; Invalidate(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        for (int ch = 0; ch < 2; ch++)
            if (zones[ch].Contains(e.Location) && OnAdjust != null)
            {
                active = ch;
                OnAdjust(ch, e.Delta > 0 ? 1 : -1);
                ResetHide();
            }
    }

    void DrawBtn(Graphics g, Rectangle r, string text, bool isHot, bool on, Font f)
    {
        using (GraphicsPath p = Gfx.Round(r, 8))
        {
            Color fill = on ? Color.FromArgb(isHot ? 235 : 205, 40, 150, 40) : Color.FromArgb(isHot ? 235 : 175, 16, 44, 20);
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
            using (Pen pen = new Pen(Color.FromArgb(isHot ? 255 : 190, 90, 255, 70), 1.5f)) g.DrawPath(pen, p);
        }
        Gfx.PlainText(g, text, f, new RectangleF(r.X, r.Y, r.Width, r.Height), Color.White);
    }

    void DrawBar(Graphics g, int i)
    {
        Rectangle bar = bars[i];
        using (GraphicsPath gp = Gfx.Round(bar, 6))
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 52, 40))) g.FillPath(b, gp);
            if (!m[i] && v[i] > 0)
            {
                GraphicsState st = g.Save();
                g.SetClip(gp, CombineMode.Intersect);
                if (!Vertical)
                {
                    int w = (int)(bar.Width * v[i] / 100.0);
                    using (LinearGradientBrush lb = new LinearGradientBrush(bar, Color.FromArgb(30, 190, 50), Color.FromArgb(180, 255, 60), LinearGradientMode.Horizontal))
                        g.FillRectangle(lb, bar.X, bar.Y, w, bar.Height);
                }
                else
                {
                    int h = (int)(bar.Height * v[i] / 100.0);
                    using (LinearGradientBrush lb = new LinearGradientBrush(bar, Color.FromArgb(180, 255, 60), Color.FromArgb(30, 190, 50), LinearGradientMode.Vertical))
                        g.FillRectangle(lb, bar.X, bar.Bottom - h, bar.Width, h);
                }
                g.Restore(st);
            }
            using (Pen bp = new Pen(Color.FromArgb(120, 90, 255, 80), 1f)) g.DrawPath(bp, gp);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (GraphicsPath p = Gfx.Round(new Rectangle(1, 1, Width - 3, Height - 3), 21))
        using (Pen pen = new Pen(Color.FromArgb(220, 90, 255, 70), 2f))
            g.DrawPath(pen, p);

        Gfx.PlainText(g, "BALANCE  -  TechVibe", fTitle, new RectangleF(0, 6, Width, 20), Color.FromArgb(150, 255, 120));

        string[] names = new string[] { "G", "D" };
        for (int i = 0; i < 2; i++)
        {
            Color lc = (i == active) ? Color.FromArgb(150, 255, 60) : Color.White;
            Gfx.PlainText(g, names[i], fLetter, letters[i], lc);
            DrawBar(g, i);
            Gfx.PlainText(g, m[i] ? "MUET" : (v[i] + " %"), fPct, pcts[i], Color.White);
            DrawBtn(g, btn[i * 3 + 0], "-", hot == i * 3 + 0, false, fSign);
            DrawBtn(g, btn[i * 3 + 1], "+", hot == i * 3 + 1, false, fSign);
            DrawBtn(g, btn[i * 3 + 2], m[i] ? "Réactiver" : "Muet", hot == i * 3 + 2, m[i], fBtn);
        }
        DrawBtn(g, btn[6], Vertical ? "Horizontal" : "Vertical", hot == 6, false, fBtn);
        DrawBtn(g, btn[7], Locked ? "Verrouillé" : "Déverrouillé", hot == 7, Locked, fBtn);
    }
}

// ---------------------------------------------------------------- Hotkey text box

class HotkeyBox : TextBox
{
    public uint Mods;
    public uint Vk;

    public HotkeyBox()
    {
        ReadOnly = true;
        BackColor = Color.FromArgb(18, 30, 20);
        ForeColor = Color.White;
        BorderStyle = BorderStyle.FixedSingle;
        TextAlign = HorizontalAlignment.Center;
        SetKey(0, 0);
    }

    public void SetKey(uint m, uint vk)
    {
        Mods = m;
        Vk = vk;
        Text = (vk == 0) ? "(aucun)" : Settings.Describe(m, vk);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!Focused) return base.ProcessCmdKey(ref msg, keyData);
        Keys key = keyData & Keys.KeyCode;
        uint mods = 0;
        if ((keyData & Keys.Alt) == Keys.Alt) mods |= 1;
        if ((keyData & Keys.Control) == Keys.Control) mods |= 2;
        if ((keyData & Keys.Shift) == Keys.Shift) mods |= 4;
        if ((Native.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x5C) & 0x8000) != 0) mods |= 8;
        if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
            return true;
        if (mods == 0)
        {
            if (key == Keys.Back || key == Keys.Delete) { SetKey(0, 0); return true; }
            return base.ProcessCmdKey(ref msg, keyData); // Tab / Esc / Enter keep working
        }
        if (mods == 4) return true; // Shift alone is not enough: it would block normal typing
        SetKey(mods, (uint)key);
        return true;
    }
}

// ---------------------------------------------------------------- Settings window

class SettingsForm : Form
{
    Settings cfg;
    HotkeyBox[] boxes = new HotkeyBox[Settings.Count];
    NumericUpDown step;

    Button MakeButton(string text, int x, int y, int w)
    {
        Button b = new Button();
        b.Text = text;
        b.Location = new Point(x, y);
        b.Size = new Size(w, 32);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(90, 255, 70);
        b.BackColor = Color.FromArgb(14, 40, 18);
        b.ForeColor = Color.White;
        b.Cursor = Cursors.Hand;
        return b;
    }

    public SettingsForm(Settings s)
    {
        cfg = s;
        Text = "Paramètres - TechVibe";
        ClientSize = new Size(620, 590);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(8, 16, 9);
        ForeColor = Color.FromArgb(230, 255, 230);
        Font = new Font("Segoe UI", 10);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

        Label title = new Label();
        title.Text = "Raccourcis clavier";
        title.Font = new Font("Segoe UI", 18, FontStyle.Bold);
        title.ForeColor = Color.FromArgb(130, 255, 60);
        title.Location = new Point(24, 14);
        title.Size = new Size(570, 40);
        Controls.Add(title);

        Label help = new Label();
        help.Text = "Cliquez dans une case puis appuyez sur la combinaison voulue (avec Ctrl, Alt ou Win).\r\nRetour arrière = effacer le raccourci.";
        help.Location = new Point(24, 56);
        help.Size = new Size(570, 44);
        help.ForeColor = Color.FromArgb(190, 220, 190);
        Controls.Add(help);

        for (int i = 0; i < Settings.Count; i++)
        {
            int y = 112 + i * 46;
            Label l = new Label();
            l.Text = Settings.Labels[i];
            l.Location = new Point(24, y + 4);
            l.Size = new Size(240, 24);
            Controls.Add(l);

            HotkeyBox hb = new HotkeyBox();
            hb.Location = new Point(270, y);
            hb.Size = new Size(220, 28);
            hb.SetKey(cfg.Mods[i], cfg.Vks[i]);
            boxes[i] = hb;
            Controls.Add(hb);

            Button clear = MakeButton("Effacer", 502, y - 2, 90);
            int idx = i;
            clear.Click += delegate { boxes[idx].SetKey(0, 0); };
            Controls.Add(clear);
        }

        Label sl = new Label();
        sl.Text = "Pas de réglage par raccourci (%)";
        sl.Location = new Point(24, 448);
        sl.Size = new Size(240, 24);
        Controls.Add(sl);

        step = new NumericUpDown();
        step.Minimum = 1;
        step.Maximum = 25;
        step.Value = cfg.Step;
        step.Location = new Point(270, 444);
        step.Size = new Size(80, 28);
        step.BackColor = Color.FromArgb(18, 30, 20);
        step.ForeColor = Color.White;
        Controls.Add(step);

        Button def = MakeButton("Par défaut", 24, 500, 130);
        def.Click += delegate
        {
            Settings d = Settings.Defaults();
            for (int i = 0; i < Settings.Count; i++) boxes[i].SetKey(d.Mods[i], d.Vks[i]);
            step.Value = d.Step;
        };
        Controls.Add(def);

        Button save = MakeButton("Enregistrer", 350, 500, 130);
        save.BackColor = Color.FromArgb(40, 150, 40);
        save.Click += OnSave;
        Controls.Add(save);

        Button cancel = MakeButton("Annuler", 492, 500, 100);
        cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(cancel);

        AcceptButton = save;
        CancelButton = cancel;

        Label credit = new Label();
        credit.Text = "© " + DateTime.Now.Year + " TechVibe. Tous droits réservés.";
        credit.ForeColor = Color.FromArgb(150, 255, 120);
        credit.TextAlign = ContentAlignment.MiddleCenter;
        credit.Location = new Point(0, 552);
        credit.Size = new Size(620, 24);
        Controls.Add(credit);
    }

    void OnSave(object sender, EventArgs e)
    {
        for (int i = 0; i < Settings.Count; i++)
            for (int j = i + 1; j < Settings.Count; j++)
                if (boxes[i].Vk != 0 && boxes[i].Vk == boxes[j].Vk && boxes[i].Mods == boxes[j].Mods)
                {
                    MessageBox.Show("Le même raccourci est utilisé deux fois :\n" + Settings.Describe(boxes[i].Mods, boxes[i].Vk),
                        "Raccourcis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
        for (int i = 0; i < Settings.Count; i++)
        {
            cfg.Mods[i] = boxes[i].Mods;
            cfg.Vks[i] = boxes[i].Vk;
        }
        cfg.Step = (int)step.Value;
        cfg.Save();
        DialogResult = DialogResult.OK;
        Close();
    }
}

// ---------------------------------------------------------------- Main window (1000 x 1000 design space)

class MainForm : Form
{
    public const string WindowTitle = "Balance G / D - TechVibe";
    public const int WM_SHOWME = 0x8001;
    const int WM_HOTKEY = 0x0312;

    static readonly Rectangle[] Panels = new Rectangle[] { new Rectangle(30, 170, 210, 660), new Rectangle(760, 170, 210, 660) };
    const int TrackTop = 330;
    const int TrackBottom = 700;
    static readonly Rectangle BtnOk = new Rectangle(330, 880, 160, 50);
    static readonly Rectangle BtnSettings = new Rectangle(510, 880, 160, 50);

    Settings cfg;
    int[] vol = new int[2];
    bool[] muted = new bool[2];
    int drag = -1;
    int hover = -1;
    Bitmap bg;
    Bitmap bgDraw;
    float scale = 1f;
    NotifyIcon tray;
    OsdForm osd;
    string status;
    System.Windows.Forms.Timer statusTimer;
    bool quitting;
    bool balloonShown;
    bool settingsOpen;
    string hkFailed = "";
    bool ready;
    bool resizing;

    Font fTitle = new Font("Segoe UI", 40, FontStyle.Bold);
    Font fSub = new Font("Segoe UI", 14, FontStyle.Bold);
    Font fBig = new Font("Segoe UI", 44, FontStyle.Bold);
    Font fName = new Font("Segoe UI", 15, FontStyle.Bold);
    Font fPct = new Font("Segoe UI", 26, FontStyle.Bold);
    Font fBtn = new Font("Segoe UI", 14, FontStyle.Bold);
    Font fSmall = new Font("Segoe UI", 10, FontStyle.Bold);
    Font fCredit = new Font("Segoe UI", 12, FontStyle.Bold);

    public MainForm(int g, int d)
    {
        cfg = Settings.Load();
        vol[0] = g;
        vol[1] = d;

        Text = WindowTitle;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(320, 360);
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

        LoadBackground();
        ComputeScale();

        statusTimer = new System.Windows.Forms.Timer();
        statusTimer.Tick += delegate { statusTimer.Stop(); status = null; Invalidate(); };

        BuildTray();
        osd = new OsdForm();
        osd.Vertical = cfg.OsdVertical;
        osd.Locked = cfg.OsdLocked;
        osd.ApplyLayout();
        if (cfg.OsdX > -10000) osd.SavedLocation = new Point(cfg.OsdX, cfg.OsdY);
        osd.OnAdjust = delegate(int ch, int dir) { RefreshFromSystem(); ApplyValue(ch, vol[ch] + dir * cfg.Step); };
        osd.OnMute = delegate(int ch) { RefreshFromSystem(); ToggleMute(ch); };
        osd.OnStateChanged = delegate
        {
            cfg.OsdVertical = osd.Vertical;
            cfg.OsdLocked = osd.Locked;
            cfg.OsdX = osd.Left;
            cfg.OsdY = osd.Top;
            cfg.Save();
        };

        IntPtr h = Handle; // create the handle now so hotkeys are registered even if the window is hidden
        ready = true;
    }

    // ----- setup

    void LoadBackground()
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("bg.jpg"))
            {
                if (s != null)
                    using (Bitmap tmp = new Bitmap(s))
                        bg = new Bitmap(tmp);
            }
        }
        catch (Exception) { }
    }

    void ComputeScale()
    {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(1000, 1000);
        int ncH = Height - ClientSize.Height;
        int ncW = Width - ClientSize.Width;
        scale = Math.Min(1f, Math.Min((wa.Height - ncH) / 1000f, (wa.Width - ncW) / 1000f));
        if (scale <= 0.2f) scale = 0.2f;
        int side = (int)(1000 * scale);
        ClientSize = new Size(side, side);

        bgDraw = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(bgDraw))
        {
            if (bg != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bg, 0, 0, side, side);
            }
            else g.Clear(Color.Black);
        }
    }

    void BuildTray()
    {
        tray = new NotifyIcon();
        tray.Text = "Balance G / D - TechVibe";
        tray.Icon = (Icon != null) ? Icon : SystemIcons.Application;
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("Ouvrir", null, delegate { ShowMain(); });
        menu.Items.Add("Paramètres…", null, delegate { OpenSettings(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quitter", null, delegate { Quit(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { ShowMain(); };
        tray.Visible = true;
    }

    // ----- hotkeys

    string RegisterHotkeys()
    {
        List<string> failed = new List<string>();
        for (int i = 0; i < Settings.Count; i++)
        {
            Native.UnregisterHotKey(Handle, i + 1);
            if (cfg.Vks[i] == 0) continue;
            if (!Native.RegisterHotKey(Handle, i + 1, cfg.Mods[i], cfg.Vks[i]))
                failed.Add(Settings.Describe(cfg.Mods[i], cfg.Vks[i]));
        }
        return string.Join(", ", failed.ToArray());
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        hkFailed = RegisterHotkeys();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        for (int i = 0; i < Settings.Count; i++) Native.UnregisterHotKey(Handle, i + 1);
        base.OnHandleDestroyed(e);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (hkFailed.Length > 0)
            ShowStatus("Raccourcis déjà utilisés par un autre programme : " + hkFailed, 7000);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) { HandleHotkey(m.WParam.ToInt32() - 1); return; }
        if (m.Msg == WM_SHOWME) { ShowMain(); return; }
        base.WndProc(ref m);
    }

    void HandleHotkey(int idx)
    {
        if (idx == 6) { ShowMain(); return; }
        if (idx < 0 || idx > 5) return;
        RefreshFromSystem();
        int ch = (idx == 0 || idx == 1 || idx == 4) ? 0 : 1;
        if (idx == 0 || idx == 2) ApplyValue(ch, vol[ch] + cfg.Step);
        else if (idx == 1 || idx == 3) ApplyValue(ch, vol[ch] - cfg.Step);
        else ToggleMute(ch);
        osd.ShowLevels(vol[0], vol[1], muted[0], muted[1], ch);
    }

    // ----- volume logic

    void RefreshFromSystem()
    {
        StereoBalance.Reset();
        for (int ch = 0; ch < 2; ch++)
        {
            try
            {
                int a = StereoBalance.Get((uint)ch);
                if (muted[ch] && a == 0) continue;
                muted[ch] = false;
                vol[ch] = a;
            }
            catch (Exception) { }
        }
    }

    void ApplyValue(int ch, int v)
    {
        if (v < 0) v = 0;
        if (v > 100) v = 100;
        if (v == vol[ch] && !muted[ch]) return;
        vol[ch] = v;
        muted[ch] = false;
        try { StereoBalance.Set((uint)ch, v); }
        catch (Exception ex) { ShowStatus("Le pilote audio refuse ce réglage : " + ex.Message, 5000); }
        InvalidateDesign(Panels[ch]);
    }

    void ToggleMute(int ch)
    {
        try
        {
            if (!muted[ch]) { StereoBalance.Set((uint)ch, 0); muted[ch] = true; }
            else { StereoBalance.Set((uint)ch, vol[ch]); muted[ch] = false; }
        }
        catch (Exception ex) { ShowStatus("Le pilote audio refuse ce réglage : " + ex.Message, 5000); }
        InvalidateDesign(Panels[ch]);
    }

    void ApplyAll()
    {
        try
        {
            for (int ch = 0; ch < 2; ch++) StereoBalance.Set((uint)ch, muted[ch] ? 0 : vol[ch]);
            ShowStatus("Réglages appliqués  (G " + (muted[0] ? "muet" : vol[0] + "%") + "  /  D " + (muted[1] ? "muet" : vol[1] + "%") + ")", 2500);
        }
        catch (Exception ex) { ShowStatus("Échec : " + ex.Message, 5000); }
    }

    // ----- window / tray

    public void ShowMain()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    void OpenSettings()
    {
        if (settingsOpen) return;
        settingsOpen = true;
        try
        {
            using (SettingsForm f = new SettingsForm(cfg))
            {
                DialogResult r = Visible ? f.ShowDialog(this) : f.ShowDialog();
                if (r == DialogResult.OK)
                {
                    string failed = RegisterHotkeys();
                    if (failed.Length > 0)
                        MessageBox.Show("Ces raccourcis sont déjà utilisés par un autre programme :\n" + failed,
                            "Raccourcis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else
                        ShowStatus("Raccourcis enregistrés", 2000);
                }
            }
        }
        finally { settingsOpen = false; }
    }

    void Quit()
    {
        quitting = true;
        tray.Visible = false;
        tray.Dispose();
        Application.Exit();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!quitting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            if (!balloonShown)
            {
                balloonShown = true;
                tray.ShowBalloonTip(3000, "Balance G / D", "L'application reste active en arrière-plan : utilisez vos raccourcis clavier.", ToolTipIcon.Info);
            }
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (drag < 0)
        {
            RefreshFromSystem();
            Invalidate();
        }
    }

    void ShowStatus(string s, int ms)
    {
        status = s;
        statusTimer.Stop();
        statusTimer.Interval = ms;
        statusTimer.Start();
        Invalidate();
    }

    void InvalidateDesign(Rectangle r)
    {
        if (osd != null && osd.Visible) osd.UpdateLevels(vol[0], vol[1], muted[0], muted[1]);
        Invalidate(new Rectangle((int)(r.X * scale) - 4, (int)(r.Y * scale) - 4, (int)(r.Width * scale) + 8, (int)(r.Height * scale) + 8));
    }

    // ----- mouse

    Point D(Point p) { return new Point((int)(p.X / scale), (int)(p.Y / scale)); }

    static Rectangle TrackHit(int ch)
    {
        int cx = Panels[ch].X + Panels[ch].Width / 2;
        return new Rectangle(cx - 40, TrackTop - 26, 80, TrackBottom - TrackTop + 52);
    }

    static Rectangle MuteBtn(int ch)
    {
        return new Rectangle(Panels[ch].X + 30, 770, 150, 40);
    }

    int HitButton(Point p)
    {
        if (BtnOk.Contains(p)) return 0;
        if (BtnSettings.Contains(p)) return 1;
        if (MuteBtn(0).Contains(p)) return 2;
        if (MuteBtn(1).Contains(p)) return 3;
        return -1;
    }

    void SetFromY(int ch, int y)
    {
        int v = (int)Math.Round((TrackBottom - y) * 100.0 / (TrackBottom - TrackTop));
        ApplyValue(ch, v);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Point p = D(e.Location);
        for (int ch = 0; ch < 2; ch++)
        {
            if (TrackHit(ch).Contains(p))
            {
                drag = ch;
                Capture = true;
                SetFromY(ch, p.Y);
                return;
            }
        }
        int b = HitButton(p);
        if (b == 0) ApplyAll();
        else if (b == 1) OpenSettings();
        else if (b == 2) ToggleMute(0);
        else if (b == 3) ToggleMute(1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point p = D(e.Location);
        if (drag >= 0) { SetFromY(drag, p.Y); return; }
        int h = HitButton(p);
        bool hand = h >= 0 || TrackHit(0).Contains(p) || TrackHit(1).Contains(p);
        Cursor = hand ? Cursors.Hand : Cursors.Default;
        if (h != hover) { hover = h; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        drag = -1;
        Capture = false;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (hover != -1) { hover = -1; Invalidate(); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Point p = D(e.Location);
        for (int ch = 0; ch < 2; ch++)
            if (Panels[ch].Contains(p))
                ApplyValue(ch, vol[ch] + (e.Delta > 0 ? cfg.Step : -cfg.Step));
    }

    // ----- painting

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!ready || resizing || WindowState == FormWindowState.Minimized) return;

        int side = Math.Max(300, Math.Min(ClientSize.Width, ClientSize.Height));
        resizing = true;
        ClientSize = new Size(side, side);
        resizing = false;

        scale = side / 1000f;
        if (bgDraw != null) bgDraw.Dispose();
        bgDraw = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(bgDraw))
        {
            if (bg != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(bg, 0, 0, side, side);
            }
            else g.Clear(Color.Black);
        }
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        if (bgDraw != null) g.DrawImage(bgDraw, 0, 0, bgDraw.Width, bgDraw.Height); else g.Clear(Color.Black);
        g.ScaleTransform(scale, scale);

        Color lime = Color.FromArgb(130, 255, 50);
        Gfx.GlowText(g, "BALANCE  G / D", fTitle, new RectangleF(0, 38, 1000, 74), Color.White, lime);
        Gfx.GlowText(g, "Réglage séparé du volume gauche et droit", fSub, new RectangleF(0, 108, 1000, 30), Color.FromArgb(200, 255, 190), lime);

        DrawChannel(g, 0, "G", "Gauche");
        DrawChannel(g, 1, "D", "Droit");

        if (status != null)
            Gfx.GlowText(g, status, fSmall, new RectangleF(0, 838, 1000, 34), Color.FromArgb(190, 255, 130), lime);

        DrawButton(g, BtnOk, "OK", true, hover == 0);
        DrawButton(g, BtnSettings, "Paramètres", false, hover == 1);

        Gfx.GlowText(g, "Fermer la fenêtre = l'application reste active dans la barre système (raccourcis clavier actifs)", fSmall,
            new RectangleF(0, 936, 1000, 24), Color.FromArgb(215, 240, 215), lime);
        Gfx.GlowText(g, "© " + DateTime.Now.Year + " TechVibe. Tous droits réservés.", fCredit,
            new RectangleF(0, 960, 1000, 30), Color.White, lime);
    }

    void DrawButton(Graphics g, Rectangle r, string text, bool primary, bool hot)
    {
        using (GraphicsPath p = Gfx.Round(r, 14))
        {
            if (primary)
            {
                Color a = hot ? Color.FromArgb(190, 255, 110) : Color.FromArgb(150, 255, 60);
                Color b = hot ? Color.FromArgb(50, 220, 70) : Color.FromArgb(30, 190, 50);
                using (LinearGradientBrush lb = new LinearGradientBrush(r, a, b, 90f)) g.FillPath(lb, p);
            }
            else
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(hot ? 215 : 170, 6, 20, 8))) g.FillPath(sb, p);
            }
            using (Pen pen = new Pen(Color.FromArgb(hot ? 255 : 210, 90, 255, 70), 2f)) g.DrawPath(pen, p);
        }
        RectangleF tr = new RectangleF(r.X, r.Y, r.Width, r.Height);
        if (primary) Gfx.PlainText(g, text, fBtn, tr, Color.FromArgb(4, 24, 6));
        else Gfx.GlowText(g, text, fBtn, tr, Color.White, Color.FromArgb(130, 255, 50));
    }

    void DrawChannel(Graphics g, int ch, string letter, string name)
    {
        Rectangle pr = Panels[ch];
        int cx = pr.X + pr.Width / 2;
        bool m = muted[ch];
        Color accent = m ? Color.FromArgb(170, 170, 170) : Color.FromArgb(130, 255, 50);

        // glass panel
        using (GraphicsPath p = Gfx.Round(pr, 30))
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 3, 12, 5))) g.FillPath(b, p);
            using (Pen pen = new Pen(Color.FromArgb(180, 70, 255, 60), 2f)) g.DrawPath(pen, p);
        }

        Gfx.GlowText(g, letter, fBig, new RectangleF(pr.X, pr.Y + 14, pr.Width, 70), Color.White, accent);
        Gfx.GlowText(g, name, fName, new RectangleF(pr.X, pr.Y + 84, pr.Width, 28), Color.FromArgb(205, 255, 195), accent);

        // slider groove
        Rectangle groove = new Rectangle(cx - 9, TrackTop, 18, TrackBottom - TrackTop);
        int ty = TrackBottom - (int)((TrackBottom - TrackTop) * vol[ch] / 100.0);

        using (Pen tp = new Pen(Color.FromArgb(120, 170, 255, 160), 1.5f))
        {
            for (int i = 0; i <= 10; i++)
            {
                int y = TrackBottom - (TrackBottom - TrackTop) * i / 10;
                int len = (i % 5 == 0) ? 16 : 9;
                g.DrawLine(tp, cx - 14 - len, y, cx - 14, y);
                g.DrawLine(tp, cx + 14, y, cx + 14 + len, y);
            }
        }

        using (GraphicsPath gp = Gfx.Round(groove, 9))
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(225, 18, 26, 18))) g.FillPath(b, gp);
            if (vol[ch] > 0)
            {
                GraphicsState st = g.Save();
                g.SetClip(gp, CombineMode.Intersect);
                Color top = m ? Color.FromArgb(150, 150, 150) : Color.FromArgb(190, 255, 60);
                Color bot = m ? Color.FromArgb(70, 70, 70) : Color.FromArgb(20, 170, 40);
                using (LinearGradientBrush lb = new LinearGradientBrush(groove, top, bot, LinearGradientMode.Vertical))
                    g.FillRectangle(lb, groove.X, ty, groove.Width, TrackBottom - ty);
                g.Restore(st);
            }
            using (Pen pen = new Pen(Color.FromArgb(160, 90, 255, 80), 1.5f)) g.DrawPath(pen, gp);
        }

        // thumb
        using (SolidBrush glow1 = new SolidBrush(Color.FromArgb(40, accent)))
            g.FillEllipse(glow1, cx - 27, ty - 27, 54, 54);
        using (SolidBrush glow2 = new SolidBrush(Color.FromArgb(70, accent)))
            g.FillEllipse(glow2, cx - 21, ty - 21, 42, 42);
        using (SolidBrush tb = new SolidBrush(Color.FromArgb(245, 250, 245)))
            g.FillEllipse(tb, cx - 16, ty - 16, 32, 32);
        using (Pen tpn = new Pen(accent, 3f))
            g.DrawEllipse(tpn, cx - 16, ty - 16, 32, 32);

        // value + mute
        Gfx.GlowText(g, m ? "MUET" : (vol[ch] + " %"), fPct, new RectangleF(pr.X, 712, pr.Width, 48), Color.White, accent);
        DrawButton(g, MuteBtn(ch), m ? "Réactiver" : "Muet", false, hover == 2 + ch);
    }
}

// ---------------------------------------------------------------- Entry point

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        System.Threading.Mutex mtx = new System.Threading.Mutex(true, "TechVibe.BalanceGD.SingleInstance", out created);
        if (!created)
        {
            IntPtr h = Native.FindWindow(null, MainForm.WindowTitle);
            if (h != IntPtr.Zero) Native.PostMessage(h, MainForm.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        int g, d;
        try
        {
            g = StereoBalance.Get(0);
            d = StereoBalance.Get(1);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible de lire le volume.\n" + ex.Message, "Balance G / D - TechVibe");
            return;
        }

        Application.Run(new MainForm(g, d));
        GC.KeepAlive(mtx);
    }
}
