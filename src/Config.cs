using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Opciones del propio LoL, las mismas que se cambian en sus menus. Solo se escriben con el juego y
    /// el cliente cerrados, porque al cerrarse guardan las suyas encima.
    /// </summary>
    static class Config
    {
        static readonly Encoding utf8 = new UTF8Encoding(false);

        static string Archivo(string nombre)
        {
            string c = Lol.Carpeta;
            if (c == null) return null;
            string f = Path.Combine(c, "Config", nombre);
            return File.Exists(f) ? f : null;
        }

        public static bool LolAbierto()
        {
            foreach (Proc p in Foto.Tomar())
                if (p.Nombre.StartsWith("League", StringComparison.OrdinalIgnoreCase) && !p.Nombre.StartsWith("LeagueCrash", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void Escribir(string f, string t)
        {
            if ((File.GetAttributes(Path.GetDirectoryName(f)) & FileAttributes.ReparsePoint) != 0) throw new IOException("la carpeta Config de LoL está desviada");
            string n = f + ".vigilante";
            File.Delete(n);
            File.WriteAllText(n, t, utf8);
            FileAttributes a = File.GetAttributes(f);               // hay quien lo pone de solo lectura: se respeta
            File.SetAttributes(f, a & ~FileAttributes.ReadOnly);
            try { File.Replace(n, f, null); }                       // o queda entero el nuevo o queda entero el viejo
            finally { File.SetAttributes(f, a); }
        }

        // ---------------------------------------------------------------- game.cfg
        static Regex Linea(string clave) { return new Regex(@"^(" + Regex.Escape(clave) + @"[ \t]*=[ \t]*)([^\r\n]*?)([ \t]*\r?)$", RegexOptions.Multiline | RegexOptions.IgnoreCase); }

        public static string Leer(string clave)
        {
            string f = Archivo("game.cfg");
            if (f == null) return null;
            Match m = Linea(clave).Match(Lol.LeerAbierto(f, 1 << 20));
            return m.Success ? m.Groups[2].Value.Trim() : null;
        }

        // Lo que mas cuesta dibujar, de mas a menos. Cada clave solo se cambia si ya existe y solo a la baja.
        public const string LISTA = "2";                            // cambia cuando cambia la lista: asi llega a quien ya la tenia
        static readonly string[] rapido = {
            "ShadowQuality=0", "EnvironmentQuality=0", "EffectsQuality=0", "CharacterQuality=0", "EnableFXAA=0", "CharacterInking=0",
            "EnableHUDAnimations=0", "EnableGrassSwaying=0", "PerPixelPointLighting=0", "ShowGodray=0", "EnableScreenShake=0", "WaitForVerticalSync=0", "HideEyeCandy=1" };

        /// <summary>Nivel aplicado ahora: 0 los tuyos, 1 rapido, 2 rapido y con menos resolución.</summary>
        public static int Nivel { get { int n; return int.TryParse(Datos.Texto("gráficos", "0"), out n) ? n : 0; } }

        /// <summary>Devuelve un mensaje para el usuario.</summary>
        public static string Graficos(int nivel)
        {
            string f = Archivo("game.cfg");
            if (f == null) return "No se encontró la configuración de LoL. Juega una partida primero.";
            if (Estorba()) return "Ahora no se puede: termina la partida" + (Datos.Si("gráficos con LoL cerrado", false) ? " y cierra el cliente de LoL." : ".");
            return AplicarGraficos(f, nivel);
        }

        /// <summary>El juego lee sus graficos al abrirse: con el cliente abierto se pueden cambiar, en partida no.</summary>
        public static bool Estorba()
        {
            if (Datos.Si("gráficos con LoL cerrado", false)) return LolAbierto();
            return Foto.Tomar().Exists(delegate(Proc p) { return p.Nombre.Equals(Lol.JUEGO, StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>
        /// Tras una partida: true si todos los valores han vuelto justo a como estaban. Eso no lo hace una persona:
        /// es el cliente, que los guardo encima. Desde entonces se cambian solo con LoL cerrado.
        /// </summary>
        public static bool LosDeshizo()
        {
            int vueltos = 0, todos = 0;
            foreach (string[] c in Cambios.Lista(false))
            {
                if (c[0] != "cfg") continue;
                todos++;
                if (Leer(c[1]) == c[2].Substring(0, c[2].IndexOf('|'))) vueltos++;
            }
            return todos > 2 && vueltos == todos;
        }

        public static string AplicarGraficos(string f, int nivel)
        {
            int antes = Nivel;
            if (!Deshacer()) return "No se pudo leer la configuración de LoL.";
            string t = File.ReadAllText(f);
            string[] menos = nivel > 1 ? MenosResolucion() : new string[0];
            if (nivel > 0)
            {
                List<string> l = new List<string>(rapido);
                l.AddRange(menos);
                foreach (string par in l)
                {
                    string k = par.Substring(0, par.IndexOf('=')), v = par.Substring(par.IndexOf('=') + 1);
                    Match m = Linea(k).Match(t);
                    if (!m.Success || (k == "HideEyeCandy" ? Lol.Num(m.Groups[2].Value) >= Lol.Num(v) : Lol.Num(m.Groups[2].Value) <= Lol.Num(v))) continue;
                    Cambios.Apuntar(false, "cfg", k, m.Groups[2].Value.Trim() + "|" + v);
                    t = Linea(k).Replace(t, delegate(Match x) { return x.Groups[1].Value + v + x.Groups[3].Value; }, 1);
                }
                Escribir(f, t);
            }
            Datos.Poner("gráficos", nivel); Datos.Poner("gráficos lista", LISTA);
            if (nivel != antes) VigilanteLoL.Graficos.Cambio(Juegos.LOL);
            string r = nivel == 0 ? "Gráficos de LoL como los tenías." : nivel == 1 ? "Gráficos de LoL en modo rápido." : menos.Length == 0 ? "Gráficos de LoL en modo rápido. La resolución de tu pantalla no se puede bajar." : "Gráficos de LoL en modo rápido y con menos resolución.";
            Datos.Anotar(r);
            return r;
        }

        static string[] MenosResolucion()
        {
            double w = Lol.Num(Leer("Width")), h = Lol.Num(Leer("Height"));
            if (h > 900 && Math.Abs(w / h - 16.0 / 9) < 0.02) return new string[] { "Width=1600", "Height=900" };
            if (h > 720 && Math.Abs(w / h - 16.0 / 9) < 0.02) return new string[] { "Width=1280", "Height=720" };
            if (h > 800 && Math.Abs(w / h - 1.6) < 0.02) return new string[] { "Width=1280", "Height=800" };
            return new string[0];
        }

        /// <summary>Devuelve a game.cfg los valores que habia antes de tocarlo.</summary>
        public static bool Deshacer()
        {
            string f = Archivo("game.cfg");
            List<string[]> quedan = new List<string[]>(), mios = new List<string[]>();
            foreach (string[] c in Cambios.Lista(false)) (c[0] == "cfg" ? mios : quedan).Add(c);
            if (mios.Count == 0) return true;
            if (f == null) return false;
            string t = File.ReadAllText(f);
            foreach (string[] c in mios)
            {
                string v = c[2].Substring(0, c[2].IndexOf('|')), puse = c[2].Substring(c[2].IndexOf('|') + 1);
                // Si el usuario lo cambio despues en el juego, manda lo suyo.
                t = Linea(c[1]).Replace(t, delegate(Match x) { return x.Groups[2].Value.Trim() != puse ? x.Value : x.Groups[1].Value + v + x.Groups[3].Value; }, 1);
            }
            Escribir(f, t);
            Cambios.Quedan(false, quedan);
            Datos.Poner("gráficos", 0);
            return true;
        }

        // ---------------------------------------------------------------- opciones del cliente
        static readonly Regex bloque = new Regex(@"^lol-user-experience:[ \t]*\r?\n(?:[ \t]+[^\r\n]*(?:\r?\n|$))+", RegexOptions.Multiline);

        /// <summary>null = no se sabe (el cliente nunca guardo esa opcion).</summary>
        public static bool? Cliente(string clave)
        {
            string f = Archivo("LCULocalPreferences.yaml");
            if (f == null) return null;
            Match b = bloque.Match(Lol.LeerAbierto(f, 1 << 20));
            Match m = Regex.Match(b.Value, @"^[ \t]+" + clave + @":[ \t]*(true|false)", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value == "true" : (bool?)null;
        }

        public static string PonerCliente(string clave, bool valor) { return PonerCliente(clave, valor, true); }

        public static string PonerCliente(string clave, bool valor, bool apuntar)
        {
            string f = Archivo("LCULocalPreferences.yaml");
            return LolAbierto() ? "Cierra LoL y su cliente primero y vuelve a pulsar." : AplicarCliente(f, clave, valor, apuntar);
        }

        public static string AplicarCliente(string f, string clave, bool valor, bool apuntar)
        {
            string t = f == null ? "" : File.ReadAllText(f);
            Match b = bloque.Match(t);
            Regex r = new Regex(@"^([ \t]+" + clave + @":[ \t]*)(true|false)", RegexOptions.Multiline);
            if (!b.Success || !r.IsMatch(b.Value)) return "Cámbialo a mano: en el cliente de LoL, engranaje > General.";
            if (apuntar) Cambios.Apuntar(false, "cliente", clave, r.Match(b.Value).Groups[2].Value);
            string nuevo = r.Replace(b.Value, "$1" + (valor ? "true" : "false"), 1);
            Escribir(f, t.Substring(0, b.Index) + nuevo + t.Substring(b.Index + b.Length));
            return "Listo. Se nota la próxima vez que abras LoL.";
        }

        // ---------------------------------------------------------------- precarga
        static int precargando;

        /// <summary>
        /// Lee los archivos del mapa mientras el usuario esta en el cliente, para que Windows los tenga ya
        /// en memoria cuando empiece la pantalla de carga. Se nota sobre todo con disco duro mecanico.
        /// </summary>
        public static void Precargar()
        {
            string c = Lol.Carpeta;
            if (c == null || Interlocked.Exchange(ref precargando, 1) == 1) return;
            // Como mucho la mitad de la RAM libre, para no estorbar al propio juego.
            long tope = (long)Math.Min(Nativo.Memoria().Libre / 2, 3UL << 30);
            Thread h = new Thread(delegate()
            {
                long leido = 0;
                int baja = 1;                                       // prioridad de disco baja: primero lee el cliente de LoL
                Nativo.NtSetInformationThread(Nativo.GetCurrentThread(), 22, ref baja, 4);
                try
                {
                    string juego = Path.Combine(c, "Game");
                    List<string> l = new List<string>();
                    foreach (string p in new string[] { "*.exe", "*.dll" }) l.AddRange(Directory.GetFiles(juego, p));
                    string datos = Path.Combine(juego, @"DATA\FINAL");
                    foreach (string p in new string[] { "Bootstrap*.wad.client", "DATA.wad.client", "ShaderCache*.wad.client", "UI*.wad.client", @"Maps\Shipping\Common*.wad.client", @"Maps\Shipping\Map11*.wad.client" })
                    {
                        string d = Path.Combine(datos, Path.GetDirectoryName(p));
                        if (Directory.Exists(d)) l.AddRange(Directory.GetFiles(d, Path.GetFileName(p)));
                    }
                    byte[] b = new byte[1 << 20];
                    foreach (string f in l)
                        using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan))
                        {
                            int n;
                            while ((n = s.Read(b, 0, b.Length)) > 0)
                            {
                                leido += n;
                                if (leido > tope) return;
                            }
                        }
                }
                catch { }
                finally
                {
                    precargando = 0;
                    if (leido > 0) Datos.Anotar("Preparados " + (leido >> 20).ToString(CultureInfo.InvariantCulture) + " MB de LoL en memoria para que cargue antes.");
                }
            });
            h.IsBackground = true;
            h.Priority = ThreadPriority.Lowest;
            h.Start();
        }
    }
}
