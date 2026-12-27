using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// Graficos del juego elegido. LoL va por su cuenta (Config). De los demas se conocen cinco familias:
    /// Team Fortress 2 (archivo de arranque), el motor Unreal (archivo de ajustes), el motor Unity (registro del
    /// usuario), Minecraft (options.txt) y Roblox (su archivo de ajustes). Solo se cambian opciones normales del
    /// juego, con el juego cerrado, y se apunta como estaban para devolverlas.
    /// </summary>
    static class Graficos
    {
        const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline;

        static string Llave { get { return "gráficos " + Juegos.Clave; } }
        public static int Nivel { get { int n; return Juegos.EsLol ? Config.Nivel : int.TryParse(Datos.Texto(Llave, "0"), out n) ? n : 0; } }
        /// <summary>Se sabe cambiar los graficos de este juego.</summary>
        public static bool Hay
        {
            get
            {
                if (Juegos.EsLol) return Lol.Carpeta != null;
                string c = Juegos.Carpeta;
                return Tf2(c) != null || Unreal(c) != null || Unity(c) != null || Mine(c) != null || Roblox(c) != null;
            }
        }
        /// <summary>Ya se decidio una vez, por el programa o por el usuario.</summary>
        public static bool Decidido { get { return Datos.Texto(Juegos.EsLol ? "gráficos" : Llave, "") != ""; } }

        public static bool Estorba() { return Juegos.EsLol ? Config.Estorba() : Juegos.Buscar(Foto.Tomar()) != null || (Roblox(Juegos.Carpeta) != null && RobloxAbierto()); }
        /// <summary>Al cerrar su ventana se queda junto al reloj, y al salir de ahi guarda sus ajustes encima.</summary>
        static bool RobloxAbierto() { return Foto.Tomar().Exists(delegate(Proc p) { return p.Sesion == Reglas.MiSesion && p.Nombre.StartsWith("RobloxPlayer", StringComparison.OrdinalIgnoreCase); }); }

        /// <summary>0 como los tenia, 1 rapidos, 2 rapidos y con menos resolucion. Devuelve un mensaje para el usuario.</summary>
        public static string Poner(int nivel)
        {
            if (Juegos.EsLol) return Config.Graficos(nivel);
            string c = Juegos.Carpeta;
            if (Estorba()) return "Ahora no se puede: cierra " + Juegos.Nombre + " primero" + (Roblox(c) != null ? ", también desde su icono junto al reloj." : ".");
            string tf = Tf2(c), ini = tf == null ? Unreal(c) : null;
            string uni = tf == null && ini == null ? Unity(c) : null, mine = tf == null && ini == null && uni == null ? Mine(c) : null;
            string rbx = tf == null && ini == null && uni == null && mine == null ? Roblox(c) : null;
            string donde = tf ?? ini ?? uni ?? mine ?? rbx;
            if (donde == null) return "No se sabe cambiar los gráficos de este juego.";
            if (Datos.Ajeno(c)) return "Listo (simulado).";
            Deshacer(donde);
            if (nivel > 0)
            {
                if (tf != null) PonerTf2(tf, nivel);
                else if (ini != null) PonerUnreal(ini, nivel);
                else if (uni != null) PonerUnity(uni, nivel);
                else if (mine != null) PonerMine(mine, nivel);
                else PonerRoblox(rbx, nivel);
            }
            if (nivel != Nivel) Cambio(Juegos.Clave);
            Datos.Poner(Llave, nivel);
            string r = "Gráficos de " + Juegos.Nombre + (nivel == 0 ? " como los tenías." : nivel == 1 || rbx != null ? " en modo rápido." : mine != null ? " en modo rápido y viendo menos lejos." : " en modo rápido y con menos resolución.");
            Datos.Anotar(r);
            return r;
        }

        /// <summary>Apunta desde cuando se juega con estos graficos: las partidas de antes no se comparan con las de ahora.</summary>
        public static void Cambio(string juego) { Datos.Poner("gráficos desde " + juego, DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)); }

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
                if (c[0] != "cvar" && c[0] != "unreal" && c[0] != "roblox" && c[0] != "mine") continue;
                string donde = c[1].Substring(0, c[1].LastIndexOf('|')), carpeta = Path.GetDirectoryName(donde) + "\\";
                Match m = Regex.Match(donde, @"\\([^\\]+)\\Saved\\Config\\", O);
                if (foto == null) foto = Foto.Tomar();
                Proc p = foto.Find(delegate(Proc x)
                {
                    if (x.Sesion != Reglas.MiSesion || Reglas.EsDeRiot(x)) return false;
                    if (c[0] == "roblox") return x.Nombre.StartsWith("RobloxPlayer", StringComparison.OrdinalIgnoreCase);
                    if (c[0] == "mine") return Regex.IsMatch(x.Nombre, "^javaw?$", O) && Foto.Ventanas(true).ContainsKey(x.Pid);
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

        // ---------------------------------------------------------------- motor Unity
        static readonly Dictionary<string, string> unitys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Donde guarda Unity los ajustes de ese juego: cada juego Unity deja en su carpeta un app.info con el
        /// nombre de la empresa y del producto, y esos dos nombres son su sitio en el registro del usuario.
        /// </summary>
        static string Unity(string c)
        {
            if (c == null || c.IndexOf("Riot Games", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            string r;
            lock (unitys) if (unitys.TryGetValue(c, out r)) return r;
            r = null;
            try
            {
                foreach (string d in Directory.GetDirectories(c, "*_Data"))
                {
                    string f = Path.Combine(d, "app.info");
                    if (!File.Exists(f)) continue;
                    string[] l = File.ReadAllLines(f);
                    if (l.Length < 2 || l[0].Trim().Length == 0 || l[1].Trim().Length == 0) continue;
                    string clave = @"Software\" + l[0].Trim() + @"\" + l[1].Trim();
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(clave)) if (k != null) { r = clave; break; }
                    return null;                                    // es Unity, pero aun no se ha abierto: se vuelve a mirar otro dia
                }
            }
            catch (Exception) { }
            lock (unitys) return unitys[c] = r;
        }

        static void PonerUnity(string clave, int nivel)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(clave, true))
            {
                if (k == null) return;
                foreach (string n in k.GetValueNames())
                {
                    if (k.GetValueKind(n) != RegistryValueKind.DWord) continue;
                    int era = (int)k.GetValue(n), pongo = era;
                    if (n.StartsWith("UnityGraphicsQuality", StringComparison.Ordinal) || n.StartsWith("Screenmanager Quality", StringComparison.Ordinal)) pongo = 0;
                    else if (nivel > 1 && (n.StartsWith("Screenmanager Resolution Width", StringComparison.Ordinal) || n.StartsWith("Screenmanager Resolution Height", StringComparison.Ordinal))) pongo = era * 3 / 4;
                    else if (nivel > 1 && n.StartsWith("Screenmanager Resolution Use Native", StringComparison.Ordinal)) pongo = 0;
                    if (pongo >= era) continue;                     // solo a la baja, y lo que ya estaba bajo se respeta
                    Cambios.Apuntar(false, "unity", clave + "|" + n, era.ToString(CultureInfo.InvariantCulture) + "|" + pongo.ToString(CultureInfo.InvariantCulture));
                    k.SetValue(n, pongo, RegistryValueKind.DWord);
                }
            }
        }

        // ---------------------------------------------------------------- Minecraft
        // Nombre de la opcion y el valor para el modo rapido y para el de menos resolucion.
        static readonly string[][] mine = {
            new string[] { "graphicsMode", "0", "0" }, new string[] { "renderDistance", "6", "4" }, new string[] { "simulationDistance", "6", "5" },
            new string[] { "particles", "2", "2" }, new string[] { "ao", "false", "false" }, new string[] { "entityShadows", "false", "false" },
            new string[] { "biomeBlendRadius", "0", "0" }, new string[] { "fancyGraphics", "false", "false" } };

        /// <summary>El options.txt de Minecraft, o null.</summary>
        static string Mine(string c)
        {
            // Solo el de Java. El de la Tienda, Dungeons o Legends son otros juegos y no usan este archivo.
            if (c == null || !Regex.IsMatch(c, "minecraft", O) || Regex.IsMatch(c, "uwp|for windows|bedrock|dungeons|legends|education|story", O)) return null;
            foreach (string d in new string[] { c, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft") })
            {
                string f = Path.Combine(d, "options.txt");
                if (File.Exists(f)) return f;
            }
            return null;
        }

        static void PonerMine(string f, int nivel)
        {
            string t = Leer(f);
            foreach (string[] o in mine)
            {
                string v = nivel > 1 ? o[2] : o[1];
                Match m = Regex.Match(t, "^" + Regex.Escape(o[0]) + ":([^\r\n]*)", O);
                if (!m.Success) continue;                           // solo opciones que ya existen en su archivo
                string hay = m.Groups[1].Value.Trim();
                // Solo a la baja: lo que el usuario ya tenga igual o mas ligero se queda como esta.
                if (v == "false" ? hay != "true" : o[0] == "particles" ? Lol.Num(hay) >= Lol.Num(v) : Lol.Num(hay) <= Lol.Num(v)) continue;      // en particulas, 0 son todas
                Cambios.Apuntar(false, "mine", f + "|" + o[0], hay + "|" + v);
                t = t.Remove(m.Groups[1].Index, m.Groups[1].Length).Insert(m.Groups[1].Index, v);
            }
            Escribir(f, t);
        }

        // ---------------------------------------------------------------- Roblox
        /// <summary>El archivo de ajustes de Roblox, o null.</summary>
        static string Roblox(string c)
        {
            if (c == null || c.IndexOf("roblox", StringComparison.OrdinalIgnoreCase) < 0) return null;
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\GlobalBasicSettings_13.xml");
            return File.Exists(f) ? f : null;
        }

        static void PonerRoblox(string f, int nivel)
        {
            string t = Leer(f);
            // 1 es lo mas ligero. Roblox no guarda la resolucion aqui, asi que los dos niveles dejan lo mismo.
            foreach (string[] o in new string[][] { new string[] { "GraphicsQualityLevel", "1" }, new string[] { "SavedQualityLevel", "1" } })
            {
                Match m = Regex.Match(t, "name=\"" + o[0] + "\">([^<]*)<", O);
                if (!m.Success) continue;
                string hay = m.Groups[1].Value.Trim();
                // En SavedQualityLevel, 0 es "automatica": ahi tambien se pone la mas ligera.
                if (o[0] == "SavedQualityLevel" ? hay == o[1] : Lol.Num(hay) <= Lol.Num(o[1])) continue;
                Cambios.Apuntar(false, "roblox", f + "|" + o[0], hay + "|" + o[1]);
                t = t.Remove(m.Groups[1].Index, m.Groups[1].Length).Insert(m.Groups[1].Index, o[1]);
            }
            Escribir(f, t);
        }

        // ---------------------------------------------------------------- vuelta atras
        /// <summary>Devuelve lo que se cambio. Con null, en todos los juegos. false si algo no se pudo.</summary>
        public static bool Deshacer(string solo)
        {
            bool todo = true;
            List<string[]> hechos = new List<string[]>(), mios = Cambios.Lista(false).FindAll(delegate(string[] c)
            {
                return (c[0] == "cvar" || c[0] == "unreal" || c[0] == "unity" || c[0] == "mine" || c[0] == "roblox") && (solo == null || Donde(c).Equals(solo, StringComparison.OrdinalIgnoreCase));
            });
            // En Unity, el ancho, el alto y «la de la pantalla» van juntos: si la persona ha cambiado uno en el juego, se quedan los tres como estan.
            HashSet<string> tf2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase), suya = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string[] c in mios) if (DeResolucion(c)) try { using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Donde(c))) if (r != null && !Mio(r, c)) suya.Add(Donde(c)); } catch (Exception) { }
            foreach (string[] c in mios)
            {
                if (c[0] == "cvar") tf2.Add(Donde(c));
                try { if (!DeResolucion(c) || !suya.Contains(Donde(c))) Devolver(c); hechos.Add(c); }
                catch (Exception) { todo = false; }                 // queda apuntado, para otra vez
            }
            foreach (string tf in tf2) try { QuitarBloque(tf); } catch (Exception) { todo = false; }
            Cambios.Quitar(false, hechos);
            return todo;
        }

        static string Donde(string[] c) { return c[1].Substring(0, c[1].LastIndexOf('|')); }
        static string Clave(string[] c) { return c[1].Substring(c[1].LastIndexOf('|') + 1); }
        static string Puse(string[] c) { return c[2].Substring(c[2].IndexOf('|') + 1); }
        static bool DeResolucion(string[] c) { return c[0] == "unity" && Regex.IsMatch(Clave(c), "^Screenmanager Resolution (Width|Height|Use Native)", O); }
        /// <summary>Sigue lo que puso el programa.</summary>
        static bool Mio(RegistryKey r, string[] c) { object v = r.GetValue(Clave(c)); return v is int && (int)v == (int)Lol.Num(Puse(c)); }

        /// <summary>Devuelve un valor, salvo que lo haya cambiado la persona: entonces manda lo suyo.</summary>
        static void Devolver(string[] c)
        {
            string donde = Donde(c), k = Clave(c), era = c[2].Substring(0, c[2].IndexOf('|')), puse = Puse(c);
            if (c[0] == "unity")
            {
                using (RegistryKey r = Registry.CurrentUser.OpenSubKey(donde, true)) if (r != null && Mio(r, c)) r.SetValue(k, (int)Lol.Num(era), RegistryValueKind.DWord);
                return;
            }
            string f = c[0] == "cvar" ? Path.Combine(donde, @"cfg\config.cfg") : donde;
            if (!File.Exists(f)) return;
            string t = Leer(f);
            Match m = c[0] == "cvar" ? Regex.Match(t, "^" + Regex.Escape(k) + "[ \t]+\"([^\"\r\n]*)\"[^\r\n]*\r?\n?", O)
                : c[0] == "mine" ? Regex.Match(t, "^" + Regex.Escape(k) + ":([^\r\n]*)", O)
                : c[0] == "roblox" ? Regex.Match(t, "name=\"" + Regex.Escape(k) + "\">([^<]*)<", O)
                : Regex.Match(t, "^" + Regex.Escape(k) + "=([^\r\n]*)", O);
            if (!m.Success) return;
            string ahora = m.Groups[1].Value.Trim();
            if (puse == "false" || puse == "true" ? ahora != puse : Lol.Num(ahora) != Lol.Num(puse)) return;       // las de si o no se comparan por el texto: no son numeros
            if (c[0] == "cvar" && era == "") t = t.Remove(m.Index, m.Length);               // no estaba: el juego pone su valor normal
            else t = t.Remove(m.Groups[1].Index, m.Groups[1].Length).Insert(m.Groups[1].Index, era);
            Escribir(f, t);
        }
    }
}
