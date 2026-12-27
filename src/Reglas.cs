using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace VigilanteLoL
{
    enum Trato
    {
        Intocable,      // LoL, Riot, Vanguard, Windows, antivirus, controladores: ni se mira
        Conservar,      // en una llamada, con un juego abierto o elegido por el usuario
        Frenar,         // no se sabe que es o esta copiando archivos: sigue abierto pero cede CPU y disco al juego
        Cerrar          // todo lo demas
    }

    static class Reglas
    {
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

        // REGLA DURA: nada de esto se cierra, se frena ni se abre jamas, ni aunque el usuario lo marque.
        static readonly Regex riot = new Regex(@"riot|^league|^lol|valorant|^lor$|^lion-win64|^2xko|^tftclient|^teamfight|vanguard|^vg(c|k|m|tray)$", O);
        // Sus juegos, sin sus clientes ni sus ayudantes. El de TFT va aparte del de LoL desde noviembre de 2026.
        static readonly Regex juegoRiot = new Regex(@"^(league of legends|valorant(-win64-shipping)?|tftclient.*|lion(-win64-shipping)?|2xko.*|lor)$", O);
        static readonly Regex rutaRiot = new Regex(@"\\(Riot Games|Riot Vanguard|League of Legends)\\", O);

        // Seguridad, red, controladores, escritorio remoto, maquinas virtuales, claves y accesibilidad.
        static readonly Regex empresaIntocable = new Regex(
            @"riot games|windscribe|lagofast|gearup|radmin|famatech|logmein|hamachi|mullvad|voicemod|krisp|vb-audio|vincent burel|conexant|alps electric|cirrus logic|focusrite|behringer|elgato|nzxt|cooler master|thermaltake|lian li|signalrgb|openrgb|turtle beach|roccat|glorious|creative tech|\bdts\b|rivet|killer net|tobii|harman|jabra|plantronics|sennheiser|\bepos\b|evga|zotac|palit|gainward|galax|pny tech|sapphire|argotronic|" +
            @"realtek|intel|nvidia|advanced micro devices|\bamd\b|qualcomm|mediatek|synaptics|elan micro|logitech|razer|corsair|steelseries|hyperx|kingston|redragon|wacom|huion|xp-?pen|" +
            @"hewlett|\bhp\b|dell|lenovo|asus|acer|micro-star|gigabyte|samsung electronics|dolby|waves audio|nahimic|a-volute|sonic studio|" +
            @"avast|avg tech|gen digital|norton|symantec|mcafee|eset|kaspersky|bitdefender|malwarebytes|trend micro|panda security|sophos|f-secure|withsecure|webroot|avira|360 total|qihoo|comodo|crowdstrike|sentinelone|" +
            @"cyberghost|private internet access|^pia-|pango|anchorfree|^hsscp|tunnelbear|psiphon|ipvanish|hide\.me|mudfish|speedify|connectify|june fabrics|pdanet|nordvpn|nord ?sec|expressvpn|surfshark|proton|cloudflare|openvpn|wireguard|tailscale|zerotier|exitlag|noping|wtfast|fortinet|cisco|" +
            @"teamviewer|anydesk|rustdesk|parsec|vmware|docker|virtualbox|1password|agilebits|bitwarden|lastpass|keepass|dashlane|nvaccess|freedom scientific", O);
        static readonly Regex nombreIntocable = new Regex(
            @"^(mysqld.*|mariadbd|postgres|mongod|redis-server|sqlservr|explorer|dwm|winlogon|csrss|sihost|taskhostw|ctfmon|conhost|cmd|powershell|pwsh|windowsterminal|openconsole|audiodg|fontdrvhost|runtimebroker|svchost|applicationframehost|" +
            @"fancontrol|msiafterburner|precisionx.*|firestorm.*|thunder ?master.*|xtreme ?tuner.*|velocityx.*|trixx.*|argus ?monitor.*|rtss.*|speedfan|throttlestop|hwinfo.*|core ?temp|(open|libre)hardwaremonitor|xtu.*|ryzen ?master.*|.*vpn.*|lagofast.*|gearup.*|exitlag.*|noping.*|windscribe.*|hamachi.*|voicemod.*|krisp.*|" +
            @"apoint.*|etdctrl|syntp.*|smartaudio.*|quickassist|nvda|jfw|zoomtext.*|tabtip.*|inputpersonalization|msmpeng|securityhealth.*|smartscreen|wsl.*|vmmem.*|com\.docker.*|docker.*|openvpn.*|wireguard|autohotkey.*|msedgewebview2|" +
            @"equalizerapo.*|voicemeeter.*|ds4windows|rewasd.*|joytokey|lghub.*|vigilantelol.*|panascrewgameboost.*)$", O);

        // No hacen falta para jugar. Agrupados por lo que son, para explicarlo en la ventana.
        const string NUBE = "Copia en la nube", TRABAJO = "Puede tener algo sin guardar", DE_WINDOWS = "La abre Windows con cada juego";
        static readonly string[][] conocidos = new string[][] {
            new string[] { DE_WINDOWS, @"gamebar.*|xboxgamebar.*|xboxpcapp.*|xboxappservices|gamingservicesui|edgegameassist.*" },
            new string[] { TRABAJO, @"winword|excel|powerpnt|outlook|onenote.*|msaccess|mspub|visio|acrobat|acrord32|notepad.*|code|devenv|idea64|photoshop|illustrator|afterfx|adobe (premiere|media encoder|audition|bridge|substance).*|blender|figma.*|obsidian|notion|paintstudio.*|mspaint|screensketch|snippingtool|krita|gimp.*|audacity|soffice.*|unity|unrealeditor|vegas.*|resolve|capcut" },
            new string[] { "Navegador", @"chrome|msedge|firefox|opera|opera_.*|brave|vivaldi|browser|iexplore|arc|chromium|waterfox|librewolf" },
            new string[] { "Tienda de juegos", @"steam|steamwebhelper|epicgameslauncher|epicwebhelper|epiconlineservices.*|eosoverlayrenderer.*|battle\.net|eadesktop|ealauncher|eaconnect.*|origin|originwebhelper.*|upc|uplaywebcore|ubisoftconnect|ubisoftgamelauncher.*|galaxyclient.*|gog galaxy.*|socialclubhelper|wgc|playnite.*|curseforge.*" },
            new string[] { "Otro juego de fondo", @"robloxplayerbeta|robloxcrashhandler|tlauncher.*|minecraftlauncher" },
            new string[] { NUBE, @"onedrive.*|filecoauth|googledrivefs|googledrivesync|dropbox.*|icloud.*|apsdaemon|megasync|box|boxui|pcloud" },
            new string[] { "Chat", @"whatsapp.*|telegram|slack|signal|messenger|line|wechat|viber|skype.*|hxoutlook|hxtsr|hxaccounts|olk|thunderbird" },
            new string[] { "Chat de voz", @"discord|discordptb|discordcanary|ts3client.*|teamspeak.*|mumble|guilded" },
            new string[] { "Grabar o transmitir", @"obs64|obs32|obsstudio|streamlabs.*|xsplit.*|bandicam.*" },
            new string[] { "Llamadas", @"ms-teams|teams|msteams.*|zoom|webex.*|ciscocollabhost" },
            new string[] { "Música o video", @"spotify.*|itunes.*|applemusic|amazon music.*|deezer|tidal.*|vlc|stremio.*|netflix.*|video\.ui|microsoft\.media\.player" },
            new string[] { "Capa encima del juego", @"overwolf.*|owelectron.*|porofessor.*|blitz|op\.?gg|mobalytics.*|u\.gg|facecheck.*|itero.*|medal.*|outplayed.*|raptr.*|plays.*|allstar.*|buff|buffclient" },
            new string[] { "Adorno del escritorio", @"wallpaper(32|64)|wallpaperservice.*|livelywpf|lively.*|rainmeter|wallpaperalive.*|xwidget" },
            new string[] { "Descargas", @"utorrent.*|bittorrent.*|qbittorrent|utweb|btweb|webtorrent.*|idman|fdm|jdownloader.*|transmission-qt|deluge" },
            new string[] { "Extra de Windows", @"widgets|widgetservice|widgetboard|phoneexperiencehost|yourphone.*|copilot.*|m365copilot|cortana|photosservice|photos|photosapp|clipchamp.*|gethelp|feedbackhub|people\.?.*app|maps|winstore\.app|crossdeviceservice" },
            new string[] { "Actualizador", @"adobearm|armsvc|adobeupdateservice|adobegcclient|adobenotificationclient|creative cloud.*|ccxprocess|cclibrary|coresync|acrotray|acrocef|jusched|jucheck|jaureg|googleupdate.*|microsoftedgeupdate.*|ccleaner.*|driverbooster.*|autoupdate|iobit.*|asc|ascservice|monitor_asc" }
        };
        static readonly KeyValuePair<string, Regex>[] tipos = Compilar();

        static KeyValuePair<string, Regex>[] Compilar()
        {
            KeyValuePair<string, Regex>[] r = new KeyValuePair<string, Regex>[conocidos.Length];
            for (int i = 0; i < r.Length; i++)
                r[i] = new KeyValuePair<string, Regex>(conocidos[i][0], new Regex("^(" + conocidos[i][1] + ")$", O));
            return r;
        }

        public static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        public static readonly int MiSesion = Process.GetCurrentProcess().SessionId;
        static readonly int yo = Process.GetCurrentProcess().Id;
        static readonly string miExe = System.Reflection.Assembly.GetExecutingAssembly().Location;          // la ventana de la sala es otro proceso con este mismo .exe
        static readonly Dictionary<string, string[]> fichas = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Que es: "Navegador", "Tienda de juegos"... o vacio si no se conoce.</summary>
        public static string Tipo(string nombre)
        {
            foreach (KeyValuePair<string, Regex> t in tipos) if (t.Value.IsMatch(nombre)) return t.Key;
            return "";
        }

        /// <summary>Empresa y descripcion que declara el .exe. Se recuerda para no leer disco en partida.</summary>
        public static string[] Ficha(string ruta)
        {
            string[] f;
            lock (fichas)
            {
                if (fichas.TryGetValue(ruta, out f)) return f;
                f = new string[] { "", "" };
                try
                {
                    FileVersionInfo v = FileVersionInfo.GetVersionInfo(ruta);
                    f[0] = v.CompanyName ?? ""; f[1] = (v.FileDescription ?? "").Trim();
                }
                catch { }
                return fichas[ruta] = f;
            }
        }

        /// <summary>Conocido y sin riesgo al cerrarlo: ni copia archivos en uso ni suele tener trabajo a medias.</summary>
        public static bool Prescindible(string nombre)
        {
            string t = Tipo(nombre);
            return t != "" && t != NUBE && t != TRABAJO;
        }

        /// <summary>Puede preguntar si se guarda: cerrarlo con un juego a pantalla completa lo taparia.</summary>
        public static bool ConTrabajo(string tipo) { return tipo == TRABAJO; }

        /// <summary>Suena o transmite: si cede el paso, la voz, la musica o el directo se cortan.</summary>
        public static bool Suena(string tipo) { return tipo == "Chat de voz" || tipo == "Llamadas" || tipo == "Música o video" || tipo == "Grabar o transmitir"; }

        public static bool EmpresaIntocable(string empresa) { return empresaIntocable.IsMatch(empresa); }

        static readonly Dictionary<string, bool> controladores = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Los programas que mueven ventiladores, luces o voltajes llevan su controlador (.sys) al lado.
        /// Cerrarlos en plena partida podria dejar el ventilador parado.
        /// </summary>
        public static bool TraeControlador(string carpeta)
        {
            if (carpeta == null) return false;
            bool r;
            lock (controladores)
            {
                if (controladores.TryGetValue(carpeta, out r)) return r;
                try { r = Directory.GetFiles(carpeta, "*.sys").Length > 0; } catch { }
                return controladores[carpeta] = r;
            }
        }

        /// <summary>Nombres que comparten muchos programas distintos: no se puede decidir por ellos.</summary>
        static readonly Regex generico = new Regex(@"^(javaw?|pythonw?|node|update|updater|launcher|setup|install(er)?|app|main|game|client|helper|electron|nw|service|start|run|host)$", O);

        /// <summary>Suelto y desconocido, pero con nombre propio: se propone cerrarlo y el usuario lo ve en la lista.</summary>
        public static bool Proponer(string nombre) { return Tipo(nombre) != NUBE && Tipo(nombre) != DE_WINDOWS && !generico.IsMatch(nombre); }

        static readonly Regex paqueteDeWindows = new Regex(@"^tienda:Microsoft\.(XboxGamingOverlay|XboxGameOverlay|XboxSpeechToTextOverlay|GamingApp|Xbox\.TCUI|Edge\.GameAssist)_", O);

        /// <summary>
        /// Game Bar, Xbox y Edge para Game Bar. Windows las abre solas al empezar y al terminar cada juego: cerrarlas solo
        /// hace que vuelvan, y su ventana asoma un instante y saca del juego a pantalla completa. Nunca se cierran: se frenan.
        /// </summary>
        public static bool EsDeWindows(Programa g, string nombre)
        {
            return Tipo(nombre) == DE_WINDOWS || (g != null && (g.Tipo == DE_WINDOWS || paqueteDeWindows.IsMatch(g.Clave)));
        }

        static bool edgeDeJuegos;
        static int edgeHora = -99999;

        /// <summary>Hay una partida en marcha (lo pone el vigilante).</summary>
        public static volatile bool EnPartida;

        /// <summary>
        /// «Microsoft Edge para Game Bar» esta en marcha: mantiene un Edge entero, y si se cierra lo vuelve a abrir al medio minuto. Entre
        /// cerrarlo y que vuelva, el cliente de LoL se queda a tirones, y en la partida su ventana asoma. Ese no se cierra: se frena.
        /// </summary>
        static bool EdgeDeJuegos()
        {
            if (unchecked((uint)(Environment.TickCount - edgeHora)) > 10000)
            {
                edgeHora = Environment.TickCount;
                Process[] l = Process.GetProcessesByName("EdgeGameAssist");
                edgeDeJuegos = l.Length > 0;
                foreach (Process p in l) p.Dispose();
            }
            return edgeDeJuegos;
        }

        /// <summary>Lo que se hace si el usuario no ha decidido nada.</summary>
        public static Trato PorDefecto(Programa g, string nombre)
        {
            string tipo = Tipo(nombre);
            if (EsDeWindows(g, nombre)) return Trato.Frenar;
            if (tipo == NUBE || (g != null && g.Tipo == NUBE)) return Trato.Frenar;         // cerrarlo dejaria de copiar sus archivos
            if (g != null) return g.Componente ? Trato.Frenar : Trato.Cerrar;
            return tipo != "" ? Trato.Cerrar : Trato.Frenar;
        }

        static HashSet<string> microfono = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static int microfonoHora = -99999;

        /// <summary>true si el programa esta usando el microfono ahora: hay una llamada y no se puede cortar.</summary>
        static bool EnLlamada(string ruta)
        {
            lock (microfono)
            {
                if (unchecked((uint)(Environment.TickCount - microfonoHora)) > 2000)
                {
                    microfonoHora = Environment.TickCount;
                    microfono.Clear();
                    try
                    {
                        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"))
                        {
                            if (k != null) Usan(k);
                            using (RegistryKey n = k == null ? null : k.OpenSubKey("NonPackaged")) if (n != null) Usan(n);
                        }
                    }
                    catch { }
                }
                if (microfono.Count == 0) return false;
                if (microfono.Contains(ruta.Replace('\\', '#'))) return true;
                Match m = Regex.Match(ruta, @"\\WindowsApps\\([^_\\]+)_[^\\]*_([^_\\]+)\\", RegexOptions.IgnoreCase);
                return m.Success && microfono.Contains(m.Groups[1].Value + "_" + m.Groups[2].Value);
            }
        }

        /// <summary>Cerrar Steam echaria del juego que se este jugando con el. 431960 es un fondo de pantalla.</summary>
        static bool JuegoDeSteam()
        {
            object id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "RunningAppID", 0);
            return id is int && (int)id != 0 && (int)id != 431960;
        }

        static void Usan(RegistryKey k)
        {
            foreach (string n in k.GetSubKeyNames())
                using (RegistryKey a = k.OpenSubKey(n))
                {
                    object fin = a == null ? null : a.GetValue("LastUsedTimeStop");
                    if (fin is long && (long)fin == 0) microfono.Add(n);
                }
        }

        /// <summary>
        /// El Edge que mantiene la barra de juegos de Windows, sin ventana ninguna. Con ventana es el navegador de la persona, y sigue la
        /// regla de cualquier otro.
        /// </summary>
        public static bool LoMantieneWindows(App a)
        {
            return a.Procesos.Exists(delegate(Proc p) { return p.Nombre.Equals("msedge", StringComparison.OrdinalIgnoreCase); }) && EdgeDeJuegos() && !a.ConVentana && !Foto.TieneVentana(a);
        }

        public static bool EsDeRiot(Proc p) { return riot.IsMatch(p.Nombre); }
        /// <summary>Un juego de Riot en marcha, sea o no el elegido. Se reconoce por el nombre, sin abrirlo.</summary>
        public static bool EsJuegoDeRiot(Proc p) { return p.Sesion == MiSesion && juegoRiot.IsMatch(p.Nombre); }
        public static bool EsRutaDeRiot(string ruta) { return rutaRiot.IsMatch(ruta + "\\"); }

        /// <summary>Con que nombre se decide y se agrupa: el programa entero si se sabe cual es.</summary>
        public static string Clave(Proc p)
        {
            Programa g = p.Ruta == null ? null : Inventario.De(p.Ruta);
            return g == null ? p.Nombre : g.Clave;
        }

        public static Trato Decidir(Proc p)
        {
            if (p.Sesion != MiSesion || p.Pid < 8 || p.Pid == yo) return Trato.Intocable;
            if (riot.IsMatch(p.Nombre) || nombreIntocable.IsMatch(p.Nombre)) return Trato.Intocable;
            string ruta = p.Ruta;
            if (ruta == null || rutaRiot.IsMatch(ruta) || ruta.StartsWith(Windows, StringComparison.OrdinalIgnoreCase) || ruta.Equals(miExe, StringComparison.OrdinalIgnoreCase)) return Trato.Intocable;
            if (ruta.IndexOf(@"\Microsoft\Windows Defender", StringComparison.OrdinalIgnoreCase) >= 0) return Trato.Intocable;
            if (Juegos.Necesita(p.Nombre, ruta)) return Trato.Intocable;
            Programa g = Inventario.De(ruta);
            if (g != null && g.Sistema != null && !g.Componente) return Trato.Intocable;
            // Los conocidos no pasan por el filtro de empresa: solo importa en los que no se conocen.
            if (Tipo(p.Nombre) == "" && (g == null || g.Tipo == ""))
            {
                if (empresaIntocable.IsMatch(Ficha(ruta)[0]) || empresaIntocable.IsMatch(p.Nombre) || TraeControlador(Path.GetDirectoryName(ruta))) return Trato.Intocable;
            }
            if (p.Nombre.Equals("msedge", StringComparison.OrdinalIgnoreCase) && Sala.EnEdge) return Trato.Conservar;       // la sala de voz es una ventana suya
            if (Sala.PoneMusica(ruta)) return Trato.Conservar;
            if (EnLlamada(ruta) || (p.Nombre.StartsWith("steam", StringComparison.OrdinalIgnoreCase) && JuegoDeSteam())) return Trato.Conservar;
            bool? d = g == null ? null : Datos.Decision(g.Clave);
            if (!d.HasValue) d = Datos.Decision(p.Nombre);
            // Ni aunque este marcado para cerrar: volveria a abrirse en mitad de la partida.
            if (EsDeWindows(g, p.Nombre) || (EnPartida && p.Nombre.Equals("msedge", StringComparison.OrdinalIgnoreCase) && EdgeDeJuegos()))
                return d == false ? Trato.Conservar : Trato.Frenar;
            return d.HasValue ? (d.Value ? Trato.Cerrar : Trato.Conservar) : PorDefecto(g, p.Nombre);
        }
    }

    /// <summary>Un programa abierto, con todos sus procesos juntos.</summary>
    class App
    {
        /// <summary>Su clave en el inventario, o el nombre del proceso si va suelto.</summary>
        public string Nombre;
        public Trato Trato;
        public Programa Programa;
        public List<Proc> Procesos = new List<Proc>();
        public long Memoria;
        public bool ConVentana;

        public string Titulo
        {
            get
            {
                if (Programa != null) return Programa.Nombre;
                string r = Procesos[0].Ruta;
                string d = r == null ? "" : Reglas.Ficha(r)[1];
                return d.Length > 2 && d.Length < 50 ? d : Procesos[0].Nombre;
            }
        }

        public static List<App> Lista(List<Proc> foto)
        {
            Dictionary<string, App> d = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, List<IntPtr>> v = Foto.Ventanas(false);
            // La ventana de Steam es de un hijo suyo, y un juego abierto desde una tienda tambien: cuenta como suya.
            Dictionary<int, long> padres = new Dictionary<int, long>();
            foreach (Proc p in foto) if (v.ContainsKey(p.Pid) && !Reglas.EsDeRiot(p)) padres[p.Padre] = p.Creado;
            foreach (Proc p in foto)
            {
                Trato t = Reglas.Decidir(p);
                if (t == Trato.Intocable) continue;
                string clave = Reglas.Clave(p);
                App a;
                if (!d.TryGetValue(clave, out a))
                {
                    a = new App();
                    a.Nombre = clave; a.Trato = t; a.Programa = Inventario.De(p.Ruta);
                    d[clave] = a;
                }
                if (t < a.Trato) a.Trato = t;                       // si una parte no se puede cerrar, no se cierra ninguna
                a.Procesos.Add(p);
                a.Memoria += p.Memoria;
                long hijo;
                if (v.ContainsKey(p.Pid) || (padres.TryGetValue(p.Pid, out hijo) && p.Creado <= hijo)) a.ConVentana = true;
            }
            List<App> l = new List<App>(d.Values);
            foreach (App a in l) if (a.Trato == Trato.Cerrar && Reglas.LoMantieneWindows(a)) a.Trato = Trato.Frenar;
            l.Sort(delegate(App x, App y) { return y.Memoria.CompareTo(x.Memoria); });
            return l;
        }
    }
}