using System;
using System.Collections.Generic;
using System.Globalization;

namespace VigilanteLoL
{
    /// <summary>Una partida del juego elegido, con lo que se sabe de ella.</summary>
    class Jugada
    {
        public DateTime Fecha;
        public double Fps, Minimo;
        public int Tirones;
        public double[] Serie = new double[0];          // los FPS de cada 10 segundos
        public string Modo = "", Causa = "";            // Modo: "con", "sin" o "" si no vale para comparar
        public string Mapa = "";                        // solo en LoL; en los demas juegos no se sabe
        public bool? Abierto;                           // si el programa estaba abierto; null, no se sabe
    }

    /// <summary>Las partidas con el programa frente a las jugadas sin el, contando solo los mapas que hay de las dos clases.</summary>
    class Comparacion
    {
        public int NumCon, NumSin;
        public double Con, Sin, Error;                  // las medias, y lo que puede bailar su diferencia por casualidad
    }

    /// <summary>
    /// Cuentas sobre las partidas guardadas: si jugar con el programa cambia algo de verdad, y como va la semana.
    /// En LoL salen de los registros del propio juego, que apunta los FPS de todas las partidas, tambien de las que se
    /// jugaron con el programa cerrado: esas son las que sirven para comparar. Si no hay, o en los demas juegos, de
    /// vez en cuando se deja una partida sin tocar nada.
    /// </summary>
    static class Balance
    {
        /// <summary>Como mucho una de cada cuatro se deja sin tocar, y solo hasta tener tres con las que comparar.</summary>
        const int CADA = 4, QUIERE = 3, MINUTOS = 10;
        /// <summary>Cuantas veces lo que baila sola una diferencia hay que pasar para darla por buena. Con tan pocas partidas, dos no bastan.</summary>
        const double ERRORES = 3;

        public static bool Quiere { get { return Datos.Si("comparar", true); } }

        /// <summary>
        /// Como se jugo una partida apuntada por el programa. No valen las que quedaron a medias ni las de menos de diez
        /// minutos (hay un punto de FPS cada 10 segundos). Las de antes de la 2.7 no lo dicen: siempre se tocaba todo.
        /// </summary>
        static string Modo(string[] p)
        {
            if (p[6].Split(' ').Length < MINUTOS * 6) return "";
            return p.Length < 8 ? "con" : p[7] == "con" || p[7] == "sin" ? p[7] : "";
        }

        static double[] Serie(string t) { return Array.ConvertAll(t.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), new Converter<string, double>(Lol.Num)); }

        /// <summary>Las partidas del juego elegido, la ultima primero.</summary>
        public static List<Jugada> Jugadas()
        {
            List<Jugada> r = new List<Jugada>();
            List<string[]> mias = Historia.Partidas();
            DateTime cambio = Historia.Fecha(Datos.Texto("gráficos desde " + Juegos.Clave, ""));      // con otros graficos no se puede comparar
            if (!Juegos.EsLol)
            {
                foreach (string[] p in mias)
                {
                    Jugada j = new Jugada();
                    j.Fecha = Historia.Fecha(p[0]); j.Fps = Lol.Num(p[2]); j.Causa = p[5]; j.Modo = j.Fecha < cambio ? "" : Modo(p);
                    j.Minimo = Lol.Num(p[3]); j.Tirones = (int)Lol.Num(p[4]); j.Serie = Serie(p[6]); j.Abierto = true;
                    if (j.Fps > 0) r.Add(j);
                }
                return r;
            }
            List<Partida> l = Lol.Historial(60);
            DateTime primera = mias.Count == 0 ? DateTime.MaxValue : Historia.Fecha(mias[mias.Count - 1][0]);        // antes no se sabe si estaba abierto
            foreach (Partida p in l)
            {
                Jugada j = new Jugada();
                j.Fecha = p.Fecha; j.Fps = p.Fps; j.Minimo = p.Minimo; j.Tirones = p.Tirones; j.Serie = p.Serie; j.Mapa = p.Mapa;
                string[] mia = Historia.De(mias, p.Fecha);
                if (mia != null) { j.Causa = mia[5]; j.Modo = Modo(mia); j.Abierto = true; }
                else if (p.Fecha > primera) j.Abierto = false;
                // Con el programa cerrado. Si se habia jugado con el poco antes, el PC seguiria limpio: esa no vale.
                if (j.Abierto == false && !mias.Exists(delegate(string[] x) { double h = (p.Fecha - Historia.Fecha(x[0])).TotalHours; return h > 0 && h < 6; })) j.Modo = "sin";
                // Solo se comparan partidas iguales: cinco contra cinco, con la misma resolucion y los mismos graficos. El mapa cambia
                // de una a otra: de eso se ocupa Comparar.
                if (p.Personas != 10 || p.Minutos < MINUTOS || p.Tamano != l[0].Tamano || p.Fecha < cambio) j.Modo = "";
                r.Add(j);
            }
            return r;
        }

        /// <summary>
        /// Si a la proxima partida del juego elegido le toca jugarse sin tocar nada. Se decide antes de empezar, para que
        /// con el cliente abierto tampoco se cierre nada.
        /// </summary>
        public static bool TocaControl() { return Quiere && Juegos.SeMide && TocaControl(Jugadas()); }
        public static bool TocaControl(List<Jugada> todas)
        {
            List<Jugada> l = todas.FindAll(delegate(Jugada j) { return j.Modo != ""; });
            if (l.Count < CADA - 1) return false;                   // las primeras se juegan como toca
            if (l.FindAll(delegate(Jugada j) { return j.Modo == "sin"; }).Count >= QUIERE) return false;         // ya hay con que comparar
            for (int i = 0; i < CADA - 1; i++) if (l[i].Modo == "sin") return false;
            return true;
        }

