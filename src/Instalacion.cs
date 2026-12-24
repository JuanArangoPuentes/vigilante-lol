using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>Instalar, actualizar y quitar el programa. Como cualquier otro, sale en «Aplicaciones instaladas» de Windows.</summary>
    static class Instalacion
    {
        public const string ID = "PanasCrewGameBoost", EXE = ID + ".exe", UNICO = @"Local\" + ID;
        const string REGISTRO = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + ID;
        static readonly string yo = Assembly.GetExecutingAssembly().Location;

        /// <summary>Cada cuenta de Windows guarda sus propios cambios.</summary>
        public static readonly string Usuario = Quien();
        static string Quien() { using (WindowsIdentity u = WindowsIdentity.GetCurrent()) return u.User.Value; }

        static readonly string programas = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        public static readonly string Defecto = Path.Combine(Datos.EsAdmin ? programas : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Datos.NOMBRE);

        /// <summary>Carpeta donde esta instalado, o null.</summary>
        public static string Instalada
        {
            get
            {
                foreach (RegistryKey r in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
                    using (RegistryKey k = r.OpenSubKey(REGISTRO))
                    {
                        string c = k == null ? null : k.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(c)) return c;
                    }
                return null;
            }
        }

        public static bool SoyLaInstalada
        {
            get { string c = Instalada; return c != null && yo.Equals(Path.Combine(c, EXE), StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>Por que no se puede instalar ahi, o null si se puede.</summary>
        public static string Pega(string carpeta)
        {
            try
            {
                if (!Path.IsPathRooted(carpeta) || carpeta.IndexOfAny(new char[] { '%', '"', '&', '^' }) >= 0 || Path.GetFullPath(carpeta).Length < 5) return "Esa carpeta no vale. Elige otra.";
                DriveInfo d = new DriveInfo(carpeta.Substring(0, 1));
                if (!d.IsReady || d.DriveType != DriveType.Fixed) return "Elige una carpeta de un disco de este PC.";
                if (Directory.Exists(carpeta) && !File.Exists(Path.Combine(carpeta, EXE)) && !carpeta.Equals(Defecto, StringComparison.OrdinalIgnoreCase) && Directory.GetFileSystemEntries(carpeta).Length > 0) return "Esa carpeta ya tiene otras cosas. Elige una vacía.";
                return null;
            }
            catch (Exception) { return "No se puede usar esa carpeta. Elige otra."; }
        }

        static int Ejecutar(string exe, string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args);
            i.UseShellExecute = false; i.CreateNoWindow = true;
            using (Process p = Process.Start(i)) return p.WaitForExit(20000) ? p.ExitCode : -1;
        }

        /// <summary>Pide que se cierre al que este abierto, para que deje Windows como estaba. Si no puede, lo cierra.</summary>
        static void CerrarAbierto(string exe, string unico)
        {
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(unico + ".ceder", out e)) using (e) e.Set();
            int mio = Process.GetCurrentProcess().Id;
            for (int i = 0; i < 80; i++)
            {
                Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Pid != mio && exe.EndsWith("\\" + x.Nombre + ".exe", StringComparison.OrdinalIgnoreCase) && exe.Equals(x.Ruta, StringComparison.OrdinalIgnoreCase); });
                if (p == null) return;
                if (i == 60) { IntPtr h = p.Abrir(Nativo.TERMINAR); Nativo.TerminateProcess(h, 0); Nativo.CloseHandle(h); }
                Thread.Sleep(250);
            }
        }

        public static void Instalar(string carpeta, bool escritorio, Action<int, string> paso)
        {
            string antes = Instalada;
            Directory.CreateDirectory(Datos.Carpeta);
            paso(5, "Cerrando la versión anterior");
            if (antes != null) CerrarAbierto(Path.Combine(antes, EXE), UNICO);
            QuitarVigilante();
            paso(40, "Copiando el programa");
            bool nueva = !Directory.Exists(carpeta);
            Directory.CreateDirectory(carpeta);
            // Va a correr con permisos altos: fuera de Archivos de programa hay que impedir que otro lo cambie.
            if (Datos.EsAdmin && !carpeta.StartsWith(programas, StringComparison.OrdinalIgnoreCase)) Proteger(carpeta, nueva);
            string exe = Path.Combine(carpeta, EXE);
            byte[] b = File.ReadAllBytes(yo);
            for (int i = 0; ; i++)
            {
                try { File.WriteAllBytes(exe, b); break; }
                catch (IOException) { if (i >= 20) throw; Thread.Sleep(500); }
            }
            if (antes != null && !antes.Equals(carpeta, StringComparison.OrdinalIgnoreCase)) Vaciar(antes, EXE);
            paso(70, "Creando los accesos directos");
            QuitarAccesos();
            Acceso(Acceso(false), exe);
            if (escritorio) Acceso(Acceso(true), exe);
            paso(90, "Añadiéndolo a las aplicaciones de Windows");
            using (RegistryKey k = (Datos.EsAdmin ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(REGISTRO))
            {
                k.SetValue("DisplayName", Datos.NOMBRE); k.SetValue("DisplayVersion", Novedades.Version); k.SetValue("Publisher", "Panas crew");
                k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", carpeta); k.SetValue("URLInfoAbout", "https://github.com/" + Novedades.REPO);
                k.SetValue("UninstallString", "\"" + exe + "\" --quitar"); k.SetValue("QuietUninstallString", "\"" + exe + "\" --quitar --silencio");
                k.SetValue("EstimatedSize", b.Length / 1024, RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            paso(100, "Listo");
        }

        static void Proteger(string carpeta, bool nueva)
        {
            DirectorySecurity s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);
            InheritanceFlags h = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, h, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, h, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, h, PropagationFlags.None, AccessControlType.Allow));
            try { Directory.SetAccessControl(carpeta, s); }
            catch (Exception e)
            {
                if (nueva) try { Directory.Delete(carpeta); } catch { }
                throw new IOException("En ese disco no se puede proteger el programa. Elige una carpeta del disco de Windows. (" + e.Message + ")");
            }
        }

        // ---------------------------------------------------------------- accesos directos
        static string Acceso(bool escritorio)
        {
            Environment.SpecialFolder f = escritorio ? (Datos.EsAdmin ? Environment.SpecialFolder.CommonDesktopDirectory : Environment.SpecialFolder.DesktopDirectory)
                : (Datos.EsAdmin ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs);
            return Path.Combine(Environment.GetFolderPath(f), Datos.NOMBRE + ".lnk");
        }

        static void Acceso(string lnk, string exe) { Acceso(lnk, exe, ""); }
        public static void Acceso(string lnk, string exe, string args)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object a = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            foreach (string[] p in new string[][] { new string[] { "TargetPath", exe }, new string[] { "Arguments", args }, new string[] { "WorkingDirectory", Path.GetDirectoryName(exe) }, new string[] { "Description", "Toda la potencia del PC para tu juego" } })
                a.GetType().InvokeMember(p[0], BindingFlags.SetProperty, null, a, new object[] { p[1] });
            a.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, a, null);
        }
        static void QuitarAccesos() { File.Delete(Acceso(true)); File.Delete(Acceso(false)); }

        // ---------------------------------------------------------------- quitar
        /// <summary>Borra el .exe y la carpeta, pero solo si no queda nada mas dentro.</summary>
        static void Vaciar(string carpeta, string exe)
        {
            try { File.Delete(Path.Combine(carpeta, exe)); if (Directory.Exists(carpeta) && Directory.GetFileSystemEntries(carpeta).Length == 0) Directory.Delete(carpeta); } catch { }
        }

        /// <summary>La version anterior se llamaba Vigilante LoL y arrancaba sola con Windows. Se hereda lo que guardo.</summary>
        static void QuitarVigilante()
        {
            const string VIEJO = "Vigilante LoL";
            string c = Path.Combine(programas, VIEJO), datos = Path.Combine(c, "datos");
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) k.DeleteValue(VIEJO, false);
            if (!Datos.EsAdmin || !Directory.Exists(c)) return;
            Ejecutar("schtasks.exe", "/delete /f /tn \"" + VIEJO + " " + Usuario + "\"");
            CerrarAbierto(Path.Combine(c, "VigilanteLoL.exe"), @"Local\VigilanteLoL");
            foreach (string f in new string[] { "permanente.txt", "temporal.txt" })
                if (File.Exists(Path.Combine(datos, f)) && !File.Exists(Path.Combine(Datos.Carpeta, f))) File.Copy(Path.Combine(datos, f), Path.Combine(Datos.Carpeta, f));
            if (File.Exists(Path.Combine(datos, "ajustes.txt")))
                foreach (string l in File.ReadAllLines(Path.Combine(datos, "ajustes.txt"))) if (l.StartsWith("gráficos=")) Datos.Poner("gráficos", l.Substring(9));
            try { Directory.Delete(datos, true); } catch { }
            Vaciar(c, "VigilanteLoL.exe");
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
                    else if (c[0] == "modo" && !Ajustes.DevolverModo(c[1], c[2])) no.Add("el modo de energía");
                }
                catch { no.Add("un ajuste de Windows"); }
            }
            try { if (!Config.Deshacer()) no.Add("los gráficos de LoL"); }
            catch { no.Add("los gráficos de LoL"); }
            try { if (!Graficos.Deshacer(null)) no.Add("los gráficos de un juego"); }
            catch { no.Add("los gráficos de un juego"); }
            return string.Join(", ", no.ToArray());
        }

        /// <summary>Lo quita del PC. El .exe se borra solo cuando este proceso termine.</summary>
        public static string Quitar()
        {
            string c = Instalada ?? Defecto;
            CerrarAbierto(Path.Combine(c, EXE), UNICO);
            string no = DeshacerTodo();
            QuitarAccesos();
            (Datos.EsAdmin ? Registry.LocalMachine : Registry.CurrentUser).DeleteSubKeyTree(REGISTRO, false);
            return no;
        }

        /// <summary>Lo ultimo de todo: un .exe abierto no se puede borrar.</summary>
        public static void Borrar(string c)
        {
            // rmdir sin /s solo borra carpetas vacias: nada que no sea nuestro se pierde.
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/d /c ping -n 6 127.0.0.1 >nul & del /f /q \"" + Path.Combine(c, EXE) + "\" & rmdir /s /q \"" + Datos.Carpeta + "\" & rmdir /s /q \"" + Sala.Carpeta + "\" & rmdir \"" + Path.GetDirectoryName(Sala.Carpeta) + "\" & rmdir \"" + c + "\" & rmdir \"" + Defecto + "\"");
            i.UseShellExecute = false; i.CreateNoWindow = true; i.WorkingDirectory = Environment.SystemDirectory;
            Process.Start(i).Dispose();
        }

        /// <summary>Si se cancela la instalacion no queda ni una carpeta vacia.</summary>
        public static void NoDejarRastro()
        {
            if (Instalada != null) return;
            foreach (string c in new string[] { Datos.Carpeta, Defecto }) try { if (Directory.GetFileSystemEntries(c).Length == 0) Directory.Delete(c); } catch { }
        }
    }
}