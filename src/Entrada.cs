using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Panas crew game boost")]
[assembly: AssemblyProduct("Panas crew game boost")]
[assembly: AssemblyVersion("2.8.*")]        // los dos primeros numeros son los de la etiqueta publicada (v2.0)
// Las DLL de Windows solo se cargan de System32, nunca de la carpeta de Descargas.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace VigilanteLoL
{
    static class Entrada
    {
        static bool Pide(string[] a, string que) { return Array.IndexOf(a, que) >= 0; }

        /// <summary>El mismo .exe es el instalador y el programa: si no esta instalado, se instala.</summary>
        [STAThread]
        static int Main(string[] args)
        {
            // Si se cae, que termine en el acto y con error: recien actualizado, el instalador lo ve y vuelve a poner la version de antes.
            AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
            {
                try { Datos.Anotar("El programa se cerró por un error: " + e.ExceptionObject); } catch (Exception) { }
                Environment.Exit(1);
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // El programa instalado y el desinstalador necesitan el permiso desde el principio; el instalador lo pide en su paso.
            if (Permisos.PuedeSubir && !Pide(args, "--probar"))
            {
                if (Pide(args, "--quitar") || Pide(args, "--instalar") || Instalacion.SoyLaInstalada)
                {
                    if (Permisos.Subir(args)) return 0;
                    if (!Pide(args, "--silencio")) Cuadro.Decir(null, "Hace falta el permiso de administrador. Ábrelo otra vez y pulsa «Sí».");
                    return 1;
                }
            }
            if (Pide(args, "--quitar")) return Instalador.Quitar(Pide(args, "--silencio"));
            if (Pide(args, "--instalar")) return Instalador.Silencio(args[args.Length - 1], Pide(args, "--abrir"));
            if (!Instalacion.SoyLaInstalada && !Pide(args, "--probar")) { Application.Run(new Instalador(Pide(args, "--con-permiso"))); return 0; }
            System.IO.Directory.CreateDirectory(Datos.Carpeta);      // sin permiso, los datos van con los del usuario

            bool mio;
            using (Mutex unico = new Mutex(true, Instalacion.UNICO, out mio))
            using (EventWaitHandle mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, Instalacion.UNICO + ".mostrar"))
            using (EventWaitHandle ceder = new EventWaitHandle(false, EventResetMode.AutoReset, Instalacion.UNICO + ".ceder"))
            {
                if (!mio) { mostrar.Set(); return 0; }              // ya esta abierto: se ensena su ventana
                ceder.Reset();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Datos.Anotar("Error en la ventana: " + e.Exception); };
                Novedades.Limpiar();
                Vigilante v = new Vigilante();
                using (Ventana w = new Ventana(v))
                {
                    GC.KeepAlive(w.Handle);
                    RegisteredWaitHandle a = ThreadPool.RegisterWaitForSingleObject(mostrar, delegate { w.BeginInvoke(new MethodInvoker(w.Mostrar)); }, null, -1, false);
                    RegisteredWaitHandle b = ThreadPool.RegisterWaitForSingleObject(ceder, delegate { w.BeginInvoke(new MethodInvoker(w.Salir)); }, null, -1, true);
                    v.Empezar();
                    w.Estrenar();
                    Application.Run(w);
                    a.Unregister(null); b.Unregister(null);
                    v.Parar();
                }
                unico.ReleaseMutex();
            }
            return 0;
        }
    }
}