using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Una lista: la marca inclinada de acento, el texto con todos sus renglones, y una raya fina entre una cosa y la siguiente.</summary>
    class Vinetas : Lienzo
    {
        readonly string[] cosas;
        readonly Font letra;
        public Vinetas(Font letra, params string[] cosas) { this.letra = letra; this.cosas = cosas; Text = string.Join("\n", cosas); Contar(Text, null); }
        static int Sangria { get { return Tema.P(22); } }
        /// <summary>Lo que se deja encima y debajo de cada cosa, a escala 1.</summary>
        public int Hueco = 9;
        int Aire { get { return Tema.P(Hueco); } }
        int Alto(string t, int ancho) { return Trazo.MedirParrafo(t, letra, ancho - Sangria).Height; }
        public int AltoPara(int ancho)
        {
            int y = 0;
            foreach (string t in cosas) y += Alto(t, ancho) + 2 * Aire;
            return y;
        }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            g.Clear(Trazo.Suelo(this));
            int y = 0, renglon = Trazo.Asiento(letra)[1], marca = Tema.P(11);
            float d = marca * Trazo.TAN;
            for (int i = 0; i < cosas.Length; i++)
            {
                int alto = Alto(cosas[i], Width);
                float m = y + Aire + (renglon - marca) / 2f, l = Tema.P(4);
                using (SolidBrush b = new SolidBrush(Tema.Acento)) g.FillPolygon(b, new PointF[] { new PointF(d, m), new PointF(d + l, m), new PointF(l, m + marca), new PointF(0, m + marca) });
                Trazo.Parrafo(g, cosas[i], letra, new Rectangle(Sangria, y + Aire, Width - Sangria, alto), Tema.Texto);
                y += alto + 2 * Aire;
                if (i < cosas.Length - 1) Trazo.Cara(g, Tema.Borde, new RectangleF(0, y - Trazo.Raya, Width, Trazo.Raya), 0);
            }
        }
    }

    /// <summary>
    /// Lo que cambio en la version nueva, en una hoja corta y en cristiano. Se ensena una sola vez, la primera vez
    /// que se abre el programa despues de actualizarse.
    /// </summary>
    class Nuevo : Form
    {
        /// <param name="antes">La version que habia puesta.</param>
        public Nuevo(string antes = "")
        {
            AutoScaleMode = AutoScaleMode.None;
            Tema.Medir();                                           // la hoja puede abrirse antes que el panel
            Text = Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(10.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ShowIcon = false;
            StartPosition = FormStartPosition.CenterScreen;
            Tema.Barra(this);

            int borde = Tema.P(26), util = Tema.P(560), sello = Tema.P(72), x = borde + sello + Tema.P(18), pie = Tema.P(60);
            Foto1 logo = new Foto1(sello, 0); logo.Location = new Point(borde, Tema.P(22));
            Label t = Hoja.Titulo("Versión " + Novedades.Version), s = Hoja.Gris("El programa se ha actualizado. Esto es lo que cambia:");
            int alto = Hoja.Alto(t.Text, t.Font, util - x + borde) + Hoja.Alto(s.Text, s.Font, util - x + borde), y = logo.Top + (sello - alto) / 2;
            Hoja.Pon(s, x, Hoja.Pon(t, x, y, util - x + borde), util - x + borde);
            Controls.Add(logo); Controls.Add(t); Controls.Add(s);

            // Lo que cambia va en un hueco que se desplaza: en una pantalla baja no cabe entero, y el boton tiene que verse siempre.
            Panel hueco = new Panel(); hueco.AutoScroll = true; Tema.Oscuro(hueco);
            Vinetas v = new Vinetas(Tema.F(10.5f), Novedades.Cambios(antes));
            y = v.AltoPara(util); v.SetBounds(0, 0, util, y); hueco.Controls.Add(v);
            // Lo que le pasaba a ESTE equipo y ya no. A quien no le pasaba no se le ensena.
            List<string> tuyos = Novedades.Tuyos();
            if (tuyos.Count > 0)
            {
                Label r = Hoja.Texto("Y en este equipo había pasado esto, que ya está resuelto:", Tema.Negrita(11.25f), Tema.Bien);
                y = Hoja.Pon(r, 0, y + Tema.P(12), util) + Tema.P(2); hueco.Controls.Add(r);
                Vinetas m = new Vinetas(Tema.F(10.5f), tuyos.ToArray()); m.SetBounds(0, y, util, m.AltoPara(util)); y = m.Bottom; hueco.Controls.Add(m);
            }
            int arriba = logo.Bottom + Tema.P(14), tope = Screen.FromPoint(MousePosition).WorkingArea.Height - Tema.P(60) - arriba - pie - Tema.P(14), barra = y > tope ? SystemInformation.VerticalScrollBarWidth : 0;
            hueco.SetBounds(borde, arriba, util + barra, Math.Min(y, tope));
            Controls.Add(hueco);

            Panel abajo = new Panel(); abajo.BackColor = Tema.Panel;
            Boton b = new Boton("Entendido", true);
            b.Click += delegate { Close(); };
            ClientSize = new Size(util + borde * 2, hueco.Bottom + Tema.P(14) + pie);
            abajo.SetBounds(0, ClientSize.Height - pie, ClientSize.Width, pie);
            b.Location = new Point(ClientSize.Width - borde - b.PreferredSize.Width, (pie - b.PreferredSize.Height) / 2);
            abajo.Controls.Add(b); Controls.Add(abajo);
            AcceptButton = CancelButton = b;
            ActiveControl = b;
        }
    }
}
