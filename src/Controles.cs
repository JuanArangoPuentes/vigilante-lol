using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Lo que comparten las piezas dibujadas a mano. Todo lo inclinado lleva los 60 grados del dedo del mago.</summary>
    static class Trazo
    {
        public const float TAN = .57735f;                                           // lo que avanza el corte a lo ancho por cada pixel de alto
        const TextFormatFlags LISO = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.NoClipping;
        static readonly Dictionary<string, int[]> asientos = new Dictionary<string, int[]>();
        static bool avisado;
        [ThreadStatic] static Graphics regla;                                       // sin un lienzo delante, MeasureText no hace caso de NoPadding y mide de mas
        static Graphics Regla { get { return regla ?? (regla = Graphics.FromImage(new Bitmap(1, 1))); } }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct LETRA { public int Alto, Sube, Baja, Dentro, Fuera, Medio, Maximo, Peso, Sobra, X, Y; public char Primera, Ultima, Otra, Corte; public byte Cursiva, Raya, Tacha, Paso, Juego; }
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool GetTextMetrics(IntPtr dc, out LETRA m);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        /// <summary>Grueso de una linea fina: 1 px, y 2 al 200 %.</summary>
        public static int Raya { get { return Math.Max(1, (int)Tema.Escala); } }
        /// <summary>El color que hay debajo de un control: el del primer padre que no sea transparente.</summary>
        public static Color Suelo(Control c)
        {
            for (c = c.Parent; c != null; c = c.Parent) if (c.BackColor.A == 255) return c.BackColor;
            return Tema.Fondo;
        }
        public static Color Mezcla(Color a, Color b, double t) { return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

        /// <summary>Prepara el lienzo y pinta. Un dibujo que falla deja el fondo liso, se anota una vez y no tira el programa.</summary>
        public static void Pintar(Control c, PaintEventArgs e, Action<Graphics, Rectangle> dibujo)
        {
            if (c.Width < 1 || c.Height < 1) return;
            try { Fino(e.Graphics); dibujo(e.Graphics, e.ClipRectangle); }
            catch (Exception x)
            {
                try { e.Graphics.Clear(Suelo(c)); } catch (Exception) { }
                if (!avisado) { avisado = true; Datos.Anotar("No se pudo dibujar " + c.GetType().Name + ": " + x.Message); }
            }
        }
        /// <summary>Bordes suaves, y las coordenadas enteras caen justo entre pixeles.</summary>
        public static void Fino(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; g.InterpolationMode = InterpolationMode.NearestNeighbor; }
        /// <summary>Copia un mapa ya hecho, pixel a pixel.</summary>
        public static void Pegar(Graphics g, Image b, int x, int y) { g.DrawImage(b, new Rectangle(x, y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }

        // ---------- formas ----------
        /// <summary>Un rectangulo con la esquina de abajo a la derecha cortada a 60 grados.</summary>
        public static PointF[] Corte(RectangleF r, float alto)
        {
            return new PointF[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom - alto), new PointF(r.Right - alto * TAN, r.Bottom), new PointF(r.Left, r.Bottom) };
        }
        public static void Cara(Graphics g, Color c, RectangleF r, float corte)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (SolidBrush b = new SolidBrush(c)) if (corte <= 0) g.FillRectangle(b, r); else g.FillPolygon(b, Corte(r, Math.Min(corte, r.Height)));
        }
        /// <summary>Borde y relleno. El corte de dentro se encoge lo justo para que el borde mida lo mismo tambien en la esquina.</summary>
        public static void Caja(Graphics g, Color borde, Color fondo, RectangleF r, float grueso, float corte)
        {
            Cara(g, borde, r, corte);
            r.Inflate(-grueso, -grueso);
            Cara(g, fondo, r, corte > 0 ? Math.Max(.01f, corte - .732f * grueso) : 0);
        }
        /// <summary>El foco del teclado, igual en todas partes: 2 px blancos y 2 de hueco. Devuelve lo que queda dentro.</summary>
        public static RectangleF Foco(Graphics g, RectangleF r, Color suelo, ref float corte)
        {
            Caja(g, Tema.Texto, suelo, r, Tema.P(2), corte);
            if (corte > 0) corte = Math.Max(.01f, corte - .732f * 2 * Tema.P(2));
            r.Inflate(-2 * Tema.P(2), -2 * Tema.P(2));
            return r;
        }
        /// <summary>La casilla: marcada, acento con la esquina cortada; sin marcar, un cuadrado recto.</summary>
        public static void Casilla(Graphics g, float x, float y, float lado, bool si, bool encima, bool activa)
        {
            RectangleF r = new RectangleF(x, y, lado, lado); float e = lado / 20;
            if (!si) { Caja(g, !activa ? Tema.Borde : encima ? Tema.Tenue : Tema.Filo, encima && activa ? Tema.Encima : Tema.Hondo, r, Raya, 0); return; }
            Cara(g, !activa ? Tema.Filo : encima ? Mezcla(Tema.Acento, Color.White, .35) : Tema.Acento, r, 8 * e);
            Visto(g, x, y, e, Tema.Negro);
        }
        public static void Visto(Graphics g, float x, float y, float e, Color c)
        {
            using (Pen p = new Pen(c, 2.4f * e)) g.DrawLines(p, new PointF[] { new PointF(x + 4.5f * e, y + 10 * e), new PointF(x + 8.5f * e, y + 14 * e), new PointF(x + 15 * e, y + 5.5f * e) });
        }
        /// <summary>Una estrella de cuatro puntas.</summary>
        public static void Estrella(Graphics g, float x, float y, float r, Color c)
        {
            PointF[] p = new PointF[8];
            for (int i = 0; i < 8; i++) { double a = Math.PI / 4 * i; float l = i % 2 == 0 ? r : r * .24f; p[i] = new PointF(x + l * (float)Math.Cos(a), y + l * (float)Math.Sin(a)); }
            using (SolidBrush b = new SolidBrush(c)) g.FillPolygon(b, p);
        }
        /// <summary>Una luna menguante.</summary>
        public static void Luna(Graphics g, float x, float y, float r, Color c)
        {
            using (GraphicsPath p = new GraphicsPath()) using (SolidBrush b = new SolidBrush(c))
            {
                p.AddArc(x - r, y - r, 2 * r, 2 * r, 52, 256); p.AddArc(x - r * .46f, y - r * .98f, r * 1.62f, r * 1.62f, 285, -210); p.CloseFigure();
                g.FillPath(b, p);
            }
        }
        static readonly float[] COPA = { 13,33, 17,27, 19,20, 19.5f,15, 17,11, 12,9, 6.5f,10, 12.5f,3.5f, 22.5f,2.5f, 27.5f,9, 31,16, 33,25, 36,32.5f, 29,36, 19,36, 13,33 };
        static readonly float[] ALA = { 2.5f,35, 5,32.6f, 8.5f,31.8f, 11,32.4f, 19,38.6f, 30.5f,38, 38,31.6f, 41.5f,31, 44,31.8f, 45.8f,33.6f, 39,42.5f, 12,44, 2.5f,35 };
        /// <summary>El sombrero del mago, en un cuadrado de ese lado. El mismo dibujo que lleva la sala.</summary>
        public static void Sombrero(Graphics g, float x, float y, float lado, Color c)
        {
            using (GraphicsPath p = new GraphicsPath()) using (SolidBrush b = new SolidBrush(c))
            {
                foreach (float[] a in new float[][] { COPA, ALA })
                {
                    PointF[] q = new PointF[a.Length / 2];
                    for (int i = 0; i < q.Length; i++) q[i] = new PointF(x + a[2 * i] * lado / 48, y + a[2 * i + 1] * lado / 48);
                    p.StartFigure(); p.AddBeziers(q); p.CloseFigure();
                }
                g.FillPath(b, p);
            }
        }
        /// <summary>Donde todavia no hay nada: el sombrero y, debajo, lo que va a haber. Si no cabe, solo el texto.</summary>
        public static void Nada(Graphics g, string t, Font f, Rectangle r)
        {
            int lado = Tema.P(38), alto = lado + Tema.P(26);
            if (r.Height < alto + Tema.P(16)) { Centro(g, t, f, r, Tema.Tenue, 0); return; }
            int y = r.Y + (r.Height - alto) / 2; float x = r.X + (r.Width - lado) / 2f;
            Sombrero(g, x, y, lado, Tema.Filo); Estrella(g, x + lado * .02f, y + lado * .09f, lado * .14f, Tema.Acento);
            Centro(g, t, f, new Rectangle(r.X, y + lado + Tema.P(6), r.Width, Tema.P(20)), Tema.Tenue, 0);
        }
        /// <summary>Tramos inclinados, llenos hasta donde diga «lleno» (0 a 1). Caben los que quepan: siempre miden lo mismo.</summary>
        public static void Tramos(Graphics g, Rectangle r, double lleno, Color c)
        {
            float d = r.Height * TAN, hueco = 3 * Tema.Escala, util = r.Width - d + hueco;
            if (util <= hueco || r.Height < 1) return;
            int n = CuantosTramos(r.Width, r.Height), llenos = Llenos(lleno, n);
            float paso = util / n;
            using (GraphicsPath si = new GraphicsPath()) using (GraphicsPath no = new GraphicsPath()) using (SolidBrush b = new SolidBrush(c)) using (SolidBrush v = new SolidBrush(Color.FromArgb(0x30, 0x30, 0x30)))
            {
                for (int i = 0; i < n; i++)
                {
                    float x = r.X + i * paso;
                    (i < llenos ? si : no).AddPolygon(new PointF[] { new PointF(x + d, r.Top), new PointF(x + d + paso - hueco, r.Top), new PointF(x + paso - hueco, r.Bottom), new PointF(x, r.Bottom) });
                }
                g.FillPath(v, no); g.FillPath(b, si);
            }
        }
        public static int CuantosTramos(int ancho, int alto) { return Math.Max(1, (int)Math.Round((ancho - alto * TAN + 3 * Tema.Escala) / (9.5 * Tema.Escala))); }
        public static int Llenos(double lleno, int n) { return !(lleno > 0) ? 0 : Math.Min(n, Math.Max(1, (int)Math.Round(lleno * n))); }      // si hay algo, al menos un tramo

        // ---------- textos ----------
        /// <summary>Lo que sube la letra desde la linea de base, lo que mide el renglon y lo que miden las mayusculas, en pixeles. Cada letra asienta a una altura distinta.</summary>
        public static int[] Asiento(Font f)
        {
            string clave = f.Name + "|" + (int)f.Style + "|" + f.SizeInPoints; int[] a;
            lock (asientos) if (asientos.TryGetValue(clave, out a)) return a;
            LETRA m; float alta = .71f;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                IntPtr dc = g.GetHdc(), l = f.ToHfont(), antes = SelectObject(dc, l);
                GetTextMetrics(dc, out m);
                SelectObject(dc, antes); DeleteObject(l); g.ReleaseHdc(dc);
            }
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddString("H", f.FontFamily, (int)f.Style, 100, PointF.Empty, StringFormat.GenericTypographic);
                if (p.PointCount > 0) alta = p.GetBounds().Height / 100;
            }
            a = new int[] { m.Sube, m.Alto, (int)Math.Round(alta * (m.Alto - m.Dentro)) };
            lock (asientos) asientos[clave] = a;
            return a;
        }
        public static int Ancho(string t, Font f) { return string.IsNullOrEmpty(t) ? 0 : TextRenderer.MeasureText(Regla, t, f, new Size(int.MaxValue, int.MaxValue), LISO | TextFormatFlags.SingleLine).Width; }
        /// <summary>Un renglon con la linea de base en «y». lado: -1 izquierda, 0 centro, 1 derecha. Lo que no cabe acaba en «…».</summary>
        public static void Renglon(Graphics g, string t, Font f, int x, int y, int ancho, Color c, int lado)
        {
            if (string.IsNullOrEmpty(t) || ancho < 1) return;
            int[] a = Asiento(f);
            TextRenderer.DrawText(g, t, f, new Rectangle(x, y - a[0], ancho, a[1]), c, LISO | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (lado < 0 ? TextFormatFlags.Left : lado > 0 ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter));
        }
        /// <summary>Un renglon con las mayusculas y las cifras en el centro justo de la caja.</summary>
        public static void Centro(Graphics g, string t, Font f, Rectangle r, Color c, int lado) { Renglon(g, t, f, r.X, r.Y + (r.Height + Asiento(f)[2] + 1) / 2, r.Width, c, lado); }
        /// <summary>Un parrafo. Si no cabe a lo alto, el ultimo renglon acaba en «…».</summary>
        public static void Parrafo(Graphics g, string t, Font f, Rectangle r, Color c)
        {
            if (!string.IsNullOrEmpty(t) && r.Width > 0 && r.Height > 0) TextRenderer.DrawText(g, t, f, r, c, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
        }
        public static Size MedirParrafo(string t, Font f, int ancho) { return string.IsNullOrEmpty(t) ? Size.Empty : TextRenderer.MeasureText(Regla, t, f, new Size(Math.Max(1, ancho), int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl); }
        public static void Icono(Graphics g, string t, float px, Rectangle r, Color c) { TextRenderer.DrawText(g, t, Tema.Icono(px), r, c, LISO | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
        /// <summary>La misma letra, encogida lo justo para que el texto quepa y nunca por debajo de «minima»: de ahi en adelante, «…».</summary>
        public static Font Cabe(string t, Func<float, Font> letra, float medida, float minima, int ancho)
        {
            Font f = letra(medida); int a = Ancho(t, f);
            if (a <= ancho || a == 0) return f;
            for (float m = Math.Max(minima, medida * ancho / a); ; m -= Math.Max(.4f, medida * .03f)) { f = letra(Math.Max(m, minima)); if (m <= minima || Ancho(t, f) <= ancho) return f; }
        }
        /// <summary>El texto de un boton sin la marca de su tecla.</summary>
        public static string Limpio(ButtonBase b) { return b.UseMnemonic && b.Text.IndexOf('&') >= 0 ? b.Text.Replace("&&", "\0").Replace("&", "").Replace('\0', '&') : b.Text; }
    }

    /// <summary>Base de las piezas dibujadas a mano: sin parpadeo y sin que un dibujo que falle tire el programa.</summary>
    abstract class Lienzo : Control
    {
        protected Lienzo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false); TabStop = false;
        }
        protected abstract void Pintar(Graphics g, Rectangle trozo);
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        /// <summary>Para las que se manejan tambien con el teclado.</summary>
        protected void ConTeclado()
        {
            SetStyle(ControlStyles.Selectable, true); TabStop = true;
            GotFocus += delegate { Invalidate(); }; LostFocus += delegate { Invalidate(); };
            MouseDown += delegate { Focus(); };
        }
        protected bool ConFoco { get { return Focused && ShowFocusCues; } }
        /// <summary>Lo que lee un lector de pantalla.</summary>
        protected void Contar(string nombre, string detalle)
        {
            if (AccessibleName != nombre) AccessibleName = nombre;
            if (AccessibleDescription != detalle) AccessibleDescription = detalle;
        }
    }

    /// <summary>Un texto sin el margen que le pone Windows, que crece con la letra: asi todos empiezan en la misma linea y ocupan lo que dice Trazo.MedirParrafo.</summary>
    class Letrero : Label
    {
        public Letrero() { UseMnemonic = false; SetStyle(ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Trazo.Pintar(this, e, delegate(Graphics g, Rectangle trozo)
            {
                int lado = TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.MiddleRight ? 1 : -1; bool medio = TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.MiddleRight;
                Color c = Enabled ? ForeColor : Tema.Filo; Rectangle r = ClientRectangle;
                if (BackColor.A == 255) g.Clear(BackColor);
                int alto = AutoEllipsis || lado > 0 ? 0 : Trazo.MedirParrafo(Text, Font, r.Width).Height;
                if (alto <= Trazo.Asiento(Font)[1] + 1 && (medio || lado > 0)) Trazo.Centro(g, Text, Font, r, c, lado);
                else if (AutoEllipsis) Trazo.Renglon(g, Text, Font, 0, Trazo.Asiento(Font)[0], r.Width, c, lado);
                else Trazo.Parrafo(g, Text, Font, medio && alto < r.Height ? new Rectangle(0, (r.Height - alto) / 2, r.Width, alto) : r, c);
            });
        }
    }

    /// <summary>Sabe si el raton esta encima de un control o apretandolo, y lo repinta al cambiar.</summary>
    class Raton
    {
        public bool Encima, Hundido;
        public Raton(Control c)
        {
            c.MouseEnter += delegate { Encima = true; c.Invalidate(); };
            c.MouseLeave += delegate { Encima = Hundido = false; c.Invalidate(); };
            c.MouseDown += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Hundido = true; c.Invalidate(); } };
            c.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Space && !Hundido) { Hundido = true; c.Invalidate(); } };
            EventHandler suelta = delegate { if (Hundido) { Hundido = false; c.Invalidate(); } };
            c.Click += suelta; c.LostFocus += suelta;                               // antes que lo que haga el clic: si abre un cuadro, el boton no se queda apretado detras
            c.MouseUp += delegate { suelta(null, null); }; c.KeyUp += delegate { suelta(null, null); };
            EventHandler fuera = delegate { if (!c.Enabled || !c.Visible) Encima = Hundido = false; };
            c.EnabledChanged += fuera; c.VisibleChanged += fuera;
        }
    }

    /// <summary>Boton recto. El principal va en acento, con la esquina cortada.</summary>
    class Boton : Button
    {
        bool principal; string icono; int alto = 36; readonly Raton raton;
        public Boton(string texto, bool principal)
        {
            this.principal = principal; raton = new Raton(this);
            FlatStyle = FlatStyle.Flat; UseVisualStyleBackColor = false; BackColor = Tema.Boton; ForeColor = Tema.Texto; Font = Tema.Negrita(10.5f); Text = texto;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Cursor = Cursors.Hand; Margin = new Padding(0, 0, Tema.P(8), 0);
        }
        public bool Principal { get { return principal; } set { if (principal != value) { principal = value; Cambio(); } } }
        /// <summary>Un caracter de Segoe MDL2 Assets, o null.</summary>
        public string Icono { get { return icono; } set { if (icono != value) { icono = value; Cambio(); } } }
        /// <summary>A escala 1: 28, 36 (normal) o 48. La letra va con el.</summary>
        public int Alto { get { return alto; } set { if (alto != value) { alto = value; Font = Tema.Negrita(alto < 32 ? 9.75f : alto < 44 ? 10.5f : 12); Cambio(); } } }
        void Cambio() { if (Parent != null && AutoSize) Parent.PerformLayout(this, "PreferredSize"); Invalidate(); }

        int LadoIcono { get { return icono == null ? 0 : Tema.P(alto < 32 ? 13 : alto < 44 ? 16 : 20); } }
        int Hueco { get { return icono != null && Text.Length > 0 ? Tema.P(alto < 32 ? 6 : 8) : 0; } }
        public override Size GetPreferredSize(Size s)
        {
            int a = Tema.P(alto);
            if (Text.Length == 0) return new Size(Math.Max(a, LadoIcono + Tema.P(12)), a);
            return new Size(Tema.P((int)Math.Round(alto * (principal ? .5 : .42))) + Tema.P((int)Math.Round(alto * (principal ? .61 : .42))) + LadoIcono + Hueco + Trazo.Ancho(Trazo.Limpio(this), Font), a);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            Color suelo = Trazo.Suelo(this), tinta = principal ? (Enabled ? Tema.Negro : Tema.Tenue) : Enabled ? ForeColor : Tema.Filo;
            RectangleF r = ClientRectangle; float corte = principal ? Height * .47f : 0;
            g.Clear(suelo);
            if (Focused && ShowFocusCues) r = Trazo.Foco(g, r, suelo, ref corte);
            if (principal) Trazo.Cara(g, !Enabled ? Tema.Pulsado : raton.Hundido ? Trazo.Mezcla(Tema.Acento, Tema.Negro, .25) : raton.Encima ? Trazo.Mezcla(Tema.Acento, Color.White, .35) : Tema.Acento, r, corte);
            else Trazo.Caja(g, Enabled ? Tema.Filo : Tema.Borde, !Enabled ? suelo : raton.Hundido ? Tema.Pulsado : raton.Encima ? Tema.Encima : BackColor, r, Trazo.Raya, 0);
            string t = Trazo.Limpio(this);
            int i = LadoIcono, hueco = Hueco, w = Math.Min(Trazo.Ancho(t, Font), Math.Max(0, Width - i - hueco - Tema.P(12))), x = (Width - i - hueco - w) / 2 - (principal && w > 0 ? Tema.P(2) : 0);
            if (i > 0) Trazo.Icono(g, icono, i / Tema.Escala, new Rectangle(x, 0, i, Height), tinta);
            Trazo.Centro(g, t, Font, new Rectangle(x + i + hueco, 0, w, Height), tinta, -1);
        }
    }

    /// <summary>Casilla de 20 px con su texto. Si el texto no cabe en el ancho que le den, sigue en otro renglon.</summary>
    class Casilla1 : CheckBox
    {
        readonly Raton raton;
        public Casilla1() { raton = new Raton(this); Font = Tema.F(10.5f); ForeColor = Tema.Texto; AutoSize = true; Cursor = Cursors.Hand; UseMnemonic = false; }
        static int Sangria { get { return Tema.P(30); } }
        public override Size GetPreferredSize(Size s)
        {
            int w = s.Width > Sangria + Tema.P(40) ? s.Width : int.MaxValue;
            if (MaximumSize.Width > 0) w = Math.Min(w, MaximumSize.Width);
            Size t = Trazo.MedirParrafo(Trazo.Limpio(this), Font, w == int.MaxValue ? w : w - Sangria - Tema.P(4));
            return new Size(Sangria + t.Width + Tema.P(4), Math.Max(Tema.P(24), t.Height + Tema.P(5)));
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            Color suelo = Trazo.Suelo(this); string t = Trazo.Limpio(this); int lado = Tema.P(20), renglon = Trazo.Asiento(Font)[1];
            Size m = Trazo.MedirParrafo(t, Font, Width - Sangria - Tema.P(4));
            int y = Math.Max(0, (Height - m.Height) / 2), sobre = m.Height > renglon * 3 / 2 ? Math.Max(0, y + (renglon - lado) / 2) : (Height - lado) / 2;
            g.Clear(suelo);
            if (Focused && ShowFocusCues && t.Length > 0) { float c = 0; Trazo.Foco(g, new RectangleF(Sangria - 2 * Tema.P(2), Math.Max(0, y - Tema.P(2)), Math.Min(m.Width + 4 * Tema.P(2), Width - Sangria + 2 * Tema.P(2)), Math.Min(Height, m.Height + 2 * Tema.P(2))), suelo, ref c); }
            Trazo.Casilla(g, 0, sobre, lado, Checked, raton.Encima, Enabled);
            Trazo.Parrafo(g, t, Font, new Rectangle(Sangria, y, Width - Sangria - Tema.P(4) + 1, Height - y), Enabled ? ForeColor : Tema.Filo);
        }
    }

    /// <summary>Interruptor con su titulo y, debajo, una aclaracion en gris. Se puede pulsar en cualquier parte.</summary>
    class Interruptor : CheckBox
    {
        string aclaracion; readonly Raton raton;
        public Interruptor(string titulo, string aclaracion, bool si)
        {
            raton = new Raton(this); this.aclaracion = aclaracion ?? ""; AccessibleDescription = this.aclaracion;
            AutoSize = false; Font = Tema.F(10.5f); ForeColor = Tema.Texto; Cursor = Cursors.Hand; UseMnemonic = false; Text = titulo; Checked = si; Margin = Padding.Empty;
            Size = new Size(Tema.P(400), AltoPara(Tema.P(400)));
        }
        public string Aclaracion { get { return aclaracion; } set { value = value ?? ""; if (aclaracion != value) { aclaracion = value; AccessibleDescription = value; Invalidate(); } } }
        static int Sangria { get { return Tema.P(66); } }
        static Font Gris { get { return Tema.F(9.75f); } }
        int Libre(int ancho) { return Math.Max(1, ancho - Sangria - Tema.P(4)); }
        /// <summary>Lo que ocupan los dos textos en ese ancho, con sitio para el borde del foco.</summary>
        public int AltoPara(int ancho) { return Math.Max(Tema.P(30), Trazo.MedirParrafo(Text, Font, Libre(ancho)).Height + Trazo.MedirParrafo(aclaracion, Gris, Libre(ancho)).Height + Tema.P(8)); }
        public override Size GetPreferredSize(Size s) { int w = s.Width > 1 && s.Width < 32000 ? s.Width : Width; return new Size(w, AltoPara(w)); }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            Color suelo = Trazo.Suelo(this); float e = Tema.Escala; int w = Libre(Width);
            Size a = Trazo.MedirParrafo(Text, Font, w), b = Trazo.MedirParrafo(aclaracion, Gris, w);
            int y = Math.Max(0, (Height - a.Height - b.Height) / 2), s = (Height - Tema.P(22)) / 2;
            g.Clear(suelo);
            if (Focused && ShowFocusCues) { float c = 0; Trazo.Foco(g, new RectangleF(Sangria - 2 * Tema.P(2), Math.Max(0, y - 2 * Tema.P(2)), Math.Min(Math.Max(a.Width, b.Width), w) + 4 * Tema.P(2), Math.Min(Height, a.Height + b.Height + 4 * Tema.P(2))), suelo, ref c); }
            // la palanca: inclinada como el dedo, y con su palabra
            RectangleF caja = new RectangleF(0, s, Tema.P(52), Tema.P(22)); float u = Tema.P(22) / 22f;
            Trazo.Caja(g, !Enabled ? Tema.Borde : Checked ? Tema.Acento : raton.Encima ? Tema.Tenue : Tema.Filo, raton.Encima && Enabled ? Tema.Pulsado : Checked ? Tema.Encima : Tema.Hondo, caja, Trazo.Raya, 12.5f * u);
            float[] p = Checked ? new float[] { 33.5f, 3, 49, 3, 49, 9.4f, 43.5f, 19, 24.3f, 19 } : new float[] { 3, 3, 22, 3, 12.8f, 19, 3, 19 };
            PointF[] q = new PointF[p.Length / 2];
            for (int i = 0; i < q.Length; i++) q[i] = new PointF(p[2 * i] * caja.Width / 52, s + p[2 * i + 1] * u);
            using (SolidBrush l = new SolidBrush(!Enabled ? Tema.Borde : Checked ? Tema.Acento : Color.FromArgb(0x8A, 0x8A, 0x8A))) g.FillPolygon(l, q);
            Trazo.Centro(g, Checked ? "Sí" : "No", Tema.Negrita(9), new Rectangle(Tema.P(Checked ? 7 : 27), s, Tema.P(24), Tema.P(22)), !Enabled ? Tema.Filo : Checked ? Tema.Texto : Tema.Tenue, -1);
            Trazo.Parrafo(g, Text, Font, new Rectangle(Sangria, y, w, Math.Min(a.Height, Height - y)), Enabled ? ForeColor : Tema.Filo);
            Trazo.Parrafo(g, aclaracion, Gris, new Rectangle(Sangria, y + a.Height, w, Height - y - a.Height), Enabled ? Tema.Tenue : Tema.Filo);
        }
    }

    /// <summary>El sombrero del mago hecho constelacion, para donde sobra sitio. Muy tenue, y no se mueve.</summary>
    class Cielo : Lienzo
    {
        /// <summary>Los puntos del sombrero en una caja de 130 x 104: x, y y radio. El primero es la punta.</summary>
        static readonly float[] PUNTOS = { 27,14,6, 50,12,1.7f, 67,38,1.5f, 82,70,1.9f, 120,72,2.1f, 66,96,1.6f, 8,82,2.1f, 38,74,1.7f, 46,38,1.4f };
        static readonly int[] UNE = { 0,1, 1,2, 2,3, 3,4, 4,5, 5,6, 6,7, 7,8, 8,0, 7,3 };
        static readonly float[] SUELTAS = { 100,18,3.6f, 12,44,.8f, 92,46,.9f, 112,40,.7f, 4,10,.9f, 122,98,.8f, 20,60,.7f, 104,2,.7f };
        public const int ANCHO = 130, ALTO = 104;
        public Cielo() { AccessibleRole = AccessibleRole.Graphic; Contar("Adorno", null); }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            g.Clear(Trazo.Suelo(this));
            float e = Math.Min(Width / (float)ANCHO, Height / (float)ALTO), ox = (Width - ANCHO * e) / 2, oy = (Height - ALTO * e) / 2, k = Tema.Escala;
            using (Pen l = new Pen(Color.FromArgb(0x34, 0x34, 0x34), Trazo.Raya))
                for (int i = 0; i < UNE.Length; i += 2)
                {
                    float ax = PUNTOS[UNE[i] * 3], ay = PUNTOS[UNE[i] * 3 + 1], bx = PUNTOS[UNE[i + 1] * 3] - ax, by = PUNTOS[UNE[i + 1] * 3 + 1] - ay, h = 5 / (float)Math.Sqrt(bx * bx + by * by);   // la raya no llega a tocar la estrella
                    g.DrawLine(l, ox + (ax + bx * h) * e, oy + (ay + by * h) * e, ox + (ax + bx * (1 - h)) * e, oy + (ay + by * (1 - h)) * e);
                }
            for (int i = 0; i < PUNTOS.Length; i += 3) Punto(g, ox + PUNTOS[i] * e, oy + PUNTOS[i + 1] * e, PUNTOS[i + 2] * k, i == 0 ? Tema.Acento : Color.FromArgb(0x92, 0x92, 0x92));
            for (int i = 0; i < SUELTAS.Length; i += 3) Punto(g, ox + SUELTAS[i] * e, oy + SUELTAS[i + 1] * e, SUELTAS[i + 2] * k, Color.FromArgb(0x5C, 0x5C, 0x5C));
        }
        static void Punto(Graphics g, float x, float y, float r, Color c)
        {
            if (r > 3 * Tema.Escala) Trazo.Estrella(g, x, y, r, c); else using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        }
    }

    /// <summary>Un apartado del menu. El abierto lleva el fondo cortado a 60 grados y la marca de acento, que es una varita: con su chispa en la punta.</summary>
    class Opcion : Button
    {
        /// <summary>El unico icono que no es de Windows: el de quien administra, el mismo que lleva en la sala.</summary>
        public const string SOMBRERO = "sombrero";
        bool elegida, gente; int cuantos; readonly string icono; readonly Raton raton;
        public Opcion(string texto, string icono)
        {
            this.icono = icono; raton = new Raton(this); FlatStyle = FlatStyle.Flat; UseVisualStyleBackColor = false; BackColor = Tema.Panel; UseMnemonic = false;
            Font = Tema.Letra(11.25f); Text = texto; TextAlign = ContentAlignment.MiddleLeft; Size = new Size(Tema.P(184), Tema.P(40)); Margin = Padding.Empty; Cursor = Cursors.Hand;
        }
        public bool Elegida { get { return elegida; } set { if (elegida != value) { elegida = value; Contar(); } } }
        /// <summary>Lo que hay pendiente dentro. Con 0 no se pinta nada.</summary>
        public int Cuantos { get { return cuantos; } set { if (cuantos != value) { cuantos = value; Contar(); } } }
        /// <summary>Lo mismo, en verde: cuantas personas hay dentro ahora.</summary>
        public int Gente { get { return cuantos; } set { gente = true; Cuantos = value; } }
        void Contar() { AccessibleDescription = (elegida ? "Abierto. " : "") + (cuantos > 0 ? (gente ? "Personas dentro: " : "Pendientes: ") + cuantos + "." : ""); Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            float d = Height * Trazo.TAN, e = Tema.Escala; int x = Tema.P(16), fin;
            g.Clear(Trazo.Suelo(this));
            if (elegida || raton.Encima)
                using (SolidBrush b = new SolidBrush(elegida ? Tema.Boton : Trazo.Mezcla(Tema.Panel, Tema.Boton, .5)))
                    g.FillPolygon(b, new PointF[] { PointF.Empty, new PointF(Width - 18 * e, 0), new PointF(Width - 18 * e - d, Height), new PointF(0, Height) });
            if (elegida)
                using (SolidBrush b = new SolidBrush(Tema.Acento))
                {
                    float punta = 9 * e, corre = punta * Trazo.TAN;                     // la raya empieza debajo de la chispa
                    g.FillPolygon(b, new PointF[] { new PointF(Width - 14 * e - corre, punta), new PointF(Width - 8 * e - corre, punta), new PointF(Width - 7 * e - d, Height), new PointF(Width - 14 * e - d, Height) });
                    Trazo.Estrella(g, Width - 10 * e, 7 * e, 7 * e, Trazo.Mezcla(Tema.Acento, Color.White, .45));
                }
            Color tinta = !Enabled ? Tema.Filo : elegida || raton.Encima ? Tema.Texto : Color.FromArgb(0xC4, 0xC4, 0xC4);
            if (icono == SOMBRERO) Trazo.Sombrero(g, x - 2 * e, (Height - 20 * e) / 2 - e, 20 * e, tinta); else Trazo.Icono(g, icono, 16, new Rectangle(x, 0, Tema.P(16), Height), tinta);
            x += Tema.P(28);
            string n = cuantos > 99 ? "99+" : cuantos.ToString(), t = Text, cola = " (" + cuantos + ")"; Font f = Tema.Negrita(9);
            if (cuantos > 0 && t.EndsWith(cola)) t = t.Substring(0, t.Length - cola.Length);               // el numero ya va en su recuadro
            int lado = Tema.P(17), w = cuantos > 0 ? Math.Max(lado, Trazo.Ancho(n, f) + Tema.P(8)) : 0;
            fin = (int)(elegida ? Width - 18 * e - d : Width - 10 * e) - (w > 0 ? w + Tema.P(8) : 0);          // sin elegir no hay marca que esquivar
            Font l = Trazo.Cabe(t, elegida ? new Func<float, Font>(Tema.Negrita) : Tema.Letra, 11.25f, 9.75f, fin - x);
            Trazo.Centro(g, t, l, new Rectangle(x, 0, fin - x, Height), tinta, -1);
            if (w > 0)
            {
                Rectangle r = new Rectangle(x + Math.Min(Trazo.Ancho(t, l), fin - x) + Tema.P(8), (Height - lado) / 2, w, lado);
                Trazo.Cara(g, gente ? Tema.Bien : Tema.Texto, r, 0); Trazo.Centro(g, n, f, r, Tema.Negro, 0);
            }
            if (Focused && ShowFocusCues) using (Pen p = new Pen(Tema.Texto, Tema.P(2))) { p.Alignment = PenAlignment.Inset; g.DrawRectangle(p, Tema.P(2), Tema.P(2), Width - 2 * Tema.P(2), Height - 2 * Tema.P(2)); }
        }
    }

    /// <summary>El logo y el nombre, arriba del menu.</summary>
    class Marca : Lienzo
    {
        public Marca() { Size = new Size(Tema.P(184), Tema.P(80)); Margin = new Padding(0, Tema.P(8), 0, Tema.P(8)); Contar(Datos.NOMBRE, null); }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            int lado = Tema.P(64), y = (Height - lado) / 2, x = Tema.P(89), base1 = y + lado / 2 - Tema.P(3);
            g.Clear(Trazo.Suelo(this));
            Mago.Sello(g, new Rectangle(Tema.P(14), y, lado, lado));
            Trazo.Renglon(g, "Panas crew", Tema.Negrita(14.25f), x, base1, Width - x, Tema.Texto, -1);
            Trazo.Renglon(g, "game boost", Tema.Letra(12.75f), x, base1 + Tema.P(21), Width - x, Tema.Tenue, -1);
        }
    }

    /// <summary>Los cinco colores que se pueden elegir. Con el raton o con las flechas.</summary>
    class Muestras : Lienzo
    {
        public event Action Cambia;
        int encima = -1;
        public Muestras() { ConTeclado(); Size = new Size(Tema.P(272), Tema.P(38)); Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.RadioButton; Nombrar(); }
        static int Elegido { get { return Math.Max(0, Array.FindIndex(Tema.Colores, delegate(string[] c) { return c[0] == Tema.ColorClave; })); } }
        void Nombrar() { Contar("Color del programa: " + Tema.Colores[Elegido][1], "Con las flechas se elige otro color."); }
        Rectangle Hueco(int i) { int n = Tema.Colores.Length, h = Tema.P(4), a = i * (Width + h) / n, b = (i + 1) * (Width + h) / n - h; return new Rectangle(a, 0, b - a, Height); }
        int En(int x) { for (int i = 0; i < Tema.Colores.Length; i++) if (x >= Hueco(i).Left && x < Hueco(i).Right) return i; return -1; }
        void Elegir(int i)
        {
            if (i < 0 || i >= Tema.Colores.Length || i == Elegido) return;
            Tema.ElegirColor(Tema.Colores[i][0]); Nombrar(); Invalidate();
            if (Cambia != null) Cambia();
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Elegir(En(e.X)); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = En(e.X); if (i != encima) { encima = i; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); encima = -1; Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int n = Tema.Colores.Length, i = e.KeyCode == Keys.Left || e.KeyCode == Keys.Up ? Elegido + n - 1 : e.KeyCode == Keys.Right || e.KeyCode == Keys.Down ? Elegido + 1 : -1;
            if (i >= 0) { Elegir(i % n); e.Handled = true; }
        }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            Color suelo = Trazo.Suelo(this); int dos = Tema.P(2);
            g.Clear(suelo);
            for (int i = 0; i < Tema.Colores.Length; i++)
            {
                RectangleF r = Hueco(i); Color c = Tema.De(Tema.Colores[i][2]); float nada = 0;
                if (i == Elegido && ConFoco) r = Trazo.Foco(g, r, suelo, ref nada); else r.Inflate(-2 * dos, -2 * dos);
                if (i != Elegido) { Trazo.Cara(g, i == encima ? Trazo.Mezcla(c, Color.White, .35) : c, r, 0); continue; }
                Trazo.Caja(g, Tema.Texto, suelo, r, dos, 0);
                r.Inflate(-2 * dos, -2 * dos); Trazo.Cara(g, c, r, 0);
                float lado = Math.Min(20 * Tema.Escala, r.Height * .9f);
                Trazo.Visto(g, r.X + (r.Width - lado) / 2, r.Y + (r.Height - lado) / 2, lado / 20, Tema.Negro);
            }
        }
    }

    /// <summary>Lista desplegable oscura: 34 de alto y filas de 30.</summary>
    class Desplegable : ComboBox
    {
        readonly Raton raton;
        [StructLayout(LayoutKind.Sequential)] struct RECTA { public int X, Y, Derecha, Abajo; }
        [StructLayout(LayoutKind.Sequential)] struct PARTES { public int Largo; public RECTA Texto, Flecha; public int Estado; public IntPtr Caja, Campo, Lista; }
        [DllImport("user32.dll")] static extern bool GetComboBoxInfo(IntPtr v, ref PARTES p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr v, int mensaje, IntPtr w, IntPtr l);

        public Desplegable()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            raton = new Raton(this); DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; FlatStyle = FlatStyle.Flat; BackColor = Tema.Hondo; ForeColor = Tema.Texto;
            Font = Tema.F(10.5f); ItemHeight = Tema.P(34) - 6; Width = Tema.P(180); Cursor = Cursors.Hand; Margin = new Padding(0, 0, Tema.P(8), 0); Tema.Oscuro(this, "DarkMode_CFD");
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Height != Tema.P(34)) ItemHeight = Math.Max(1, ItemHeight + Tema.P(34) - Height);       // el sistema le suma sus bordes, y no siempre los mismos
            SendMessage(Handle, 0x153, IntPtr.Zero, (IntPtr)Tema.P(30));                            // y las filas de la lista, aparte
            PARTES p = new PARTES(); p.Largo = Marshal.SizeOf(typeof(PARTES));
            try { if (GetComboBoxInfo(Handle, ref p) && p.Lista != IntPtr.Zero) Nativo.SetWindowTheme(p.Lista, "DarkMode_Explorer", null); } catch (Exception) { }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        protected override void OnDropDown(EventArgs e) { base.OnDropDown(e); Invalidate(); }
        protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Invalidate(); }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            bool foco = Focused && ShowFocusCues;
            Trazo.Caja(g, !Enabled ? Tema.Borde : foco ? Tema.Texto : raton.Encima || DroppedDown ? Tema.Tenue : Tema.Filo, raton.Encima && Enabled ? Tema.Boton : BackColor, ClientRectangle, foco ? Tema.P(2) : Trazo.Raya, 0);
            int x = Tema.P(10), flecha = Tema.P(12);
            Trazo.Icono(g, "\uE70D", 11, new Rectangle(Width - x - flecha, 0, flecha, Height), Enabled ? Tema.Texto : Tema.Filo);
            Trazo.Centro(g, SelectedIndex < 0 ? "" : GetItemText(Items[SelectedIndex]), Font, new Rectangle(x, 0, Width - 2 * x - flecha - Tema.P(8), Height), Enabled ? ForeColor : Tema.Filo, -1);
        }
        /// <summary>Una fila de la lista abierta.</summary>
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            bool encima = (e.State & DrawItemState.Selected) != 0;
            Trazo.Fino(e.Graphics); Trazo.Cara(e.Graphics, encima ? Tema.Pulsado : Tema.Boton, e.Bounds, 0);
            Trazo.Centro(e.Graphics, GetItemText(Items[e.Index]), Font, new Rectangle(e.Bounds.X + Tema.P(10), e.Bounds.Y, e.Bounds.Width - Tema.P(20), e.Bounds.Height), Tema.Texto, -1);
        }
    }

    /// <summary>Un hueco para escribir: 34 de alto, con el borde blanco mientras se escribe.</summary>
    class Campo : Panel
    {
        public readonly TextBox Caja = new TextBox();
        public Campo(int largo, string para)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Caja.BorderStyle = BorderStyle.None; Caja.BackColor = Tema.Hondo; Caja.ForeColor = Tema.Texto; Caja.Font = Tema.F(10.5f); Caja.MaxLength = Math.Max(0, largo); Caja.AccessibleName = para;
            BackColor = Tema.Hondo; Cursor = Cursors.IBeam; Margin = new Padding(0, 0, Tema.P(8), Tema.P(8)); Controls.Add(Caja); Size = new Size(Tema.P(300), Tema.P(34));
            EventHandler pinta = delegate { Invalidate(); };
            Caja.GotFocus += pinta; Caja.LostFocus += pinta; Caja.EnabledChanged += pinta; Caja.SizeChanged += delegate { PerformLayout(); };
            Click += delegate { Caja.Focus(); };
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int x = Tema.P(10), h = Caja.Multiline ? Math.Max(1, Height - Tema.P(16)) : Caja.Height;
            Caja.SetBounds(x, (Height - h) / 2, Math.Max(1, Width - 2 * x), h);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo) { Trazo.Caja(g, !Caja.Enabled ? Tema.Borde : Caja.Focused ? Tema.Texto : Tema.Filo, BackColor, ClientRectangle, Caja.Focused ? Tema.P(2) : Trazo.Raya, 0); }
    }

    /// <summary>Barra de avance: tramos inclinados en acento.</summary>
    class Avance : Lienzo
    {
        int valor;
        public Avance() { Size = new Size(Tema.P(400), Tema.P(12)); AccessibleRole = AccessibleRole.ProgressBar; Contar("Avance: 0 %", null); }
        /// <summary>De 0 a 100. Solo repinta si se llena o se vacia algun tramo.</summary>
        public int Valor
        {
            get { return valor; }
            set
            {
                int antes = valor, n = Trazo.CuantosTramos(Width, Height); valor = Math.Max(0, Math.Min(100, value));
                if (valor != antes) Contar("Avance: " + valor + " %", null);
                if (Trazo.Llenos(valor / 100.0, n) != Trazo.Llenos(antes / 100.0, n)) Invalidate();
            }
        }
        protected override void Pintar(Graphics g, Rectangle trozo) { g.Clear(Trazo.Suelo(this)); Trazo.Tramos(g, ClientRectangle, valor / 100.0, Tema.Acento); }
    }

    /// <summary>Lista en columnas, con filas del alto que se pida y casillas propias. Sigue siendo un ListView: el teclado, los lectores de pantalla y las pruebas la ven como siempre.</summary>
    class Tabla : ListView
    {
        [StructLayout(LayoutKind.Sequential)] struct RECTA { public int X, Y, Derecha, Abajo; }
        [StructLayout(LayoutKind.Sequential)] struct AVISO { public IntPtr Ventana, Id; public int Codigo; }
        [StructLayout(LayoutKind.Sequential)] struct PINTA { public AVISO Aviso; public int Fase; public IntPtr Dc; public RECTA Sitio; public IntPtr Cual; public int Estado; public IntPtr Dato; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr v, int mensaje, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr v, int indice, int valor);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr v, out RECTA r);
        [DllImport("user32.dll")] static extern bool ShowScrollBar(IntPtr v, int cual, bool si);

        int alto = 34, estira; int[] pedidas, puestas; bool ajusta, pedido;
        /// <summary>Los anchos van a escala 1.</summary>
        public Tabla(params int[] anchos)
        {
            DoubleBuffered = true; View = View.Details; FullRowSelect = true; HideSelection = false; BorderStyle = BorderStyle.None; HeaderStyle = ColumnHeaderStyle.None; ShowItemToolTips = true;
            BackColor = Tema.Hondo; ForeColor = Tema.Texto; Font = Tema.F(9.75f); Margin = Padding.Empty;
            foreach (int a in anchos) Columns.Add("", Tema.P(a));
            SmallImageList = Lista(Tema.P(22), Tema.P(22));
            UseCompatibleStateImageBehavior = false; Casillas(); Tema.Oscuro(this);
        }
        /// <summary>Las dos imagenes de estado (sin marcar y marcada). La fila las pinta ella, pero son las que dicen a Windows cuanto mide de alto y donde vale el raton para marcar.</summary>
        void Casillas()
        {
            int w = Tema.P(38), h = Math.Max(1, Math.Min(256, Tema.P(alto)) - 1), lado = Math.Min(Tema.P(20), h); ImageList antes = StateImageList, l = Lista(w, h);
            for (int i = 0; i < 2; i++) using (Bitmap b = new Bitmap(w, h)) { using (Graphics g = Graphics.FromImage(b)) { Trazo.Fino(g); Trazo.Casilla(g, Tema.P(8), (h - lado) / 2, lado, i == 1, false, true); } l.Images.Add(b); }
            StateImageList = l; if (antes != null) antes.Dispose();
        }
        /// <summary>Ya creada por dentro: asi copia cada imagen al anadirla, y quien la anade puede liberar la suya enseguida.</summary>
        static ImageList Lista(int w, int h) { ImageList l = new ImageList(); l.ColorDepth = ColorDepth.Depth32Bit; l.ImageSize = new Size(w, h); if (l.Handle == IntPtr.Zero) l.Images.Clear(); return l; }
        /// <summary>A escala 1, con su linea incluida.</summary>
        public int AltoFila { get { return alto; } set { if (alto != value) { alto = value; Casillas(); } } }
        /// <summary>La columna que ocupa lo que sobra, o -1.</summary>
        public int Estira { get { return estira; } set { estira = value; Estirar(); } }
        /// <summary>Si no es null, pinta ella el contenido de cada celda. El hueco que recibe ya va sin la casilla, sin el icono y sin margenes, alineado con la cabecera.</summary>
        public Action<Graphics, Rectangle, ListViewItem, int> Celda { get; set; }

        protected override void Dispose(bool d) { if (d) { ImageList a = SmallImageList, b = StateImageList; base.Dispose(d); if (a != null) a.Dispose(); if (b != null) b.Dispose(); } else base.Dispose(d); }
        bool naciendo;
        /// <summary>Al crearse por dentro se vuelven a meter las filas, y llega un aviso por cada casilla como si alguien la hubiera tocado. No es verdad: no se pasa.</summary>
        protected override void OnHandleCreated(EventArgs e) { naciendo = true; try { base.OnHandleCreated(e); } finally { naciendo = false; } Estirar(); }
        protected override void OnItemChecked(ItemCheckedEventArgs e) { if (!naciendo) base.OnItemChecked(e); }
        /// <summary>Al deshacerse por dentro, Windows destruye tambien las imagenes de las casillas, aunque no son suyas. Se le quitan antes: si la lista se rehace, siguen valiendo.</summary>
        protected override void OnHandleDestroyed(EventArgs e) { SendMessage(Handle, 0x1003, (IntPtr)2, IntPtr.Zero); base.OnHandleDestroyed(e); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Estirar(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); if (Items.Count > 0 && FocusedItem == null) Items[0].Focused = true; }

        /// <summary>Las columnas ocupan justo el ancho que hay: nunca hace falta moverse a los lados. Si no caben, encogen todas.</summary>
        void Estirar()
        {
            int n = Columns.Count, fijas = 0, otras = 0;
            if (!IsHandleCreated || ajusta || n == 0 || estira < 0 || estira >= n) return;
            if (puestas == null || puestas.Length != n) { puestas = new int[n]; pedidas = new int[n]; }
            for (int i = 0; i < n; i++) { int w = Columns[i].Width; if (w != puestas[i]) pedidas[i] = w; if (i != estira) fijas += pedidas[i]; }
            int libre = ClientSize.Width, minimo = Math.Max(Tema.P(40), Math.Min(Tema.P(120), pedidas[estira]));
            double k = fijas > 0 && libre - fijas < minimo ? Math.Max(.2, (libre - minimo) / (double)fijas) : 1;
            ajusta = true;
            for (int i = 0; i < n; i++) if (i != estira) { puestas[i] = (int)(pedidas[i] * k); otras += puestas[i]; }
            puestas[estira] = Math.Max(Tema.P(20), libre - otras);
            for (int i = 0; i < n; i++) if (Columns[i].Width != puestas[i]) Columns[i].Width = puestas[i];
            ajusta = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x4E)                                                      // la cabecera
            {
                AVISO a = (AVISO)Marshal.PtrToStructure(m.LParam, typeof(AVISO));
                if (a.Codigo == -12) { m.Result = (IntPtr)Cabecera((PINTA)Marshal.PtrToStructure(m.LParam, typeof(PINTA))); return; }
                if (estira >= 0 && (a.Codigo == -306 || a.Codigo == -326 || a.Codigo == -305 || a.Codigo == -325)) { m.Result = (IntPtr)1; return; }        // las columnas no se arrastran: miden lo que tienen que medir
            }
            if (m.Msg == 0x204E && ((AVISO)Marshal.PtrToStructure(m.LParam, typeof(AVISO))).Codigo == -12)            // las filas y lo que queda debajo
            {
                // Con el estilo de Windows para que las filas las pinte el programa (LVS_OWNERDRAWFIXED), el raton deja de marcar
                // las casillas. Asi se pinta lo mismo y la lista sigue siendo la suya: raton, teclado y lector de pantalla.
                PINTA d = (PINTA)Marshal.PtrToStructure(m.LParam, typeof(PINTA)); m.Result = d.Fase == 1 ? (IntPtr)0x30 : d.Fase == 0x10001 ? (IntPtr)4 : IntPtr.Zero;
                try
                {
                    if (d.Fase == 0x10001 && (int)d.Cual >= 0 && (int)d.Cual < Items.Count)
                        using (Graphics g = Graphics.FromHdc(d.Dc)) { ListViewItem i = Items[(int)d.Cual]; Trazo.Fino(g); Fila(g, i, GetItemRect(i.Index), Focused && i.Focused && ShowFocusCues); }
                    else if (d.Fase == 2)                                           // el tema oscuro raya las columnas hasta abajo, y eso se tapa
                        using (Graphics g = Graphics.FromHdc(d.Dc)) { int y = Fin; Trazo.Cara(g, BackColor, new RectangleF(0, y, ClientSize.Width, ClientSize.Height - y), 0); }
                }
                catch (Exception) { }
                return;
            }
            if (m.Msg == 0x83 && estira >= 0) { int s = Nativo.GetWindowLong(Handle, -16); if ((s & 0x100000) != 0) SetWindowLong(Handle, -16, s & ~0x100000); }         // sin barra de abajo ni un instante
            base.WndProc(ref m);
            if (m.Msg == 0x5 && IsHandleCreated) { Estirar(); if (!pedido) { pedido = true; BeginInvoke(new MethodInvoker(SinBarra)); } }           // tambien cuando aparece o se va la barra del lado
        }
        /// <summary>
        /// Al salir la barra del lado, la lista echa sus cuentas con las columnas de antes y pone tambien la de abajo, ya encogidas
        /// las columnas. Se quita en cuanto acaba, antes de que se pinte.
        /// </summary>
        void SinBarra() { pedido = false; if (IsHandleCreated && estira >= 0 && (Nativo.GetWindowLong(Handle, -16) & 0x100000) != 0) ShowScrollBar(Handle, 0, false); }

        /// <summary>Donde acaba la ultima fila, o la cabecera si no hay ninguna.</summary>
        int Fin
        {
            get
            {
                if (Items.Count > 0) return Math.Max(0, GetItemRect(Items.Count - 1).Bottom);
                RECTA r = new RECTA(); IntPtr c = HeaderStyle == ColumnHeaderStyle.None ? IntPtr.Zero : SendMessage(Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);
                return c != IntPtr.Zero && GetClientRect(c, out r) ? r.Abajo : 0;
            }
        }
        /// <summary>El sitio del contenido de una columna dentro de una fila.</summary>
        Rectangle Hueco(int columna, int x, int y, int alto) { int a = columna == 0 ? Tema.P(10) : 0; return new Rectangle(x + a, y, Math.Max(0, Columns[columna].Width - a - Tema.P(columna == Columns.Count - 1 ? 10 : 8)), alto); }
        void Fila(Graphics g, ListViewItem i, Rectangle r, bool foco)
        {
            int raya = Trazo.Raya, x = r.X;
            Trazo.Cara(g, i.Selected ? Tema.Encima : i.BackColor, r, 0);
            Trazo.Cara(g, Tema.Borde, new RectangleF(r.X, r.Bottom - raya, r.Width, raya), 0);
            for (int c = 0; c < Columns.Count; c++)
            {
                Rectangle s = Hueco(c, x, r.Y, r.Height - raya); x += Columns[c].Width;
                if (c == 0)
                {
                    if (CheckBoxes) { int lado = Math.Min(Tema.P(20), s.Height - 2); Trazo.Casilla(g, s.X, s.Y + (s.Height - lado) / 2, lado, i.Checked, false, Enabled); s.X += Tema.P(32); s.Width -= Tema.P(32); }
                    int k = SmallImageList == null ? -1 : i.ImageIndex >= 0 ? i.ImageIndex : string.IsNullOrEmpty(i.ImageKey) ? -1 : SmallImageList.Images.IndexOfKey(i.ImageKey);
                    if (k >= 0 && k < SmallImageList.Images.Count) { Size t = SmallImageList.ImageSize; SmallImageList.Draw(g, s.X, s.Y + (s.Height - t.Height) / 2, k); s.X += t.Width + Tema.P(10); s.Width -= t.Width + Tema.P(10); }
                }
                if (s.Width < 1) continue;
                if (Celda == null) { Normal(g, s, i, c); continue; }
                GraphicsState antes = g.Save();
                try { Celda(g, s, i, c); } finally { g.Restore(antes); }
            }
            if (foco) using (Pen p = new Pen(Tema.Texto, Tema.P(2))) { p.Alignment = PenAlignment.Inset; g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height - raya); }
        }
        /// <summary>El texto de una celda, como cuando «Celda» es null. Para las columnas que no llevan nada especial.</summary>
        public void Normal(Graphics g, Rectangle r, ListViewItem i, int columna)
        {
            if (columna >= i.SubItems.Count) return;
            ListViewItem.ListViewSubItem s = i.SubItems[columna]; bool suya = columna > 0 && !i.UseItemStyleForSubItems;
            Trazo.Centro(g, s.Text, suya ? s.Font : i.Font, r, !Enabled ? Tema.Filo : suya ? s.ForeColor : i.ForeColor, Lado(columna));
        }
        int Lado(int columna) { HorizontalAlignment a = Columns[columna].TextAlign; return a == HorizontalAlignment.Left ? -1 : a == HorizontalAlignment.Center ? 0 : 1; }
        /// <summary>Letra gris y una linea fina debajo.</summary>
        int Cabecera(PINTA d)
        {
            if (d.Fase != 1 && d.Fase != 0x10001 && d.Fase != 2) return 0;
            Rectangle r = Rectangle.FromLTRB(d.Sitio.X, d.Sitio.Y, d.Sitio.Derecha, d.Sitio.Abajo); int c = (int)d.Cual, raya = Trazo.Raya;
            using (Graphics g = Graphics.FromHdc(d.Dc))
            {
                if (d.Fase == 2) { int fin = 0; foreach (ColumnHeader h in Columns) fin += h.Width; if (fin < r.Right) r = Rectangle.FromLTRB(fin, r.Y, r.Right, r.Bottom); else return 0; }
                Trazo.Fino(g); Trazo.Cara(g, BackColor, r, 0); Trazo.Cara(g, Tema.Borde, new RectangleF(r.X, r.Bottom - raya, r.Width, raya), 0);
                if (d.Fase == 0x10001 && c >= 0 && c < Columns.Count) Trazo.Centro(g, Columns[c].Text, Tema.F(9), Hueco(c, r.X, r.Y, r.Height - raya), Tema.Tenue, Lado(c));
            }
            return d.Fase == 1 ? 0x30 : d.Fase == 2 ? 0 : 4;                        // avisar de cada columna y al final; de lo demas no se pinta nada
        }
    }

    /// <summary>Un resultado de la revision, con su boton para arreglarlo si lo hay.</summary>
    class Tarjeta : Panel
    {
        readonly Hallazgo h; readonly Label titulo, detalle; readonly Boton boton;
        public Tarjeta(Hallazgo h)
        {
            this.h = h; DoubleBuffered = true; ResizeRedraw = true; Margin = new Padding(0, 0, 0, Tema.P(8));
            titulo = Tema.Rotulo(h.Titulo, Tema.Negrita(12.75f), Tema.Texto); detalle = Tema.Rotulo(h.Texto, Tema.F(10.5f), Color.FromArgb(0xD0, 0xD0, 0xD0));
            titulo.AutoSize = detalle.AutoSize = false;
            Controls.Add(titulo); Controls.Add(detalle);
            Aspecto();
            if (h.Hecho != null || h.Boton == null || h.Arreglo == null) return;
            boton = new Boton(h.Boton, false); boton.UseMnemonic = false;
            Controls.Add(boton);
            boton.Click += delegate
            {
                boton.Enabled = false; boton.Update();
                string r = h.Arreglar();
                detalle.Text = h.Hecho != null ? r : r == "Abierto." ? h.Texto : r + "\n\n" + h.Texto;           // los pasos se quedan: hacen falta justo despues de pulsar
                boton.Enabled = h.Hecho == null; boton.Visible = h.Hecho == null;
                Aspecto(); Acomodar(Width);
            };
        }
        bool Hecho { get { return h.Hecho != null; } }
        string Etiqueta { get { return Hecho ? "SOLUCIONADO" : h.Nivel == Nivel.Grave ? "GRAVE" : h.Nivel == Nivel.Aviso ? "AVISO" : "BIEN"; } }
        Color Tono { get { return Hecho || h.Nivel == Nivel.Bien ? Tema.Bien : h.Nivel == Nivel.Grave ? Tema.Grave : Tema.Aviso; } }
        void Aspecto()
        {
            BackColor = !Hecho && h.Nivel == Nivel.Grave ? Tema.FondoGrave : Tema.Panel;
            titulo.AccessibleName = Etiqueta.Substring(0, 1) + Etiqueta.Substring(1).ToLowerInvariant() + ": " + h.Titulo;                // la etiqueta va pintada: aqui se dice
            Invalidate();
        }
        static int Columna { get { return Trazo.Ancho("SOLUCIONADO", Tema.Negrita(9)) + Tema.P(16); } }                 // todas igual de anchas: los titulos quedan en columna

        public void Acomodar(int ancho)
        {
            int m = Tema.P(14), x = m + Columna + m, b = boton == null || Hecho ? 0 : boton.PreferredSize.Width + m, util = Math.Max(Tema.P(80), ancho - x - m - b);
            int a1 = Trazo.MedirParrafo(titulo.Text, titulo.Font, util).Height, a2 = Trazo.MedirParrafo(detalle.Text, detalle.Font, util).Height, hueco = a2 > 0 ? Tema.P(3) : 0;
            int alto = Math.Max(a1 + hueco + a2 + Tema.P(24), b > 0 ? boton.PreferredSize.Height + Tema.P(20) : Tema.P(46)), y = (alto - a1 - hueco - a2) / 2;
            titulo.SetBounds(x, y, util + 2, a1); detalle.SetBounds(x, y + a1 + hueco, util + 2, a2);
            Size = new Size(ancho, alto);
            if (b > 0) boton.Location = new Point(ancho - boton.PreferredSize.Width - m, (alto - boton.PreferredSize.Height) / 2);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            Trazo.Cara(g, BackColor, ClientRectangle, 0);
            Rectangle r = new Rectangle(Tema.P(14), titulo.Top + Math.Max(0, (Trazo.Asiento(titulo.Font)[1] - Tema.P(20)) / 2), Columna, Tema.P(20));
            Trazo.Cara(g, Tono, r, 0); Trazo.Centro(g, Etiqueta, Tema.Negrita(9), r, Tema.Negro, 0);
        }
    }

    /// <summary>Una sala: como se llama, quien hay dentro ahora y el boton para entrar.</summary>
    class TarjetaSala : Panel
    {
        string[] sala, gente = new string[0]; bool aqui, sabe; readonly Boton boton = new Boton("Entrar", false), salir = new Boton("Salir", false);
        public TarjetaSala(string[] sala, Action<string[]> entrar)
        {
            this.sala = sala; DoubleBuffered = true; ResizeRedraw = true; BackColor = Tema.Panel; Margin = Padding.Empty; Height = Tema.P(64);
            boton.Click += delegate { entrar(this.sala); }; Controls.Add(boton);
            salir.Click += delegate { Sala.Salir(); }; salir.Visible = false; Controls.Add(salir);
        }
        /// <summary>Si es la misma, se aprovecha la tarjeta: rehacerla quitaria de debajo el boton que se esta pulsando.</summary>
        public bool Es(string[] s) { return s[0] == sala[0] && s[1] == sala[1]; }
        /// <param name="aqui">Es en la que se esta hablando desde este equipo.</param>
        /// <param name="sabe">El servidor contesta: si no, quien habia ya no vale.</param>
        public void Poner(string[] s, bool aqui, bool sabe, bool principal)
        {
            List<string> l = new List<string>();
            if (aqui) l.Add("Tú");
            if (sabe) l.AddRange(Gente(s));
            sala = s; gente = l.ToArray(); this.aqui = aqui; this.sabe = sabe;
            boton.Text = aqui ? "Ver la sala" : "Entrar"; boton.Principal = principal; salir.Visible = aqui; salir.AccessibleName = "Salir de " + s[1];
            string quien = gente.Length > 0 ? string.Join(", ", gente) : sabe ? NADIE : NOSABE;
            Text = AccessibleName = s[1] + ": " + quien;                                    // lo pintado, para los lectores de pantalla
            boton.AccessibleName = (aqui ? "Ver la sala " : "Entrar a ") + s[1]; boton.AccessibleDescription = gente.Length > 0 ? "Dentro: " + quien + "." : quien;
            Invalidate(); PerformLayout();
        }
        const string NADIE = "No hay nadie dentro ahora", NOSABE = "Sin conexión con el servidor: no se puede ver quién hay dentro";
        public static string[] Gente(string[] s) { return s.Length > 2 && s[2] != "" ? s[2].Split('\n') : new string[0]; }

        static int Orilla { get { return Tema.P(14); } }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int x = Width - Orilla;
            foreach (Boton b in new Boton[] { aqui ? salir : null, boton }) if (b != null) { Size s = b.PreferredSize; b.Bounds = new Rectangle(x -= s.Width, (Height - s.Height) / 2, s.Width, s.Height); x -= Tema.P(8); }
        }
        protected override void OnPaint(PaintEventArgs e) { Trazo.Pintar(this, e, Pintar); }
        void Pintar(Graphics g, Rectangle trozo)
        {
            float d = Height * Trazo.TAN, k = 76 * Tema.Escala, raya = 7 * Tema.Escala, hueco = 4 * Tema.Escala;
            g.Clear(BackColor);
            // la inclinacion de siempre, con su marca: en acento donde se esta, en verde donde hay gente
            using (SolidBrush b = new SolidBrush(Tema.Boton)) g.FillPolygon(b, new PointF[] { PointF.Empty, new PointF(k, 0), new PointF(k - d, Height), new PointF(0, Height) });
            if (gente.Length > 0) using (SolidBrush b = new SolidBrush(aqui ? Tema.Acento : Tema.Bien)) g.FillPolygon(b, new PointF[] { new PointF(k + hueco, 0), new PointF(k + hueco + raya, 0), new PointF(k + hueco + raya - d, Height), new PointF(k + hueco - d, Height) });
            Trazo.Icono(g, "\uE95B", 22, new Rectangle(Tema.P(14), 0, Tema.P(30), Height), gente.Length > 0 ? Tema.Texto : Tema.Tenue);

            Font f = Tema.Negrita(12.75f), chica = Tema.F(10); int[] a = Trazo.Asiento(f), c = Trazo.Asiento(chica);
            int x = Tema.P(98), fin = boton.Left - Orilla, salto = Tema.P(5), y = (Height - a[2] - salto - c[1]) / 2;                                // las mayusculas de arriba y el renglon de abajo, centrados juntos
            Trazo.Renglon(g, sala[1], f, x, y + a[2], fin - x, Tema.Texto, -1);
            Rectangle abajo = new Rectangle(x, y + a[2] + salto, fin - x, c[1]);
            if (gente.Length == 0) { Trazo.Renglon(g, sabe ? NADIE : NOSABE, chica, x, abajo.Y + c[0], abajo.Width, Tema.Tenue, -1); return; }
            int punto = Tema.P(7), trasPunto = Tema.P(6), entre = Tema.P(16);
            for (int i = 0; i < gente.Length; i++)
            {
                int quedan = gente.Length - i, mas = quedan > 1 ? entre + Trazo.Ancho("+" + (quedan - 1), chica) : 0, w = punto + trasPunto + Trazo.Ancho(gente[i], chica);
                if (i > 0 && x + w + mas > fin) { Trazo.Renglon(g, "+" + quedan, chica, x, abajo.Y + c[0], fin - x, Tema.Tenue, -1); return; }
                using (SolidBrush b = new SolidBrush(Tema.Bien)) g.FillEllipse(b, x, abajo.Y + c[0] - (Trazo.Asiento(chica)[2] + punto) / 2f, punto, punto);
                x += punto + trasPunto;
                Trazo.Renglon(g, gente[i], chica, x, abajo.Y + c[0], Math.Min(fin - mas, x + w) - x, Color.FromArgb(0xD0, 0xD0, 0xD0), -1);
                x += w - punto - trasPunto + entre;
            }
        }
    }

    /// <summary>En lugar de los cuadros de Windows, que son blancos. Intro acepta y Escape cierra.</summary>
    static class Cuadro
    {
        public static void Decir(IWin32Window dueno, string texto) { using (Form f = Hacer(dueno, texto, "Aceptar", null)) f.ShowDialog(dueno); }
        public static bool Preguntar(IWin32Window dueno, string texto, string si, string no) { using (Form f = Hacer(dueno, texto, si, no)) return f.ShowDialog(dueno) == DialogResult.Yes; }

        internal static Form Hacer(IWin32Window dueno, string texto, string si, string no)
        {
            Form f = new Form(); if (dueno == null) Tema.Medir(f);          // puede salir antes que ninguna ventana
            int m = Tema.P(24), barra = Tema.P(60);
            f.Text = Datos.NOMBRE; f.AutoScaleMode = AutoScaleMode.None; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = f.MinimizeBox = f.ShowIcon = false; f.ShowInTaskbar = dueno == null;
            f.StartPosition = dueno == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent; f.BackColor = Tema.Fondo; f.ForeColor = Tema.Texto; f.Font = Tema.F(10.5f);
            Tema.Barra(f);
            Panel abajo = new Panel(); abajo.BackColor = Tema.Panel;
            Boton a = new Boton(si, true), b = no == null ? null : new Boton(no, false); int botones = a.PreferredSize.Width + (b == null ? 0 : Tema.P(8) + b.PreferredSize.Width);
            Label l = Tema.Rotulo(texto, Tema.F(10.5f), Tema.Texto); l.AutoSize = false;
            int ancho = Math.Max(Tema.P(300), Math.Max(botones, Math.Min(Tema.P(440), Trazo.MedirParrafo(texto, l.Font, int.MaxValue).Width + 2)));
            int alto = Trazo.MedirParrafo(texto, l.Font, ancho).Height, tope = Math.Max(Tema.P(120), Screen.FromPoint(Cursor.Position).WorkingArea.Height - barra - 2 * m - Tema.P(80));
            Panel arriba = new Panel(); arriba.SetBounds(m, m, ancho + (alto > tope ? SystemInformation.VerticalScrollBarWidth : 0), Math.Min(alto, tope)); arriba.AutoScroll = alto > tope; Tema.Oscuro(arriba);
            l.SetBounds(0, 0, ancho, alto); arriba.Controls.Add(l);
            f.ClientSize = new Size(arriba.Width + 2 * m, arriba.Height + 2 * m + barra);
            abajo.SetBounds(0, f.ClientSize.Height - barra, f.ClientSize.Width, barra);
            abajo.Paint += delegate(object o, PaintEventArgs e) { using (SolidBrush q = new SolidBrush(Tema.Borde)) e.Graphics.FillRectangle(q, 0, 0, abajo.Width, Trazo.Raya); };
            int x = f.ClientSize.Width - m;
            foreach (Boton q in b == null ? new Boton[] { a } : new Boton[] { b, a }) { Size s = q.PreferredSize; x -= s.Width; q.SetBounds(x, (barra - s.Height) / 2, s.Width, s.Height); x -= Tema.P(8); }
            a.DialogResult = b == null ? DialogResult.OK : DialogResult.Yes; a.TabIndex = 0; abajo.Controls.Add(a);
            if (b != null) { b.DialogResult = DialogResult.No; b.TabIndex = 1; abajo.Controls.Add(b); }
            f.Controls.Add(abajo); f.Controls.Add(arriba); f.AcceptButton = a; f.CancelButton = b ?? a; f.ActiveControl = a;
            return f;
        }
    }

    /// <summary>El menu del icono junto al reloj, con los mismos grises.</summary>
    class MenuOscuro : ToolStripProfessionalRenderer
    {
        public MenuOscuro() { RoundedEdges = false; }
        static void Llenar(Graphics g, Color c, Rectangle r) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r); }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { Llenar(e.Graphics, Tema.Panel, e.AffectedBounds); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (Pen p = new Pen(Tema.Borde)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { Llenar(e.Graphics, e.Item.Selected && e.Item.Enabled ? Tema.Encima : Tema.Panel, new Rectangle(1, 0, e.Item.Width - 1, e.Item.Height)); }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { Llenar(e.Graphics, Tema.Borde, new Rectangle(Tema.P(8), e.Item.Height / 2, e.Item.Width - Tema.P(16), Trazo.Raya)); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Tema.Texto : Tema.Filo; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Tema.Tenue; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Trazo.Fino(e.Graphics); int l = Math.Min(Tema.P(16), e.Item.Height - 4); Rectangle r = e.ImageRectangle;
            Trazo.Casilla(e.Graphics, r.X + (r.Width - l) / 2, (e.Item.Height - l) / 2, l, true, false, e.Item.Enabled);
        }
    }
}
