using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

static class Native
{
    public const uint GA_ROOT = 2;
    public const int GWL_EXSTYLE = -20;
    public const byte AC_SRC_OVER = 0;
    public const byte AC_SRC_ALPHA = 1;
    public const int ULW_ALPHA = 2;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    public static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        IntPtr hwnd,
        IntPtr hdcDst,
        ref POINT pptDst,
        ref SIZE psize,
        IntPtr hdcSrc,
        ref POINT pptSrc,
        int crKey,
        ref BLENDFUNCTION pblend,
        int dwFlags);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(IntPtr hDC);
    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObj);
    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr hObj);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    public static bool PresentLayeredWindow(IntPtr hwnd, Bitmap pArgbBmp, int x, int y)
    {
        if (hwnd == IntPtr.Zero || pArgbBmp == null) return false;
        IntPtr screenDC = IntPtr.Zero;
        IntPtr memDC = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldBitmap = IntPtr.Zero;
        try
        {
            screenDC = GetDC(IntPtr.Zero);
            if (screenDC == IntPtr.Zero) return false;
            memDC = CreateCompatibleDC(screenDC);
            if (memDC == IntPtr.Zero) return false;
            hBitmap = pArgbBmp.GetHbitmap(Color.FromArgb(0));
            oldBitmap = SelectObject(memDC, hBitmap);

            POINT ptDst = new POINT();
            ptDst.X = x;
            ptDst.Y = y;
            SIZE size = new SIZE();
            size.cx = pArgbBmp.Width;
            size.cy = pArgbBmp.Height;
            POINT ptSrc = new POINT();
            ptSrc.X = 0;
            ptSrc.Y = 0;
            BLENDFUNCTION blend = new BLENDFUNCTION();
            blend.BlendOp = AC_SRC_OVER;
            blend.BlendFlags = 0;
            blend.SourceConstantAlpha = 255;
            blend.AlphaFormat = AC_SRC_ALPHA;

            return UpdateLayeredWindow(
                hwnd, screenDC, ref ptDst, ref size,
                memDC, ref ptSrc, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            if (memDC != IntPtr.Zero && oldBitmap != IntPtr.Zero) SelectObject(memDC, oldBitmap);
            if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
            if (memDC != IntPtr.Zero) DeleteDC(memDC);
            if (screenDC != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDC);
        }
    }
}

// 顶部 8px 置顶点击穿透“补丁条”：采用 UpdateLayeredWindow 逐像素 Alpha，
// 仅在有窗口覆盖的列生效，底部 3px 柔和羽化，用于遮盖透明任务栏露出的窗口阴影黑线。
class CapForm : Form
{
    public CapForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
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
            cp.ExStyle |= 0x80000;     // WS_EX_LAYERED (UpdateLayeredWindow)
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // 所有绘制均通过 UpdateLayeredWindow 完成，此处留空避免干扰分层窗口
    }

    public void Present(Bitmap capBmp, int x, int y)
    {
        if (IsDisposed || capBmp == null) return;
        if (!Visible) Visible = true;
        Native.PresentLayeredWindow(Handle, capBmp, x, y);
    }
}

class AmbientForm : Form
{
    const int SmallW = 64;
    const int SmallH = 8;
    const int SmallPixels = SmallW * SmallH;
    const int ByteCount = SmallPixels * 4;
    const int StripHeight = 28;
    const int CapHeight = 8;
    const int SampleIntervalMs = 150;
    const int AnimIntervalMs = 16;
    const int FullscreenExitCooldownMs = 220;
    const float FadeDurationMs = 110.0f;
    const float FadeBand = 0.65f;
    const int FadeNone = 0;
    const int FadeIn = 1;
    const int FadeOut = 2;
    const float LerpAlpha = 0.25f;

    // 方案 A（轻盈微雾版）：顶边无缝衔接、主体仅极轻柔压暗，仅右下角托盘区局部柔和暗晕护字
    const float DarkTaskbarBrightThreshold = 0.52f;
    const float DarkTaskbarGlobalDarken = 0.18f;
    const float DarkTaskbarTrayExtraDarken = 0.24f;
    const float DesaturateKeep = 0.88f;
    const int ThemeCheckIntervalMs = 3000;

