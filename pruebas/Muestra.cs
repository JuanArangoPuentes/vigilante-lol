using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// prueba.exe muestra (carpeta) [escala] [color]: pone todas las piezas de Tema, Controles e Instrumento con datos de relleno, guarda una foto de cada una
    /// y de dos pantallas montadas con ellas, comprueba como se portan y mide lo que tardan. La ventana va fuera de la vista y no coge el foco.
    /// </summary>
    static class Escaparate
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr v, int mensaje, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr proceso, int cuales);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr v, int mensaje, IntPtr w, IntPtr l);
        static string carpeta; static int fallos; static Form ventana; static Panel suelo; static readonly List<string> tiempos = new List<string>();

        class Fuera : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }
        }
        class InstrumentoContado : Instrumento { public int Veces; protected override void OnPaint(PaintEventArgs e) { Veces++; base.OnPaint(e); } }

        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) fallos++; }
        static int P(int px) { return Tema.P(px); }

        public static int Correr(string[] a)
        {
            if (a.Length < 2) { Console.WriteLine("prueba.exe muestra <carpeta> [escala] [color]"); return 2; }
            if (!Datos.Simular) { Console.WriteLine("Hace falta PANAS_SIMULAR=1, y sin permisos de administrador."); return 2; }        // elegir un color escribe en los ajustes: que no sean los de verdad
            carpeta = Path.GetFullPath(a[1]); Directory.CreateDirectory(carpeta); Directory.CreateDirectory(Datos.Carpeta);
            if (a.Length > 2) Environment.SetEnvironmentVariable("PANAS_ESCALA", a[2].Replace(',', '.'));
            int r = 1; Exception mal = null;
            Thread h = new Thread(delegate() { try { r = Todo(a.Length > 3 ? a[3] : "morado"); } catch (Exception e) { mal = e; } });
            h.SetApartmentState(ApartmentState.STA); h.Start(); h.Join();
            if (mal != null) Console.WriteLine(mal);
            return r;
        }

        static int Todo(string color)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Console.WriteLine(e.Exception); fallos++; };
            ventana = new Fuera(); ventana.AutoScaleMode = AutoScaleMode.None; ventana.FormBorderStyle = FormBorderStyle.None; ventana.ShowInTaskbar = false; ventana.StartPosition = FormStartPosition.Manual; ventana.Location = new Point(-20000, 0);
            Tema.Medir(); Tema.ElegirColor(color); Tema.Barra(ventana);
            ventana.BackColor = Tema.Fondo; ventana.Font = Tema.F(10.5f); ventana.ClientSize = new Size(P(1000), P(660));
            suelo = new Panel(); suelo.BackColor = Tema.Fondo; suelo.Size = new Size(P(1000), P(660)); ventana.Controls.Add(suelo);
            ventana.Show();
            Console.WriteLine("escala " + Tema.Escala.ToString(CultureInfo.InvariantCulture) + ", color " + Tema.ColorClave + " " + Tema.ColorWeb);

            Fotos(); Piezas(); Pantallas(); Colores(color); Comportamiento();
            Console.WriteLine("control; primera vez; otra vez con un dato distinto (ms)");
            foreach (string t in tiempos) Console.WriteLine("  " + t);
            ventana.Dispose();
            Console.WriteLine(fallos == 0 ? "todo bien" : fallos + " fallos");
            return fallos == 0 ? 0 : 1;
        }

        // ---------- datos de relleno ----------
        static Lectura[] Lecturas(bool jugando)
        {
            return jugando ? new Lectura[] { new Lectura("Procesador", "71%", "En uso", .71, Tema.Texto), new Lectura("Gráfica", "93%", "En uso", .93, Tema.Texto), new Lectura("Memoria libre", "5,1 GB", "De 16 GB", .32, Tema.Texto) }
                : new Lectura[] { new Lectura("Procesador", "19%", "En uso", .19, Tema.Texto), new Lectura("Gráfica", "3%", "En uso", .03, Tema.Texto), new Lectura("Memoria libre", "8,4 GB", "De 16 GB", .525, Tema.Texto) };
        }
        /// <summary>Una partida inventada, siempre la misma para la misma semilla.</summary>
        static double[] Serie(int n, double min, double max, double media, double fin, long semilla)
        {
            double[] x = new double[n]; double y = media; long s = semilla; Func<double> azar = delegate { s = s * 16807 % 2147483647; return s / 2147483647.0; };
            for (int i = 0; i < n; i++) { y += (media - y) * .45 + (azar() - .5) * 17; if (azar() < .035) y -= 11; x[i] = Math.Min(max - 2, Math.Max(min + 3, y)); }
            for (int k = 0; k < 30; k++) { double m = 0; foreach (double v in x) m += v / n; for (int i = 0; i < n; i++) x[i] = Math.Min(max - 2, Math.Max(min + 3, x[i] + media - m)); }
            for (int i = 0; i < n; i++) x[i] = Math.Round(x[i]);
            x[(int)(n * .62)] = min; x[(int)(n * .27)] = max; x[n - 1] = fin;
            return x;
        }
        static readonly string[] CAUSAS = { "Nada en especial", "Un momento pesado del juego", "El portátil baja la velocidad", "Otro programa: Google Chrome", "Un momento pesado del juego", "Nada en especial", "Un momento pesado del juego" };
        /// <summary>De la mas vieja a la mas nueva se dan los FPS; se devuelven con la mas nueva primero.</summary>
        static List<Jugada> Jugadas(params double[] fps)
        {
            List<Jugada> l = new List<Jugada>(); int n = fps.Length;
            for (int i = n - 1; i >= 0; i--)
            {
                int k = n - 1 - i; Jugada j = new Jugada(); j.Fps = fps[i]; j.Minimo = fps[i] - 11 - k * 5 % 9; j.Tirones = k * 3 % 4; j.Causa = CAUSAS[k % CAUSAS.Length];
                j.Fecha = DateTime.Now.AddDays(k < 12 ? -k * .55 : -7.2 - (k - 12) * .7); l.Add(j);
            }
            return l;
        }
        static readonly double[] VEINTE = { 57, 55, 60, 52, 58, 61, 54, 59, 62, 70, 63, 41, 59, 61, 64, 58, 66, 51, 61, 64 };

        // ---------- fotos ----------
        static T En<T>(Control donde, T c, int x, int y, int w, int h) where T : Control { donde.Controls.Add(c); c.Dock = DockStyle.None; c.Anchor = AnchorStyles.Top | AnchorStyles.Left; c.Location = new Point(P(x), P(y)); if (w > 0) c.Size = new Size(P(w), P(h)); return c; }
        static Bitmap Sacar(Control c) { c.CreateControl(); Bitmap b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height)); c.DrawToBitmap(b, new Rectangle(Point.Empty, c.Size)); return b; }
        static void Guardar(Control c, string nombre) { using (Bitmap b = Sacar(c)) b.Save(Path.Combine(carpeta, nombre + ".png"), ImageFormat.Png); }
        /// <summary>Lo que tarda en salir la primera vez y otra vez tras cambiar un dato (la media de unas cuantas).</summary>
        static void Medir(string nombre, Control c, Action<int> cambia)
        {
            suelo.Controls.Clear(); suelo.Controls.Add(c); c.CreateControl(); Application.DoEvents();
            using (Bitmap b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height)))
            {
                Rectangle r = new Rectangle(Point.Empty, c.Size); Stopwatch t = Stopwatch.StartNew(); c.DrawToBitmap(b, r); double una = t.Elapsed.TotalMilliseconds, otra = 0;
                for (int i = 0; i < 12; i++) { cambia(i); t.Restart(); c.DrawToBitmap(b, r); if (i > 1) otra += t.Elapsed.TotalMilliseconds / 10; }
                tiempos.Add(string.Format(CultureInfo.InvariantCulture, "{0} ({1}x{2}); {3:0.0}; {4:0.0}", nombre, c.Width, c.Height, una, otra));
            }
            suelo.Controls.Clear(); c.Dispose();
        }
        static Instrumento Inst(int ancho, int libre, bool jugando, double fps, double min, double max, string pie, double media, params Lectura[] l)
        {
            Instrumento i = new Instrumento(); i.Jugando = jugando; i.Size = new Size(P(ancho), i.AltoPara(P(ancho), P(libre))); suelo.Controls.Add(i); i.Poner(fps, min, max, "FPS", pie, media, l); return i;
        }

        static void Fotos()
        {
            // primero los tiempos, con todo por estrenar
            Medir("Instrumento en reposo", Inst(768, 660, false, 61, 41, 78, "Media de la última", 0, Lecturas(false)), delegate(int i) { ((Instrumento)suelo.Controls[0]).Poner(62 + i, 41, 78, "FPS", "Media de la última", 0, Lecturas(false)); });
            Medir("Instrumento jugando", Inst(768, 660, true, 64, 46, 77, "", 61, Lecturas(true)), delegate(int i) { ((Instrumento)suelo.Controls[0]).Poner(65 + i, 46, 77, "FPS", "", 61, Lecturas(true)); });
            Curva c = new Curva(); c.Dock = DockStyle.None; c.Size = new Size(P(493), P(187)); c.Puntos = Serie(150, 41, 78, 61, 60, 77);
            Medir("Curva", c, delegate(int i) { ((Curva)suelo.Controls[0]).Puntos = Serie(150, 41, 78, 61, 60, 78 + i); });
            Fajos f = new Fajos(); f.Poner(Jugadas(VEINTE)); Medir("Fajos", f, delegate(int i) { ((Fajos)suelo.Controls[0]).Elegida = i; });
            Medir("Tabla (7 filas)", Partidas(768, 234), delegate(int i) { ((ListView)suelo.Controls[0]).Items[i % 7].Selected = true; });
            Retrato r = new Retrato(); Medir("Retrato", r, delegate(int i) { ((Retrato)suelo.Controls[0]).Linea = i % 2 == 0; });
            Tarjeta t = new Tarjeta(Fallo(Nivel.Grave)); t.Acomodar(P(768)); Medir("Tarjeta", t, delegate { });
            Medir("Boton", new Boton("Cerrar lo que sobra ya", true), delegate(int i) { suelo.Controls[0].Text = "Cerrar " + i; });
            Medir("Interruptor", new Interruptor("Permitir bajar también la resolución", "La imagen se ve más pequeña; sin esto no se toca nunca", true), delegate(int i) { ((CheckBox)suelo.Controls[0]).Checked = i % 2 == 0; });
            Medir("Casilla1", (Casilla1)Tema.Casilla("Mostrar la contraseña", true), delegate(int i) { ((CheckBox)suelo.Controls[0]).Checked = i % 2 == 0; });
            Medir("Opcion", new Opcion("Administración", null), delegate(int i) { ((Opcion)suelo.Controls[0]).Cuantos = i; });
            Medir("Marca", new Marca(), delegate { });
            Medir("Muestras", new Muestras(), delegate { });
            Desplegable d = new Desplegable(); d.Items.AddRange(new object[] { "Rápidos (más FPS)", "Equilibrados" }); d.SelectedIndex = 0; Medir("Desplegable", d, delegate(int i) { ((ComboBox)suelo.Controls[0]).SelectedIndex = i % 2; });
            Medir("Campo", new Campo(24, "Nombre"), delegate(int i) { ((Campo)suelo.Controls[0]).Caja.Text = "Mando" + i; });
            Medir("Avance", new Avance(), delegate(int i) { ((Avance)suelo.Controls[0]).Valor = i * 9; });

            Foto("instrumento", Inst(768, 660, false, 61, 41, 78, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-jugando", Inst(768, 660, true, 64, 46, 77, "", 61, Lecturas(true)));
            Foto("instrumento-144", Inst(768, 660, false, 144, 96, 171, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-240", Inst(768, 660, false, 240, 188, 262, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-jugando-144", Inst(768, 660, true, 144, 96, 171, "", 139, Lecturas(true)));
            Foto("instrumento-jugando-240", Inst(768, 660, true, 240, 188, 262, "", 221, Lecturas(true)));
            Foto("instrumento-0", Inst(768, 660, false, 0, 0, 0, "Sin partidas todavía", 0, Lecturas(false)));
            Foto("instrumento-jugando-0", Inst(768, 660, true, 0, 0, 0, "Midiendo", 0, Lecturas(true)));
            Foto("instrumento-9", Inst(768, 660, false, 9, 4, 31, "Media de la última", 0, Lecturas(false)));
            Lectura[] largas = { new Lectura("Procesador del portátil", "100%", "Frenado al 62% por la temperatura del equipo", 1, Tema.Aviso), new Lectura("Gráfica integrada Intel", "97%", "En uso, y la otra gráfica parada desde que se abrió el juego", .97, Tema.Texto), new Lectura("Memoria libre", "0,6 GB", "De 16 GB", .04, Tema.Grave) };
            Foto("instrumento-largos", Inst(768, 660, false, 58, 22, 71, "Media de las últimas doce partidas de la semana", 0, largas));
            Foto("instrumento-jugando-largos", Inst(628, 580, true, 58, 22, 71, "", 57, largas));
            Foto("instrumento-reducido", Inst(628, 580, false, 61, 41, 78, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-reducido-144", Inst(628, 580, false, 144, 96, 171, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-jugando-reducido", Inst(628, 580, true, 64, 46, 77, "", 61, Lecturas(true)));
            Foto("instrumento-ancho", Inst(1048, 680, false, 61, 41, 78, "Media de la última", 0, Lecturas(false)));
            Foto("instrumento-jugando-ancho", Inst(1048, 680, true, 64, 46, 77, "", 61, Lecturas(true)));
            Foto("instrumento-grande", Inst(1500, 980, false, 61, 41, 78, "Media de la última", 0, Lecturas(false)));

            foreach (int[] m in new int[][] { new int[] { 610, 640 }, new int[] { 330, 400 }, new int[] { 320, 640 }, new int[] { 640, 540 } }) { Retrato x = new Retrato(); x.Size = new Size(P(m[0]), P(m[1])); Foto("retrato-" + m[0] + "x" + m[1], x); }
            Foto("curva", CurvaDe(493, 187, Serie(150, 41, 78, 61, 60, 77), -1)); Foto("curva-raton", CurvaDe(493, 187, Serie(150, 41, 78, 61, 60, 77), 62)); Foto("curva-jugando", CurvaDe(768, 110, Serie(109, 46, 77, 61, 64, 4242), -1));
            Foto("curva-240", CurvaDe(493, 187, Serie(260, 151, 262, 224, 230, 9), -1)); Foto("curva-corta", CurvaDe(493, 187, new double[] { 58, 61, 66 }, -1)); Foto("curva-vacia", CurvaDe(493, 187, null, -1));
            Foto("fajos", FajosDe(768, VEINTE, 11, -1)); Foto("fajos-raton", FajosDe(768, VEINTE, 2, 5)); Foto("fajos-pocas", FajosDe(768, new double[] { 57, 61, 70 }, 0, -1)); Foto("fajos-una", FajosDe(628, new double[] { 57 }, -1, -1)); Foto("fajos-vacios", FajosDe(768, new double[0], -1, -1));
            Foto("fajos-240", FajosDe(628, new double[] { 144, 151, 162, 139, 148, 160, 155, 171, 240, 220, 201, 188, 196, 231, 238, 215, 202, 199, 188, 214 }, 3, -1));
            Foto("tabla-partidas", Partidas(768, 234)); Foto("tabla-aplicaciones", Aplicaciones(768, 300)); Foto("tabla-estrecha", Partidas(520, 200));
        }
        static void Foto(string nombre, Control c) { suelo.Controls.Clear(); suelo.Controls.Add(c); Guardar(c, nombre); suelo.Controls.Clear(); c.Dispose(); }
        static Curva CurvaDe(int w, int h, double[] puntos, int raton)
        {
            Curva c = new Curva(); c.Dock = DockStyle.None; c.Size = new Size(P(w), P(h)); c.Puntos = puntos;
            if (raton >= 0) { suelo.Controls.Add(c); c.CreateControl(); SendMessage(c.Handle, 0x200, IntPtr.Zero, (IntPtr)(P(26) + raton * (P(w) - P(60)) / 149 | P(60) << 16)); }
            return c;
        }
        static Fajos FajosDe(int w, double[] fps, int elegida, int encima)
        {
            Fajos f = new Fajos(); f.Size = new Size(P(w), P(154)); f.Poner(Jugadas(fps)); f.Elegida = elegida;
            if (encima >= 0) { suelo.Controls.Add(f); f.CreateControl(); SendMessage(f.Handle, 0x200, IntPtr.Zero, (IntPtr)(P(26) + (P(w) - P(26)) * (2 * encima + 1) / 40 | P(60) << 16)); }
            return f;
        }
        static Tabla Partidas(int w, int h)
        {
            Tabla t = new Tabla(110, 70, 60, 200, 62, 200); t.Dock = DockStyle.None; t.Size = new Size(P(w), P(h)); t.AltoFila = 30; t.Estira = 5; t.HeaderStyle = ColumnHeaderStyle.Nonclickable; t.MultiSelect = false;
            string[] cab = { "Fecha", "FPS medio", "Mínimo", "De mínimo a medio", "Tirones", "Lo que más la frenó" }; for (int i = 0; i < cab.Length; i++) t.Columns[i].Text = cab[i];
            string[] f = { "Hoy 21:12", "Hoy 20:31", "Ayer 22:05", "Ayer 21:20", "Lunes 19:44", "Lunes 19:02", "Lunes 18:15" }; int k = 0;
            foreach (Jugada j in Jugadas(VEINTE)) { if (k == 7) break; ListViewItem i = new ListViewItem(new string[] { f[k++], j.Fps.ToString("0"), j.Minimo.ToString("0"), "", j.Tirones.ToString(), j.Causa }); i.Tag = j; t.Items.Add(i); }
            t.Celda = delegate(Graphics g, Rectangle r, ListViewItem i, int c)
            {
                Jugada j = (Jugada)i.Tag;
                if (c == 1) Trazo.Centro(g, i.SubItems[1].Text, Tema.CifraAncha(19), r, Tema.Texto, -1);
                else if (c == 2 || c == 4) Trazo.Centro(g, i.SubItems[c].Text, c == 4 && j.Tirones > 0 ? Tema.CifraAncha(16) : Tema.Letra(12), r, c == 4 && j.Tirones > 0 ? Tema.Texto : Tema.Tenue, -1);
                else if (c == 3)
                {
                    int y = r.Y + r.Height / 2, ancho = r.Width - P(16);
                    Trazo.Cara(g, Tema.Borde, new RectangleF(r.X, y, ancho, Trazo.Raya), 0);
                    foreach (int v in new int[] { 30, 60 }) Trazo.Cara(g, Color.FromArgb(0x7A, 0x7A, 0x7A), new RectangleF(r.X + ancho * v / 90, y - P(3), Trazo.Raya, P(7)), 0);
                    Trazo.Cara(g, Color.FromArgb(0xC9, 0xC9, 0xC9), new RectangleF(r.X + (int)(ancho * j.Minimo / 90), y - P(3), (int)(ancho * (j.Fps - j.Minimo) / 90), P(7)), 0);
                }
                else ((Tabla)i.ListView).Normal(g, r, i, c);
            };
            foreach (ListViewItem i in t.Items) if (((Jugada)i.Tag).Causa[0] == 'N') i.ForeColor = Tema.Texto;
            t.Items[1].Selected = true;
            return t;
        }
        static Tabla Aplicaciones(int w, int h)
        {
            Tabla t = new Tabla(300, 120, 90); t.Dock = DockStyle.None; t.Size = new Size(P(w), P(h)); t.AltoFila = 38; t.CheckBoxes = true; t.Columns[2].TextAlign = HorizontalAlignment.Right;
            string[] n = { "Google Chrome", "Discord", "Steam", "WhatsApp", "Spotify", "OneDrive", "Epic Games Launcher con un nombre larguísimo que no cabe de ninguna manera en su columna", "Adobe Updater", "Zoom", "Telegram", "Opera GX", "Nahimic" };
            for (int i = 0; i < n.Length; i++)
            {
                using (Icon ic = i % 3 == 0 ? new Icon(SystemIcons.Application, 32, 32) : new Icon(SystemIcons.Information, 32, 32)) using (Bitmap b = ic.ToBitmap()) t.SmallImageList.Images.Add(n[i], b);
                ListViewItem x = new ListViewItem(new string[] { n[i], i % 2 == 0 ? "Navegador" : "Mensajes", (902 - i * 71) + " MB" }); x.ImageKey = n[i]; x.Checked = i % 3 != 1; if (!x.Checked) x.ForeColor = Tema.Tenue; t.Items.Add(x);
            }
            t.Items[2].Selected = true;
            return t;
        }
        static Hallazgo Fallo(Nivel n)
        {
            Hallazgo h = new Hallazgo(); h.Nivel = n;
            h.Titulo = n == Nivel.Grave ? "El portátil va sin cargador" : n == Nivel.Aviso ? "Quedan 6 GB libres en el disco C:" : "Memoria: 8,4 GB libres de 16 GB";
            h.Detalle = n == Nivel.Grave ? "Con batería, el procesador va a poco más de la mitad. Hay que enchufarlo para jugar." : n == Nivel.Aviso ? "Con menos de 10 GB, Windows va más lento. Se pueden borrar 3,2 GB de archivos temporales." : "Hay sitio de sobra para el juego.";
            if (n != Nivel.Bien) { h.Boton = n == Nivel.Grave ? "Abrir la energía" : "Liberar espacio"; h.Arreglo = delegate { return "Listo: 3,2 GB libres más."; }; }
            if (n == Nivel.Grave) h.Pasos = new string[] { "Enchufa el cargador que vino con el equipo.", "Espera a que el icono de la batería cambie." };
            return h;
        }

        // ---------- la hoja con las piezas pequenas y sus estados ----------
        static void Encima(Control c, bool hundido) { Raton r = (Raton)c.GetType().GetField("raton", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c); r.Encima = true; r.Hundido = hundido; }
        /// <summary>Le da el foco como si se hubiera llegado a el con el teclado: Windows lo ensena.</summary>
        static void Foco(Control c, Control quien) { c.CreateControl(); quien.Focus(); using (Sacar(c)) { } SendMessage(quien.Handle, 0x128, (IntPtr)(2 | 1 << 16), IntPtr.Zero); }
        static void Piezas()
        {
            suelo.Controls.Clear();
            using (Bitmap hoja = new Bitmap(P(1000), P(1180)))
            {
                using (Graphics g = Graphics.FromImage(hoja)) g.Clear(Tema.Fondo);
                Action<Control, int, int> pon = delegate(Control c, int x, int y) { if (c.Parent == null) suelo.Controls.Add(c); c.CreateControl(); Application.DoEvents(); c.DrawToBitmap(hoja, new Rectangle(P(x), P(y), c.Width, c.Height)); };
                Action<string, int> titulo = delegate(string t, int y) { pon(Tema.Rotulo(t, Tema.Letra(9), Tema.Tenue), 24, y); };
                titulo("Botones: normal, encima, apretado, con el foco y apagado", 12);
                for (int f = 0; f < 2; f++) for (int i = 0; i < 5; i++)
                {
                    Boton b = new Boton(f == 0 ? "Cerrar lo que sobra" : "Cambiar juego", f == 0); suelo.Controls.Add(b);
                    if (i == 1 || i == 2) Encima(b, i == 2); if (i == 3) Foco(b, b); if (i == 4) b.Enabled = false;
                    pon(b, 24 + i * 172, 34 + f * 46);
                }
                int x0 = 24;
                foreach (object[] o in new object[][] { new object[] { "Cambiar juego", false, 28, null }, new object[] { "Marcar todas", true, 28, null }, new object[] { "Buscar la causa y solucionarla", true, 48, "\uE721" }, new object[] { "Copiar código", false, 36, "\uE8C8" }, new object[] { "", false, 36, "\uE713" }, new object[] { "Añadir", false, 28, "\uE710" } })
                { Boton b = new Boton((string)o[0], (bool)o[1]); b.Alto = (int)o[2]; b.Icono = (string)o[3]; pon(b, x0, 130 + (48 - b.Alto) / 2); x0 += (int)(b.Width / Tema.Escala) + 12; }
                Boton largo = new Boton("Un texto que no cabe en el ancho que le dan", false); largo.AutoSize = false; largo.Size = new Size(P(140), P(36)); pon(largo, x0, 136);

                titulo("Casillas", 196);
                x0 = 24;
                for (int i = 0; i < 6; i++) { CheckBox c = Tema.Casilla(i == 5 ? "Apagada" : i == 4 ? "Con el foco" : i == 2 || i == 3 ? "Encima" : "Mostrar la contraseña", i % 2 == 1); suelo.Controls.Add(c); if (i == 2 || i == 3) Encima(c, false); if (i == 4) Foco(c, c); if (i == 5) c.Enabled = false; pon(c, x0, 216); x0 += (int)(c.Width / Tema.Escala) + 18; }
                CheckBox varias = Tema.Casilla("Si faltan partidas para comparar los FPS con el programa y sin él, jugar alguna (tres como mucho) sin cerrar nada", true); varias.MaximumSize = new Size(P(420), 0); pon(varias, 24, 250);

                titulo("Interruptores", 306);
                string[][] v = { new string[] { "Bajar los gráficos del juego lo necesario para pasar de 70 FPS", "" }, new string[] { "Permitir bajar también la resolución", "La imagen se ve más pequeña; sin esto no se toca nunca" }, new string[] { "Cerrar la ventana del cliente de LoL mientras juegas", "Gana procesador; vuelve a abrirse al terminar" },
                    new string[] { "Volver a abrir al terminar de jugar los programas que se cerraron para la partida", "" }, new string[] { "Con el foco del teclado", "Lo dice con un borde blanco alrededor del texto" }, new string[] { "Apagado", "No se puede cambiar ahora" } };
                for (int i = 0; i < v.Length; i++) { Interruptor q = new Interruptor(v[i][0], v[i][1], i % 2 == 0); q.Size = new Size(P(450), Math.Max(P(48), q.AltoPara(P(450)))); suelo.Controls.Add(q); if (i == 4) Foco(q, q); if (i == 5) q.Enabled = false; if (i == 1) Encima(q, false); pon(q, 24 + i % 2 * 480, 326 + i / 2 * 56); }

                titulo("Menú", 506);
                Panel lado = new Panel(); lado.BackColor = Tema.Panel; lado.Size = new Size(P(184), P(420)); suelo.Controls.Add(lado); En(lado, new Marca(), 0, 8, 0, 0);
                string[] m = { "Panel", "Juego", "Aplicaciones", "Partidas", "Estado", "Administración", "Un apartado con un nombre muy largo" };
                for (int i = 0; i < m.Length; i++) { Opcion o = En(lado, new Opcion(m[i], null), 0, 96 + i * 40, 0, 0); if (i == 0) o.Elegida = true; if (i == 1) Encima(o, false); if (i == 3) Foco(lado, o); if (i == 5) o.Cuantos = 1; if (i == 6) o.Cuantos = 120; }
                pon(lado, 24, 526);
                Panel lado2 = new Panel(); lado2.BackColor = Tema.Panel; lado2.Size = new Size(P(184), P(200)); suelo.Controls.Add(lado2); string[] ico = { "\uE80F", "\uE7FC", "\uE71D", "\uE9D9", "\uE713" };
                for (int i = 0; i < 5; i++) { Opcion o = En(lado2, new Opcion(m[i], ico[i]), 0, i * 40, 0, 0); if (i == 2) o.Elegida = true; if (i == 4) o.Cuantos = 12; }
                pon(lado2, 232, 526);

                titulo("Colores, lista y campos", 960);
                Muestras s = new Muestras(); pon(s, 24, 982); Muestras s2 = new Muestras(); suelo.Controls.Add(s2); Foco(s2, s2); pon(s2, 320, 982); suelo.Focus();
                int y0 = 526;
                for (int i = 0; i < 4; i++) { Desplegable d = new Desplegable(); d.Items.AddRange(new object[] { "Rápidos (más FPS)", "Equilibrados", "Un perfil con un nombre que no cabe" }); suelo.Controls.Add(d); d.SelectedIndex = i == 3 ? 2 : 0; if (i == 1) Foco(d, d); if (i == 2) d.Enabled = false; pon(d, 460, y0 + i * 44); Ver("la lista mide 34 de alto (" + d.Height + ")", d.Height == P(34)); }
                using (Bitmap filas = new Bitmap(P(220), P(90))) using (Graphics g = Graphics.FromImage(filas))
                {
                    Desplegable d = new Desplegable(); d.Items.AddRange(new object[] { "Rápidos (más FPS)", "Equilibrados", "Los que tenga el juego" }); suelo.Controls.Add(d); d.CreateControl();
                    MethodInfo pinta = typeof(ComboBox).GetMethod("OnDrawItem", BindingFlags.NonPublic | BindingFlags.Instance);
                    for (int i = 0; i < 3; i++) pinta.Invoke(d, new object[] { new DrawItemEventArgs(g, d.Font, new Rectangle(0, P(30) * i, P(220), P(30)), i, i == 1 ? DrawItemState.Selected : DrawItemState.None) });
                    using (Graphics q = Graphics.FromImage(hoja)) q.DrawImageUnscaled(filas, P(460), P(y0 + 180));
                }
                for (int i = 0; i < 4; i++) { Campo c = new Campo(24, "Nombre de usuario"); suelo.Controls.Add(c); c.Size = new Size(P(260), P(34)); if (i > 0) c.Caja.Text = i == 3 ? "Un texto bastante más largo de lo que cabe en el hueco" : "Mando"; if (i == 2) c.Caja.Focus(); if (i == 3) c.Caja.Enabled = false; pon(c, 710, y0 + i * 44); }
                int k = 0; foreach (int n in new int[] { 0, 1, 45, 100 }) { Avance p = new Avance(); p.Size = new Size(P(500), P(k == 3 ? 7 : 12)); p.Valor = n; pon(p, 460, 840 + 22 * k++); }

                titulo("Tarjetas", 1040);
                hoja.Save(Path.Combine(carpeta, "piezas.png"), ImageFormat.Png);
            }
            suelo.Controls.Clear();
            Panel pila = new Panel(); pila.BackColor = Tema.Fondo; pila.Size = new Size(P(816), P(760)); suelo.Controls.Add(pila); int alto = P(24);
            Hallazgo raro = Fallo(Nivel.Aviso); raro.Titulo = "Un título muy largo que no cabe en un renglón porque nombra al adaptador Intel(R) Wi-Fi 6 AX201 160MHz y además cuenta lo que le pasa"; raro.Boton = "Actualizar el controlador"; Hallazgo listo = Fallo(Nivel.Aviso); listo.Titulo = "Modo de energía"; listo.Hecho = "Estaba en ahorro. Ahora está en máximo rendimiento.";
            foreach (Hallazgo h in new Hallazgo[] { Fallo(Nivel.Grave), Fallo(Nivel.Aviso), raro, listo, Fallo(Nivel.Bien) }) { Tarjeta t = new Tarjeta(h); pila.Controls.Add(t); t.Acomodar(P(768)); t.Location = new Point(P(24), alto); alto += t.Height + P(8); }
            Tarjeta e = new Tarjeta(Fallo(Nivel.Grave)); pila.Controls.Add(e); e.Acomodar(P(440)); e.Location = new Point(P(24), alto); pila.Height = alto + e.Height + P(24);
            Foto("tarjetas", pila);
            using (Form f = Cuadro.Hacer(null, "¿Cerrar la sesión en este equipo?\n\nLa lista de programas se queda guardada en la cuenta y vuelve al entrar otra vez.", "Cerrar la sesión", "Cancelar")) FotoDe(f, "cuadro");
            using (Form f = Cuadro.Hacer(null, "Copiado.", "Aceptar", null)) FotoDe(f, "cuadro-corto");
            using (ContextMenuStrip n = new ContextMenuStrip())
            {
                n.Renderer = new MenuOscuro(); n.Font = Tema.F(10.5f); n.Items.Add("Abrir"); n.Items.Add("Cerrar lo que sobra ya"); n.Items.Add(new ToolStripSeparator()); ToolStripMenuItem si = new ToolStripMenuItem("Volver a abrir los programas al terminar"); si.Checked = true; n.Items.Add(si); ToolStripMenuItem no = new ToolStripMenuItem("Buscar una versión nueva"); no.Enabled = false; n.Items.Add(no); n.Items.Add("Salir");
                n.CreateControl(); n.PerformLayout(); n.Size = n.PreferredSize; n.Items[1].Select(); Guardar(n, "menu");
            }
        }
        static void FotoDe(Form f, string nombre)
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-20000, 0); f.CreateControl();
            Panel p = new Panel(); p.BackColor = f.BackColor; p.Size = f.ClientSize; List<Control> l = new List<Control>(); foreach (Control c in f.Controls) l.Add(c);
            foreach (Control c in l) p.Controls.Add(c);                             // sin mostrarla: se fotografia lo de dentro
            Foto(nombre, p);
        }

        // ---------- dos pantallas montadas ----------
        static Label Texto(Control p, string t, Font f, Color c, int x, int y, int w, int h) { Label l = Tema.Rotulo(t, f, c); if (w > 0) { l.AutoSize = false; } En(p, l, x, y, w, h); l.Left -= (int)Math.Round(f.Size / 6); return l; }       // un Label deja un sexto de su letra de margen: asi la letra empieza justo en x
        static Panel Marco(int w, int h, string abierto)
        {
            Panel p = new Panel(); p.BackColor = Tema.Fondo; p.Size = new Size(P(w), P(h)); suelo.Controls.Add(p);
            Panel lado = En(p, new Panel(), 0, 0, 184, h); lado.BackColor = Tema.Panel; En(lado, new Marca(), 0, 8, 0, 0); int y = 96;
            foreach (string s in new string[] { "Panel", "Juego", "Aplicaciones", "Partidas", "Estado", "Sala de voz", "Música", "Ajustes", "Administración" }) { Opcion o = En(lado, new Opcion(s, null), 0, y, 0, 0); o.Elegida = s == abierto; if (s == "Administración") o.Cuantos = 1; y += 40; }
            Texto(lado, "Versión 2.8", Tema.F(9), Tema.Tenue, 16, h - 32, 0, 0);
            return p;
        }
        static Panel Panel1(int w, int h, bool jugando)
        {
            Panel p = Marco(w, h, "Panel"); int x = 208, ancho = w - 232;
            Texto(p, jugando ? "Jugando" : "Listo para jugar", Tema.Negrita(24), Tema.Texto, x, 20, 0, 0);
            Texto(p, jugando ? "Todo el equipo está dedicado al juego." : "Abre el juego cuando quieras: del resto se encarga el programa.", Tema.F(10.5f), Tema.Tenue, x, 59, 0, 0);
            Instrumento i = new Instrumento(); i.Jugando = jugando; i.Location = new Point(P(x), P(92)); i.Size = new Size(P(ancho), i.AltoPara(P(ancho), P(h))); p.Controls.Add(i);
            i.Poner(jugando ? 64 : 61, jugando ? 46 : 41, jugando ? 77 : 78, "FPS", "Media de la última", jugando ? 61 : 0, Lecturas(jugando));
            int y = 92 + (int)Math.Round(i.Height / Tema.Escala);
            if (jugando)
            {
                Texto(p, "FPS de esta partida", Tema.Negrita(12), Tema.Texto, x, y + 10, 0, 0);
                En(p, new Curva(), x, y + 34, ancho, h - y - 54).Puntos = Serie(109, 46, 77, 61, 64, 4242);
                return p;
            }
            Boton b = new Boton("Cerrar lo que sobra ya", true); b.Alto = 40; En(p, b, 0, 38, 0, 0); b.Left = P(x + ancho) - b.PreferredSize.Width;
            Label l = Texto(p, "Prioridad total:", Tema.Letra(12), Tema.Tenue, x, y + 17, 0, 0), j = Texto(p, "League of Legends", Tema.Negrita(12), Tema.Texto, 0, y + 17, 0, 0); j.Left = l.Left + l.PreferredWidth - P(6);
            Boton c = new Boton("Cambiar juego", false); c.Alto = 28; En(p, c, 0, y + 12, 0, 0); c.Left = j.Left + j.PreferredWidth + P(6);
            Texto(p, "Con el programa, 61 FPS (6 partidas); sin él, 61 (5 partidas): sin diferencia clara.", Tema.F(9.75f), Tema.Tenue, x, y + 50, 310, 38);
            Texto(p, "Esta semana, 60 FPS de media en 12 partidas; la anterior, 57. Lo que más frenó el juego: un momento pesado del juego.", Tema.F(9.75f), Tema.Tenue, x + 331, y + 50, ancho - 331, 38);
            int abajo = y + 102, otro = x + ancho - 251;
            Texto(p, "FPS de la última partida", Tema.Negrita(12), Tema.Texto, x, abajo, 0, 0); En(p, new Curva(), x, abajo + 26, ancho - 275, h - abajo - 46).Puntos = Serie(150, 41, 78, 61, 60, 77);
            Texto(p, "Quitado de segundo plano: 9", Tema.Negrita(11.25f), Tema.Texto, otro, abajo, 0, 0);
            Tabla t = En(p, new Tabla(150, 90), otro, abajo + 26, 251, h - abajo - 46); t.AltoFila = 22; t.Columns[1].TextAlign = HorizontalAlignment.Right;
            string[] n = { "Google Chrome", "Discord", "Steam", "WhatsApp", "Spotify", "OneDrive", "Epic Games", "Adobe Updater", "Zoom" }; int[] mb = { 902, 511, 398, 344, 287, 171, 122, 74, 38 };
            for (int k = 0; k < n.Length; k++) { ListViewItem q = new ListViewItem(new string[] { n[k], mb[k] + " MB" }); q.UseItemStyleForSubItems = false; q.SubItems[1].ForeColor = Tema.Tenue; t.Items.Add(q); }
            return p;
        }
        static Panel Partidas1(int w, int h)
        {
            Panel p = Marco(w, h, "Partidas"); int x = 208, ancho = w - 232;
            Texto(p, "Partidas", Tema.Negrita(24), Tema.Texto, x, 20, 0, 0); Texto(p, "Las últimas partidas de League of Legends, medidas por el programa.", Tema.F(10.5f), Tema.Tenue, x, 59, 0, 0);
            int cx = x; foreach (string[] d in new string[][] { new string[] { "60", "FPS de media esta semana" }, new string[] { "70", "Mejor" }, new string[] { "41", "Peor" }, new string[] { "12", "Partidas esta semana" } })
            { Label a = Texto(p, d[0], Tema.CifraAncha(cx == x ? 56 : 34), d[1] == "Mejor" ? Tema.Acento : Tema.Texto, cx, cx == x ? 92 : 113, 0, 0), b = Texto(p, d[1], Tema.F(9.75f), Tema.Tenue, cx, 154, 0, 0); cx += (int)(Math.Max(a.PreferredWidth, b.PreferredWidth) / Tema.Escala) + 28; }
            Fajos f = En(p, new Fajos(), x, 186, ancho, 154); f.Poner(Jugadas(VEINTE)); f.Elegida = 1;
            Tabla t = Partidas(ancho, h - 374); t.Location = new Point(P(x), P(354)); p.Controls.Add(t);
            return p;
        }
        static void Pantallas()
        {
            Foto("pantalla-panel", Panel1(1000, 660, false)); Foto("pantalla-jugando", Panel1(1000, 660, true)); Foto("pantalla-partidas", Partidas1(1000, 660));
            Foto("pantalla-panel-pequena", Panel1(860, 580, false)); Foto("pantalla-jugando-pequena", Panel1(860, 580, true)); Foto("pantalla-panel-ancha", Panel1(1280, 680, false)); Foto("pantalla-jugando-ancha", Panel1(1280, 680, true));
        }
        /// <summary>El instrumento, un boton y las casillas en cada color, en una sola foto.</summary>
        static void Colores(string color)
        {
            Panel p = new Panel(); p.BackColor = Tema.Fondo; p.Size = new Size(P(768), P(272)); suelo.Controls.Clear(); suelo.Controls.Add(p);
            Instrumento i = En(p, new Instrumento(), 0, 0, 768, 212); i.Poner(61, 41, 78, "FPS", "", 61, Lecturas(false));
            En(p, new Boton("Cerrar lo que sobra ya", true), 0, 226, 0, 0); En(p, Tema.Casilla("Marcada", true), 190, 232, 0, 0); En(p, new Interruptor("Encendido", "Con su aclaración", true), 300, 222, 170, 44); En(p, new Muestras(), 480, 225, 272, 38);
            using (Bitmap todo = new Bitmap(p.Width, p.Height * Tema.Colores.Length))
            {
                int y = 0; foreach (string[] c in Tema.Colores) { Tema.ElegirColor(c[0]); p.Invalidate(true); p.CreateControl(); p.DrawToBitmap(todo, new Rectangle(0, y, p.Width, p.Height)); y += p.Height; }
                todo.Save(Path.Combine(carpeta, "colores.png"), ImageFormat.Png);
            }
            Tema.ElegirColor(color); suelo.Controls.Clear(); p.Dispose();
        }

        // ---------- como se portan ----------
        static void Tecla(Control c, Keys k) { SendMessage(c.Handle, 0x100, (IntPtr)(int)k, IntPtr.Zero); SendMessage(c.Handle, 0x101, (IntPtr)(int)k, IntPtr.Zero); }
        static void Clic(Control c, int x, int y) { IntPtr l = (IntPtr)(x | y << 16); SendMessage(c.Handle, 0x201, (IntPtr)1, l); SendMessage(c.Handle, 0x202, IntPtr.Zero, l); }
        static int Gdi { get { using (Process p = Process.GetCurrentProcess()) return GetGuiResources(p.Handle, 0); } }
        static void Comportamiento()
        {
            suelo.Controls.Clear();
            InstrumentoContado i = new InstrumentoContado(); i.Size = new Size(P(768), i.AltoPara(P(768), P(660))); suelo.Controls.Add(i); i.Poner(61, 41, 78, "FPS", "Media de la última", 0, Lecturas(false)); Application.DoEvents();
            List<Rectangle> manchas = new List<Rectangle>(); i.Invalidated += delegate(object o, InvalidateEventArgs e) { manchas.Add(e.InvalidRect); };
            Ver("el instrumento mide lo del dibujo: 768x212 y, jugando, 296 mas la fila", i.Height == P(212));
            i.Poner(61.2, 41.4, 77.8, "FPS", "Media de la última", 0, Lecturas(false)); Ver("con los mismos datos no se repinta nada", manchas.Count == 0);
            Lectura[] l = Lecturas(false); l[1] = new Lectura("Gráfica", "4%", "En uso", .04, Tema.Texto); i.Poner(61, 41, 78, "FPS", "Media de la última", 0, l);
            Ver("si cambia una lectura solo se repinta su trozo (" + (manchas.Count == 1 ? manchas[0].ToString() : manchas.Count.ToString()) + ")", manchas.Count == 1 && manchas[0].Left > P(500) && manchas[0].Height < P(70));
            manchas.Clear(); i.Poner(62, 41, 78, "FPS", "Media de la última", 0, l); Ver("si cambian los FPS se repintan la escala con su dedo y la cifra, no las lecturas", manchas.Count >= 2 && manchas.TrueForAll(delegate(Rectangle mancha) { return mancha.Right <= P(520); }));
            Ver("un lector de pantalla recibe la cifra y las lecturas", i.AccessibleName == "FPS: 62" && i.AccessibleDescription.Contains("Memoria libre: 8,4 GB (De 16 GB)") && i.AccessibleDescription.Contains("De 41 a 78 FPS"));
            i.Poner(double.NaN, -1, double.PositiveInfinity, null, null, double.NaN, null); Guardar(i, "instrumento-raro"); Ver("con datos imposibles no se cae", i.AccessibleName == ": sin datos");
            i.Size = Size.Empty; i.Refresh(); i.Size = new Size(1, 1); Guardar(i, "x"); i.Size = new Size(P(90), P(40)); Guardar(i, "x"); File.Delete(Path.Combine(carpeta, "x.png")); Ver("ni con la ventana minimizada o diminuta", true);
            i.Dispose();

            Fajos f = new Fajos(); suelo.Controls.Add(f); int aviso = -9; f.Elige += delegate(int n) { aviso = n; }; f.Poner(Jugadas(VEINTE)); f.CreateControl();
            f.Elegida = 3; Ver("elegir desde el programa no avisa", aviso == -9 && f.Elegida == 3);
            Tecla(f, Keys.Left); Ver("flecha a la izquierda: la partida anterior", aviso == 4 && f.Elegida == 4); Tecla(f, Keys.Right); Tecla(f, Keys.Right); Ver("a la derecha: la siguiente", aviso == 2); Tecla(f, Keys.Home); Ver("Inicio: la mas vieja que se ve", aviso == 19); Tecla(f, Keys.End); Ver("Fin: la mas nueva", aviso == 0);
            Clic(f, f.Width - P(10), P(80)); Ver("el clic en la ultima barra elige la mas nueva", aviso == 0); Clic(f, P(40), P(80)); Ver("y en la primera, la mas vieja", aviso == 19);
            manchas.Clear(); f.Invalidated += delegate(object o, InvalidateEventArgs e) { manchas.Add(e.InvalidRect); }; f.Poner(Jugadas(VEINTE)); Application.DoEvents(); f.Elegida = -1; f.Poner(null); Ver("sin partidas lo dice", f.AccessibleName == "Sin partidas todavía"); f.Dispose();

            Muestras s = new Muestras(); suelo.Controls.Add(s); s.CreateControl(); int cambios = 0; s.Cambia += delegate { cambios++; }; Tema.ElegirColor("morado");
            Tecla(s, Keys.Right); Ver("la flecha elige el color siguiente", Tema.ColorClave == "azul" && cambios == 1); Clic(s, s.Width - P(10), P(10)); Ver("el clic, el que se pulsa", Tema.ColorClave == "blanco" && cambios == 2 && Tema.ColorWeb == "#f0f0f0"); Tecla(s, Keys.Right); Ver("y del ultimo pasa al primero", Tema.ColorClave == "morado");
            Tema.ElegirColor("verde"); Ver("un color que no existe es el morado", Tema.ColorClave == "morado" && Datos.Texto("color", "") == "morado"); s.Dispose();

            Tabla t = Aplicaciones(500, 200); int tocadas = 0; t.ItemChecked += delegate { tocadas++; }; suelo.Controls.Add(t); t.CreateControl(); Application.DoEvents(); int alCrear = tocadas;
            typeof(Control).GetMethod("RecreateHandle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(t, null); Application.DoEvents(); int alRehacer = tocadas; t.Items[0].Checked = !t.Items[0].Checked; t.Items[0].Checked = !t.Items[0].Checked;
            Ver("al ensenarse no da por tocada ninguna casilla (" + alCrear + ", " + alRehacer + "), y al cambiarlas de verdad si", alCrear == 0 && alRehacer == 0 && tocadas == 2); Rectangle r = t.GetItemRect(0);
            Ver("las filas miden lo pedido (" + r.Height + ")", r.Height == P(38)); int suma = 0; foreach (ColumnHeader c in t.Columns) suma += c.Width; Ver("las columnas llenan el ancho justo, con la barra del lado puesta (" + suma + " de " + t.ClientSize.Width + ")", suma == t.ClientSize.Width && t.ClientSize.Width < t.Width);
            Ver("sin barra de abajo", (Nativo.GetWindowLong(t.Handle, -16) & 0x100000) == 0); bool antes = t.Items[0].Checked;
            ListViewHitTestLocations h1 = t.HitTest(P(20), r.Y + r.Height / 2).Location, h2 = t.HitTest(P(34), r.Y + r.Height / 2).Location; Ver("la casilla pintada es la que responde al raton (" + h1 + ", " + h2 + ")", h1 == ListViewHitTestLocations.StateImage && h2 == ListViewHitTestLocations.StateImage);
            Func<int, int, bool> toca = delegate(int x, int fila)                  // un clic de verdad, y si con el cambia la casilla de esa fila
            {
                bool era = t.Items[fila].Checked; Rectangle z = t.GetItemRect(fila); IntPtr donde = (IntPtr)((z.Y + z.Height / 2) << 16 | x);
                PostMessage(t.Handle, 0x202, IntPtr.Zero, donde); SendMessage(t.Handle, 0x201, (IntPtr)1, donde); Application.DoEvents();
                return t.Items[fila].Checked != era;
            };
            Ver("un clic en la casilla la cambia, y otro la devuelve", toca(P(12), 1) && toca(P(20), 1) && toca(P(28), 2)); Ver("un clic en el nombre o en el resto de la fila no la toca", !toca(P(70), 1) && !toca(P(150), 1) && !toca(P(400), 1) && t.Items[1].Selected);
            t.Items[0].Focused = true; t.Items[0].Selected = true; Tecla(t, Keys.Space); Ver("y la barra espaciadora la cambia", t.Items[0].Checked != antes);
            t.Width = P(300); suma = 0; foreach (ColumnHeader c in t.Columns) suma += c.Width; Ver("al estrecharla encogen todas (" + suma + ")", suma == t.ClientSize.Width); t.Width = P(500); t.Items.Clear(); for (int k = 0; k < 3; k++) t.Items.Add("uno"); Application.DoEvents(); suma = 0; foreach (ColumnHeader c in t.Columns) suma += c.Width; Ver("sin barra vuelve a llenar el ancho", suma == t.ClientSize.Width && t.ClientSize.Width == t.Width && t.Columns[1].Width == P(120)); t.Dispose();

            // los pasos no se borran al pulsar el boton
            Datos.Simular = false;
            try
            {
                foreach (string dice in new string[] { "Abierto.", "No se pudo: hay que reiniciar.", "Listo: hecho." })
                {
                    Hallazgo h = Fallo(Nivel.Grave); string pasos = h.Texto, contesta = dice; h.Arreglo = delegate { return contesta; }; Tarjeta q = new Tarjeta(h); q.Acomodar(P(768)); suelo.Controls.Add(q); q.CreateControl(); Button b = null; Label d = null;
                    foreach (Control c in q.Controls) if (c is Button) b = (Button)c; else if (c.Text == pasos) d = (Label)c;
                    b.PerformClick(); string esperado = dice == "Abierto." ? pasos : dice.StartsWith("Listo") ? dice : dice + "\n\n" + pasos;
                    Ver("tarjeta, tras «" + dice + "»", d.Text == esperado && b.Visible == (h.Hecho == null) && q.BackColor == (h.Hecho == null ? Tema.FondoGrave : Tema.Panel)); if (dice.StartsWith("No")) Guardar(q, "tarjeta-pulsada"); q.Dispose();
                }
            }
            finally { Datos.Simular = true; }

            // de tamano cien veces, y lo mismo escondiendo y ensenando: no se queda nada por el camino.
            Control[] todas = { new Instrumento(), new Curva(), FajosDe(700, VEINTE, 1, -1), new Retrato(), new Marca(), new Muestras(), new Avance(), new Boton("Uno", true), new Interruptor("Uno", "Dos", true), Tema.Casilla("Uno", true), new Desplegable(), new Campo(10, "x"), Partidas(700, 200) };
            foreach (Control c in todas) { c.Dock = DockStyle.None; suelo.Controls.Add(c); c.CreateControl(); }
            ((Curva)todas[1]).Puntos = Serie(150, 41, 78, 61, 60, 77); Action<int> vuelta = delegate(int n) { foreach (Control c in todas) { c.Size = new Size(P(300 + n * 7 % 400), P(40 + n * 11 % 300)); if (c is Instrumento) { ((Instrumento)c).Jugando = n % 2 == 0; ((Instrumento)c).Poner(30 + n, 20, 90 + n, "FPS", "", 60, Lecturas(false)); } using (Sacar(c)) { } c.Visible = n % 5 != 0; } };
            Func<long> privada = delegate { using (Process p = Process.GetCurrentProcess()) return p.PrivateMemorySize64; }; privada();          // la primera vez, .NET se queda 370 KB para la lista de procesos
            Action tanda = delegate { for (int n = 0; n < 40; n++) { vuelta(n); if (n % 10 == 9) Application.DoEvents(); } GC.Collect(); GC.WaitForPendingFinalizers(); };
            tanda(); int g1 = Gdi; long m1 = GC.GetTotalMemory(true), p1 = privada();
            tanda(); tanda(); int g2 = Gdi; long m2 = GC.GetTotalMemory(true), p2 = privada();
            Ver("sin fugas tras cambiar 80 veces de tamano: objetos GDI " + g1 + " -> " + g2 + ", memoria propia " + (m1 >> 10) + " -> " + (m2 >> 10) + " KB, privada " + (p1 >> 20) + " -> " + (p2 >> 20) + " MB", g2 - g1 < 12 && m2 - m1 < 40 << 10 && p2 - p1 < 24 << 20);
            foreach (Control c in todas) c.Dispose();
        }
    }
}