        /// <summary>Media de FPS, cuantas partidas y cuanto se apartan de ella entre todas (al cuadrado).</summary>
        static double[] Media(List<Jugada> l)
        {
            double s = 0, d = 0;
            foreach (Jugada j in l) s += j.Fps;
            double m = l.Count == 0 ? 0 : s / l.Count;
            foreach (Jugada j in l) d += (j.Fps - m) * (j.Fps - m);
            return new double[] { m, l.Count, d };
        }
        static double[] Media(List<Jugada> l, string modo) { return Media(l.FindAll(delegate(Jugada j) { return j.Modo == modo; })); }
        static string N(double d) { return d.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Compara cada partida con las de su mismo mapa: en LoL unos dan diez FPS mas que otros, y con tres partidas basta con
        /// que caigan en los pesados para que parezca que el programa hace algo. Un mapa que solo se jugo de una de las dos
        /// maneras no sirve y no cuenta. Lo que puede bailar la diferencia se saca de todas las partidas a la vez y descontando
        /// los mapas: si se sacara de cada clase por su lado, tres partidas parecidas entre si darian casi cero, y cualquier
        /// diferencia pareceria clara.
        /// </summary>
        public static Comparacion Comparar(List<Jugada> l)
        {
            Comparacion r = new Comparacion();
            HashSet<string> mapas = new HashSet<string>();
            foreach (Jugada j in l) if (j.Modo != "") mapas.Add(j.Mapa);
            List<double[]> cada = new List<double[]>();                 // por mapa: lo que pesa y las dos medias
            double pesan = 0, baila = 0;
            foreach (string mapa in mapas)
            {
                List<Jugada> aqui = l.FindAll(delegate(Jugada j) { return j.Mapa == mapa; });
                double[] con = Media(aqui, "con"), sin = Media(aqui, "sin");
                if (con[1] == 0 || sin[1] == 0) continue;
                double peso = con[1] * sin[1] / (con[1] + sin[1]);
                cada.Add(new double[] { peso, con[0], sin[0] });
                pesan += peso; baila += con[2] + sin[2]; r.NumCon += (int)con[1]; r.NumSin += (int)sin[1];
            }
            if (cada.Count == 0) return r;
            foreach (double[] m in cada) { r.Con += m[0] * m[1] / pesan; r.Sin += m[0] * m[2] / pesan; }
            foreach (double[] m in cada) baila += m[0] * Math.Pow(m[1] - m[2] - (r.Con - r.Sin), 2);
            r.Error = Math.Sqrt(baila / Math.Max(1, r.NumCon + r.NumSin - cada.Count - 1) / pesan);
            return r;
        }

        static string Faltan(double con, double sin) { return Math.Min(QUIERE, con) + " de " + QUIERE + " partidas con él y " + Math.Min(QUIERE, sin) + " de " + QUIERE + " sin él."; }

        /// <summary>
        /// Lo que se gana con el programa, en una frase. No da un resultado hasta tener tres partidas de cada clase en los mismos
        /// mapas, y si la diferencia es menor que lo que varian solas las partidas, lo dice. Vacio si ese juego no se puede medir.
        /// </summary>
        public static string Prueba() { return Juegos.SeMide ? Prueba(Jugadas()) : ""; }
        public static string Prueba(List<Jugada> l)
        {
            double con = Media(l, "con")[1], sin = Media(l, "sin")[1];
            if (con < QUIERE || sin < QUIERE) return "Comparando los FPS con el programa y sin él: " + Faltan(con, sin);
            Comparacion c = Comparar(l);
            if (c.NumCon < QUIERE || c.NumSin < QUIERE) return "Comparando los FPS con el programa y sin él: en los mismos mapas hay " + Faltan(c.NumCon, c.NumSin);
            double sube = c.Con - c.Sin;
            return "Con el programa, " + N(c.Con) + " FPS (" + Frase.N(c.NumCon, "partida", "partidas") + "); sin él, " + N(c.Sin) + " (" + Frase.N(c.NumSin, "partida", "partidas") + "): "
                + (Math.Abs(sube) < Math.Max(1, ERRORES * c.Error) ? "sin diferencia clara." : (sube > 0 ? "+" : "") + N(sube) + " FPS.");
        }

        /// <summary>Como fue la semana frente a la anterior, y que freno mas el juego. Vacio si ese juego no se puede medir.</summary>
        public static string Semana() { return Juegos.SeMide ? Semana(Jugadas(), DateTime.Now) : ""; }
        public static string Semana(List<Jugada> l, DateTime hoy)
        {
            List<Jugada> esta = l.FindAll(delegate(Jugada j) { return (hoy - j.Fecha).TotalDays <= 7; });
            double[] a = Media(esta), b = Media(l.FindAll(delegate(Jugada j) { double d = (hoy - j.Fecha).TotalDays; return d > 7 && d <= 14; }));
            if (a[1] == 0) return "Esta semana todavía no hay partidas medidas.";
            Dictionary<string, int> causas = new Dictionary<string, int>();
            string peor = "";
            int mas = 0;
            foreach (Jugada j in esta)
            {
                if (j.Causa == "" || j.Causa == Historia.RELLENO) continue;
                int n;
                causas.TryGetValue(j.Causa, out n);
                causas[j.Causa] = ++n;
                if (n > mas) { mas = n; peor = j.Causa; }
            }
            return "Esta semana, " + N(a[0]) + " FPS de media en " + Frase.N(a[1], "partida", "partidas") + (b[1] > 0 ? "; la anterior, " + N(b[0]) : "") + "."
                + (mas > 1 ? " Lo que más frenó el juego: " + peor + "." : "");
        }
    }
}
