using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace VigilanteLoL
{
    static class Tema
    {
        // Negro, gris y letras blancas. El color solo aparece para decir si algo va bien o mal.
        public static readonly Color Fondo = Color.FromArgb(10, 10, 10), Panel = Color.FromArgb(24, 24, 24), Borde = Color.FromArgb(52, 52, 52),
            Texto = Color.White, Tenue = Color.FromArgb(168, 168, 168), Bien = Color.FromArgb(70, 190, 140),
            Aviso = Color.FromArgb(232, 170, 60), Grave = Color.FromArgb(235, 100, 88), Boton = Color.FromArgb(72, 72, 72), Linea = Color.FromArgb(225, 225, 225);
        public static float Escala = 1;
        public static int P(int px) { return (int)Math.Round(px * Escala); }
        public static Font F(float t) { return new Font("Segoe UI", t); }
        public static Font Negrita(float t) { return new Font("Segoe UI Semibold", t); }

        static Image logo;
        public static Image Logo
        {
            get
            {
                if (logo == null)
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.jpg"))
                        logo = s == null ? new Bitmap(1, 1) : new Bitmap(s);
                return logo;
            }
        }

        public static Button Boton1(string t, bool fuerte)
        {
            Button b = new Button();
            b.Text = t; b.FlatStyle = FlatStyle.Flat; b.ForeColor = Texto; b.BackColor = fuerte ? Boton : Panel;
            b.FlatAppearance.BorderColor = fuerte ? Color.FromArgb(120, 120, 120) : Borde; b.FlatAppearance.MouseOverBackColor = fuerte ? Color.FromArgb(96, 96, 96) : Borde;
            b.AutoSize = true; b.Padding = new Padding(P(8), P(3), P(8), P(3)); b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false; b.Margin = new Padding(0, 0, P(8), 0);
            return b;
        }
        /// <summary>Barras de desplazamiento oscuras, como el resto.</summary>
        public static void Oscuro(Control c) { Oscuro(c, "DarkMode_Explorer"); }
        public static void Oscuro(Control c, string tema)
        {
            c.HandleCreated += delegate { try { Nativo.SetWindowTheme(c.Handle, tema, null); } catch { } };
        }
        /// <summary>Barra de titulo oscura.</summary>
        public static void Barra(Form f)
        {
            EventHandler pinta = delegate { int si = 1; try { Nativo.DwmSetWindowAttribute(f.Handle, 20, ref si, 4); } catch { } };
            f.HandleCreated += pinta;
            if (f.IsHandleCreated) pinta(null, null);
        }
        public static Label Rotulo(string t, Font f, Color c)
        {
            Label l = new Label();
            l.Text = t; l.Font = f; l.ForeColor = c; l.AutoSize = true; l.Margin = new Padding(0, 0, 0, P(6)); l.UseMnemonic = false;
            return l;
        }
        public static CheckBox Casilla(string t, bool si)
        {
            CheckBox c = new CheckBox();
            c.Text = t; c.Checked = si; c.AutoSize = true; c.Margin = new Padding(0, 0, 0, P(4)); c.Font = F(10); c.ForeColor = Texto;
            return c;
        }
    }

    /// <summary>El logo con las esquinas redondeadas.</summary>
    class Foto1 : Control
    {
        readonly int radio;
        public Foto1(int lado, int radio) { Size = new Size(lado, lado); this.radio = radio; DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (Bitmap b = new Bitmap(Tema.Logo, Size))
            using (TextureBrush t = new TextureBrush(b))
            using (GraphicsPath p = new GraphicsPath())
            {
                int r = radio * 2, w = Width - 1, h = Height - 1;
                p.AddArc(0, 0, r, r, 180, 90); p.AddArc(w - r, 0, r, r, 270, 90); p.AddArc(w - r, h - r, r, r, 0, 90); p.AddArc(0, h - r, r, r, 90, 90); p.CloseFigure();
                e.Graphics.FillPath(t, p);
            }
        }
    }

    /// <summary>Un dato grande con su nombre encima.</summary>
    class Dato : Panel
    {
        readonly Label nombre, valor, pie;
        public Dato(string n)
        {
            BackColor = Tema.Panel; Dock = DockStyle.Fill; Margin = new Padding(0, 0, Tema.P(8), 0); Height = Tema.P(96); Padding = new Padding(Tema.P(12), Tema.P(8), Tema.P(6), 0);
            pie = Tema.Rotulo("", Tema.F(8.5f), Tema.Tenue); valor = Tema.Rotulo("--", Tema.Negrita(21), Tema.Texto); nombre = Tema.Rotulo(n, Tema.F(9.5f), Tema.Tenue);
            foreach (Label l in new Label[] { pie, valor, nombre }) { l.AutoSize = false; l.Dock = DockStyle.Top; l.AutoEllipsis = true; l.Height = l == valor ? Tema.P(40) : Tema.P(20); Controls.Add(l); }
        }
        public void Poner(string v, string p, Color c)
        {
            if (valor.Text != v) valor.Text = v;
            if (pie.Text != p) pie.Text = p;
            if (valor.ForeColor != c) valor.ForeColor = c;
        }
    }

    /// <summary>FPS a lo largo de la partida. Un punto cada 10 segundos.</summary>
    class Curva : Control
    {
        double[] datos = new double[0];
        int raton = -1;
        public Curva() { DoubleBuffered = true; BackColor = Tema.Panel; ResizeRedraw = true; Dock = DockStyle.Fill; Margin = new Padding(0, 0, Tema.P(8), Tema.P(10)); }

        public double[] Puntos { set { if (value.Length == datos.Length && (value.Length == 0 || value[value.Length - 1] == datos[value.Length - 1])) return; datos = value; Invalidate(); } }

        Rectangle Zona { get { return new Rectangle(Tema.P(40), Tema.P(12), Math.Max(1, Width - Tema.P(56)), Math.Max(1, Height - Tema.P(40))); } }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Apuntar(e.X); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); raton = -1; Invalidate(); }
        void Apuntar(int x)
        {
            Rectangle z = Zona;
            int i = datos.Length < 2 ? -1 : (int)Math.Round((x - z.Left) / (double)z.Width * (datos.Length - 1));
            i = i < 0 || i >= datos.Length ? -1 : i;
            if (i != raton) { raton = i; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle z = Zona;
            using (Font f = Tema.F(8.5f))
            {
                if (datos.Length < 2)
                {
                    TextRenderer.DrawText(g, "Aquí verás los FPS de tus partidas.", f, ClientRectangle, Tema.Tenue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                double tope = 60;
                foreach (double d in datos) tope = Math.Max(tope, d);
                int salto = tope > 240 ? 120 : tope > 120 ? 60 : 30;
                tope = Math.Ceiling(tope / salto) * salto;
                using (Pen raya = new Pen(Tema.Borde))
                    for (int v = 0; v <= tope; v += salto)
                    {
                        int y = z.Bottom - (int)(v / tope * z.Height);
                        g.DrawLine(raya, z.Left, y, z.Right, y);
                        TextRenderer.DrawText(g, v.ToString(), f, new Rectangle(0, y - Tema.P(9), z.Left - Tema.P(6), Tema.P(18)), Tema.Tenue, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    }
                int cada = Math.Max(1, (int)Math.Ceiling(datos.Length / 6.0 / 8 / 5)) * 5;                 // minutos entre marcas
                for (int m = 0; m * 6 < datos.Length; m += cada)
                    TextRenderer.DrawText(g, m + " min", f, new Point(z.Left + (int)(m * 6.0 / (datos.Length - 1) * z.Width) - (m == 0 ? 0 : Tema.P(14)), z.Bottom + Tema.P(6)), Tema.Tenue);
                PointF[] p = new PointF[datos.Length];
                for (int i = 0; i < p.Length; i++) p[i] = new PointF(z.Left + i * z.Width / (float)(p.Length - 1), z.Bottom - (float)(datos[i] / tope * z.Height));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen l = new Pen(Tema.Linea, 2 * Tema.Escala)) { l.LineJoin = LineJoin.Round; g.DrawLines(l, p); }
                if (raton < 0 || raton >= p.Length) return;
                using (Pen l = new Pen(Tema.Tenue)) g.DrawLine(l, p[raton].X, z.Top, p[raton].X, z.Bottom);
                float r = 4 * Tema.Escala;
                using (SolidBrush b = new SolidBrush(Tema.Panel)) g.FillEllipse(b, p[raton].X - r - 2, p[raton].Y - r - 2, 2 * r + 4, 2 * r + 4);
                using (SolidBrush b = new SolidBrush(Tema.Linea)) g.FillEllipse(b, p[raton].X - r, p[raton].Y - r, 2 * r, 2 * r);
                string t = (raton / 6) + ":" + (raton % 6 * 10).ToString("00") + "   " + datos[raton].ToString("0") + " FPS";
                Size s = TextRenderer.MeasureText(t, f);
                Rectangle c = new Rectangle((int)Math.Min(p[raton].X + Tema.P(8), z.Right - s.Width - Tema.P(8)), z.Top, s.Width + Tema.P(8), s.Height + Tema.P(6));
                using (SolidBrush b = new SolidBrush(Tema.Borde)) g.FillRectangle(b, c);
                TextRenderer.DrawText(g, t, f, c, Tema.Texto, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>Un resultado de la revision, con su boton para arreglarlo si lo hay.</summary>
    class Tarjeta : Panel
    {
        readonly Label titulo, detalle;
        readonly Button boton;
        readonly Color color;

        public Tarjeta(Hallazgo h)
        {
            bool hecho = h.Hecho != null;
            color = hecho || h.Nivel == Nivel.Bien ? Tema.Bien : h.Nivel == Nivel.Grave ? Tema.Grave : Tema.Aviso;
            BackColor = Tema.Panel; Margin = new Padding(0, 0, 0, Tema.P(8)); DoubleBuffered = true;
            titulo = Tema.Rotulo((hecho ? "Solucionado: " : h.Nivel == Nivel.Grave ? "Grave: " : h.Nivel == Nivel.Aviso ? "Aviso: " : "Bien: ") + h.Titulo, Tema.Negrita(10.5f), Tema.Texto);
            detalle = Tema.Rotulo(hecho ? h.Hecho : h.Detalle, Tema.F(9.5f), Tema.Tenue);
            titulo.AutoSize = detalle.AutoSize = false;
            Controls.Add(titulo); Controls.Add(detalle);
            if (hecho || h.Boton == null || h.Arreglo == null) return;
            boton = Tema.Boton1(h.Boton, true);
            Controls.Add(boton);
            boton.Click += delegate
            {
                boton.Enabled = false;
                string r = h.Arreglar();
                detalle.Text = r; detalle.ForeColor = Tema.Texto;
                boton.Enabled = h.Hecho == null;
                Acomodar(Width);
            };
        }

        public void Acomodar(int ancho)
        {
            int m = Tema.P(14), b = boton == null ? 0 : boton.PreferredSize.Width + m, util = ancho - m * 2 - b - Tema.P(4);
            TextFormatFlags f = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            int a1 = TextRenderer.MeasureText(titulo.Text, titulo.Font, new Size(util - Tema.P(8), 9999), f).Height + 2, a2 = TextRenderer.MeasureText(detalle.Text, detalle.Font, new Size(util - Tema.P(8), 9999), f).Height + 2;
            titulo.SetBounds(m + Tema.P(4), Tema.P(10), util, a1);
            detalle.SetBounds(m + Tema.P(4), Tema.P(13) + a1, util, a2);
            Size = new Size(ancho, a1 + a2 + Tema.P(24));
            if (boton != null) boton.Location = new Point(ancho - boton.Width - m, (Height - boton.Height) / 2);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (SolidBrush b = new SolidBrush(color)) e.Graphics.FillRectangle(b, 0, 0, Tema.P(4), Height);
        }
    }
}