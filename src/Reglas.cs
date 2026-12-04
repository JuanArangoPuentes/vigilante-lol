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
        Conservar,      // util durante la partida (Discord, OBS) o elegido por el usuario
        Frenar,         // desconocido: sigue abierto pero cede CPU y disco al juego
        Cerrar          // no hace falta para jugar
    }

    static class Reglas
    {
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

        // REGLA DURA: nada de esto se cierra, se frena ni se abre jamas, ni aunque el usuario lo marque.
        static readonly Regex riot = new Regex(@"riot|league|^lol|valorant|^lor$|^lion-win64|vanguard|^vg(c|k|m|tray)$", O);
        static readonly Regex rutaRiot = new Regex(@"\\(Riot Games|Riot Vanguard|League of Legends)\\", O);

        // Seguridad, red, controladores, escritorio remoto, maquinas virtuales, claves y accesibilidad.
        static readonly Regex empresaIntocable = new Regex(
            @"riot games|windscribe|lagofast|gearup|radmin|famatech|logmein|hamachi|mullvad|voicemod|krisp|vb-audio|vincent burel|conexant|alps electric|cirrus logic|focusrite|behringer|elgato|nzxt|cooler master|thermaltake|lian li|signalrgb|openrgb|turtle beach|roccat|glorious|evga|zotac|palit|gainward|galax|pny tech|sapphire|argotronic|" +
            @"realtek|intel|nvidia|advanced micro devices|\bamd\b|qualcomm|mediatek|synaptics|elan micro|logitech|razer|corsair|steelseries|hyperx|kingston|redragon|wacom|huion|xp-?pen|" +
            @"hewlett|\bhp\b|dell|lenovo|asus|acer|micro-star|gigabyte|samsung electronics|dolby|waves audio|nahimic|a-volute|sonic studio|" +
            @"avast|avg tech|gen digital|norton|symantec|mcafee|eset|kaspersky|bitdefender|malwarebytes|trend micro|panda security|sophos|f-secure|withsecure|webroot|avira|360 total|qihoo|comodo|crowdstrike|sentinelone|" +
            @"nordvpn|nord ?sec|expressvpn|surfshark|proton|cloudflare|openvpn|wireguard|tailscale|zerotier|exitlag|noping|wtfast|fortinet|cisco|" +
            @"teamviewer|anydesk|rustdesk|parsec|vmware|docker|virtualbox|1password|agilebits|bitwarden|lastpass|keepass|dashlane|nvaccess|freedom scientific", O);
        static readonly Regex nombreIntocable = new Regex(
            @"^(explorer|dwm|winlogon|csrss|sihost|taskhostw|ctfmon|conhost|cmd|powershell|pwsh|windowsterminal|openconsole|audiodg|fontdrvhost|runtimebroker|svchost|applicationframehost|" +
            @"fancontrol|msiafterburner|precisionx.*|firestorm.*|thunder ?master.*|xtreme ?tuner.*|velocityx.*|trixx.*|argus ?monitor.*|rtss.*|speedfan|throttlestop|hwinfo.*|core ?temp|(open|libre)hardwaremonitor|xtu.*|ryzen ?master.*|.*vpn.*|lagofast.*|gearup.*|exitlag.*|noping.*|windscribe.*|hamachi.*|voicemod.*|krisp.*|" +
            @"apoint.*|etdctrl|syntp.*|smartaudio.*|quickassist|nvda|jfw|zoomtext.*|tabtip.*|inputpersonalization|msmpeng|securityhealth.*|smartscreen|wsl.*|vmmem.*|com\.docker.*|docker.*|openvpn.*|wireguard|autohotkey.*|msedgewebview2|" +
            @"equalizerapo.*|voicemeeter.*|ds4windows|rewasd.*|joytokey|vigilantelol.*)$", O);

        // Se respetan salvo que el usuario diga lo contrario: se usan mientras se juega.
        static readonly Regex conservar = new Regex(@"^(discord|discordptb|discordcanary|ts3client.*|teamspeak|mumble|obs64|obs32|streamlabs.*|f\.lux|flux|lghub.*)$", O);

        // No hacen falta para jugar. Agrupados por lo que son, para explicarlo en la ventana.
        const string NUBE = "Copia en la nube", TRABAJO = "Puede tener algo sin guardar";
        static readonly string[][] conocidos = new string[][] {
            new string[] { TRABAJO, @"winword|excel|powerpnt|outlook|onenote.*|msaccess|mspub|visio|acrobat|acrord32|notepad.*|code|devenv|idea64|photoshop|illustrator|afterfx|adobe (premiere|media encoder|audition|bridge|substance).*|blender|figma.*|obsidian|notion|paintstudio.*|mspaint|screensketch|snippingtool|krita|gimp.*|audacity|soffice.*|unity|unrealeditor|vegas.*|resolve|capcut" },
            new string[] { "Navegador", @"chrome|msedge|firefox|opera|opera_.*|brave|vivaldi|browser|iexplore|arc|chromium|waterfox|librewolf" },
            new string[] { "Tienda de juegos", @"steam|steamwebhelper|epicgameslauncher|epicwebhelper|epiconlineservices.*|eosoverlayrenderer.*|battle\.net|eadesktop|ealauncher|eaconnect.*|origin|originwebhelper.*|upc|uplaywebcore|ubisoftconnect|ubisoftgamelauncher.*|galaxyclient.*|gog galaxy.*|socialclubhelper|wgc|playnite.*|curseforge.*|xboxpcapp.*|xboxappservices|gamingservicesui" },
            new string[] { "Otro juego de fondo", @"robloxplayerbeta|robloxcrashhandler|tlauncher.*|minecraftlauncher" },
            new string[] { NUBE, @"onedrive.*|filecoauth|googledrivefs|googledrivesync|dropbox.*|icloud.*|apsdaemon|megasync|box|boxui|pcloud" },
            new string[] { "Chat", @"whatsapp.*|telegram|slack|signal|messenger|line|wechat|viber|skype.*|hxoutlook|hxtsr|hxaccounts|olk|thunderbird" },
            new string[] { "Llamadas", @"ms-teams|teams|msteams.*|zoom|webex.*|ciscocollabhost" },
            new string[] { "Música o video", @"spotify.*|itunes.*|applemusic|amazon music.*|deezer|tidal.*|vlc|stremio.*|netflix.*|video\.ui|microsoft\.media\.player" },
            new string[] { "Capa encima del juego", @"overwolf.*|owelectron.*|porofessor.*|blitz|op\.?gg|mobalytics.*|u\.gg|facecheck.*|itero.*|medal.*|outplayed.*|gamebar.*|xboxgamebar.*|raptr.*|plays.*|allstar.*|buff|buffclient" },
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

        static readonly string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        public static readonly int miSesion = Process.GetCurrentProcess().SessionId;
        static readonly int yo = Process.GetCurrentProcess().Id;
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

        /// <summary>Nombres que comparten muchos programas distintos: no se puede decidir por ellos.</summary>
        static readonly Regex generico = new Regex(@"^(javaw?|pythonw?|node|update|updater|launcher|setup|install(er)?|app|main|game|client|helper|electron|nw|service|start|run|host)$", O);

        /// <summary>Se propone cerrar la primera vez: desconocido, pero sin nada que haga sospechar que importa.</summary>
        public static bool Proponer(string nombre) { return Tipo(nombre) == "" && !generico.IsMatch(nombre); }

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

        public static bool EsDeRiot(Proc p)
        {
            return riot.IsMatch(p.Nombre);
        }

        public static Trato Decidir(Proc p)
        {
            if (p.Sesion != miSesion || p.Pid < 8 || p.Pid == yo) return Trato.Intocable;
            if (riot.IsMatch(p.Nombre) || nombreIntocable.IsMatch(p.Nombre)) return Trato.Intocable;
            string ruta = p.Ruta;
            if (ruta == null || rutaRiot.IsMatch(ruta) || ruta.StartsWith(windows, StringComparison.OrdinalIgnoreCase)) return Trato.Intocable;
            if (ruta.IndexOf(@"\Microsoft\Windows Defender", StringComparison.OrdinalIgnoreCase) >= 0) return Trato.Intocable;
            string tipo = Tipo(p.Nombre);
            // Los conocidos no pasan por el filtro de empresa: solo importa en los que no se conocen.
            if (tipo == "" && !conservar.IsMatch(p.Nombre))
            {
                string[] f = Ficha(ruta);
                if (empresaIntocable.IsMatch(f[0]) || empresaIntocable.IsMatch(p.Nombre)) return Trato.Intocable;
            }
            if (EnLlamada(ruta) || (p.Nombre.StartsWith("steam", StringComparison.OrdinalIgnoreCase) && JuegoDeSteam())) return Trato.Conservar;
            bool? d = Datos.Decision(p.Nombre);
            if (d.HasValue) return d.Value ? Trato.Cerrar : Trato.Conservar;
            if (conservar.IsMatch(p.Nombre)) return Trato.Conservar;
            return Prescindible(p.Nombre) ? Trato.Cerrar : Trato.Frenar;
        }
    }

    /// <summary>Un programa (todos sus procesos juntos).</summary>
    class App
    {
        public string Nombre;
        public Trato Trato;
        public List<Proc> Procesos = new List<Proc>();
        public long Memoria;
        public bool ConVentana;

        public string Titulo
        {
            get
            {
                string r = Procesos[0].Ruta;
                string d = r == null ? "" : Reglas.Ficha(r)[1];
                return d.Length > 2 && d.Length < 50 ? d : Nombre;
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
                App a;
                long hijo;
                if (!d.TryGetValue(p.Nombre, out a))
                {
                    Trato t = Reglas.Decidir(p);
                    if (t == Trato.Intocable) continue;
                    a = new App();
                    a.Nombre = p.Nombre; a.Trato = t;
                    d[p.Nombre] = a;
                }
                else if (Reglas.Decidir(p) == Trato.Intocable) continue;    // mismo nombre, otra ruta
                a.Procesos.Add(p);
                a.Memoria += p.Memoria;
                if (v.ContainsKey(p.Pid) || (padres.TryGetValue(p.Pid, out hijo) && p.Creado <= hijo)) a.ConVentana = true;
            }
            List<App> l = new List<App>(d.Values);
            l.Sort(delegate(App x, App y) { return y.Memoria.CompareTo(x.Memoria); });
            return l;
        }
    }
}
