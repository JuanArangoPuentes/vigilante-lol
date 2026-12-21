using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// Lo que cambio en la version nueva, en una hoja corta y en cristiano. Se ensena una sola vez, la primera vez
    /// que se abre el programa despues de actualizarse.
    /// </summary>
    class Nuevo : Form
    {
        const TextFormatFlags AJUSTE = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        public Nuevo()
        {
            Text = Datos.NOMBRE;
            BackColor = Tema.Fondo; ForeColor = Tema.Texto;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) Tema.Escala = g.DpiX / 96f;        // la hoja puede abrirse antes que el panel
            Tema.Barra(this);

            // Cada parrafo se mide a mano con el ancho que va a tener: asi nunca sale cortado, pase lo que pase con la escala.
            int borde = Tema.P(26), util = Tema.P(520), y = Tema.P(22);
            y = Parrafo("Ya tienes la versión " + Novedades.Version, Tema.Negrita(16), Tema.Texto, borde, y, util) + Tema.P(4);
            y = Parrafo("Esto es lo que cambia:", Tema.F(10), Tema.Tenue, borde, y, util) + Tema.P(14);
            foreach (string c in Novedades.Cambios)
                y = Parrafo("•   " + c, Tema.F(10.5f), Tema.Texto, borde, y, util) + Tema.P(11);

            // Lo que le pasaba a ESTE equipo y ya no. A quien no le pasaba no se le ensena.
            List<string> tuyos = Novedades.Tuyos();
            if (tuyos.Count > 0)
            {
                y = Parrafo("Y en este equipo había pasado esto, que ya está resuelto:", Tema.F(10), Tema.Bien, borde, y + Tema.P(8), util) + Tema.P(8);
                foreach (string c in tuyos)
                    y = Parrafo("•   " + c, Tema.F(10.5f), Tema.Texto, borde, y, util) + Tema.P(11);
            }

            Button b = Tema.Boton1("Entendido", true);
            b.Location = new Point(borde, y + Tema.P(8));
            b.Click += delegate { Close(); };
            Controls.Add(b);
            AcceptButton = b;
            ClientSize = new Size(util + borde * 2, b.Bottom + Tema.P(22));
        }

        /// <summary>Pone un parrafo y devuelve donde acaba.</summary>
        int Parrafo(string texto, Font f, Color c, int x, int y, int ancho)
        {
            Label l = new Label();
            l.AutoSize = false; l.UseMnemonic = false;
            l.Font = f; l.ForeColor = c; l.Text = texto;
            l.SetBounds(x, y, ancho, TextRenderer.MeasureText(texto, f, new Size(ancho, 9999), AJUSTE).Height + Tema.P(2));
            Controls.Add(l);
            return l.Bottom;
        }
    }
}
