using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VigilanteLoL
{
    /// <summary>
    /// Graficos del juego elegido. LoL va por su cuenta (Config). De los demas se conocen dos familias:
    /// Team Fortress 2, con su archivo de arranque, y los del motor Unreal, con su archivo de ajustes. Solo se
    /// cambian opciones normales del juego, con el juego cerrado, y se apunta como estaban para devolverlas.
    /// </summary>
    static class Graficos
    {
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline;

        static string Llave { get { return "gráficos " + Juegos.Clave; } }
        public static int Nivel { get { int n; return Juegos.EsLol ? Config.Nivel : int.TryParse(Datos.Texto(Llave, "0"), out n) ? n : 0; } }
        /// <summary>Se sabe cambiar los graficos de este juego.</summary>
        public static bool Hay { get { return Juegos.EsLol ? Lol.Carpeta != null : Tf2(Juegos.Carpeta) != null || Unreal(Juegos.Carpeta) != null; } }
        /// <summary>Ya se decidio una vez, por el programa o por el usuario.</summary>
        public static bool Decidido { get { return Datos.Texto(Juegos.EsLol ? "gráficos" : Llave, "") != ""; } }

        public static bool Estorba() { return Juegos.EsLol ? Config.Estorba() : Juegos.Buscar(Foto.Tomar()) != null; }

        /// <summary>0 como los tenia, 1 rapidos, 2 rapidos y con menos resolucion. Devuelve un mensaje para el usuario.</summary>
        public static string Poner(int nivel)
        {
            if (Juegos.EsLol) return Config.Graficos(nivel);
            if (Estorba()) return "Ahora no se puede: cierra " + Juegos.Nombre + " primero.";
            string c = Juegos.Carpeta, tf = Tf2(c), ini = tf == null ? Unreal(c) : null;
            if (tf == null && ini == null) return "No sé cambiar los gráficos de este juego.";
            Deshacer(tf ?? ini);
            if (nivel > 0)
            {
                if (tf != null) PonerTf2(tf, nivel); else PonerUnreal(ini, nivel);
            }
            Datos.Poner(Llave, nivel);
            string r = "Gráficos de " + Juegos.Nombre + (nivel == 0 ? " como los tenías." : nivel == 1 ? " en modo rápido." : " en modo rápido y con menos resolución.");
            Datos.Anotar(r);
            return r;
        }

        /// <summary>Tras un fallo: se deja como esta y no se vuelve a intentar solo.</summary>
        public static void Dejar() { Datos.Poner(Juegos.EsLol ? "gráficos" : Llave, Nivel); }

        // ---------------------------------------------------------------- archivos del usuario
        /// <summary>Latin-1 conserva cada byte tal cual; con marca de Unicode, se respeta.</summary>
        static Encoding Codigo(string f)
        {
            byte[] b = File.Exists(f) ? File.ReadAllBytes(f) : new byte[0];
            return b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE ? Encoding.Unicode : b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? new UTF8Encoding(true) : Encoding.GetEncoding(28591);
        }
        static string Leer(string f) { return File.Exists(f) ? File.ReadAllText(f, Codigo(f)) : ""; }
        /// <summary>O queda entero el nuevo o queda entero el viejo, con los atributos que tenia.</summary>
        static void Escribir(string f, string t)
        {
            if (!File.Exists(f)) { File.WriteAllText(f, t, Encoding.GetEncoding(28591)); return; }
            string n = f + ".panas";
            File.Delete(n);
            File.WriteAllText(n, t, Codigo(f));
            FileAttributes a = File.GetAttributes(f);
            File.SetAttributes(f, a & ~FileAttributes.ReadOnly);
            try { File.Replace(n, f, null); }
            finally { File.SetAttributes(f, a); }
        }

        /// <summary>Un juego abierto al que se le cambiaron los graficos, o null.</summary>
        public static string Abierto()
        {
            List<Proc> foto = null;
            foreach (string[] c in Cambios.Lista(false))
            {
                if (c[0] != "cvar" && c[0] != "unreal") continue;
                string donde = c[1].Substring(0, c[1].LastIndexOf('|')), carpeta = Path.GetDirectoryName(donde) + "\\";
                Match m = Regex.Match(donde, @"\\([^\\]+)\\Saved\\Config\\", O);
                if (foto == null) foto = Foto.Tomar();
                Proc p = foto.Find(delegate(Proc x)
                {
                    if (x.Sesion != Reglas.MiSesion || Reglas.EsDeRiot(x)) return false;
                    if (c[0] == "unreal") return m.Success && x.Nombre.StartsWith(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase) && x.Nombre.EndsWith("Shipping", StringComparison.OrdinalIgnoreCase);
                    return x.Ruta != null && x.Ruta.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase);
                });
                if (p != null) return p.Nombre;
            }
            return null;
        }

        // ---------------------------------------------------------------- Team Fortress 2
        // Opciones de bajo consumo del proyecto mastercomfig (licencia MIT). Ninguna de estas se guarda: sin el
        // archivo, el juego vuelve solo a sus valores.
        const string TF2 = "mat_phong 0\nr_rimlight 0\nmat_bumpmap 0\nmat_specular 0\nmat_reducefillrate 1\nmat_disable_fancy_blending 1\nmat_disable_lightwarp 1\nmat_alphacoverage 0\nr_lightmap_bicubic 0\n"
            + "r_dynamic 0\nr_maxdlights 0\nr_worldlights 0\nr_lightaverage 0\nr_shadows 0\nr_shadowmaxrendered 0\nr_WaterDrawReflection 0\nr_WaterDrawRefraction 0\nr_cheapwaterstart 0\nr_cheapwaterend 0.1\n"
            + "r_3dsky 0\nr_drawdetailprops 0\ncl_detaildist 1\ncl_detailfade 0\nmat_colcorrection_disableentities 1\nmat_reduceparticles 1\ncl_particle_batch_mode 2\ncl_drawmonitors 0\nr_drawflecks 0\n"
            + "cl_ejectbrass 0\nr_decals 1\nr_flex 0\nflex_rules 0\nflex_smooth 0\nr_eyes 0\nr_teeth 0\ncl_phys_props_enable 0\ncl_ragdoll_physics_enable 0\ncl_ragdoll_fade_time -1\ncl_jiggle_bone_framerate_cutoff 0\n";
        // Estas si las guarda el juego: se apunta su valor para devolverlo. Las de red bajan el retraso de 100 a 30 ms.
        static readonly string[] tf2Guardadas = { "mat_antialias 0", "mat_picmip 1", "mat_motion_blur_enabled 0", "r_waterforceexpensive 0", "r_shadowrendertotexture 0", "engine_no_focus_sleep 0",
            "cl_interp 0", "cl_interp_ratio 2", "cl_updaterate 66", "cl_cmdrate 66", "rate 262144" };
        static readonly string[] tf2Menos = { "mat_viewportscale 0.75", "mat_viewportupscale 1" };
        const string ABRE = "// >>> Panas crew game boost (se quita solo al desinstalar)", CIERRA = "// <<< Panas crew game boost";

        /// <summary>Su carpeta tf, o null si no es TF2 o ya lleva mastercomfig u otro arranque que taparia el nuestro.</summary>
        static string Tf2(string c)
        {
            if (c == null) return null;
            string tf = Path.Combine(c, "tf");
            if (!File.Exists(Path.Combine(tf, "gameinfo.txt")) || !Directory.Exists(Path.Combine(tf, "cfg"))) return null;
            string custom = Path.Combine(tf, "custom");
            if (!Directory.Exists(custom)) return tf;
            if (Directory.GetFiles(custom, "mastercomfig*.vpk").Length > 0) return null;
            foreach (string d in Directory.GetDirectories(custom)) if (File.Exists(Path.Combine(d, @"cfg\autoexec.cfg"))) return null;
            return tf;
        }

        static void PonerTf2(string tf, int nivel)
        {
            List<string> g = new List<string>(tf2Guardadas);
            if (nivel > 1) g.AddRange(tf2Menos);
            string t = Leer(Path.Combine(tf, @"cfg\config.cfg")), f = Path.Combine(tf, @"cfg\autoexec.cfg"), suyo = Leer(f);
            StringBuilder s = new StringBuilder();
            foreach (string l in g)
            {
                string n = l.Substring(0, l.IndexOf(' ')), v = l.Substring(l.IndexOf(' ') + 1);
                Match m = Regex.Match(t, "^" + n + "[ \t]+\"([^\"\r\n]*)\"", O), a = Regex.Match(suyo, "^[ \t]*" + n + "[ \t]+\"?([^\"\\s]+)", O);
                string hay = a.Success ? a.Groups[1].Value : m.Success ? m.Groups[1].Value : null;
                // Solo a la baja: si el usuario ya lo tiene igual o mas ligero, o lo eligio en las de red, se respeta.
                if (hay != null && (Regex.IsMatch(n, "^(cl_|rate|engine)", O) || (n == "mat_picmip" ? Lol.Num(hay) >= Lol.Num(v) : n != "mat_viewportupscale" && Lol.Num(hay) <= Lol.Num(v)))) continue;
                Cambios.Apuntar(false, "cvar", tf + "|" + n, (m.Success ? m.Groups[1].Value : "") + "|" + v);
                s.Append(l).Append('\n');
            }
            if (s.Length == 0) Cambios.Apuntar(false, "cvar", tf + "|nada", "|");                  // para saber que hay un bloque que quitar
            Escribir(f, (suyo == "" || suyo.EndsWith("\n") ? suyo : suyo + "\r\n") + (ABRE + "\n" + TF2 + s + CIERRA + "\n").Replace("\n", "\r\n"));
        }

        static void QuitarBloque(string tf)
        {
            string f = Path.Combine(tf, @"cfg\autoexec.cfg");
            if (!File.Exists(f)) return;
            string t = Leer(f);
            int a = t.IndexOf(ABRE, StringComparison.Ordinal), b = t.IndexOf(CIERRA, StringComparison.Ordinal);
            if (a < 0 || b < a) return;
            t = t.Remove(a, b + CIERRA.Length - a).TrimEnd('\r', '\n');
            if (t == "") File.Delete(f); else Escribir(f, t + "\r\n");
        }

        // ---------------------------------------------------------------- motor Unreal
        static readonly string[] unreal = { "sg.ShadowQuality=0", "sg.PostProcessQuality=0", "sg.EffectsQuality=0", "sg.FoliageQuality=0", "sg.AntiAliasingQuality=0", "sg.ReflectionQuality=0", "sg.GlobalIlluminationQuality=0", "sg.ShadingQuality=0", "sg.ViewDistanceQuality=1", "sg.TextureQuality=1" };
        static readonly Dictionary<string, string> vistos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>El archivo de ajustes de un juego Unreal, o null. Se guarda porque buscarlo recorre la carpeta.</summary>
        static string Unreal(string c)
        {
            if (c == null || c.IndexOf("Riot Games", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            string r;
            lock (vistos) if (vistos.TryGetValue(c, out r)) return r;
            r = null;
            try
            {
                foreach (string d in Proyectos(c, 0))
                    foreach (string w in new string[] { "WindowsClient", "Windows", "WindowsNoEditor" })
                    {
                        string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), d + @"\Saved\Config\" + w + @"\GameUserSettings.ini");
                        if (r == null && File.Exists(f)) r = f;
                    }
            }
            catch (Exception) { }
            lock (vistos) return vistos[c] = r;
        }

        /// <summary>Nombres de proyecto: la carpeta que contiene Binaries\Win64\...-Shipping.exe.</summary>
        static IEnumerable<string> Proyectos(string c, int nivel)
        {
            if (Directory.Exists(Path.Combine(c, @"Binaries\Win64")) && Directory.GetFiles(Path.Combine(c, @"Binaries\Win64"), "*-Shipping.exe").Length > 0) yield return Path.GetFileName(c);
            if (nivel < 3) foreach (string d in Directory.GetDirectories(c)) foreach (string p in Proyectos(d, nivel + 1)) yield return p;
        }

        static void PonerUnreal(string ini, int nivel)
        {
            string t = Leer(ini);
            List<string> l = new List<string>(unreal);
            if (nivel > 1) l.Add("sg.ResolutionQuality=75");
            foreach (string par in l)
            {
                string k = par.Substring(0, par.IndexOf('=')), v = par.Substring(par.IndexOf('=') + 1);
                Match m = Regex.Match(t, "^" + Regex.Escape(k) + "=([^\r\n]*)", O);
                if (!m.Success || Lol.Num(m.Groups[1].Value) <= Lol.Num(v)) continue;           // solo claves que ya existen y solo a la baja
                Cambios.Apuntar(false, "unreal", ini + "|" + k, m.Groups[1].Value + "|" + v);
                t = t.Remove(m.Groups[1].Index, m.Groups[1].Length).Insert(m.Groups[1].Index, v);
            }
            Escribir(ini, t);
        }

        // ---------------------------------------------------------------- vuelta atras
        /// <summary>Devuelve lo que se cambio. Con null, en todos los juegos. false si algo no se pudo.</summary>
        public static bool Deshacer(string solo)
        {
            bool todo = true;
            List<string[]> quedan = new List<string[]>();
            HashSet<string> tf2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string[] c in Cambios.Lista(false))
            {
                if (c[0] != "cvar" && c[0] != "unreal") { quedan.Add(c); continue; }
                int i = c[1].LastIndexOf('|'), j = c[2].IndexOf('|');
                string donde = c[1].Substring(0, i), k = c[1].Substring(i + 1), era = c[2].Substring(0, j), puse = c[2].Substring(j + 1);
                if (solo != null && !donde.Equals(solo, StringComparison.OrdinalIgnoreCase)) { quedan.Add(c); continue; }
                try
                {
                    string f = c[0] == "cvar" ? Path.Combine(donde, @"cfg\config.cfg") : donde;
                    if (c[0] == "cvar") tf2.Add(donde);
                    if (!File.Exists(f)) continue;
                    string t = Leer(f);
                    Match m = c[0] == "cvar" ? Regex.Match(t, "^" + Regex.Escape(k) + "[ \t]+\"([^\"\r\n]*)\"[^\r\n]*\r?\n?", O) : Regex.Match(t, "^" + Regex.Escape(k) + "=([^\r\n]*)", O);
                    if (!m.Success || Lol.Num(m.Groups[1].Value) != Lol.Num(puse)) continue;     // lo cambio el usuario: manda lo suyo
                    if (c[0] == "cvar" && era == "") t = t.Remove(m.Index, m.Length);               // no estaba: el juego pone su valor normal
                    else t = t.Remove(m.Groups[1].Index, m.Groups[1].Length).Insert(m.Groups[1].Index, era);
                    Escribir(f, t);
                }
                catch (Exception) { quedan.Add(c); todo = false; }
            }
            foreach (string tf in tf2) try { QuitarBloque(tf); } catch (Exception) { todo = false; }
            Cambios.Quedan(false, quedan);
            return todo;
        }
    }
}
