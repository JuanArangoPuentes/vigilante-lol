using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VigilanteLoL
{
    /// <summary>Partidas medidas por el programa. Las de LoL estan ademas en sus propios registros.</summary>
    static class Historia
    {
        static string Ruta { get { return Path.Combine(Datos.Carpeta, "partidas.txt"); } }

        /// <summary>Una linea por partida: fecha, juego, media, minimo, tirones, causa y los FPS de cada 10 segundos.</summary>
        public static void Guardar(DateTime cuando, List<double> fps, Resumen r)
        {
            StringBuilder s = new StringBuilder();
            foreach (double f in fps) s.Append(s.Length > 0 ? " " : "").Append(f.ToString("0", CultureInfo.InvariantCulture));
            try
            {
                List<string> l = new List<string>(File.Exists(Ruta) ? File.ReadAllLines(Ruta, Encoding.UTF8) : new string[0]);
                l.Add(cuando.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\t" + Juegos.Clave + "\t" + r.Media.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + r.Minimo.ToString("0", CultureInfo.InvariantCulture) + "\t" + r.Trabas + "\t" + r.Causa + "\t" + s);
                if (l.Count > 60) l.RemoveRange(0, l.Count - 60);
                File.WriteAllLines(Ruta, l.ToArray(), Encoding.UTF8);
            }
            catch (Exception e) { Datos.Anotar("No pude guardar la partida: " + e.Message); }
        }

        /// <summary>Partidas del juego elegido, la ultima primero: {fecha, juego, media, minimo, tirones, causa, serie}.</summary>
        public static List<string[]> Partidas()
        {
            List<string[]> l = new List<string[]>();
            try
            {
                if (File.Exists(Ruta))
                    foreach (string t in File.ReadAllLines(Ruta, Encoding.UTF8)) { string[] c = t.Split('\t'); if (c.Length == 7 && c[1] == Juegos.Clave) l.Insert(0, c); }
            }
            catch (IOException) { }
            return l;
        }

        /// <summary>Partidas para el diagnostico. Las de LoL salen de sus registros, que tienen mas datos.</summary>
        public static List<Partida> Jugadas(int cuantas)
        {
            if (Juegos.EsLol) return Lol.Historial(cuantas);
            List<Partida> l = new List<Partida>();
            foreach (string[] c in Partidas())
            {
                if (l.Count >= cuantas) break;
                Partida p = new Partida();
                DateTime.TryParse(c[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out p.Fecha);
                p.Fps = Lol.Num(c[2]);
                l.Add(p);
            }
            return l;
        }

        /// <summary>FPS de la ultima partida del juego elegido, uno cada 10 segundos.</summary>
        public static double[] Ultima()
        {
            List<double> r = new List<double>();
            if (Juegos.EsLol) foreach (Muestra m in Lol.UltimaPartida()) r.Add(m.Fps);
            List<string[]> l = Partidas();
            if (r.Count == 0 && l.Count > 0) foreach (string f in l[0][6].Split(' ')) r.Add(Lol.Num(f));
            return r.ToArray();
        }
    }
}