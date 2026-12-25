using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VigilanteLoL
{
    /// <summary>Una partida ya jugada, segun los registros que escribe el propio LoL.</summary>
    class Partida
    {
        public DateTime Fecha;
        public double Fps, Carga, Arranque;     // media de FPS, segundos de pantalla de carga, segundos hasta empezar a cargar
        public double Minimo;
        public int Tirones;                     // trozos de 10 segundos que fueron lentos
        public double[] Serie = new double[0];  // los FPS de cada 10 segundos
        public string Grafica = "", Tamano = "";
        public string Mapa = "";                // el decorado que apunta LoL. Con el mismo PC, unos dan diez FPS mas que otros
        public string Red = "";
        public int Personas;                    // 10 en una partida normal; 1 o 2 en la herramienta de practica
        public double Minutos;
        /// <summary>Las de la herramienta de practica no dicen como va el juego de verdad.</summary>
        public bool DePractica { get { return Personas > 0 && Personas < 6; } }
    }

    /// <summary>
    /// Todo lo que se sabe de LoL sale de archivos de texto que el juego deja en su carpeta. No se
    /// abre, ni se lee, ni se modifica el proceso del juego ni el de Vanguard.
    /// </summary>
    static class Lol
    {
        public const string JUEGO = "League of Legends";
        static string carpeta;

        public static string Carpeta
        {
            get
            {
                if (carpeta != null && Directory.Exists(carpeta)) return carpeta;
                foreach (string c in Candidatas())
                {
                    try { if (Directory.Exists(Path.Combine(c, "Game"))) return carpeta = Path.GetFullPath(c); }
                    catch { }
                }
                return null;
            }
        }

        /// <summary>Donde dice el cliente de Riot que instalo un juego suyo.</summary>
        public static List<string> DeRiot(string producto)
        {
            string meta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata");
            List<string> l = new List<string>();
            try
            {
                foreach (string d in Directory.GetDirectories(meta, producto + ".*"))
                    foreach (string f in Directory.GetFiles(d, "*.product_settings.yaml"))
                    {
                        Match m = Regex.Match(File.ReadAllText(f), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)");
                        if (m.Success) l.Add(m.Groups[1].Value.Trim().Replace('/', '\\'));
                    }
            }
            catch { }
            return l;
        }

        static IEnumerable<string> Candidatas()
        {
            List<string> l = DeRiot("league_of_legends");
            foreach (string u in new string[] { "C", "D", "E", "F", "G" }) l.Add(u + @":\Riot Games\League of Legends");
            return l;
        }

        public static string[] CarpetasPartidas()
        {
            string c = Carpeta;
            if (c == null) return new string[0];
            string g = Path.Combine(c, @"Logs\GameLogs");
            if (!Directory.Exists(g)) return new string[0];
            string[] d = Directory.GetDirectories(g);
            Array.Sort(d, StringComparer.OrdinalIgnoreCase);        // el nombre es la fecha
            Array.Reverse(d);
            return d;
        }

        /// <summary>Muestras de la ultima partida guardada, sin la pantalla de carga.</summary>
        public static List<Muestra> UltimaPartida()
        {
            foreach (string d in CarpetasPartidas())
            {
                Partida p = Una(d);
                if (p != null && p.DePractica) continue;
                List<Muestra> l = Medidas(d);
                if (l.Count > 5) return l;
            }
            return new List<Muestra>();
        }

        static List<Muestra> Medidas(string partida)
        {
            string[] f = Directory.GetFiles(partida, "*_netstats.csv");
            return f.Length == 0 ? new List<Muestra>() : LectorPartida.Todas(f[0]).FindAll(delegate(Muestra m) { return m.Tiempo > 15; });
        }

        /// <summary>Lee un archivo aunque el juego lo tenga abierto escribiendo.</summary>
        public static string LeerAbierto(string f, int maximo)
        {
            using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] b = new byte[(int)Math.Min(s.Length, maximo)];
                int n = 0, k;
                while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k;
                return Encoding.UTF8.GetString(b, 0, n);
            }
        }

        public static double Num(string t)
        {
            double d;
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0;
        }

        static double Segundo(string texto, string marca)
        {
            Match m = Regex.Match(texto, @"^(\d+\.\d+)\|[^\r\n]*" + Regex.Escape(marca), RegexOptions.Multiline);
            return m.Success ? Num(m.Groups[1].Value) : 0;
        }

        /// <summary>Ultimas partidas, sin las de practica. Solo se sacan numeros tecnicos: los registros llevan nombres de jugadores.</summary>
        public static List<Partida> Historial(int cuantas)
        {
            List<Partida> l = new List<Partida>();
            foreach (string d in CarpetasPartidas())
            {
                if (l.Count >= cuantas) break;
                Partida p = Una(d);
                if (p != null && p.Fps > 0 && !p.DePractica) l.Add(p);
            }
            return l;
        }

        static readonly Dictionary<string, Partida> leidas = new Dictionary<string, Partida>();         // una partida acabada ya no cambia: se lee una vez

        /// <summary>Lo que dicen los registros de una partida. Con Fps a cero, no ha terminado; null, no hay registros.</summary>
        static Partida Una(string carpeta)
        {
            try
            {
                string[] f = Directory.GetFiles(carpeta, "*_r3dlog.txt");
                if (f.Length == 0) return null;
                string clave = f[0] + File.GetLastWriteTimeUtc(f[0]).Ticks;
                Partida p;
                lock (leidas) if (leidas.TryGetValue(clave, out p)) return p;
                p = new Partida();
                string t = LeerAbierto(f[0], 8 << 20);
                p.Fecha = File.GetCreationTime(f[0]);
                HashSet<string> sitios = new HashSet<string>();             // solo se cuentan los puestos, no los nombres
                foreach (Match x in Regex.Matches(t, @"ROST\|[^\r\n]*?\b(Team\w+ \d+)\)")) sitios.Add(x.Groups[1].Value);
                p.Personas = sitios.Count;
                Match m = Regex.Match(t, @"Average FPS:\s*([\d.]+)");
                if (!m.Success) return p;
                p.Fps = Num(m.Groups[1].Value);
                double a = Segundo(t, "Loading Started"), b = Segundo(t, "Loading Ended");
                p.Arranque = a;
                if (b > a) p.Carga = b - a;
                m = Regex.Match(t, @"Detected Adapter '([^'\r\n]+)'");
                if (m.Success) p.Grafica = m.Groups[1].Value;
                m = Regex.Match(t, @"InitDevice\(XRes = (\d+), YRes = (\d+)");
                if (m.Success) p.Tamano = m.Groups[1].Value + "x" + m.Groups[2].Value;
                m = Regex.Match(t, @"\bmapskin = (\w+)");
                if (m.Success) p.Mapa = m.Groups[1].Value;
                m = Regex.Match(t, @"^(\d+\.\d+)\|", RegexOptions.Multiline | RegexOptions.RightToLeft);
                if (m.Success) p.Minutos = Num(m.Groups[1].Value) / 60;
                Contar(p, Medidas(carpeta));
                lock (leidas) leidas[clave] = p;
                return p;
            }
            catch (Exception) { return null; }                      // un registro raro no puede parar el programa
        }

        /// <summary>
        /// La media, el minimo y los tirones, con la misma regla que se usa durante la partida: asi una partida da los mismos
        /// numeros en todas partes, tambien si se jugo con el programa cerrado. La media que apunta LoL cuenta la carga.
        /// </summary>
        static void Contar(Partida p, List<Muestra> l)
        {
            List<double> v = new List<double>();
            foreach (Muestra m in l)
            {
                double normal = Vigilante.Mediana(v);
                v.Add(m.Fps);
                if (p.Minimo == 0 || m.Fps < p.Minimo) p.Minimo = m.Fps;
                if (Vigilante.VaLento(m, normal, v.Count, true)) p.Tirones++;
            }
            p.Serie = v.ToArray();
            if (v.Count > 5) p.Fps = Vigilante.Promedio(v);
        }
    }

    /// <summary>Muestra de rendimiento que LoL escribe cada 10 segundos de partida.</summary>
    class Muestra
    {
        public double Fps, Pausa, Tiempo, Ping, Variacion;      // Pausa: lo maximo que pudo durar congelada la imagen, en ms
        public int Perdidos;
        public string Adaptador = "";
    }

    class LectorPartida
    {
        string archivo;
        long leido;
        string resto = "";
        string[] columnas;
        readonly DateTime desde;

        /// <param name="inicio">Cuando arranco el juego: no se leen partidas anteriores.</param>
        public LectorPartida(DateTime inicio) { desde = inicio.AddSeconds(-30); }

        /// <summary>Todas las muestras de una partida ya guardada.</summary>
        public static List<Muestra> Todas(string csv)
        {
            LectorPartida l = new LectorPartida(DateTime.MinValue.AddDays(1));
            l.archivo = csv;
            return l.Nuevas();
        }

        /// <summary>Muestras nuevas desde la ultima vez. Vacio si todavia no hay.</summary>
        public List<Muestra> Nuevas()
        {
            List<Muestra> l = new List<Muestra>();
            try
            {
                if (archivo == null)
                {
                    foreach (string d in Lol.CarpetasPartidas())
                    {
                        if (Directory.GetCreationTime(d) < desde) break;
                        string[] f = Directory.GetFiles(d, "*_netstats.csv");
                        if (f.Length > 0) { archivo = f[0]; break; }
                    }
                    if (archivo == null) return l;
                }
                string t;
                using (FileStream s = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (s.Length <= leido) return l;
                    s.Position = leido;
                    byte[] b = new byte[(int)Math.Min(s.Length - leido, 4 << 20)];
                    int n = s.Read(b, 0, b.Length);
                    leido += n;
                    t = resto + Encoding.ASCII.GetString(b, 0, n);
                }
                int fin = t.LastIndexOf('\n');
                resto = fin < 0 ? t : t.Substring(fin + 1);         // una linea a medio escribir se deja para luego
                if (fin < 0) return l;
                foreach (string linea in t.Substring(0, fin).Split('\n'))
                {
                    string[] c = linea.Trim().Split(',');
                    if (c.Length < 5) continue;
                    if (columnas == null) { columnas = c; continue; }
                    double media = Lol.Num(Campo(c, "game.frametime_average"));
                    if (media <= 0 || Lol.Num(Campo(c, "stats.duration")) > 90) continue;    // la ultima fila es el total
                    Muestra m = new Muestra();
                    m.Fps = 1 / media;
                    // Si todo el desvio de los 10 s viniera de un solo cuadro, ese cuadro duraria esto.
                    double largo = Lol.Num(Campo(c, "stats.duration"));
                    m.Pausa = 1000 * Math.Sqrt(Math.Max(0, Lol.Num(Campo(c, "game.frametime_variance"))) * (largo > 0 ? largo : 10) / media);
                    m.Tiempo = Lol.Num(Campo(c, "game.time"));
                    m.Ping = Lol.Num(Campo(c, "network.rtt_average")) * 1000;
                    m.Variacion = Lol.Num(Campo(c, "network.rtt_jitter")) * 1000;
                    m.Perdidos = (int)Lol.Num(Campo(c, "network.packets_lost"));
                    m.Adaptador = Campo(c, "network.adapter");
                    l.Add(m);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return l;
        }

        string Campo(string[] fila, string nombre)
        {
            int i = Array.IndexOf(columnas, nombre);
            return i >= 0 && i < fila.Length ? fila[i].Trim() : "";
        }
    }
}
