// Fan Kontrol - ana pencere
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FanKontrol
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            var mutex = new Mutex(true, "Global\\FanKontrol_Tek", out created);
            var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, "Global\\FanKontrol_Goster");
            if (!created) { showEv.Set(); return; }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                MessageBox.Show("Fan Kontrol, fanlara erişebilmek için yönetici olarak çalıştırılmalıdır.", "Fan Kontrol", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.K = g.DpiX / 96f;
            var wa = Screen.PrimaryScreen.WorkingArea;
            Theme.K = Math.Min(Theme.K, Math.Min(wa.Width / 1240f, wa.Height / 800f));   // küçük ekranlara sığdır

            var form = new AnaForm(args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)), showEv);
            Application.ThreadException += (s, e) => { form.Ctl.SafeShutdown(); MessageBox.Show(e.Exception.ToString(), "Fan Kontrol hata"); };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => form.Ctl.SafeShutdown();
            Application.Run(form);
            GC.KeepAlive(mutex);
        }
    }

    public class AnaForm : Form
    {
        public readonly Controller Ctl;
        readonly Settings S;
        readonly bool startHidden;
        bool reallyClose, hwOk;
        string hwError = "";
        NotifyIcon tray;
        readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 33 };
        DateTime lastAnim = DateTime.Now;
        string lastEvent = "";

        DBPanel side, content;
        readonly List<NavButton> navs = new List<NavButton>();
        readonly List<Page> pages = new List<Page>();
        DB titleBar;

        // Kontrol paneli
        Gauge gCpu, gGpu;
        FanCard fCpu, fGpu;
        readonly List<ModeTile> tiles = new List<ModeTile>();
        HistoryChart hist;
        // Egri
        CurveEditor editor;
        Segmented seg;
        int[] editCpu, editGpu;
        Label curveInfo;
        // Profiller
        FlowLayoutPanel profList;
        TextBox profName;
        // Tanilama
        TextBox diagBox;
        Toggle tStartup, tForce;

        static readonly string[] ModeTitles = { "Otomatik", "Sessiz", "Dengeli", "Performans", "Cooler Boost", "Akıllı Fan Stop", "Fanlar Kapalı", "Özel Eğri" };
        static readonly string[] ModeSubs = { "BIOS / EC yönetir", "Düşük gürültü", "Fabrika eğrisi", "Agresif soğutma", "Fanlar maksimum", "Serinken 0 RPM", "Korumalı tam sessizlik", "Kendi eğrin" };
        static readonly string[] ModeGlyphs = { "", "", "", "", "", "", "", "" };

        static int D(float v) { return Theme.D(v); }

        public AnaForm(bool hidden, EventWaitHandle showEv)
        {
            startHidden = hidden;
            S = Settings.Load();
            Ctl = new Controller(S);
            editCpu = (int[])S.CpuCustom.Clone();
            editGpu = (int[])S.GpuCustom.Clone();

            Text = "Fan Kontrol";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(D(1200), D(760));
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            Icon = MakeIcon(Theme.Accent);

            BuildSide();
            BuildContent();
            BuildTray();

            anim.Tick += (s, e) =>
            {
                var now = DateTime.Now;
                float dt = (float)(now - lastAnim).TotalSeconds; lastAnim = now;
                if (Visible && WindowState != FormWindowState.Minimized && pages[0].Visible) { fCpu.Spin(dt); fGpu.Spin(dt); }
            };
            anim.Start();

            Ctl.Updated += d => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => OnSensors(d))); } catch { } };
            Ctl.Notify += (m, w) => { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => OnNotify(m, w))); } catch { } };

            string err;
            hwOk = Ctl.Hw.Init(out err);
            hwError = err;
            if (hwOk)
            {
                editor.Thresh = Ctl.Hw.CpuThresh;
                if (S.ApplyOnStart && S.Mode != FanMode.None && Ctl.WriteAllowed) Ctl.SetMode(S.Mode);
                Ctl.Start();
            }

            SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume && Ctl.Mode != FanMode.None) Ctl.SetMode(Ctl.Mode); };
            SystemEvents.SessionEnding += (s, e) => Ctl.SafeShutdown();

            var t = new Thread(() => { while (showEv.WaitOne()) { try { BeginInvoke(new Action(ShowFromTray)); } catch { } } }) { IsBackground = true };
            t.Start();

            ShowPage(0);
            RefreshTiles();
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.Style |= 0x20000; return cp; } // gölge + görev çubuğundan küçültme
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int v = 2; DwmSetWindowAttribute(Handle, 33, ref v, 4); } catch { }   // Win11 yuvarlak köşe
            try { int v = 1; DwmSetWindowAttribute(Handle, 20, ref v, 4); } catch { }   // koyu mod
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (hwOk && !Ctl.WriteAllowed) ShowUnsupported();
            if (!hwOk)
                MessageBox.Show(this, "Fan donanımına erişilemedi:\n\n" + hwError + "\n\nBu uygulama MSI tabanlı (MSI_ACPI WMI destekli) dizüstüler içindir.", "Fan Kontrol", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyClose && S.MinToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (Ctl.Mode == FanMode.Off)
                    tray.ShowBalloonTip(3000, "Fan Kontrol", "Arka planda çalışıyor. 'Fanlar Kapalı' koruması aktif.", ToolTipIcon.Info);
                return;
            }
            Ctl.Stop();
            Ctl.SafeShutdown();
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        void ExitApp()
        {
            reallyClose = true;
            Close();
        }

        void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        // ---------------- Kenar cubugu ----------------
        void BuildSide()
        {
            side = new DBPanel { BackColor = Theme.Side, Location = Point.Empty, Size = new Size(D(240), ClientSize.Height) };
            side.Paint += (s, e) =>
            {
                var g = e.Graphics; Theme.HQ(g);
                var c = new PointF(D(46), D(46));
                using (var b = new LinearGradientBrush(new RectangleF(D(22), D(22), D(48), D(48)), Theme.Accent, Color.FromArgb(140, 10, 30), 45f))
                using (var p = Theme.Round(new RectangleF(D(22), D(22), D(48), D(48)), D(12)))
                    g.FillPath(b, p);
                Theme.FanGlyph(g, c, D(16), 0, Color.White);
                Theme.Str(g, "FAN", Theme.Font(13, true), Theme.Text, D(82), D(22));
                Theme.Str(g, "KONTROL MERKEZİ", Theme.Font(7.5f, true), Theme.Accent, D(84), D(48));
                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, D(20), D(92), side.Width - D(20), D(92));
                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height);

                // alt durum
                float y = side.Height - D(120);
                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, D(20), y, side.Width - D(20), y);
                Color dot = !hwOk ? Theme.Accent : (Ctl.Emergency || Ctl.OffFallback || !Ctl.Hw.Compatible) ? Theme.Warn : Theme.Ok;
                using (var b = new SolidBrush(dot)) g.FillEllipse(b, D(24), y + D(20), D(9), D(9));
                Theme.Str(g, !hwOk ? "Bağlantı yok" : Ctl.Hw.Compatible ? "MSI ACPI bağlı" : Ctl.WriteAllowed ? "Doğrulanmamış model" : "Salt okunur mod", Theme.Font(9, true), Theme.Text, D(40), y + D(13));
                string mode = Ctl.Mode == FanMode.None ? "Değiştirilmedi" : ModeTitles[(int)Ctl.Mode];
                Theme.Str(g, "Aktif mod: " + mode, Theme.Font(8.5f), Theme.Sub, D(24), y + D(38));
                Theme.Str(g, lastEvent, Theme.Font(7.5f), Theme.Dim, new RectangleF(D(24), y + D(60), side.Width - D(40), D(50)), StringAlignment.Near, StringAlignment.Near);
            };
            Controls.Add(side);

            string[] names = { "Kontrol Paneli", "Fan Eğrisi", "Profiller", "Ayarlar", "Tanılama" };
            string[] glyphs = { "", "", "", "", "" };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var nb = new NavButton { Text = names[i], Glyph = glyphs[i], Location = new Point(0, D(112) + i * D(50)), Size = new Size(D(240) - 1, D(44)) };
                nb.Click += (s, e) => ShowPage(idx);
                side.Controls.Add(nb);
                navs.Add(nb);
            }
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
            for (int k = 0; k < navs.Count; k++) { navs[k].Selected = k == i; navs[k].Invalidate(); }
            if (i == 1) LoadEditor();
            if (i == 4) RefreshDiag();
        }

        // ---------------- Icerik ----------------
        void BuildContent()
        {
            int x0 = D(240);
            content = new DBPanel { Location = new Point(x0, 0), Size = new Size(ClientSize.Width - x0, ClientSize.Height) };
            Controls.Add(content);

            titleBar = new DB { Location = Point.Empty, Size = new Size(content.Width, D(38)) };
            int hoverBtn = -1;
            Func<int, Rectangle> btnRect = k => new Rectangle(titleBar.Width - D(46) * (k + 1), 0, D(46), titleBar.Height);
            titleBar.Paint += (s, e) =>
            {
                var g = e.Graphics; Theme.HQ(g);
                for (int k = 0; k < 2; k++)
                {
                    var r = btnRect(k);
                    if (hoverBtn == k) using (var b = new SolidBrush(k == 0 ? Theme.Accent : Theme.CardHi)) g.FillRectangle(b, r);
                    Theme.Str(g, k == 0 ? "" : "", Theme.Icon(8), Theme.Text, r, StringAlignment.Center, StringAlignment.Center);
                }
            };
            titleBar.MouseMove += (s, e) =>
            {
                int h = btnRect(0).Contains(e.Location) ? 0 : btnRect(1).Contains(e.Location) ? 1 : -1;
                if (h != hoverBtn) { hoverBtn = h; titleBar.Invalidate(); }
            };
            titleBar.MouseLeave += (s, e) => { hoverBtn = -1; titleBar.Invalidate(); };
            titleBar.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                if (btnRect(0).Contains(e.Location)) { Close(); return; }
                if (btnRect(1).Contains(e.Location)) { WindowState = FormWindowState.Minimized; return; }
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
            content.Controls.Add(titleBar);

            BuildDashboard();
            BuildCurve();
            BuildProfiles();
            BuildSettings();
            BuildDiag();
            foreach (var p in pages)
            {
                p.Location = new Point(0, D(30));
                p.Size = new Size(content.Width, content.Height - D(30));
                content.Controls.Add(p);
            }
            titleBar.BringToFront();
        }

        Page NewPage(string title, string sub)
        {
            var p = new Page { Title = title, Subtitle = sub };
            pages.Add(p);
            return p;
        }

        int W { get { return content.Width - D(56); } }

        void BuildDashboard()
        {
            var p = NewPage("Kontrol Paneli", "Anlık sıcaklıklar, fan hızları ve hızlı mod seçimi");
            int x = D(28), y = D(80), gap = D(16);
            int cw = (W - 3 * gap) / 4, ch = D(196);
            gCpu = new Gauge { Title = "CPU SICAKLIK", TagColor = Theme.Cpu, Location = new Point(x, y), Size = new Size(cw, ch) };
            gGpu = new Gauge { Title = "GPU SICAKLIK", TagColor = Theme.Gpu, Location = new Point(x + cw + gap, y), Size = new Size(cw, ch) };
            fCpu = new FanCard { Title = "CPU FAN", TagColor = Theme.Cpu, Location = new Point(x + 2 * (cw + gap), y), Size = new Size(cw, ch) };
            fGpu = new FanCard { Title = "GPU FAN", TagColor = Theme.Gpu, Location = new Point(x + 3 * (cw + gap), y), Size = new Size(cw, ch) };
            p.Controls.AddRange(new Control[] { gCpu, gGpu, fCpu, fGpu });

            y += ch + D(18);
            var lbl = new Label { Text = "FAN MODU", ForeColor = Theme.Sub, Font = Theme.Font(9, true), AutoSize = true, Location = new Point(x + D(2), y), BackColor = Theme.Bg };
            p.Controls.Add(lbl);
            y += D(28);
            int tw = (W - 3 * gap) / 4, th = D(78);
            for (int i = 0; i < 8; i++)
            {
                var m = (FanMode)i;
                var t = new ModeTile
                {
                    Mode = m, Title = ModeTitles[i], Sub = ModeSubs[i], Glyph = ModeGlyphs[i], Danger = m == FanMode.Off,
                    Location = new Point(x + (i % 4) * (tw + gap), y + (i / 4) * (th + D(12))), Size = new Size(tw, th)
                };
                t.Click += (s, e) => PickMode(((ModeTile)s).Mode);
                tiles.Add(t);
                p.Controls.Add(t);
            }
            y += 2 * th + D(12) + D(18);
            hist = new HistoryChart { Location = new Point(x, y), Size = new Size(W, p.Height > 0 ? D(176) : D(176)) };
            p.Controls.Add(hist);
        }

        void PickMode(FanMode m)
        {
            if (!hwOk) return;
            if (!Ctl.WriteAllowed) { ShowUnsupported(); return; }
            if (m == FanMode.Off)
            {
                var r = MessageBox.Show(this,
                    "CPU ve GPU fanları tamamen durdurulacak.\n\n" +
                    "Koruma: CPU " + S.OffCpu + "°C veya GPU " + S.OffGpu + "°C sınırı aşılırsa fanlar otomatik olarak devreye girer" +
                    (S.OffResume ? " ve sistem soğuyunca tekrar kapanır." : ".") +
                    "\nUygulamayı tamamen kapatırsan fan kontrolü güvenlik için BIOS'a (Otomatik) bırakılır.\n\n" +
                    "Yalnızca hafif kullanımda (web, ofis) önerilir. Devam edilsin mi?",
                    "Fanları Kapat", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
            }
            if (m == FanMode.Custom) { S.CpuCustom = (int[])editCpu.Clone(); S.GpuCustom = (int[])editGpu.Clone(); }
            Ctl.SetMode(m);
            Ctl.Mode = m; // arayuz aninda guncellensin
            RefreshTiles();
        }

        void RefreshTiles()
        {
            foreach (var t in tiles)
            {
                t.Selected = t.Mode == Ctl.Mode;
                t.Badge = null;
                if (t.Mode == FanMode.Off && Ctl.Mode == FanMode.Off && Ctl.OffFallback) t.Badge = "KORUMA";
                if (t.Mode == FanMode.Boost && Ctl.Emergency) t.Badge = "ACİL";
                t.Invalidate();
            }
            side.Invalidate();
            UpdateTrayMenu();
        }

        void BuildCurve()
        {
            var p = NewPage("Fan Eğrisi", "CPU ve GPU fanları için 6 noktalı özel eğri — MSI Center 'Gelişmiş' modu ile aynı mantık");
            int x = D(28), y = D(80);
            seg = new Segmented { Items = new[] { "CPU Fanı", "GPU Fanı" }, Colors = new[] { Theme.Cpu, Theme.Gpu }, Location = new Point(x, y), Size = new Size(D(260), D(38)) };
            seg.Changed += (s, e) => BindEditor();
            p.Controls.Add(seg);

            var copy = new FlatButton { Text = "Diğerine kopyala", Glyph = "", Location = new Point(x + W - D(190), y), Size = new Size(D(190), D(38)) };
            copy.Click += (s, e) =>
            {
                if (seg.Selected == 0) editGpu = (int[])editCpu.Clone(); else editCpu = (int[])editGpu.Clone();
                BindEditor();
            };
            p.Controls.Add(copy);

            y += D(52);
            editor = new CurveEditor { Location = new Point(x, y), Size = new Size(W, D(380)) };
            p.Controls.Add(editor);
            y += D(392);

            var lp = new Label { Text = "HAZIR", ForeColor = Theme.Sub, Font = Theme.Font(8.5f, true), AutoSize = true, Location = new Point(x + D(2), y + D(10)), BackColor = Theme.Bg };
            p.Controls.Add(lp);
            var presets = new[] { FanMode.Silent, FanMode.Balanced, FanMode.Performance, FanMode.ZeroRpm, FanMode.Off };
            int bx = x + D(60);
            foreach (var m in presets)
            {
                var mm = m;
                var b = new FlatButton { Text = ModeTitles[(int)m], Location = new Point(bx, y), Size = new Size(D(122), D(36)) };
                b.Click += (s, e) => { editCpu = Presets.Cpu(mm); editGpu = Presets.Gpu(mm); BindEditor(); };
                p.Controls.Add(b);
                bx += D(128);
            }
            var hw = new FlatButton { Text = "Donanımdan oku", Glyph = "", Location = new Point(x + W - D(170), y), Size = new Size(D(170), D(36)) };
            hw.Click += (s, e) =>
            {
                var d = Ctl.Last;
                if (d != null) { editCpu = (int[])d.CpuCurve.Clone(); editGpu = (int[])d.GpuCurve.Clone(); BindEditor(); }
            };
            p.Controls.Add(hw);

            y += D(52);
            var apply = new FlatButton { Text = "Eğriyi Uygula", Glyph = "", Primary = true, Location = new Point(x, y), Size = new Size(D(200), D(44)) };
            apply.Click += (s, e) => PickMode(FanMode.Custom);
            p.Controls.Add(apply);
            var save = new FlatButton { Text = "Profil olarak kaydet", Glyph = "", Location = new Point(x + D(212), y), Size = new Size(D(210), D(44)) };
            save.Click += (s, e) => { ShowPage(2); profName.Focus(); };
            p.Controls.Add(save);
            curveInfo = new Label
            {
                ForeColor = Theme.Sub, Font = Theme.Font(8.5f), BackColor = Theme.Bg, Location = new Point(x + D(440), y), Size = new Size(W - D(440), D(48)),
                Text = "Fan, sıcaklık bir eşiği geçtiğinde o noktanın hızına çıkar (eşikler EC'den okunur). %0 = fan durur. %100 üstü değerler fabrika 'Yüksek' eğrisinde de kullanılır."
            };
            p.Controls.Add(curveInfo);
            editor.Changed += (s, e) => { };
        }

        void LoadEditor()
        {
            BindEditor();
        }

        void BindEditor()
        {
            bool cpu = seg.Selected == 0;
            editor.Speeds = cpu ? editCpu : editGpu;
            editor.Ghost = cpu ? editGpu : editCpu;
            editor.LineColor = cpu ? Theme.Cpu : Theme.Gpu;
            editor.GhostColor = cpu ? Theme.Gpu : Theme.Cpu;
            editor.Label = cpu ? "CPU" : "GPU";
            editor.Thresh = cpu ? Ctl.Hw.CpuThresh : Ctl.Hw.GpuThresh;
            var d = Ctl.Last;
            editor.LiveTemp = d == null ? -1 : cpu ? d.CpuTemp : d.GpuTemp;
            editor.LivePct = d == null ? -1 : cpu ? d.CpuPct : d.GpuPct;
            editor.Invalidate();
        }

        void BuildProfiles()
        {
            var p = NewPage("Profiller", "Fan eğrilerini isimlendirip kaydet, tek tıkla geri yükle");
            int x = D(28), y = D(80);
            var box = new DBPanel { BackColor = Theme.Card, Location = new Point(x, y), Size = new Size(D(360), D(42)) };
            box.Paint += (s, e) => { Theme.HQ(e.Graphics); using (var pen = new Pen(Theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, box.Width - 1, box.Height - 1); };
            profName = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text, Font = Theme.Font(11), Location = new Point(D(12), D(10)), Width = D(336) };
            box.Controls.Add(profName);
            p.Controls.Add(box);
            var save = new FlatButton { Text = "Editördeki eğriyi kaydet", Glyph = "", Primary = true, Location = new Point(x + D(372), y), Size = new Size(D(250), D(42)) };
            save.Click += (s, e) => SaveProfile();
            p.Controls.Add(save);
            profName.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { SaveProfile(); e.SuppressKeyPress = true; } };

            profList = new FlowLayoutPanel { Location = new Point(x, y + D(60)), Size = new Size(W + D(16), D(560)), BackColor = Theme.Bg, AutoScroll = true };
            p.Controls.Add(profList);
            RefreshProfiles();
        }

        void SaveProfile()
        {
            string n = profName.Text.Trim();
            if (n.Length == 0) n = "Profil " + (S.Profiles.Count + 1);
            S.Profiles.RemoveAll(q => q.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
            S.Profiles.Add(new Profile { Name = n, Cpu = (int[])editCpu.Clone(), Gpu = (int[])editGpu.Clone() });
            S.Save();
            profName.Text = "";
            RefreshProfiles();
        }

        void RefreshProfiles()
        {
            profList.SuspendLayout();
            foreach (Control c in profList.Controls) c.Dispose();
            profList.Controls.Clear();
            if (S.Profiles.Count == 0)
            {
                profList.Controls.Add(new Label { Text = "Henüz profil yok. 'Fan Eğrisi' sayfasında eğrini ayarla, buraya bir isim yazıp kaydet.", ForeColor = Theme.Sub, Font = Theme.Font(9.5f), AutoSize = true, Margin = new Padding(D(2), D(10), 0, 0) });
            }
            foreach (var pr in S.Profiles)
            {
                var card = new ProfileCard { Profile = pr, Size = new Size((W - D(16)) / 2, D(124)), Margin = new Padding(0, 0, D(16), D(16)) };
                card.Active = Ctl.Mode == FanMode.Custom && S.CpuCustom.SequenceEqual(pr.Cpu) && S.GpuCustom.SequenceEqual(pr.Gpu);
                card.ApplyClick += (s, e) =>
                {
                    var q = ((ProfileCard)s).Profile;
                    editCpu = (int[])q.Cpu.Clone(); editGpu = (int[])q.Gpu.Clone();
                    PickMode(FanMode.Custom);
                    RefreshProfiles();
                };
                card.DeleteClick += (s, e) =>
                {
                    var q = ((ProfileCard)s).Profile;
                    if (MessageBox.Show(this, "'" + q.Name + "' profili silinsin mi?", "Profil sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        S.Profiles.Remove(q); S.Save(); RefreshProfiles();
                    }
                };
                profList.Controls.Add(card);
            }
            profList.ResumeLayout();
        }

        void BuildSettings()
        {
            var p = NewPage("Ayarlar", "Başlangıç, koruma sınırları ve davranış");
            int x = D(28), y = D(78), h = D(54), gap = D(8);
            Func<string, string, bool, Action<bool>, Toggle> add = (t, sub, val, set) =>
            {
                var tg = new Toggle { Text = t, Sub = sub, Checked = val, Location = new Point(x, y), Size = new Size(W, h) };
                tg.Changed += (s, e) => { set(tg.Checked); S.Save(); };
                p.Controls.Add(tg);
                y += h + gap;
                return tg;
            };
            tStartup = add("Windows ile başlat", "Oturum açınca yönetici olarak sessizce tepside başlar (Görev Zamanlayıcı)", IsStartupEnabled(), v => SetStartup(v));
            add("Başlangıçta son modu uygula", "Uygulama açıldığında en son seçilen fan modunu otomatik uygular", S.ApplyOnStart, v => S.ApplyOnStart = v);
            add("Ayarları koru", "Feature Manager veya kısayol tuşları fan ayarını değiştirirse seçili modu geri uygular", S.Enforce, v => S.Enforce = v);
            add("Kapatınca tepsiye küçült", "X'e basınca uygulama kapanmaz, sistem tepsisinde çalışmaya devam eder", S.MinToTray, v => S.MinToTray = v);
            add("Fanlar Kapalı: soğuyunca tekrar kapat", "Koruma devreye girdikten sonra sıcaklık 15°C düşünce fanları tekrar durdurur", S.OffResume, v => S.OffResume = v);
            add("Acil durum koruması", "Tüm modlarda aşırı sıcaklıkta Cooler Boost'u otomatik açar", S.Emergency, v => S.Emergency = v);
            tForce = add("Doğrulanmamış modelde yazmayı etkinleştir", "Uyumluluk kontrolü geçmeyen dizüstülerde fan ayarı yazmaya izin verir (riskli, Tanılama'ya bak)", S.ForceUnsupported, v => SetForce(v));

            y += D(6);
            int sw = (W - D(16)) / 2, sh = D(68);
            Func<string, string, int, int, int, Color, int, int, Action<int>, SliderRow> sl = (t, sub, min, max, val, col, sx, sy, set) =>
            {
                var r = new SliderRow { Text = t, Sub = sub, Min = min, Max = max, Value = val, Color = col, Location = new Point(sx, sy), Size = new Size(sw, sh) };
                r.Changed += (s, e) => { set(r.Value); S.Save(); };
                p.Controls.Add(r);
                return r;
            };
            sl("Fanlar Kapalı – CPU sınırı", "Bu sıcaklıkta fanlar devreye girer", 55, 90, S.OffCpu, Theme.Cpu, x, y, v => S.OffCpu = v);
            sl("Fanlar Kapalı – GPU sınırı", "Bu sıcaklıkta fanlar devreye girer", 50, 85, S.OffGpu, Theme.Gpu, x + sw + D(16), y, v => S.OffGpu = v);
            y += sh + gap;
            sl("Acil durum – CPU sınırı", "Cooler Boost bu sıcaklıkta açılır", 80, 100, S.EmCpu, Theme.Cpu, x, y, v => S.EmCpu = v);
            sl("Acil durum – GPU sınırı", "Cooler Boost bu sıcaklıkta açılır", 75, 95, S.EmGpu, Theme.Gpu, x + sw + D(16), y, v => S.EmGpu = v);
        }

        void ShowUnsupported()
        {
            MessageBox.Show(this,
                "Bu dizüstünün EC (gömülü denetleyici) düzeni doğrulanamadı, bu yüzden Fan Kontrol salt okunur modda çalışıyor: " +
                "sıcaklık ve fan hızlarını gösterir ama fan ayarlarını değiştirmez.\n\n" +
                "Ayrıntılar Tanılama sayfasında. Bu çıktıyı proje sayfasında bir 'issue' olarak paylaşırsan modelin desteklenebilir.\n\n" +
                "Riski bilerek denemek istersen: Ayarlar > 'Doğrulanmamış modelde yazmayı etkinleştir'.",
                "Fan Kontrol - Salt okunur mod", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void SetForce(bool on)
        {
            if (on && !Ctl.Hw.Compatible)
            {
                var r = MessageBox.Show(this,
                    "Uyumluluk kontrolü bu modelde başarısız oldu. Yazma açılırsa Fan Kontrol, test edilmiş modellerdeki EC adreslerine " +
                    "(0xD4 fan modu, 0x98 Cooler Boost) yazar. Senin modelinde bu adresler başka bir ayara karşılık geliyorsa beklenmedik " +
                    "davranışlar olabilir.\n\nDevam edilsin mi?",
                    "Riskli ayar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) { tForce.Checked = false; S.ForceUnsupported = false; return; }
            }
            S.ForceUnsupported = on;
            if (!on && !Ctl.Hw.Compatible) Ctl.Mode = FanMode.None;
            RefreshTiles();
        }

        void BuildDiag()
        {
            var p = NewPage("Tanılama", "MSI_ACPI / EC ham değerleri — sorun giderme için");
            int x = D(28), y = D(80);
            var r = new FlatButton { Text = "Yenile", Glyph = "", Location = new Point(x, y), Size = new Size(D(130), D(38)) };
            r.Click += (s, e) => RefreshDiag();
            var c = new FlatButton { Text = "Kopyala", Glyph = "", Location = new Point(x + D(142), y), Size = new Size(D(130), D(38)) };
            c.Click += (s, e) => { if (diagBox.Text.Length > 0) Clipboard.SetText(diagBox.Text); };
            var a = new FlatButton { Text = "Fabrika ayarına dön (Otomatik)", Glyph = "", Location = new Point(x + D(284), y), Size = new Size(D(290), D(38)) };
            a.Click += (s, e) => PickMode(FanMode.Auto);
            p.Controls.AddRange(new Control[] { r, c, a });
            diagBox = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text,
                Font = new Font("Consolas", 9.5f), Location = new Point(x, y + D(54)), Size = new Size(W, D(560))
            };
            p.Controls.Add(diagBox);
        }

        void RefreshDiag()
        {
            if (!hwOk) { diagBox.Text = "Donanım bağlantısı yok: " + hwError; return; }
            diagBox.Text = "Okunuyor...";
            Ctl.Post(() =>
            {
                string s = Ctl.Hw.Dump();
                BeginInvoke(new Action(() => diagBox.Text = s.Replace("\n", "\r\n").Replace("\r\r", "\r")));
            });
        }

        // ---------------- Baslangic (Gorev Zamanlayici) ----------------
        static string Schtasks(string args)
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var pr = Process.Start(psi))
                {
                    string o = pr.StandardOutput.ReadToEnd() + pr.StandardError.ReadToEnd();
                    pr.WaitForExit(10000);
                    return pr.ExitCode + ":" + o;
                }
            }
            catch (Exception ex) { return "-1:" + ex.Message; }
        }

        static bool IsStartupEnabled() { return Schtasks("/Query /TN \"FanKontrol\"").StartsWith("0:"); }

        void SetStartup(bool on)
        {
            string r;
            if (on)
            {
                // XML ile: pilde de başlasın, süre sınırı olmasın, en yüksek yetkiyle çalışsın
                string user = System.Security.SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
                string xml =
                    "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                    "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                    "<RegistrationInfo><Description>Fan Kontrol - fan eğrisi ve koruma</Description></RegistrationInfo>" +
                    "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId><Delay>PT15S</Delay></LogonTrigger></Triggers>" +
                    "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                    "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                    "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>" +
                    "<Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(Application.ExecutablePath) + "</Command><Arguments>--tray</Arguments></Exec></Actions></Task>";
                string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FanKontrol_task.xml");
                System.IO.File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
                r = Schtasks("/Create /F /TN \"FanKontrol\" /XML \"" + tmp + "\"");
                try { System.IO.File.Delete(tmp); } catch { }
            }
            else r = Schtasks("/Delete /F /TN \"FanKontrol\"");
            if (!r.StartsWith("0:"))
            {
                MessageBox.Show(this, "Başlangıç görevi ayarlanamadı:\n" + r.Substring(r.IndexOf(':') + 1), "Fan Kontrol", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                tStartup.Checked = IsStartupEnabled();
            }
        }

        // ---------------- Tepsi ----------------
        ContextMenuStrip trayMenu;
        void BuildTray()
        {
            trayMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Theme.Font(9.5f), Renderer = new ToolStripProfessionalRenderer(new DarkColors()), ForeColor = Theme.Text };
            tray = new NotifyIcon { Icon = MakeIcon(Theme.Accent), Text = "Fan Kontrol", Visible = true, ContextMenuStrip = trayMenu };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            UpdateTrayMenu();
        }

        readonly List<ToolStripMenuItem> trayModes = new List<ToolStripMenuItem>();

        void UpdateTrayMenu()
        {
            if (trayMenu == null) return;
            if (trayModes.Count == 0)
            {
                var head = new ToolStripMenuItem("Fan Kontrol'ü aç") { Font = Theme.Font(9.5f, true), ForeColor = Theme.Text };
                head.Click += (s, e) => ShowFromTray();
                trayMenu.Items.Add(head);
                trayMenu.Items.Add(new ToolStripSeparator());
                for (int i = 0; i < 8; i++)
                {
                    var m = (FanMode)i;
                    var it = new ToolStripMenuItem(ModeTitles[i]) { ForeColor = Theme.Text };
                    it.Click += (s, e) => PickMode(m);
                    trayMenu.Items.Add(it);
                    trayModes.Add(it);
                }
                trayMenu.Items.Add(new ToolStripSeparator());
                var exit = new ToolStripMenuItem("Çıkış") { ForeColor = Theme.Text };
                exit.Click += (s, e) => ExitApp();
                trayMenu.Items.Add(exit);
            }
            for (int i = 0; i < trayModes.Count; i++)
            {
                bool c = (int)Ctl.Mode == i;
                if (trayModes[i].Checked != c) trayModes[i].Checked = c;
            }
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
            public override Color MenuItemSelected { get { return Theme.CardHi; } }
            public override Color MenuItemBorder { get { return Theme.Border; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Card; } }
            public override Color CheckBackground { get { return Theme.Accent; } }
            public override Color CheckSelectedBackground { get { return Theme.Accent; } }
            public override Color CheckPressedBackground { get { return Theme.Accent; } }
        }

        static Icon MakeIcon(Color c)
        {
            using (var bmp = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    Theme.HQ(g);
                    using (var p = Theme.Round(new RectangleF(2, 2, 60, 60), 14))
                    using (var b = new LinearGradientBrush(new RectangleF(0, 0, 64, 64), c, Color.FromArgb(120, 8, 24), 45f))
                        g.FillPath(b, p);
                    Theme.FanGlyph(g, new PointF(32, 32), 22, 0, Color.White);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        // ---------------- Olaylar ----------------
        void OnSensors(SensorData d)
        {
            gCpu.Value = d.CpuTemp; gCpu.Caption = "Fan %" + d.CpuPct; gCpu.Invalidate();
            gGpu.Value = d.GpuTemp; gGpu.Caption = "Fan %" + d.GpuPct; gGpu.Invalidate();
            fCpu.Rpm = d.CpuRpm; fCpu.Pct = d.CpuPct; fCpu.Invalidate();
            fGpu.Rpm = d.GpuRpm; fGpu.Pct = d.GpuPct; fGpu.Invalidate();
            hist.Add(d.CpuTemp, d.GpuTemp);
            if (pages[1].Visible)
            {
                bool cpu = seg.Selected == 0;
                editor.LiveTemp = cpu ? d.CpuTemp : d.GpuTemp;
                editor.LivePct = cpu ? d.CpuPct : d.GpuPct;
                editor.Invalidate();
            }
            string tip = "Fan Kontrol\nCPU " + d.CpuTemp + "°C  " + d.CpuRpm + " rpm\nGPU " + d.GpuTemp + "°C  " + d.GpuRpm + " rpm";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            RefreshTiles();
        }

        void OnNotify(string msg, bool warn)
        {
            lastEvent = DateTime.Now.ToString("HH:mm") + " • " + msg;
            side.Invalidate();
            RefreshTiles();
            if (warn || !Visible)
                tray.ShowBalloonTip(5000, "Fan Kontrol", msg, warn ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }
    }
}
