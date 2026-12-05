// Fan Kontrol - donanim katmani (MSI_ACPI WMI arayuzu)
// Protokol (Feature Manager'in kendi kullandigi yol ile ayni):
//   Get_Temperature(0) -> [ok, CPU C, GPU C]
//   Get_Fan(0)         -> [ok, cpuHi, cpuLo, gpuHi, gpuLo]   RPM = 480000 / deger
//   Get_Fan(1|2)       -> [ok, anlik %, s0..s5, ...]           (1=CPU, 2=GPU)
//   Get_Temperature(1|2)-> [ok, ?, ?, ?, t1..t5]               (esik sicakliklari)
//   Set_Fan            <- [alt, anlik %, s0..s5, ...]
//   Get_Data/Set_Data  <- [EC adresi, deger]   0xD4 bit7 = gelismis fan modu, 0x98 bit7 = Cooler Boost
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace FanKontrol
{
    public enum FanMode { None = -1, Auto = 0, Silent, Balanced, Performance, Boost, ZeroRpm, Off, Custom }

    public sealed class MsiAcpi
    {
        ManagementObject mo;
        ManagementClass pkgClass;
        readonly object sync = new object();
        public string LastError = "";

        public bool Open()
        {
            try
            {
                var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM MSI_ACPI");
                foreach (ManagementObject o in s.Get()) { mo = o; break; }
                if (mo == null) { LastError = "MSI_ACPI WMI sınıfı bulunamadı (MSI tabanlı bir dizüstü gerekli)."; return false; }
                string cls = "Package_32";
                try
                {
                    var ip = mo.GetMethodParameters("Get_Fan");
                    var q = ip.Properties["Data"].Qualifiers["CIMTYPE"].Value as string;
                    if (q != null && q.StartsWith("object:")) cls = q.Substring(7);
                }
                catch { }
                pkgClass = new ManagementClass(@"root\WMI", cls, null);
                return true;
            }
            catch (Exception ex) { LastError = ex.Message; return false; }
        }

        public byte[] Call(string method, byte[] input)
        {
            lock (sync)
            {
                var ip = mo.GetMethodParameters(method);
                var pkg = pkgClass.CreateInstance();
                var b = new byte[32];
                Array.Copy(input, b, Math.Min(32, input.Length));
                pkg["Bytes"] = b;
                ip["Data"] = pkg;
                var r = mo.InvokeMethod(method, ip, null);
                var d = r["Data"] as ManagementBaseObject;
                return d == null ? null : (byte[])d["Bytes"];
            }
        }

        public byte[] Get(string method, byte sub)
        {
            var r = Call(method, new byte[] { sub });
            if (r == null || r[0] == 0) throw new InvalidOperationException(method + "(" + sub + ") basarisiz");
            return r;
        }

        // Girdisi olmayan metotlar (Get_EC, Get_WMI)
        public byte[] CallNoInput(string method)
        {
            lock (sync)
            {
                var r = mo.InvokeMethod(method, null, null);
                var d = r["Data"] as ManagementBaseObject;
                return d == null ? null : (byte[])d["Bytes"];
            }
        }

        public void Set(string method, byte[] input) { Call(method, input); }
        public byte ReadEc(byte addr) { return Get("Get_Data", addr)[1]; }
        public void WriteEc(byte addr, byte val) { Set("Set_Data", new byte[] { addr, val }); }
    }

    public sealed class SensorData
    {
        public int CpuTemp = -1, GpuTemp = -1, CpuRpm, GpuRpm, CpuPct, GpuPct;
        public bool Advanced, Boost;
        public int[] CpuCurve = new int[6], GpuCurve = new int[6];
    }

    public sealed class FanHw
    {
        public readonly MsiAcpi Acpi = new MsiAcpi();
        public int[] CpuThresh = { 50, 57, 64, 70, 76 };
        public int[] GpuThresh = { 50, 55, 60, 65, 70 };
        public const byte EC_FAN_MODE = 0xD4, EC_BOOST = 0x98;
        int lastCpuRaw = -1, lastGpuRaw = -1;

        public bool Init(out string err)
        {
            err = "";
            if (!Acpi.Open()) { err = Acpi.LastError; return false; }
            try
            {
                Acpi.Get("Get_Temperature", 0);
                var c = Acpi.Get("Get_Temperature", 1);
                var g = Acpi.Get("Get_Temperature", 2);
                var ct = new int[5]; var gt = new int[5];
                for (int i = 0; i < 5; i++) { ct[i] = c[4 + i]; gt[i] = g[4 + i]; }
                if (Valid(ct)) CpuThresh = ct;
                if (Valid(gt)) GpuThresh = gt;
                try
                {
                    var ec = Acpi.CallNoInput("Get_EC");
                    if (ec != null)
                        EcVersion = new string(ec.Skip(1).Where(b => b >= 32 && b < 127).Select(b => (char)b).ToArray()).Trim();
                }
                catch { }
                CheckCompat();
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public bool Compatible;
        public string CompatReport = "", EcVersion = "";

        // EC duzeni dogrulamasi: WMI'nin bildirdigi degerler EC bellegindeki beklenen adreslerle
        // birebir eslesiyorsa bu EC, fan modu (0xD4) ve Cooler Boost (0x98) adresleri test edilmis
        // nesille ayni duzene sahiptir. Eslesmezse yazma kapatilir (salt okunur mod).
        void CheckCompat()
        {
            var sb = new StringBuilder();
            int bad = 0, total = 0;
            Action<string, int, int, int> cmp = (name, ec, wmi, tol) =>
            {
                total++;
                if (Math.Abs(ec - wmi) > tol) { bad++; sb.AppendLine("  UYUMSUZ " + name + ": EC=" + ec + " WMI=" + wmi); }
            };
            try
            {
                var t = Acpi.Get("Get_Temperature", 0);
                cmp("CPU sicaklik (0x68)", Acpi.ReadEc(0x68), t[1], 3);
                cmp("GPU sicaklik (0x80)", Acpi.ReadEc(0x80), t[2], 3);
                var c = Acpi.Get("Get_Fan", 1);
                var g = Acpi.Get("Get_Fan", 2);
                for (int i = 0; i < 6; i++)
                {
                    cmp("CPU egri " + i + string.Format(" (0x{0:X2})", 0x72 + i), Acpi.ReadEc((byte)(0x72 + i)), c[2 + i], 0);
                    cmp("GPU egri " + i + string.Format(" (0x{0:X2})", 0x8A + i), Acpi.ReadEc((byte)(0x8A + i)), g[2 + i], 0);
                }
                var ct = Acpi.Get("Get_Temperature", 1);
                var gt = Acpi.Get("Get_Temperature", 2);
                for (int i = 0; i < 5; i++)
                {
                    cmp("CPU esik " + i, Acpi.ReadEc((byte)(0x6A + i)), ct[4 + i], 0);
                    cmp("GPU esik " + i, Acpi.ReadEc((byte)(0x82 + i)), gt[4 + i], 0);
                }
            }
            catch (Exception ex) { bad++; sb.AppendLine("  Okuma hatasi: " + ex.Message); }
            Compatible = bad == 0 && total > 0;
            CompatReport = (Compatible ? "DOGRULANDI" : "DOGRULANAMADI") + " (" + (total - bad) + "/" + total + " kontrol eslesti)\r\n" + sb;
        }

        static bool Valid(int[] t)
        {
            for (int i = 0; i < t.Length; i++)
            {
                if (t[i] < 20 || t[i] > 110) return false;
                if (i > 0 && t[i] <= t[i - 1]) return false;
            }
            return true;
        }

        static int Rpm(byte hi, byte lo)
        {
            int v = (hi << 8) | lo;
            return v == 0 ? 0 : 480000 / v;
        }

        public SensorData Read()
        {
            var d = new SensorData();
            var t = Acpi.Get("Get_Temperature", 0);
            d.CpuTemp = t[1]; d.GpuTemp = t[2];
            var f = Acpi.Get("Get_Fan", 0);
            d.CpuRpm = Rpm(f[1], f[2]); d.GpuRpm = Rpm(f[3], f[4]);
            var c = Acpi.Get("Get_Fan", 1);
            var g = Acpi.Get("Get_Fan", 2);
            d.CpuPct = c[1]; d.GpuPct = g[1];
            // Fan durunca EC devir sayaci son degerde takili kalir: hedef %0 ve sayac degismiyorsa durmus say.
            int cRaw = (f[1] << 8) | f[2], gRaw = (f[3] << 8) | f[4];
            if (d.CpuPct == 0 && cRaw == lastCpuRaw) d.CpuRpm = 0;
            if (d.GpuPct == 0 && gRaw == lastGpuRaw) d.GpuRpm = 0;
            lastCpuRaw = cRaw; lastGpuRaw = gRaw;
            for (int i = 0; i < 6; i++) { d.CpuCurve[i] = c[2 + i]; d.GpuCurve[i] = g[2 + i]; }
            d.Advanced = (Acpi.ReadEc(EC_FAN_MODE) & 0x80) != 0;
            d.Boost = (Acpi.ReadEc(EC_BOOST) & 0x80) != 0;
            return d;
        }

        public void WriteCurve(byte sub, int[] speeds)
        {
            var r = Acpi.Get("Get_Fan", sub);
            var b = (byte[])r.Clone();
            b[0] = sub;
            for (int i = 0; i < 6; i++) b[2 + i] = (byte)Math.Max(0, Math.Min(150, speeds[i]));
            Acpi.Set("Set_Fan", b);
        }

        public void SetBit(byte addr, bool on)
        {
            byte v = Acpi.ReadEc(addr);
            byte n = on ? (byte)(v | 0x80) : (byte)(v & 0x7F);
            if (n != v) Acpi.WriteEc(addr, n);
        }

        public void SetAdvanced(bool on) { SetBit(EC_FAN_MODE, on); }
        public void SetBoost(bool on) { SetBit(EC_BOOST, on); }

        public string Dump()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Zaman          : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            try { sb.AppendLine("Model          : " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer", "") + " " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName", "") + " / BIOS " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "BIOSVersion", "")); } catch { }
            sb.AppendLine("EC (Get_EC)    : " + EcVersion);
            sb.AppendLine("Uyumluluk      : " + CompatReport.TrimEnd());

            sb.AppendLine("CPU esikleri   : <" + CpuThresh[0] + ", " + string.Join(", ", CpuThresh) + " C");
            sb.AppendLine("GPU esikleri   : <" + GpuThresh[0] + ", " + string.Join(", ", GpuThresh) + " C");
            sb.AppendLine();
            foreach (var m in new[] { "Get_Temperature", "Get_Fan" })
                for (byte s = 0; s <= 2; s++)
                {
                    try { sb.AppendLine((m + "(" + s + ")").PadRight(20) + ": " + Hex(Acpi.Call(m, new byte[] { s }), 12)); }
                    catch (Exception ex) { sb.AppendLine(m + "(" + s + ") HATA: " + ex.Message); }
                }
            sb.AppendLine();
            sb.AppendLine("EC bellek (Get_Data):");
            var addrs = new List<int>();
            for (int a = 0x68; a <= 0x78; a++) addrs.Add(a);
            for (int a = 0x80; a <= 0x8F; a++) addrs.Add(a);
            addrs.Add(0x98); addrs.Add(0xD4);
            int col = 0;
            foreach (var a in addrs)
            {
                string v;
                try { v = Acpi.ReadEc((byte)a).ToString().PadLeft(3); } catch { v = "ERR"; }
                sb.Append(string.Format("  0x{0:X2}={1}", a, v));
                if (++col % 6 == 0) sb.AppendLine();
            }
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine("0x68 CPU sicaklik | 0x6A-0x6F CPU esik | 0x71 CPU fan % | 0x72-0x77 CPU egri");
            sb.AppendLine("0x80 GPU sicaklik | 0x82-0x87 GPU esik | 0x89 GPU fan % | 0x8A-0x8F GPU egri");
            sb.AppendLine("0x98 bit7 Cooler Boost | 0xD4 bit7 Gelismis (ozel egri) modu");
            return sb.ToString();
        }

        static string Hex(byte[] b, int n)
        {
            if (b == null) return "(bos)";
            return string.Join(" ", b.Take(n).Select(x => x.ToString().PadLeft(3)));
        }
    }

    public static class Presets
    {
        public const string RegKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\MSI\Feature Manager\Component\Base Module\Scenario";
        public static int[] FactoryCpu = { 35, 40, 48, 60, 70, 80 };
        public static int[] FactoryGpu = { 0, 40, 48, 60, 70, 80 };

        static Presets()
        {
            try
            {
                var s = Registry.GetValue(RegKey, "Default_Fan", "") as string;
                if (!string.IsNullOrEmpty(s))
                {
                    var p = s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                    if (p.Length >= 12 && p.All(x => x >= 0 && x <= 150))
                    {
                        FactoryCpu = p.Take(6).ToArray();
                        FactoryGpu = p.Skip(6).Take(6).ToArray();
                    }
                }
            }
            catch { }
        }

        public static int[] Cpu(FanMode m)
        {
            switch (m)
            {
                case FanMode.Silent: return new[] { 25, 30, 38, 48, 62, 85 };
                case FanMode.Performance: return new[] { 45, 55, 65, 80, 100, 120 };
                case FanMode.ZeroRpm: return new[] { 0, 0, 0, 45, 65, 100 };
                case FanMode.Off: return new int[6];
                default: return (int[])FactoryCpu.Clone();
            }
        }

        public static int[] Gpu(FanMode m)
        {
            switch (m)
            {
                case FanMode.Silent: return new[] { 0, 30, 38, 48, 62, 85 };
                case FanMode.Performance: return new[] { 40, 50, 62, 78, 100, 110 };
                case FanMode.ZeroRpm: return new[] { 0, 0, 0, 45, 65, 100 };
                case FanMode.Off: return new int[6];
                default: return (int[])FactoryGpu.Clone();
            }
        }
    }

    public sealed class Profile
    {
        public string Name;
        public int[] Cpu, Gpu;
    }

    public sealed class Settings
    {
        public FanMode Mode = FanMode.None;   // ilk acilista hicbir seyi degistirme
        public int[] CpuCustom = (int[])Presets.FactoryCpu.Clone();
        public int[] GpuCustom = (int[])Presets.FactoryGpu.Clone();
        public bool ApplyOnStart = true, MinToTray = true, Enforce = true, OffResume = true, Emergency = true, ForceUnsupported = false;
        public int OffCpu = 75, OffGpu = 70, EmCpu = 95, EmGpu = 87;
        public List<Profile> Profiles = new List<Profile>();

        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FanKontrol");
        static readonly string FilePath = Path.Combine(Dir, "ayarlar.ini");

        public static string Arr(int[] a) { return string.Join(",", a); }
        public static int[] ParseArr(string s, int[] def)
        {
            try
            {
                var p = s.Split(',').Select(x => int.Parse(x.Trim())).ToArray();
                if (p.Length == 6 && p.All(x => x >= 0 && x <= 150)) return p;
            }
            catch { }
            return (int[])def.Clone();
        }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    int n; bool b = v == "1";
                    int.TryParse(v, out n);
                    switch (k)
                    {
                        case "Mode": FanMode m; if (Enum.TryParse(v, out m)) s.Mode = m; break;
                        case "CpuCustom": s.CpuCustom = ParseArr(v, s.CpuCustom); break;
                        case "GpuCustom": s.GpuCustom = ParseArr(v, s.GpuCustom); break;
                        case "ApplyOnStart": s.ApplyOnStart = b; break;
                        case "MinToTray": s.MinToTray = b; break;
                        case "Enforce": s.Enforce = b; break;
                        case "OffResume": s.OffResume = b; break;
                        case "Emergency": s.Emergency = b; break;
                        case "ForceUnsupported": s.ForceUnsupported = b; break;
                        case "OffCpu": if (n > 0) s.OffCpu = n; break;
                        case "OffGpu": if (n > 0) s.OffGpu = n; break;
                        case "EmCpu": if (n > 0) s.EmCpu = n; break;
                        case "EmGpu": if (n > 0) s.EmGpu = n; break;
                        default:
                            if (k.StartsWith("Profil:"))
                            {
                                var parts = v.Split('|');
                                if (parts.Length == 2)
                                    s.Profiles.Add(new Profile { Name = k.Substring(7), Cpu = ParseArr(parts[0], Presets.FactoryCpu), Gpu = ParseArr(parts[1], Presets.FactoryGpu) });
                            }
                            break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            lock (this)
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    var sb = new StringBuilder();
                    sb.AppendLine("Mode=" + Mode);
                    sb.AppendLine("CpuCustom=" + Arr(CpuCustom));
                    sb.AppendLine("GpuCustom=" + Arr(GpuCustom));
                    sb.AppendLine("ApplyOnStart=" + (ApplyOnStart ? 1 : 0));
                    sb.AppendLine("MinToTray=" + (MinToTray ? 1 : 0));
                    sb.AppendLine("Enforce=" + (Enforce ? 1 : 0));
                    sb.AppendLine("OffResume=" + (OffResume ? 1 : 0));
                    sb.AppendLine("Emergency=" + (Emergency ? 1 : 0));
                    sb.AppendLine("ForceUnsupported=" + (ForceUnsupported ? 1 : 0));
                    sb.AppendLine("OffCpu=" + OffCpu);
                    sb.AppendLine("OffGpu=" + OffGpu);
                    sb.AppendLine("EmCpu=" + EmCpu);
                    sb.AppendLine("EmGpu=" + EmGpu);
                    foreach (var p in Profiles)
                        sb.AppendLine("Profil:" + p.Name.Replace("=", "-") + "=" + Arr(p.Cpu) + "|" + Arr(p.Gpu));
                    File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
                }
                catch { }
            }
        }
    }

    // Arka plan is parcacigi: sensor okuma, guvenlik kilitleri, ayar koruma.
    public sealed class Controller
    {
        public readonly FanHw Hw = new FanHw();
        public readonly Settings S;
        public volatile FanMode Mode = FanMode.None;
        public volatile bool OffFallback, Emergency;
        public SensorData Last;
        public event Action<SensorData> Updated;
        public event Action<string, bool> Notify;

        readonly Queue<Action> queue = new Queue<Action>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        Thread thread;
        volatile bool running;
        int fails, tick;

        public Controller(Settings s) { S = s; }

        public void Start()
        {
            running = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "FanKontrol" };
            thread.Start();
        }

        public void Stop()
        {
            running = false;
            wake.Set();
            if (thread != null) thread.Join(3000);
        }

        public void Post(Action a)
        {
            lock (queue) queue.Enqueue(a);
            wake.Set();
        }

        void Say(string msg, bool warn)
        {
            var h = Notify;
            try { if (h != null) h(msg, warn); } catch { }
        }

        // Dogrulanmamis EC'de kullanici acikca izin vermedikce donanima yazilmaz.
        public bool WriteAllowed { get { return Hw.Compatible || S.ForceUnsupported; } }

        public void SetMode(FanMode m)
        {
            if (!WriteAllowed)
            {
                Say("Bu model doğrulanamadı, uygulama salt okunur modda. (Ayarlar > Doğrulanmamış modelde yazmayı etkinleştir)", true);
                return;
            }
            Post(() =>
            {
                Mode = m;
                OffFallback = false;
                ApplyNow();
                S.Mode = m;
                S.Save();
            });
        }

        // Cikista / cokmede guvenli duruma don (fanlar kapaliyken korumasiz kalmasin).
        public void SafeShutdown()
        {
            if (!WriteAllowed) return;
            try
            {
                if (Mode == FanMode.Off || OffFallback)
                {
                    Hw.SetAdvanced(false);
                }
                if (Emergency && Mode != FanMode.Boost) Hw.SetBoost(false);
            }
            catch { }
        }

        public void Expected(out int[] cpu, out int[] gpu)
        {
            FanMode m = Mode;
            if (m == FanMode.Off && OffFallback) m = FanMode.Balanced;
            if (m == FanMode.Custom) { cpu = (int[])S.CpuCustom.Clone(); gpu = (int[])S.GpuCustom.Clone(); }
            else { cpu = Presets.Cpu(m); gpu = Presets.Gpu(m); }
        }

        void ApplyNow()
        {
            var m = Mode;
            if (m == FanMode.None || !WriteAllowed) return;
            if (m == FanMode.Auto)
            {
                Hw.SetBoost(Emergency);
                Hw.SetAdvanced(false);
                return;
            }
            if (m == FanMode.Boost)
            {
                Hw.SetBoost(true);
                return;
            }
            int[] c, g;
            Expected(out c, out g);
            Hw.WriteCurve(1, c);
            Hw.WriteCurve(2, g);
            Hw.SetAdvanced(true);
            Hw.SetBoost(Emergency);
        }

        void Loop()
        {
            while (running)
            {
                wake.WaitOne(1500);
                if (!running) break;
                while (true)
                {
                    Action a = null;
                    lock (queue) if (queue.Count > 0) a = queue.Dequeue();
                    if (a == null) break;
                    try { a(); }
                    catch (Exception ex) { Say("İşlem başarısız: " + ex.Message, true); }
                }
                try { Tick(); }
                catch (Exception ex) { Say("Hata: " + ex.Message, true); }
            }
        }

        static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < 6; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void Tick()
        {
            tick++;
            SensorData d;
            try
            {
                d = Hw.Read();
                if (d.CpuTemp <= 0 || d.CpuTemp > 120 || d.GpuTemp > 120) throw new Exception("gecersiz sicaklik");
                fails = 0;
            }
            catch
            {
                fails++;
                if (fails == 3 && WriteAllowed && Mode != FanMode.None && Mode != FanMode.Auto && Mode != FanMode.Boost)
                {
                    try { Hw.SetAdvanced(false); } catch { }
                    Mode = FanMode.Auto;
                    Say("Sensörler okunamadı! Güvenlik için fan kontrolü BIOS/EC'ye (Otomatik) bırakıldı.", true);
                }
                return;
            }

            if (!WriteAllowed)
            {
                Last = d;
                var hr = Updated;
                try { if (hr != null) hr(d); } catch { }
                return;
            }

            // 1) Acil durum korumasi: asiri sicaklikta Cooler Boost
            if (S.Emergency)
            {
                if (!Emergency && (d.CpuTemp >= S.EmCpu || d.GpuTemp >= S.EmGpu))
                {
                    Emergency = true;
                    Hw.SetBoost(true);
                    Say("Aşırı sıcaklık (CPU " + d.CpuTemp + "°C / GPU " + d.GpuTemp + "°C) - Cooler Boost devreye alındı.", true);
                }
                else if (Emergency && d.CpuTemp <= S.EmCpu - 12 && d.GpuTemp <= S.EmGpu - 12)
                {
                    Emergency = false;
                    if (Mode != FanMode.Boost) Hw.SetBoost(false);
                    Say("Sıcaklıklar normale döndü, acil durum soğutması kapatıldı.", false);
                }
            }
            else if (Emergency)
            {
                Emergency = false;
                if (Mode != FanMode.Boost) Hw.SetBoost(false);
            }

            // 2) Fanlar Kapali korumasi
            if (Mode == FanMode.Off)
            {
                if (!OffFallback && (d.CpuTemp >= S.OffCpu || d.GpuTemp >= S.OffGpu))
                {
                    OffFallback = true;
                    ApplyNow();
                    Say("Sıcaklık sınırı aşıldı (CPU " + d.CpuTemp + "°C / GPU " + d.GpuTemp + "°C). Fanlar geçici olarak dengeli eğriye alındı.", true);
                }
                else if (OffFallback && S.OffResume && d.CpuTemp <= S.OffCpu - 15 && d.GpuTemp <= S.OffGpu - 15)
                {
                    OffFallback = false;
                    ApplyNow();
                    Say("Sistem soğudu, fanlar tekrar kapatıldı.", false);
                }
            }

            // 3) Ayar koruma: Feature Manager veya baska bir sey degistirirse geri uygula
            if (S.Enforce && Mode != FanMode.None)
            {
                bool fix = false;
                if (Mode == FanMode.Auto) fix = d.Advanced;
                else if (Mode == FanMode.Boost) fix = !d.Boost;
                else
                {
                    int[] c, g;
                    Expected(out c, out g);
                    fix = !d.Advanced || !Same(c, d.CpuCurve) || !Same(g, d.GpuCurve);
                }
                if (fix)
                {
                    ApplyNow();
                    if (tick > 3) Say("Fan ayarları başka bir uygulama tarafından değiştirildi; seçili mod yeniden uygulandı.", false);
                    try { d = Hw.Read(); } catch { }
                }
            }

            Last = d;
            var h = Updated;
            try { if (h != null) h(d); } catch { }
        }
    }
}
