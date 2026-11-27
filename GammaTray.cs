using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GammaTray
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool isNew;
            using (var mutex = new System.Threading.Mutex(true, "NEXbrightness.SingleInstance.7F31", out isNew))
            {
                if (!isNew)
                {
                    MessageBox.Show("التطبيق يعمل بالفعل. ابحث عن أيقونة Suns في صينية النظام.",
                        "NEX brightness", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                bool showPanel = false;
                if (args != null)
                {
                    foreach (string arg in args)
                        if (string.Equals(arg, "--show", StringComparison.OrdinalIgnoreCase)) showPanel = true;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayContext(showPanel));
            }
        }
    }

    internal static class Palette
    {
        public static readonly Color Bg = Color.FromArgb(15, 18, 24);
        public static readonly Color Card = Color.FromArgb(28, 32, 40);
        public static readonly Color CardHover = Color.FromArgb(38, 44, 58);
        public static readonly Color AccentMagenta = Color.FromArgb(255, 0, 201);
        public static readonly Color AccentCyan = Color.FromArgb(0, 133, 226);
        public static readonly Color AccentPurple = Color.FromArgb(180, 0, 130);
        public static readonly Color Text = Color.FromArgb(240, 240, 245);
        public static readonly Color Muted = Color.FromArgb(150, 155, 165);
        public static readonly Color Line = Color.FromArgb(58, 62, 74);
        public static readonly Color StatusOk = Color.FromArgb(140, 200, 255);
        public static readonly Color StatusError = Color.FromArgb(255, 120, 110);
    }

    internal sealed class MonitorOption
    {
        public readonly string Device;
        public readonly string Label;

        public MonitorOption(string device, string label)
        {
            Device = device;
            Label = label;
        }
    }

    internal sealed class Profile
    {
        public string Name;
        public int Brightness;
        public int Contrast;
        public int HotkeyMods;
        public int HotkeyKey;

        public Profile(string name, int brightness, int contrast, int mods, int key)
        {
            Name = name;
            Brightness = brightness;
            Contrast = contrast;
            HotkeyMods = mods;
            HotkeyKey = key;
        }

        public Profile Clone()
        {
            return new Profile(Name, Brightness, Contrast, HotkeyMods, HotkeyKey);
        }
    }

    internal static class Profiles
    {
        public const int Count = 3;
        public static readonly Profile[] All = new Profile[Count];
        public static int Active = -1;

        // اختصار إعادة الضبط
        public const int ResetId = 1100;
        public static int ResetMods = 0;
        public static int ResetKey = 0;

        static Profiles()
        {
            All[0] = new Profile("خفيف", 115, 108, 3, (int)Keys.D1);
            All[1] = new Profile("متوسط", 140, 122, 3, (int)Keys.D2);
            All[2] = new Profile("قوي", 170, 138, 3, (int)Keys.D3);
        }
    }

    internal static class Hotkey
    {
        public const int ModAlt = 1;
        public const int ModCtrl = 2;
        public const int ModShift = 4;
        public const int ModWin = 8;
        public const int ModNoRepeat = 0x4000;

        public static bool IsFunctionKey(int key)
        {
            Keys k = (Keys)key;
            return k >= Keys.F1 && k <= Keys.F24;
        }

        public static string KeyName(int key)
        {
            Keys k = (Keys)key;
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + ((int)(k - Keys.NumPad0));
            if (k == Keys.OemMinus) return "-";
            if (k == Keys.Oemplus) return "+";
            if (k == Keys.Oemcomma) return ",";
            if (k == Keys.OemPeriod) return ".";
            return k.ToString();
        }

        public static string Text(int mods, int key)
        {
            if (key == 0) return "بدون اختصار";

            var parts = new List<string>();
            if ((mods & ModCtrl) != 0) parts.Add("Ctrl");
            if ((mods & ModAlt) != 0) parts.Add("Alt");
            if ((mods & ModShift) != 0) parts.Add("Shift");
            if ((mods & ModWin) != 0) parts.Add("Win");
            parts.Add(KeyName(key));
            return string.Join(" + ", parts.ToArray());
        }
    }

    internal static class Gamma
    {
        public const int BrightnessMin = 80;
        public const int BrightnessMax = 250;
        public const int BrightnessDefault = 100;

        public const int ContrastMin = 70;
        public const int ContrastMax = 160;
        public const int ContrastDefault = 100;

        public static int Brightness = BrightnessDefault;
        public static int Contrast = ContrastDefault;
        public static string Target = "";

        [StructLayout(LayoutKind.Sequential)]
        private struct RAMP
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Blue;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDC(string lpszDriver, string lpszDevice, string lpszOutput, IntPtr lpInitData);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool SetDeviceGammaRamp(IntPtr hdc, ref RAMP ramp);

        public static int ClampBrightness(int value)
        {
            if (value < BrightnessMin) return BrightnessMin;
            if (value > BrightnessMax) return BrightnessMax;
            return value;
        }

        public static int ClampContrast(int value)
        {
            if (value < ContrastMin) return ContrastMin;
            if (value > ContrastMax) return ContrastMax;
            return value;
        }

        public static int AutoContrast(int brightness)
        {
            return ClampContrast(100 + (int)Math.Round((brightness - 100) * 0.55));
        }

        public static List<MonitorOption> GetMonitorOptions()
        {
            var list = new List<MonitorOption>();
            list.Add(new MonitorOption("", "كل الشاشات"));

            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                Screen screen = screens[i];
                string label = string.Format("شاشة {0} — \u200E{1}×{2}\u200E{3}",
                    i + 1, screen.Bounds.Width, screen.Bounds.Height,
                    screen.Primary ? " (الرئيسية)" : "");
                list.Add(new MonitorOption(screen.DeviceName, label));
            }
            return list;
        }

        public static string GetTargetLabel()
        {
            List<MonitorOption> options = GetMonitorOptions();
            foreach (MonitorOption option in options)
                if (string.Equals(option.Device, Target, StringComparison.OrdinalIgnoreCase))
                    return option.Label;
            return options[0].Label;
        }

        public static bool Apply(string device, int brightness, int contrast)
        {
            Brightness = ClampBrightness(brightness);
            Contrast = ClampContrast(contrast);

            RAMP ramp = BuildRamp(Brightness / 100.0, Contrast / 100.0);
            bool ok = false;

            if (string.IsNullOrEmpty(device))
            {
                foreach (Screen screen in Screen.AllScreens)
                    if (ApplyToDevice(screen.DeviceName, ref ramp)) ok = true;

                if (!ok)
                {
                    IntPtr hdc = GetDC(IntPtr.Zero);
                    if (hdc != IntPtr.Zero)
                    {
                        if (SetDeviceGammaRamp(hdc, ref ramp)) ok = true;
                        ReleaseDC(IntPtr.Zero, hdc);
                    }
                }
            }
            else
            {
                ok = ApplyToDevice(device, ref ramp);
            }

            return ok;
        }

        public static void ResetAll()
        {
            RAMP ramp = BuildRamp(1.0, 1.0);
            foreach (Screen screen in Screen.AllScreens) ApplyToDevice(screen.DeviceName, ref ramp);
        }

        private static bool ApplyToDevice(string device, ref RAMP ramp)
        {
            IntPtr hdc = IntPtr.Zero;
            try
            {
                hdc = CreateDC(device, null, null, IntPtr.Zero);
                if (hdc == IntPtr.Zero) return false;
                return SetDeviceGammaRamp(hdc, ref ramp);
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        private static RAMP BuildRamp(double gamma, double contrast)
        {
            var channel = new ushort[256];
            for (int i = 0; i < 256; i++)
            {
                double v = Math.Pow(i / 255.0, 1.0 / gamma);
                v = (v - 0.5) * contrast + 0.5;
                if (v < 0) v = 0;
                if (v > 1) v = 1;
                channel[i] = (ushort)Math.Round(v * 65535.0);
            }

            var ramp = new RAMP();
            ramp.Red = (ushort[])channel.Clone();
            ramp.Green = (ushort[])channel.Clone();
            ramp.Blue = (ushort[])channel.Clone();
            return ramp;
        }
    }

    internal static class Settings
    {
        private const string KeyPath = @"Software\NEXbrightness";

        public static bool Exists()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                    return key != null && key.GetValue("brightness") != null;
            }
            catch
            {
                return false;
            }
        }

        public static void Load()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    if (key == null) return;

                    object brightness = key.GetValue("brightness");
                    object contrast = key.GetValue("contrast");
                    object target = key.GetValue("target");
                    object active = key.GetValue("active");

                    if (brightness is int) Gamma.Brightness = Gamma.ClampBrightness((int)brightness);
                    if (contrast is int) Gamma.Contrast = Gamma.ClampContrast((int)contrast);
                    if (target is string) Gamma.Target = (string)target;
                    if (active is int) Profiles.Active = (int)active;

                    object resetMods = key.GetValue("reset.mods");
                    object resetKey = key.GetValue("reset.key");
                    if (resetMods is int) Profiles.ResetMods = (int)resetMods;
                    if (resetKey is int) Profiles.ResetKey = (int)resetKey;

                    for (int i = 0; i < Profiles.Count; i++)
                    {
                        string prefix = "p" + i + ".";
                        object name = key.GetValue(prefix + "name");
                        object pBrightness = key.GetValue(prefix + "brightness");
                        object pContrast = key.GetValue(prefix + "contrast");
                        object mods = key.GetValue(prefix + "mods");
                        object hotkey = key.GetValue(prefix + "key");

                        Profile profile = Profiles.All[i];
                        if (name is string && ((string)name).Trim().Length > 0) profile.Name = ((string)name).Trim();
                        if (pBrightness is int) profile.Brightness = Gamma.ClampBrightness((int)pBrightness);
                        if (pContrast is int) profile.Contrast = Gamma.ClampContrast((int)pContrast);
                        if (mods is int) profile.HotkeyMods = (int)mods;
                        if (hotkey is int) profile.HotkeyKey = (int)hotkey;
                    }
                }
            }
            catch
            {
            }
        }

        public static void Save()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key == null) return;

                    key.SetValue("brightness", Gamma.Brightness, RegistryValueKind.DWord);
                    key.SetValue("contrast", Gamma.Contrast, RegistryValueKind.DWord);
                    key.SetValue("target", Gamma.Target ?? "", RegistryValueKind.String);
                    key.SetValue("active", Profiles.Active, RegistryValueKind.DWord);
                    key.SetValue("reset.mods", Profiles.ResetMods, RegistryValueKind.DWord);
                    key.SetValue("reset.key", Profiles.ResetKey, RegistryValueKind.DWord);

                    for (int i = 0; i < Profiles.Count; i++)
                    {
                        string prefix = "p" + i + ".";
                        Profile profile = Profiles.All[i];
                        key.SetValue(prefix + "name", profile.Name ?? "", RegistryValueKind.String);
                        key.SetValue(prefix + "brightness", profile.Brightness, RegistryValueKind.DWord);
                        key.SetValue(prefix + "contrast", profile.Contrast, RegistryValueKind.DWord);
                        key.SetValue(prefix + "mods", profile.HotkeyMods, RegistryValueKind.DWord);
                        key.SetValue(prefix + "key", profile.HotkeyKey, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
            }
        }
    }

    // يحذف أي تشغيل تلقائي سابق (التشغيل مع ويندوز تم إلغاؤه)
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NEX brightness";

        public static void RemoveLegacy()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null && key.GetValue(ValueName) != null)
                        key.DeleteValue(ValueName, false);
                }
            }
            catch
            {
            }
        }
    }

    // ============================================================
    //  أيقونة الشعار (تُرسم برمجياً بألوان الشعار)
    // ============================================================
    internal static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateSun(int size, out IntPtr handle)
        {
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    float center = size / 2f;
                    float radius = size * 0.20f;
                    float inner = radius + size * 0.085f;
                    float outer = size * 0.44f;
                    float thickness = Math.Max(1.3f, size * 0.075f);

                    using (var penM = new Pen(Palette.AccentMagenta, thickness))
                    {
                        penM.StartCap = LineCap.Round;
                        penM.EndCap = LineCap.Round;

                        for (int i = 0; i < 8; i++)
                        {
                            double angle = Math.PI * i / 4.0;
                            float x1 = center + (float)(Math.Cos(angle) * inner);
                            float y1 = center + (float)(Math.Sin(angle) * inner);
                            float x2 = center + (float)(Math.Cos(angle) * outer);
                            float y2 = center + (float)(Math.Sin(angle) * outer);
                            g.DrawLine(penM, x1, y1, x2, y2);
                        }
                    }

                    using (var brush = new SolidBrush(Palette.AccentMagenta))
                    {
                        g.FillEllipse(brush, center - radius, center - radius, radius * 2f, radius * 2f);
                    }

                    using (var penC = new Pen(Palette.AccentCyan, thickness))
                    {
                        penC.StartCap = LineCap.Round;
                        penC.EndCap = LineCap.Round;
                        float topY = center - outer;
                        for (int i = 0; i < 4; i++)
                        {
                            double angle = Math.PI * i / 2.0;
                            float x1 = center;
                            float y1 = topY;
                            float x2 = center + (float)(Math.Cos(angle) * (outer * 0.7f));
                            float y2 = center + (float)(Math.Sin(angle) * (outer * 0.7f));
                            g.DrawLine(penC, x1, y1, x2, y2);
                        }
                    }
                }

                handle = bmp.GetHicon();
            }

            return Icon.FromHandle(handle);
        }

        // أيقونة بنمط نيون: خلفية داكنة بزوايا مدورة + قوسان متوهجان بتدرج ماجنتا → أزرق
        public static Icon CreateNeon(int size, out IntPtr handle)
        {
            // نرسم بدقة 4 أضعاف ثم نصغّر، عشان الحواف تكون ناعمة
            int big = size * 4;
            using (var bmp = new Bitmap(big, big, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    float s = big;
                    float r = s * 0.22f;
                    using (GraphicsPath bg = RoundedRect(new RectangleF(0, 0, s - 1, s - 1), r))
                    using (var bgBrush = new SolidBrush(Color.FromArgb(15, 18, 24)))
                        g.FillPath(bgBrush, bg);

                    // قوس علوي-يمين وقوس سفلي-يسار (مثل الشعار)
                    DrawNeonArc(g, s, new RectangleF(s * 0.08f, s * 0.08f, s * 0.84f, s * 0.84f), 200f, 100f);
                    DrawNeonArc(g, s, new RectangleF(s * 0.08f, s * 0.08f, s * 0.84f, s * 0.84f), 20f, 100f);

                    // نقطة نيون مركزية صغيرة
                    using (var core = new SolidBrush(Color.FromArgb(255, 0, 201)))
                        g.FillEllipse(core, s / 2f - s * 0.09f, s / 2f - s * 0.09f, s * 0.18f, s * 0.18f);
                }

                using (var small = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    using (Graphics sg = Graphics.FromImage(small))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        sg.SmoothingMode = SmoothingMode.AntiAlias;
                        sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        sg.Clear(Color.Transparent);
                        sg.DrawImage(bmp, new Rectangle(0, 0, size, size));
                    }
                    handle = small.GetHicon();
                }
            }
            return Icon.FromHandle(handle);
        }

        private static void DrawNeonArc(Graphics g, float size, RectangleF rect, float startAngle, float sweep)
        {
            float[] widths = { size * 0.22f, size * 0.12f, size * 0.05f };
            Color[] glow = { Color.FromArgb(40, 255, 0, 201), Color.FromArgb(90, 200, 0, 220), Color.FromArgb(255, 255, 0, 201) };
            for (int i = 0; i < widths.Length; i++)
            {
                using (var pen = new Pen(glow[i], Math.Max(1f, widths[i])))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    if (i == widths.Length - 1)
                    {
                        using (var grad = new LinearGradientBrush(rect, Palette.AccentMagenta, Palette.AccentCyan, 45f))
                        {
                            pen.Brush = grad;
                            g.DrawArc(pen, rect, startAngle, sweep);
                        }
                    }
                    else
                    {
                        g.DrawArc(pen, rect, startAngle, sweep);
                    }
                }
            }
        }

        private static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Destroy(IntPtr handle)
        {
            if (handle != IntPtr.Zero)
            {
                try { DestroyIcon(handle); }
                catch { }
            }
        }
    }

    internal sealed class Slider : Control
    {
        private const int Pad = 12;
        private const int TrackHeight = 6;

        private int minimum;
        private int maximum = 100;
        private int current;
        private bool dragging;

        public event EventHandler ValueChanged;

        public Slider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 30;
            Cursor = Cursors.Hand;
            BackColor = Palette.Bg;
        }

        public int Minimum
        {
            get { return minimum; }
            set { minimum = value; if (current < minimum) Value = minimum; Invalidate(); }
        }

        public int Maximum
        {
            get { return maximum; }
            set { maximum = value; if (current > maximum) Value = maximum; Invalidate(); }
        }

        public int Value
        {
            get { return current; }
            set
            {
                int v = value;
                if (v < minimum) v = minimum;
                if (v > maximum) v = maximum;
                if (v == current) return;
                current = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                Capture = true;
                SetFromX(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
        }

        private void SetFromX(int x)
        {
            int usable = Width - Pad * 2;
            if (usable <= 0) return;
            double ratio = (double)(x - Pad) / usable;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            Value = minimum + (int)Math.Round(ratio * (maximum - minimum));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int centerY = Height / 2;
            var track = new RectangleF(Pad, centerY - TrackHeight / 2f, Width - Pad * 2, TrackHeight);

            using (GraphicsPath back = RoundedRect(track, TrackHeight / 2f))
            using (var brush = new SolidBrush(Color.FromArgb(58, 62, 74)))
                g.FillPath(brush, back);

            double ratio = maximum > minimum ? (double)(current - minimum) / (maximum - minimum) : 0;
            float thumbX = Pad + (float)(ratio * (Width - Pad * 2));

            if (thumbX > Pad + 1)
            {
                var fill = new RectangleF(Pad, centerY - TrackHeight / 2f, thumbX - Pad, TrackHeight);
                using (GraphicsPath accentPath = RoundedRect(fill, TrackHeight / 2f))
                using (var accentBrush = new SolidBrush(Palette.AccentMagenta))
                    g.FillPath(accentBrush, accentPath);
            }

            float r = 9f;
            using (var thumb = new SolidBrush(Color.FromArgb(245, 245, 250)))
                g.FillEllipse(thumb, thumbX - r, centerY - r, r * 2, r * 2);
            using (var pen = new Pen(Palette.AccentMagenta, 2.2f))
                g.DrawEllipse(pen, thumbX - r, centerY - r, r * 2, r * 2);
        }

        private static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ToastForm : Form
    {
        private readonly Timer timer;
        private int phase;
        private int counter;

        public ToastForm(string title, string detail)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Palette.Bg;
            ClientSize = new Size(320, 96);
            DoubleBuffered = true;
            Opacity = 0.0;

            Label logoLabel = new Label();
            logoLabel.Text = "NEX";
            logoLabel.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            logoLabel.ForeColor = Palette.AccentMagenta;
            logoLabel.BackColor = Color.Transparent;
            logoLabel.TextAlign = ContentAlignment.MiddleCenter;
            logoLabel.Bounds = new Rectangle(12, 10, 296, 32);
            Controls.Add(logoLabel);

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            titleLabel.ForeColor = Palette.AccentCyan;
            titleLabel.BackColor = Color.Transparent;
            titleLabel.TextAlign = ContentAlignment.MiddleCenter;
            titleLabel.Bounds = new Rectangle(12, 36, 296, 28);
            Controls.Add(titleLabel);

            Label detailLabel = new Label();
            detailLabel.Text = detail;
            detailLabel.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            detailLabel.ForeColor = Palette.Muted;
            detailLabel.BackColor = Color.Transparent;
            detailLabel.TextAlign = ContentAlignment.MiddleCenter;
            detailLabel.Bounds = new Rectangle(12, 64, 296, 22);
            Controls.Add(detailLabel);

            timer = new Timer();
            timer.Interval = 25;
            timer.Tick += OnTick;
        }

        public void ShowToast()
        {
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(work.Left + (work.Width - Width) / 2, work.Bottom - Height - 56);
            Show();
            timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            counter++;

            if (phase == 0)
            {
                Opacity = Math.Min(1.0, counter / 8.0);
                if (counter >= 8) { phase = 1; counter = 0; }
            }
            else if (phase == 1)
            {
                if (counter >= 64) { phase = 2; counter = 0; }
            }
            else
            {
                Opacity = Math.Max(0.0, 1.0 - counter / 12.0);
                if (counter >= 12)
                {
                    timer.Stop();
                    Close();
                }
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000;
                cp.ExStyle |= 0x00000080;
                return cp;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width, Height), 12f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(90, 94, 110), 1f))
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 12f))
                e.Graphics.DrawPath(pen, path);

            using (var bar = new SolidBrush(Palette.AccentMagenta))
                e.Graphics.FillRectangle(bar, 12, 0, Width - 24, 3);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }

        private static GraphicsPath Rounded(Rectangle rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ProfileEditor : Form
    {
        private readonly int index;
        private readonly Action onSaved;

        private readonly TextBox nameBox;
        private readonly Slider brightnessSlider;
        private readonly Slider contrastSlider;
        private readonly Label brightnessValue;
        private readonly Label contrastValue;
        private readonly Button hotkeyButton;
        private readonly Label hintLabel;
        private readonly ModChips chips;

        private bool capturing;
        private int hotkeyMods;
        private int hotkeyKey;

        public ProfileEditor(int index, Action onSaved)
        {
            this.index = index;
            this.onSaved = onSaved;

            Profile profile = Profiles.All[index];
            hotkeyMods = profile.HotkeyMods;
            hotkeyKey = profile.HotkeyKey;

            SuspendLayout();

            Text = "NEX brightness";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Palette.Bg;
            ClientSize = new Size(340, 352);
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;
            KeyPreview = true;

            Label logo = new Label();
            logo.Text = "NEX";
            logo.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            logo.ForeColor = Palette.AccentMagenta;
            logo.BackColor = Color.Transparent;
            logo.TextAlign = ContentAlignment.MiddleCenter;
            logo.Bounds = new Rectangle(18, 10, 304, 26);
            logo.RightToLeft = RightToLeft.No;
            Controls.Add(logo);

            Label title = MakeLabel("تعديل البروفايل", 18, 38, 304, 24, 12f, FontStyle.Bold, Palette.Text);
            Controls.Add(title);

            Label nameTitle = MakeLabel("الاسم", 250, 70, 72, 24, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(nameTitle);

            nameBox = new TextBox();
            nameBox.Bounds = new Rectangle(18, 68, 226, 26);
            nameBox.BackColor = Color.FromArgb(44, 47, 56);
            nameBox.ForeColor = Palette.Text;
            nameBox.BorderStyle = BorderStyle.FixedSingle;
            nameBox.Font = new Font("Segoe UI", 10f);
            nameBox.RightToLeft = RightToLeft.Yes;
            nameBox.Text = profile.Name;
            Controls.Add(nameBox);

            Label brightnessTitle = MakeLabel("السطوع", 250, 110, 72, 22, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(brightnessTitle);

            brightnessValue = MakeLabel(profile.Brightness + "%", 18, 108, 120, 24, 11.5f, FontStyle.Bold, Palette.AccentMagenta);
            brightnessValue.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(brightnessValue);

            brightnessSlider = new Slider();
            brightnessSlider.Minimum = Gamma.BrightnessMin;
            brightnessSlider.Maximum = Gamma.BrightnessMax;
            brightnessSlider.Bounds = new Rectangle(18, 134, 304, 30);
            brightnessSlider.Value = profile.Brightness;
            brightnessSlider.ValueChanged += OnBrightnessChanged;
            Controls.Add(brightnessSlider);

            Label contrastTitle = MakeLabel("التباين", 250, 174, 72, 22, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(contrastTitle);

            contrastValue = MakeLabel(profile.Contrast + "%", 18, 172, 120, 24, 11.5f, FontStyle.Bold, Palette.AccentCyan);
            contrastValue.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(contrastValue);

            contrastSlider = new Slider();
            contrastSlider.Minimum = Gamma.ContrastMin;
            contrastSlider.Maximum = Gamma.ContrastMax;
            contrastSlider.Bounds = new Rectangle(18, 198, 304, 30);
            contrastSlider.Value = profile.Contrast;
            contrastSlider.ValueChanged += OnContrastChanged;
            Controls.Add(contrastSlider);

            Label hotkeyTitle = MakeLabel("الاختصار", 250, 238, 72, 22, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(hotkeyTitle);

            hotkeyButton = MakeButton("", 72, 234, 174, 32, 9.25f, FontStyle.Bold);
            hotkeyButton.Click += OnHotkeyClick;
            Controls.Add(hotkeyButton);

            Button clear = MakeButton("مسح", 18, 234, 50, 32, 9f, FontStyle.Regular);
            clear.Click += delegate
            {
                capturing = false;
                hotkeyMods = 0;
                hotkeyKey = 0;
                UpdateHotkeyButton();
            };
            Controls.Add(clear);

            hintLabel = MakeLabel("اضغط زر الاختصار ثم اضغط المفاتيح (مثال: Ctrl + Alt + 1)", 18, 268, 304, 18, 8.25f, FontStyle.Regular, Palette.Muted);
            Controls.Add(hintLabel);
            hintLabel.Visible = false;
            chips = new ModChips(this, 268);

            var separator = new Panel();
            separator.BackColor = Palette.Line;
            separator.Bounds = new Rectangle(18, 296, 304, 1);
            Controls.Add(separator);

            Button save = MakeButton("حفظ", 18, 312, 148, 38, 10f, FontStyle.Bold);
            save.BackColor = Palette.AccentMagenta;
            save.ForeColor = Color.FromArgb(32, 26, 12);
            save.FlatAppearance.BorderColor = Palette.AccentMagenta;
            save.FlatAppearance.MouseOverBackColor = Palette.AccentMagenta;
            save.Click += OnSave;
            Controls.Add(save);

            Button cancel = MakeButton("إلغاء", 174, 312, 148, 38, 10f, FontStyle.Regular);
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);

            UpdateHotkeyButton();
            ResumeLayout(false);
        }

        private Label MakeLabel(string text, int x, int y, int w, int h, float size, FontStyle style, Color color)
        {
            var label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.Bounds = new Rectangle(x, y, w, h);
            label.Font = new Font("Segoe UI", size, style);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.TextAlign = ContentAlignment.MiddleRight;
            return label;
        }

        private Button MakeButton(string text, int x, int y, int w, int h, float size, FontStyle style)
        {
            var button = new Button();
            button.Text = text;
            button.Bounds = new Rectangle(x, y, w, h);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 78);
            button.FlatAppearance.MouseOverBackColor = Palette.CardHover;
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(62, 66, 78);
            button.BackColor = Palette.Card;
            button.ForeColor = Palette.Text;
            button.Font = new Font("Segoe UI", size, style);
            button.Cursor = Cursors.Hand;
            button.TabStop = false;
            button.RightToLeft = RightToLeft.Yes;
            return button;
        }

        private void OnBrightnessChanged(object sender, EventArgs e)
        {
            brightnessValue.Text = brightnessSlider.Value + "%";
        }

        private void OnContrastChanged(object sender, EventArgs e)
        {
            contrastValue.Text = contrastSlider.Value + "%";
        }

        private void OnHotkeyClick(object sender, EventArgs e)
        {
            capturing = true;
            hotkeyButton.Text = "اضغط المفاتيح الآن…";
            hotkeyButton.ForeColor = Palette.AccentMagenta;
            hintLabel.Text = "Esc للإلغاء — استخدم Ctrl أو Alt أو Shift مع المفتاح";
        }

        private void UpdateHotkeyButton()
        {
            hotkeyButton.Text = Hotkey.Text(hotkeyMods, hotkeyKey);
            hotkeyButton.ForeColor = hotkeyKey == 0 ? Palette.Muted : Palette.Text;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!capturing) return base.ProcessCmdKey(ref msg, keyData);

            Keys key = keyData & Keys.KeyCode;

            if (key == Keys.Escape)
            {
                capturing = false;
                UpdateHotkeyButton();
                hintLabel.Text = "اضغط زر الاختصار ثم اضغط المفاتيح (مثال: Ctrl + Alt + 1)";
                return true;
            }

            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu ||
                key == Keys.LWin || key == Keys.RWin || key == Keys.None)
                return true;

            int mods = 0;
            if ((keyData & Keys.Control) == Keys.Control) mods |= Hotkey.ModCtrl;
            if ((keyData & Keys.Alt) == Keys.Alt) mods |= Hotkey.ModAlt;
            if ((keyData & Keys.Shift) == Keys.Shift) mods |= Hotkey.ModShift;

            hotkeyMods = mods;
            hotkeyKey = (int)key;
            capturing = false;
            UpdateHotkeyButton();
            hintLabel.Text = "اضغط زر الاختصار ثم اضغط المفاتيح (مثال: Ctrl + Alt + 1)";
            return true;
        }

        private void OnSave(object sender, EventArgs e)
        {
            string name = nameBox.Text.Trim();
            if (name.Length == 0) name = "بروفايل " + (index + 1);
            if (name.Length > 24) name = name.Substring(0, 24);

            if (hotkeyKey != 0)
            {
                if (hotkeyMods == 0 && !Hotkey.IsFunctionKey(hotkeyKey))
                {
                    MessageBox.Show("الاختصار يحتاج Ctrl أو Alt أو Shift (أو مفتاح F1–F12).",
                        "NEX brightness", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                for (int i = 0; i < Profiles.Count; i++)
                {
                    if (i == index) continue;
                    Profile other = Profiles.All[i];
                    if (other.HotkeyKey == hotkeyKey && other.HotkeyMods == hotkeyMods)
                    {
                        MessageBox.Show("هذا الاختصار مستخدم للبروفايل «" + other.Name + "».",
                            "NEX brightness", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            }

            Profile profile = Profiles.All[index];
            profile.Name = name;
            profile.Brightness = brightnessSlider.Value;
            profile.Contrast = contrastSlider.Value;
            profile.HotkeyMods = hotkeyKey == 0 ? 0 : hotkeyMods;
            profile.HotkeyKey = hotkeyKey;

            if (onSaved != null) onSaved();
            Close();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width, Height), 14f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(70, 74, 88), 1f))
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 14f))
                e.Graphics.DrawPath(pen, path);

            using (var bar = new SolidBrush(Palette.AccentMagenta))
                e.Graphics.FillRectangle(bar, 12, 0, Width - 24, 3);
        }

        private static GraphicsPath Rounded(Rectangle rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // نافذة صغيرة لتسجيل اختصار إعادة الضبط
    internal sealed class ResetHotkeyDialog : Form
    {
        private readonly Label info;
        private readonly ModChips chips;
        public int Mods;
        public int Key;

        public ResetHotkeyDialog(int mods, int key)
        {
            Mods = mods;
            Key = key;

            Text = "NEX brightness";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = Palette.Bg;
            ForeColor = Palette.Text;
            ClientSize = new Size(340, 150);
            Font = new Font("Segoe UI", 9.5f);

            info = new Label();
            info.Bounds = new Rectangle(12, 14, 316, 56);
            info.TextAlign = ContentAlignment.MiddleCenter;
            info.ForeColor = Palette.Text;
            Controls.Add(info);

            chips = new ModChips(this, 74);

            Button ok = MakeButton("حفظ", 12, 108, 100, 32);
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            Controls.Add(ok);

            Button clear = MakeButton("مسح", 120, 108, 100, 32);
            clear.Click += delegate { Mods = 0; Key = 0; DialogResult = DialogResult.OK; };
            Controls.Add(clear);

            Button cancel = MakeButton("إلغاء", 228, 108, 100, 32);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            UpdateText();
        }

        private static Button MakeButton(string text, int x, int y, int w, int h)
        {
            var b = new Button();
            b.Text = text;
            b.Bounds = new Rectangle(x, y, w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 78);
            b.FlatAppearance.MouseOverBackColor = Palette.CardHover;
            b.BackColor = Palette.Card;
            b.ForeColor = Palette.Text;
            b.TabStop = false;
            b.Cursor = Cursors.Hand;
            return b;
        }

        private void UpdateText()
        {
            info.Text = Key == 0
                ? "لا يوجد اختصار.\nاضغط اختصاراً جديداً ثم حفظ"
                : "الاختصار الحالي: " + Hotkey.Text(Mods, Key) + "\nاضغط اختصاراً جديداً ثم حفظ";
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;

            if (key == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                return true;
            }

            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu ||
                key == Keys.LWin || key == Keys.RWin || key == Keys.None)
                return true;

            int mods = 0;
            if ((keyData & Keys.Control) == Keys.Control) mods |= Hotkey.ModCtrl;
            if ((keyData & Keys.Alt) == Keys.Alt) mods |= Hotkey.ModAlt;
            if ((keyData & Keys.Shift) == Keys.Shift) mods |= Hotkey.ModShift;

            if (mods == 0 && !Hotkey.IsFunctionKey((int)key))
            {
                info.Text = "الاختصار يحتاج Ctrl أو Alt أو Shift (أو F1–F12)";
                return true;
            }

            Mods = mods;
            Key = (int)key;
            UpdateText();
            return true;
        }
    }

    // مؤشرات بصرية لأزرار التعديل: تضيء تلقائياً عند الضغط عليها
    internal sealed class ModChips
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static readonly string[] Names = { "Ctrl", "Alt", "Shift", "Win" };
        private static readonly int[] Flags = { Hotkey.ModCtrl, Hotkey.ModAlt, Hotkey.ModShift, Hotkey.ModWin };
        private static readonly int[][] VKeys =
        {
            new[] { 0x11 },
            new[] { 0x12 },
            new[] { 0x10 },
            new[] { 0x5B, 0x5C }
        };

        private readonly Label[] labels = new Label[4];
        private readonly Timer timer;
        private int lastMask = -1;

        public ModChips(Form owner, int y)
        {
            for (int i = 0; i < 4; i++)
            {
                var l = new Label();
                l.Text = Names[i];
                l.AutoSize = false;
                l.Bounds = new Rectangle(18 + i * 78, y, 68, 24);
                l.TextAlign = ContentAlignment.MiddleCenter;
                l.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                l.BackColor = Palette.Card;
                l.ForeColor = Palette.Muted;
                owner.Controls.Add(l);
                labels[i] = l;
            }

            timer = new Timer();
            timer.Interval = 60;
            timer.Tick += delegate { Refresh(); };
            timer.Start();
            owner.FormClosed += delegate { Stop(); };
        }

        private void Refresh()
        {
            int mask = 0;
            for (int i = 0; i < 4; i++)
                foreach (int vk in VKeys[i])
                    if ((GetAsyncKeyState(vk) & 0x8000) != 0) mask |= Flags[i];

            if (mask == lastMask) return;
            lastMask = mask;

            for (int i = 0; i < 4; i++)
            {
                bool on = (mask & Flags[i]) != 0;
                labels[i].BackColor = on ? Palette.AccentMagenta : Palette.Card;
                labels[i].ForeColor = on ? Color.FromArgb(32, 26, 12) : Palette.Muted;
            }
        }

        public void Stop()
        {
            try { timer.Stop(); timer.Dispose(); }
            catch { }
        }
    }

    // نافذة "عن التطبيق": الاسم والمطور والإصدار ورابط GitHub
    internal sealed class AboutForm : Form
    {
        // ← غيّر الرابط إلى رابط مستودعك على GitHub
        public const string GitHubUrl = "https://github.com/YOUR-USERNAME/NEXbrightness";

        public AboutForm()
        {
            Text = "عن NEXbrightness";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Palette.Bg;
            ForeColor = Palette.Text;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(340, 250);

            Controls.Add(new Label
            {
                Text = "NEX",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = Palette.AccentMagenta,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, 14, 340, 40)
            });

            Controls.Add(new Label
            {
                Text = "NEXbrightness",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Palette.AccentCyan,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, 58, 340, 24)
            });

            Controls.Add(new Label
            {
                Text = "الإصدار " + Application.ProductVersion,
                ForeColor = Palette.Muted,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, 86, 340, 22)
            });

            Controls.Add(new Label
            {
                Text = "المطور: Dr and Expert in Engineering NEX",
                ForeColor = Palette.Text,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(0, 116, 340, 22)
            });

            var link = new LinkLabel();
            link.Text = GitHubUrl;
            link.TextAlign = ContentAlignment.MiddleCenter;
            link.LinkColor = Palette.AccentCyan;
            link.ActiveLinkColor = Palette.AccentMagenta;
            link.VisitedLinkColor = Palette.AccentCyan;
            link.Bounds = new Rectangle(10, 152, 320, 22);
            link.LinkClicked += delegate
            {
                try { System.Diagnostics.Process.Start(GitHubUrl); }
                catch { }
            };
            Controls.Add(link);

            var close = new Button();
            close.Text = "إغلاق";
            close.Bounds = new Rectangle(120, 196, 100, 32);
            close.FlatStyle = FlatStyle.Flat;
            close.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 78);
            close.BackColor = Palette.Card;
            close.ForeColor = Palette.Text;
            close.Click += delegate { Close(); };
            Controls.Add(close);
        }
    }

    internal sealed class HotkeyWindow : NativeWindow
    {
        public event Action<int> Pressed;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }

        public void Destroy()
        {
            try { DestroyHandle(); }
            catch { }
        }
    }

    // ============================================================
    //  لوحة التحكم المنبثقة
    // ============================================================
    internal sealed class PopupForm : Form
    {
        private readonly Slider brightnessSlider;
        private readonly Slider contrastSlider;
        private readonly Label brightnessValue;
        private readonly Label contrastValue;
        private readonly Label statusLabel;
        private readonly Button monitorButton;
        private readonly Button[] profileButtons;
        private readonly Button[] editButtons;

        private readonly Action profilesChanged;
        private List<MonitorOption> monitors;
        private int monitorIndex;
        private bool updating;
        private bool suppressHide;

        public bool AllowClose { get; set; }

        public PopupForm(Action exitAction, Action profilesChanged)
        {
            this.profilesChanged = profilesChanged;

            profileButtons = new Button[Profiles.Count];
            editButtons = new Button[Profiles.Count];

            SuspendLayout();

            Text = "NEX brightness";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Palette.Bg;
            ClientSize = new Size(320, 482);
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            Label logo = new Label();
            logo.Text = "NEX";
            logo.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            logo.ForeColor = Palette.AccentMagenta;
            logo.BackColor = Color.Transparent;
            logo.TextAlign = ContentAlignment.MiddleCenter;
            logo.Bounds = new Rectangle(18, 8, 284, 36);
            logo.RightToLeft = RightToLeft.No;
            Controls.Add(logo);

            Label header = new Label();
            header.Text = "brightness";
            header.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            header.ForeColor = Palette.AccentCyan;
            header.BackColor = Color.Transparent;
            header.TextAlign = ContentAlignment.MiddleCenter;
            header.Bounds = new Rectangle(18, 38, 284, 22);
            header.RightToLeft = RightToLeft.No;
            Controls.Add(header);

            Label subtitle = MakeLabel("بروفايلات السطوع — عدّل الاسم والنِسب والاختصار", 18, 62, 284, 20, 8.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(subtitle);

            monitorButton = MakeButton("", 18, 88, 284, 34, 9.75f, FontStyle.Bold);
            monitorButton.ForeColor = Palette.AccentMagenta;
            monitorButton.TextAlign = ContentAlignment.MiddleCenter;
            monitorButton.Click += OnMonitorClick;
            Controls.Add(monitorButton);

            int y = 130;
            for (int i = 0; i < Profiles.Count; i++)
            {
                int index = i;

                Button edit = MakeButton("تعديل", 18, y, 44, 42, 8.25f, FontStyle.Regular);
                edit.ForeColor = Palette.Muted;
                edit.Click += delegate { OpenEditor(index); };
                editButtons[i] = edit;
                Controls.Add(edit);

                Button button = MakeButton("", 66, y, 236, 42, 9.75f, FontStyle.Bold);
                button.AutoEllipsis = true;
                button.Click += delegate { ApplyProfile(index, false); };
                profileButtons[i] = button;
                Controls.Add(button);

                y += 46;
            }

            Label brightnessTitle = MakeLabel("السطوع", 150, 272, 152, 22, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(brightnessTitle);

            brightnessValue = MakeLabel("100%", 18, 270, 130, 24, 12f, FontStyle.Bold, Palette.AccentMagenta);
            brightnessValue.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(brightnessValue);

            brightnessSlider = new Slider();
            brightnessSlider.Minimum = Gamma.BrightnessMin;
            brightnessSlider.Maximum = Gamma.BrightnessMax;
            brightnessSlider.Location = new Point(18, 298);
            brightnessSlider.Size = new Size(284, 30);
            brightnessSlider.ValueChanged += OnBrightnessChanged;
            Controls.Add(brightnessSlider);

            Label contrastTitle = MakeLabel("التباين", 150, 334, 152, 22, 9.5f, FontStyle.Regular, Palette.Muted);
            Controls.Add(contrastTitle);

            contrastValue = MakeLabel("100%", 18, 332, 130, 24, 12f, FontStyle.Bold, Palette.AccentCyan);
            contrastValue.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(contrastValue);

            contrastSlider = new Slider();
            contrastSlider.Minimum = Gamma.ContrastMin;
            contrastSlider.Maximum = Gamma.ContrastMax;
            contrastSlider.Location = new Point(18, 360);
            contrastSlider.Size = new Size(284, 30);
            contrastSlider.ValueChanged += OnContrastChanged;
            Controls.Add(contrastSlider);

            statusLabel = MakeLabel("", 18, 398, 284, 18, 8.75f, FontStyle.Regular, Palette.Muted);
            Controls.Add(statusLabel);

            var separator = new Panel();
            separator.BackColor = Palette.Line;
            separator.Location = new Point(18, 422);
            separator.Size = new Size(284, 1);
            Controls.Add(separator);

            Button reset = MakeButton("إعادة الضبط", 18, 436, 136, 38, 9.5f, FontStyle.Regular);
            reset.Click += delegate { ResetAll(); };
            Controls.Add(reset);

            Button exit = MakeButton("خروج", 166, 436, 136, 38, 9.5f, FontStyle.Regular);
            exit.Click += delegate { if (exitAction != null) exitAction(); };
            Controls.Add(exit);

            RefreshMonitors();
            SyncFromGamma();
            ResumeLayout(false);
        }

        private Label MakeLabel(string text, int x, int y, int w, int h, float size, FontStyle style, Color color)
        {
            var label = new Label();
            label.Text = text;
            label.AutoSize = false;
            label.Bounds = new Rectangle(x, y, w, h);
            label.Font = new Font("Segoe UI", size, style);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.TextAlign = ContentAlignment.MiddleRight;
            return label;
        }

        private Button MakeButton(string text, int x, int y, int w, int h, float size, FontStyle style)
        {
            var button = new Button();
            button.Text = text;
            button.Bounds = new Rectangle(x, y, w, h);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 78);
            button.FlatAppearance.MouseOverBackColor = Palette.CardHover;
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(62, 66, 78);
            button.BackColor = Palette.Card;
            button.ForeColor = Palette.Text;
            button.Font = new Font("Segoe UI", size, style);
            button.Cursor = Cursors.Hand;
            button.TabStop = false;
            button.RightToLeft = RightToLeft.Yes;
            return button;
        }

        public void RefreshMonitors()
        {
            string previous = Gamma.Target;

            monitors = Gamma.GetMonitorOptions();
            monitorIndex = 0;
            for (int i = 0; i < monitors.Count; i++)
                if (string.Equals(monitors[i].Device, previous, StringComparison.OrdinalIgnoreCase)) monitorIndex = i;

            Gamma.Target = monitors[monitorIndex].Device;
            monitorButton.Text = "الشاشة:  " + monitors[monitorIndex].Label;
        }

        private void OnMonitorClick(object sender, EventArgs e)
        {
            if (monitors == null || monitors.Count == 0) return;

            monitorIndex = (monitorIndex + 1) % monitors.Count;
            Gamma.Target = monitors[monitorIndex].Device;
            monitorButton.Text = "الشاشة:  " + monitors[monitorIndex].Label;
            Settings.Save();

            Gamma.ResetAll();
            ApplyCurrent();
        }

        public void SyncFromGamma()
        {
            updating = true;

            brightnessSlider.Value = Gamma.Brightness;
            contrastSlider.Value = Gamma.Contrast;

            updating = false;

            brightnessValue.Text = Gamma.Brightness + "%";
            contrastValue.Text = Gamma.Contrast + "%";

            RefreshMonitors();
            RefreshProfiles();
            UpdateStatus(true);
        }

        public void RefreshProfiles()
        {
            for (int i = 0; i < Profiles.Count; i++)
            {
                Profile profile = Profiles.All[i];
                string text = string.Format("{0}   ·   \u200E{1}%\u200E / \u200E{2}%\u200E",
                    profile.Name, profile.Brightness, profile.Contrast);
                profileButtons[i].Text = text;

                bool active = Profiles.Active == i;
                profileButtons[i].BackColor = active ? Palette.AccentMagenta : Palette.Card;
                profileButtons[i].ForeColor = active ? Color.FromArgb(32, 26, 12) : Palette.Text;
                profileButtons[i].FlatAppearance.BorderColor = active ? Palette.AccentMagenta : Color.FromArgb(62, 66, 78);
                profileButtons[i].FlatAppearance.MouseOverBackColor = active ? Palette.AccentMagenta : Palette.CardHover;
            }

            brightnessValue.Text = Gamma.Brightness + "%";
            contrastValue.Text = Gamma.Contrast + "%";
        }

        private void ApplyProfile(int index, bool showToast)
        {
            Profile profile = Profiles.All[index];

            Profiles.Active = index;
            Gamma.Brightness = profile.Brightness;
            Gamma.Contrast = profile.Contrast;

            updating = true;
            brightnessSlider.Value = profile.Brightness;
            contrastSlider.Value = profile.Contrast;
            updating = false;

            bool ok = Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();

            RefreshProfiles();
            UpdateStatus(ok);
        }

        private void ResetAll()
        {
            Profiles.Active = -1;
            Gamma.Brightness = Gamma.BrightnessDefault;
            Gamma.Contrast = Gamma.ContrastDefault;

            updating = true;
            brightnessSlider.Value = Gamma.Brightness;
            contrastSlider.Value = Gamma.Contrast;
            updating = false;

            bool ok = Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();

            RefreshProfiles();
            UpdateStatus(ok);
        }

        private void OpenEditor(int index)
        {
            suppressHide = true;
            try
            {
                using (var editor = new ProfileEditor(index, profilesChanged))
                    editor.ShowDialog(this);
            }
            finally
            {
                suppressHide = false;
            }

            RefreshProfiles();
            Activate();
            BringToFront();
        }

        private void OnBrightnessChanged(object sender, EventArgs e)
        {
            if (updating) return;

            Gamma.Brightness = brightnessSlider.Value;
            brightnessValue.Text = Gamma.Brightness + "%";

            int auto = Gamma.AutoContrast(Gamma.Brightness);
            Gamma.Contrast = auto;
            if (contrastSlider.Value != auto)
            {
                updating = true;
                contrastSlider.Value = auto;
                updating = false;
                contrastValue.Text = auto + "%";
            }

            Profiles.Active = -1;
            ApplyCurrent();
            RefreshProfiles();
        }

        private void OnContrastChanged(object sender, EventArgs e)
        {
            if (updating) return;

            Gamma.Contrast = contrastSlider.Value;
            contrastValue.Text = Gamma.Contrast + "%";

            Profiles.Active = -1;
            ApplyCurrent();
            RefreshProfiles();
        }

        private void ApplyCurrent()
        {
            bool ok = Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();
            UpdateStatus(ok);
        }

        private void UpdateStatus(bool ok)
        {
            if (!ok)
            {
                statusLabel.ForeColor = Palette.StatusError;
                statusLabel.Text = "تعذّر التطبيق — أوقف HDR أو تحقق من تعريف العرض";
                return;
            }

            statusLabel.ForeColor = Palette.Muted;

            string target = Gamma.GetTargetLabel();
            if (Profiles.Active >= 0)
                statusLabel.Text = "البروفايل: " + Profiles.All[Profiles.Active].Name + "  —  " + target;
            else
                statusLabel.Text = "مخصّص  —  " + target;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!AllowClose && !suppressHide) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && !AllowClose) Hide();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width, Height), 14f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(70, 74, 88), 1f))
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 14f))
                e.Graphics.DrawPath(pen, path);

            using (var bar = new SolidBrush(Palette.AccentMagenta))
                e.Graphics.FillRectangle(bar, 12, 0, Width - 24, 3);
        }

        private static GraphicsPath Rounded(Rectangle rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // ============================================================
    //  أيقونة الصينية + القائمة + إدارة اللوحة والاختصارات
    // ============================================================
    internal sealed class TrayContext : ApplicationContext
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly Icon trayIcon;
        private readonly ToolStripMenuItem screensMenu;
        private readonly ToolStripMenuItem[] profileMenuItems;
        private readonly HotkeyWindow hotkeyWindow;
        private readonly List<int> registeredHotkeys = new List<int>();

        private IntPtr iconHandle;
        private PopupForm popup;
        private ToolStripMenuItem resetHotkeyItem;
        private ToastForm toast;
        private bool exiting;

        public TrayContext()
            : this(false)
        {
        }

        public TrayContext(bool showPanel)
        {
            Settings.Load();
            Startup.RemoveLegacy();

            int iconSize = Math.Max(16, SystemInformation.SmallIconSize.Width);
            trayIcon = IconFactory.CreateNeon(iconSize, out iconHandle);

            hotkeyWindow = new HotkeyWindow();
            hotkeyWindow.Pressed += OnHotkeyPressed;

            menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.ShowImageMargin = false;

            screensMenu = new ToolStripMenuItem("الشاشة");
            profileMenuItems = new ToolStripMenuItem[Profiles.Count];

            BuildMenu();
            menu.Opening += delegate { RebuildScreensMenu(); UpdateMenuTexts(); };

            tray = new NotifyIcon();
            tray.Icon = trayIcon;
            tray.Text = "NEX brightness";
            tray.ContextMenuStrip = menu;
            tray.MouseClick += OnTrayClick;
            tray.Visible = true;

            Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            List<string> failedHotkeys = RegisterHotkeys();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            if (failedHotkeys.Count > 0)
            {
                tray.BalloonTipTitle = "NEX brightness";
                tray.BalloonTipText = "تعذّر تسجيل اختصار: " + string.Join("، ", failedHotkeys.ToArray()) +
                    " — قد يكون مستخدماً من برنامج آخر.";
                tray.ShowBalloonTip(5000);
            }
            else if (!Settings.Exists())
            {
                tray.BalloonTipTitle = "NEX brightness";
                tray.BalloonTipText = "اضغط على أيقونة Suns لاختيار بروفايل السطوع.";
                tray.ShowBalloonTip(4000);
            }

            if (showPanel)
            {
                var timer = new System.Windows.Forms.Timer();
                timer.Interval = 350;
                timer.Tick += delegate
                {
                    timer.Stop();
                    timer.Dispose();
                    ShowPopup();
                };
                timer.Start();
            }
        }

        private void BuildMenu()
        {
            menu.Items.Add(MakeItem("فتح لوحة التحكم", delegate { ShowPopup(); }));
            menu.Items.Add(new ToolStripSeparator());

            for (int i = 0; i < Profiles.Count; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem("");
                item.Click += delegate { ApplyProfile(index, false); };
                profileMenuItems[i] = item;
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(screensMenu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(MakeItem("إعادة الضبط   ·   \u200E100%\u200E", delegate { ResetAll(); }));
            resetHotkeyItem = MakeItem("", delegate { ChangeResetHotkey(); });
            menu.Items.Add(resetHotkeyItem);
            menu.Items.Add(MakeItem("عن التطبيق", delegate
            {
                using (var about = new AboutForm()) about.ShowDialog();
            }));
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(MakeItem("خروج", delegate { ExitApp(); }));

            UpdateMenuTexts();
        }

        private void UpdateMenuTexts()
        {
            for (int i = 0; i < Profiles.Count; i++)
            {
                Profile profile = Profiles.All[i];
                string text = string.Format("{0}   ·   \u200E{1}%\u200E / \u200E{2}%\u200E",
                    profile.Name, profile.Brightness, profile.Contrast);
                if (profile.HotkeyKey != 0)
                    text += "     (" + Hotkey.Text(profile.HotkeyMods, profile.HotkeyKey) + ")";

                profileMenuItems[i].Text = text;
                profileMenuItems[i].Checked = Profiles.Active == i;
            }

            if (resetHotkeyItem != null)
                resetHotkeyItem.Text = "اختصار إعادة الضبط: " + Hotkey.Text(Profiles.ResetMods, Profiles.ResetKey);
        }

        private void RebuildScreensMenu()
        {
            screensMenu.DropDownItems.Clear();

            foreach (MonitorOption option in Gamma.GetMonitorOptions())
            {
                string device = option.Device;
                var item = new ToolStripMenuItem(option.Label);
                item.Checked = string.Equals(device, Gamma.Target, StringComparison.OrdinalIgnoreCase);
                item.Click += delegate { SetTarget(device); };
                screensMenu.DropDownItems.Add(item);
            }
        }

        private static ToolStripMenuItem MakeItem(string text, EventHandler handler)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += handler;
            return item;
        }

        private List<string> RegisterHotkeys()
        {
            var failed = new List<string>();

            foreach (int id in registeredHotkeys)
            {
                try { UnregisterHotKey(hotkeyWindow.Handle, id); }
                catch { }
            }
            registeredHotkeys.Clear();

            for (int i = 0; i < Profiles.Count; i++)
            {
                Profile profile = Profiles.All[i];
                if (profile.HotkeyKey == 0) continue;

                int id = 1000 + i;
                uint mods = (uint)profile.HotkeyMods | (uint)Hotkey.ModNoRepeat;
                if (RegisterHotKey(hotkeyWindow.Handle, id, mods, (uint)profile.HotkeyKey))
                    registeredHotkeys.Add(id);
                else
                    failed.Add(profile.Name);
            }

            if (Profiles.ResetKey != 0)
            {
                uint rmods = (uint)Profiles.ResetMods | (uint)Hotkey.ModNoRepeat;
                if (RegisterHotKey(hotkeyWindow.Handle, Profiles.ResetId, rmods, (uint)Profiles.ResetKey))
                    registeredHotkeys.Add(Profiles.ResetId);
                else
                    failed.Add("إعادة الضبط");
            }

            return failed;
        }

        private void OnHotkeyPressed(int id)
        {
            if (id == Profiles.ResetId)
            {
                ResetAll();
                return;
            }

            int index = id - 1000;
            if (index < 0 || index >= Profiles.Count) return;
            ApplyProfile(index, true);
        }

        private void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) TogglePopup();
        }

        private void TogglePopup()
        {
            if (popup != null && popup.Visible)
            {
                popup.Hide();
                return;
            }
            ShowPopup();
        }

        private void ShowPopup()
        {
            if (popup == null || popup.IsDisposed)
                popup = new PopupForm(ExitApp, OnProfilesChanged);

            popup.SyncFromGamma();

            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            int x = work.Right - popup.Width - 12;
            int y = work.Bottom - popup.Height - 12;
            if (x < work.Left) x = work.Left;
            if (y < work.Top) y = work.Top;
            popup.Location = new Point(x, y);

            popup.Show();
            popup.Activate();
            popup.BringToFront();
        }

        private void ApplyProfile(int index, bool showToast)
        {
            Profile profile = Profiles.All[index];

            Profiles.Active = index;
            Gamma.Brightness = profile.Brightness;
            Gamma.Contrast = profile.Contrast;

            Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();

            if (popup != null && !popup.IsDisposed) popup.SyncFromGamma();
            if (showToast) ShowToast(profile);
        }

        private void ResetAll()
        {
            Profiles.Active = -1;
            Gamma.Brightness = Gamma.BrightnessDefault;
            Gamma.Contrast = Gamma.ContrastDefault;

            Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();

            if (popup != null && !popup.IsDisposed) popup.SyncFromGamma();
        }

        private void ChangeResetHotkey()
        {
            using (var dlg = new ResetHotkeyDialog(Profiles.ResetMods, Profiles.ResetKey))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                Profiles.ResetMods = dlg.Key == 0 ? 0 : dlg.Mods;
                Profiles.ResetKey = dlg.Key;
            }

            Settings.Save();
            RegisterHotkeys();
            UpdateMenuTexts();
        }

        private void SetTarget(string device)
        {
            Gamma.Target = device ?? "";
            Gamma.ResetAll();
            Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            Settings.Save();

            if (popup != null && !popup.IsDisposed) popup.SyncFromGamma();
        }

        private void OnProfilesChanged()
        {
            Settings.Save();
            RegisterHotkeys();

            if (Profiles.Active >= 0)
            {
                Profile profile = Profiles.All[Profiles.Active];
                Gamma.Brightness = profile.Brightness;
                Gamma.Contrast = profile.Contrast;
                Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
            }

            if (popup != null && !popup.IsDisposed) popup.SyncFromGamma();
            UpdateMenuTexts();
        }

        private void ShowToast(Profile profile)
        {
            if (toast != null)
            {
                try
                {
                    toast.Close();
                    toast.Dispose();
                }
                catch { }
                toast = null;
            }

            toast = new ToastForm(profile.Name,
                string.Format("السطوع \u200E{0}%\u200E   ·   التباين \u200E{1}%\u200E", profile.Brightness, profile.Contrast));
            toast.ShowToast();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                Gamma.Apply(Gamma.Target, Gamma.Brightness, Gamma.Contrast);
                if (popup != null && !popup.IsDisposed) popup.SyncFromGamma();
            }
            catch
            {
            }
        }

        private void ExitApp()
        {
            if (exiting) return;
            exiting = true;

            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; }
            catch { }

            foreach (int id in registeredHotkeys)
            {
                try { UnregisterHotKey(hotkeyWindow.Handle, id); }
                catch { }
            }
            registeredHotkeys.Clear();
            hotkeyWindow.Destroy();

            Gamma.ResetAll();

            if (toast != null)
            {
                try { toast.Close(); toast.Dispose(); }
                catch { }
                toast = null;
            }

            if (popup != null && !popup.IsDisposed)
            {
                popup.AllowClose = true;
                popup.Close();
                popup.Dispose();
                popup = null;
            }

            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }

        protected override void ExitThreadCore()
        {
            try
            {
                if (tray != null)
                {
                    tray.Visible = false;
                    tray.Dispose();
                }
            }
            catch { }

            if (menu != null) menu.Dispose();
            if (trayIcon != null) trayIcon.Dispose();
            IconFactory.Destroy(iconHandle);

            base.ExitThreadCore();
        }
    }
}