    static readonly float[] VerticalScrim = { 0.00f, 0.25f, 0.55f, 0.80f, 0.95f, 1.00f, 1.00f, 1.00f };
    static readonly float[] CapFeather = { 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 0.72f, 0.40f, 0.14f };
    static readonly string[] DesktopClasses = { "Progman", "WorkerW", "SHELLDLL_DefView", "SysListView32" };
    static readonly string[] NonFullscreenShellClasses =
    {
        "XamlExplorerHostIslandWindow",
        "TaskListThumbnailWnd",
        "Windows.UI.Core.CoreWindow",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "MultitaskingViewFrame",
        "TaskSwitcherWnd",
        "ForegroundStaging"
    };

    Timer timer;
    CapForm cap;
    Rectangle bar = Rectangle.Empty;

    Bitmap fullBmp;
    Graphics fullG;
    Bitmap sampleBmp;
    Graphics sampleG;
    Bitmap displayBmp;
    Bitmap renderBmp;
    Graphics renderG;
    Bitmap capRenderBmp;
    byte[] capRowBuf;
    ImageAttributes tileFlipAttr;

    readonly bool[] colCovered = new bool[SmallW];
    readonly float[] colMask = new float[SmallW];
    readonly float[] colMaskTmp = new float[SmallW];
    readonly byte[] rawBytes = new byte[ByteCount];
    readonly float[] blurA = new float[SmallPixels * 3];
    readonly float[] blurB = new float[SmallPixels * 3];
    readonly float[] targetBgra = new float[ByteCount];
    readonly float[] currentBgra = new float[ByteCount];
    readonly byte[] premulBytes = new byte[ByteCount];

