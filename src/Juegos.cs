using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace VigilanteLoL
{
    /// <summary>El juego al que se le da toda la prioridad. LoL mientras el usuario no elija otro.</summary>
    static class Juegos
    {
        public const string LOL = "lol", VALORANT = "valorant", TFT = "tft";
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        public static string Clave { get { return Datos.Texto("juego", LOL); } }
        public static bool EsLol { get { return Clave == LOL; } }
        public static bool DeRiot { get { return nombreRiot != null; } }
        /// <summary>Si se pueden saber sus FPS: LoL los apunta el mismo; los de los demas los cuenta Windows, y para eso hace falta permiso. A los otros de Riot no se les mide nada.</summary>
        public static bool SeMide { get { return EsLol || (!DeRiot && Datos.EsAdmin); } }
        /// <summary>A cuales se les sube la prioridad: solo donde ya esta probado con Vanguard. A los demas no les aporta y puede perjudicarles.</summary>
        public static bool SubePrioridad { get { return EsLol || Clave == VALORANT; } }

        public static void Elegir(string clave)
        {
            Datos.Poner("juego", clave);
            Datos.Anotar("Prioridad total para " + Nombre + ".");
        }

        class Visto { public string Clave; public List<Programa> Lista; public Programa Programa; }
        static volatile Visto visto = new Visto();
        static Programa Elegido
        {
            get
            {
                Visto v = visto;                                    // se pregunta por cada proceso: se busca una sola vez
                string c = Clave;
                List<Programa> l = Inventario.Todos;
                if (v.Clave == c && v.Lista == l) return v.Programa;
                v = new Visto();
                v.Clave = c; v.Lista = l; v.Programa = l.Find(delegate(Programa p) { return p.Clave.Equals(c, StringComparison.OrdinalIgnoreCase); });
                visto = v;
                return v.Programa;
            }
        }

        public static string Nombre
        {
            get
            {
                if (EsLol) return "League of Legends";
                if (Clave == VALORANT) return "VALORANT";
                if (Clave == TFT) return "Teamfight Tactics";
                Programa p = Elegido;
                return p != null ? p.Nombre : Path.GetFileName(Clave);
            }
        }
        /// <summary>Para frases cortas.</summary>
        public static string Corto { get { return EsLol ? "LoL" : Clave == TFT ? "TFT" : Nombre; } }

        /// <summary>Donde esta instalado, o null.</summary>
        public static string Carpeta
        {
            get
            {
                if (EsLol) return Lol.Carpeta;
                if (Clave == VALORANT) return Valorant;
                if (Clave == TFT) return Tft;
                Programa p = Elegido;
                return p != null ? p.Carpeta : Directory.Exists(Clave) ? Clave : null;
            }
        }

        /// <summary>Su .exe, o null.</summary>
        public static string Exe
        {
            get
            {
                if (EsLol) return Lol.Carpeta == null ? null : Path.Combine(Lol.Carpeta, @"Game\League of Legends.exe");
                if (Clave == VALORANT) return Valorant == null ? null : Path.Combine(Valorant, @"live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe");
                if (Clave == TFT) return Tft == null ? null : Path.Combine(Tft, @"Live\TFT\Binaries\Win64\TFTClient-Win64-Shipping.exe");
                return Elegido == null ? null : Elegido.Exe;
            }
        }

        static string valorant, tft;
        public static string Valorant { get { return valorant = DondeRiot(valorant, "valorant", @"VALORANT\live", "ShooterGame"); } }
        public static string Tft { get { return tft = DondeRiot(tft, "teamfighttactics", @"Teamfight Tactics\Live", "TFT"); } }

        /// <summary>La carpeta de un juego de Riot, o null: donde diga su cliente o donde los pone de fabrica.</summary>
        static string DondeRiot(string ya, string producto, string defecto, string dentro)
        {
            if (ya != null && Directory.Exists(ya)) return ya;
            List<string> l = Lol.DeRiot(producto);
            foreach (string u in new string[] { "C", "D", "E", "F", "G" }) l.Add(u + @":\Riot Games\" + defecto);
            foreach (string c in l) if (Directory.Exists(Path.Combine(c, dentro))) return Path.GetDirectoryName(c.TrimEnd('\\'));
            return null;
        }

        static readonly Regex ayudante = new Regex(@"launcher|crash(report|handler|pad|sender|dump|monitor)|anti-?cheat|_(be|eac)(_eos)?$|^minecraft$|^be(service|launcher)|start_protected|redist|setup|install|unins|helper|^cef|cef(sharp|sub|proc)|webview|report|updat|dxsetup|overlay|^steam(webhelper|service|errorreporter.*)?$|patcher|bootstrap|benchmark", O);

        /// <summary>Esta en la carpeta del juego, pero es su lanzador, su antitrampas o su instalador.</summary>
        public static bool NoEsElJuego(string exe)
        {
            return ayudante.IsMatch(Path.GetFileNameWithoutExtension(exe)) || Regex.IsMatch(exe, @"\\(Riot Games|Riot Client|Meta Horizon|Oculus|Windows|WindowsApps\\Microsoft\.[^\\]*)\\", O);
        }

        /// <summary>Como se llama el proceso del juego elegido, si es de Riot.</summary>
        static string nombreRiot { get { string c = Clave; return c == LOL ? Lol.JUEGO : c == VALORANT ? "VALORANT-Win64-Shipping" : c == TFT ? "TFTClient-Win64-Shipping" : null; } }

        /// <summary>
        /// El proceso del juego elegido, si se esta jugando. A los de Riot se les reconoce por el nombre, sin
        /// abrirlos; a los demas, por su carpeta y por tener una ventana (un lanzador en la bandeja no cuenta).
        /// </summary>
        public static Proc Buscar(List<Proc> foto)
        {
            string n = nombreRiot;
            if (n != null) return foto.Find(delegate(Proc p) { return p.Sesion == Reglas.MiSesion && p.Nombre.Equals(n, StringComparison.OrdinalIgnoreCase); });
            string c = Carpeta;
            if (c == null) return null;
            Dictionary<int, List<IntPtr>> v = null;
            Proc mejor = null;
            foreach (Proc p in foto)
            {
                if (p.Sesion != Reglas.MiSesion || Reglas.EsDeRiot(p) || (mejor != null && p.Memoria <= mejor.Memoria)) continue;
                string r = p.Ruta;
                if (r == null || !Suyo(p.Nombre, r, c) || ayudante.IsMatch(p.Nombre)) continue;
                if (v == null) v = Foto.Ventanas(false);
                List<IntPtr> w;
                if (!v.TryGetValue(p.Pid, out w)) continue;
                // Un Java de otra carpeta solo es Minecraft si lo dice su ventana.
                if (Dentro(r, c) || w.Exists(delegate(IntPtr x) { return Regex.IsMatch(Nativo.Titulo(x), "^(Minecraft|Lunar Client|Badlion|Feather)", O); })) mejor = p;
            }
            return mejor;
        }

        static bool Dentro(string ruta, string carpeta) { return ruta.Length > carpeta.Length && ruta[carpeta.Length] == '\\' && ruta.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase); }

        /// <summary>De la carpeta del juego. Minecraft corre en un Java que esta en otra parte.</summary>
        static bool Suyo(string nombre, string ruta, string c)
        {
            return Dentro(ruta, c) || (c.IndexOf("minecraft", StringComparison.OrdinalIgnoreCase) >= 0 && Regex.IsMatch(nombre, "^javaw?$", O));
        }

        // De que tienda depende cada juego mientras se juega: cerrarla podria echarte de la partida.
        static readonly string[][] tiendas = new string[][] {
            new string[] { @"\\steamapps\\", "^(steam|gameoverlayui|vr(server|monitor|compositor|dashboard|webhelper)|ovr|upc|ubisoft|uplay|ea[a-z]|origin)" }, new string[] { @"\\Ubisoft", "^(upc|ubisoft|uplay)" }, new string[] { @"\\(EA Games|Origin Games)\\", "^(ea[a-z]|origin)" },
            new string[] { @"\\(XboxGames|WindowsApps)\\", "^(xbox|gaming)" }, new string[] { "Rockstar|Grand Theft|Red Dead", "rockstar|socialclub|^launcher$" },
            new string[] { @"Battle\.net|Blizzard|Overwatch|Diablo|Warcraft|Hearthstone|StarCraft|Call of Duty", @"^battle\.net|^agent$" }, new string[] { @"\\GOG", "galaxy" }, new string[] { "minecraft", "minecraft|tlauncher" } };

        /// <summary>true si el proceso es del juego elegido o le hace falta.</summary>
        public static bool Necesita(string nombre, string ruta)
        {
            if (nombreRiot != null) return false;                    // a lo de Riot ya no se llega: es intocable
            string c = Carpeta;
            if (c == null) return false;
            if (Suyo(nombre, ruta, c)) return true;
            Programa p = Elegido;
            if (p != null && p.Empresa == "Epic Games" && Regex.IsMatch(nombre, "^(epic|eos|upc|ubisoft|uplay|ea[a-z]|origin|rockstar|socialclub)", O)) return true;
            foreach (string[] t in tiendas) if (Regex.IsMatch(c + "\\", t[0], O) && Regex.IsMatch(nombre, t[1], O)) return true;
            return false;
        }

        /// <summary>Para elegir: clave, nombre, de donde viene y su .exe. LoL siempre el primero.</summary>
        public static List<string[]> Lista()
        {
            List<string[]> l = new List<string[]>();
            foreach (Programa p in Inventario.Todos) if (p.Tipo == Inventario.JUEGO && p.Sistema == null) l.Add(new string[] { p.Clave, p.Nombre, p.Empresa, p.Exe });
            l.Sort(delegate(string[] a, string[] b) { return string.Compare(a[1], b[1], StringComparison.CurrentCultureIgnoreCase); });
            if (Tft != null) l.Insert(0, new string[] { TFT, "Teamfight Tactics", "Riot Games", Path.Combine(Tft, @"Live\TFTClient.exe") });
            if (Valorant != null) l.Insert(0, new string[] { VALORANT, "VALORANT", "Riot Games", Path.Combine(Valorant, @"live\VALORANT.exe") });
            l.Insert(0, new string[] { LOL, "League of Legends", Lol.Carpeta == null ? "No está instalado" : "Riot Games", Lol.Carpeta == null ? null : Path.Combine(Lol.Carpeta, "LeagueClient.exe") });
            return l;
        }
    }
}