using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// Que el programa este siempre encendido, lo abra alguien o no: Windows lo abre al entrar, sin ventana, y lo vuelve a abrir si
    /// se cae. Con permisos altos es una tarea de Windows, la unica forma de que no salga la pregunta en cada encendido; sin ellos,
    /// la lista de arranque de la persona.
    /// </summary>
    static class Arranque
    {
        /// <summary>Con esto delante se abre sin ventana, y si ya esta abierto no hace nada.</summary>
        public const string ORDEN = "--oculto";
        public const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run", APROBADO = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string VERSION = "1";                                     // de la tarea: al cambiarla se vuelve a hacer en los equipos que ya la tienen
        /// <summary>Cada cuenta de Windows tiene la suya.</summary>
        static readonly string nombre = Datos.NOMBRE + " " + Instalacion.Usuario, clave = "arrancar " + Instalacion.Usuario, cerrado = "cerrado " + Instalacion.Usuario;

        /// <summary>Si, mientras la persona no diga lo contrario en Ajustes.</summary>
        public static bool Quiere { get { return Datos.Si(clave, true); } }
        /// <summary>Se ha apagado desde Windows (el Administrador de tareas o el Programador). Se respeta hasta que se vuelva a marcar en Ajustes.</summary>
        public static volatile bool Apagado;

        // ---------------------------------------------------------------- la tarea de Windows
        static object Pide(object o, string que, params object[] con)
        {
            try { return o.GetType().InvokeMember(que, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, con); }
            catch (TargetInvocationException e) { if (e.InnerException == null) throw; throw e.InnerException; }
        }
        static object Raiz()
        {
            object s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            Pide(s, "Connect");
            return Pide(s, "GetFolder", "\\");
        }

        /// <summary>
        /// Al entrar en Windows, con los permisos de la cuenta. Cada diez minutos se mira que siga abierto: mientras lo este el que
        /// abrio la tarea, Windows no abre nada. Prioridad 5: con la de siempre (7) el programa iria frenado.
        /// </summary>
        public static string Definicion(string exe)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
                + "<RegistrationInfo><Author>Panas crew</Author><Version>" + VERSION + "</Version><Description>Abre " + Datos.NOMBRE + " al encender el PC, sin ventana. Se cambia dentro del programa, en Ajustes.</Description></RegistrationInfo>"
                + "<Triggers><LogonTrigger><Repetition><Interval>PT10M</Interval></Repetition><UserId>" + Instalacion.Usuario + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>"
                + "<Principals><Principal id=\"a\"><UserId>" + Instalacion.Usuario + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
                + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>"
                + "<Actions Context=\"a\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + ORDEN + "</Arguments></Exec></Actions></Task>";
        }
        /// <summary>Windows la lee entera y dice si vale, sin ponerla. Para las pruebas.</summary>
        internal static void Validar(string exe) { Pide(Raiz(), "RegisterTask", nombre, Definicion(exe), 1, null, null, 3, null); }

        static string Linea(string exe) { return "\"" + exe + "\" " + ORDEN; }

        enum Como { Falta, Otra, Bien, Apagada }
        static Como Mirar(string exe)
        {
            if (Datos.EsAdmin)
            {
                object t;
                try { t = Pide(Raiz(), "GetTask", nombre); } catch (FileNotFoundException) { return Como.Falta; }
                if (!(bool)Pide(t, "Enabled")) return Como.Apagada;
                object d = Pide(t, "Definition"), a = Pide(Pide(d, "Actions"), "Item", 1);
                return exe.Equals(Pide(a, "Path") as string, StringComparison.OrdinalIgnoreCase) && Pide(Pide(d, "RegistrationInfo"), "Version") as string == VERSION ? Como.Bien : Como.Otra;
            }
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RUN), q = Registry.CurrentUser.OpenSubKey(APROBADO))
            {
                string v = r == null ? null : r.GetValue(Datos.NOMBRE) as string; byte[] b = q == null ? null : q.GetValue(Datos.NOMBRE) as byte[];
                return v == null ? Como.Falta : b != null && b.Length > 0 && (b[0] & 1) == 1 ? Como.Apagada : v == Linea(exe) ? Como.Bien : Como.Otra;
            }
        }

        public static void Crear(string exe)
        {
            if (Datos.EsAdmin) { Pide(Raiz(), "RegisterTask", nombre, Definicion(exe), 6, null, null, 3, null); return; }          // 6: la pone, o la cambia si ya esta; 3: con la sesion abierta, sin guardar la clave de nadie
            using (RegistryKey r = Registry.CurrentUser.CreateSubKey(RUN)) r.SetValue(Datos.NOMBRE, Linea(exe));
            using (RegistryKey q = Registry.CurrentUser.OpenSubKey(APROBADO, true)) if (q != null) q.DeleteValue(Datos.NOMBRE, false);
        }

        /// <param name="todas">Al desinstalar: las de todas las cuentas de Windows de este equipo.</param>
        public static void Quitar(bool todas)
        {
            if (Datos.EsAdmin)
            {
                object r = Raiz(), l = Pide(r, "GetTasks", 1);
                for (int i = Convert.ToInt32(Pide(l, "Count")); i > 0; i--)
                {
                    string n = (string)Pide(Pide(l, "Item", i), "Name");
                    if (n == nombre || (todas && n.StartsWith(Datos.NOMBRE + " S-1-", StringComparison.Ordinal))) Pide(r, "DeleteTask", n, 0);
                }
            }
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUN, true)) if (k != null) k.DeleteValue(Datos.NOMBRE, false);
        }

        /// <summary>Lo que se elige en Ajustes. Da error si Windows no deja.</summary>
        public static void Poner(bool si)
        {
            if (Instalacion.SoyLaInstalada) { if (si) Crear(Assembly.GetExecutingAssembly().Location); else Quitar(false); }
            Datos.Poner(clave, si); Apagado = false;
        }

        /// <summary>Al abrirse el programa: si el arranque falta o lleva a otro sitio, se pone. Si se ha apagado desde Windows, se deja.</summary>
        public static void Revisar()
        {
            if (Datos.Texto(cerrado, "") != "") Datos.Poner(cerrado, "");
            if (!Quiere || !Instalacion.SoyLaInstalada) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                try
                {
                    Como c = Mirar(exe);
                    Apagado = c == Como.Apagada;
                    if (c != Como.Falta && c != Como.Otra) return;
                    Crear(exe);
                    if (c == Como.Falta) Datos.Anotar("El programa se abrirá solo al encender el PC, sin ventana. Se cambia en Ajustes.");
                }
                catch (Exception e) { Datos.Anotar("No se ha podido poner el programa en el arranque de Windows: " + e.Message); }
            });
        }

        // ---------------------------------------------------------------- cerrado por la persona
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")] static extern bool WTSQuerySessionInformation(IntPtr servidor, int sesion, int que, out IntPtr dato, out int largo);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr dato);
        /// <summary>Cuando se entro en Windows esta vez, o "" si no se sabe.</summary>
        internal static string Sesion
        {
            get
            {
                IntPtr d; int n;
                if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 24, out d, out n)) return "";          // 24: WTSINFO; la hora de entrada va en el byte 200
                try { return n >= 208 ? Marshal.ReadInt64(d, 200).ToString() : ""; } finally { WTSFreeMemory(d); }
            }
        }
        /// <summary>Lo cierra la persona desde el icono: no vuelve solo hasta que se apague o se reinicie el PC, o hasta que lo abra ella.</summary>
        public static void Cerrar() { Datos.Poner(cerrado, Sesion); }

        /// <summary>Lo ha abierto Windows y no hace falta: ya esta encendido, la persona lo cerro, o viene sin los permisos y habria que preguntar.</summary>
        public static bool Sobra()
        {
            Mutex m;
            try { if (Mutex.TryOpenExisting(Instalacion.UNICO, out m)) { m.Dispose(); return true; } }
            catch (UnauthorizedAccessException) { return true; }        // lo tiene uno con permisos altos
            if (Permisos.PuedeSubir && !Datos.Simular) return true;
            string s = Datos.Texto(cerrado, "");
            return s != "" && s == Sesion;
        }
    }
}
