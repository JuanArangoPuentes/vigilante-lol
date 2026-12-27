using System; using System.Diagnostics; using System.IO; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms;

/// Programa de mentira: hace de aplicacion de fondo, de ventana, de app en la bandeja o de juego.
class Falso : Form
{
    static string modo;
    static string Nota { get { return Application.ExecutablePath + ".guardado"; } }
    static readonly bool lejos = Environment.GetEnvironmentVariable("PANAS_LEJOS") != null;         // en el equipo de una persona: fuera de la pantalla y sin quitarle el teclado
    protected override bool ShowWithoutActivation { get { return lejos; } }

    [STAThread] static void Main(string[] a)
    {
        modo = a.Length > 0 ? a[0] : "fondo";
        if (modo == "fondo") { Thread.Sleep(900000); return; }
        Falso f = new Falso();
        f.Text = "Ventana de prueba"; f.StartPosition = FormStartPosition.Manual; f.Left = lejos ? -5000 : -1; f.Top = 0; f.Width = 200; f.Height = 100; f.ShowInTaskbar = false;
        if (modo == "terca") f.FormClosing += delegate(object o, FormClosingEventArgs e) { e.Cancel = true; };
        if (modo == "bandeja" || modo == "noquiere") { IntPtr h = f.Handle; Application.Run(); GC.KeepAlive(h); return; }   // ventana que no se ve
        if (modo == "asoma")            // de fondo, y con ventana mientras exista un archivo al lado
        {
            IntPtr h = f.Handle; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 200;
            t.Tick += delegate { f.Visible = File.Exists(Application.ExecutablePath + ".asoma"); }; t.Start(); Application.Run(); GC.KeepAlive(h); return;
        }
        if (modo == "dibuja") { f.Shown += delegate { Thread t = new Thread(delegate() { f.Dibujar(); }); t.IsBackground = true; h2 = f.Handle; t.Start(); }; }
        Application.Run(f);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x11 && modo == "noquiere") { m.Result = IntPtr.Zero; return; }        // "¿puedo cerrarte?" -> no
        if (m.Msg == 0x16 && modo == "bandeja" && m.WParam != IntPtr.Zero) { File.WriteAllText(Nota, "ok"); Application.Exit(); return; }
        base.WndProc(ref m);
    }

    // --- juego de mentira: entrega unas 60 imagenes por segundo con DirectX 11, sin tarjeta grafica ---
    static IntPtr h2;
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    struct CADENA
    {
        [FieldOffset(0)] public int Ancho; [FieldOffset(4)] public int Alto; [FieldOffset(8)] public int Hz; [FieldOffset(12)] public int HzDiv; [FieldOffset(16)] public int Formato;
        [FieldOffset(28)] public int Muestras; [FieldOffset(36)] public int Uso; [FieldOffset(40)] public int Buferes; [FieldOffset(48)] public IntPtr Ventana; [FieldOffset(56)] public int EnVentana;
    }
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDeviceAndSwapChain(IntPtr adaptador, int tipo, IntPtr software, int opciones, IntPtr niveles, int n, int sdk, ref CADENA c, out IntPtr cadena, out IntPtr equipo, out int nivel, out IntPtr contexto);
    delegate int Entregar(IntPtr yo, int espera, int opciones);

    static byte[] peso;
    void Dibujar()
    {
        peso = new byte[150 << 20]; for (int i = 0; i < peso.Length; i += 4096) peso[i] = 1;        // pesa como un juego
        CADENA c = new CADENA();
        c.Ancho = 200; c.Alto = 100; c.Hz = 60; c.HzDiv = 1; c.Formato = 28; c.Muestras = 1; c.Uso = 0x20; c.Buferes = 1; c.Ventana = h2; c.EnVentana = 1;
        IntPtr cadena, equipo, contexto; int nivel;
        int r = D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 5, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref c, out cadena, out equipo, out nivel, out contexto);
        if (r < 0) { File.WriteAllText(Nota, "D3D " + r.ToString("X")); return; }
        Entregar f = (Entregar)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(cadena), 8 * IntPtr.Size), typeof(Entregar));
        Stopwatch s = Stopwatch.StartNew();
        for (long i = 1; ; i++) { f(cadena, 0, 0); while (s.ElapsedMilliseconds < i * 1000 / 60) Thread.Sleep(1); }
    }
}