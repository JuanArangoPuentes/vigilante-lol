using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>La foto del logo hace de aguja: el dedo senala y es la escala la que gira. Solo se recorta, se aclara, se oscurece y se funde.</summary>
    static class Mago
    {
        public const float X = 127, Y = 364, R = 178, LADO = 480;                   // centro y radio de la rueda en puntos de la foto (480 x 480): con ellos el dedo queda a 60 grados
        static readonly int[] MANO =
        {
            81,268, 84,263, 92,261, 101,263, 108,269, 114,277, 118,287, 119,297, 125,291, 129,283, 131,274, 136,268, 144,265, 152,264, 160,266, 165,271, 168,264, 176,254, 183,243, 188,234, 196,224,
            203,217, 211,214, 219,216, 224,223, 223,232, 217,241, 209,253, 202,263, 197,274, 191,287, 190,291, 196,291, 202,296, 206,303, 213,312, 217,324, 218,340, 216,352, 210,360, 202,364, 196,362,
            190,360, 180,363, 168,362, 158,359, 146,356, 140,350, 135,344, 129,348, 121,341, 114,332, 111,322, 109,333, 104,335, 98,330, 97,320, 98,308, 92,296, 92,289, 84,280, 80,273
        };
        static readonly Dictionary<int, Bitmap> sellos = new Dictionary<int, Bitmap>();       // uno por tamano, y son dos o tres: se quedan

        /// <summary>El logo con la esquina cortada.</summary>
        public static void Sello(Graphics g, Rectangle r)
        {
            Bitmap b; int l = Math.Min(r.Width, r.Height);
            if (l < 1) return;
            if (!sellos.TryGetValue(l, out b)) sellos[l] = b = Foto(l, l, l * -.06f, l * -.036f, l * 1.12f);
            using (TextureBrush t = new TextureBrush(b)) { t.TranslateTransform(r.X, r.Y); g.FillPolygon(t, Trazo.Corte(new RectangleF(r.X, r.Y, l, l), l * .344f)); }
        }
        /// <summary>La foto tal cual, con ese lado y desde ese punto, en un mapa nuevo.</summary>
        static Bitmap Foto(int w, int h, float x, float y, float lado)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Tema.Hondo); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(Tema.Logo, new RectangleF(x, y, lado, lado), new RectangleF(0, 0, Tema.Logo.Width, Tema.Logo.Height), GraphicsUnit.Pixel);
            }
            return b;
        }
        /// <summary>La misma foto con menos luz. La curva deja negro el fondo y saca la cara, el sombrero y la pipa.</summary>
        static void Penumbra(Graphics g, Bitmap foto, float luz, float curva)
        {
            using (ImageAttributes a = new ImageAttributes())
            {
                ColorMatrix m = new ColorMatrix(); m.Matrix00 = m.Matrix11 = m.Matrix22 = luz;
                a.SetColorMatrix(m); a.SetGamma(curva);
                g.DrawImage(foto, new Rectangle(0, 0, foto.Width, foto.Height), 0, 0, foto.Width, foto.Height, GraphicsUnit.Pixel, a);
            }
        }
        /// <summary>Funde hacia un color entre dos alturas, de izquierda a derecha.</summary>
        static void Fundir(Graphics g, Color c, float desde, float hasta, int w, int h)
        {
            if (hasta - desde < 1 || desde >= w) return;
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(desde - 1, 0, hasta - desde + 2, h), Color.FromArgb(0, c), c, 0f))
            {
                Blend m = new Blend(); m.Positions = new float[] { 0, .25f, .5f, .75f, 1 }; m.Factors = new float[] { 0, .16f, .5f, .84f, 1 }; b.Blend = m;
                g.FillRectangle(b, desde, 0, hasta - desde, h);
            }
            using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, hasta - .5f, 0, Math.Max(0, w - hasta + 1), h);
        }
        /// <summary>El fondo del instrumento, que no cambia al jugar: la foto en penumbra, el bisel oscuro donde va la escala y la mano a plena luz.</summary>
        public static Bitmap Esfera(int w, int h, float cx, float cy, float s, float bisel)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Bitmap foto = Foto(w, h, cx - X * s, cy - Y * s, LADO * s))
            using (Graphics g = Graphics.FromImage(b))
            {
                float r = R * s + bisel / 2;
                Penumbra(g, foto, .8f, 1.4f);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
                Fundir(g, Tema.Hondo, w * .68f, w, w, h);
                using (Pen p = new Pen(Color.FromArgb(120, Tema.Hondo), bisel)) g.DrawEllipse(p, cx - r, cy - r, 2 * r, 2 * r);
                PointF[] q = new PointF[MANO.Length / 2];
                for (int i = 0; i < q.Length; i++) q[i] = new PointF(cx + (MANO[2 * i] - X) * s, cy + (MANO[2 * i + 1] - Y) * s);
                using (TextureBrush t = new TextureBrush(foto)) using (GraphicsPath p = new GraphicsPath()) { p.AddClosedCurve(q, .6f); g.FillPath(t, p); }
            }
            return b;
        }
        /// <summary>La foto grande: clara hasta el corte de 60 grados y, al otro lado, en penumbra y fundida con el fondo.</summary>
        public static Bitmap Retrato(int w, int h, Color fondo, Color acento, bool linea)
        {
            // La foto cubre todo el alto. El corte pasa a la derecha de la mano, que tiene que verse entera: si el hueco es estrecho, sale por el lado en vez de por arriba.
            float s = 1.03f * h / LADO, u = Math.Max(.6f, h / 640f), y = (h - LADO * s) / 2, justo = 4 * u - 78 * s, mano = Trazo.TAN * y + 418 * s;
            float corte = Math.Max(justo + mano + 12 * u, Math.Min(w - 70 * u, mano + 32 * u)), x = Math.Min(0, Math.Max(justo, corte - mano - 32 * u));
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Bitmap foto = Foto(w, h, x, y, LADO * s))
            using (Graphics g = Graphics.FromImage(b))
            {
                float baja = h * Trazo.TAN;
                Penumbra(g, foto, .5f, 1.5f);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
                Fundir(g, fondo, Math.Max(corte - baja, corte - 210 * u), Math.Min(w, corte + 24 * u), w, h);
                using (TextureBrush t = new TextureBrush(foto)) using (SolidBrush f = new SolidBrush(fondo))
                {
                    g.FillPolygon(f, new PointF[] { new PointF(-1, -1), new PointF(corte + 22 * u, -1), new PointF(corte + 22 * u - baja, h), new PointF(-1, h) });
                    g.FillPolygon(t, new PointF[] { PointF.Empty, new PointF(corte, 0), new PointF(corte - baja, h), new PointF(0, h) });
                }
                if (linea) using (SolidBrush a = new SolidBrush(acento))
                    g.FillPolygon(a, new PointF[] { new PointF(corte + 10.5f * u, 0), new PointF(corte + 17.5f * u, 0), new PointF(corte + 17.5f * u - baja, h), new PointF(corte + 10.5f * u - baja, h) });
            }
            return b;
        }
    }

    /// <summary>Un dato al lado del instrumento: nombre, valor y lo lleno que esta.</summary>
    class Lectura
    {
        public string Nombre, Valor, Pie; public double Lleno; public Color Color;
        public Lectura(string nombre, string valor, string pie, double lleno, Color color) { Nombre = nombre ?? ""; Valor = valor ?? ""; Pie = pie ?? ""; Lleno = lleno; Color = color; }
        public bool Igual(Lectura l) { return Nombre == l.Nombre && Valor == l.Valor && Pie == l.Pie && Color == l.Color && Math.Abs(Lleno - l.Lleno) < .004; }
    }

    /// <summary>Los FPS: el dedo del mago los senala en una escala que gira, y al lado van en grande.</summary>
    class Instrumento : Lienzo
    {
        bool jugando; int fps, minimo, maximo, media; string rotulo = "FPS", pie = ""; Lectura[] lecturas = new Lectura[0];
        Bitmap esfera, cifra; string deEsfera, deCifra;                             // lo caro de pintar: solo se rehace si cambia el tamano o el numero

        public Instrumento() { Size = new Size(Tema.P(768), Tema.P(212)); Margin = Padding.Empty; Nombrar(); }
        /// <summary>En reposo las lecturas van a la derecha. Jugando todo es mayor y van debajo, en fila. Al cambiarlo hay que volver a pedir AltoPara.</summary>
        public bool Jugando { get { return jugando; } set { if (jugando != value) { jugando = value; Soltar(); Invalidate(); } } }

        /// <summary>El alto que pide para ese ancho y ese alto libre de ventana. En las pequenas, la version reducida; en las muy grandes crece un poco.</summary>
        public int AltoPara(int ancho, int libre)
        {
            bool poco = ancho < Tema.P(728) || libre < Tema.P(600);
            double k = poco ? 1 : Math.Max(1, Math.Min(1.3, Math.Min(ancho / (768.0 * Tema.Escala), libre / (700.0 * Tema.Escala))));
            return jugando ? Tema.P((int)Math.Round((poco ? 225 : 296) * k)) + Fila : Tema.P((int)Math.Round((poco ? 180 : 212) * k));
        }
        static int Fila { get { return Tema.P(14 + 58); } }                         // la fila de lecturas que va debajo al jugar

        /// <summary>Con los mismos datos no se pinta nada, y si solo cambia una lectura, solo se pinta ella.</summary>
        public void Poner(double fps, double minimo, double maximo, string rotulo, string pie, double media, params Lectura[] lecturas)
        {
            int f = Entero(fps), a = Entero(minimo), b = Entero(maximo), m = Entero(media); Lectura[] l = lecturas ?? new Lectura[0]; rotulo = rotulo ?? ""; pie = pie ?? "";
            bool gira = f != this.fps || a != this.minimo || b != this.maximo, dice = f != this.fps || m != this.media || rotulo != this.rotulo || pie != this.pie, otras = l.Length != this.lecturas.Length;
            Lectura[] antes = this.lecturas;
            this.fps = f; this.minimo = a; this.maximo = b; this.media = m; this.rotulo = rotulo; this.pie = pie; this.lecturas = l;
            bool cambio = gira || dice || otras;
            if (otras) Invalidate();
            else
            {
                Plano p = Medir();
                if (gira) Invalidate(p.Foto);
                if (dice) Invalidate(p.Texto);
                for (int i = 0; i < l.Length; i++) if (!l[i].Igual(antes[i])) { cambio = true; Invalidate(p.Hueco(i)); }
            }
            if (cambio) Nombrar();
        }
        static int Entero(double v) { return v > 0 && v < 10000 ? (int)Math.Round(v) : 0; }
        void Nombrar()
        {
            StringBuilder t = new StringBuilder();
            if (media > 0) t.Append("Media ").Append(media).Append(". "); else if (pie != "") t.Append(pie).Append(". ");
            if (minimo > 0 && maximo > 0) t.Append("De ").Append(minimo).Append(" a ").Append(maximo).Append(" FPS. ");
            foreach (Lectura l in lecturas) t.Append(l.Nombre).Append(": ").Append(l.Valor).Append(l.Pie == "" ? ". " : " (" + l.Pie + "). ");
            Contar(rotulo + ": " + (fps > 0 ? fps.ToString() : "sin datos"), t.ToString().Trim());
        }

        // ---------- medidas ----------
        /// <summary>Donde va cada cosa. «U» es lo que mide aqui un pixel del dibujo original, de 768 de ancho.</summary>
        struct Plano
        {
            public Rectangle Caja, Foto, Texto, Lecturas; public float U, Cx, Cy, S; public int X, Ancho, Bajo, Cuantas; public bool EnFila;
            public Rectangle Hueco(int i)
            {
                int h = Tema.P(32), n = Math.Max(1, Cuantas);
                if (EnFila) { int a = Lecturas.X + (Lecturas.Width + h) * i / n; return new Rectangle(a, Lecturas.Y, Math.Max(1, Lecturas.X + (Lecturas.Width + h) * (i + 1) / n - h - a), Lecturas.Height); }
                int alto = Tema.P(57); if (alto * n > Lecturas.Height) alto = Math.Max(Tema.P(41), Lecturas.Height / n);          // si son muchas, sin su pie
                return new Rectangle(Lecturas.X, n == 1 ? Lecturas.Y + (Lecturas.Height - alto) / 2 : Lecturas.Y + (int)((Lecturas.Height - alto) * (long)i / (n - 1)), Lecturas.Width, alto);
            }
        }
        Plano Medir()
        {
            Plano p = new Plano(); int raya = Trazo.Raya, alto = Height - (jugando ? Fila : 0); float e = Tema.Escala;
            p.EnFila = jugando; p.Cuantas = lecturas.Length;
            p.Caja = new Rectangle(0, 0, Width, Math.Max(1, alto));
            float w = Width - 2 * raya, h = Math.Max(1, alto - 2 * raya), dibujo = jugando ? 294 : 210;
            p.U = Math.Max(.2f * e, Math.Min(h / dibujo, jugando ? w / 740 : (w - 220 * e) / 516));
            float sobra = Math.Max(0, w / p.U - 766), foto = jugando ? Math.Min(580, 474 + sobra * .4f) : Math.Min(405, 330 + sobra * .25f);
            p.Foto = new Rectangle(raya, raya, Math.Max(1, (int)Math.Round(foto * p.U)), (int)h);
            p.S = (jugando ? 1.26f : .86f) * p.U; p.Cx = Mago.X * p.S; p.Cy = h - (jugando ? 8 : 6) * p.U;
            p.X = p.Foto.Right + (int)Math.Round(jugando ? p.U * Math.Max(0, w / p.U - foto - 292) * .4f : 0);
            p.Bajo = raya + (int)((h - dibujo * p.U) / 2);
            int columna = (int)Math.Round((186 + (jugando ? 0 : sobra * .1f)) * p.U), izquierda = p.X + columna;
            p.Ancho = (jugando ? Width - raya - Tema.P(12) : izquierda - (int)(26 * p.U)) - p.X;
            p.Texto = new Rectangle(p.Foto.Right, raya, Math.Max(1, (jugando ? Width - raya : izquierda) - p.Foto.Right), (int)h);
            int m = Tema.P(poco(h) ? 5 : 14);
            p.Lecturas = jugando ? new Rectangle(0, alto + Tema.P(14), Width, Tema.P(57)) : new Rectangle(izquierda, raya + m, Math.Max(1, Width - izquierda - Tema.P(19)), Math.Max(1, (int)h - m - Tema.P(poco(h) ? 4 : 12)));
            return p;
        }
        static bool poco(float h) { return h < 196 * Tema.Escala; }

        // ---------- dibujo ----------
        void Soltar() { if (esfera != null) esfera.Dispose(); if (cifra != null) cifra.Dispose(); esfera = cifra = null; }
        protected override void Dispose(bool d) { if (d) Soltar(); base.Dispose(d); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) Soltar(); }       // escondido no guarda nada

        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            Plano p = Medir();
            if (jugando) Trazo.Cara(g, Trazo.Suelo(this), new RectangleF(0, p.Caja.Bottom, Width, Height - p.Caja.Bottom), 0);
            Trazo.Caja(g, jugando ? Color.FromArgb(0x5A, 0x5A, 0x5A) : Tema.Borde, Tema.Hondo, p.Caja, Trazo.Raya, 0);
            if (trozo.IntersectsWith(p.Foto))
            {
                string clave = p.Foto.Width + "x" + p.Foto.Height + "x" + p.U;
                if (esfera == null || deEsfera != clave) { if (esfera != null) esfera.Dispose(); esfera = null; esfera = Mago.Esfera(p.Foto.Width, p.Foto.Height, p.Cx, p.Cy, p.S, Letra(p) / 17 * 27); deEsfera = clave; }
                Trazo.Pegar(g, esfera, p.Foto.X, p.Foto.Y);
                Rueda(g, p);
            }
            if (trozo.IntersectsWith(p.Texto)) Numero(g, p);
            for (int i = 0; i < lecturas.Length; i++) if (trozo.IntersectsWith(p.Hueco(i))) Dato(g, lecturas[i], p.Hueco(i));
        }
        float Letra(Plano p) { return Math.Max(12 * Tema.Escala, (jugando ? 22 : 17) * p.U); }          // los numeros de la escala, en pixeles

        internal static PointF Punto(float cx, float cy, float r, double grados) { grados *= Math.PI / 180; return new PointF((float)(cx + r * Math.Cos(grados)), (float)(cy - r * Math.Sin(grados))); }
        internal static void Raya(GraphicsPath p, float cx, float cy, float desde, float hasta, double grados) { p.StartFigure(); p.AddLine(Punto(cx, cy, desde, grados), Punto(cx, cy, hasta, grados)); }

        /// <summary>La escala: 2 grados por cada FPS, y el valor de ahora siempre a 60 grados, donde apunta el dedo.</summary>
        void Rueda(Graphics g, Plano p)
        {
            float letra = Letra(p), u = letra / 17, r = Mago.R * p.S, cx = p.Foto.X + p.Cx, cy = p.Foto.Y + p.Cy; int v = fps > 0 ? fps : 60;
            Region antes = g.Clip;
            g.SetClip(p.Foto, CombineMode.Intersect);
            if (fps > 0 && minimo > 0 && maximo > minimo)
            {
                double a = Math.Min(190, 60 - (minimo - v) * 2.0), b = Math.Max(-12, 60 - (maximo - v) * 2.0);
                if (a > b) using (Pen l = new Pen(Color.FromArgb(0x9A, 0x9A, 0x9A), 5 * u)) g.DrawArc(l, cx - r - 3.5f * u, cy - r - 3.5f * u, 2 * r + 7 * u, 2 * r + 7 * u, (float)-a, (float)(a - b));
            }
            Font f = Tema.Negrita(letra / Tema.Escala * .75f); int alta = Trazo.Asiento(f)[2];
            using (GraphicsPath uno = new GraphicsPath()) using (GraphicsPath cinco = new GraphicsPath()) using (GraphicsPath diez = new GraphicsPath())
            {
                for (int x = Math.Max(0, v - 64); x <= v + 35; x++)
                {
                    double a = 60 - (x - v) * 2.0;
                    Raya(x % 10 == 0 ? diez : x % 5 == 0 ? cinco : uno, cx, cy, r + 8 * u, r + (x % 10 == 0 ? 26 : x % 5 == 0 ? 20 : 15) * u, a);
                }
                using (Pen l = new Pen(Color.FromArgb(0x9C, 0x9C, 0x9C), u)) g.DrawPath(l, uno);
                using (Pen l = new Pen(Color.FromArgb(0xC8, 0xC8, 0xC8), 1.5f * u)) g.DrawPath(l, cinco);
                using (Pen l = new Pen(Tema.Texto, 2.5f * u)) g.DrawPath(l, diez);
            }
            for (int x = Math.Max(0, (v - 64 + 9) / 10 * 10); x <= v + 35; x += 10)
            {
                string t = x.ToString(); double a = (60 - (x - v) * 2) * Math.PI / 180; int ancho = Trazo.Ancho(t, f);
                float lejos = r + 32 * u + (float)(Math.Abs(Math.Cos(a)) * ancho / 2 + Math.Abs(Math.Sin(a)) * alta / 2);          // siempre el mismo hueco hasta la raya, tambien con tres cifras
                float px = cx + lejos * (float)Math.Cos(a) - ancho / 2f, py = cy - lejos * (float)Math.Sin(a) - alta / 2f, m = 3 * Tema.Escala;
                if (px < p.Foto.X + m || px + ancho > p.Foto.Right - m || py < p.Foto.Y + m || py + alta > p.Foto.Bottom - m) continue;
                Trazo.Renglon(g, t, f, (int)Math.Round(px), (int)Math.Round(py) + alta, ancho + 2, Tema.Texto, -1);
            }
            if (fps > 0)
            {
                using (Pen l = new Pen(Tema.Hondo, 9 * u)) g.DrawLine(l, Punto(cx, cy, r + u, 60), Punto(cx, cy, r + 27 * u, 60));
                using (Pen l = new Pen(Tema.Acento, 5 * u)) g.DrawLine(l, Punto(cx, cy, r - u, 60), Punto(cx, cy, r + 27 * u, 60));
            }
            g.Clip = antes; antes.Dispose();
        }

        /// <summary>El rotulo, la cifra y su pie. Con dos cifras, al tamano del dibujo; con tres, estrecha y encogida lo justo para no pisar nada.</summary>
        void Numero(Graphics g, Plano p)
        {
            float u = p.U, e = Tema.Escala; int x = p.X + Math.Max(1, (int)u), ancho = Math.Max(1, p.Ancho);
            float grande = jugando ? 20 : 15, chica = jugando ? 17 : 14;
            Font r = Trazo.Cabe(rotulo, Tema.Negrita, Math.Max(13, grande * u / e) * .75f, 9.75f, ancho);
            Trazo.Centro(g, rotulo, r, new Rectangle(x, p.Bajo + (int)((jugando ? 14 : 9) * u), ancho, (int)(27 * u)), Tema.Tenue, -1);
            float centro = p.Bajo + (jugando ? 135 : 101.5f) * u;
            if (fps <= 0)                                                           // sin datos, una raya con la misma inclinacion que todo lo demas
            {
                float l = (jugando ? 26 : 19) * u, a = (jugando ? 130 : 92) * u;
                using (SolidBrush b = new SolidBrush(Tema.Filo)) g.FillPolygon(b, new PointF[] { new PointF(x + l * Trazo.TAN, centro - l / 2), new PointF(x + a, centro - l / 2), new PointF(x + a - l * Trazo.TAN, centro + l / 2), new PointF(x, centro + l / 2) });
            }
            else
            {
                string clave = fps + "x" + ancho + "x" + u;
                if (cifra == null || deCifra != clave) { if (cifra != null) cifra.Dispose(); cifra = null; cifra = Cifra(fps.ToString(), (jugando ? 236 : 176) * u / e, ancho); deCifra = clave; }
                Trazo.Pegar(g, cifra, x, (int)Math.Round(centro - cifra.Height / 2f));
            }
            Rectangle bajo = new Rectangle(x, p.Bajo + (int)((jugando ? 249 : 184) * u), ancho, (int)(28 * u));
            if (media > 0)
            {
                Font f = Tema.Letra(Math.Max(13, chica * u / e) * .75f), n = Tema.Negrita(Math.Max(13, chica * u / e) * .75f); int w = Trazo.Ancho("Media ", f);
                Trazo.Centro(g, "Media", f, bajo, Tema.Tenue, -1);
                Trazo.Centro(g, media.ToString(), n, new Rectangle(bajo.X + w, bajo.Y, Math.Max(1, ancho - w), bajo.Height), Tema.Acento, -1);
            }
            else Trazo.Centro(g, pie, Trazo.Cabe(pie, Tema.F, 9.75f, 9, ancho), bajo, Tema.Tenue, -1);
        }
        static Bitmap Cifra(string t, float px, int ancho)
        {
            Font f = Tema.CifraAncha(px);
            using (GraphicsPath p = new GraphicsPath(FillMode.Winding))
            {
                RectangleF r = Contorno(p, t, f);
                if (r.Width > ancho) r = Contorno(p, t, f = Tema.Cifra(px));
                if (r.Width > ancho) r = Contorno(p, t, f = Tema.Cifra(px * ancho / r.Width * .995f));
                Bitmap b = new Bitmap(Math.Max(1, (int)Math.Ceiling(r.Width)), Math.Max(1, (int)Math.Ceiling(r.Height)), PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b)) using (SolidBrush c = new SolidBrush(Tema.Texto)) { g.Clear(Tema.Hondo); Trazo.Fino(g); g.TranslateTransform(-r.X, -r.Y); g.FillPath(c, p); }
                return b;
            }
        }
        static RectangleF Contorno(GraphicsPath p, string t, Font f) { p.Reset(); p.FillMode = FillMode.Winding; p.AddString(t, f.FontFamily, (int)f.Style, f.Size, PointF.Empty, StringFormat.GenericTypographic); return p.GetBounds(); }

        void Dato(Graphics g, Lectura l, Rectangle r)
        {
            int y = r.Y + Tema.P(22), w = r.Width;
            Font v = Trazo.Cabe(l.Valor, Tema.CifraAncha, 27, 17, w * 3 / 5); int a = Math.Min(w, Trazo.Ancho(l.Valor, v)), libre = w - a - Tema.P(8);
            Trazo.Renglon(g, l.Valor, v, r.Right - a - 2, y, a + 2, l.Color, 1);
            Trazo.Renglon(g, l.Nombre, Trazo.Cabe(l.Nombre, Tema.Letra, 10.5f, 9.75f, libre), r.X, y, libre, Tema.Tenue, -1);
            Trazo.Tramos(g, new Rectangle(r.X, r.Y + Tema.P(28), w, Tema.P(11)), l.Lleno, Tema.Texto);
            if (r.Height >= Tema.P(55)) Trazo.Centro(g, l.Pie, Tema.F(9), new Rectangle(r.X, r.Y + Tema.P(41), w, Tema.P(16)), Tema.Tenue, -1);
        }
    }

    /// <summary>Los pasos del instalador en la rueda del mago: el de ahora queda debajo del dedo.</summary>
    class Pasos : Lienzo
    {
        static readonly string[] NOMBRES = { "Bienvenida", "Permisos", "Carpeta", "Copia", "Final" };
        const int ENTRE = 24;                                                       // grados de un paso al siguiente
        Bitmap esfera; int actual;
        public Pasos() { Size = new Size(Tema.P(340), Tema.P(460)); Nombrar(); }
        public int Actual { get { return actual; } set { if (actual != value) { actual = value; Nombrar(); Invalidate(); } } }
        void Nombrar() { Contar("Paso " + (actual + 1) + " de " + NOMBRES.Length + ": " + NOMBRES[actual], null); }
        void Soltar() { if (esfera != null) esfera.Dispose(); esfera = null; }
        protected override void Dispose(bool d) { if (d) Soltar(); base.Dispose(d); }
        protected override void OnResize(EventArgs x) { base.OnResize(x); Soltar(); }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            float e = Height / 460f, s = .965f * e, cx = 91 * e, cy = 351 * e, r = Mago.R * s;
            if (esfera == null) esfera = Mago.Esfera(Width, Height, cx, cy, s, 32 * e);
            Trazo.Pegar(g, esfera, 0, 0);
            using (GraphicsPath p = new GraphicsPath()) using (Pen l = new Pen(Color.FromArgb(0x9C, 0x9C, 0x9C), e))
            {
                for (double a = -19.2; a < 172; a += 2.4) Instrumento.Raya(p, cx, cy, r + 8 * e, r + 15 * e, a);
                g.DrawPath(l, p);
            }
            for (int i = 0; i < NOMBRES.Length; i++)
            {
                int a = 60 - (i - actual) * ENTRE; bool este = i == actual;
                if (a < -20 || a > 172) continue;
                using (Pen l = new Pen(este ? Tema.Acento : i < actual ? Tema.Tenue : Tema.Texto, (este ? 5 : 2.5f) * e)) g.DrawLine(l, Instrumento.Punto(cx, cy, r + (este ? 2 : 8) * e, a), Instrumento.Punto(cx, cy, r + 26 * e, a));
                Font f = este ? Tema.Negrita(15) : Tema.Letra(10.5f); int ancho = Trazo.Ancho(NOMBRES[i], f), alta = Trazo.Asiento(f)[2];
                PointF c = Instrumento.Punto(cx, cy, r + 34 * e + (float)(Math.Abs(Math.Cos(a * Math.PI / 180)) * ancho + Math.Abs(Math.Sin(a * Math.PI / 180)) * alta) / 2, a);
                float x = Math.Min(c.X - ancho / 2f, Width - ancho - 6 * e), y = c.Y - alta / 2f;
                if (x < 4 * e || y < 4 * e || y + alta > Height - 4 * e) continue;
                Trazo.Renglon(g, NOMBRES[i], f, (int)Math.Round(x), (int)Math.Round(y) + alta, ancho + 2, este ? Tema.Texto : i < actual ? Tema.Tenue : Color.FromArgb(0xD0, 0xD0, 0xD0), -1);
            }
        }
    }

    /// <summary>El mago en grande, cortado a 60 grados. Para la ventana de la cuenta.</summary>
    class Retrato : Lienzo
    {
        Bitmap foto; string deFoto; bool linea = true;
        public Retrato() { Size = new Size(Tema.P(610), Tema.P(640)); Contar("Logo de " + Datos.NOMBRE, null); }
        /// <summary>La raya de acento junto al corte.</summary>
        public bool Linea { get { return linea; } set { if (linea != value) { linea = value; Invalidate(); } } }
        void Soltar() { if (foto != null) foto.Dispose(); foto = null; }
        protected override void Dispose(bool d) { if (d) Soltar(); base.Dispose(d); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) Soltar(); }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            Color c = Trazo.Suelo(this); string clave = Width + "x" + Height + "x" + c.ToArgb() + "x" + (linea ? Tema.ColorClave : "");
            if (foto == null || deFoto != clave) { Soltar(); foto = Mago.Retrato(Width, Height, c, Tema.Acento, linea); deFoto = clave; }
            Trazo.Pegar(g, foto, 0, 0);
        }
    }

    /// <summary>FPS a lo largo de la partida. Un punto cada 10 segundos.</summary>
    class Curva : Lienzo
    {
        double[] datos = new double[0]; int raton = -1; string vacia = "Aquí se verán los FPS de la partida.";
        public Curva() { Margin = Padding.Empty; Nombrar(); }
        /// <summary>Lo que dice cuando no hay datos.</summary>
        public string Vacia { get { return vacia; } set { if (vacia != value) { vacia = value ?? ""; Nombrar(); Invalidate(); } } }
        public double[] Puntos
        {
            set
            {
                double[] v = value ?? new double[0]; bool igual = v.Length == datos.Length;
                for (int i = 0; igual && i < v.Length; i++) igual = v[i] == datos[i];
                if (igual) return;
                datos = (double[])v.Clone(); raton = -1; Nombrar(); Invalidate();
            }
        }
        void Nombrar()
        {
            int a, b; if (datos.Length < 2) { Contar(vacia, null); return; }
            Extremos(out a, out b);
            Contar("FPS de la partida: media " + Media().ToString("0"), "Mínimo " + datos[a].ToString("0") + " en el minuto " + a / 6 + ", máximo " + datos[b].ToString("0") + " en el minuto " + b / 6 + ". Dura " + (datos.Length + 5) / 6 + " min.");
        }
        /// <summary>La misma cuenta que la cifra del panel: fotogramas entre tiempo.</summary>
        double Media() { double s = 0; foreach (double f in datos) s += 1 / Math.Max(1, f); return s > 0 ? datos.Length / s : 0; }
        void Extremos(out int menor, out int mayor) { menor = mayor = 0; for (int i = 1; i < datos.Length; i++) { if (datos[i] < datos[menor]) menor = i; if (datos[i] > datos[mayor]) mayor = i; } }

        // ---------- ejes, que tambien usan los fajos ----------
        /// <summary>Hasta donde llega el eje y cada cuanto va una linea: 0, 30, 60 y 90 casi siempre.</summary>
        public static void Eje(double mayor, int alto, out int tope, out int salto)
        {
            mayor = Math.Min(9999, mayor > 0 ? mayor : 0);
            salto = mayor > 240 ? 120 : mayor > 120 ? 60 : 30; tope = Math.Max(90, (int)Math.Ceiling(mayor / salto) * salto);
            while (salto < tope && salto / (double)tope * alto < Tema.P(16)) salto *= 2;
        }
        /// <summary>Lineas finas con su numero a la izquierda. La del cero, mas clara.</summary>
        public static void Lineas(Graphics g, Rectangle z, int tope, int salto)
        {
            Font f = Tema.Letra(9);
            for (int v = 0; v <= tope; v += salto)
            {
                int y = z.Bottom - (int)Math.Round(v / (double)tope * z.Height);
                Trazo.Cara(g, v == 0 ? Color.FromArgb(0x6A, 0x6A, 0x6A) : Color.FromArgb(0x2E, 0x2E, 0x2E), new RectangleF(z.X, y, z.Width, Trazo.Raya), 0);
                Trazo.Centro(g, v.ToString(), f, new Rectangle(0, y - Tema.P(8), z.X - Tema.P(7), Tema.P(16) + Trazo.Raya), Tema.Tenue, 1);
            }
        }

        Rectangle Zona(int tope, string media)
        {
            int izq = Math.Max(Tema.P(26), Trazo.Ancho(tope.ToString(), Tema.Letra(9)) + Tema.P(8)), der = Math.Max(Tema.P(34), Trazo.Ancho(media, Tema.Negrita(11.25f)) + Tema.P(10));
            return new Rectangle(izq, Tema.P(8), Math.Max(1, Width - izq - der), Math.Max(1, Height - Tema.P(29)));
        }
        int Minutos { get { return Math.Max(5, (datos.Length + 29) / 30 * 5); } }    // el eje llega hasta el siguiente multiplo de 5
        Rectangle Ahora(out int tope, out int salto, out double media)
        {
            double mayor = 0; foreach (double d in datos) if (d > mayor) mayor = d;
            media = Media(); Eje(mayor, Height - Tema.P(29), out tope, out salto);
            return Zona(tope, media.ToString("0"));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int tope, salto, i = -1; double media;
            if (datos.Length > 1) { Rectangle z = Ahora(out tope, out salto, out media); i = (int)Math.Round((e.X - z.Left) / (double)z.Width * (Minutos * 6 - 1)); if (i < 0 || i >= datos.Length || e.X < z.Left - Tema.P(4)) i = -1; }
            if (i != raton) { raton = i; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (raton >= 0) { raton = -1; Invalidate(); } }

        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            Color fondo = Trazo.Suelo(this); float e = Tema.Escala;
            g.Clear(fondo);
            if (datos.Length < 2 || Height < Tema.P(40)) { Trazo.Centro(g, vacia, Tema.F(9.75f), ClientRectangle, Tema.Tenue, 0); return; }
            int tope, salto; double media; Rectangle z = Ahora(out tope, out salto, out media); int min = Minutos, cada = 5;
            Lineas(g, z, tope, salto);
            foreach (int c in new int[] { 5, 10, 15, 20, 30, 60, 120, 240 }) { cada = c; if (z.Width * (double)c / min >= Tema.P(58)) break; }
            Font chica = Tema.Letra(9);
            for (int m = 0; m <= min; m += z.Width / (double)min >= Tema.P(5) ? 1 : 5)
            {
                int x = z.Left + (int)Math.Round(m / (double)min * z.Width);
                Trazo.Cara(g, Color.FromArgb(0x7A, 0x7A, 0x7A), new RectangleF(Math.Min(x, z.Right - Trazo.Raya), z.Bottom, Trazo.Raya, Tema.P(m % cada == 0 ? 8 : 4)), 0);
                if (m % cada != 0) continue;
                string t = m + " min"; int a = Trazo.Ancho(t, chica);
                Trazo.Renglon(g, t, chica, m == 0 ? x : m == min ? x - a : x - a / 2, Height - Tema.P(1), a + 2, Tema.Tenue, -1);
            }
            PointF[] p = new PointF[datos.Length];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(z.Left + i * z.Width / (float)(min * 6 - 1), z.Bottom - (float)(Math.Max(0, Math.Min(tope, datos[i])) / tope * z.Height));
            using (Pen l = new Pen(Tema.Linea, 1.5f * e)) { l.LineJoin = LineJoin.Round; g.DrawLines(l, p); }
            float ym = z.Bottom - (float)(media / tope * z.Height);
            using (Pen l = new Pen(Tema.Acento, 1.5f * e)) g.DrawLine(l, z.Left, ym, z.Right + 4 * e, ym);
            Trazo.Centro(g, media.ToString("0"), Tema.Negrita(11.25f), new Rectangle(z.Right + Tema.P(8), (int)Math.Round(ym) - Tema.P(10), Width - z.Right - Tema.P(8), Tema.P(20)), Tema.Acento, -1);
            int menor, mayor; Extremos(out menor, out mayor);
            if (raton < 0 && datos[mayor] - datos[menor] >= 1) { Senal(g, p[mayor], datos[mayor], true, z, fondo); Senal(g, p[menor], datos[menor], false, z, fondo); }
            if (raton >= 0 && raton < p.Length) Lupa(g, p[raton], z, fondo);
        }
        /// <summary>El minimo por debajo y el maximo por encima; si no hay sitio, al lado.</summary>
        void Senal(Graphics g, PointF p, double v, bool arriba, Rectangle z, Color fondo)
        {
            float r = 3 * Tema.Escala; Font f = Tema.Negrita(9.75f); string t = v.ToString("0"); int ancho = Trazo.Ancho(t, f), alta = Trazo.Asiento(f)[2];
            using (SolidBrush b = new SolidBrush(fondo)) g.FillEllipse(b, p.X - r, p.Y - r, 2 * r, 2 * r);
            using (Pen l = new Pen(Tema.Texto, 1.5f * Tema.Escala)) g.DrawEllipse(l, p.X - r, p.Y - r, 2 * r, 2 * r);
            int x = (int)Math.Round(p.X - ancho / 2f), y = arriba ? (int)Math.Round(p.Y) - Tema.P(8) : (int)Math.Round(p.Y) + Tema.P(8) + alta;
            if (arriba ? y - alta < 0 : y > z.Bottom - 1) { x = (int)p.X + Tema.P(8); y = (int)Math.Round(p.Y + alta / 2f); if (x + ancho > z.Right) x = (int)p.X - Tema.P(8) - ancho; }
            Trazo.Renglon(g, t, f, Math.Max(z.Left, Math.Min(x, z.Right - ancho)), y, ancho + 2, Tema.Texto, -1);
        }
        void Lupa(Graphics g, PointF p, Rectangle z, Color fondo)
        {
            float r = 4 * Tema.Escala; Font f = Tema.Negrita(9.75f); string a = raton / 6 + ":" + (raton % 6 * 10).ToString("00"), b = datos[raton].ToString("0") + " FPS"; int w1 = Trazo.Ancho(a, f), w2 = Trazo.Ancho(b, f), w = w1 + w2 + Tema.P(26), h = Tema.P(24);
            Trazo.Cara(g, Tema.Filo, new RectangleF((int)p.X, z.Top, Trazo.Raya, z.Height), 0);
            using (SolidBrush s = new SolidBrush(fondo)) g.FillEllipse(s, p.X - r - 2, p.Y - r - 2, 2 * r + 4, 2 * r + 4);
            using (SolidBrush s = new SolidBrush(Tema.Texto)) g.FillEllipse(s, p.X - r, p.Y - r, 2 * r, 2 * r);
            int x = (int)p.X + Tema.P(8); if (x + w > z.Right) x = (int)p.X - Tema.P(8) - w;
            Rectangle c = new Rectangle(Math.Max(0, x), p.Y > z.Top + h + Tema.P(10) ? z.Top : z.Bottom - h - Tema.P(4), w, h);
            Trazo.Cara(g, Tema.Encima, c, 0);
            Trazo.Centro(g, a, f, new Rectangle(c.X + Tema.P(8), c.Y, w1 + 2, h), Tema.Tenue, -1); Trazo.Centro(g, b, f, new Rectangle(c.X + Tema.P(18) + w1, c.Y, w2 + 2, h), Tema.Texto, -1);
        }
    }

    /// <summary>Las ultimas partidas, cada una un fajo de billetes tan alto como sus FPS.</summary>
    class Fajos : Lienzo
    {
        const int CABEN = 20;
        List<Jugada> lista = new List<Jugada>(); int elegida = -1, encima = -1;
        /// <summary>Da el indice en la lista cuando la persona elige una, con el raton o con las flechas.</summary>
        public event Action<int> Elige;
        public Fajos() { ConTeclado(); Size = new Size(Tema.P(768), Tema.P(154)); Margin = Padding.Empty; Nombrar(); }

        /// <summary>La mas nueva primero. Se pintan las 20 ultimas, con la mas nueva a la derecha.</summary>
        public void Poner(List<Jugada> l)
        {
            l = l == null ? new List<Jugada>() : new List<Jugada>(l); bool igual = l.Count == lista.Count;
            for (int i = 0; igual && i < l.Count; i++) igual = l[i].Fecha == lista[i].Fecha && l[i].Fps == lista[i].Fps;
            lista = l;
            if (igual) return;
            if (elegida >= l.Count) elegida = -1;
            encima = -1; Nombrar(); Invalidate();
        }
        /// <summary>Indice en la lista, o -1. Ponerla desde el programa no avisa a Elige.</summary>
        public int Elegida { get { return elegida; } set { value = value < 0 || value >= lista.Count ? -1 : value; if (elegida != value) { elegida = value; Nombrar(); Invalidate(); } } }
        int Cuantas { get { return Math.Min(CABEN, lista.Count); } }
        void Nombrar()
        {
            if (lista.Count == 0) { Contar("Sin partidas todavía", null); return; }
            StringBuilder t = new StringBuilder("De la más antigua a la más reciente: ");
            for (int i = Cuantas - 1; i >= 0; i--) t.Append(lista[i].Fps.ToString("0")).Append(i > 0 ? ", " : " FPS.");
            Contar("Últimas partidas" + (elegida < 0 ? "" : ". Elegida: " + lista[elegida].Fecha.ToString("dd/MM HH:mm") + ", " + lista[elegida].Fps.ToString("0") + " FPS"), t.ToString());
        }

        // ---------- medidas ----------
        Rectangle Zona(out int tope, out int salto)
        {
            double mayor = 0; for (int i = 0; i < Cuantas; i++) mayor = Math.Max(mayor, lista[i].Fps);
            int alto = Math.Max(1, Height - Tema.P(20) - Tema.P(31)); Curva.Eje(mayor, alto, out tope, out salto);
            int izq = Math.Max(Tema.P(26), Trazo.Ancho(tope.ToString(), Tema.Letra(9)) + Tema.P(8));
            return new Rectangle(izq, Tema.P(20), Math.Max(1, Width - izq), alto);
        }
        /// <summary>La columna entera de la partida «i» de la lista: la 0, la mas nueva, es la ultima.</summary>
        Rectangle Columna(Rectangle z, int i) { int k = Cuantas - 1 - i, a = z.X + z.Width * k / CABEN; return new Rectangle(a, 0, z.X + z.Width * (k + 1) / CABEN - a, Height); }
        int En(int x) { int t, s; Rectangle z = Zona(out t, out s); for (int i = 0; i < Cuantas; i++) { Rectangle c = Columna(z, i); if (x >= c.Left && x < c.Right) return i; } return -1; }
        void Repintar(int i) { if (i < 0 || i >= Cuantas) return; int t, s; Rectangle c = Columna(Zona(out t, out s), i); c.Inflate(Tema.P(4), 0); Invalidate(c); }

        void Elegir(int i)
        {
            if (i < 0 || i >= Cuantas) return;
            if (i != elegida) { Repintar(elegida); elegida = i; Repintar(i); Nombrar(); }
            if (Elige != null) Elige(i);
        }
        void Apuntar(int i) { if (i == encima) return; Repintar(encima); encima = i; Repintar(i); Cursor = i < 0 ? Cursors.Default : Cursors.Hand; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Apuntar(En(e.X)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Apuntar(-1); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Elegir(En(e.X)); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Cuantas == 0) return;
            int i = e.KeyCode == Keys.Left ? (elegida < 0 ? 0 : elegida + 1) : e.KeyCode == Keys.Right ? (elegida < 0 ? 0 : elegida - 1) : e.KeyCode == Keys.Home ? Cuantas - 1 : e.KeyCode == Keys.End ? 0 : -2;
            if (i == -2) return;
            e.Handled = true; i = Math.Max(0, Math.Min(Cuantas - 1, i));
            if (i != elegida) Elegir(i);
        }

        // ---------- dibujo ----------
        /// <summary>0, esta semana; 1, la anterior; 2, antes.</summary>
        static int Semana(Jugada j) { double d = (DateTime.Now - j.Fecha).TotalDays; return d <= 7 ? 0 : d <= 14 ? 1 : 2; }
        protected override void Pintar(Graphics g, Rectangle trozo)
        {
            g.Clear(Trazo.Suelo(this));
            if (Cuantas == 0) { Trazo.Centro(g, "Sin partidas todavía", Tema.F(10.5f), ClientRectangle, Tema.Tenue, 0); return; }
            int tope, salto, mejor = 0, peor = 0; Rectangle z = Zona(out tope, out salto);
            for (int i = 1; i < Cuantas; i++) { if (lista[i].Fps > lista[mejor].Fps) mejor = i; if (lista[i].Fps < lista[peor].Fps) peor = i; }
            Curva.Lineas(g, z, tope, salto);
            for (int i = Cuantas - 1; i >= 0; i--)
            {
                Rectangle c = Columna(z, i);
                if (!trozo.IntersectsWith(c)) continue;
                int vieja = Semana(lista[i]); bool resalta = i == encima, unica = Cuantas > 1;
                Color tinta = i == mejor && unica ? Tema.Acento : vieja == 0 ? Color.FromArgb(0xD8, 0xD8, 0xD8) : vieja == 1 ? Color.FromArgb(0x6A, 0x6A, 0x6A) : Color.FromArgb(0x4C, 0x4C, 0x4C);
                if (resalta) tinta = i == mejor || vieja == 0 ? Trazo.Mezcla(tinta, Color.White, .45) : Color.FromArgb(0xA0, 0xA0, 0xA0);
                int w = Math.Max(1, c.Width * 84 / 100 - Tema.P(4)), x = c.X + (c.Width - w) / 2, alto = (int)Math.Round(Math.Max(0, Math.Min(tope, lista[i].Fps)) / tope * z.Height);
                Fajo(g, tinta, x, z.Bottom, w, alto, Cuantas - 1 - i);
                string t = lista[i].Fps.ToString("0"); bool fuerte = i == mejor || i == peor || resalta || i == elegida;
                Trazo.Renglon(g, t, fuerte ? Tema.Negrita(9.75f) : Tema.Letra(9.75f), c.X - Tema.P(4), z.Bottom - alto - Tema.P(6), c.Width + 2 * Tema.P(4), i == mejor && unica ? Tema.Acento : fuerte ? Tema.Texto : vieja == 0 ? Color.FromArgb(0xD8, 0xD8, 0xD8) : Tema.Tenue, 0);
                if (i == elegida) Trazo.Cara(g, Tema.Texto, new RectangleF(x, z.Bottom + Tema.P(3), w, Tema.P(3)), 0);
                if (ConFoco && i == Math.Max(0, elegida)) using (Pen p = new Pen(Tema.Texto, Tema.P(2))) { p.Alignment = PenAlignment.Inset; g.DrawRectangle(p, c.X - 1, 0, c.Width + 2, z.Bottom + Tema.P(9)); }
            }
            Corchetes(g, z);
        }
        /// <summary>Billetes de 2 px con 1 de hueco, cada uno corrido un pelo. La cuenta es fija: al repintar no bailan.</summary>
        static void Fajo(Graphics g, Color c, int x, int abajo, int w, int alto, int cual)
        {
            int[] corre = { 0, 1, 0, 2, 1, 0, 1 }; int billete = Tema.P(2), paso = billete + Trazo.Raya, uno = Trazo.Raya, n = Math.Max(1, (alto + Trazo.Raya) / paso);
            SmoothingMode antes = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush b = new SolidBrush(c))
                for (int i = 0; i < n; i++) g.FillRectangle(b, x + (corre[(cual * 3 + i) % 7] - 1) * uno, abajo - i * paso - billete, w, billete);
            g.SmoothingMode = antes;
        }
        /// <summary>De que semana es cada tramo. Los rotulos no se pisan aunque un tramo sea estrecho.</summary>
        void Corchetes(Graphics g, Rectangle z)
        {
            string[] nombres = { "Esta semana", "Semana anterior", "Antes" }; Font f = Tema.Letra(9.75f), n = Tema.Negrita(9.75f);
            List<int[]> t = new List<int[]>();                                      // semana, izquierda, derecha, x del rotulo, ancho del rotulo
            for (int i = Cuantas - 1; i >= 0; i--)
            {
                int s = Semana(lista[i]); Rectangle c = Columna(z, i);
                if (t.Count > 0 && t[t.Count - 1][0] == s) t[t.Count - 1][2] = c.Right; else t.Add(new int[] { s, c.Left, c.Right, 0, Trazo.Ancho(nombres[s], s == 0 ? n : f) });
            }
            int y = z.Bottom + Tema.P(8), tick = Tema.P(5), raya = Trazo.Raya, hueco = Tema.P(12), hasta = Width;
            foreach (int[] a in t) { a[1] += Tema.P(2); a[2] -= Tema.P(2); a[3] = (a[1] + a[2] - a[4]) / 2; }
            for (int i = 0; i < t.Count; i++) t[i][3] = Math.Max(t[i][3], i == 0 ? 0 : t[i - 1][3] + t[i - 1][4] + hueco);
            for (int i = t.Count - 1; i >= 0; i--) { t[i][3] = Math.Max(0, Math.Min(t[i][3], hasta - t[i][4])); hasta = t[i][3] - hueco; }
            foreach (int[] a in t)
            {
                Color c = Color.FromArgb(0x7A, 0x7A, 0x7A);
                Trazo.Cara(g, c, new RectangleF(a[1], y, raya, tick), 0); Trazo.Cara(g, c, new RectangleF(a[2] - raya, y, raya, tick), 0); Trazo.Cara(g, c, new RectangleF(a[1], y + tick, a[2] - a[1], raya), 0);
                Trazo.Renglon(g, nombres[a[0]], a[0] == 0 ? n : f, a[3], Height - Tema.P(3), a[4] + 2, a[0] == 0 ? Tema.Texto : Tema.Tenue, -1);
            }
        }
    }
}
