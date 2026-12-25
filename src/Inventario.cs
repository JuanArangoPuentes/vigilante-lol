using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>Un programa del PC, este abierto o no.</summary>
    class Programa
    {
        /// <summary>Lo identifica aunque se actualice: su carpeta, o su familia si es de la Tienda.</summary>
        public string Clave;
        public string Nombre, Empresa = "", Tipo = "", Carpeta, Exe;
        /// <summary>null: se puede cerrar. Si no, por que no se toca.</summary>
        public string Sistema;
        /// <summary>Del sistema, pero solo porque lo usan otros programas (Java, Python): se frena, no se respeta.</summary>
        public bool Componente { get { return Sistema == Inventario.COMPONENTE; } }
    }

    /// <summary>Todos los programas instalados, separados en los del sistema y los que se pueden cerrar.</summary>
    static class Inventario
    {
        public const string COMPONENTE = "Lo usan otros programas", RIOT = "LoL, Riot y Vanguard", HARDWARE = "Controlador o seguridad", WINDOWS = "Parte de Windows", JUEGO = "Juego";
        const string DESINSTALAR = @"Microsoft\Windows\CurrentVersion\Uninstall";
        const string PAQUETES = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static readonly object candado = new object();
        static List<Programa> todos = new List<Programa>();
        static Dictionary<string, Programa> duenos = new Dictionary<string, Programa>(StringComparer.OrdinalIgnoreCase);

        public static List<Programa> Todos { get { lock (candado) return todos; } }

        /// <summary>Carpetas que no identifican a nadie: las llenan muchos programas a la vez.</summary>
        static readonly HashSet<string> comunes = Comunes();
        static HashSet<string> Comunes()
        {
            HashSet<string> h = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Environment.SpecialFolder f in Enum.GetValues(typeof(Environment.SpecialFolder))) h.Add(Environment.GetFolderPath(f).TrimEnd('\\'));
            h.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
            h.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            h.Add((Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) as string ?? "").TrimEnd('\\'));       // Descargas, si la han llevado a otro sitio
            h.Add(Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            return h;
        }

        static readonly Regex version = new Regex(@"^(version-\w+|(app-)?\d+(\.\d+)+|versions|bin|64bit|x64|win64|current)$", O);

        /// <summary>De lo que el instalador dejo escrito (carpeta, icono o desinstalador) saca la carpeta del programa.</summary>
        static string Carpeta(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            t = Regex.Replace(t.Trim(), @",-?\d+$", "").Trim('"', ' ').Replace('/', '\\').TrimEnd('\\');
            try
            {
                if (Regex.IsMatch(t, @"\.(exe|ico|dll)$", O)) t = Path.GetDirectoryName(t);
                while (t != null && version.IsMatch(Path.GetFileName(t))) t = Path.GetDirectoryName(t);
                if (t == null || t.Length < 4 || !Path.IsPathRooted(t) || comunes.Contains(t)) return null;
                if (Regex.IsMatch(t, @"\\(Package Cache|Common Files|Installer|InstallShield[^\\]*|Temp)(\\|$)", O)) return null;
                return Directory.Exists(t) ? t : null;
            }
            catch (ArgumentException) { return null; }
        }

        /// <summary>La carpeta de ese .exe es solo suya, y con ella se le puede reconocer. En Descargas o en el Escritorio hay de todo.</summary>
        public static bool CarpetaPropia(string exe) { return Carpeta(exe) != null; }

        static string S(RegistryKey k, string n) { return Convert.ToString(k.GetValue(n, "")).Replace("\0", "").Trim(); }

        /// <summary>Sin la version ni para que usuario se instalo.</summary>
        static string Limpio(string n)
        {
            string r = Regex.Replace(n, @"(\s+(version|v)\s*\d+(\.\d+)*|\s+\d+(\.\d+)+(\s*\(.*\))?|\s*\((x64|x86|64-bit|(current )?user)\)|\s+x64|\s+for\s+" + Regex.Escape(Environment.UserName) + @"|\s+-\s+[a-z]{2}-[a-z]{2})\s*$", "", O).Trim();
            return r.Length > 1 ? r : n;
        }

        /// <summary>Ya se leyo al menos una vez. Antes no se sabe que es de quien y no se cierra nada.</summary>
        public static bool Listo;

        /// <summary>Tarda uno o dos segundos: se llama desde un hilo aparte.</summary>
        public static void Leer()
        {
            Dictionary<string, Programa> d = new Dictionary<string, Programa>(StringComparer.OrdinalIgnoreCase);
            Instalados(d, Registry.LocalMachine, @"SOFTWARE\" + DESINSTALAR);
            Instalados(d, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + DESINSTALAR);
            Instalados(d, Registry.CurrentUser, @"SOFTWARE\" + DESINSTALAR);
            Tienda(d);
            try { JuegosDeSteam(d); } catch { }
            try { JuegosDeEpic(d); } catch { }
            try { JuegosDeXbox(d); } catch { }
            try { JuegosQueConoceWindows(d); } catch { }
            string mc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
            if (Directory.Exists(mc)) PonerJuego(d, mc, "Minecraft", "Mojang", null);
            foreach (string mio in Datos.Texto("juego a mano", "").Split('|')) if (File.Exists(mio)) PonerJuego(d, Path.GetDirectoryName(mio), Path.GetFileNameWithoutExtension(mio), "", mio);
            List<Programa> l = new List<Programa>(d.Values);
            l.Sort(delegate(Programa a, Programa b) { return (b.Carpeta ?? "").Length.CompareTo((a.Carpeta ?? "").Length); });     // la carpeta mas larga manda
            lock (candado)
            {
                todos = l;
                duenos = new Dictionary<string, Programa>(StringComparer.OrdinalIgnoreCase);
            }
        }

        static void Instalados(Dictionary<string, Programa> d, RegistryKey raiz, string clave)
        {
            using (RegistryKey u = raiz.OpenSubKey(clave))
            {
                if (u == null) return;
                foreach (string n in u.GetSubKeyNames())
                    using (RegistryKey k = u.OpenSubKey(n))
                    {
                        if (k == null || S(k, "DisplayName") == "" || S(k, "ParentKeyName") != "" || S(k, "SystemComponent") == "1" || n == Instalacion.ID) continue;
                        Programa p = new Programa();
                        p.Nombre = Limpio(S(k, "DisplayName")); p.Empresa = S(k, "Publisher");
                        p.Carpeta = Carpeta(S(k, "InstallLocation")) ?? Carpeta(S(k, "DisplayIcon"));
                        string icono = Regex.Replace(S(k, "DisplayIcon"), @",-?\d+$", "").Trim('"').Replace('/', '\\');
                        p.Exe = icono != "" && File.Exists(icono) ? icono : null;
                        p.Clave = p.Carpeta ?? p.Nombre;
                        Clasificar(p);
                        Programa otro;
                        // Dos entradas en la misma carpeta: se queda la que se llama como ella.
                        if (d.TryGetValue(p.Clave, out otro) && Path.GetFileName(p.Clave).IndexOf(p.Nombre, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        d[p.Clave] = p;
                    }
            }
        }

        static void Clasificar(Programa p)
        {
            p.Tipo = Reglas.Tipo(Regex.Replace(p.Nombre, @"\s", ""));
            List<string> exes = new List<string>();
            if (p.Carpeta != null)
                try { exes.AddRange(Directory.GetFiles(p.Carpeta, "*.exe")); } catch { }
            foreach (string e in exes)
            {
                if (p.Tipo == "") p.Tipo = Reglas.Tipo(Path.GetFileNameWithoutExtension(e));
                if (p.Exe == null && !Regex.IsMatch(Path.GetFileName(e), "unins|setup|install|update|crash|report|helper", O)) p.Exe = e;
            }
            if (p.Carpeta != null && Regex.IsMatch(p.Carpeta, @"\\(steamapps\\common|XboxGames|Epic Games|GOG Galaxy\\Games|GOG Games|EA Games|Ubisoft Game Launcher\\games)\\", O)
                && p.Tipo == "" && !Regex.IsMatch(p.Carpeta, @"\\Launcher$", O)) p.Tipo = JUEGO;

            if (p.Carpeta != null && p.Tipo == "" && Regex.IsMatch(p.Empresa, "^(blizzard|activision|rockstar games|ubisoft|electronic arts)", O)
                && !Regex.IsMatch(p.Nombre, @"launcher|battle\.net|connect|social club|\bapp\b|anti-?cheat", O)) p.Tipo = JUEGO;

            if (Regex.IsMatch(p.Empresa, "^riot games", O) || Regex.IsMatch(p.Nombre, "^(riot |league of legends|valorant|teamfight)", O) || (p.Carpeta != null && Reglas.EsRutaDeRiot(p.Carpeta))) p.Sistema = RIOT;
            else if (p.Carpeta != null && p.Carpeta.StartsWith(Reglas.Windows, StringComparison.OrdinalIgnoreCase)) p.Sistema = WINDOWS;
            else if (p.Tipo == "" && (Reglas.EmpresaIntocable(p.Empresa) || Reglas.TraeControlador(p.Carpeta))) p.Sistema = HARDWARE;
            else if (p.Carpeta == null || Regex.IsMatch(p.Nombre, @"redistributable|runtime|\bSDK\b|\bJDK\b|\bJRE\b|\bjava\b|^node\.?js|^python|^git$|driver|controlador|\.NET|build tools|directx|language pack|codec", O)) p.Sistema = COMPONENTE;
        }

        // ---------------------------------------------------------------- Tienda de Windows
        static readonly Regex paquete = new Regex(@"^([^_]+)_([^_]*)_([^_]*)_([^_]*)_([^_]+)$");
        static readonly Regex enTienda = new Regex(@"\\WindowsApps\\([^_\\]+)_[^\\]*_([^_\\]+)\\", O);

        static void Tienda(Dictionary<string, Programa> d)
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(PAQUETES))
            {
                if (r == null) return;
                foreach (string n in r.GetSubKeyNames())
                    using (RegistryKey k = r.OpenSubKey(n))
                    {
                        Match m = paquete.Match(n);
                        if (k == null || !m.Success || m.Groups[4].Value.StartsWith("split", StringComparison.OrdinalIgnoreCase)) continue;
                        Programa p = new Programa();
                        p.Clave = "tienda:" + m.Groups[1].Value + "_" + m.Groups[5].Value;
                        p.Carpeta = S(k, "PackageRootFolder");
                        if (p.Carpeta == "" || d.ContainsKey(p.Clave)) continue;
                        p.Nombre = NombreTienda(n, m.Groups[1].Value, S(k, "DisplayName"));
                        bool deWindows = p.Carpeta.StartsWith(Reglas.Windows, StringComparison.OrdinalIgnoreCase);
                        if (p.Nombre == null) { if (deWindows) continue; p.Nombre = m.Groups[1].Value.Substring(m.Groups[1].Value.LastIndexOf('.') + 1); }
                        string manifiesto = "";
                        if (!deWindows) try { manifiesto = File.ReadAllText(Path.Combine(p.Carpeta, "AppxManifest.xml")); } catch { }
                        Match e = Regex.Match(manifiesto, "<Application\\s[^>]*Executable=\"([^\"]+)\"");
                        if (e.Success) p.Exe = Path.Combine(p.Carpeta, e.Groups[1].Value);
                        Match f = Regex.Match(manifiesto, "<PublisherDisplayName>([^<]+)<");
                        p.Empresa = f.Success ? f.Groups[1].Value : "";
                        p.Tipo = e.Success ? Reglas.Tipo(Path.GetFileNameWithoutExtension(e.Groups[1].Value)) : "";
                        if (p.Tipo == "") p.Tipo = Reglas.Tipo(Regex.Replace(p.Nombre, @"\s", ""));
                        if (Regex.IsMatch(manifiesto, "ms-xbl|Category=\"games\"|XboxLive", O) && p.Tipo == "") p.Tipo = JUEGO;
                        if (deWindows) p.Sistema = WINDOWS;
                        else if (!e.Success || (manifiesto.Contains("AppListEntry=\"none\"") && Regex.Matches(manifiesto, "<Application\\s").Count == 1)) p.Sistema = COMPONENTE;    // no sale en el menu Inicio: codecs, idiomas, librerias
                        else if (p.Tipo == "" && Reglas.EmpresaIntocable(p.Empresa + " " + m.Groups[1].Value)) p.Sistema = HARDWARE;
                        else if (Regex.IsMatch(m.Groups[1].Value, @"SecHealthUI|DesktopAppInstaller|StorePurchaseApp|WindowsTerminal|PowerShell|LanguageExperience|WebExperience|AppRuntime|WinAppRuntime|Ubuntu|WindowsSubsystem", O)) p.Sistema = WINDOWS;
                        d[p.Clave] = p;
                    }
            }
        }

        /// <summary>Muchos nombres de la Tienda vienen como una referencia que hay que pedirle a Windows.</summary>
        static string NombreTienda(string completo, string id, string n)
        {
            if (n == "") return null;
            if (n.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            {
                string r = n.Substring(12);
                if (!r.StartsWith("//")) r = "//" + id + "/" + (r.StartsWith("/") ? r.Substring(1) : r.IndexOf('/') > 0 ? r : "Resources/" + r);
                n = "@{" + completo + "?ms-resource:" + r + "}";
            }
            if (n[0] != '@') return n;
            StringBuilder b = new StringBuilder(260);
            return Nativo.SHLoadIndirectString(n, b, b.Capacity, IntPtr.Zero) == 0 && b.Length > 0 && b[0] != '@' ? b.ToString() : null;
        }

        // ---------------------------------------------------------------- juegos
        static void PonerJuego(Dictionary<string, Programa> d, string carpeta, string nombre, string empresa, string exe)
        {
            carpeta = Carpeta(carpeta);
            if (carpeta == null) return;
            Programa p;
            if (!d.TryGetValue(carpeta, out p))
            {
                p = new Programa();
                p.Clave = p.Carpeta = carpeta; p.Nombre = nombre; p.Empresa = empresa;
                Clasificar(p);
                d[carpeta] = p;
            }
            if (p.Sistema == RIOT) return;                          // los de Riot van por su cuenta
            p.Tipo = JUEGO; p.Sistema = null;
            if (exe != null && File.Exists(exe)) p.Exe = exe;
        }

        static void JuegosDeSteam(Dictionary<string, Programa> d)
        {
            string raiz = Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "")).Replace('/', '\\');
            if (raiz == "") return;
            List<string> bibliotecas = new List<string>();
            bibliotecas.Add(raiz);
            string f = Path.Combine(raiz, @"steamapps\libraryfolders.vdf");
            if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"path\"\\s+\"([^\"]+)\"")) bibliotecas.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            foreach (string b in bibliotecas)
            {
                string apps = Path.Combine(b, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (string a in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    if (Regex.IsMatch(a, @"_(228980|431960|250820)\.acf$")) continue;            // librerias, fondos de pantalla, SteamVR
                    string t = File.ReadAllText(a);
                    Match n = Regex.Match(t, "\"name\"\\s+\"([^\"]+)\""), c = Regex.Match(t, "\"installdir\"\\s+\"([^\"]+)\"");
                    if (n.Success && c.Success && !Regex.IsMatch(n.Groups[1].Value, "^(Proton|Steam Linux)", O)) PonerJuego(d, Path.Combine(apps, "common", c.Groups[1].Value), n.Groups[1].Value, "Steam", null);
                }
            }
        }

        static void JuegosDeEpic(Dictionary<string, Programa> d)
        {
            string c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(c)) return;
            foreach (string f in Directory.GetFiles(c, "*.item"))
            {
                string t = File.ReadAllText(f), nombre = Json(t, "DisplayName"), carpeta = Json(t, "InstallLocation");
                if (nombre != "" && carpeta != "" && Regex.IsMatch(t, "\"games\"")) PonerJuego(d, carpeta, nombre, "Epic Games", Path.Combine(carpeta, Json(t, "LaunchExecutable")));
            }
        }
        static string Json(string t, string clave)
        {
            Match m = Regex.Match(t, "\"" + clave + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value.Replace(@"\/", "/")).Replace('/', '\\') : "";
        }

        static void JuegosDeXbox(Dictionary<string, Programa> d)
        {
            foreach (DriveInfo u in DriveInfo.GetDrives())
            {
                string c = u.Name + "XboxGames";
                if (u.DriveType != DriveType.Fixed || !Directory.Exists(c)) continue;
                foreach (string j in Directory.GetDirectories(c))
                {
                    if (!Directory.Exists(Path.Combine(j, "Content"))) continue;
                    PonerJuego(d, j, Path.GetFileName(j), "Xbox", null);
                    // La Tienda lo apunta tambien por su lado, en una carpeta desde la que no se juega.
                    string f = Path.Combine(j, @"Content\appxmanifest.xml");
                    Match m = Regex.Match(File.Exists(f) ? File.ReadAllText(f) : "", "<Identity\\s[^>]*?\\bName=\"([^\"]+)\"");
                    if (m.Success) foreach (string k in new List<string>(d.Keys)) if (k.StartsWith("tienda:" + m.Groups[1].Value + "_", StringComparison.OrdinalIgnoreCase)) d.Remove(k);
                }
            }
        }

        /// <summary>Windows apunta cada programa que ha reconocido como juego, venga de donde venga.</summary>
        static void JuegosQueConoceWindows(Dictionary<string, Programa> d)
        {
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
            {
                if (r == null) return;
                foreach (string n in r.GetSubKeyNames())
                    using (RegistryKey k = r.OpenSubKey(n))
                    {
                        string exe = S(k, "MatchedExeFullPath");
                        if (exe == "" || !File.Exists(exe) || Juegos.NoEsElJuego(exe) || Reglas.Tipo(Path.GetFileNameWithoutExtension(exe)) != "" && !exe.Contains("Roblox")) continue;
                        // Si ya se sabe de quien es, ese es el juego; si no, la carpeta del .exe.
                        Programa dueno = null;
                        foreach (Programa p in d.Values)
                            if (p.Carpeta != null && exe.StartsWith(p.Carpeta + "\\", StringComparison.OrdinalIgnoreCase) && (dueno == null || p.Carpeta.Length > dueno.Carpeta.Length)) dueno = p;
                        if (dueno != null && dueno.Tipo == "Tienda de juegos") dueno = null;       // instalado dentro de la carpeta de su tienda
                        string nombre = Reglas.Ficha(exe)[1];
                        PonerJuego(d, dueno != null ? dueno.Carpeta : Path.GetDirectoryName(exe), nombre.Length > 2 ? nombre : Path.GetFileNameWithoutExtension(exe), "", exe);
                    }
            }
        }

        // ---------------------------------------------------------------- de quien es un proceso
        /// <summary>Programa al que pertenece un .exe, o null si va suelto.</summary>
        public static Programa De(string ruta)
        {
            lock (candado)
            {
                Programa p;
                if (duenos.TryGetValue(ruta, out p)) return p;
                Match m = enTienda.Match(ruta);
                string familia = m.Success ? "tienda:" + m.Groups[1].Value + "_" + m.Groups[2].Value : null;
                p = todos.Find(delegate(Programa x)
                {
                    return familia != null ? x.Clave.Equals(familia, StringComparison.OrdinalIgnoreCase)
                        : x.Carpeta != null && ruta.Length > x.Carpeta.Length && ruta[x.Carpeta.Length] == '\\' && ruta.StartsWith(x.Carpeta, StringComparison.OrdinalIgnoreCase);
                });
                return duenos[ruta] = p;
            }
        }

        /// <summary>Cambia si se instala o se quita algo.</summary>
        static string Firma()
        {
            List<string> l = Todos.ConvertAll(delegate(Programa p) { return p.Clave; });
            l.Sort(StringComparer.Ordinal);
            return string.Join("|", l.ToArray());
        }

        static int leyendo;
        public static event Action Leido;
        /// <summary>Lo vuelve a leer por detras, sin molestar, y avisa al acabar.</summary>
        public static void Renovar()
        {
            if (Interlocked.Exchange(ref leyendo, 1) == 1) return;
            Thread h = new Thread(delegate()
            {
                bool primera = !Listo;
                string antes = Firma();
                try { Leer(); }
                catch (Exception e) { Datos.Anotar("No se pudo leer la lista de programas: " + e.Message); }
                finally { leyendo = 0; Listo = true; }
                Action l = Leido; if (l != null && (primera || Firma() != antes)) l();
            });
            h.IsBackground = true; h.Priority = ThreadPriority.Lowest; h.Start();
        }
    }
}
