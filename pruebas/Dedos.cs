using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// prueba.exe dedo: la mano del mago gira hasta donde le toca, y es lo unico que se mueve. Con la ventana delante se la ve llegar;
    /// si no, salta a su sitio sin gastar nada. Va fuera de la pantalla.
    /// </summary>
    static class Dedos
    {
        class Muda : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }
        }
        static int fallos;
        static void Ver(string que, bool ok, string dato = null) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que + (dato == null ? "" : "  (" + dato + ")")); if (!ok) fallos++; }
        static object Campo(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
        static bool Gira(Dedo d) { return Campo(d, "reloj") != null; }
        static Bitmap Foto(Control c) { Bitmap b = new Bitmap(c.Width, c.Height); c.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); return b; }

        /// <summary>Deja correr el giro. Devuelve por donde ha ido pasando, y a mitad de camino hace lo que se le diga.</summary>
        static List<double> Girar(Dedo d, out long tarda, Action enMedio)
        {
            List<double> l = new List<double>(); Stopwatch t = Stopwatch.StartNew(); l.Add(d.Grados);
            while (Gira(d) && t.ElapsedMilliseconds < 3000)
            {
                Application.DoEvents(); if (d.Grados != l[l.Count - 1]) l.Add(d.Grados);
                if (enMedio != null && t.ElapsedMilliseconds > 90 && Gira(d)) { enMedio(); enMedio = null; }
                Thread.Sleep(1);
            }
            tarda = t.ElapsedMilliseconds; return l;
        }
        /// <summary>Los puntos que cambian entre dos fotos, dentro y fuera del circulo por el que pasa la mano.</summary>
        static void Cambia(Bitmap a, Bitmap b, float cx, float cy, float r, out int dentro, out int fuera)
        {
            dentro = fuera = 0;
            for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) { if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) dentro++; else fuera++; }
        }

        public static int Probar()
        {
            if (!Datos.Simular) { Console.WriteLine("Hace falta PANAS_SIMULAR=1, y sin permisos de administrador."); return 2; }
            using (Form f = new Muda())
            {
                f.FormBorderStyle = FormBorderStyle.None; f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-6000, -6000); f.ShowInTaskbar = false; f.BackColor = Tema.Fondo;
                Instrumento i = new Instrumento(); Pasos p = new Pasos(); p.Left = i.Width; f.Controls.Add(i); f.Controls.Add(p); f.ClientSize = new Size(p.Right, p.Height); f.Show(); Application.DoEvents();
                Dedo di = (Dedo)Campo(i, "dedo"), dp = (Dedo)Campo(p, "dedo"); double foto = di.Grados;
                Ver("sin datos señala como en la foto", foto == Mago.DEDO, foto + "°");

                // ------------------------------------------------ con otra cosa delante, por ejemplo un juego
                i.Poner(60, 40, 80, "FPS", "", 0);
                Ver("sin la ventana delante, salta a su sitio y no gasta nada", !Gira(di) && di.Grados == 90, di.Grados + "°");

                // ------------------------------------------------ con la ventana delante
                Dedo.SeVe = delegate { return true; };
                foreach (int fps in new int[] { 110, 95, 8, 60, 61 })
                {
                    double a = di.Grados, b = 180 - 180 * fps / 120.0; long ms; i.Poner(fps, 40, 80, "FPS", "", 0);
                    List<double> l = Girar(di, out ms, null); double pasa = 0; foreach (double g in l) pasa = Math.Max(pasa, (g - b) * Math.Sign(b - a));
                    Ver("a " + fps + " FPS gira hasta su raya, sin saltos y sin hacer esperar", l.Count >= 8 && l[l.Count - 1] == b && ms <= 720 && pasa <= .12 * Math.Abs(b - a) + .01,
                        string.Format("de {0:0.#}° a {1:0.#}° en {2} pasos y {3} ms; se pasa {4:0.0}° y vuelve", a, b, l.Count - 1, ms, pasa));
                }
                // Le cambian el sitio a mitad de camino: sigue desde donde va.
                i.Poner(110, 40, 80, "FPS", "", 0); double en = 0; long nada; double salta = 0; List<double> dos;
                Girar(di, out nada, delegate { en = di.Grados; i.Poner(20, 40, 80, "FPS", "", 0); salta = Math.Abs(di.Grados - en); });
                Ver("si le cambian el sitio a mitad de camino, sigue desde donde va", en > 15 && en < 88.5 && salta == 0 && di.Grados == 150, string.Format("iba por {0:0}°", en));

                // ------------------------------------------------ el instalador: gira el dedo, las opciones no
                float e = p.Height / 460f; Bitmap antes = null, medio = null, fin; p.Actual = 1; Girar(dp, out nada, null); p.Actual = 4; antes = Foto(p);
                dos = Girar(dp, out nada, delegate { medio = Foto(p); }); fin = Foto(p);
                int d1 = 0, f1 = 0, d2 = 0, f2 = 0; float radio = (Mago.R * .965f + 28) * e; if (medio != null) { Cambia(antes, medio, 128 * e, 304 * e, radio, out d1, out f1); Cambia(medio, fin, 128 * e, 304 * e, radio, out d2, out f2); }
                Ver("en el instalador gira el dedo de un paso a otro", medio != null && dos.Count >= 8 && d1 > 2000 && d2 > 2000, dos.Count - 1 + " pasos");
                Ver("y los pasos no se mueven del sitio", medio != null && f1 == 0 && f2 == 0, f1 + f2 + " puntos distintos fuera de la mano");

                // ------------------------------------------------ lo que cuesta
                Dedo.SeVe = delegate { return false; };
                foreach (Control c in new Control[] { i, p })
                    using (Bitmap b = new Bitmap(c.Width, c.Height)) using (Graphics g = Graphics.FromImage(b))
                    {
                        MethodInfo pinta = c.GetType().GetMethod("Pintar", BindingFlags.NonPublic | BindingFlags.Instance); Rectangle todo = new Rectangle(0, 0, c == i ? 8 : c.Width, c.Height); object[] con = { g, todo };
                        pinta.Invoke(c, con); Process yo = Process.GetCurrentProcess(); TimeSpan cpu = yo.TotalProcessorTime; const int N = 120;
                        for (int k = 0; k < N; k++) { if (c == i) i.Poner(k % 2 == 0 ? 30 : 90, 40, 80, "FPS", "", 0); else p.Actual = k % 5; pinta.Invoke(c, con); }
                        yo.Refresh(); double ms = (yo.TotalProcessorTime - cpu).TotalMilliseconds / N;
                        Ver(c == i ? "cada paso del giro cuesta poco en el panel" : "y en el instalador", ms < 12, ms.ToString("0.0") + " ms de procesador");
                    }
                f.Close(); Ver("y al cerrar no queda nada en marcha", !Gira(di) && !Gira(dp));
            }
            Console.WriteLine(fallos == 0 ? "TODO BIEN" : "FALLOS: " + fallos);
            return fallos;
        }
    }
}
