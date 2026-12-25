using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Que programas estan sonando, y el sonido de uno solo: para que la sala oiga la cancion que alguien tiene puesta en
    /// Spotify o en el navegador, sin el juego ni las voces. Se le pide al sistema de sonido de Windows (desde Windows 10
    /// 2004); al programa que suena no se le toca, y a lo de Riot ni se le mira.
    /// </summary>
    static class Sonido
    {
        // ---------------------------------------------------------------- piezas de Windows
        const int BIEN = 0;
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerador { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumerador { [PreserveSig] int EnumAudioEndpoints(int flujo, int estado, out IColeccion c); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IColeccion { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IAparato d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAparato { [PreserveSig] int Activate(ref Guid que, int contexto, IntPtr nada, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISesiones { [PreserveSig] int GetAudioSessionControl(IntPtr a, int b, IntPtr c); [PreserveSig] int GetSimpleAudioVolume(IntPtr a, int b, IntPtr c); [PreserveSig] int GetSessionEnumerator(out ILista l); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILista { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISesion
        {
            [PreserveSig] int GetState(out int estado);
            [PreserveSig] int GetDisplayName(out IntPtr a); [PreserveSig] int SetDisplayName(IntPtr a, IntPtr b); [PreserveSig] int GetIconPath(out IntPtr a); [PreserveSig] int SetIconPath(IntPtr a, IntPtr b);
            [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(ref Guid g, IntPtr b); [PreserveSig] int RegisterAudioSessionNotification(IntPtr a); [PreserveSig] int UnregisterAudioSessionNotification(IntPtr a);
            [PreserveSig] int GetSessionIdentifier(out IntPtr a); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr a); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession();
        }
        [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAgil { }
        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPeticion { [PreserveSig] int GetActivateResult(out int como, [MarshalAs(UnmanagedType.IUnknown)] out object que); }
        [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAlTerminar { void ActivateCompleted(IPeticion p); }
        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICliente
        {
            [PreserveSig] int Initialize(int modo, uint opciones, long cuanto, long cada, ref FORMATO f, IntPtr sesion);
            [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n); [PreserveSig] int IsFormatSupported(int m, IntPtr f, IntPtr g);
            [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
            [PreserveSig] int GetService(ref Guid que, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }
        [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICapta { [PreserveSig] int GetBuffer(out IntPtr d, out uint cuadros, out uint como, out ulong a, out ulong b); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }

        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct FORMATO { public short Tipo, Canales; public int Hz, PorSegundo; public short Cuadro, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct DE_UNO { public int Tipo, Pid, Modo; }
        [StructLayout(LayoutKind.Sequential)] struct VARIANTE { public short Tipo, a, b, c; public int Largo; public IntPtr Dato; }
        [DllImport("Mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int ActivateAudioInterfaceAsync(string aparato, ref Guid que, ref VARIANTE con, IAlTerminar luego, out IPeticion p);

        class Espera : IAlTerminar, IAgil
        {
            public readonly ManualResetEvent Lista = new ManualResetEvent(false);
            public void ActivateCompleted(IPeticion p) { Lista.Set(); }
        }

        // ---------------------------------------------------------------- quien suena
        /// <summary>El programa entero al que pertenece un proceso: los navegadores suenan desde un ayudante suyo.</summary>
        static Proc Raiz(Proc p, List<Proc> foto)
        {
            for (int i = 0; i < 12; i++)
            {
                Proc padre = foto.Find(delegate(Proc x) { return x.Pid == p.Padre && x.Creado <= p.Creado; });
                if (padre == null || padre.Ruta == null || !padre.Ruta.Equals(p.Ruta, StringComparison.OrdinalIgnoreCase)) return p;
                p = padre;
            }
            return p;
        }

        /// <param name="menos">El navegador de la propia ventana de la sala: su sonido son los demas.</param>
        public static List<Proc> Suenan(int menos)
        {
            Dictionary<int, Proc> r = new Dictionary<int, Proc>();
            List<Proc> foto = Foto.Tomar();
            IColeccion c;
            int n;
            if (((IEnumerador)new Enumerador()).EnumAudioEndpoints(0, 1, out c) != BIEN || c.GetCount(out n) != BIEN) return new List<Proc>();
            for (int i = 0; i < n; i++)
            {
                IAparato a; object o; ILista l; int m;
                Guid que = typeof(ISesiones).GUID;
                if (c.Item(i, out a) != BIEN || a.Activate(ref que, 23, IntPtr.Zero, out o) != BIEN || ((ISesiones)o).GetSessionEnumerator(out l) != BIEN || l.GetCount(out m) != BIEN) continue;
                for (int k = 0; k < m; k++)
                {
                    object x; int estado; uint pid;
                    if (l.GetSession(k, out x) != BIEN) continue;
                    ISesion s = x as ISesion;
                    if (s == null || s.GetState(out estado) != BIEN || estado != 1 || s.IsSystemSoundsSession() == BIEN || s.GetProcessId(out pid) != BIEN) continue;
                    Proc p = foto.Find(delegate(Proc y) { return y.Pid == pid; });
                    if (p == null || Reglas.EsDeRiot(p) || p.Ruta == null) continue;
                    p = Raiz(p, foto);
                    if (p.Pid != menos) r[p.Pid] = p;
                }
            }
            return new List<Proc>(r.Values);
        }

        // ---------------------------------------------------------------- el sonido de uno
        static int turno;
        public static void Callar() { Interlocked.Increment(ref turno); }

        /// <summary>
        /// Capta el sonido de un programa y de sus ayudantes hasta Callar() o hasta que se pida otro. Entrega trozos de 16 bits,
        /// estereo, a 48.000 Hz. Devuelve por que no se puede, o null.
        /// </summary>
        public static string Captar(int pid, Action<byte[]> entrega)
        {
            int yo = Interlocked.Increment(ref turno);
            string mal = null;
            ManualResetEvent listo = new ManualResetEvent(false);
            Thread h = new Thread(delegate()
            {
                ICliente c = null;
                IntPtr caja = Marshal.AllocHGlobal(12);
                try
                {
                    DE_UNO u = new DE_UNO();
                    u.Tipo = 1; u.Pid = pid;                            // modo 0: el y sus hijos
                    Marshal.StructureToPtr(u, caja, false);
                    VARIANTE v = new VARIANTE();
                    v.Tipo = 65; v.Largo = 12; v.Dato = caja;
                    Guid que = typeof(ICliente).GUID;
                    IPeticion p;
                    int como;
                    object o;
                    Espera e = new Espera();
                    if ((como = ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref que, ref v, e, out p)) != BIEN || !e.Lista.WaitOne(4000) || p.GetActivateResult(out como, out o) != BIEN || como != BIEN) { mal = "Esta versión de Windows no permite captar el sonido de un solo programa (" + como.ToString("X8") + ")."; return; }
                    c = (ICliente)o;
                    FORMATO f = new FORMATO();
                    f.Tipo = 1; f.Canales = 2; f.Hz = 48000; f.Bits = 16; f.Cuadro = 4; f.PorSegundo = 192000;
                    AutoResetEvent hay = new AutoResetEvent(false);
                    if ((como = c.Initialize(0, 0x80060000, 200000, 0, ref f, IntPtr.Zero)) != BIEN || (como = c.SetEventHandle(hay.SafeWaitHandle.DangerousGetHandle())) != BIEN) { mal = "Windows no ha dado el sonido de ese programa (" + como.ToString("X8") + ")."; return; }
                    que = typeof(ICapta).GUID;
                    if ((como = c.GetService(ref que, out o)) != BIEN || (como = c.Start()) != BIEN) { mal = "Windows no ha dado el sonido de ese programa (" + como.ToString("X8") + ")."; return; }
                    ICapta s = (ICapta)o;
                    listo.Set();
                    while (yo == turno)
                    {
                        hay.WaitOne(200);
                        uint n;
                        while (yo == turno && s.GetNextPacketSize(out n) == BIEN && n > 0)
                        {
                            IntPtr d; uint cuadros, opciones; ulong a, b;
                            if (s.GetBuffer(out d, out cuadros, out opciones, out a, out b) != BIEN) break;
                            byte[] t = new byte[cuadros * 4];
                            if ((opciones & 2) == 0) Marshal.Copy(d, t, 0, t.Length);          // 2: silencio
                            s.ReleaseBuffer(cuadros);
                            entrega(t);
                        }
                    }
                    GC.KeepAlive(hay);
                }
                catch (Exception e) { mal = "No se pudo captar el sonido: " + e.Message; }
                finally { if (c != null) c.Stop(); Marshal.FreeHGlobal(caja); listo.Set(); }
            });
            h.IsBackground = true; h.Priority = ThreadPriority.Highest; h.Name = "sala: el sonido de un programa"; h.SetApartmentState(ApartmentState.MTA); h.Start();
            listo.WaitOne(6000);
            return mal;
        }
    }
}
