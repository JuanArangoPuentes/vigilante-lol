using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Vigilante LoL")]
[assembly: AssemblyProduct("Vigilante LoL")]
[assembly: AssemblyVersion("1.0.*")]        // sube sola con cada compilacion: asi se sabe cual es mas nuevo
// Las DLL de Windows solo se cargan de System32, nunca de la carpeta de Descargas.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace VigilanteLoL
{
    static class Programa
    {
        const string NOMBRE = @"Local\VigilanteLoL";

        [STAThread]
        static void Main(string[] args)
        {
            bool oculto = Array.IndexOf(args, "--oculto") >= 0;
            if (oculto && Datos.Texto("salido", "") == Instalacion.Sesion()) return;    // el usuario eligio Salir: hasta la proxima sesion
            bool mio;
            using (Mutex unico = new Mutex(true, NOMBRE, out mio))
            using (EventWaitHandle mostrar = new EventWaitHandle(false, EventResetMode.AutoReset, NOMBRE + ".mostrar"))
            using (EventWaitHandle ceder = new EventWaitHandle(false, EventResetMode.AutoReset, NOMBRE + ".ceder"))
            {
                if (!mio)
                {
                    if (oculto) return;
                    if (!Instalacion.SoyMasNueva) { mostrar.Set(); return; }
                    ceder.Set();                                // version nueva recien descargada: releva a la vieja
                    try { if (!unico.WaitOne(60000)) return; }
                    catch (AbandonedMutexException) { }
                }
                ceder.Reset();
                if (!oculto) Datos.Poner("salido", "");
                try { Instalacion.Actualizar(); }
                catch (Exception e) { Datos.Anotar("No pude actualizar la copia instalada: " + e.Message); }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Datos.Anotar("Error en la ventana: " + e.Exception.Message); };
                Vigilante v = new Vigilante();
                using (Ventana w = new Ventana(v, oculto && Datos.Si("visto", false)))     // sin aceptar la lista no vigila: que se vea
                {
                    GC.KeepAlive(w.Handle);                     // crea la ventana aunque empiece oculta
                    RegisteredWaitHandle a = ThreadPool.RegisterWaitForSingleObject(mostrar, delegate { w.BeginInvoke(new MethodInvoker(w.Mostrar)); }, null, -1, false);
                    RegisteredWaitHandle b = ThreadPool.RegisterWaitForSingleObject(ceder, delegate { w.BeginInvoke(new MethodInvoker(w.Salir)); }, null, -1, true);
                    v.Empezar();
                    Application.Run(w);
                    a.Unregister(null); b.Unregister(null);
                    v.Parar();
                }
                unico.ReleaseMutex();
            }
        }
    }
}
