using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Native {
  [StructLayout(LayoutKind.Sequential)] public struct LII { public uint size; public uint time; }
  [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LII i);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ReleaseCapture();
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
  [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
  [StructLayout(LayoutKind.Sequential, Pack=1)] public struct Blend { public byte op, flags, alpha, format; }
  [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref Point dst, ref Size size, IntPtr srcDc, ref Point src, int key, ref Blend blend, int flags);
  [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
  [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
  [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
  [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);

  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
  [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
  [DllImport("user32.dll")] public static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, int flags);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  public delegate IntPtr Hook(int code, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Hook fn, IntPtr mod, uint thread);
  [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);

  [StructLayout(LayoutKind.Sequential)] public struct AppBar { public int size; public IntPtr hwnd; public int msg, edge, l, t, r, b; public IntPtr lParam; }
  [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref AppBar d);
  // Windows' own "Automatically hide the taskbar" setting
  public static bool AutoHide {
    get { var d = new AppBar(); d.size = Marshal.SizeOf(d); return ((long)SHAppBarMessage(4, ref d) & 1) != 0; }
    set {
      var d = new AppBar(); d.size = Marshal.SizeOf(d);
      d.hwnd = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
      d.lParam = (IntPtr)(value ? 1 : 2); SHAppBarMessage(10, ref d);
    }
  }
  public static System.Collections.Generic.List<IntPtr> Taskbars() {
    var l = new System.Collections.Generic.List<IntPtr>(); IntPtr z = IntPtr.Zero, w = z;
    foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
      for (w = z; (w = FindWindowEx(z, w, c, null)) != z;) l.Add(w);
    return l;
  }
  public static void Trim() {
    GC.Collect(); GC.WaitForPendingFinalizers();
    SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
  }
  public static IntPtr DesktopIcons() {
    IntPtr z = IntPtr.Zero;
    IntPtr view = FindWindowEx(FindWindowEx(z, z, "Progman", null), z, "SHELLDLL_DefView", null);
    IntPtr w = z;
    while (view == z && (w = FindWindowEx(z, w, "WorkerW", null)) != z)
      view = FindWindowEx(w, z, "SHELLDLL_DefView", null);
    return view == z ? z : FindWindowEx(view, z, "SysListView32", null);
  }
}

// A movement is real only if it travels more than `radius` pixels within one second,
// so jitter and slow sensor drift never add up.
class DeadZone {
  int ax, ay, n; long sx, sy; uint at; bool set;
  public bool Moved(int x, int y, uint now, int radius) {
    if (!set) { set = true; ax = x; ay = y; at = now; return false; }
    // compare against the average of the last second, i.e. the centre of the shaking
    if (unchecked(now - at) > 1000) { if (n > 0) { ax = (int)(sx / n); ay = (int)(sy / n); } sx = sy = 0; n = 0; at = now; }
    sx += x; sy += y; n++;
    long dx = x - ax, dy = y - ay;
    if (dx * dx + dy * dy <= (long)radius * radius) return false;
    ax = x; ay = y; sx = sy = 0; n = 0; at = now; return true;
  }
}

// Cubic ease in/out that keeps its velocity when the target changes, so reversing never jerks.
class Fader {
  public float Value = 1, Target = 1; float from = 1, v0, vel, t = 1;
  public bool Busy { get { return t < 1; } }
  public void To(float to) { if (to == Target) return; from = Value; v0 = vel; Target = to; t = 0; }
  public void Step(float ms, float duration) {
    if (!Busy) return;
    t = Math.Min(1, t + ms / duration);
    float t2 = t * t, t3 = t2 * t, m = v0 * duration;
    float val = (2*t3 - 3*t2 + 1) * from + (t3 - 2*t2 + t) * m + (3*t2 - 2*t3) * Target;
    vel = ((6*t2 - 6*t) * from + (3*t2 - 4*t + 1) * m + (6*t - 6*t2) * Target) / duration;
    Value = Math.Max(0, Math.Min(1, val));
    if (!Busy) { Value = Target; vel = 0; }
  }
}

class App : ApplicationContext {
  const string Key = @"Software\EyeRest", Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
  public int Seconds = 3;
  public bool Active = true;
  bool hidden; int ticks;
  public int Zone = 0, Fade = 350;
  bool wasLayered; IntPtr icons, mouseHook, keyHook;
  Fader fader = new Fader(); DeadZone dead = new DeadZone();
  Timer fadeTimer = new Timer(); System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
  Native.Hook mouseProc, keyProc; uint lastReal;
  NotifyIcon tray; Timer timer = new Timer(); Panel_ panel;
  System.Threading.EventWaitHandle show;
  public Icon AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

  public App(System.Threading.EventWaitHandle ev, bool quiet) {
    show = ev;
    using (var k = Registry.CurrentUser.CreateSubKey(Key)) {
      Seconds = (int)k.GetValue("Seconds", 3);
      Active = (int)k.GetValue("Active", 1) == 1;
      Zone = (int)k.GetValue("Zone", 0); Fade = Math.Max(150, (int)k.GetValue("Fade", 350));
      // a previous run was killed before it could restore the desktop
      if ((int)k.GetValue("IconsByUs", 0) == 1) {
        IntPtr h = Native.DesktopIcons();
        if (h != IntPtr.Zero) { Native.SetLayeredWindowAttributes(h, 0, 255, 2); Native.ShowWindow(h, 5); Flag("IconsByUs", false); }
      }
    }
    var menu = new ContextMenuStrip();
    menu.Items.Add("Settings", null, delegate { Open(); });
    menu.Items.Add("Enable / Pause", null, delegate { Active = !Active; Save(); });
    menu.Items.Add("Exit", null, delegate { Quit(); });
    tray = new NotifyIcon();
    tray.Icon = AppIcon; tray.Text = "EyeRest"; tray.ContextMenuStrip = menu; tray.Visible = true;
    tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };
    timer.Interval = 500; timer.Tick += Tick; timer.Start();
    fadeTimer.Interval = 15; fadeTimer.Tick += FadeFrame;
    mouseProc = OnMouse; keyProc = OnKey; ApplyZone();
    Application.ApplicationExit += delegate { Restore(); };
    SystemEvents.SessionEnding += delegate { Restore(); };
    if (!quiet) Open(); else Native.Trim();
  }

  void Tick(object o, EventArgs e) {
    if (show.WaitOne(0)) Open();
    Check();
    if (++ticks >= 120 && panel == null) { ticks = 0; Native.Trim(); }
  }
  uint Idle() {
    uint now = unchecked((uint)Environment.TickCount);
    if (mouseHook != IntPtr.Zero && keyHook != IntPtr.Zero) return unchecked(now - lastReal);
    var i = new Native.LII(); i.size = 8;
    Native.GetLastInputInfo(ref i);
    return unchecked(now - i.time);
  }
  void Check() { SetHidden(Active && Idle() >= (uint)Seconds * 1000); }

  // Hooks are installed only while a dead zone is selected; Off keeps the original detection.
  public void ApplyZone() {
    if (Zone > 0 && mouseHook == IntPtr.Zero) {
      lastReal = unchecked((uint)Environment.TickCount);
      IntPtr m = Native.GetModuleHandle(null);
      mouseHook = Native.SetWindowsHookEx(14, mouseProc, m, 0);
      keyHook = Native.SetWindowsHookEx(13, keyProc, m, 0);
    } else if (Zone == 0) Unhook();
  }
  void Unhook() {
    if (mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(mouseHook);
    if (keyHook != IntPtr.Zero) Native.UnhookWindowsHookEx(keyHook);
    mouseHook = keyHook = IntPtr.Zero;
  }
  IntPtr OnMouse(int code, IntPtr w, IntPtr l) {
    if (code >= 0) {
      uint now = unchecked((uint)Environment.TickCount);
      if ((int)w != 0x200 || dead.Moved(Marshal.ReadInt32(l, 0), Marshal.ReadInt32(l, 4), now, Zone)) lastReal = now;
    }
    return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
  }
  IntPtr OnKey(int code, IntPtr w, IntPtr l) {
    if (code >= 0) lastReal = unchecked((uint)Environment.TickCount);
    return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
  }

  void SetHidden(bool hide) {
    if (hide == hidden) return;
    IntPtr h = hidden && Native.IsWindow(icons) ? icons : Native.DesktopIcons();
    if (h == IntPtr.Zero) return;
    if (hide && !fader.Busy && !Native.IsWindowVisible(h)) return; // the user hid them
    if (!fader.Busy && hide) wasLayered = (Native.GetWindowLong(h, -20) & 0x80000) != 0;
    icons = h; hidden = hide; fader.To(hide ? 0 : 1);
    Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80000);
    Native.SetLayeredWindowAttributes(h, 0, (byte)(255 * fader.Value), 2);
    Flag("IconsByUs", true);
    if (!hide) Native.ShowWindow(h, 8);
    timer.Interval = hide ? 100 : 500;
    clock.Reset(); clock.Start(); fadeTimer.Start();
  }
  void FadeFrame(object o, EventArgs e) {
    Check(); // activity during a fade reverses it at once
    float ms = (float)clock.Elapsed.TotalMilliseconds; clock.Reset(); clock.Start();
    fader.Step(ms, Fade);
    Native.SetLayeredWindowAttributes(icons, 0, (byte)(255 * fader.Value), 2);
    if (fader.Busy) return;
    fadeTimer.Stop();
    if (hidden) Native.ShowWindow(icons, 0);
    else { Unlayer(); Flag("IconsByUs", false); }
  }
  void Unlayer() {
    if (wasLayered) return;
    Native.SetWindowLong(icons, -20, Native.GetWindowLong(icons, -20) & ~0x80000);
    Native.RedrawWindow(icons, IntPtr.Zero, IntPtr.Zero, 0x0485);
  }
  // A one-shot action: turns on Windows' own taskbar auto-hide once. Never re-applied,
  // never reversed by EyeRest, and not tied to icon fading or Startup in any way.
  public void EnableTaskbarAutoHide() { Native.AutoHide = true; }
  static void Flag(string name, bool v) {
    using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, v ? 1 : 0);
  }
  void Restore() {
    fadeTimer.Stop(); Unhook();
    if (hidden || fader.Busy) {
      Native.SetLayeredWindowAttributes(icons, 0, 255, 2); Native.ShowWindow(icons, 8); Unlayer();
      hidden = false; fader = new Fader(); Flag("IconsByUs", false);
    }
  }
  void Open() {
    if (panel == null) {
      panel = new Panel_(this);
      panel.FormClosed += delegate { panel.Dispose(); panel = null; Native.Trim(); };
      panel.Show();
    }
    Native.SetForegroundWindow(panel.Handle);
  }
  public void Save() {
    using (var k = Registry.CurrentUser.CreateSubKey(Key)) {
      k.SetValue("Seconds", Seconds); k.SetValue("Active", Active ? 1 : 0);
      k.SetValue("Zone", Zone); k.SetValue("Fade", Fade);
    }
  }
  public bool AutoStart {
    get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("EyeRest") != null; }
    set {
      using (var k = Registry.CurrentUser.CreateSubKey(Run)) {
        if (value) k.SetValue("EyeRest", "\"" + Application.ExecutablePath + "\" -quiet");
        else k.DeleteValue("EyeRest", false);
      }
    }
  }
  void Quit() { timer.Stop(); Restore(); tray.Visible = false; tray.Dispose(); ExitThread(); }

  [STAThread] static void Main(string[] args) {
    bool first;
    var ev = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "EyeRest_Show", out first);
    if (!first) { ev.Set(); return; }
    Native.SetProcessDPIAware();
    Application.EnableVisualStyles();
    Application.Run(new App(ev, args.Length > 0 && args[0] == "-quiet"));
  }
}

