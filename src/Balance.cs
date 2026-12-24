using System;
using System.Collections.Generic;
using System.Globalization;

namespace VigilanteLoL
{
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

        public static bool Quiere { get { return Datos.Si("comparar", true); } }

        class Jugada
        {
            public DateTime Fecha;
            public double Fps;
            public string Modo = "", Causa = "";        // Modo: "con", "sin" o "" si no vale para comparar
        }

        static DateTime Fecha(string t)
        {
            DateTime d;
            return DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
        }

        /// <summary>
        /// Como se jugo una partida apuntada por el programa. No valen las que quedaron a medias ni las de menos de diez
        /// minutos (hay un punto de FPS cada 10 segundos). Las de antes de la 2.7 no lo dicen: siempre se tocaba todo.
        /// </summary>
        static string Modo(string[] p)
        {
            if (p[6].Split(' ').Length < MINUTOS * 6) return "";
            return p.Length < 8 ? "con" : p[7] == "con" || p[7] == "sin" ? p[7] : "";
        }

        /// <summary>Todas las partidas del juego elegido, la ultima primero.</summary>
        static List<Jugada> Jugadas()
        {
            List<Jugada> r = new List<Jugada>();
            List<string[]> mias = Historia.Partidas();
            DateTime cambio = Fecha(Datos.Texto("gráficos desde " + Juegos.Clave, ""));      // con otros graficos no se puede comparar
            if (!Juegos.EsLol)
            {
                foreach (string[] p in mias)
                {
                    Jugada j = new Jugada();
                    j.Fecha = Fecha(p[0]); j.Fps = Lol.Num(p[2]); j.Causa = p[5]; j.Modo = j.Fecha < cambio ? "" : Modo(p);
                    if (j.Fps > 0) r.Add(j);
                }
                return r;
            }
            List<Partida> l = Lol.Historial(60);
            DateTime primera = mias.Count == 0 ? DateTime.MaxValue : Fecha(mias[mias.Count - 1][0]);        // antes no se sabe si estaba abierto
            foreach (Partida p in l)
            {
                Jugada j = new Jugada();
                j.Fecha = p.Fecha; j.Fps = p.Fps;
                string[] mia = mias.Find(delegate(string[] x) { double m = (p.Fecha - Fecha(x[0])).TotalMinutes; return m > -1 && m < 3; });
                if (mia != null) { j.Causa = mia[5]; j.Modo = Modo(mia); }
                // Con el programa cerrado. Si se habia jugado con el poco antes, el PC seguiria limpio: esa no vale.
                else if (p.Fecha > primera && !mias.Exists(delegate(string[] x) { double h = (p.Fecha - Fecha(x[0])).TotalHours; return h > 0 && h < 6; })) j.Modo = "sin";
                // Solo se comparan partidas iguales: cinco contra cinco, con la misma resolucion y los mismos graficos.
                if (p.Personas != 10 || p.Minutos < MINUTOS || p.Tamano != l[0].Tamano || p.Fecha < cambio) j.Modo = "";
                r.Add(j);
            }
            return r;
        }

        /// <summary>
        /// Si a la proxima partida del juego elegido le toca jugarse sin tocar nada. Se decide antes de empezar, para que
        /// con el cliente abierto tampoco se cierre nada.
        /// </summary>
        public static bool TocaControl()
        {
            if (!Quiere) return false;
            List<Jugada> l = Jugadas().FindAll(delegate(Jugada j) { return j.Modo != ""; });
            if (l.Count < CADA - 1) return false;                   // las primeras se juegan como toca
            if (l.FindAll(delegate(Jugada j) { return j.Modo == "sin"; }).Count >= QUIERE) return false;         // ya hay con que comparar
            for (int i = 0; i < CADA - 1; i++) if (l[i].Modo == "sin") return false;
            return true;
        }

        /// <summary>Media de FPS, cuantas partidas y cuanto puede bailar esa media por casualidad (su error, al cuadrado).</summary>
        static double[] Media(List<Jugada> l)
        {
            double s = 0, d = 0;
            foreach (Jugada j in l) s += j.Fps;
            double m = l.Count == 0 ? 0 : s / l.Count;
            foreach (Jugada j in l) d += (j.Fps - m) * (j.Fps - m);
            return new double[] { m, l.Count, l.Count < 2 ? 0 : d / l.Count / (l.Count - 1) };
        }
        static string N(double d) { return d.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Lo que se gana con el programa, en una frase. No da un resultado hasta tener tres partidas de cada clase, y si
        /// la diferencia es menor que lo que varian solas las partidas, lo dice.
        /// </summary>
        public static string Prueba()
        {
            List<Jugada> l = Jugadas();
            double[] con = Media(l.FindAll(delegate(Jugada j) { return j.Modo == "con"; })), sin = Media(l.FindAll(delegate(Jugada j) { return j.Modo == "sin"; }));
            if (sin[1] < QUIERE || con[1] < QUIERE)
                return "Comparando los FPS con el programa y sin él: " + Math.Min(QUIERE, con[1]) + " de " + QUIERE + " partidas con él y " + Math.Min(QUIERE, sin[1]) + " de " + QUIERE + " sin él.";
            double sube = con[0] - sin[0];
            return "Con el programa, " + N(con[0]) + " FPS (" + con[1] + " partidas); sin él, " + N(sin[0]) + " (" + sin[1] + " partidas): "
                + (Math.Abs(sube) < Math.Max(1, 2 * Math.Sqrt(con[2] + sin[2])) ? "sin diferencia clara." : (sube > 0 ? "+" : "") + N(sube) + " FPS.");
        }

        /// <summary>Como fue la semana frente a la anterior, y que freno mas el juego.</summary>
        public static string Semana()
        {
            List<Jugada> l = Jugadas();
            DateTime hoy = DateTime.Now;
            List<Jugada> esta = l.FindAll(delegate(Jugada j) { return (hoy - j.Fecha).TotalDays <= 7; });
            double[] a = Media(esta), b = Media(l.FindAll(delegate(Jugada j) { double d = (hoy - j.Fecha).TotalDays; return d > 7 && d <= 14; }));
            if (a[1] == 0) return "Esta semana todavía no hay partidas medidas.";
            Dictionary<string, int> causas = new Dictionary<string, int>();
            string peor = "";
            int mas = 0;
            foreach (Jugada j in esta)
            {
                if (j.Causa == "") continue;
                int n;
                causas.TryGetValue(j.Causa, out n);
                causas[j.Causa] = ++n;
                if (n > mas) { mas = n; peor = j.Causa; }
            }
            return "Esta semana, " + N(a[0]) + " FPS de media en " + a[1] + (a[1] == 1 ? " partida" : " partidas") + (b[1] > 0 ? "; la anterior, " + N(b[0]) : "") + "."
                + (mas > 1 ? " Lo que más frenó el juego: " + peor + "." : "");
        }
    }
}
