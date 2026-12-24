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

        /// <summary>Una linea por partida: fecha, juego, media, minimo, tirones, causa, los FPS de cada 10 segundos y si se toco algo.</summary>
        public static void Guardar(DateTime cuando, List<double> fps, Resumen r)
        {
            StringBuilder s = new StringBuilder();
            foreach (double f in fps) s.Append(s.Length > 0 ? " " : "").Append(f.ToString("0", CultureInfo.InvariantCulture));
            try
            {
                List<string> l = new List<string>(File.Exists(Ruta) ? File.ReadAllLines(Ruta, Encoding.UTF8) : new string[0]);
                l.Add(cuando.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\t" + r.Juego + "\t" + r.Media.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + r.Minimo.ToString("0", CultureInfo.InvariantCulture) + "\t" + r.Trabas + "\t" + r.Causa + "\t" + s + "\t" + (r.Mixta ? "mixta" : r.SinTocar ? "sin" : "con"));
                if (l.Count > 60) l.RemoveRange(0, l.Count - 60);
                File.WriteAllLines(Ruta, l.ToArray(), Encoding.UTF8);
            }
            catch (Exception e) { Datos.Anotar("No se pudo guardar la partida: " + e.Message); }
        }

        public static string RutaMedidas { get { return Path.Combine(Datos.Carpeta, "ultima.txt"); } }

        /// <summary>Guarda cada 10 segundos como iba el PC, para saber despues que freno la partida. Con null empieza de cero.</summary>
        public static void Medida(Muestra m, Medidor d, List<KeyValuePair<Proc, double[]>> gasto)
        {
            try
            {
                if (m == null) { File.WriteAllText(RutaMedidas, "min fps pausa cpu grafica velocidad ramMB disco | lo que mas gasta\r\n", Encoding.UTF8); return; }
                StringBuilder s = new StringBuilder();
                s.AppendFormat(CultureInfo.InvariantCulture, "{0:0.0} {1:0} {2:0} {3:0} {4:0} {5:0} {6} {7:0} |", m.Tiempo / 60, m.Fps, m.Pausa, d.Cpu, d.Grafica, d.Rendimiento, Nativo.Memoria().Libre >> 20, d.DiscoOcupado);
                for (int i = 0; i < gasto.Count && i < 4; i++) s.AppendFormat(CultureInfo.InvariantCulture, " {0} {1:0}%", gasto[i].Key.Nombre, gasto[i].Value[0]);
                File.AppendAllText(RutaMedidas, s.Append("\r\n").ToString(), Encoding.UTF8);
            }
            catch (Exception) { }                                   // medir nunca debe estorbar
        }

        /// <summary>Partidas del juego elegido, la ultima primero: {fecha, juego, media, minimo, tirones, causa, serie, modo}.</summary>
        public static List<string[]> Partidas()
        {
            List<string[]> l = new List<string[]>();
            try
            {
                if (File.Exists(Ruta))
                    foreach (string t in File.ReadAllLines(Ruta, Encoding.UTF8)) { string[] c = t.Split('\t'); if (c.Length >= 7 && c[1] == Juegos.Clave) l.Insert(0, c); }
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