// Liquid glass settings window; exists only while open
class Panel_ : Form {
  static readonly int[] Steps = { 1,2,3,5,10,15,20,30,45,60,90,120,180,300,600 };
  App app; Timer anim = new Timer();
  float s, pos, vel, target, alpha, page, pageV, open, openV;
  float[] tg = new float[3], tgV = new float[3]; // On, Startup, Taskbar auto-hide (read-only)
  bool settings; int menu, shown; // menu: 0 none, 1 dead zone, 2 fade
  static readonly int[] Zones = { 0,2,5,10,20,35,50 }, Fades = { 150,250,350,500,750,1000 };
  Font small = new Font("Segoe UI", 11, FontStyle.Regular, GraphicsUnit.Pixel);
  Bitmap bmp;
  bool drag, autoStart;
  Font big = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
  Font font = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel);

  public Panel_(App a) {
    app = a; Icon = a.AppIcon; Text = "EyeRest";
    using (var g = CreateGraphics()) s = g.DpiX / 96f;
    FormBorderStyle = FormBorderStyle.None;
    ClientSize = new Size((int)(220 * s), (int)(104 * s));
    StartPosition = FormStartPosition.CenterScreen;
    bmp = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    int idx = 0; while (idx < Steps.Length - 1 && Steps[idx] < a.Seconds) idx++;
    pos = target = idx; autoStart = a.AutoStart;
    for (int i = 0; i < 3; i++) tg[i] = State(i) ? 1 : 0;
    anim.Interval = 16; anim.Tick += Frame; anim.Start();
  }
  protected override CreateParams CreateParams {
    get { var p = base.CreateParams; p.ExStyle |= 0x80000; return p; } // layered: per-pixel transparency
  }
  protected override void OnShown(EventArgs e) { base.OnShown(e); Render(); }
  static void Spring(ref float x, ref float v, float to) { v = (v + (to - x) * 0.16f) * 0.74f; x += v; }
  bool State(int i) { return i == 0 ? app.Active : i == 1 ? autoStart : Native.AutoHide; }
  float Sum() {
    float v = pos + alpha + page * 3 + open * 5;
    for (int i = 0; i < 3; i++) v += tg[i] * (7 + i);
    return v;
  }
  void Frame(object o, EventArgs e) {
    float before = Sum();
    alpha = Math.Min(1, alpha + 0.09f);
    Spring(ref pos, ref vel, target);
    Spring(ref page, ref pageV, settings ? 1 : 0);
    Spring(ref open, ref openV, menu > 0 ? 1 : 0);
    for (int i = 0; i < 3; i++) Spring(ref tg[i], ref tgV[i], State(i) ? 1 : 0);
    if (Math.Abs(Sum() - before) > 0.001f) Render();
  }
  void Render() {
    using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Transparent); Draw(g); }
    IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero), h = bmp.GetHbitmap(Color.FromArgb(0));
    IntPtr old = Native.SelectObject(dc, h);
    Point dst = Location, src = Point.Empty; Size size = bmp.Size;
    var blend = new Native.Blend(); blend.alpha = (byte)(255 * alpha); blend.format = 1;
    Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, dc, ref src, 0, ref blend, 2);
    Native.SelectObject(dc, old); Native.DeleteObject(h); Native.DeleteDC(dc);
  }

  static GraphicsPath Pill(float x, float y, float w, float h, float r) {
    var p = new GraphicsPath(); float d = r * 2;
    p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
    p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
    p.CloseFigure(); return p;
  }
  static void Glass(Graphics g, float x, float y, float w, float h, float r) {
    using (var p = Pill(x, y, w, h, r))
    using (var b = new LinearGradientBrush(new RectangleF(x, y - 1, w, h + 2), Color.FromArgb(175, 70, 78, 100), Color.FromArgb(150, 20, 24, 38), 90f))
    using (var pen = new Pen(Color.FromArgb(130, 255, 255, 255))) { g.FillPath(b, p); g.DrawPath(pen, p); }
  }
  static Color White(float a, int max) { return Color.FromArgb(Clamp(a * max), 255, 255, 255); }
  static int Clamp(float v) { return (int)Math.Max(0, Math.Min(255, v)); }
  static void Txt(Graphics g, string t, Font f, float y, float x, float w, float a, float h = 46,
                  StringAlignment align = StringAlignment.Center) {
    if (a <= 0.01f) return;
    using (var br = new SolidBrush(White(a, 255)))
    using (var sf = new StringFormat()) {
      sf.Alignment = align; sf.LineAlignment = StringAlignment.Center; sf.FormatFlags = StringFormatFlags.NoWrap;
      g.DrawString(t, f, br, new RectangleF(x, y, w, h), sf);
    }
  }
  void Toggle(Graphics g, float x, float y, float t, float v, float a) {
    float k = Math.Max(0, Math.Min(1, t)), stretch = Math.Min(8, Math.Abs(v) * 40);
    using (var p = Pill(x, y, 30, 16, 8))
    using (var b = new SolidBrush(Color.FromArgb(Clamp(255 * a), (int)(95 - 5 * k), (int)(100 + 100 * k), (int)(120 + 130 * k)))) g.FillPath(b, p);
    using (var p = Pill(x + 2 + 14 * t - stretch / 2, y + 2, 12 + stretch, 12, 6))
    using (var b = new SolidBrush(White(a, 255))) g.FillPath(b, p);
  }
  static void Gear(Graphics g, float x, float y, float a, float turn) {
    using (var pen = new Pen(White(a, 230), 1.6f))
    using (var teeth = new Pen(White(a, 230), 2.4f)) {
      g.DrawEllipse(pen, x - 4.5f, y - 4.5f, 9, 9);
      for (int i = 0; i < 8; i++) {
        double r = i * Math.PI / 4 + turn; float c = (float)Math.Cos(r), n = (float)Math.Sin(r);
        g.DrawLine(teeth, x + 4.8f * c, y + 4.8f * n, x + 7.2f * c, y + 7.2f * n);
      }
    }
  }
  void Drop(Graphics g, float x, float y, string value, float a) {
    using (var p = Pill(x, y, 50, 17, 8.5f))
    using (var b = new SolidBrush(White(a, 40)))
    using (var pen = new Pen(White(a, 100))) { g.FillPath(b, p); g.DrawPath(pen, p); }
    Txt(g, value, small, y, x, 41, a, 17);
    using (var pen = new Pen(White(a, 200), 1.2f))
      g.DrawLines(pen, new[] { new PointF(x + 40, y + 7), new PointF(x + 43, y + 10), new PointF(x + 46, y + 7) });
  }
  static string ZoneName(int z) { return z == 0 ? "Off" : z + " px"; }

  void Draw(Graphics g) {
    g.ScaleTransform(s, s); g.SmoothingMode = SmoothingMode.AntiAlias;
    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
    Glass(g, 1, 1, 218, 102, 24);
    float q = Math.Max(0, Math.Min(1, page)), m = 1 - q, o = Math.Max(0, Math.Min(1, open));
    Txt(g, "×", big, -4, 182, 30, 1);

    var st0 = g.Save();
    if (m > 0.01f) { // main screen
      g.TranslateTransform(-30 * page, 0);
      int sec = Steps[(int)target];
      Txt(g, sec < 60 ? sec + " sec" : (sec / 60f) + " min", big, -3, 40, 140, m);
      Gear(g, 20, 19, m, page * 2);
      using (var p = Pill(20, 57, 180, 6, 3))
      using (var b = new SolidBrush(White(m, 120))) g.FillPath(b, p);
      float x = 20 + 180 * pos / (Steps.Length - 1), st = Math.Min(14, Math.Abs(vel) * 28);
      using (var p = Pill(x - 9 - st / 2, 51 + st / 8, 18 + st, 18 - st / 4, 9 - st / 8))
      using (var b = new SolidBrush(White(m, 255))) g.FillPath(b, p);
    }
    g.Restore(st0);

    if (q > 0.01f) { // settings screen
      float c = q * (1 - o); // rows melt away behind an open dropdown
      var st1 = g.Save();
      g.TranslateTransform(30 * (1 - page), 0);
      using (var pen = new Pen(White(q, 230), 1.8f))
        g.DrawLines(pen, new[] { new PointF(22, 14), new PointF(17, 19), new PointF(22, 24) });
      Txt(g, (shown == 1 && o > 0.5f) ? "Dead Zone" : (shown == 2 && o > 0.5f) ? "Fade Duration" : "Settings", big, -3, 40, 140, q);
      string[] names = { "On", "Startup" };
      for (int i = 0; i < 2; i++) {
        float x = i % 2 == 0 ? 14 : 114, y = 35;
        Txt(g, names[i], small, y, x, 62, c, 16, StringAlignment.Near);
        Toggle(g, x + (i % 2 == 0 ? 60 : 62), y, tg[i], tgV[i], c);
      }
      Txt(g, "Zone", small, 56, 14, 36, c, 17, StringAlignment.Near); Drop(g, 54, 56, ZoneName(app.Zone), c);
      Txt(g, "Fade", small, 56, 114, 36, c, 17, StringAlignment.Near); Drop(g, 156, 56, app.Fade + "ms", c);
      Txt(g, "Taskbar", small, 77, 14, 62, c, 16, StringAlignment.Near);
      {
        bool on = tg[2] > 0.5f;
        using (var p = Pill(74, 77, 130, 17, 8.5f))
        using (var b = new SolidBrush(on ? Color.FromArgb(Clamp(255 * c), 80, 150, 110) : White(c, 40)))
        using (var pen = new Pen(White(c, 110))) { g.FillPath(b, p); g.DrawPath(pen, p); }
        Txt(g, on ? "Auto-hidden" : "Enable auto-hide", small, 77, 74, 130, c, 17);
      }
      if (o > 0.01f) Sheet(g, o * q);
      g.Restore(st1);
    }
  }
  static RectangleF Cell(int i) { return new RectangleF(14 + (i % 4) * 49, 40 + (i / 4) * 27, 45, 22); }
  void Sheet(Graphics g, float a) {
    int[] list = shown == 1 ? Zones : Fades;
    float grow = 0.6f + 0.4f * open, ox = shown == 1 ? 79 : 181;
    g.TranslateTransform(ox, 85); g.ScaleTransform(grow, grow); g.TranslateTransform(-ox, -85);
    for (int i = 0; i < list.Length; i++) {
      var r = Cell(i); bool sel = list[i] == (shown == 1 ? app.Zone : app.Fade);
      using (var p = Pill(r.X, r.Y, r.Width, r.Height, 11))
      using (var b = new SolidBrush(sel ? Color.FromArgb(Clamp(255 * a), 90, 200, 250) : White(a, 35)))
      using (var pen = new Pen(White(a, 110))) { g.FillPath(b, p); g.DrawPath(pen, p); }
      Txt(g, shown == 1 ? ZoneName(list[i]) : list[i] + "ms", small, r.Y, r.X, r.Width, a, r.Height);
    }
  }

  void Slide(float x) {
    int i = (int)Math.Round((x - 20) / 180 * (Steps.Length - 1));
    target = Math.Max(0, Math.Min(Steps.Length - 1, i));
    app.Seconds = Steps[(int)target];
  }
  void Flip(int i) { app.Active = !app.Active; app.Save(); }
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left) return;
    float x = e.X / s, y = e.Y / s;
    if (y < 32) {
      if (x > 178) Close();
      else if (x < 36) { if (menu > 0) menu = 0; else settings = !settings; }
      else { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
    }
    else if (!settings) { if (y >= 44 && y < 78) { drag = true; Slide(x); } }
    else if (menu > 0) {
      int[] list = menu == 1 ? Zones : Fades;
      for (int i = 0; i < list.Length; i++)
        if (Cell(i).Contains(x, y)) {
          if (menu == 1) { app.Zone = list[i]; app.ApplyZone(); } else app.Fade = list[i];
          app.Save();
        }
      menu = 0;
    }
    else if (y < 54) { if (x < 108) Flip(0); else { autoStart = !autoStart; app.AutoStart = autoStart; app.Save(); } }
    else if (y < 75) { if (x < 108) menu = shown = 1; else menu = shown = 2; }
    else if (!Native.AutoHide) app.EnableTaskbarAutoHide();
  }
  protected override void OnMouseMove(MouseEventArgs e) { if (drag) Slide(e.X / s); }
  protected override void OnMouseUp(MouseEventArgs e) { if (drag) { drag = false; app.Save(); } }
  protected override void Dispose(bool disposing) {
    if (disposing) { anim.Dispose(); bmp.Dispose(); big.Dispose(); font.Dispose(); small.Dispose(); }
    base.Dispose(disposing);
  }
}
