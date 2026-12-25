using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Media;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumeratorCom {}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c); }
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice {
  [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
  [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore s);
  [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid fmtid; public int pid; }
[StructLayout(LayoutKind.Explicit, Size=24)] struct PropVariant { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr ptr; }
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore {
  [PreserveSig] int GetCount(out int n);
  [PreserveSig] int GetAt(int i, out PropKey k);
  [PreserveSig] int GetValue(ref PropKey k, out PropVariant v);
}
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume {
  [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
  [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
  [PreserveSig] int GetChannelCount(out int n);
  [PreserveSig] int SetMasterVolumeLevel(float db, IntPtr ctx);
  [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr ctx);
  [PreserveSig] int GetMasterVolumeLevel(out float db);
  [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
  [PreserveSig] int SetChannelVolumeLevel(int c, float db, IntPtr ctx);
  [PreserveSig] int SetChannelVolumeLevelScalar(int c, float v, IntPtr ctx);
  [PreserveSig] int GetChannelVolumeLevel(int c, out float db);
  [PreserveSig] int GetChannelVolumeLevelScalar(int c, out float v);
  [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx);
  [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
[ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigCom {}
[ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig {
  void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7(); void M8(); void M9(); void M10();
  [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
}

// Só faz pedidos de leitura padrão do HID (ler pacote / "feature report").
// Nunca manda comando pra mudar nada no dongle ou no fone.
static class Dongle {
  [StructLayout(LayoutKind.Sequential)] struct IfData { public int cbSize; public Guid guid; public int flags; public IntPtr reserved; }
  [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
  [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
  [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
  [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, IntPtr caps);
  [DllImport("hid.dll", SetLastError=true)] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
  [DllImport("hid.dll", SetLastError=true)] static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] buf, int len);
  [DllImport("setupapi.dll", CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int flags);
  [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, int i, ref IfData d);
  [DllImport("setupapi.dll", CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfData d, IntPtr detail, int size, out int need, IntPtr info);
  [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

  public static volatile string Last = "nenhum ainda";
  static volatile bool reading;
  static int lines;
  static readonly Dictionary<string,string> lastSeen = new Dictionary<string,string>();
  static int featSize = 13, inSize = 13;
  static DateTime nextPoll = DateTime.MinValue;

  static List<string> Paths() {
    var list = new List<string>();
    Guid g; HidD_GetHidGuid(out g);
    IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
    if (set == new IntPtr(-1)) return list;
    for (int i = 0; ; i++) {
      var d = new IfData(); d.cbSize = Marshal.SizeOf(typeof(IfData));
      if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
      int need; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
      if (need <= 0) continue;
      IntPtr buf = Marshal.AllocHGlobal(need);
      Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
      if (SetupDiGetDeviceInterfaceDetail(set, ref d, buf, need, out need, IntPtr.Zero)) {
        string p = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
        if (p.ToLowerInvariant().Contains("vid_040b&pid_0897")) list.Add(p);
      }
      Marshal.FreeHGlobal(buf);
    }
    SetupDiDestroyDeviceInfoList(set);
    return list;
  }

  public static string LogFile { get { return Path.Combine(Config.DataDir, "dongle.log"); } }
  public static int PacketCount { get { return lines; } }

  public static void Log(string msg) {
    lines++;
    if (lines > 20000) return; // evita um log gigante numa sessão longa
    try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n"); } catch (Exception) {}
  }

  public static string Check() {
    var paths = Paths();
    if (paths.Count == 0) return "Dongle: não encontrado";
    if (!reading) foreach (string p in paths) if (Listen(p)) break;
    if (paths.Count > 0 && DateTime.Now >= nextPoll) { nextPoll = DateTime.Now.AddSeconds(2); Poll(paths[0]); }
    return "Dongle: conectado ao PC\nCanal de dados: " + (reading ? "escutando (" + lines + " pacotes)" : "não abriu") + "\nÚltimo pacote: " + Last;
  }

  // Pede o "feature report" e o "input report" atuais do dongle (consulta padrão
  // do HID, não é um comando pra ele fazer nada). Só grava no log quando o valor
  // muda, pra facilitar comparar antes/depois de mexer no fone.
  static void Poll(string path) {
    var h = CreateFile(path, unchecked((uint)0xC0000000), 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
    if (h.IsInvalid) { Note("poll", "não abriu (erro " + Marshal.GetLastWin32Error() + ")"); return; }
    try {
      bool any = false;
      for (int id = 0; id <= 7; id++) {
        var bf = new byte[Math.Max(featSize, 2)]; bf[0] = (byte)id;
        if (HidD_GetFeature(h, bf, bf.Length)) { Note("feature[" + id + "]", BitConverter.ToString(bf)); any = true; }
        else Note("feature[" + id + "]-erro", Marshal.GetLastWin32Error().ToString());
        var bi = new byte[Math.Max(inSize, 2)]; bi[0] = (byte)id;
        if (HidD_GetInputReport(h, bi, bi.Length)) { Note("input[" + id + "]", BitConverter.ToString(bi)); any = true; }
        else Note("input[" + id + "]-erro", Marshal.GetLastWin32Error().ToString());
      }
      if (any) Note("poll", "abriu, respondeu pelo menos 1 id");
    } finally { h.Close(); }
  }
  static void Note(string key, string hex) {
    string prev;
    if (lastSeen.TryGetValue(key, out prev) && prev == hex) return;
    lastSeen[key] = hex;
    Log(key + ": " + hex);
  }

  static bool Listen(string path) {
    var h = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
    if (h.IsInvalid) return false;
    IntPtr data; int size = 0;
    if (HidD_GetPreparsedData(h, out data)) {
      IntPtr caps = Marshal.AllocHGlobal(64);
      if (HidP_GetCaps(data, caps) == 0x00110000 && (ushort)Marshal.ReadInt16(caps, 2) == 0xF100) {
        size = (ushort)Marshal.ReadInt16(caps, 4);
        inSize = size; int fs2 = (ushort)Marshal.ReadInt16(caps, 8); if (fs2 > 0) featSize = fs2;
      }
      Marshal.FreeHGlobal(caps); HidD_FreePreparsedData(data);
    }
    if (size == 0) { h.Close(); return false; }
    reading = true;
    Log("canal aberto, " + size + " bytes");
    var t = new Thread(delegate() {
      try {
        using (var fs = new FileStream(h, FileAccess.Read, size)) {
          var b = new byte[size];
          while (true) {
            int n = fs.Read(b, 0, size);
            if (n <= 0) break;
            Last = BitConverter.ToString(b, 0, n);
            Log(Last);
          }
        }
      } catch (Exception ex) { Log("canal fechado: " + ex.Message); }
      Last = "nenhum ainda"; reading = false;
    });
    t.IsBackground = true; t.Start();
    return true;
  }
}

static class Config {
  public static Dictionary<string,string> V = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public static string Dir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
  // Pasta do programa instalado (ex.: Program Files) geralmente não é gravável sem
  // ser administrador. Log e estado do app ficam aqui, na pasta do usuário.
  public static string DataDir {
    get {
      string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZeusPro");
      try { Directory.CreateDirectory(d); } catch (Exception) {}
      return d;
    }
  }
  public static void Load() {
    string f = Path.Combine(Dir, "zeus.ini");
    if (!File.Exists(f)) return;
    foreach (string raw in File.ReadAllLines(f, Encoding.UTF8)) {
      string l = raw.Trim(); int i = l.IndexOf('=');
      if (l.StartsWith(";") || i < 1) continue;
      V[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
    }
  }
  public static string Get(string k, string d) { string v; return V.TryGetValue(k, out v) ? v : d; }
}

static class Audio {
  public const int Out = 0, Mic = 1;
  public static IMMDevice Find(int flow) {
    var e = (IMMDeviceEnumerator)new DeviceEnumeratorCom();
    IMMDeviceCollection c; if (e.EnumAudioEndpoints(flow, 1, out c) != 0) return null;
    int n; c.GetCount(out n);
    string[] names = Config.Get("dispositivo", "H510-PRO;Zeus").Split(new char[] { ';' });
    for (int i = 0; i < n; i++) {
      IMMDevice d; c.Item(i, out d);
      string name = Name(d);
      foreach (string s in names)
        if (s.Trim().Length > 0 && name.IndexOf(s.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) return d;
    }
    return null;
  }
  static string Name(IMMDevice d) {
    IPropertyStore s; if (d.OpenPropertyStore(0, out s) != 0) return "";
    var k = new PropKey { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
    PropVariant v; if (s.GetValue(ref k, out v) != 0 || v.vt != 31) return "";
    string r = Marshal.PtrToStringUni(v.ptr); Marshal.FreeCoTaskMem(v.ptr); return r;
  }
  static IAudioEndpointVolume Vol(int flow) {
    var d = Find(flow); if (d == null) return null;
    Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
    return d.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null;
  }
  public static void SetVolume(int flow, float x) { var v = Vol(flow); if (v != null) v.SetMasterVolumeLevelScalar(x, IntPtr.Zero); }
  public static bool Get(int flow, out float x, out bool muted) {
    x = 0; muted = false; var v = Vol(flow); if (v == null) return false;
    v.GetMasterVolumeLevelScalar(out x); v.GetMute(out muted); return true;
  }
  public static string Step(float delta) {
    var v = Vol(Out); if (v == null) return NotFound();
    float x; v.GetMasterVolumeLevelScalar(out x);
    x = Math.Max(0f, Math.Min(1f, x + delta));
    v.SetMasterVolumeLevelScalar(x, IntPtr.Zero);
    return "Volume " + (int)Math.Round(x * 100) + "%";
  }
  public static string Toggle(int flow) {
    var v = Vol(flow); if (v == null) return NotFound();
    bool m; v.GetMute(out m); v.SetMute(!m, IntPtr.Zero);
    return (flow == Mic ? "Microfone " : "Som ") + (!m ? "mudo" : "ativado");
  }
  public static string SetDefault() {
    var p = (IPolicyConfig)new PolicyConfigCom(); int ok = 0;
    for (int flow = 0; flow <= 1; flow++) {
      var d = Find(flow); if (d == null) continue;
      string id; d.GetId(out id); bool all = true;
      for (int role = 0; role < 3; role++) all &= p.SetDefaultEndpoint(id, role) == 0;
      if (all) ok++;
    }
    return ok == 2 ? "Fone e microfone definidos como padrão" : ok == 1 ? "Só um dos dois (som ou microfone) foi definido" : NotFound();
  }
  public static string Status() {
    return "Som: " + (Find(Out) != null ? "conectado" : "não encontrado") + " | Microfone: " + (Find(Mic) != null ? "conectado" : "não encontrado");
  }
  static string NotFound() { return "Fone não encontrado. Confira o dongle e o nome em zeus.ini"; }
}

class Slider : Control {
  public int Min = 0, Max = 100; int val; public bool Vertical, Dragging;
  public event EventHandler Changed, Released;
  public Slider() { DoubleBuffered = true; Cursor = Cursors.Hand; }
  public int Value { get { return val; } set { int v = Math.Max(Min, Math.Min(Max, value)); if (v != val) { val = v; Invalidate(); } } }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
    float t = (val - Min) / (float)(Max - Min);
    using (var back = new Pen(Color.FromArgb(55, 55, 60), 4)) using (var on = new Pen(Theme.Red, 4)) using (var dot = new SolidBrush(Color.White)) {
      if (Vertical) {
        float x = Width / 2f, y = Height - 8 - t * (Height - 16), zero = Height - 8 - (0 - Min) / (float)(Max - Min) * (Height - 16);
        g.DrawLine(back, x, 8, x, Height - 8); g.DrawLine(on, x, zero, x, y); g.FillEllipse(dot, x - 7, y - 7, 14, 14);
      } else {
        float x = 8 + t * (Width - 16), y = Height / 2f;
        g.DrawLine(back, 8, y, Width - 8, y); g.DrawLine(on, 8, y, x, y); g.FillEllipse(dot, x - 7, y - 7, 14, 14);
      }
    }
  }
  void Set(MouseEventArgs e) {
    float t = Vertical ? (Height - 8 - e.Y) / (float)(Height - 16) : (e.X - 8) / (float)(Width - 16);
    int before = val; Value = Min + (int)Math.Round(Math.Max(0f, Math.Min(1f, t)) * (Max - Min));
    if (before != val && Changed != null) Changed(this, EventArgs.Empty);
  }
  protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Dragging = true; Set(e); } }
  protected override void OnMouseMove(MouseEventArgs e) { if (Dragging) Set(e); }
  protected override void OnMouseUp(MouseEventArgs e) { if (!Dragging) return; Dragging = false; if (Released != null) Released(this, EventArgs.Empty); }
}

static class Res {
  static Stream Open(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
  public static readonly Icon AppIcon = LoadIcon();
  public static readonly Image Product = LoadImage("ZeusPro.product.png");
  public static readonly Image Title = LoadImage("ZeusPro.title.png");
  static Icon LoadIcon() { try { using (var s = Open("ZeusPro.icon.ico")) { return s != null ? new Icon(s) : SystemIcons.Application; } } catch { return SystemIcons.Application; } }
  static Image LoadImage(string name) { try { using (var s = Open(name)) { return s != null ? Image.FromStream(s) : null; } } catch { return null; } }
}

static class Theme {
  public static readonly Color Back = Color.FromArgb(10, 10, 12), Side = Color.FromArgb(18, 18, 21), Card = Color.FromArgb(27, 27, 31),
    Red = Color.FromArgb(225, 27, 34), Text = Color.FromArgb(238, 238, 240), Dim = Color.FromArgb(145, 145, 152);
  public static Font F(float size, FontStyle s) { return new Font("Segoe UI", size, s); }
  public static Label Label(Control p, string text, int x, int y, float size, Color c, FontStyle s) {
    var l = new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = c, Font = F(size, s), BackColor = Color.Transparent };
    p.Controls.Add(l); return l;
  }
  public static Button Button(Control p, string text, int x, int y, int w, int h, Action click) {
    var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Text, Font = F(9.5f, FontStyle.Regular), Cursor = Cursors.Hand };
    b.FlatAppearance.BorderColor = Color.FromArgb(60, 60, 66); b.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 22, 26);
    b.Click += delegate { click(); }; p.Controls.Add(b); return b;
  }
  public static void Mark(Button b, bool on) { b.BackColor = on ? Red : Card; b.FlatAppearance.MouseOverBackColor = on ? Red : Color.FromArgb(70, 22, 26); }
}

static class Eq {
  public static readonly int[] Freq = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
  public static int[] Gain = new int[10];
  public static bool On = true, Bass, Bright, Voice;
  public static string Profile = "plano";
  static string StateFile { get { return Path.Combine(Config.DataDir, "eq-atual.ini"); } }
  static string Text(int[] g) { var s = new string[g.Length]; for (int i = 0; i < g.Length; i++) s[i] = g[i].ToString(); return string.Join(",", s); }
  public static bool Parse(string t, int[] g) {
    var p = t.Split(new char[] { ',' }); if (p.Length != 10) return false;
    var tmp = new int[10];
    for (int i = 0; i < 10; i++) { if (!int.TryParse(p[i].Trim(), out tmp[i])) return false; tmp[i] = Math.Max(-12, Math.Min(12, tmp[i])); }
    Array.Copy(tmp, g, 10); return true;
  }
  public static readonly string[,] Builtin = {
    {"plano", "0,0,0,0,0,0,0,0,0,0"},
    {"jogo", "-2,-1,0,-2,-1,0,3,5,3,1"},
    {"ambiente", "4,4,2,0,-1,0,1,3,3,2"},
    {"musica", "4,5,3,0,-1,0,1,2,3,3"},
    {"chamada", "-12,-9,-4,0,2,3,3,1,-3,-6"}
  };
  public static string Use(string name) {
    for (int i = 0; i < Builtin.GetLength(0); i++)
      if (Builtin[i, 0] == name) { Parse(Config.Get("perfil_" + name, Builtin[i, 1]), Gain); Profile = name; On = true; return Apply(); }
    return "Perfil não existe: " + name;
  }
  public static void Load() {
    if (!File.Exists(StateFile)) return;
    foreach (string l in File.ReadAllLines(StateFile)) {
      var p = l.Split(new char[] { '=' }); if (p.Length != 2) continue;
      if (p[0] == "ganhos") Parse(p[1], Gain); else if (p[0] == "perfil") Profile = p[1];
      else if (p[0] == "ligado") On = p[1] == "1"; else if (p[0] == "graves") Bass = p[1] == "1";
      else if (p[0] == "brilho") Bright = p[1] == "1"; else if (p[0] == "voz") Voice = p[1] == "1";
    }
  }
  static void Save() {
    File.WriteAllLines(StateFile, new string[] { "ganhos=" + Text(Gain), "perfil=" + Profile, "ligado=" + (On ? "1" : "0"), "graves=" + (Bass ? "1" : "0"), "brilho=" + (Bright ? "1" : "0"), "voz=" + (Voice ? "1" : "0") });
  }
  public static string Line() {
    int[] bass = { 4, 4, 2, 0, 0, 0, 0, 0, 0, 0 }, bright = { 0, 0, 0, 0, 0, 0, 0, 0, 3, 3 }, voice = { 0, 0, 0, 0, 0, 2, 3, 2, 0, 0 };
    var parts = new string[10]; int max = 0;
    for (int i = 0; i < 10; i++) {
      int v = Gain[i] + (Bass ? bass[i] : 0) + (Bright ? bright[i] : 0) + (Voice ? voice[i] : 0);
      max = Math.Max(max, v); parts[i] = Freq[i] + " " + v;
    }
    return "Preamp: " + (-max) + " dB\r\nGraphicEQ: " + string.Join("; ", parts);
  }
  public static string Apply() {
    try { Save(); } catch (Exception ex) { return "Erro ao salvar: " + ex.Message; }
    string dir = null;
    try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO")) if (k != null) dir = k.GetValue("ConfigPath") as string; } catch (Exception) {}
    if (dir == null) return "Para o equalizador, instale o Equalizer APO";
    try {
      string f = Path.Combine(dir, "config.txt"), bak = f + ".antes-do-zeus";
      if (File.Exists(f) && !File.Exists(bak)) File.Copy(f, bak);
      string dev = Config.Get("dispositivo", "H510-PRO").Split(new char[] { ';' })[0].Trim();
      File.WriteAllText(f, "Device: " + dev + "\r\n" + (On ? Line() : "Preamp: 0 dB") + "\r\n");
    } catch (Exception ex) { return "Erro no equalizador: " + ex.Message; }
    return On ? "Perfil " + Profile + " aplicado" : "Equalizador desligado";
  }
  public static void Export(string file) { File.WriteAllText(file, "zeus-eq=" + Text(Gain)); }
  public static bool Import(string file) {
    string t = File.ReadAllText(file).Trim();
    return t.StartsWith("zeus-eq=") && Parse(t.Substring(8), Gain);
  }
}

static class Tone {
  // Bipe de 0,7 s só no canal esquerdo, direito ou nos dois.
  public static void Play(bool left, bool right) {
    const int rate = 44100; int n = rate * 7 / 10;
    var ms = new MemoryStream(); var w = new BinaryWriter(ms);
    w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 4); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
    w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
    w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 4);
    for (int i = 0; i < n; i++) {
      double env = Math.Min(1.0, Math.Min(i, n - i) / 1000.0);
      short s = (short)(Math.Sin(2 * Math.PI * 440 * i / rate) * 7000 * env);
      w.Write(left ? s : (short)0); w.Write(right ? s : (short)0);
    }
    ms.Position = 0; new SoundPlayer(ms).Play();
  }
}

static class Actions {
  public static readonly string[,] List = {
    {"volume+", "Aumentar volume", "Ctrl+Alt+Shift+Up"},
    {"volume-", "Diminuir volume", "Ctrl+Alt+Shift+Down"},
    {"mudo", "Silenciar/ativar som", "Ctrl+Alt+Shift+S"},
    {"mic", "Silenciar/ativar microfone", "Ctrl+Alt+Shift+M"},
    {"padrao", "Usar o fone como padrão", "Ctrl+Alt+Shift+H"},
    {"jogo", "Modo jogo (passos)", "Ctrl+Alt+Shift+1"},
    {"musica", "Modo música", "Ctrl+Alt+Shift+2"},
    {"chamada", "Modo chamada", "Ctrl+Alt+Shift+3"},
    {"ambiente", "Modo jogo (ambiente)", "Ctrl+Alt+Shift+4"},
    {"plano", "Equalizador plano", "Ctrl+Alt+Shift+0"},
    {"status", "Ver conexão", "Ctrl+Alt+Shift+I"}
  };
  public static string Run(string a) {
    try {
      switch (a) {
        case "volume+": return Audio.Step(0.05f);
        case "volume-": return Audio.Step(-0.05f);
        case "mudo": return Audio.Toggle(Audio.Out);
        case "mic": return Audio.Toggle(Audio.Mic);
        case "padrao": return Audio.SetDefault();
        case "status": return Audio.Status();
        default: return Eq.Use(a);
      }
    } catch (Exception ex) { return "Erro: " + ex.Message; }
  }
}

class Tray : Form {
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
  NotifyIcon icon = new NotifyIcon();
  bool quitting;
  Panel[] pages = new Panel[5]; Button[] nav = new Button[5];
  Label status, dongle, volText, micText, preview, diagLast;
  Slider vol, mic; Button mute, micMute, eqOn, bass, bright, voice, autostart;
  Slider[] bands = new Slider[10]; Label[] bandText = new Label[10];
  Dictionary<string,Button> modes = new Dictionary<string,Button>();
  List<string> failed = new List<string>();

  public Tray() {
    Text = "Zeus Pro"; ClientSize = new Size(900, 620); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
    StartPosition = FormStartPosition.CenterScreen; BackColor = Theme.Back; ForeColor = Theme.Text; AutoScaleMode = AutoScaleMode.None;
    var side = new Panel { Location = new Point(0, 0), Size = new Size(210, 620), BackColor = Theme.Side }; Controls.Add(side);
    side.Controls.Add(new Panel { Location = new Point(0, 0), Size = new Size(210, 4), BackColor = Theme.Red });
    if (Res.Title != null) {
      var titlePic = new PictureBox { Location = new Point(14, 14), Size = new Size(182, 42), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent, Image = Res.Title };
      side.Controls.Add(titlePic);
    } else {
      Theme.Label(side, "ZEUS PRO", 18, 20, 20, Theme.Red, FontStyle.Bold);
    }
    if (Res.Product != null) {
      var pic = new PictureBox { Location = new Point(20, 62), Size = new Size(170, 92), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Card, Image = Res.Product };
      side.Controls.Add(pic);
      Theme.Label(side, "Redragon H510-PRO", 20, 156, 8, Theme.Dim, FontStyle.Regular);
    }
    dongle = Theme.Label(side, "Dongle: verificando", 20, 176, 9, Theme.Dim, FontStyle.Regular);
    string[] names = { "Geral", "Equalizador", "Modos", "Teste de som", "Atalhos" };
    for (int i = 0; i < 5; i++) {
      int n = i;
      nav[i] = Theme.Button(side, names[i], 14, 206 + i * 46, 182, 38, delegate { Page(n); });
      pages[i] = new Panel { Location = new Point(230, 16), Size = new Size(650, 550), BackColor = Theme.Back }; Controls.Add(pages[i]);
      Theme.Label(pages[i], names[i], 0, 0, 16, Theme.Text, FontStyle.Bold);
    }
    Theme.Label(side, "Feito por", 18, 516, 8.5f, Theme.Dim, FontStyle.Regular);
    Theme.Label(side, "Claude e SlimShady-Fan", 18, 534, 10, Theme.Red, FontStyle.Bold);
    Theme.Label(side, "Programa não oficial", 18, 558, 8, Theme.Dim, FontStyle.Regular);
    status = Theme.Label(this, "", 230, 526, 9.5f, Theme.Dim, FontStyle.Regular);
    General(pages[0]); Equalizer(pages[1]); Modes(pages[2]); Test(pages[3]); Keys_(pages[4]);
    Page(0);

    var menu = new ContextMenuStrip();
    menu.Items.Add("Abrir", null, delegate { Open(); });
    foreach (string a in new string[] { "mudo", "mic", "jogo", "musica", "chamada", "plano" }) {
      string act = a; menu.Items.Add(NameOf(a), null, delegate { Say(Actions.Run(act)); Sync(); });
    }
    menu.Items.Add("Sair", null, delegate { quitting = true; Close(); });
    Icon = Res.AppIcon; icon.Icon = Res.AppIcon; icon.Text = "Zeus Pro"; icon.ContextMenuStrip = menu; icon.Visible = true;
    icon.DoubleClick += delegate { Open(); };

    var timer = new System.Windows.Forms.Timer { Interval = 2000 };
    timer.Tick += delegate { Sync(); }; timer.Start(); Sync();
    if (failed.Count > 0) Say("Atalhos já em uso: " + string.Join(", ", failed.ToArray()));
  }
  static string NameOf(string a) { for (int i = 0; i < Actions.List.GetLength(0); i++) if (Actions.List[i, 0] == a) return Actions.List[i, 1]; return a; }
  void Page(int n) { for (int i = 0; i < 5; i++) { pages[i].Visible = i == n; Theme.Mark(nav[i], i == n); } }

  Panel Card(Control p, int x, int y, int w, int h) { var c = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = Theme.Card }; p.Controls.Add(c); return c; }

  void General(Panel p) {
    var c = Card(p, 0, 44, 650, 120);
    Theme.Label(c, "Volume do fone", 18, 14, 11, Theme.Text, FontStyle.Bold);
    volText = Theme.Label(c, "--", 580, 14, 11, Theme.Red, FontStyle.Bold);
    vol = new Slider { Location = new Point(14, 46), Size = new Size(620, 24) }; c.Controls.Add(vol);
    vol.Changed += delegate { volText.Text = vol.Value.ToString(); Try(delegate { Audio.SetVolume(Audio.Out, vol.Value / 100f); }); };
    mute = Theme.Button(c, "Silenciar som", 18, 78, 160, 30, delegate { Say(Actions.Run("mudo")); Sync(); });
    var m = Card(p, 0, 176, 650, 120);
    Theme.Label(m, "Microfone", 18, 14, 11, Theme.Text, FontStyle.Bold);
    micText = Theme.Label(m, "--", 580, 14, 11, Theme.Red, FontStyle.Bold);
    mic = new Slider { Location = new Point(14, 46), Size = new Size(620, 24) }; m.Controls.Add(mic);
    mic.Changed += delegate { micText.Text = mic.Value.ToString(); Try(delegate { Audio.SetVolume(Audio.Mic, mic.Value / 100f); }); };
    micMute = Theme.Button(m, "Silenciar microfone", 18, 78, 160, 30, delegate { Say(Actions.Run("mic")); Sync(); });
    var o = Card(p, 0, 308, 650, 100);
    Theme.Label(o, "Ajustes", 18, 14, 11, Theme.Text, FontStyle.Bold);
    Theme.Button(o, "Usar o fone como padrão", 18, 46, 200, 34, delegate { Say(Actions.Run("padrao")); });
    Theme.Button(o, "Som do Windows", 230, 46, 160, 34, delegate { Try(delegate { Process.Start("mmsys.cpl"); }); });
    autostart = Theme.Button(o, "Iniciar com o Windows", 402, 46, 200, 34, ToggleStart);
    Theme.Mark(autostart, StartsWithWindows());
    var diag = Card(p, 0, 416, 650, 134);
    Theme.Label(diag, "Diagnóstico do dongle (sinal/bateria ainda não decifrados)", 18, 14, 11, Theme.Text, FontStyle.Bold);
    diagLast = Theme.Label(diag, "Último pacote: --", 18, 44, 9, Theme.Dim, FontStyle.Regular);
    diagLast.MaximumSize = new Size(610, 0);
    Theme.Label(diag, "O log também guarda as respostas de \"feature[id]\"/\"input[id]\" (consulta\npadrão do HID). Mude as condições do fone e me mande o log de cada teste.", 18, 64, 8.5f, Theme.Dim, FontStyle.Regular);
    Theme.Button(diag, "Abrir pasta do log", 18, 98, 160, 30, delegate { Try(delegate { Process.Start("explorer.exe", Config.DataDir); }); });
  }

  void Equalizer(Panel p) {
    eqOn = Theme.Button(p, "Ligado", 530, 2, 120, 30, delegate { Eq.On = !Eq.On; Changed(Eq.Apply()); });
    var c = Card(p, 0, 44, 650, 270);
    for (int i = 0; i < 10; i++) {
      int n = i;
      bandText[i] = Theme.Label(c, "0", 24 + i * 62, 10, 9, Theme.Red, FontStyle.Bold);
      var s = new Slider { Location = new Point(20 + i * 62, 32), Size = new Size(30, 200), Min = -12, Max = 12, Vertical = true }; bands[i] = s; c.Controls.Add(s);
      s.Changed += delegate { Eq.Gain[n] = s.Value; bandText[n].Text = s.Value.ToString(); Eq.Profile = "personalizado"; };
      s.Released += delegate { Changed(Eq.Apply()); };
      int f = Eq.Freq[i]; Theme.Label(c, f < 1000 ? f + " Hz" : (f / 1000) + " kHz", 16 + i * 62, 240, 8, Theme.Dim, FontStyle.Regular);
    }
    Theme.Label(p, "Reforços", 0, 328, 11, Theme.Text, FontStyle.Bold);
    bass = Theme.Button(p, "Graves", 0, 356, 150, 34, delegate { Eq.Bass = !Eq.Bass; Changed(Eq.Apply()); });
    bright = Theme.Button(p, "Brilho", 160, 356, 150, 34, delegate { Eq.Bright = !Eq.Bright; Changed(Eq.Apply()); });
    voice = Theme.Button(p, "Clareza de voz", 320, 356, 150, 34, delegate { Eq.Voice = !Eq.Voice; Changed(Eq.Apply()); });
    Theme.Label(p, "Meus perfis", 0, 404, 11, Theme.Text, FontStyle.Bold);
    Theme.Button(p, "Salvar em arquivo", 0, 432, 150, 34, Export);
    Theme.Button(p, "Abrir arquivo", 160, 432, 150, 34, Import);
    Theme.Button(p, "Zerar", 320, 432, 150, 34, delegate { Changed(Actions.Run("plano")); });
  }
  void Export() {
    using (var d = new SaveFileDialog { Filter = "Perfil Zeus (*.zeuseq)|*.zeuseq", FileName = "meu-perfil.zeuseq" })
      if (d.ShowDialog(this) == DialogResult.OK) Try(delegate { Eq.Export(d.FileName); Say("Perfil salvo"); });
  }
  void Import() {
    using (var d = new OpenFileDialog { Filter = "Perfil Zeus (*.zeuseq)|*.zeuseq" })
      if (d.ShowDialog(this) == DialogResult.OK) Try(delegate {
        if (!Eq.Import(d.FileName)) { Say("Arquivo de perfil inválido"); return; }
        Eq.Profile = Path.GetFileNameWithoutExtension(d.FileName); Eq.On = true; Changed(Eq.Apply());
      });
  }

  void Modes(Panel p) {
    string[,] m = { {"jogo", "JOGO\nPassos", "Realça agudos médios, onde ficam passos e recargas."}, {"ambiente", "JOGO\nAmbiente", "Mais graves e agudos para explosões e cenário."}, {"musica", "MÚSICA", "Graves e agudos mais presentes."}, {"chamada", "CHAMADA", "Corta graves e destaca a voz."} };
    for (int i = 0; i < 4; i++) {
      string key = m[i, 0];
      var b = Theme.Button(p, m[i, 1], (i % 2) * 330, 44 + (i / 2) * 190, 320, 130, delegate { Changed(Actions.Run(key)); });
      b.Font = Theme.F(15, FontStyle.Bold); modes[key] = b;
      var l = Theme.Label(p, m[i, 2], (i % 2) * 330, 180 + (i / 2) * 190, 9, Theme.Dim, FontStyle.Regular); l.MaximumSize = new Size(320, 0);
    }
  }

  void Test(Panel p) {
    Theme.Label(p, "Toque um bipe para conferir os lados do fone.", 0, 44, 10, Theme.Dim, FontStyle.Regular);
    Theme.Button(p, "Esquerdo", 0, 90, 200, 120, delegate { Try(delegate { Tone.Play(true, false); }); });
    Theme.Button(p, "Os dois", 225, 90, 200, 120, delegate { Try(delegate { Tone.Play(true, true); }); });
    Theme.Button(p, "Direito", 450, 90, 200, 120, delegate { Try(delegate { Tone.Play(false, true); }); });
    Theme.Label(p, "O 7.1 é ligado pelo botão do próprio fone.", 0, 240, 10, Theme.Dim, FontStyle.Regular);
    Theme.Label(p, "O bipe sai no dispositivo padrão do Windows.", 0, 266, 10, Theme.Dim, FontStyle.Regular);
  }

  void Keys_(Panel p) {
    for (int i = 0; i < Actions.List.GetLength(0); i++) {
      string key = Config.Get("atalho_" + Actions.List[i, 0], Actions.List[i, 2]);
      var c = Card(p, 0, 40 + i * 37, 650, 32);
      Theme.Label(c, Actions.List[i, 1], 12, 7, 9.5f, Theme.Text, FontStyle.Regular);
      Theme.Label(c, key.Length > 0 ? key : "desativado", 420, 7, 9.5f, Theme.Red, FontStyle.Bold);
      if (key.Length > 0 && !Register(i, key)) failed.Add(key);
    }
    Theme.Label(p, "Para trocar, edite o zeus.ini e reabra o programa.", 0, 456, 9, Theme.Dim, FontStyle.Regular);
  }

  const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
  bool StartsWithWindows() {
    try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("ZeusPro") != null; } catch (Exception) { return false; }
  }
  void ToggleStart() {
    Try(delegate {
      bool on = StartsWithWindows();
      using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) {
        if (on) k.DeleteValue("ZeusPro", false); else k.SetValue("ZeusPro", "\"" + Application.ExecutablePath + "\"");
      }
      Theme.Mark(autostart, !on); Say(!on ? "Vai iniciar com o Windows" : "Não inicia mais com o Windows");
    });
  }

  void Try(Action a) { try { a(); } catch (Exception ex) { Say("Erro: " + ex.Message); } }
  void Changed(string msg) { Say(msg); Sync(); }
  void Sync() {
    for (int i = 0; i < 10; i++) if (!bands[i].Dragging) { bands[i].Value = Eq.Gain[i]; bandText[i].Text = Eq.Gain[i].ToString(); }
    eqOn.Text = Eq.On ? "Ligado" : "Desligado"; Theme.Mark(eqOn, Eq.On);
    Theme.Mark(bass, Eq.Bass); Theme.Mark(bright, Eq.Bright); Theme.Mark(voice, Eq.Voice);
    foreach (var kv in modes) Theme.Mark(kv.Value, Eq.On && kv.Key == Eq.Profile);
    try {
      string s = Dongle.Check().Split(new char[] { '\n' })[0];
      dongle.Text = s; dongle.ForeColor = s.Contains("conectado") ? Color.LimeGreen : Theme.Dim;
      if (diagLast != null) diagLast.Text = "Último pacote (" + Dongle.PacketCount + "): " + Dongle.Last;
    } catch (Exception) { dongle.Text = "Dongle: erro na leitura"; }
    try { SyncAudio(Audio.Out, vol, volText, mute, "som"); SyncAudio(Audio.Mic, mic, micText, micMute, "microfone"); }
    catch (Exception) { volText.Text = micText.Text = "--"; }
  }
  void SyncAudio(int flow, Slider s, Label text, Button b, string name) {
    float v; bool muted;
    if (!Audio.Get(flow, out v, out muted)) { text.Text = "--"; return; }
    if (!s.Dragging) { s.Value = (int)Math.Round(v * 100); text.Text = s.Value.ToString(); }
    b.Text = muted ? "Ativar " + name : "Silenciar " + name; Theme.Mark(b, muted);
  }

  bool Register(int id, string text) {
    uint mod = 0; Keys key = Keys.None;
    foreach (string p in text.Split(new char[] { '+' })) {
      string s = p.Trim();
      if (s.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) mod |= 2;
      else if (s.Equals("Alt", StringComparison.OrdinalIgnoreCase)) mod |= 1;
      else if (s.Equals("Shift", StringComparison.OrdinalIgnoreCase)) mod |= 4;
      else if (s.Equals("Win", StringComparison.OrdinalIgnoreCase)) mod |= 8;
      else {
        if (s.Length == 1 && char.IsDigit(s[0])) s = "D" + s;
        try { key = (Keys)Enum.Parse(typeof(Keys), s, true); } catch (ArgumentException) { return false; }
      }
    }
    try { return key != Keys.None && RegisterHotKey(Handle, id, mod, (uint)key); } catch (EntryPointNotFoundException) { return false; }
  }
  void Say(string msg) { status.Text = msg; if (!Visible && IsHandleCreated) icon.ShowBalloonTip(1500, "Zeus Pro", msg, ToolTipIcon.None); }
  void Open() { Show(); WindowState = FormWindowState.Normal; Activate(); }
  protected override void OnFormClosing(FormClosingEventArgs e) {
    if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
    base.OnFormClosing(e);
  }
  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x0312) { Say(Actions.Run(Actions.List[m.WParam.ToInt32(), 0])); Sync(); }
    base.WndProc(ref m);
  }
  protected override void OnFormClosed(FormClosedEventArgs e) {
    try { for (int i = 0; i < Actions.List.GetLength(0); i++) UnregisterHotKey(Handle, i); } catch (EntryPointNotFoundException) {}
    icon.Visible = false; base.OnFormClosed(e); Application.Exit();
  }

  [STAThread] static void Main(string[] args) {
    Config.Load();
    try { Eq.Load(); } catch (IOException) {}
    if (args.Length > 0) { Actions.Run(args[0].ToLowerInvariant()); return; }
    bool first;
    using (var mutex = new Mutex(true, "ZeusProJanela", out first)) {
      if (!first) { MessageBox.Show("O Zeus Pro já está aberto. Procure o ícone perto do relógio (seta ^).", "Zeus Pro"); return; }
      Application.EnableVisualStyles();
      try {
        var f = new Tray(); f.Show();
        Application.Run();
      } catch (Exception ex) { MessageBox.Show(ex.ToString(), "Zeus Pro - erro"); }
    }
  }
}
