using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>Instalar, actualizar y quitar el programa. Como cualquier otro, sale en «Aplicaciones instaladas» de Windows.</summary>
    static class Instalacion
    {
        public const string ID = "PanasCrewGameBoost", EXE = ID + ".exe";
        /// <summary>Solo puede haber uno abierto en cada sesion de Windows. Los de las pruebas no cuentan: no tocan al que este puesto.</summary>
        public static readonly string UNICO = @"Local\" + ID + (Datos.Simular ? "." + Datos.Carpeta.Replace('\\', '.') : "");
        /// <summary>Al lado del .exe: el que se va a poner, y el que habia, por si el nuevo no funciona.</summary>
        public const string NUEVO = ".nuevo", ANTERIOR = ".anterior";
        const string REGISTRO = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + ID;
        static readonly string yo = Assembly.GetExecutingAssembly().Location;

        /// <summary>Cada cuenta de Windows guarda sus propios cambios.</summary>
        public static readonly string Usuario = Quien();
        static string Quien() { using (WindowsIdentity u = WindowsIdentity.GetCurrent()) return u.User.Value; }

        static readonly string programas = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        public static readonly string Defecto = Path.Combine(Datos.EsAdmin ? programas : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Datos.NOMBRE);

        /// <summary>La misma carpeta, escrita siempre igual: con «/», barras de mas o un espacio al final pareceria otra.</summary>
        public static string Normal(string carpeta) { return Path.GetFullPath(carpeta.Trim()).TrimEnd('\\'); }

        static RegistryKey Raiz { get { return Datos.EsAdmin ? Registry.LocalMachine : Registry.CurrentUser; } }
        static string Donde(RegistryKey raiz)
        {
            using (RegistryKey k = raiz.OpenSubKey(REGISTRO))
            {
                string c = k == null ? null : k.GetValue("InstallLocation") as string;
                try { return string.IsNullOrEmpty(c) ? null : Normal(c); }
                catch (Exception) { return null; }                  // lo que hay apuntado no es una carpeta
            }
        }

        /// <summary>Carpeta donde esta instalado, o null.</summary>
        public static string Instalada { get { return Donde(Registry.LocalMachine) ?? Donde(Registry.CurrentUser); } }
        /// <summary>Instalado para todo el equipo: solo un administrador puede cambiarlo.</summary>
        public static bool ParaTodos { get { return Donde(Registry.LocalMachine) != null; } }

        /// <summary>Los dos primeros numeros de la version de un .exe, o null si no se puede saber.</summary>
        public static Version VersionDe(string exe)
        {
            try { FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe); return new Version(v.FileMajorPart, v.FileMinorPart); }
            catch (Exception) { return null; }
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
                // Con «C:algo» o «\algo» dependeria de la carpeta en la que se este.
                if (!Regex.IsMatch(carpeta.Trim(), @"^[a-zA-Z]:[\\/]") || carpeta.IndexOfAny(new char[] { '%', '"', '&', '^' }) >= 0 || (carpeta = Normal(carpeta)).Length < 5) return "Esa carpeta no vale. Elige otra.";
                DriveInfo d = new DriveInfo(carpeta.Substring(0, 1));
                if (!d.IsReady || d.DriveType != DriveType.Fixed) return "Elige una carpeta de un disco de este PC.";
                if (Directory.Exists(carpeta) && !File.Exists(Path.Combine(carpeta, EXE)) && !carpeta.Equals(Defecto, StringComparison.OrdinalIgnoreCase)
                    && Array.Exists(Directory.GetFileSystemEntries(carpeta), delegate(string f) { return !Path.GetFileName(f).StartsWith(EXE, StringComparison.OrdinalIgnoreCase); })) return "Esa carpeta ya tiene otras cosas. Elige una vacía.";
                return null;
            }
            catch (Exception) { return "No se puede usar esa carpeta. Elige otra."; }
        }
        /// <summary>La que la contiene, para empezar a buscar por ahi. Si lo escrito no es una carpeta, la de siempre.</summary>
        public static string Madre(string carpeta)
        {
            try { return Path.GetDirectoryName(Normal(carpeta)) ?? Path.GetDirectoryName(Defecto); }
            catch (Exception) { return Path.GetDirectoryName(Defecto); }
        }

        static int Ejecutar(string exe, string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args);
            i.UseShellExecute = false; i.CreateNoWindow = true;
            using (Process p = Process.Start(i)) return p.WaitForExit(20000) ? p.ExitCode : -1;
        }

        /// <summary>El proceso, que no sea este, que tiene abierto ese .exe. O null.</summary>
        static Proc Abierto(string exe)
        {
            int mio = Process.GetCurrentProcess().Id;
            return Foto.Tomar().Find(delegate(Proc x) { return x.Pid != mio && exe.EndsWith("\\" + x.Nombre + ".exe", StringComparison.OrdinalIgnoreCase) && exe.Equals(x.Ruta, StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>Pide que se cierre al que este abierto, para que deje Windows como estaba. Si no puede, lo cierra.</summary>
        static void CerrarAbierto(string exe, string unico)
        {
            Proc antes = Abierto(exe);
            if (antes != null) escondido = !Foto.Ventanas(true).ContainsKey(antes.Pid);
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(unico + ".ceder", out e)) using (e) e.Set();
            else Sala.Terminar();                                   // una ventana de la sala que se quedo sin su programa
            for (int i = 0; i < 80; i++)
            {
                Proc p = Abierto(exe);
                if (p == null) return;
                if (i == 60) { IntPtr h = p.Abrir(Nativo.TERMINAR); Nativo.TerminateProcess(h, 0); Nativo.CloseHandle(h); }
                Thread.Sleep(250);
            }
        }

        // ---------------------------------------------------------------- cambiar el .exe sin quedarse nunca sin el
        public static void Fuera(string f) { try { File.Delete(f); } catch (Exception) { } }

        /// <summary>El antivirus puede tener cogido un archivo unos segundos, y segun el momento da un error u otro: se insiste.</summary>
        static void Insistir(int veces, Action que)
        {
            for (int i = 0; ; i++)
            {
                try { que(); return; }
                catch (Exception e) { if (i >= veces || !(e is IOException || e is UnauthorizedAccessException)) throw; }
                Thread.Sleep(500);
            }
        }

        /// <summary>Pone un .exe en el sitio de otro, de un golpe, y guarda el que habia. Si no se puede, sigue el que habia.</summary>
        static void Poner(string este, string exe, string guarda, int veces)
        {
            // Windows puede dejarlo a medias, sin .exe y con el de antes ya guardado: entonces basta con terminar.
            try { Insistir(veces, delegate { if (File.Exists(exe)) File.Replace(este, exe, guarda, true); else File.Move(este, exe); }); }
            catch (Exception) { if (!File.Exists(exe) && File.Exists(guarda)) Insistir(veces, delegate { File.Move(guarda, exe); }); throw; }
        }

        /// <summary>Deja el nuevo al lado, entero y ya en el disco. Sin sitio o sin permiso falla aqui, con el que hay sin tocar.</summary>
        public static void Preparar(string exe, byte[] b, int veces)
        {
            Insistir(veces, delegate { using (FileStream s = new FileStream(exe + NUEVO, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(b, 0, b.Length); s.Flush(true); } });
        }
        public static void Cambiar(string exe, int veces) { Poner(exe + NUEVO, exe, exe + ANTERIOR, veces); }

        /// <summary>Vuelve el de antes. false si no lo hay.</summary>
        public static bool Volver(string exe, int veces)
        {
            if (!File.Exists(exe + ANTERIOR)) return false;
            Poner(exe + ANTERIOR, exe, exe + NUEVO, veces);
            Fuera(exe + NUEVO);
            return true;
        }

        /// <summary>Pone el programa en esa carpeta. No llama a «cerrar» hasta tenerlo todo preparado: si algo falla antes, el que hay sigue abierto.</summary>
        public static void Copiar(string carpeta, byte[] b, int veces, Action cerrar)
        {
            string exe = Path.Combine(carpeta, EXE);
            bool nueva = !Directory.Exists(carpeta);
            Directory.CreateDirectory(carpeta);
            // Va a correr con permisos altos: fuera de Archivos de programa hay que impedir que otro lo cambie.
            if (Datos.EsAdmin && !carpeta.StartsWith(programas + "\\", StringComparison.OrdinalIgnoreCase)) Proteger(carpeta, nueva);
            try { Preparar(exe, b, veces); cerrar(); Cambiar(exe, veces); }
            catch (Exception)
            {
                Fuera(exe + NUEVO);
                if (nueva) try { Directory.Delete(carpeta); } catch (Exception) { }
                throw;
            }
        }

        /// <summary>El programa se ha mudado: fuera el de antes. Si es el mismo archivo por otro camino (un enlace, otra letra), no se toca.</summary>
        public static void Dejar(string viejo, string exe)
        {
            if (File.GetLastWriteTimeUtc(viejo) != File.GetLastWriteTimeUtc(exe)) Vaciar(Path.GetDirectoryName(viejo), EXE);
        }

        /// <summary>El que se ha cerrado para cambiarlo estaba sin ventana, junto al reloj: el nuevo se abre igual, sin ponerse delante de lo que se este haciendo.</summary>
        static bool escondido;

        /// <summary>Lo abre y lo mira un rato. false si no hay forma de abrirlo o si se cierra solo con un error.</summary>
        static bool Arranca(string exe, int ms)
        {
            for (int i = 0; i < 3; i++)
                // Sale con 0 si la persona le da a Salir o si ya habia otro abierto. El otro numero es Windows, que lo cierra al apagarse.
                try { using (Process p = Process.Start(exe, escondido ? Arranque.ORDEN : "")) return p == null || !p.WaitForExit(ms) || p.ExitCode == 0 || p.ExitCode == 0x40010004; }
                catch (Exception) { Thread.Sleep(1000); }           // recien puesto, el antivirus puede tenerlo cogido
            return false;
        }

        /// <summary>Abre el recien puesto. Si se cae, vuelve el de antes y esta version ya no se instala sola. true si funciona.</summary>
        /// <param name="registro">Recibe la version que ha vuelto.</param>
        public static bool Estrenar(string exe, int ms, int veces, Action<string> registro)
        {
            if (Arranca(exe, ms)) return true;
            string mala = Novedades.Version, mal = "La versión " + mala + " se cierra con un error nada más abrirse";
            Novedades.Mala = mala;
            if (!Volver(exe, veces)) { Datos.Anotar(mal + "."); return false; }
            Version v = VersionDe(exe) ?? new Version(0, 0);
            registro(v.ToString());
            Datos.Poner("novedades", v);                            // no es nueva: que no vuelva a contar lo que trajo
            // Las de antes de la 2.8 no saben que una version puede ser mala y la pondrian otra vez a los tres minutos. Lo quita Novedades.Limpiar.
            if (v < new Version(2, 8) && Datos.Si("actualizarse", true)) Datos.Poner("actualizarse", "espera");
            Datos.Anotar(mal + ". Ha vuelto la " + v + ", y la " + mala + " no se instalará sola otra vez.");
            Reabrir(exe);
            return false;
        }

        /// <summary>El que hay, si no esta abierto ya.</summary>
        public static void Reabrir(string exe)
        {
            try { if (File.Exists(exe) && Abierto(exe) == null) using (Process.Start(exe, escondido ? Arranque.ORDEN : "")) { } } catch (Exception) { }
        }

        /// <param name="escritorio">Que haya un acceso directo en el escritorio.</param>
        public static void Instalar(string carpeta, bool escritorio, Action<int, string> paso)
        {
            string antes = Instalada, exe;
            carpeta = Normal(carpeta); exe = Path.Combine(carpeta, EXE);
            paso(5, "Preparando los archivos");
            Directory.CreateDirectory(Datos.Carpeta);
            byte[] b = File.ReadAllBytes(yo);
            Copiar(carpeta, b, 20, delegate
            {
                paso(20, "Cerrando la versión anterior");
                if (antes != null) CerrarAbierto(Path.Combine(antes, EXE), UNICO);
                CerrarAbierto(exe, UNICO);                          // puede estar ahi sin constar como instalado
                QuitarVigilante();
                paso(40, "Copiando el programa");
            });
            paso(70, "Creando los accesos directos");
            Accesos(Acceso(false), Acceso(true), exe, escritorio, !carpeta.Equals(antes, StringComparison.OrdinalIgnoreCase));
            paso(80, "Dejándolo en el arranque de Windows");
            try { if (Arranque.Quiere) Arranque.Crear(exe); }
            catch (Exception e) { Datos.Anotar("No se ha podido poner el programa en el arranque de Windows: " + e.Message); }          // lo intenta otra vez cada vez que se abre
            paso(90, "Añadiéndolo a las aplicaciones de Windows");
            using (RegistryKey k = Raiz.CreateSubKey(REGISTRO))
            {
                k.SetValue("DisplayName", Datos.NOMBRE); k.SetValue("DisplayVersion", Novedades.Version); k.SetValue("Publisher", "Panas crew");
                k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", carpeta); k.SetValue("URLInfoAbout", "https://github.com/" + Novedades.REPO);
                k.SetValue("UninstallString", "\"" + exe + "\" --quitar"); k.SetValue("QuietUninstallString", "\"" + exe + "\" --quitar --silencio");
                k.SetValue("EstimatedSize", b.Length / 1024, RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            if (antes != null) Dejar(Path.Combine(antes, EXE), exe);          // lo ultimo, cuando ya nada apunta alli
            paso(100, "Listo");
        }

        /// <summary>La version que ensena Windows en «Aplicaciones instaladas».</summary>
        public static void PonerVersion(string v) { using (RegistryKey k = Raiz.OpenSubKey(REGISTRO, true)) if (k != null) k.SetValue("DisplayVersion", v); }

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
        public static bool EnEscritorio { get { return File.Exists(Acceso(true)); } }

        /// <summary>Al actualizar se dejan como esten: solo se hacen los que falten, o todos si el programa ha cambiado de carpeta.</summary>
        public static void Accesos(string menu, string icono, string exe, bool escritorio, bool otra)
        {
            if (!escritorio) Fuera(icono);
            foreach (string l in escritorio ? new string[] { menu, icono } : new string[] { menu })
                try { if (otra || !File.Exists(l)) Acceso(l, exe, ""); }
                catch (Exception) { Datos.Anotar("No se pudo crear el acceso directo del " + (l == menu ? "menú Inicio." : "escritorio.")); }          // el programa funciona igual
        }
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
        /// <summary>Borra el .exe con sus copias, y la carpeta solo si no queda nada mas dentro.</summary>
        public static void Vaciar(string carpeta, string exe)
        {
            exe = Path.Combine(carpeta, exe);
            foreach (string f in new string[] { exe, exe + NUEVO, exe + ANTERIOR }) Fuera(f);
            try { Directory.Delete(carpeta); } catch (Exception) { }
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
            try { Arranque.Quitar(true); } catch (Exception e) { Datos.Anotar("No se ha podido quitar del arranque de Windows: " + e.Message); }
            Raiz.DeleteSubKeyTree(REGISTRO, false);
            return no;
        }

        /// <summary>
        /// Lo ultimo de todo. Un .exe abierto no se puede borrar, pero si sacar de su carpeta: pasa a la de los temporales, la suya se
        /// quita entera y Windows lo borra al encender el equipo la proxima vez. Antes se encargaba una orden que esperaba unos segundos
        /// y lo borraba; eso mismo hacen los virus para no dejar huella, y el antivirus desconfiaba con razon.
        /// </summary>
        public static void Borrar(string c)
        {
            string f = Path.Combine(c, EXE);
            Directory.SetCurrentDirectory(Environment.SystemDirectory);          // la carpeta en la que se esta no se puede quitar
            // El navegador de la sala tarda un poco en soltar lo suyo.
            foreach (string d in new string[] { Datos.Carpeta, Sala.Carpeta }) try { Insistir(20, delegate { if (Directory.Exists(d)) Directory.Delete(d, true); }); } catch (Exception) { }
            Fuera(f + NUEVO); Fuera(f + ANTERIOR); Fuera(f);
            if (File.Exists(f))
            {
                string lejos = Path.Combine(Path.GetTempPath(), ID + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
                bool fuera = Nativo.MoveFileEx(f, lejos, 0);                    // de un disco a otro no se puede: se queda donde esta hasta entonces
                Nativo.MoveFileEx(fuera ? lejos : f, null, Nativo.AL_ENCENDER);
                if (!fuera) Nativo.MoveFileEx(c, null, Nativo.AL_ENCENDER);
            }
            // Solo borra carpetas vacias: nada que no sea del programa se pierde.
            foreach (string d in new string[] { Path.GetDirectoryName(Sala.Carpeta), c, Defecto }) try { Directory.Delete(d); } catch (Exception) { }
        }

        /// <summary>Si se cancela la instalacion no queda ni una carpeta vacia.</summary>
        public static void NoDejarRastro()
        {
            if (Instalada != null) return;
            foreach (string c in new string[] { Datos.Carpeta, Defecto }) try { if (Directory.GetFileSystemEntries(c).Length == 0) Directory.Delete(c); } catch { }
        }
    }
}