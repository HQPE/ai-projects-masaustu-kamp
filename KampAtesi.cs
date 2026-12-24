using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace KampAtesiApp
{
    // ================================================================ Windows API
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref PT size, IntPtr src, ref PT srcPos, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        public static string ClassOf(IntPtr h) { StringBuilder sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
    }

    // ================================================================ ayarlar (anahtar=değer)
    static class Cfg
    {
        static readonly Dictionary<string, string> d = new Dictionary<string, string>(); static string path;
        public static void Open(string dir)
        {
            Directory.CreateDirectory(dir); path = Path.Combine(dir, "ayarlar.txt");
            try { if (File.Exists(path)) foreach (string l in File.ReadAllLines(path)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } }
            catch (Exception ex) { Shell.Log("Ayar okunamadı: " + ex.Message); }
        }
        public static string Str(string k, string def) { string v; return d.TryGetValue(k, out v) ? v : def; }
        public static int Int(string k, int def) { int n; return int.TryParse(Str(k, ""), out n) ? n : def; }
        public static bool On(string k, bool def) { return Int(k, def ? 1 : 0) == 1; }
        public static void Set(string k, object v)
        {
            d[k] = v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture); if (path == null) return;
            try { List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in d) l.Add(p.Key + "=" + p.Value); File.WriteAllLines(path, l.ToArray()); }
            catch (Exception ex) { Shell.Log("Ayar yazılamadı: " + ex.Message); }
        }
    }

    // ================================================================ piksel tuval
    class Canvas
    {
        public readonly int W, H; public readonly int[] Buf;   // ARGB, düz alfa
        public Canvas(int w, int h) { W = w; H = h; Buf = new int[w * h]; }
        public void Clear() { Array.Clear(Buf, 0, Buf.Length); }
        // Aynı noktaya hep aynı sayıyı verir; dokular her karede yer değiştirmesin.
        public static double Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535.0; } }
        public static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
        public static int Mix(int a, int b, double f)
        {
            f = Clamp(f); int r = (int)(((a >> 16) & 255) * (1 - f) + ((b >> 16) & 255) * f), g = (int)(((a >> 8) & 255) * (1 - f) + ((b >> 8) & 255) * f), bl = (int)((a & 255) * (1 - f) + (b & 255) * f);
            return r << 16 | g << 8 | bl;
        }
        public void Px(int x, int y, int rgb, double a = 1)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return; a = Math.Min(1, a);
            int i = y * W + x; double ba = ((Buf[i] >> 24) & 255) / 255.0, oa = a + ba * (1 - a);
            Buf[i] = (int)Math.Round(oa * 255) << 24 | Mix(Buf[i] & 0xffffff, rgb, a / oa);
        }
        public void Box(int x, int y, int w, int h, int rgb, double a = 1) { for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) Px(xx, yy, rgb, a); }
        public void Disc(double cx, double cy, double r, int rgb, double a = 1) { for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++) for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Px(x, y, rgb, a); }

        static readonly string[] Dig = { "####.##.##.####", ".#.##..#..#.###", "###..#####..###", "###..####..####", "#.##.####..#..#", "####..###..####", "####..####.####", "###..#..#..#..#", "####.#####.####", "####.####..####" };
        // 3x5 rakamlar ve iki nokta; yazının genişliğini döndürür
        public int Num(string s, int x, int y, int rgb)
        {
            int cx = x;
            foreach (char c in s)
            {
                if (c == ':') { Px(cx, y + 1, rgb); Px(cx, y + 3, rgb); cx += 2; continue; }
                if (c >= '0' && c <= '9') for (int i = 0; i < 15; i++) if (Dig[c - '0'][i] == '#') Px(cx + i % 3, y + i / 3, rgb);
                cx += 4;
            }
            return cx - x - 1;
        }

        // Harfler Windows yazı tipinden 1 bit olarak alınır; böylece Türkçe ve diğer diller de piksel piksel yazılır.
        static readonly Dictionary<string, bool[,]> texts = new Dictionary<string, bool[,]>();
        public static bool[,] Glyphs(string s, int px, bool bold)
        {
            string key = px + (bold ? "b" : "n") + s; bool[,] m; if (texts.TryGetValue(key, out m)) return m; if (texts.Count > 60) texts.Clear();
            using (Font f = new Font("Tahoma", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel)) using (Bitmap one = new Bitmap(1, 1)) using (Graphics g1 = Graphics.FromImage(one))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap; g1.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                int w = Math.Max(1, Math.Min(1200, (int)Math.Ceiling(g1.MeasureString(s, f, 4000, sf).Width) + 1)), h = px + 4;
                using (Bitmap b = new Bitmap(w, h)) using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Black); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit; g.DrawString(s, f, Brushes.White, 0, 0, sf);
                    m = new bool[w, h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) m[x, y] = b.GetPixel(x, y).R > 127;
                }
            }
            texts[key] = m; return m;
        }
        public void Text(bool[,] m, int x, int y, int rgb, int x0, int x1) { for (int yy = 0; yy < m.GetLength(1); yy++) for (int xx = 0; xx < m.GetLength(0); xx++) if (m[xx, yy] && x + xx >= x0 && x + xx <= x1) Px(x + xx, y + yy, rgb); }

        int[] line;
        public void Blit(Bitmap b, int s)
        {
            int bw = W * s; if (line == null || line.Length != bw) line = new int[bw];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int c = Buf[y * W + x], a = (c >> 24) & 255, p = a << 24 | ((c >> 16) & 255) * a / 255 << 16 | ((c >> 8) & 255) * a / 255 << 8 | (c & 255) * a / 255;
                    for (int k = 0; k < s; k++) line[x * s + k] = p;
                }
                for (int k = 0; k < s; k++) Marshal.Copy(line, 0, new IntPtr(d.Scan0.ToInt64() + (long)(y * s + k) * d.Stride), bw);
            }
            b.UnlockBits(d);
        }
        public Bitmap ToBitmap(int s) { Bitmap b = new Bitmap(W * s, H * s, PixelFormat.Format32bppPArgb); Blit(b, s); return b; }
    }

    // ================================================================ Loki: gri British Shorthair
    static class Loki
    {
        const int Line = 0x3b414d;
        static readonly string[] Sit = { "..g.......g..", "..gg.....gg..", "..ggggggggg..", ".ggggggggggg.", ".gaagggggaag.", ".gakggnggkag.", "..gggwwwggg..", "...ggggggg...", "..gdgggggdg..", ".ggdglllgdgg.", ".ggdglllgdgg.", ".gggdgggdggg.", ".ggwwdgdwwgg." };
        static readonly string[] Curl = { ".g..g............", ".gggggggggggg....", "ggggggggggggggg..", "gkkgkkgggggggggg.", "gggnggggddgggggg.", ".ggggggdggggggddd", "..wwwddddddddddd." };
        static int Col(char c) { return c == 'g' ? 0x8b93a1 : c == 'd' ? 0x737b89 : c == 'l' ? 0xa3abb8 : c == 'w' ? 0xc6ccd6 : c == 'a' ? 0xe8a33c : c == 'n' ? 0xd98a94 : 0x23262e; }
        static void Sprite(Canvas c, string[] art, int x, int y)
        {
            for (int j = 0; j < art.Length; j++) for (int i = 0; i < art[j].Length; i++) if (art[j][i] != '.') { c.Px(x + i - 1, y + j, Line); c.Px(x + i + 1, y + j, Line); c.Px(x + i, y + j - 1, Line); }
            for (int j = 0; j < art.Length; j++) for (int i = 0; i < art[j].Length; i++) if (art[j][i] != '.') c.Px(x + i, y + j, Col(art[j][i]));
        }
        // floor: bastığı yerin y değeri. closed: gözler kapalı
        public static void Awake(Canvas c, int x, int floor, double t, bool closed)
        {
            int y = floor - Sit.Length; double sw = Math.Sin(t * 1.3) * 2.2;
            for (int i = 0; i < 9; i++) { int tx = x + 12 + (int)Math.Round(i * 0.7), ty = floor - 1 - (int)Math.Round(i > 3 ? (i - 3) * (0.8 + sw * 0.15) : 0); c.Px(tx, ty, 0x7e8694); c.Px(tx, ty - 1, i > 6 ? 0x737b89 : 0x8b93a1); c.Px(tx, ty - 2, Line, 0.6); }
            Sprite(c, Sit, x, y);
            if (closed || t % 5.3 < 0.16) for (int i = 0; i < 2; i++) { c.Px(x + 2 + i, y + 4, 0x8b93a1); c.Px(x + 9 + i, y + 4, 0x8b93a1); c.Px(x + 2 + i, y + 5, 0x454b57); c.Px(x + 9 + i, y + 5, 0x454b57); }
        }
        public static void Asleep(Canvas c, int x, int floor, double t)
        {
            Sprite(c, Curl, x, floor - Curl.Length);
            for (int i = 0; i < 2; i++) { double q = (t * 0.35 + i * 0.5) % 1; int zx = x + 1 - (int)(q * 3), zy = floor - 10 - (int)(q * 9); for (int k = 0; k < 4; k++) { c.Px(zx + k, zy, 0xffffff, 1 - q); c.Px(zx + k, zy + 3, 0xffffff, 1 - q); } c.Px(zx + 2, zy + 1, 0xffffff, 1 - q); c.Px(zx + 1, zy + 2, 0xffffff, 1 - q); }
        }
        public static void Hearts(Canvas c, int x, int top, double h)
        {
            string[] art = { "h.h", "hhh", ".h." };
            for (int i = 0; i < 3; i++) { double q = h - i * 0.35; if (q < 0 || q > 1.8) continue; int hx = x + i * 4 + (int)(Math.Sin(q * 4 + i) * 1.5), hy = top - (int)(q * 7); for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) if (art[j][k] == 'h') c.Px(hx + k, hy + j, 0xe05a72, 1 - q / 2); }
        }
    }

    // ================================================================ pencere
    abstract class LayerForm : Form
    {
        protected readonly Canvas C; protected double Clock; Bitmap bmp; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); readonly Stopwatch sw = Stopwatch.StartNew(); readonly int interval;
        double last, check; bool hidden, game, errored, down, moved; Point downAt, formAt;
        protected abstract void Draw(double dt);              // tuvale çizer
        protected abstract void Tap(int x, int y);            // tuval pikselinde tıklama
        protected virtual void Always(double dt) { }          // gizliyken de çalışır
        protected virtual bool Wanted { get { return true; } }
        protected abstract Point Home(Rectangle wa);          // ilk konum
        protected virtual bool Snap { get { return false; } } // görev çubuğuna yapış

        protected LayerForm(Canvas c, string title, int ms)
        {
            C = c; interval = ms; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = Cfg.On("ustte", true); Text = title; Cursor = Cursors.Hand; Rebuild();
            timer.Interval = ms; timer.Tick += delegate { Frame(); }; timer.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | (Cfg.On("tiklama_gecsin", false) ? 0x20 : 0); return cp; } }
        public void ApplyThrough() { int ex = Native.GetWindowLong(Handle, -20); Native.SetWindowLong(Handle, -20, Cfg.On("tiklama_gecsin", false) ? ex | 0x20 : ex & ~0x20); }
        int Zoom { get { return Math.Max(2, Math.Min(5, Cfg.Int("boyut", 3))); } }
        public void Rebuild() { if (bmp != null) bmp.Dispose(); bmp = new Bitmap(C.W * Zoom, C.H * Zoom, PixelFormat.Format32bppPArgb); Size = bmp.Size; Place(); }
        public void Place()
        {
            int sx = Cfg.Int("x", int.MinValue), sy = Cfg.Int("y", int.MinValue); bool none = sx == int.MinValue || sy == int.MinValue;
            Rectangle wa = (none ? Screen.PrimaryScreen : Screen.FromPoint(new Point(sx + 40, sy + 40))).WorkingArea; Point p = none ? Home(wa) : new Point(sx, sy);
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, p.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, p.Y)));
        }
        bool GameOnTop()
        {
            IntPtr h = Native.GetForegroundWindow(); if (h == IntPtr.Zero || h == Handle) return false; string c = Native.ClassOf(h);
            if (c == "Progman" || c == "WorkerW" || c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame") return false;
            Native.RECT r; if (!Native.GetWindowRect(h, out r)) return false; Rectangle b = Screen.FromControl(this).Bounds; return r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
        }
        void Frame()
        {
            try
            {
                double now = sw.Elapsed.TotalSeconds, dt = Math.Min(0.25, now - last); last = now; Clock += dt;
                if (now > check) { check = now + 1; game = GameOnTop(); }
                Always(dt); bool hide = game || !Wanted;
                if (hide != hidden) { hidden = hide; Visible = !hide; timer.Interval = hide ? 500 : interval; }
                if (hidden) return;
                C.Clear(); Draw(dt); C.Blit(bmp, Zoom); Push();
            }
            catch (Exception ex) { if (!errored) { errored = true; Shell.Log(ex.ToString()); } }
        }
        void Push()
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0)); old = Native.SelectObject(mem, hb);
                Native.PT pos = new Native.PT(Left, Top), size = new Native.PT(bmp.Width, bmp.Height), src = new Native.PT(0, 0); Native.BLEND b = new Native.BLEND(); b.Alpha = 255; b.Format = 1;
                if (!Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref b, 2) && !errored) { errored = true; Shell.Log("Pencere çizilemedi: " + Marshal.GetLastWin32Error()); }
            }
            finally { if (hb != IntPtr.Zero) { Native.SelectObject(mem, old); Native.DeleteObject(hb); } Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; moved = false; downAt = Cursor.Position; formAt = Location; } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!down) return; Point c = Cursor.Position; int dx = c.X - downAt.X, dy = c.Y - downAt.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 6) return;
            moved = true; Location = new Point(formAt.X + dx, formAt.Y + dy);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Shell.ShowMenu(); return; }
            if (!down) return; down = false; if (!moved) { Tap(e.X / Zoom, e.Y / Zoom); return; }
            Rectangle wa = Screen.FromControl(this).WorkingArea; int y = Snap && Math.Abs(Bottom - wa.Bottom) < 40 ? wa.Bottom - Height : Top;
            Cfg.Set("x", Left); Cfg.Set("y", y); Place(); Cfg.Set("x", Left); Cfg.Set("y", Top);
        }
    }

    // ================================================================ simge, menü, tek kopya
    static class Shell
    {
        public static NotifyIcon Tray; public static LayerForm Form; static string log, script, vbs;
        public static void Log(string s) { if (log == null) return; try { File.AppendAllText(log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine); } catch { } }
        // name: dosya adı (Kaset), title: görünen ad
        public static void Run(string scriptPath, string name, string title, Func<LayerForm> make, Func<Icon> icon, Action<ContextMenuStrip> fill, Func<string> status, string welcome)
        {
            script = scriptPath; vbs = name + ".vbs"; log = Path.Combine(Path.GetDirectoryName(script), name.ToLowerInvariant() + "-hata.log");
            EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, name + "MasaustuKapat");   // yeniden açılırsa eskisi kapanır
            bool mine; Mutex mx = new Mutex(true, name + "Masaustu", out mine);
            if (!mine) { quit.Set(); try { mine = mx.WaitOne(4000); } catch (AbandonedMutexException) { mine = true; } if (!mine) return; }
            try
            {
                Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.ThreadException += delegate (object s, ThreadExceptionEventArgs e) { Log(e.Exception.ToString()); };
                // MASAUSTU_VERI yalnızca denemeler için: ayarları başka klasörde tutar.
                Cfg.Open(Environment.GetEnvironmentVariable("MASAUSTU_VERI") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name + "Masaustu"));
                Form = make(); BuildTray(title, icon(), fill, status); Form.Show();
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { try { Form.BeginInvoke((MethodInvoker)delegate { Form.Place(); }); } catch { } };
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 500; int n = 0;
                t.Tick += delegate { if (quit.WaitOne(0)) { Application.Exit(); return; } if (n++ % 4 == 0) { string s = status(); Tray.Text = s.Length > 63 ? s.Substring(0, 63) : s; } }; t.Start();
                if (!Cfg.On("karsilandi", false)) { Cfg.Set("karsilandi", true); Tray.ShowBalloonTip(8000, title, welcome, ToolTipIcon.None); }
                Application.Run();
            }
            catch (Exception ex) { Log(ex.ToString()); }
            finally { if (Tray != null) Tray.Visible = false; try { mx.ReleaseMutex(); } catch { } GC.KeepAlive(mx); }
        }
        public static ToolStripMenuItem Item(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); if (a != null) i.Click += delegate { a(); }; return i; }
        public static ToolStripMenuItem Toggle(string text, string key, bool def, Action after) { ToolStripMenuItem i = null; i = Item(text, delegate { Cfg.Set(key, !Cfg.On(key, def)); i.Checked = Cfg.On(key, def); if (after != null) after(); }); i.Checked = Cfg.On(key, def); return i; }
        public static ToolStripMenuItem Choice(string title, string key, int def, string[] names, int[] vals, Action after)
        {
            ToolStripMenuItem p = new ToolStripMenuItem(title); for (int i = 0; i < names.Length; i++) { int v = vals[i]; ToolStripMenuItem it = Item(names[i], delegate { Cfg.Set(key, v); if (after != null) after(); }); it.Tag = v; p.DropDownItems.Add(it); }
            p.DropDownOpening += delegate { foreach (ToolStripMenuItem it in p.DropDownItems) it.Checked = (int)it.Tag == Cfg.Int(key, def); }; return p;
        }
        public static void ShowMenu() { typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Tray, null); }
        static void BuildTray(string title, Icon icon, Action<ContextMenuStrip> fill, Func<string> status)
        {
            ContextMenuStrip m = new ContextMenuStrip(); ToolStripMenuItem top = Item("", null); top.Enabled = false; m.Items.Add(top); m.Opening += delegate { top.Text = status().Replace("&", "&&"); }; fill(m);
            m.Items.Add(new ToolStripSeparator()); m.Items.Add(Choice("Boyut", "boyut", 3, new[] { "Küçük", "Orta", "Büyük" }, new[] { 2, 3, 4 }, delegate { Form.Rebuild(); }));
            m.Items.Add(Toggle("Her zaman üstte", "ustte", true, delegate { Form.TopMost = Cfg.On("ustte", true); })); m.Items.Add(Toggle("Tıklamalar içinden geçsin", "tiklama_gecsin", false, delegate { Form.ApplyThrough(); }));
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Path.ChangeExtension(vbs, ".lnk")); ToolStripMenuItem st = null;
            st = Item("Windows açılınca başlat", delegate { try { if (File.Exists(lnk)) File.Delete(lnk); else MakeLink(lnk); } catch (Exception ex) { Log("Başlangıç: " + ex.Message); } st.Checked = File.Exists(lnk); }); st.Checked = File.Exists(lnk); m.Items.Add(st);
            m.Items.Add(Item("Konumu sıfırla", delegate { Cfg.Set("x", ""); Cfg.Set("y", ""); Form.Place(); })); m.Items.Add(new ToolStripSeparator()); m.Items.Add(Item("Çıkış", delegate { Application.Exit(); }));
            Tray = new NotifyIcon(); Tray.Icon = icon; Tray.Text = title; Tray.ContextMenuStrip = m; Tray.Visible = true;
        }
        static void MakeLink(string lnk)
        {
            object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string d = Path.GetDirectoryName(script);
            object s = sh.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk }); Type t = s.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { Path.Combine(Environment.SystemDirectory, "wscript.exe") });
            t.InvokeMember("Arguments", BindingFlags.SetProperty, null, s, new object[] { "\"" + Path.Combine(d, vbs) + "\"" });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { d }); t.InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        }
        // 16x16 simge: her harf bir renk
        public static Icon Pixels(string[] art, Dictionary<char, int> pal)
        {
            using (Bitmap b = new Bitmap(16, 16))
            {
                for (int y = 0; y < art.Length; y++) for (int x = 0; x < art[y].Length; x++) if (pal.ContainsKey(art[y][x])) b.SetPixel(x, y + (16 - art.Length) / 2, Color.FromArgb(255, Color.FromArgb(pal[art[y][x]])));
                IntPtr h = b.GetHicon(); try { return (Icon)Icon.FromHandle(h).Clone(); } finally { Native.DestroyIcon(h); }
            }
        }
    }

    // ================================================================ odak sayacı (saatten bağımsız, denenebilir)
    public enum Mode { Idle, Focus, Paused, Break }
    public class Focus
    {
        public Mode Mode = Mode.Idle; public double Left, Total = 1, LastMinutes;   // Left, Total: saniye
        public event Action FocusDone, BreakDone;
        public double Progress { get { return Mode == Mode.Focus || Mode == Mode.Paused ? 1 - Left / Total : 0; } }
        public void Start(double minutes) { Mode = Mode.Focus; Total = Left = minutes * 60; }
        public void Toggle() { if (Mode == Mode.Focus) Mode = Mode.Paused; else if (Mode == Mode.Paused) Mode = Mode.Focus; }
        public void Stop() { Mode = Mode.Idle; Left = 0; }
        // Uyku ya da kapak kapanması gibi uzun boşluklar odak sayılmaz: sayaç duraklar.
        public void Tick(double dt, double breakMinutes)
        {
            if (Mode != Mode.Focus && Mode != Mode.Break) return;
            if (dt > 90 && Mode == Mode.Focus) { Mode = Mode.Paused; return; }
            Left -= dt; if (Left > 0) return;
            if (Mode == Mode.Focus) { LastMinutes = Total / 60; Mode = Mode.Break; Total = Left = breakMinutes * 60; if (FocusDone != null) FocusDone(); }
            else { Stop(); if (BreakDone != null) BreakDone(); }
        }
        public string Clock { get { int s = (int)Math.Ceiling(Math.Max(0, Left)); return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); } }
    }

    // Biten odakların defteri: gün başına adet ve dakika
    static class Diary
    {
        static string Key(DateTime d) { return "gun_" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static void Read(DateTime d, out int n, out int min) { string[] p = Cfg.Str(Key(d), "0;0").Split(';'); n = min = 0; if (p.Length == 2) { int.TryParse(p[0], out n); int.TryParse(p[1], out min); } }
        public static void Add(int minutes) { int n, m; Read(DateTime.Today, out n, out m); Cfg.Set(Key(DateTime.Today), (n + 1) + ";" + (m + minutes)); }
        public static int Today { get { int n, m; Read(DateTime.Today, out n, out m); return n; } }
        public static string Text()
        {
            int n, m, wn = 0, wm = 0; for (int i = 0; i < 7; i++) { Read(DateTime.Today.AddDays(-i), out n, out m); wn += n; wm += m; } Read(DateTime.Today, out n, out m);
            return "Bugün " + n + " odak, " + m + " dk  •  son 7 gün " + wn + " odak, " + (wm >= 60 ? wm / 60 + " sa " : "") + wm % 60 + " dk";
        }
    }

    // ================================================================ kamp yeri
    class Camp
    {
        public const int W = 126, H = 84, G = 72, FX = 66;     // G: zemin, FX: ateşin ortası
        public readonly Canvas C = new Canvas(W, H); public Mode Mode; public double Progress; public string Sign = "25:00"; public int Flies; public bool Cat = true;
        const int FW = 25, FH = 36; readonly double[] heat = new double[FW * FH]; readonly Random rnd; double time, power = 0.12, step, burst = -9, pet = -9; readonly List<double[]> sparks = new List<double[]>();   // x, y, vx, vy, ömür
        public Camp(int seed) { rnd = new Random(seed); }
        public void Burst() { burst = time; for (int i = 0; i < 40; i++) Spark(18); }
        public void Pet() { pet = time; }
        public bool OnCat(int x, int y) { return Cat && x >= 80 && x <= 100 && y > G - 17; }
        void Spark(double v) { sparks.Add(new[] { FX + rnd.NextDouble() * 8 - 4, G - 8, (rnd.NextDouble() - 0.5) * v, -10 - rnd.NextDouble() * v * 1.4, 0.8 + rnd.NextDouble() * 1.4 }); }

        public void Step(double dt)
        {
            time += dt; double goal = Mode == Mode.Focus ? 0.38 + 0.62 * Progress : Mode == Mode.Break ? 0.6 : 0.13; if (time - burst < 2) goal = 1.15; power += (goal - power) * Math.Min(1, dt * 0.8);
            step += dt; while (step > 0.055) { step -= 0.055; Burn(); }
            if (rnd.NextDouble() < dt * power * 5) Spark(5);
            for (int i = sparks.Count - 1; i >= 0; i--) { double[] s = sparks[i]; s[0] += s[2] * dt + Math.Sin(time * 5 + i) * 0.1; s[1] += s[3] * dt; s[3] *= 1 - dt * 0.7; s[4] -= dt; if (s[4] <= 0) sparks.RemoveAt(i); }
        }
        double At(int x, int y) { return x < 0 || x >= FW ? 0 : heat[y * FW + x]; }
        // Alttan ısınan küçük bir ızgara; ısı yukarı çıkarken yana kayar ve söner.
        void Burn()
        {
            for (int x = 0; x < FW; x++) { double d = Math.Abs(x - FW / 2) / (2.5 + power * 7); heat[(FH - 1) * FW + x] = d < 1 ? (1 - d * d * 0.55) * (0.86 + 0.2 * Math.Sin(x * 1.15 + time * 6.3) + 0.16 * Math.Sin(x * 2.1 - time * 9.1) + rnd.NextDouble() * 0.12) : 0; }
            double cool = 0.021 + 0.075 * (1 - Math.Min(1, power)), wind = Math.Sin(time * 1.7) + Math.Sin(time * 3.1) * 0.6;
            for (int y = 0; y < FH - 1; y++) for (int x = 0; x < FW; x++)
                {
                    int sx = x + (rnd.NextDouble() < Math.Abs(wind) * 0.12 ? -Math.Sign(wind) : 0); double a = At(sx, y + 1), side = (At(sx - 1, y + 1) + At(sx + 1, y + 1)) / 2;
                    heat[y * FW + x] = Math.Max(0, a * 0.72 + side * 0.28 - cool * (0.7 + rnd.NextDouble() * 0.6) - Math.Abs(x - FW / 2) * 0.0016);
                }
        }

        public void Render()
        {
            C.Clear(); Pine(27, 41, 2); Pine(12, 52, 0); Pine(108, 44, 1); Ground(); Tent(); Board(); Logs();
            if (Cat) { if (Mode == Mode.Focus || Mode == Mode.Paused) { if (time - pet < 2.5) Loki.Awake(C, 83, G + 2, time, true); else Loki.Asleep(C, 82, G + 2, time); } else { Loki.Awake(C, 83, G + 2, time, time - pet < 2.5); if (Mode == Mode.Break) Marshmallow(); } }
            Light(); DrawFire(); Flying(); if (Cat && time - pet < 2.5) Loki.Hearts(C, 84, G - 14, time - pet);
        }
        void Pine(int cx, int h, int seed)
        {
            C.Box(cx - 1, G - 6, 3, 8, 0x5f3b25); int top = G - h; double sway = Math.Sin(time * 0.7 + seed) * 0.8;
            for (int y = top; y < G - 4; y++)
            {
                double t = (y - top) / (double)(h - 4); int tier = (int)(t * 4); double local = t * 4 - tier; int half = (int)((2 + tier * 1.9) * (0.35 + local * 0.75) * h / 42.0 + 0.6), off = (int)Math.Round(sway * (1 - t));
                for (int x = -half; x <= half; x++) { double n = Canvas.Hash(cx + x, y); C.Px(cx + x + off, y, x == -half || x == half ? 0x1d4634 : n > 0.8 ? 0x4a9a68 : x < 0 ? 0x3a8257 : 0x2f6b48); }
            }
        }
        static int GroundTop(int x) { return G + (int)Math.Round(Math.Sin(x * 0.11) * 0.7) + (int)(Math.Pow(Math.Abs(x - W / 2) / (W / 2.0), 6) * 7); }
        void Ground()
        {
            for (int x = 1; x < W - 1; x++)
            {
                int top = GroundTop(x), bot = G + 10 - (int)(Math.Pow(Math.Abs(x - W / 2) / (W / 2.0), 4) * 6);
                for (int y = top; y <= bot; y++) { double n = Canvas.Hash(x, y); int c = y < top + 2 ? (n > 0.6 ? 0x6fae5c : 0x568f4b) : n > 0.88 ? 0x9a7a5a : n < 0.12 ? 0x5d4433 : 0x755641; double pit = Math.Abs(x - FX) / 15.0; if (pit < 1 && y < top + 3) c = Canvas.Mix(0x5a4a42, c, pit * pit); C.Px(x, y, y == bot ? 0x473226 : c); }
                if (Canvas.Hash(x, 3) > 0.72 && Math.Abs(x - FX) > 14) { C.Px(x, top - 1, 0x6fae5c); if (Canvas.Hash(x, 4) > 0.6) C.Px(x, top - 2, 0x86c56e); }
            }
        }
        void Tent()
        {
            int cx = 34, h = 25;
            for (int y = 0; y < h; y++) { int half = 1 + y * 15 / h, yy = G - h + 1 + y; for (int x = -half; x <= half; x++) { bool door = y > 7 && Math.Abs(x) < (y - 7) * 5 / (h - 7) + 0.5; int c = door ? (Math.Abs(x) < 1 && Mode == Mode.Focus ? 0x2a1c22 : 0x33222a) : x == -half || x == half ? 0x8d3f2a : x < 0 ? 0xe2894e : 0xc96a3a; if (!door && (x + 60) % 7 == 0) c = Canvas.Mix(c, 0xf6e3b8, 0.5); C.Px(cx + x, yy, c); } }
            C.Px(cx, G - h, 0x5f3b25); C.Px(cx, G - h - 1, 0x5f3b25); C.Box(cx + 1, G - h - 3, 4, 2, 0xf0c75e); C.Px(cx, G - h - 2, 0x5f3b25); C.Px(cx, G - h - 3, 0x5f3b25);
            C.Px(cx - 18, G + 1, 0xb9bdc6); C.Px(cx - 17, G, 0xb9bdc6); C.Px(cx + 18, G + 1, 0xb9bdc6); C.Px(cx + 17, G, 0xb9bdc6);
        }
        void Board()
        {
            int x = 99, y = G - 25; C.Box(x + 11, y + 10, 2, 17, 0x6b4630); C.Box(x, y, 25, 12, 0x4a2f20); C.Box(x + 1, y + 1, 23, 10, 0xb07a4c); C.Box(x + 1, y + 1, 23, 1, 0xc9925f); for (int i = 0; i < 23; i++) if (Canvas.Hash(i, 55) > 0.7) C.Px(x + 1 + i, y + 9, 0x9a683f);
            int w = Sign.Length * 4 - 3, c = Mode == Mode.Break ? 0x1f5a3a : Mode == Mode.Paused && time % 1.4 > 0.8 ? 0x9a683f : 0x33201a; C.Num(Sign, x + 13 - w / 2, y + 4, c);
        }
        void Logs()
        {
            for (int i = 0; i < 17; i++) { int y = G + 1 - i / 6; C.Box(FX - 8 + i, y - 2, 1, 3, i < 2 ? 0xd9b07c : 0x7a4d33); C.Px(FX - 8 + i, y - 2, 0x94623f); int y2 = G - 2 + i / 6; C.Box(FX - 8 + i, y2 - 2, 1, 3, i > 14 ? 0xd9b07c : 0x6b4229); C.Px(FX - 8 + i, y2 - 2, 0x8a5838); }
            for (int i = 0; i < 7; i++) { int x = FX - 13 + i * 4, big = i % 2; C.Box(x, G + 1 - big + (i > 0 && i < 6 ? 1 : 0), 3 + (i < 6 ? 0 : -1), 3, 0x7d828c); C.Px(x, G + 1 - big + (i > 0 && i < 6 ? 1 : 0), 0xa9aeb8); C.Px(x + 2, G + 3 - big + (i > 0 && i < 6 ? 1 : 0), 0x595e68); }
        }
        void Marshmallow() { for (int i = 0; i < 11; i++) C.Px(83 - i, G - 5 - i / 3, 0x8a5838); double q = Mode == Mode.Break ? (time % 20) / 20 : 0; C.Box(71, G - 10, 3, 3, Canvas.Mix(0xfaf3e6, 0xc98a4c, q)); }

        // Gece ışığı: uzaktaki her şey mavi ve loş, ateşe yaklaştıkça sıcak ve parlak
        void Light()
        {
            double fl = power * (0.9 + 0.07 * Math.Sin(time * 9) + 0.05 * Math.Sin(time * 23));
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, c = Buf(i); if (c == 0) continue; double dx = x - FX, dy = (y - (G - 6)) * 1.15, lit = Canvas.Clamp(fl * 1.5 / (1 + (dx * dx + dy * dy) / (260 + 900 * fl)));
                    int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255; double kr = 0.50 + 0.68 * lit, kg = 0.56 + 0.46 * lit, kb = 0.74 + 0.10 * lit;
                    C.Buf[i] = c & unchecked((int)0xff000000) | Math.Min(255, (int)(r * kr)) << 16 | Math.Min(255, (int)(g * kg)) << 8 | Math.Min(255, (int)(b * kb));
                }
        }
        int Buf(int i) { return C.Buf[i]; }
        static int Flame(double h) { return h > 0.86 ? 0xfff6cf : h > 0.70 ? 0xffe07a : h > 0.52 ? 0xffb63e : h > 0.35 ? 0xf5822e : h > 0.2 ? 0xd9482b : 0x9a2f2a; }
        void DrawFire()
        {
            double p = Math.Min(1, power); for (int r = 16; r > 2; r -= 3) C.Disc(FX, G - 7 - p * 6, r * (0.45 + p * 0.65), 0xff9a3c, 0.028 + 0.02 * p);
            for (int y = 0; y < FH; y++) for (int x = 0; x < FW; x++) { double h = heat[y * FW + x]; if (h > 0.1) C.Px(FX - FW / 2 + x, G - FH + 1 + y, Flame(h), h > 0.2 ? 0.96 : 0.55); }
            for (int i = 0; i < 9; i++) if (Math.Sin(time * 2 + i * 1.7) > -0.3) C.Px(FX - 6 + (int)(Canvas.Hash(i, 8) * 13), G + (int)(Canvas.Hash(i, 9) * 2), i % 3 == 0 ? 0xffd27a : 0xff7a35);     // korlar
        }
        void Flying()
        {
            foreach (double[] s in sparks) C.Px((int)s[0], (int)s[1], s[4] > 0.9 ? 0xffe9a0 : 0xff9a45, Math.Min(1, s[4]));
            // biten her odak için bir ateş böceği
            for (int i = 0; i < Math.Min(12, Flies); i++)
            {
                double a = time * (0.16 + Canvas.Hash(i, 61) * 0.14) + i * 2.1; int x = (int)(W / 2 + Math.Sin(a) * (22 + Canvas.Hash(i, 62) * 34) + Math.Sin(a * 2.7) * 6), y = (int)(27 + Canvas.Hash(i, 63) * 18 + Math.Sin(a * 1.9 + i) * 9); double g = 0.5 + 0.5 * Math.Sin(time * 2.2 + i * 1.9);
                for (int yy = -2; yy <= 2; yy++) for (int xx = -2; xx <= 2; xx++) if (xx * xx + yy * yy <= 5) C.Px(x + xx, y + yy, 0xd8f06a, 0.20 * g); C.Px(x, y, 0xf4ffb0, 0.45 + 0.55 * g);
            }
        }
    }

    static class Snd
    {
        static byte[] chime;
        static byte[] Make(double[] notes)
        {
            int rate = 22050, n = (int)(rate * 1.6); MemoryStream ms = new MemoryStream(); BinaryWriter w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++) { double t = i / (double)rate, v = 0; for (int k = 0; k < notes.Length; k++) { double s = t - k * 0.18; if (s > 0) v += Math.Sin(2 * Math.PI * notes[k] * s) * Math.Exp(-s * 4); } w.Write((short)(v * 0.075 * 30000)); } return ms.ToArray();
        }
        public static void Play(bool done) { if (!Cfg.On("ses", true)) return; chime = Make(done ? new double[] { 523, 659, 784, 1047 } : new double[] { 784, 659 }); try { new System.Media.SoundPlayer(new MemoryStream(chime)).Play(); } catch { } }
    }

    class CampForm : LayerForm
    {
        readonly Camp camp; readonly Focus f; DateTime prev = DateTime.UtcNow; int day = -1;
        public CampForm(Camp c, Focus focus) : base(c.C, "Kamp Ateşi", 66) { camp = c; f = focus; }
        protected override Point Home(Rectangle wa) { return new Point(wa.Left + 24, wa.Bottom - Height); }
        protected override bool Snap { get { return true; } }
        protected override void Always(double dt)
        {
            DateTime now = DateTime.UtcNow; double real = Math.Max(0, (now - prev).TotalSeconds); prev = now; f.Tick(real, Cfg.Int("mola", 5));
            camp.Mode = f.Mode; camp.Progress = f.Progress; camp.Sign = f.Mode == Mode.Idle ? Cfg.Int("odak", 25).ToString("00") + ":00" : f.Clock; camp.Cat = Cfg.On("loki", true); if (day != DateTime.Today.DayOfYear) { day = DateTime.Today.DayOfYear; Count(); }
        }
        public void Count() { camp.Flies = Diary.Today; }
        protected override void Draw(double dt) { camp.Step(dt); camp.Render(); }
        protected override void Tap(int x, int y) { if (camp.OnCat(x, y)) camp.Pet(); else App.Click(); }
    }

    public static class App
    {
        static readonly Focus f = new Focus(); static readonly Camp camp = new Camp(Environment.TickCount); static CampForm form;
        public static void Click() { if (f.Mode == Mode.Idle || f.Mode == Mode.Break) f.Start(Cfg.Int("odak", 25)); else f.Toggle(); }
        static string Status() { return f.Mode == Mode.Focus ? "Odak: " + f.Clock + " kaldı" : f.Mode == Mode.Paused ? "Duraklatıldı: " + f.Clock : f.Mode == Mode.Break ? "Mola: " + f.Clock + " kaldı" : "Kamp Ateşi: başlamak için ateşe tıkla"; }
        static Icon MakeIcon()
        {
            return Shell.Pixels(new[] { ".......r........", "......rr........", "......rrr..r....", ".....rrorr.rr...", "....rroorrrrr...", "...rroooorroor..", "...rooyyoooor...", "..rrooyyyyoorr..", "..rooyywwyyoor..", "..rooywwwwyoor..", "...rooywwyoor...", "....rrooooorr...", ".bbbbbrrrbbbbbb.", "...bbbbbbbbbb...", ".bbbbbb..bbbbbb." },
                new Dictionary<char, int> { { 'r', 0xd9482b }, { 'o', 0xf5822e }, { 'y', 0xffc04a }, { 'w', 0xfff0b8 }, { 'b', 0x7a4d33 } });
        }
        public static void Run(string scriptPath)
        {
            f.FocusDone += delegate { Diary.Add((int)Math.Round(f.LastMinutes)); form.Count(); camp.Burst(); Snd.Play(true); Shell.Tray.ShowBalloonTip(8000, "Odak bitti", "Bir ateş böceği daha geldi. Şimdi " + Cfg.Int("mola", 5) + " dakika mola.", ToolTipIcon.None); };
            f.BreakDone += delegate { Snd.Play(false); Shell.Tray.ShowBalloonTip(8000, "Mola bitti", "Hazırsan ateşe tıkla, yeni odak başlasın.", ToolTipIcon.None); };
            Shell.Run(scriptPath, "KampAtesi", "Kamp Ateşi", delegate { return form = new CampForm(camp, f); }, MakeIcon, delegate (ContextMenuStrip m)
            {
                ToolStripMenuItem stat = Shell.Item("", null), go = Shell.Item("", Click), stop = Shell.Item("Bitir (sayılmaz)", delegate { f.Stop(); }); stat.Enabled = false; m.Items.Add(stat); m.Items.Add(new ToolStripSeparator()); m.Items.Add(go); m.Items.Add(stop);
                m.Opening += delegate { stat.Text = Diary.Text(); go.Text = f.Mode == Mode.Focus ? "Duraklat" : f.Mode == Mode.Paused ? "Devam et" : "Odağı başlat"; stop.Enabled = f.Mode != Mode.Idle; };
                m.Items.Add(new ToolStripSeparator()); m.Items.Add(Shell.Choice("Odak süresi", "odak", 25, new[] { "15 dakika", "25 dakika", "45 dakika", "60 dakika" }, new[] { 15, 25, 45, 60 }, null)); m.Items.Add(Shell.Choice("Mola süresi", "mola", 5, new[] { "5 dakika", "10 dakika", "15 dakika" }, new[] { 5, 10, 15 }, null));
                m.Items.Add(Shell.Toggle("Loki ateşin yanında olsun", "loki", true, null)); m.Items.Add(Shell.Toggle("Bitince ses çal", "ses", true, null));
            }, Status, "Başlamak için ateşe tıkla. Sen çalıştıkça ateş büyür. Sağ tık menüyü açar.");
        }

        // ------------------------------------------------------------ README görselleri ve denemeler için
        public static Bitmap Picture(Mode mode, double progress, string sign, int flies, double seconds, bool burst, int scale)
        {
            Camp c = new Camp(3); c.Mode = mode; c.Progress = progress; c.Sign = sign; c.Flies = flies; for (double t = 0; t < seconds; t += 0.066) c.Step(0.066); if (burst) { c.Burst(); for (int i = 0; i < 9; i++) c.Step(0.066); } c.Render(); return c.C.ToBitmap(scale);
        }
    }
}
