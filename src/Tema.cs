using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Colores, letras y medidas de todo el programa. Las piezas dibujadas estan en Controles.cs e Instrumento.cs.</summary>
    static class Tema
    {
        // Negro, gris y letras blancas, y un solo color de acento que elige la persona. Verde, ambar y rojo solo dicen si algo va bien o mal.
        public static readonly Color Fondo = De(0x0A0A0A), Panel = De(0x141414), Hondo = De(0x101010), Boton = De(0x1E1E1E), Encima = De(0x2B2B2B), Pulsado = De(0x383838),
            Filo = De(0x707070), Borde = De(0x333333), Linea = De(0xE8E8E8), Texto = De(0xF5F5F5), Tenue = De(0xABABAB), Negro = De(0x0B0B0B),
            Bien = De(0x3FD18B), Aviso = De(0xFFB224), Grave = De(0xFF5C4F), FondoGrave = De(0x2A1210), FondoAviso = De(0x2A1F0C);
        static Color De(int rgb) { return Color.FromArgb(255, rgb >> 16, rgb >> 8 & 255, rgb & 255); }
        /// <summary>De «#rrggbb» a color.</summary>
        public static Color De(string web) { return De(Convert.ToInt32(web.Substring(1), 16)); }

        /// <summary>Los que se pueden elegir: clave, nombre y color. Ninguno se confunde con el verde, el ambar ni el rojo.</summary>
        public static readonly string[][] Colores =
        {
            new string[] { "morado", "Morado", "#cf63ff" }, new string[] { "azul", "Azul", "#6fa8ff" }, new string[] { "cian", "Cian", "#35cfea" },
            new string[] { "rosa", "Rosa", "#ff7ac6" }, new string[] { "blanco", "Blanco", "#f0f0f0" }
        };
        static string[] elegido;                                // se lee una vez de los ajustes; despues solo lo cambia ElegirColor
        static string[] Buscar(string clave) { return Array.Find(Colores, delegate(string[] c) { return c[0] == clave; }) ?? Colores[0]; }
        static string[] Elegido { get { return elegido ?? (elegido = Buscar(Datos.Texto("color", Colores[0][0]))); } }
        public static string ColorClave { get { return Elegido[0]; } }
        public static string ColorWeb { get { return Elegido[2]; } }
        public static Color Acento { get { return De(ColorWeb); } }
        /// <summary>Lo guarda y desde ya vale el nuevo. Quien llama repinta despues la ventana con Invalidate(true).</summary>
        public static void ElegirColor(string clave) { elegido = Buscar(clave); Datos.Poner("color", ColorClave); }

        public static float Escala = 1;
        public static int P(int px) { return (int)Math.Round(px * Escala); }
        /// <summary>
        /// La escala de la pantalla. En las pruebas se puede fingir otra con PANAS_ESCALA. Se le pregunta a la pantalla y no a la ventana que
        /// se esta haciendo: preguntarle a ella la crea antes de tiempo, y ya no sale centrada.
        /// </summary>
        public static void Medir()
        {
            float otra;
            if (Datos.Simular && float.TryParse(Environment.GetEnvironmentVariable("PANAS_ESCALA"), NumberStyles.Float, CultureInfo.InvariantCulture, out otra) && otra >= 1 && otra <= 4) { Escala = otra; return; }
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Escala = g.DpiX / 96f;
        }

        // ---------- letras ----------
        // Se guardan y se comparten: nadie las libera. Bahnschrift trae cada anchura como una familia aparte, con el nombre recortado, y puede faltar.
        static readonly string[] familias =
        {
            "Segoe UI", Hay("Bahnschrift SemiBold SemiConden", "Bahnschrift", "Segoe UI Semibold"), Hay("Bahnschrift SemiCondensed", "Bahnschrift", "Segoe UI"),
            Hay("Bahnschrift Condensed", "Bahnschrift", "Segoe UI"), Hay("Bahnschrift SemiCondensed", "Bahnschrift", "Segoe UI"), Hay("Segoe MDL2 Assets", "Segoe Fluent Icons", "Segoe UI Symbol"), "Consolas"
        };
        static readonly Dictionary<int, Font> letras = new Dictionary<int, Font>();
        static string Hay(params string[] nombres)
        {
            foreach (string n in nombres) try { using (new FontFamily(n)) return n; } catch (ArgumentException) { }
            return "Segoe UI";
        }
        /// <summary>Miden pixeles enteros, un pelo menos: GDI redondea hacia arriba, y con decimales la misma letra saldria de dos tamanos.</summary>
        static Font Fuente(int cual, float px)
        {
            int n = Math.Max(1, (int)Math.Round(px * Escala, MidpointRounding.AwayFromZero));
            Font f;
            lock (letras)
                if (!letras.TryGetValue(n * 8 + cual, out f))
                    letras[n * 8 + cual] = f = new Font(familias[cual], n - .05f, cual == 3 || cual == 4 || (cual == 1 && familias[1] == "Bahnschrift") ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        /// <summary>El texto normal. Nunca por debajo de 12 px.</summary>
        public static Font F(float puntos) { return Fuente(0, Math.Max(12, puntos * 4 / 3)); }
        /// <summary>Titulos, nombres y botones.</summary>
        public static Font Negrita(float puntos) { return Fuente(1, puntos * 4 / 3); }
        /// <summary>Rotulos y menu.</summary>
        public static Font Letra(float puntos) { return Fuente(2, puntos * 4 / 3); }
        /// <summary>Cifras. El tamano va en pixeles a escala 1.</summary>
        public static Font Cifra(float px) { return Fuente(3, px); }
        /// <summary>La cifra del instrumento y sus lecturas, algo mas ancha.</summary>
        public static Font CifraAncha(float px) { return Fuente(4, px); }
        public static Font Icono(float px) { return Fuente(5, px); }
        /// <summary>Codigos que hay que copiar letra a letra.</summary>
        public static Font Codigo(float puntos) { return Fuente(6, puntos * 4 / 3); }

        static readonly Dictionary<string, Image> imagenes = new Dictionary<string, Image>();
        /// <summary>Una de las imagenes que van dentro del programa.</summary>
        public static Image Imagen(string cual)
        {
            Image i;
            if (!imagenes.TryGetValue(cual, out i))
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(cual))
                    if (s == null) i = new Bitmap(1, 1); else using (Image x = Image.FromStream(s)) i = new Bitmap(x);       // copiada entera: el JPG necesita su archivo abierto
                imagenes[cual] = i;
            }
            return i;
        }

        // ---------- controles ----------
        public static Button Boton1(string t, bool fuerte) { return new Boton(t, fuerte); }
        public static CheckBox Casilla(string t, bool si)
        {
            CheckBox c = new Casilla1();
            c.Text = t; c.Checked = si; c.Margin = new Padding(0, 0, 0, P(4));
            return c;
        }
        public static Label Rotulo(string t, Font f, Color c)
        {
            Label l = new Letrero();
            l.Text = t; l.Font = f; l.ForeColor = c; l.AutoSize = true; l.Margin = new Padding(0, 0, 0, P(6));
            return l;
        }
        /// <summary>Barras de desplazamiento oscuras, como el resto.</summary>
        public static void Oscuro(Control c) { Oscuro(c, "DarkMode_Explorer"); }
        public static void Oscuro(Control c, string tema)
        {
            EventHandler pinta = delegate { try { Nativo.SetWindowTheme(c.Handle, tema, null); } catch { } };
            c.HandleCreated += pinta;
            if (c.IsHandleCreated) pinta(null, null);
        }
        /// <summary>Barra de titulo oscura; en Windows 11, del mismo gris que el menu.</summary>
        public static void Barra(Form f)
        {
            EventHandler pinta = delegate { int si = 1, gris = 0x141414; try { Nativo.DwmSetWindowAttribute(f.Handle, 20, ref si, 4); Nativo.DwmSetWindowAttribute(f.Handle, 35, ref gris, 4); } catch { } };
            f.HandleCreated += pinta;
            if (f.IsHandleCreated) pinta(null, null);
        }
    }

    /// <summary>El logo solo, con la esquina cortada.</summary>
    class Foto1 : Lienzo
    {
        public Foto1(int lado, int radio) { Size = new Size(lado, lado); TabStop = false; AccessibleName = "Logo"; }
        protected override void Pintar(Graphics g, Rectangle trozo) { g.Clear(Trazo.Suelo(this)); Mago.Sello(g, ClientRectangle); }
    }

    /// <summary>Un dato grande con su nombre encima.</summary>
    class Dato : Panel
    {
        readonly Label nombre, valor, pie;
        public Dato(string n)
        {
            BackColor = Tema.Panel; Dock = DockStyle.Fill; Margin = new Padding(0, 0, Tema.P(8), 0); Height = Tema.P(96); Padding = new Padding(Tema.P(12), Tema.P(8), Tema.P(6), 0);
            pie = Tema.Rotulo("", Tema.F(9), Tema.Tenue); valor = Tema.Rotulo("--", Tema.Negrita(21), Tema.Texto); nombre = Tema.Rotulo(n, Tema.F(9.75f), Tema.Tenue);
            foreach (Label l in new Label[] { pie, valor, nombre }) { l.AutoSize = false; l.Dock = DockStyle.Top; l.AutoEllipsis = true; l.Height = l == valor ? Tema.P(40) : Tema.P(20); Controls.Add(l); }
        }
        public void Poner(string v, string p, Color c)
        {
            if (valor.Text != v) valor.Text = v;
            if (pie.Text != p) pie.Text = p;
            if (valor.ForeColor != c) valor.ForeColor = c;
        }
    }
}