    readonly Stopwatch sampleWatch = new Stopwatch();
    readonly Stopwatch themeWatch = new Stopwatch();
    readonly Stopwatch fsExitWatch = new Stopwatch();
    readonly Stopwatch fadeWatch = new Stopwatch();
    readonly float[] rowGain = new float[SmallH];
    bool hasDisplay = false;
    bool animating = false;
    bool sessionLocked = false;
    bool eventsSubscribed = false;
    bool darkTaskbar = true;
    bool wasFullscreen = false;
    int fadeMode = FadeNone;
    float fadeBaseProgress = 0.0f;

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW
            cp.ExStyle |= 0x08000000;  // WS_EX_NOACTIVATE
            cp.ExStyle |= 0x20;        // WS_EX_TRANSPARENT (click-through)
            cp.ExStyle |= 0x80000;     // WS_EX_LAYERED (UpdateLayeredWindow)
            return cp;
        }
    }

    public AmbientForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = false;

        tileFlipAttr = new ImageAttributes();
        tileFlipAttr.SetWrapMode(WrapMode.TileFlipXY);

        sampleBmp = new Bitmap(SmallW, SmallH, PixelFormat.Format32bppArgb);
        sampleG = Graphics.FromImage(sampleBmp);
        sampleG.InterpolationMode = InterpolationMode.HighQualityBicubic;
        sampleG.PixelOffsetMode = PixelOffsetMode.HighQuality;
        sampleG.CompositingQuality = CompositingQuality.HighQuality;
        sampleG.CompositingMode = CompositingMode.SourceCopy;

        displayBmp = new Bitmap(SmallW, SmallH, PixelFormat.Format32bppPArgb);

        cap = new CapForm();
        timer = new Timer();
        timer.Interval = SampleIntervalMs;
        timer.Tick += delegate { OnTick(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (!eventsSubscribed)
        {
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            eventsSubscribed = true;
        }
        RefreshTaskbarTheme(true);
        OnTick();
        if (!sessionLocked) timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // 所有绘制均通过 UpdateLayeredWindow 完成，此处留空避免干扰分层窗口
    }

    void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        SessionSwitchReason reason = e.Reason;
        if (reason == SessionSwitchReason.SessionLock
            || reason == SessionSwitchReason.ConsoleDisconnect
            || reason == SessionSwitchReason.RemoteDisconnect)
        {
            RunOnUiThread(PauseForSystemState);
        }
        else if (reason == SessionSwitchReason.SessionUnlock
            || reason == SessionSwitchReason.ConsoleConnect
            || reason == SessionSwitchReason.RemoteConnect)
        {
            RunOnUiThread(ResumeFromSystemState);
        }
    }

    void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            RunOnUiThread(PauseForSystemState);
        }
        else if (e.Mode == PowerModes.Resume)
        {
            RunOnUiThread(ResumeFromSystemState);
        }
    }

    void RunOnUiThread(MethodInvoker action)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(action); }
            catch { }
        }
        else
        {
            action();
        }
    }

    void PauseForSystemState()
    {
        sessionLocked = true;
        if (timer != null) timer.Stop();
        HideAll();
    }

    void ResumeFromSystemState()
    {
        sessionLocked = false;
        hasDisplay = false;
        animating = false;
        wasFullscreen = false;
        fadeMode = FadeNone;
        fadeBaseProgress = 0.0f;
        fadeWatch.Reset();
        fsExitWatch.Reset();
        sampleWatch.Reset();
        RefreshTaskbarTheme(true);
        SetTimerInterval(SampleIntervalMs);
        if (timer != null && !IsDisposed)
        {
            timer.Start();
            OnTick();
        }
    }

    void SetTimerInterval(int intervalMs)
    {
        if (timer != null && timer.Interval != intervalMs)
        {
            timer.Interval = intervalMs;
        }
    }

    void RefreshTaskbarTheme(bool force)
    {
        if (!force && themeWatch.IsRunning && themeWatch.ElapsedMilliseconds < ThemeCheckIntervalMs)
        {
            return;
        }
        themeWatch.Restart();
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                if (key != null)
                {
                    object val = key.GetValue("SystemUsesLightTheme");
                    if (val is int)
                    {
                        darkTaskbar = ((int)val == 0);
                        return;
                    }
                }
            }
        }
        catch { }
        darkTaskbar = true;
    }

    static string GetClassOf(IntPtr h)
    {
        if (h == IntPtr.Zero) return "";
        StringBuilder sb = new StringBuilder(256);
        Native.GetClassName(h, sb, 256);
        return sb.ToString();
    }

    static bool IsDesktopClass(string cls)
    {
        if (cls == "") return true;
        foreach (string d in DesktopClasses) if (cls == d) return true;
        return false;
    }

    static bool IsIgnoredFullscreenWindow(IntPtr fg)
    {
        string cls = GetClassOf(fg);
        if (IsDesktopClass(cls)) return true;
        foreach (string s in NonFullscreenShellClasses)
        {
            if (string.Equals(cls, s, StringComparison.OrdinalIgnoreCase)) return true;
        }
        if (cls.IndexOf("Xaml", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (cls.IndexOf("TaskList", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        int exStyle = Native.GetWindowLong(fg, Native.GWL_EXSTYLE);
        if ((exStyle & 0x80) != 0) return true;   // WS_EX_TOOLWINDOW
        return false;
    }

    bool IsDesktopWindow(IntPtr w, IntPtr trayHwnd)
    {
        if (w == IntPtr.Zero || w == Handle || w == trayHwnd) return true;
        if (cap != null && w == cap.Handle) return true;
        if (IsDesktopClass(GetClassOf(w))) return true;
        IntPtr root = Native.GetAncestor(w, Native.GA_ROOT);
        if (root != IntPtr.Zero && root != w && IsDesktopClass(GetClassOf(root))) return true;
        return false;
    }

    static float Clamp(float v, float min, float max)
    {
        if (v < min) return min;
        if (v > max) return max;
        return v;
    }

    static int ClampInt(int v, int min, int max)
    {
        if (v < min) return min;
        if (v > max) return max;
        return v;
    }

    static void ReadBitmapBytes(Bitmap bmp, PixelFormat fmt, byte[] dst)
    {
        BitmapData bd = bmp.LockBits(
            new Rectangle(0, 0, SmallW, SmallH),
            ImageLockMode.ReadOnly,
            fmt);
        try
        {
            Marshal.Copy(bd.Scan0, dst, 0, ByteCount);
        }
        finally
        {
            bmp.UnlockBits(bd);
        }
    }

    static void WriteBitmapBytes(Bitmap bmp, PixelFormat fmt, byte[] src)
    {
        BitmapData bd = bmp.LockBits(
            new Rectangle(0, 0, SmallW, SmallH),
            ImageLockMode.WriteOnly,
            fmt);
        try
        {
            Marshal.Copy(src, 0, bd.Scan0, ByteCount);
        }
        finally
        {
            bmp.UnlockBits(bd);
        }
    }

    void EnsureCaptureBuffer(int width, int height)
    {
        if (fullBmp != null && fullBmp.Width == width && fullBmp.Height == height) return;
        if (fullG != null) { fullG.Dispose(); fullG = null; }
        if (fullBmp != null) { fullBmp.Dispose(); fullBmp = null; }
        // 使用 Format24bppRgb 避免极端情况下屏幕 Alpha=0 导致采样发黑
        fullBmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        fullG = Graphics.FromImage(fullBmp);
    }

    void EnsureRenderBuffers(int width, int height)
    {
        if (renderBmp != null && renderBmp.Width == width && renderBmp.Height == height
            && capRenderBmp != null && capRowBuf != null)
        {
            return;
        }
        if (renderG != null) { renderG.Dispose(); renderG = null; }
        if (renderBmp != null) { renderBmp.Dispose(); renderBmp = null; }
        if (capRenderBmp != null) { capRenderBmp.Dispose(); capRenderBmp = null; }

        renderBmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        renderG = Graphics.FromImage(renderBmp);
        renderG.InterpolationMode = InterpolationMode.HighQualityBicubic;
        renderG.PixelOffsetMode = PixelOffsetMode.HighQuality;
        renderG.CompositingQuality = CompositingQuality.HighQuality;
        renderG.CompositingMode = CompositingMode.SourceCopy;

        capRenderBmp = new Bitmap(width, CapHeight, PixelFormat.Format32bppPArgb);
        capRowBuf = new byte[width * CapHeight * 4];
    }

    void BuildTargetBgra()
    {
        // 1. 垂直镜像翻转（FlipY），让任务栏顶部严格衔接窗口底边最后一行像素
        for (int y = 0; y < SmallH; y++)
        {
            int srcY = (SmallH - 1) - y;
            for (int x = 0; x < SmallW; x++)
            {
                int sIdx = (srcY * SmallW + x) * 4;
                int dIdx = (y * SmallW + x) * 3;
                blurA[dIdx] = rawBytes[sIdx];
                blurA[dIdx + 1] = rawBytes[sIdx + 1];
                blurA[dIdx + 2] = rawBytes[sIdx + 2];
            }
        }

        // 2. 按列生成横向羽化遮罩（边界 clamp，确保全屏窗口左右两端保持 1.0 不露底）
        for (int x = 0; x < SmallW; x++)
        {
            colMask[x] = colCovered[x] ? 1.0f : 0.0f;
        }
        for (int pass = 0; pass < 2; pass++)
        {
            for (int x = 0; x < SmallW; x++)
            {
                int xl = x > 0 ? x - 1 : 0;
                int xr = x < SmallW - 1 ? x + 1 : SmallW - 1;
                colMaskTmp[x] = colMask[xl] * 0.25f + colMask[x] * 0.50f + colMask[xr] * 0.25f;
            }
            for (int x = 0; x < SmallW; x++) colMask[x] = colMaskTmp[x];
        }

        // 3. 掩码加权多遍可分离模糊（水平 3 遍 rx=2，垂直 2 遍 ry=1）
        float[] src = blurA;
        float[] dst = blurB;
        for (int pass = 0; pass < 3; pass++)
        {
            for (int y = 0; y < SmallH; y++)
            {
                int rowBase = y * SmallW;
                for (int x = 0; x < SmallW; x++)
                {
                    float sumB = 0.0f, sumG = 0.0f, sumR = 0.0f, wSum = 0.0f;
                    float allB = 0.0f, allG = 0.0f, allR = 0.0f;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = ClampInt(x + dx, 0, SmallW - 1);
                        int nIdx = (rowBase + nx) * 3;
                        float nb = src[nIdx];
                        float ng = src[nIdx + 1];
                        float nr = src[nIdx + 2];
                        allB += nb;
                        allG += ng;
                        allR += nr;
                        if (colCovered[nx])
                        {
                            sumB += nb;
                            sumG += ng;
                            sumR += nr;
                            wSum += 1.0f;
                        }
                    }
                    int oIdx = (rowBase + x) * 3;
                    if (wSum > 0.0f)
                    {
                        float inv = 1.0f / wSum;
                        dst[oIdx] = sumB * inv;
                        dst[oIdx + 1] = sumG * inv;
                        dst[oIdx + 2] = sumR * inv;
                    }
                    else
                    {
                        dst[oIdx] = allB * 0.2f;
                        dst[oIdx + 1] = allG * 0.2f;
                        dst[oIdx + 2] = allR * 0.2f;
                    }
                }
            }
            float[] tmp = src; src = dst; dst = tmp;
        }

        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < SmallH; y++)
            {
                int y0 = y > 0 ? y - 1 : 0;
                int y2 = y < SmallH - 1 ? y + 1 : SmallH - 1;
                for (int x = 0; x < SmallW; x++)
                {
                    int i0 = (y0 * SmallW + x) * 3;
                    int i1 = (y * SmallW + x) * 3;
                    int i2 = (y2 * SmallW + x) * 3;
                    dst[i1] = (src[i0] + src[i1] + src[i2]) / 3.0f;
                    dst[i1 + 1] = (src[i0 + 1] + src[i1 + 1] + src[i2 + 1]) / 3.0f;
                    dst[i1 + 2] = (src[i0 + 2] + src[i1 + 2] + src[i2 + 2]) / 3.0f;
                }
            }
            float[] tmp = src; src = dst; dst = tmp;
        }

        // 4. 轻微去饱和 + 自适应亮度保护（顶边无缝衔接 + 轻柔浅雾 + 右侧托盘局部暗晕）
        int totalW = bar.Width > 0 ? bar.Width : 1920;
        float trayCoreStart = totalW - 340.0f;
        float trayFadeStart = totalW - 580.0f;
        float traySpan = trayCoreStart - trayFadeStart;
        for (int y = 0; y < SmallH; y++)
        {
            float scrim = VerticalScrim[y];
            for (int x = 0; x < SmallW; x++)
            {
                int cIdx = (y * SmallW + x) * 3;
                float b = src[cIdx];
                float g = src[cIdx + 1];
                float r = src[cIdx + 2];

                float luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                r = luma + (r - luma) * DesaturateKeep;
                g = luma + (g - luma) * DesaturateKeep;
                b = luma + (b - luma) * DesaturateKeep;

                float lum = luma / 255.0f;
                if (darkTaskbar)
                {
                    if (lum > DarkTaskbarBrightThreshold)
                    {
                        float colPx = ((x + 0.5f) * totalW) / SmallW;
                        float tw = Clamp((colPx - trayFadeStart) / traySpan, 0.0f, 1.0f);
                        float trayWeight = tw * tw * (3.0f - 2.0f * tw);
                        float maxDarken = DarkTaskbarGlobalDarken + DarkTaskbarTrayExtraDarken * trayWeight;

                        float t = Clamp(
                            (lum - DarkTaskbarBrightThreshold) / (1.0f - DarkTaskbarBrightThreshold),
                            0.0f, 1.0f);
                        float smooth = t * t * (3.0f - 2.0f * t);
                        float excess = 0.5f * t + 0.5f * smooth;
                        float keep = 1.0f - excess * scrim * maxDarken;
                        r *= keep;
                        g *= keep;
                        b *= keep;
                    }
                }
                else
                {
                    if (lum < 0.30f)
                    {
                        float t = Clamp((0.30f - lum) / 0.30f, 0.0f, 1.0f);
                        float lift = t * scrim * 0.45f;
                        r = r + (225.0f - r) * lift;
                        g = g + (225.0f - g) * lift;
                        b = b + (225.0f - b) * lift;
                    }
                }

                int oIdx = (y * SmallW + x) * 4;
                targetBgra[oIdx] = Clamp(b, 0.0f, 255.0f);
                targetBgra[oIdx + 1] = Clamp(g, 0.0f, 255.0f);
                targetBgra[oIdx + 2] = Clamp(r, 0.0f, 255.0f);
                targetBgra[oIdx + 3] = Clamp(colMask[x] * 255.0f, 0.0f, 255.0f);
            }
        }
    }

    void ComputeRowGain(float progress, int mode)
    {
        if (mode == FadeNone)
        {
            for (int y = 0; y < SmallH; y++) rowGain[y] = 1.0f;
            return;
        }
        float pos = progress * (1.0f + FadeBand);
        for (int y = 0; y < SmallH; y++)
        {
            float yn = (float)y / (SmallH - 1);
            float local = Clamp((pos - yn) / FadeBand, 0.0f, 1.0f);
            float s = local * local * (3.0f - 2.0f * local);
            rowGain[y] = (mode == FadeIn) ? s : (1.0f - s);
        }
    }

    void UploadPremultiplied()
    {
        for (int i = 0; i < ByteCount; i += 4)
        {
            int y = (i / 4) / SmallW;
            int a = ClampInt((int)Math.Round(currentBgra[i + 3] * rowGain[y]), 0, 255);
            if (a == 0)
            {
                premulBytes[i] = 0;
                premulBytes[i + 1] = 0;
                premulBytes[i + 2] = 0;
                premulBytes[i + 3] = 0;
            }
            else if (a == 255)
            {
                premulBytes[i] = (byte)ClampInt((int)Math.Round(currentBgra[i]), 0, 255);
                premulBytes[i + 1] = (byte)ClampInt((int)Math.Round(currentBgra[i + 1]), 0, 255);
                premulBytes[i + 2] = (byte)ClampInt((int)Math.Round(currentBgra[i + 2]), 0, 255);
                premulBytes[i + 3] = 255;
            }
            else
            {
                float af = a / 255.0f;
                premulBytes[i] = (byte)ClampInt((int)Math.Round(currentBgra[i] * af), 0, a);
                premulBytes[i + 1] = (byte)ClampInt((int)Math.Round(currentBgra[i + 1] * af), 0, a);
                premulBytes[i + 2] = (byte)ClampInt((int)Math.Round(currentBgra[i + 2] * af), 0, a);
                premulBytes[i + 3] = (byte)a;
            }
        }
        WriteBitmapBytes(displayBmp, PixelFormat.Format32bppPArgb, premulBytes);
    }

    void RenderAndPresent()
    {
        int w = bar.Width;
        int h = bar.Height;
        if (w <= 0 || h < CapHeight) return;

        EnsureRenderBuffers(w, h);

        renderG.DrawImage(
            displayBmp,
            new Rectangle(0, 0, w, h),
            0, 0, SmallW, SmallH,
            GraphicsUnit.Pixel,
            tileFlipAttr);

        if (!Visible) Visible = true;
        Native.PresentLayeredWindow(Handle, renderBmp, bar.Left, bar.Top);

        int rowBytes = w * 4;
        BitmapData srcBd = renderBmp.LockBits(
            new Rectangle(0, 0, w, CapHeight),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < CapHeight; y++)
            {
                IntPtr rowPtr = new IntPtr(srcBd.Scan0.ToInt64() + (long)y * srcBd.Stride);
                Marshal.Copy(rowPtr, capRowBuf, y * rowBytes, rowBytes);
            }
        }
        finally
        {
            renderBmp.UnlockBits(srcBd);
        }

        // 顶部补丁条底部 3px 做预乘羽化，淡出时同步衰减避免双层叠加残留
        float capScale = (fadeMode == FadeOut) ? (rowGain[0] * rowGain[0]) : 1.0f;
        for (int y = 0; y < CapHeight; y++)
        {
            float factor = CapFeather[y] * capScale;
            if (factor < 0.999f)
            {
                int rowStart = y * rowBytes;
                int rowEnd = rowStart + rowBytes;
                for (int i = rowStart; i < rowEnd; i++)
                {
                    capRowBuf[i] = (byte)ClampInt((int)Math.Round(capRowBuf[i] * factor), 0, 255);
                }
            }
        }

        BitmapData dstBd = capRenderBmp.LockBits(
            new Rectangle(0, 0, w, CapHeight),
            ImageLockMode.WriteOnly,
            PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < CapHeight; y++)
            {
                IntPtr rowPtr = new IntPtr(dstBd.Scan0.ToInt64() + (long)y * dstBd.Stride);
                Marshal.Copy(capRowBuf, y * rowBytes, rowPtr, rowBytes);
            }
        }
        finally
        {
            capRenderBmp.UnlockBits(dstBd);
        }

        if (cap != null) cap.Present(capRenderBmp, bar.Left, bar.Top);
    }

    void OnTick()
    {
        if (sessionLocked || IsDisposed) return;
        try
        {
            RefreshTaskbarTheme(false);

            IntPtr h = Native.FindWindow("Shell_TrayWnd", null);
            if (h == IntPtr.Zero || !Native.IsWindowVisible(h))
            {
                HideAll();
                return;
            }

            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) return;
            Rectangle nr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            Rectangle scr = Screen.FromRectangle(nr).Bounds;

            // 自动隐藏任务栏或异常移出屏幕时隐藏双层窗口并停止采样
            if (nr.Width <= 0 || nr.Height < CapHeight
                || nr.Top >= scr.Bottom - 4
                || nr.Bottom <= scr.Top
                || nr.Top <= scr.Top)
            {
                HideAll();
                return;
            }

            if (nr != bar)
            {
                bar = nr;
                hasDisplay = false;
            }

            // 前台窗口全屏（视频、游戏等）时彻底隐藏并跳过检测与截屏
            IntPtr fg = Native.GetForegroundWindow();
            bool fgFullscreen = false;
            if (fg != IntPtr.Zero && fg != Handle && fg != h && (cap == null || fg != cap.Handle))
            {
                if (!IsIgnoredFullscreenWindow(fg))
                {
                    Native.RECT fr;
                    if (Native.GetWindowRect(fg, out fr)
                        && fr.Left <= scr.Left
                        && fr.Top <= scr.Top
                        && fr.Right >= scr.Right
                        && fr.Bottom >= scr.Bottom)
                    {
                        fgFullscreen = true;
                    }
                }
            }

            if (fgFullscreen)
            {
                wasFullscreen = true;
                fsExitWatch.Reset();
                HideAll();
                return;
            }

            // 退出全屏后等待一小段防抖冷却，避开 DWM 退场/切桌面动画瞬间的误触发闪烁
            if (wasFullscreen)
            {
                if (!fsExitWatch.IsRunning) fsExitWatch.Start();
                if (fsExitWatch.ElapsedMilliseconds < FullscreenExitCooldownMs)
                {
                    return;
                }
                wasFullscreen = false;
                fsExitWatch.Reset();
            }

            // 按列检测任务栏上方是否被普通窗口覆盖（兼容 Wallpaper Engine 动态壁纸）
            int py = bar.Top - 10;
            if (py < scr.Top) py = scr.Top;
            int coveredCount = 0;
            Native.POINT pt = new Native.POINT();
            pt.Y = py;
            for (int x = 0; x < SmallW; x++)
            {
                pt.X = bar.Left + (x * bar.Width + bar.Width / 2) / SmallW;
                IntPtr w = Native.WindowFromPoint(pt);
                bool covered = !IsDesktopWindow(w, h);
                colCovered[x] = covered;
                if (covered) coveredCount++;
            }

            float curProgress = Clamp(
                fadeBaseProgress + (float)fadeWatch.ElapsedMilliseconds / FadeDurationMs,
                0.0f, 1.0f);

            if (coveredCount == 0)
            {
                if (!hasDisplay && !Visible)
                {
                    HideAll();
                    return;
                }

                if (fadeMode != FadeOut)
                {
                    fadeBaseProgress = (fadeMode == FadeIn) ? (1.0f - curProgress) : 0.14f;
                    fadeMode = FadeOut;
                    fadeWatch.Restart();
                    animating = true;
                    curProgress = fadeBaseProgress;
                }

                if (curProgress >= 1.0f)
                {
                    HideAll();
                    return;
                }

                ComputeRowGain(curProgress, FadeOut);
                UploadPremultiplied();
                RenderAndPresent();
                SetTimerInterval(AnimIntervalMs);
                return;
            }

            if (fadeMode == FadeOut)
            {
                fadeBaseProgress = 1.0f - curProgress;
                fadeMode = FadeIn;
                fadeWatch.Restart();
                animating = true;
                curProgress = fadeBaseProgress;
            }

            bool needSample = !hasDisplay
                || !sampleWatch.IsRunning
                || sampleWatch.ElapsedMilliseconds >= SampleIntervalMs;

            if (needSample)
            {
                int sy = bar.Top - StripHeight;
                if (sy < scr.Top) sy = scr.Top;
                int sh = bar.Top - sy;
                if (sh < 4) sh = 4;

                EnsureCaptureBuffer(bar.Width, sh);
                fullG.CopyFromScreen(bar.Left, sy, 0, 0, fullBmp.Size);
                sampleG.DrawImage(
                    fullBmp,
                    new Rectangle(0, 0, SmallW, SmallH),
                    0, 0, fullBmp.Width, fullBmp.Height,
                    GraphicsUnit.Pixel,
                    tileFlipAttr);
                ReadBitmapBytes(sampleBmp, PixelFormat.Format32bppArgb, rawBytes);
                BuildTargetBgra();
                sampleWatch.Restart();
            }

            if (!hasDisplay)
            {
                // 首次显示：RGB 直接对齐目标色，从任务栏顶边向下渐变淡入
                Array.Copy(targetBgra, currentBgra, ByteCount);
                fadeMode = FadeIn;
                fadeBaseProgress = 0.12f;
                fadeWatch.Restart();
                ComputeRowGain(fadeBaseProgress, FadeIn);
                UploadPremultiplied();
                RenderAndPresent();
                hasDisplay = true;
                animating = true;
                SetTimerInterval(AnimIntervalMs);
                return;
            }

            if (fadeMode == FadeIn)
            {
                float p = Clamp(
                    fadeBaseProgress + (float)fadeWatch.ElapsedMilliseconds / FadeDurationMs,
                    0.0f, 1.0f);
                if (p >= 1.0f)
                {
                    fadeMode = FadeNone;
                    fadeWatch.Reset();
                    ComputeRowGain(1.0f, FadeNone);
                }
                else
                {
                    ComputeRowGain(p, FadeIn);
                }
            }
            else
            {
                ComputeRowGain(1.0f, FadeNone);
            }

            float maxDiff = 0.0f;
            for (int i = 0; i < ByteCount; i++)
            {
                float d = Math.Abs(targetBgra[i] - currentBgra[i]);
                if (d > maxDiff) maxDiff = d;
            }

            if (!animating && fadeMode == FadeNone && maxDiff <= 1.0f)
            {
                // 画面未发生变化，跳过纹理上传和 UpdateLayeredWindow
                SetTimerInterval(SampleIntervalMs);
                return;
            }

            bool stillMoving = false;
            for (int i = 0; i < ByteCount; i += 4)
            {
                // 防淡入串色：由全透明变为可见时，直接同步目标 RGB，只做 Alpha 平滑淡入
                if (currentBgra[i + 3] < 1.0f && targetBgra[i + 3] >= 1.0f)
                {
                    currentBgra[i] = targetBgra[i];
                    currentBgra[i + 1] = targetBgra[i + 1];
                    currentBgra[i + 2] = targetBgra[i + 2];
                    float da = targetBgra[i + 3] - currentBgra[i + 3];
                    if (Math.Abs(da) <= 0.6f) currentBgra[i + 3] = targetBgra[i + 3];
                    else { currentBgra[i + 3] += da * LerpAlpha; stillMoving = true; }
                    continue;
                }

                for (int c = 0; c < 4; c++)
                {
                    int idx = i + c;
                    float diff = targetBgra[idx] - currentBgra[idx];
                    if (Math.Abs(diff) <= 0.6f)
                    {
                        currentBgra[idx] = targetBgra[idx];
                    }
                    else
                    {
                        currentBgra[idx] += diff * LerpAlpha;
                        stillMoving = true;
                    }
                }
            }

            UploadPremultiplied();
            RenderAndPresent();

            animating = stillMoving || (fadeMode != FadeNone);
            SetTimerInterval(animating ? AnimIntervalMs : SampleIntervalMs);
        }
        catch { }
    }

    void HideAll()
    {
        if (Visible) Visible = false;
        if (cap != null && cap.Visible) cap.Visible = false;
        animating = false;
        hasDisplay = false;
        fadeMode = FadeNone;
        fadeBaseProgress = 0.0f;
        fadeWatch.Reset();
        sampleWatch.Reset();
        SetTimerInterval(SampleIntervalMs);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (eventsSubscribed)
            {
                try { SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
                try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
                eventsSubscribed = false;
            }
            if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
            if (cap != null) { cap.Dispose(); cap = null; }
            if (fullG != null) { fullG.Dispose(); fullG = null; }
            if (fullBmp != null) { fullBmp.Dispose(); fullBmp = null; }
            if (sampleG != null) { sampleG.Dispose(); sampleG = null; }
            if (sampleBmp != null) { sampleBmp.Dispose(); sampleBmp = null; }
            if (displayBmp != null) { displayBmp.Dispose(); displayBmp = null; }
            if (renderG != null) { renderG.Dispose(); renderG = null; }
            if (renderBmp != null) { renderBmp.Dispose(); renderBmp = null; }
            if (capRenderBmp != null) { capRenderBmp.Dispose(); capRenderBmp = null; }
            if (tileFlipAttr != null) { tileFlipAttr.Dispose(); tileFlipAttr = null; }
        }
        base.Dispose(disposing);
    }
}

static class Program
{
    static System.Threading.Mutex mutex;
    static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log");

    // 自启动排查日志：每次启动留一行记录，方便确认重启后是否成功拉起。
    public static void Log(string msg)
    {
        try { File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + msg + Environment.NewLine); }
        catch { }
    }

    [STAThread]
    static void Main()
    {
        // 单实例保护：防止 Run 键与启动文件夹双通道同时触发产生重复进程
        bool created = true;
        try { mutex = new System.Threading.Mutex(true, "Local\\TaskbarAmbient.SingleInstance", out created); }
        catch { created = true; }   // 若 Mutex 不可用则照常运行

        if (!created)
        {
            Log("another instance is already running, exiting");
            return;
        }
        Log("started (pid " + Process.GetCurrentProcess().Id + ")");

        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
        {
            Log("FATAL unhandled exception: " + e.ExceptionObject);
        };
        Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
        {
            Log("UI thread exception: " + e.Exception);
        };

        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.Run(new AmbientForm());
        Log("main loop exited");
        GC.KeepAlive(mutex);
    }
}
