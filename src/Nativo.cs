using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace VigilanteLoL
{
    /// <summary>Llamadas a Windows. Nada de aqui lee ni escribe la memoria de otro proceso.</summary>
    static class Nativo
    {
        public const uint CONSULTAR = 0x1000;       // PROCESS_QUERY_LIMITED_INFORMATION
        public const uint TERMINAR = 0x0001;
        public const uint AJUSTAR = 0x0200;         // PROCESS_SET_INFORMATION
        public const uint CUOTA = 0x0100;           // PROCESS_SET_QUOTA

        [DllImport("ntdll.dll")]
        public static extern int NtQuerySystemInformation(int clase, IntPtr datos, int largo, out int necesario);
        [DllImport("ntdll.dll")]
        public static extern int NtSetInformationProcess(IntPtr proceso, int clase, ref int valor, int largo);
        [DllImport("ntdll.dll")]
        public static extern int NtSetInformationThread(IntPtr hilo, int clase, ref int valor, int largo);
        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint acceso, bool heredar, int pid);
        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool TerminateProcess(IntPtr h, uint codigo);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessTimes(IntPtr h, out long creado, out long fin, out long nucleo, out long usuario);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr h, int opciones, StringBuilder ruta, ref int largo);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetPriorityClass(IntPtr h, uint clase);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetProcessInformation(IntPtr h, int clase, ref AHORRO datos, int largo);
        [DllImport("psapi.dll", SetLastError = true)]
        public static extern bool EmptyWorkingSet(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GlobalMemoryStatusEx(ref MEMORIA m);
        public const int AL_ENCENDER = 4;           // MOVEFILE_DELAY_UNTIL_REBOOT; sin destino, borra
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool MoveFileEx(string de, string a, int como);

        [StructLayout(LayoutKind.Sequential)]
        public struct AHORRO { public uint Version; public uint Control; public uint Estado; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORIA
        {
            public uint Largo, Carga;
            public ulong Total, Libre, TotalPagina, LibrePagina, TotalVirtual, LibreVirtual, Extendida;
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        public static extern int SHLoadIndirectString(string origen, StringBuilder texto, int largo, IntPtr reservado);

        // --- ventanas ---
        public delegate bool CadaVentana(IntPtr v, IntPtr dato);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(CadaVentana f, IntPtr dato);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr v, out int pid);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        /// <summary>El proceso de la ventana que esta delante. Cero mientras se cambia de una a otra.</summary>
        public static int Delante() { IntPtr v = GetForegroundWindow(); int pid = 0; if (v != IntPtr.Zero) GetWindowThreadProcessId(v, out pid); return pid; }
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr v);
        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr v, StringBuilder t, int largo);
        public static string Titulo(IntPtr v) { StringBuilder b = new StringBuilder(200); GetWindowText(v, b, b.Capacity); return b.ToString(); }
        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr v, int indice);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr v, uint mensaje, IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeout(IntPtr v, uint mensaje, IntPtr w, IntPtr l, uint modo, uint espera, out IntPtr respuesta);
        [DllImport("user32.dll")]
        public static extern bool IsHungAppWindow(IntPtr v);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string nombre);
        [DllImport("user32.dll")]
        public static extern bool ChangeWindowMessageFilter(uint mensaje, uint accion);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr v, string tema, string lista);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr v, int atributo, out int valor, int largo);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr v, int atributo, ref int valor, int largo);

        // --- la contraseña ---
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        public static extern int BCryptOpenAlgorithmProvider(out IntPtr con, string cual, string quien, int marcas);
        [DllImport("bcrypt.dll")]
        public static extern int BCryptDeriveKeyPBKDF2(IntPtr con, byte[] clave, int largo, byte[] sal, int largoSal, long vueltas, byte[] sale, int largoSale, int marcas);
        [DllImport("bcrypt.dll")]
        public static extern int BCryptCloseAlgorithmProvider(IntPtr con, int marcas);

        // --- energia ---
        [DllImport("powrprof.dll")]
        public static extern uint PowerGetActiveScheme(IntPtr raiz, out IntPtr plan);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plan);
        [DllImport("powrprof.dll")]
        public static extern uint PowerGetActualOverlayScheme(out Guid modo);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetActiveOverlayScheme(Guid modo);
        // Windows 11: el modo de cada fuente (enchufado o con bateria) por separado, sin depender de cual haya ahora.
        [DllImport("powrprof.dll")]
        public static extern uint PowerGetUserConfiguredACPowerMode(out Guid modo);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetUserConfiguredACPowerMode(ref Guid modo);
        [DllImport("powrprof.dll")]
        public static extern uint PowerGetUserConfiguredDCPowerMode(out Guid modo);
        [DllImport("powrprof.dll")]
        public static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid modo);
        // Resolucion de la pantalla. Solo los campos que hacen falta van rellenos; el resto se lee del modo actual.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MODO
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Dispositivo;
            public ushort Version, Driver, Tamano, Extra;
            public uint Campos;
            public int X, Y;
            public uint Orientacion, SalidaFija;
            public short Color, Duplex, ResolucionY, Fuentes, Juntar;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Formulario;
            public ushort Puntos;
            public uint Bits, Ancho, Alto, Banderas, Hercios;
            public uint Icm, Intento, Medio, Trama, R1, R2, PanAncho, PanAlto;
        }
        public const uint ANCHO_ALTO = 0x80000 | 0x100000;
        public const int MODO_ACTUAL = -1;
        public const uint PROBAR = 2, TEMPORAL = 4;             // temporal: no se guarda en el registro de Windows

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplaySettings(string dispositivo, int cual, ref MODO m);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettings(ref MODO m, uint banderas);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsW")]
        public static extern int ChangeDisplaySettings(IntPtr nada, uint banderas);

        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int estado);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint que, uint n, out bool v, uint como);
        /// <summary>false si en Windows se quitaron las animaciones (Accesibilidad > Efectos visuales).</summary>
        public static bool Animaciones { get { bool si; return !SystemParametersInfo(0x1042, 0, out si, 0) || si; } }

        /// <summary>Hay un juego, un video o una presentacion a pantalla completa, sea cual sea.</summary>
        public static bool PantallaCompleta() { int e; return SHQueryUserNotificationState(out e) == 0 && e >= 2 && e <= 4; }
        [DllImport("kernel32.dll")]
        public static extern IntPtr LocalFree(IntPtr p);

        // --- lectura sin cache, para medir el disco de verdad ---
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string ruta, uint acceso, uint compartir,
            IntPtr seguridad, uint modo, uint opciones, IntPtr plantilla);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(Microsoft.Win32.SafeHandles.SafeFileHandle h, IntPtr datos, int cuanto, out int leido, IntPtr solapado);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetFilePointerEx(Microsoft.Win32.SafeHandles.SafeFileHandle h, long donde, out long nuevo, uint desde);
        [DllImport("kernel32.dll")]
        public static extern ulong GetTickCount64();
        [DllImport("kernel32.dll")]
        public static extern IntPtr VirtualAlloc(IntPtr donde, UIntPtr cuanto, uint tipo, uint proteccion);
        [DllImport("kernel32.dll")]
        public static extern bool VirtualFree(IntPtr donde, UIntPtr cuanto, uint tipo);

        // --- contadores de rendimiento, siempre en ingles aunque Windows este en otro idioma ---
        [StructLayout(LayoutKind.Explicit, Size = 16)]
        public struct VALOR { [FieldOffset(0)] public uint Estado; [FieldOffset(8)] public double Numero; }
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhOpenQuery(string origen, IntPtr dato, out IntPtr consulta);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhAddEnglishCounter(IntPtr consulta, string ruta, IntPtr dato, out IntPtr contador);
        [DllImport("pdh.dll")]
        public static extern uint PdhCollectQueryData(IntPtr consulta);
        [DllImport("pdh.dll")]
        public static extern uint PdhGetFormattedCounterValue(IntPtr contador, uint formato, IntPtr tipo, out VALOR valor);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
        public static extern uint PdhGetFormattedCounterArray(IntPtr contador, uint formato, ref int largo, ref int cuantos, IntPtr datos);
        [DllImport("pdh.dll")]
        public static extern uint PdhCloseQuery(IntPtr consulta);

        public static MEMORIA Memoria()
        {
            MEMORIA m = new MEMORIA();
            m.Largo = (uint)Marshal.SizeOf(typeof(MEMORIA));
            GlobalMemoryStatusEx(ref m);
            return m;
        }
    }

    /// <summary>Un proceso visto en una foto del sistema.</summary>
    class Proc
    {
        public int Pid, Padre, Sesion, Base;      // Base: prioridad (8 normal, 10 sobre lo normal, 13 alta)
        public string Nombre = "";
        public long Creado, Cpu, Memoria, Disco;
        public uint Fallos;             // lecturas de disco por falta de RAM
        string ruta; bool rutaVista;
        static readonly Dictionary<KeyValuePair<int, long>, string> rutas = new Dictionary<KeyValuePair<int, long>, string>();

        /// <summary>Ruta del .exe. Pide solo el permiso minimo de consulta.</summary>
        public string Ruta
        {
            get
            {
                if (rutaVista) return ruta;
                rutaVista = true;
                KeyValuePair<int, long> yo = new KeyValuePair<int, long>(Pid, Creado);
                lock (rutas) if (rutas.TryGetValue(yo, out ruta)) return ruta;
                IntPtr h = Abrir(Nativo.CONSULTAR);
                if (h == IntPtr.Zero) return null;
                try
                {
                    StringBuilder b = new StringBuilder(1024);
                    int n = b.Capacity;
                    if (Nativo.QueryFullProcessImageName(h, 0, b, ref n)) ruta = b.ToString();
                }
                finally { Nativo.CloseHandle(h); }
                lock (rutas) { if (rutas.Count > 3000) rutas.Clear(); rutas[yo] = ruta; }
                return ruta;
            }
        }

        /// <summary>
        /// Abre el proceso y comprueba que sigue siendo EL MISMO (misma hora de creacion). Windows
        /// reutiliza los numeros de proceso: sin esto se podria actuar sobre otro programa.
        /// </summary>
        public IntPtr Abrir(uint acceso)
        {
            IntPtr h = Nativo.OpenProcess(acceso | Nativo.CONSULTAR, false, Pid);
            if (h == IntPtr.Zero) return h;
            long c, f, k, u;
            if (Nativo.GetProcessTimes(h, out c, out f, out k, out u) && c == Creado) return h;
            Nativo.CloseHandle(h);
            return IntPtr.Zero;
        }
    }

    static class Foto
    {
        /// <summary>
        /// Lista todos los procesos con una sola llamada y sin abrir ninguno, ni siquiera el juego
        /// o el antitrampas.
        /// </summary>
        public static List<Proc> Tomar()
        {
            List<Proc> lista = new List<Proc>();
            int largo = 1 << 20, hace;
            IntPtr b = Marshal.AllocHGlobal(largo);
            try
            {
                int r;
                while ((r = Nativo.NtQuerySystemInformation(5, b, largo, out hace)) == unchecked((int)0xC0000004))
                {
                    Marshal.FreeHGlobal(b);
                    b = IntPtr.Zero;
                    largo = Math.Max(hace, largo) + (1 << 18);
                    b = Marshal.AllocHGlobal(largo);
                }
                if (r != 0) return lista;
                long p = b.ToInt64();
                while (true)
                {
                    IntPtr e = new IntPtr(p);
                    Proc x = new Proc();
                    x.Fallos = (uint)Marshal.ReadInt32(e, 0x10);
                    x.Creado = Marshal.ReadInt64(e, 0x20);
                    x.Cpu = Marshal.ReadInt64(e, 0x28) + Marshal.ReadInt64(e, 0x30);
                    int letras = (ushort)Marshal.ReadInt16(e, 0x38) / 2;
                    IntPtr t = Marshal.ReadIntPtr(e, 0x40);
                    if (t != IntPtr.Zero && letras > 0) x.Nombre = Marshal.PtrToStringUni(t, letras);
                    if (x.Nombre.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) x.Nombre = x.Nombre.Substring(0, x.Nombre.Length - 4);
                    x.Base = Marshal.ReadInt32(e, 0x48);
                    x.Pid = (int)Marshal.ReadInt64(e, 0x50);
                    x.Padre = (int)Marshal.ReadInt64(e, 0x58);
                    x.Sesion = Marshal.ReadInt32(e, 0x64);
                    x.Memoria = Marshal.ReadInt64(e, 0x90);
                    x.Disco = Marshal.ReadInt64(e, 0xE8) + Marshal.ReadInt64(e, 0xF0);
                    if (x.Pid > 0) lista.Add(x);
                    int salto = Marshal.ReadInt32(e, 0);
                    if (salto == 0) break;
                    p += salto;
                }
            }
            finally { if (b != IntPtr.Zero) Marshal.FreeHGlobal(b); }
            return lista;
        }

        /// <summary>Solo en la sesion de Windows de este usuario: otra cuenta abierta puede estar jugando.</summary>
        public static Proc Buscar(List<Proc> foto, string nombre)
        {
            return foto.Find(delegate(Proc p) { return p.Sesion == Reglas.MiSesion && p.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>
        /// true si el programa tiene alguna ventana, aunque este en otro escritorio virtual. Se usa
        /// antes de forzar un cierre: con una ventana abierta podria haber algo sin guardar.
        /// </summary>
        public static bool TieneVentana(App a)
        {
            Dictionary<int, List<IntPtr>> v = Ventanas(true);
            foreach (Proc p in a.Procesos)
                if (v.ContainsKey(p.Pid)) return true;
            return false;
        }

        /// <summary>Todas las ventanas de un proceso, tambien las que no se ven: por ahi recibe los avisos.</summary>
        public static List<IntPtr> Escondidas(int proceso)
        {
            List<IntPtr> l = new List<IntPtr>();
            Nativo.EnumWindows(delegate(IntPtr v, IntPtr dato)
            {
                int pid;
                Nativo.GetWindowThreadProcessId(v, out pid);
                if (pid == proceso) l.Add(v);
                return true;
            }, IntPtr.Zero);
            return l;
        }

        /// <summary>Ventanas de verdad (visibles y con titulo) agrupadas por proceso.</summary>
        public static Dictionary<int, List<IntPtr>> Ventanas(bool otrosEscritorios)
        {
            Dictionary<int, List<IntPtr>> d = new Dictionary<int, List<IntPtr>>();
            Nativo.EnumWindows(delegate(IntPtr v, IntPtr dato)
            {
                if (!Nativo.IsWindowVisible(v) || Nativo.GetWindowTextLength(v) == 0) return true;
                if ((Nativo.GetWindowLong(v, -20) & 0x80) != 0) return true;           // ventanita de herramienta
                int oculta;
                if (Nativo.DwmGetWindowAttribute(v, 14, out oculta, 4) == 0 && oculta != 0 && !(otrosEscritorios && oculta == 2)) return true;
                int pid;
                Nativo.GetWindowThreadProcessId(v, out pid);
                // Las apps de la Tienda viven dentro del marco de otro proceso.
                IntPtr dentro = Nativo.FindWindowEx(v, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                if (dentro != IntPtr.Zero) Nativo.GetWindowThreadProcessId(dentro, out pid);
                List<IntPtr> l;
                if (!d.TryGetValue(pid, out l)) d[pid] = l = new List<IntPtr>();
                l.Add(v);
                return true;
            }, IntPtr.Zero);
            return d;
        }
    }

    /// <summary>Medidor barato de CPU, memoria, disco, grafica y limites por calor o energia.</summary>
    class Medidor : IDisposable
    {
        IntPtr consulta, cpu, limite, lee, reposo, grafica, rinde;

        public double Cpu, Limite = 100, Lecturas, DiscoOcupado, Grafica, Rendimiento = 100;

        /// <summary>
        /// Trabaja por debajo de su velocidad base: calor o falta de energia. El limite que declara el
        /// fabricante no sirve solo, porque muchos portatiles lo llevan puesto siempre y van bien.
        /// </summary>
        public bool Frenado { get { return Cpu > 40 && Rendimiento > 0 && Rendimiento < 80; } }

        public Medidor()
        {
            if (Nativo.PdhOpenQuery(null, IntPtr.Zero, out consulta) != 0) { consulta = IntPtr.Zero; return; }
            cpu = Contador(@"\Processor Information(_Total)\% Processor Time");
            limite = Contador(@"\Processor Information(_Total)\% Performance Limit");
            rinde = Contador(@"\Processor Information(_Total)\% Processor Performance");
            lee = Contador(@"\Memory\Pages Input/sec");
            reposo = Contador(@"\PhysicalDisk(*)\% Idle Time");
            grafica = Contador(@"\GPU Engine(*engtype_3D)\Utilization Percentage");
            Nativo.PdhCollectQueryData(consulta);
        }

        IntPtr Contador(string ruta)
        {
            IntPtr c;
            return Nativo.PdhAddEnglishCounter(consulta, ruta, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero;
        }

        static double Valor(IntPtr c, double siFalla)
        {
            Nativo.VALOR v;
            if (c == IntPtr.Zero || Nativo.PdhGetFormattedCounterValue(c, 0x8200, IntPtr.Zero, out v) != 0 || v.Estado > 1) return siFalla;
            return v.Numero;
        }

        /// <param name="pid">Proceso del juego, para saber cuanta grafica usa. 0 = ninguno, -1 = todos.</param>
        public void Medir(int pid)
        {
            if (consulta == IntPtr.Zero || Nativo.PdhCollectQueryData(consulta) != 0) return;
            Cpu = Math.Min(100, Valor(cpu, 0));
            Limite = Valor(limite, 100);
            if (Limite <= 0) Limite = 100;
            Rendimiento = Valor(rinde, 100);
            Lecturas = Valor(lee, 0);
            double libre = 100;                                  // el disco mas ocupado: la media de todos lo esconderia
            Cada(reposo, delegate(string n, double v) { if (n != "_Total" && v < libre) libre = v; });
            DiscoOcupado = Math.Max(0, 100 - libre);
            Grafica = pid == 0 ? 0 : UsoGrafica(pid < 0 ? "pid_" : "pid_" + pid + "_");
        }

        double UsoGrafica(string prefijo)
        {
            double suma = 0;
            Cada(grafica, delegate(string n, double v) { if (n.StartsWith(prefijo, StringComparison.Ordinal)) suma += v; });
            return Math.Min(100, suma);
        }

        /// <summary>Recorre un contador que tiene un valor por disco, por motor grafico...</summary>
        static void Cada(IntPtr contador, Action<string, double> f)
        {
            if (contador == IntPtr.Zero) return;
            int largo = 0, n = 0;
            if (Nativo.PdhGetFormattedCounterArray(contador, 0x8200, ref largo, ref n, IntPtr.Zero) != 0x800007D2 || largo <= 0) return;
            IntPtr b = Marshal.AllocHGlobal(largo);
            try
            {
                if (Nativo.PdhGetFormattedCounterArray(contador, 0x8200, ref largo, ref n, b) != 0) return;
                for (int i = 0; i < n; i++)
                {
                    IntPtr e = new IntPtr(b.ToInt64() + i * 24L);
                    string nombre = Marshal.PtrToStringUni(Marshal.ReadIntPtr(e));
                    if (nombre != null && (uint)Marshal.ReadInt32(e, 8) <= 1) f(nombre, BitConverter.Int64BitsToDouble(Marshal.ReadInt64(e, 16)));
                }
            }
            finally { Marshal.FreeHGlobal(b); }
        }

        public void Dispose()
        {
            if (consulta != IntPtr.Zero) Nativo.PdhCloseQuery(consulta);
            consulta = IntPtr.Zero;
        }
    }
}
