using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>Arranque con Windows, actualizacion y desinstalacion.</summary>
    static class Instalacion
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run", NOMBRE = "Vigilante LoL";
        static readonly string yo = Assembly.GetExecutingAssembly().Location;

        /// <summary>Cada cuenta de Windows tiene su tarea y sus cambios: en un PC compartido no se pisan.</summary>
        public static readonly string Usuario = Quien();
        public static readonly string Tarea = NOMBRE + " " + Usuario;

        // Con permisos altos, el programa debe vivir donde solo un administrador pueda cambiarlo.
        static readonly string carpeta = Datos.EsAdmin ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), NOMBRE) : Datos.Carpeta;
        public static readonly string Copia = Path.Combine(carpeta, "VigilanteLoL.exe");

        static string Quien() { using (WindowsIdentity u = WindowsIdentity.GetCurrent()) return u.User.Value; }

        /// <summary>Identifica esta sesion de Windows: cambia al reiniciar o cerrar sesion.</summary>
        public static string Sesion()
        {
            int s = Process.GetCurrentProcess().SessionId;
            Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Sesion == s && x.Nombre.Equals("winlogon", StringComparison.OrdinalIgnoreCase); });
            return p == null ? "?" : p.Creado.ToString(CultureInfo.InvariantCulture);
        }

        static Version V(string f)
        {
            Version v;
            return Version.TryParse(FileVersionInfo.GetVersionInfo(f).FileVersion, out v) ? v : new Version(0, 0);
        }
        static bool SoyLaInstalada { get { return yo.Equals(Copia, StringComparison.OrdinalIgnoreCase); } }

        /// <summary>true si este .exe es mas nuevo que el instalado (recien descargado, normalmente).</summary>
        public static bool SoyMasNueva { get { return !SoyLaInstalada && File.Exists(Copia) && V(yo) > V(Copia); } }

        public static bool Activa { get { return Datos.Si("arranque " + Usuario, false); } }

        static int Ejecutar(string exe, string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args);
            i.UseShellExecute = false; i.CreateNoWindow = true;
            using (Process p = Process.Start(i)) return p.WaitForExit(20000) ? p.ExitCode : -1;
        }

        /// <summary>Al abrir una version nueva, renueva la copia que arranca con Windows.</summary>
        public static void Actualizar()
        {
            if (Activa && !SoyLaInstalada && (!File.Exists(Copia) || SoyMasNueva)) Poner();
        }

        public static void Poner()
        {
            Directory.CreateDirectory(carpeta);
            for (int i = 0; !SoyLaInstalada && (!File.Exists(Copia) || SoyMasNueva); i++)
            {
                try { File.Copy(yo, Copia, true); }
                catch (IOException) { if (i >= 20) throw; Thread.Sleep(500); }      // la version vieja aun se esta cerrando
            }
            if (!Datos.EsAdmin)
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RUN)) k.SetValue(NOMBRE, "\"" + Copia + "\" --oculto");
            else
            {
                // Al iniciar sesion, y cada 5 minutos por si algo lo cerro. Si ya esta abierto, el segundo se va solo.
                string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers>"
                    + "<LogonTrigger><UserId>" + Usuario + "</UserId><Delay>PT20S</Delay></LogonTrigger>"
                    + "<TimeTrigger><Repetition><Interval>PT5M</Interval></Repetition><StartBoundary>2020-01-01T00:00:00</StartBoundary></TimeTrigger></Triggers>"
                    + "<Principals><Principal id=\"a\"><UserId>" + Usuario + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                    + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
                    + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>"
                    + "<Actions Context=\"a\"><Exec><Command>" + System.Security.SecurityElement.Escape(Copia) + "</Command><Arguments>--oculto</Arguments></Exec></Actions></Task>";
                string f = Path.Combine(Datos.Carpeta, "tarea.xml");
                File.WriteAllText(f, xml, Encoding.Unicode);
                int r = Ejecutar("schtasks.exe", "/create /f /tn \"" + Tarea + "\" /xml \"" + f + "\"");
                File.Delete(f);
                if (r != 0) throw new InvalidOperationException("Windows no aceptó la tarea de arranque (" + r + ")");
            }
            Datos.Poner("arranque " + Usuario, true);
        }

        public static void Quitar()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RUN)) k.DeleteValue(NOMBRE, false);
            if (Datos.EsAdmin) Ejecutar("schtasks.exe", "/delete /f /tn \"" + Tarea + "\"");
            Datos.Poner("arranque " + Usuario, false);
        }

        /// <summary>Deja el PC como antes de usar el programa. Devuelve lo que no se pudo.</summary>
        public static string DeshacerTodo()
        {
            List<string> no = new List<string>();
            Ajustes.Restaurar();
            foreach (string[] c in Cambios.Lista(false))
            {
                try
                {
                    if (c[0] == "registro:" + Usuario) Cambios.DeshacerRegistro(c[1], c[2]);
                    else if (c[0] == "cliente" && !Config.PonerCliente(c[1], c[2] == "true", false).StartsWith("Listo")) no.Add("una opción del cliente de LoL");
                }
                catch { no.Add("un ajuste de Windows"); }
            }
            try { if (!Config.Deshacer()) no.Add("los gráficos de LoL"); }
            catch { no.Add("los gráficos de LoL"); }
            Quitar();
            return string.Join(", ", no.ToArray());
        }

        /// <summary>Borra el programa y sus datos cuando ya se haya cerrado.</summary>
        public static void Borrar()
        {
            // Si otra cuenta de este PC lo tiene puesto, la carpeta es tambien suya.
            if (Datos.EsAdmin && Directory.GetFiles(Path.Combine(Environment.SystemDirectory, "Tasks"), NOMBRE + " *").Length > 0) return;
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c ping -n 15 127.0.0.1 >nul & rmdir /s /q \"" + carpeta + "\"");
            i.UseShellExecute = false; i.CreateNoWindow = true; i.WorkingDirectory = Environment.SystemDirectory;
            Process.Start(i).Dispose();
        }
    }
}
