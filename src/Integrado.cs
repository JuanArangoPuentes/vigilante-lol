using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// El navegador integrado de Windows (WebView2), metido en una ventana de este programa. Viene con Windows 11 y, desde hace
    /// años, tambien con Windows 10. Microsoft lo ofrece con una biblioteca que habria que llevar al lado del .exe: aqui se le
    /// habla directamente, cada cosa por su numero en la tabla de funciones, que es fijo.
    /// </summary>
    sealed class Integrado : IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string f, IntPtr nada, uint como);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr GetProcAddress(IntPtr dll, string nombre);

        // ---------------------------------------------------------------- lo que avisa
        [ComImport, Guid("4E8A3389-C9D8-4BD2-B6B5-124FEE6CC14D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlTenerMotor { void Invoke(int mal, IntPtr motor); }
        [ComImport, Guid("6C4819F3-C9B7-4260-8127-C9F5BDE7F68C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlTenerHueco { void Invoke(int mal, IntPtr hueco); }
        [ComImport, Guid("15E1C6A3-C72A-4DF3-91D7-D097FBEC6BFD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlPedirPermiso { void Invoke(IntPtr de, IntPtr que); }
        [ComImport, Guid("D4C185FE-C81C-4989-97AF-2D3FA7AB5651"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlAbrirOtra { void Invoke(IntPtr de, IntPtr que); }
        [ComImport, Guid("79E0AEA4-990B-42D9-AA1D-0FCC2E5BC7F1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlCaerse { void Invoke(IntPtr de, IntPtr que); }
        [ComImport, Guid("5C19E9E0-092F-486B-AFFA-CA8231913039"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlCerrarse { void Invoke(IntPtr de, IntPtr que); }
        [ComImport, Guid("57213F19-00E6-49FA-8E07-898EA01ECBD2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlDecir { void Invoke(IntPtr de, IntPtr que); }
        [ComImport, Guid("E45D98B1-AFEF-45BE-8BAF-6C7728867F73"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAlAgrandar { void Invoke(IntPtr de, IntPtr que); }
        sealed class Llega : IAlTenerMotor, IAlTenerHueco
        {
            readonly Action<int, IntPtr> que;
            public Llega(Action<int, IntPtr> que) { this.que = que; }
            public void Invoke(int mal, IntPtr x) { que(mal, x); }
        }
        sealed class Oreja : IAlPedirPermiso, IAlAbrirOtra, IAlCaerse, IAlCerrarse, IAlDecir, IAlAgrandar
        {
            readonly Action<IntPtr> que;
            public Oreja(Action<IntPtr> que) { this.que = que; }
            public void Invoke(IntPtr de, IntPtr con) { que(con); }
        }

        // ---------------------------------------------------------------- con que opciones se abre
        [ComImport, Guid("2FDE08A8-1E9A-4766-8C05-95A9CEB9D1C5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IOpciones
        {
            [return: MarshalAs(UnmanagedType.LPWStr)] string DaArgumentos(); void PonArgumentos([MarshalAs(UnmanagedType.LPWStr)] string v);
            [return: MarshalAs(UnmanagedType.LPWStr)] string DaIdioma(); void PonIdioma([MarshalAs(UnmanagedType.LPWStr)] string v);
            [return: MarshalAs(UnmanagedType.LPWStr)] string DaVersion(); void PonVersion([MarshalAs(UnmanagedType.LPWStr)] string v);
            int DaCuenta(); void PonCuenta(int v);
        }
        /// <summary>Tambien se le pueden dejar en una variable del sistema, pero si el programa va con permisos altos (con el control de cuentas de Windows apagado) no la mira.</summary>
        sealed class Opciones : IOpciones
        {
            readonly string argumentos;
            public Opciones(string argumentos) { this.argumentos = argumentos; }
            public string DaArgumentos() { return argumentos; } public void PonArgumentos(string v) { }
            public string DaIdioma() { return null; } public void PonIdioma(string v) { }          // el de Windows
            public string DaVersion() { return "86.0.616.0"; } public void PonVersion(string v) { }          // la mas antigua que vale: la primera que salio
            public int DaCuenta() { return 0; } public void PonCuenta(int v) { }
        }

        // ---------------------------------------------------------------- hablarle por numeros
        [StructLayout(LayoutKind.Sequential)] struct MARCO { public int Izquierda, Arriba, Derecha, Abajo; }
        delegate int FMotor([MarshalAs(UnmanagedType.Bool)] bool mira, int tipo, [MarshalAs(UnmanagedType.LPWStr)] string carpeta, IntPtr opciones, IntPtr aviso);
        delegate int FNada(IntPtr yo);
        delegate int FNumero(IntPtr yo, int n);
        delegate int FTexto(IntPtr yo, [MarshalAs(UnmanagedType.LPWStr)] string t);
        delegate int FMarco(IntPtr yo, MARCO m);
        delegate int FDaNumero(IntPtr yo, out int n);
        delegate int FDa(IntPtr yo, out IntPtr p);
        delegate int FDaUno(IntPtr yo, int cual, out IntPtr p);
        delegate int FOye(IntPtr yo, IntPtr aviso, out long ficha);
        delegate int FHueco(IntPtr yo, IntPtr ventana, IntPtr aviso);
        static T F<T>(IntPtr o, int cual) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), cual * IntPtr.Size), typeof(T)); }
        /// <summary>Siempre el mismo tipo de error. .NET cambia algunos por otros suyos (un «valor no valido» pasa a ser ArgumentException) y se escaparian.</summary>
        static void Bien(int r) { if (r < 0) throw new COMException(Marshal.GetExceptionForHR(r, new IntPtr(-1)).Message, r); }
        static void Pon(IntPtr o, int cual, int n) { Bien(F<FNumero>(o, cual)(o, n)); }
        static int Numero(IntPtr o, int cual) { int n; Bien(F<FDaNumero>(o, cual)(o, out n)); return n; }
        static string Texto(IntPtr o, int cual) { IntPtr p; if (F<FDa>(o, cual)(o, out p) < 0 || p == IntPtr.Zero) return ""; try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
        static void Oye<T>(IntPtr o, int cual, Action<IntPtr> que)
        {
            IntPtr p = Marshal.GetComInterfaceForObject(new Oreja(que), typeof(T)); long ficha;
            try { Bien(F<FOye>(o, cual)(o, p, out ficha)); } finally { Marshal.Release(p); }
        }
        /// <summary>Lo que se le añadio despues va en otra tabla, y en un equipo sin actualizar puede no estar: entonces no se hace.</summary>
        static void SiTiene(IntPtr o, string cual, Action<IntPtr> que)
        {
            Guid g = new Guid(cual); IntPtr p;
            if (o == IntPtr.Zero || Marshal.QueryInterface(o, ref g, out p) < 0) return;
            try { que(p); } catch (COMException) { } finally { Marshal.Release(p); }
        }

        // ---------------------------------------------------------------- 
        /// <summary>El archivo que hay que cargar, o null si este Windows no lo tiene.</summary>
        public static string Motor
        {
            get
            {
                const string QUIEN = @"Microsoft\EdgeUpdate\ClientState\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
                foreach (RegistryKey raiz in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
                    foreach (string rama in new string[] { @"SOFTWARE\WOW6432Node\", @"SOFTWARE\" })
                        using (RegistryKey k = raiz.OpenSubKey(rama + QUIEN))
                        {
                            string c = k == null ? null : k.GetValue("EBWebView") as string;
                            if (string.IsNullOrEmpty(c)) continue;
                            string f = Path.Combine(c, @"EBWebView\x64\EmbeddedBrowserWebView.dll");
                            if (File.Exists(f)) return f;
                        }
                return null;
            }
        }

        readonly IntPtr ventana;
        readonly string url, origen;
        IntPtr motor, hueco, hoja;                                       // el navegador, su sitio en la ventana y la pagina
        bool suelto;
        /// <summary>Ya se ve la pagina; ha pedido cerrarse; entra o sale de la pantalla completa.</summary>
        public Action Lista, Cerrarse, Agrandar;
        /// <summary>No se ha podido crear; dice algo la pagina; se ha pulsado un enlace.</summary>
        public Action<string> Mal, Dice, Enlace;
        /// <summary>Se ha caido: con true, entero; con false, solo la pagina.</summary>
        public Action<bool> Caido;

        public Integrado(IntPtr ventana, string url) { this.ventana = ventana; this.url = url; origen = new Uri(url).GetLeftPart(UriPartial.Authority) + "/"; }

        /// <summary>Tarda alrededor de un segundo: avisa por Lista o por Mal.</summary>
        public void Crear(string carpeta, string argumentos)
        {
            IntPtr dll = LoadLibraryEx(Motor, IntPtr.Zero, 8), f = dll == IntPtr.Zero ? dll : GetProcAddress(dll, "CreateWebViewEnvironmentWithOptionsInternal");
            if (f == IntPtr.Zero) throw new Win32Exception();
            IntPtr p = Marshal.GetComInterfaceForObject(new Llega(TengoMotor), typeof(IAlTenerMotor)), o = Marshal.GetComInterfaceForObject(new Opciones(argumentos), typeof(IOpciones));
            try { Bien(((FMotor)Marshal.GetDelegateForFunctionPointer(f, typeof(FMotor)))(true, 0, carpeta, o, p)); } finally { Marshal.Release(p); Marshal.Release(o); }
        }

        void Falla(Exception e) { if (!suelto && Mal != null) Mal(e.Message); }
        void TengoMotor(int mal, IntPtr x)
        {
            if (suelto) return;
            try
            {
                Bien(mal);
                Marshal.AddRef(motor = x);
                IntPtr p = Marshal.GetComInterfaceForObject(new Llega(TengoHueco), typeof(IAlTenerHueco));
                try { Bien(F<FHueco>(motor, 3)(motor, ventana, p)); } finally { Marshal.Release(p); }
            }
            catch (Exception e) { Falla(e); }
        }

        void TengoHueco(int mal, IntPtr x)
        {
            if (suelto) return;
            try
            {
                Bien(mal);
                Marshal.AddRef(hueco = x);
                Bien(F<FDa>(hueco, 25)(hueco, out hoja));
                IntPtr a;
                Bien(F<FDa>(hoja, 3)(hoja, out a));
                // Es una ventana del programa y no un navegador: sin herramientas de desarrollo, barra de estado, zoom ni teclas de recargar o de imprimir.
                foreach (int cual in new int[] { 12, 10, 16, 18 }) Pon(a, cual, 0);
                SiTiene(a, "FDB5AB74-AF33-4854-84F0-0A631DEB5EBA", delegate(IntPtr b) { Pon(b, 24, 0); });
                Marshal.Release(a);
                SiTiene(hueco, "C979903E-D4CA-4228-92EB-47EE3FA96EAB", delegate(IntPtr b) { Pon(b, 27, 0x0A0A0AFF); });          // el fondo, antes de que haya pagina

                Oye<IAlPedirPermiso>(hoja, 23, delegate(IntPtr e)
                {
                    int que = Numero(e, 4);                              // 1 microfono, 7 varias descargas, 8 guardar un archivo donde se elija, 9 sonar sin un clic
                    Pon(e, 7, Texto(e, 3).StartsWith(origen, StringComparison.Ordinal) && (que == 1 || (que > 6 && que < 10)) ? 1 : 2);
                });
                Oye<IAlAbrirOtra>(hoja, 44, delegate(IntPtr e) { string u = Texto(e, 3); Pon(e, 6, 1); if (Enlace != null) Enlace(u); });
                Oye<IAlCaerse>(hoja, 25, delegate(IntPtr e) { int que = Numero(e, 3); if (que < 2 && Caido != null) Caido(que == 0); });
                Oye<IAlCerrarse>(hoja, 59, delegate { if (Cerrarse != null) Cerrarse(); });
                Oye<IAlDecir>(hoja, 34, delegate(IntPtr e) { if (Dice != null && Texto(e, 3).StartsWith(origen, StringComparison.Ordinal)) Dice(Texto(e, 5)); });
                Oye<IAlAgrandar>(hoja, 52, delegate { if (Agrandar != null) Agrandar(); });
                Bien(F<FTexto>(hoja, 5)(hoja, url));
            }
            catch (Exception e) { Falla(e); return; }
            if (Lista != null) Lista();
        }

        bool Hay { get { return !suelto && hueco != IntPtr.Zero && hoja != IntPtr.Zero; } }
        /// <summary>Si el navegador se ha caido, estas ordenes fallan: ya avisa el por su cuenta.</summary>
        void Manda(Action que) { if (Hay) try { que(); } catch (COMException) { } }

        public void Medir(Size s) { Manda(delegate { MARCO m = new MARCO(); m.Derecha = s.Width; m.Abajo = s.Height; Bien(F<FMarco>(hueco, 6)(hueco, m)); }); }
        /// <summary>Escondida no pinta nada, y ademas suelta la memoria que no este usando.</summary>
        public void Ver(bool si)
        {
            Manda(delegate { Pon(hueco, 4, si ? 1 : 0); });
            SiTiene(Hay ? hoja : IntPtr.Zero, "6921F954-79B0-437F-A997-C85811897C68", delegate(IntPtr b) { Pon(b, 120, si ? 0 : 1); });
        }
        public void Foco() { Manda(delegate { Pon(hueco, 12, 0); }); }
        /// <summary>La ventana se ha movido: los desplegables de la pagina tienen que ir detras.</summary>
        public void Movida() { Manda(delegate { Bien(F<FNada>(hueco, 23)(hueco)); }); }
        public void Decir(string t) { Manda(delegate { Bien(F<FTexto>(hoja, 33)(hoja, t)); }); }
        public void Recargar() { Manda(delegate { Bien(F<FNada>(hoja, 31)(hoja)); }); }
        public bool Entera { get { int n = 0; Manda(delegate { n = Numero(hoja, 54); }); return n != 0; } }
        public int Proceso { get { int n = 0; Manda(delegate { n = Numero(hoja, 37); }); return n; } }
        /// <summary>Los procesos de este navegador por los que pasan la voz y la musica: todos menos el que pinta.</summary>
        public List<int> Procesos
        {
            get
            {
                List<int> l = new List<int>();
                SiTiene(Hay ? motor : IntPtr.Zero, "D6EB91DD-C3D2-45E5-BD29-6DC2BC4DE9CF", delegate(IntPtr m)
                {
                    IntPtr c, p;
                    Bien(F<FDa>(m, 18)(m, out c));
                    try { for (int i = 0, n = Numero(c, 3); i < n; i++) { Bien(F<FDaUno>(c, 4)(c, i, out p)); if (Numero(p, 4) != 4) l.Add(Numero(p, 3)); Marshal.Release(p); } } finally { Marshal.Release(c); }
                });
                return l;
            }
        }

        public void Dispose()
        {
            if (suelto) return;
            Manda(delegate { Bien(F<FNada>(hueco, 24)(hueco)); });
            suelto = true;
            foreach (IntPtr p in new IntPtr[] { hoja, hueco, motor }) if (p != IntPtr.Zero) Marshal.Release(p);
            hoja = hueco = motor = IntPtr.Zero;
        }
    }
}
