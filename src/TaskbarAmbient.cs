using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static class Native
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttribData data);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct AccentPolicy { public int AccentState; public int AccentFlags; public int GradientColor; public int AnimationId; }
    [StructLayout(LayoutKind.Sequential)]
    public struct WindowCompositionAttribData { public int Attrib; public IntPtr Data; public int SizeOfData; }
}

// Makes the taskbar fully transparent (Windows 10/11) through the undocumented
// SetWindowCompositionAttribute API - built in, so no external tool is needed.
static class TaskbarTransparency
{
    const int WCA_ACCENT_POLICY = 19;
    const int ACCENT_ENABLE_BLURBEHIND = 3;   // zero tint below = fully clear

    public static void Apply()
    {
        // If TranslucentTB is installed and running, it already renders the taskbar
        // transparency reliably - don't fight it for control of the accent policy.
        if (System.Diagnostics.Process.GetProcessesByName("TranslucentTB").Length > 0) return;
        ApplyTo(Native.FindWindow("Shell_TrayWnd", null));
        IntPtr sec = IntPtr.Zero;
        while ((sec = Native.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            ApplyTo(sec);
    }

    static void ApplyTo(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        try
        {
            Native.AccentPolicy policy = new Native.AccentPolicy();
            policy.AccentState = ACCENT_ENABLE_BLURBEHIND;
            policy.AccentFlags = 2;
            policy.GradientColor = 0;
            int size = Marshal.SizeOf(policy);
            IntPtr p = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(policy, p, false);
            Native.WindowCompositionAttribData data = new Native.WindowCompositionAttribData();
            data.Attrib = WCA_ACCENT_POLICY;
            data.Data = p;
            data.SizeOfData = size;
            Native.SetWindowCompositionAttribute(h, ref data);
            Marshal.FreeHGlobal(p);
        }
        catch { }
    }
}
// Ambient taskbar: a bottom layer UNDER the taskbar mirrors the pixels hugging the taskbar,
// and an 8px top-most click-through "cap" covers the window-border/shadow strip that the
// transparent taskbar would otherwise reveal at its top edge.
class CapForm : Form
{
    public CapForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        SetStyle(ControlStyles.Opaque, true);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        TopMost = true;
        Opacity = 0.995;   // forces WS_EX_LAYERED (needed for click-through with WS_EX_TRANSPARENT)
        Visible = false;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x20;        // WS_EX_TRANSPARENT (click-through)
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Bitmap sm = AmbientForm.Smooth;
        if (sm != null)
        {
            int total = AmbientForm.BarHeight > 0 ? AmbientForm.BarHeight : 60;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
            // draw the full bar-height image into the form; the form clips it to its top 8px,
            // keeping the cap perfectly aligned with the layer below
            e.Graphics.DrawImage(sm, new Rectangle(0, 0, ClientSize.Width, total));
        }
        else e.Graphics.Clear(Color.FromArgb(10, 14, 20));
    }
}

class AmbientForm : Form
{
    public static Bitmap Smooth;
    public static int BarHeight = 60;

    Timer timer;
    IntPtr lastTaskbar;
    Rectangle bar = Rectangle.Empty;
    bool paintContent = false;
    CapForm cap;
    static readonly string[] DesktopClasses = { "Progman", "WorkerW", "SHELLDLL_DefView", "SysListView32" };

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80;
            cp.ExStyle |= 0x08000000;
            return cp;
        }
    }

    public AmbientForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        SetStyle(ControlStyles.Opaque, true);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        TopMost = false;
        cap = new CapForm();
        timer = new Timer();
        timer.Interval = 150;
        timer.Tick += delegate { Update2(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Update2();
        timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Smooth != null)
        {
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
            e.Graphics.DrawImage(Smooth, ClientRectangle);
        }
        else e.Graphics.Clear(Color.FromArgb(10, 14, 20));
    }

    string GetClassOf(IntPtr h)
    {
        if (h == IntPtr.Zero) return "";
        StringBuilder sb = new StringBuilder(256);
        Native.GetClassName(h, sb, 256);
        return sb.ToString();
    }

    bool IsDesktopClass(string cls)
    {
        if (cls == "") return true;
        foreach (string d in DesktopClasses) if (cls == d) return true;
        return false;
    }

    void Update2()
    {
        try
        {
            IntPtr h = Native.FindWindow("Shell_TrayWnd", null);
            if (h == IntPtr.Zero) { HideAll(); return; }
            if (h != lastTaskbar)
            {
                // new taskbar window (first run or Explorer restarted): (re)apply
                // transparency exactly once - repeated re-applying causes flicker
                lastTaskbar = h;
                try { TaskbarTransparency.Apply(); } catch { }
            }
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) return;
            Rectangle nr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (nr != bar)
            {
                bar = nr;
                BarHeight = bar.Height;
                Bounds = bar;
                cap.SetBounds(bar.Left, bar.Top, bar.Width, 8);
            }

            // who owns the pixels just above the taskbar?
            int py = bar.Top - 10; if (py < 0) py = 0;
            bool contentCovered = false;
            foreach (int fx in new int[] { bar.Left + bar.Width / 4, bar.Left + (bar.Width * 3) / 4 })
            {
                Native.POINT pt = new Native.POINT();
                pt.X = fx; pt.Y = py;
                IntPtr w = Native.WindowFromPoint(pt);
                if (!IsDesktopClass(GetClassOf(w))) { contentCovered = true; break; }
            }
            paintContent = contentCovered;

            if (!paintContent) { HideAll(); return; }
            if (!Visible) Visible = true;

            // fullscreen foreground (e.g. video): leave the taskbar area alone
            IntPtr fg = Native.GetForegroundWindow();
            Native.RECT fr;
            bool fgFullscreen = Native.GetWindowRect(fg, out fr)
                && fr.Top <= 0 && fr.Left <= 0 && fr.Bottom >= bar.Bottom && fr.Right >= bar.Right;

            int stripH = 48;
            int sy = bar.Top - stripH; if (sy < 0) sy = 0;
            int sh = bar.Top - sy; if (sh < 4) sh = 4;

            using (Bitmap full = new Bitmap(bar.Width, sh))
            {
                using (Graphics g = Graphics.FromImage(full))
                {
                    g.CopyFromScreen(bar.Left, sy, 0, 0, full.Size);
                }
                Bitmap small = new Bitmap(64, 8);
                using (Graphics g2 = Graphics.FromImage(small))
                {
                    g2.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g2.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g2.DrawImage(full, new Rectangle(0, 0, 64, 8), new Rectangle(0, 0, full.Width, full.Height), GraphicsUnit.Pixel);
                }
                if (Smooth != null) Smooth.Dispose();
                Smooth = small;
            }
            Invalidate();

            bool capWanted = !fgFullscreen;
            if (cap.Visible != capWanted) cap.Visible = capWanted;
            if (capWanted) cap.Invalidate();
        }
        catch { }
    }

    void HideAll()
    {
        if (Visible) Visible = false;
        if (cap.Visible) cap.Visible = false;
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        Native.SetProcessDPIAware();
        TaskbarTransparency.Apply();
        Application.EnableVisualStyles();
        Application.Run(new AmbientForm());
    }
}