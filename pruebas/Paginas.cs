using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// prueba.exe paginas (carpeta o -) [escala] [ancho x alto] [color]: abre la ventana de verdad fuera de la vista, la pasa por todas sus
    /// paginas y situaciones (en reposo, jugando, el primer uso, sin partidas, con la cuenta por entrar...) y comprueba en cada una que nada
    /// se sale, se pisa ni queda cortado. Con carpeta, guarda ademas una foto de cada una. No lee el equipo: los datos son de relleno.
    /// </summary>
    static class Paginas
    {
        class Muda : Ventana
        {
            public Muda(Vigilante v) : base(v) { }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }
            protected override void WndProc(ref Message m) { base.WndProc(ref m); Crecer(ref m); }
            protected override void SetBoundsCore(int x, int y, int ancho, int alto, BoundsSpecified que) { Entera(this, x, y, ancho, alto, que); }
        }
        class Asiste : Instalador
        {
            public Asiste(string antes) : base(false, antes) { }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override void WndProc(ref Message m) { base.WndProc(ref m); Crecer(ref m); }
            protected override void SetBoundsCore(int x, int y, int ancho, int alto, BoundsSpecified que) { Entera(this, x, y, ancho, alto, que); }
        }
        class Hojita : Nuevo
        {
            protected override void WndProc(ref Message m) { base.WndProc(ref m); Crecer(ref m); }
            protected override void SetBoundsCore(int x, int y, int ancho, int alto, BoundsSpecified que) { Entera(this, x, y, ancho, alto, que); }
        }
        /// <summary>
        /// Windows Forms recorta las ventanas al tamano de la pantalla, y entonces cada equipo probaria otra cosa (en GitHub es de
        /// 1024x768). Se le pide el tamano a su clase base, que no recorta nada.
        /// </summary>
        static void Entera(Form f, int x, int y, int ancho, int alto, BoundsSpecified que)
        {
            Type t = typeof(Action<int, int, int, int, BoundsSpecified>);
            ((Action<int, int, int, int, BoundsSpecified>)Activator.CreateInstance(t, f, typeof(Control).GetMethod("SetBoundsCore", DENTRO).MethodHandle.GetFunctionPointer()))(x, y, ancho, alto, que);
        }
        /// <summary>Y Windows tampoco deja pasar de ahi si no se le dice otra cosa.</summary>
        static void Crecer(ref Message m) { if (m.Msg == 0x24) { System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 32, 9000); System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 36, 9000); } }

        const BindingFlags DENTRO = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        static string carpeta; static int fallos, miradas; static Ventana w; static Vigilante v;

        static FieldInfo Que(Type t, string n) { FieldInfo f = null; for (; t != null && f == null; t = t.BaseType) f = t.GetField(n, DENTRO); if (f == null) throw new Exception("no hay campo " + n); return f; }
        static T Campo<T>(object o, string n) { return (T)Que(o.GetType(), n).GetValue(o); }
        static void Pon(object o, string n, object x) { Que(o.GetType(), n).SetValue(o, x); }
        static void PonDe(Type t, string n, object x) { Que(t, n).SetValue(null, x); }
        static object Llama(object o, string n, params object[] a)
        {
            for (Type t = o.GetType(); t != null; t = t.BaseType)
                foreach (MethodInfo m in t.GetMethods(DENTRO | BindingFlags.DeclaredOnly)) if (m.Name == n && m.GetParameters().Length == a.Length) return m.Invoke(o, a);
            throw new Exception("no hay metodo " + n);
        }
        static void Mal(string t) { Console.WriteLine("  FALLO  " + t); fallos++; }
        static void Espera(int ms) { Stopwatch t = Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(5); } while (t.ElapsedMilliseconds < ms); }

        public static int Correr(string[] a)
        {
            if (!Datos.Simular) { Console.WriteLine("Hace falta PANAS_SIMULAR=1, y sin permisos de administrador."); return 2; }
            carpeta = a.Length > 1 && a[1] != "-" ? Path.GetFullPath(a[1]) : null;
            Directory.CreateDirectory(Datos.Carpeta); if (carpeta != null) Directory.CreateDirectory(carpeta);
            if (a.Length > 2) Environment.SetEnvironmentVariable("PANAS_ESCALA", a[2].Replace(',', '.'));
            Environment.SetEnvironmentVariable("PANAS_SALA", "ws://127.0.0.1:9");               // nadie escucha ahi: solo para que se vean las paginas de la sala
            Exception mal = null;
            Thread h = new Thread(delegate() { try { Todo(a.Length > 3 ? a[3] : "1000x660", a.Length > 4 ? a[4] : "morado"); } catch (Exception e) { mal = e; } });
            h.SetApartmentState(ApartmentState.STA); h.Start(); h.Join();
            if (mal != null) { Console.WriteLine(mal); fallos++; }
            Console.WriteLine(miradas + " pantallas miradas, " + (fallos == 0 ? "todo bien" : fallos + " fallos"));
            return fallos == 0 ? 0 : 1;
        }

        // ---------------------------------------------------------------- datos de relleno
        static double[] Serie(int n, double media, int semilla)
        {
            Random z = new Random(semilla); double[] x = new double[n]; double y = media;
            for (int i = 0; i < n; i++) { y += (media - y) * .4 + (z.NextDouble() - .5) * media * .25; if (z.NextDouble() < .04) y -= media * .2; x[i] = Math.Round(Math.Max(5, y)); }
            return x;
        }
        static List<Jugada> Jugadas(int n, double media)
        {
            string[] causas = { "un momento pesado del juego", "el portátil baja la velocidad por calor o por falta de energía", "otro programa: Google Chrome", "poca memoria libre", "" };
            List<Jugada> l = new List<Jugada>(); Random z = new Random(5);
            for (int i = 0; i < n; i++)
            {
                Jugada j = new Jugada(); j.Fps = Math.Round(media + (z.NextDouble() - .5) * media * .4); j.Minimo = Math.Round(j.Fps * .7); j.Tirones = z.Next(0, 9); j.Causa = causas[i % 5]; j.Modo = i % 7 == 3 ? "sin" : "con"; j.Abierto = i % 6 != 5;
                j.Fecha = DateTime.Now.AddHours(-3 - i * 9); j.Serie = Serie(150, j.Fps, i); l.Add(j);
            }
            return l;
        }
        static Estado Un(Fase f, double fps)
        {
            Estado e = new Estado(); e.Fase = f; e.Fps = fps; e.Cpu = 71; e.Grafica = 93; e.RamLibreMB = 5220; e.RamTotalMB = 16130;
            e.Serie = fps > 0 ? Serie(90, fps, 3) : new double[0]; e.Media = Vigilante.Promedio(new List<double>(e.Serie)); return e;
        }
        static Hallazgo Uno(Nivel n, string titulo, string detalle, string boton, string hecho, params string[] pasos)
        {
            Hallazgo h = new Hallazgo(); h.Nivel = n; h.Titulo = titulo; h.Detalle = detalle; h.Boton = boton; h.Hecho = hecho; h.Pasos = pasos.Length > 0 ? pasos : null;
            if (boton != null) h.Arreglo = delegate { return "Listo."; };
            return h;
        }

        // ---------------------------------------------------------------- lo que se comprueba en cada pantalla
        static string Nombre(Control c) { return c.GetType().Name + " «" + (c.Text.Length > 40 ? c.Text.Substring(0, 40) + "…" : c.Text) + "»"; }
        static void Repasa(string donde, Control padre)
        {
            List<Control> l = new List<Control>();
            foreach (Control c in padre.Controls) if (c.Visible && c.Width > 0 && c.Height > 0) l.Add(c);
            bool rueda = padre is ScrollableControl && ((ScrollableControl)padre).AutoScroll;
            int borde = padre.ClientSize.Width, bajo = padre.ClientSize.Height;
            if (rueda)                                              // la barra tiene que acabar donde acaba lo que hay
            {
                ScrollableControl p = (ScrollableControl)padre; int fin = 0;
                foreach (Control c in l) fin = Math.Max(fin, c.Bottom - p.AutoScrollPosition.Y);
                if (p.DisplayRectangle.Height > Math.Max(bajo, fin + Tema.P(40)) + 2) Mal(donde + ": sobra sitio al final de " + Nombre(p) + ": " + p.DisplayRectangle.Height + " para " + fin);
                if (p.HorizontalScroll.Visible) Mal(donde + ": hace falta moverse a los lados en " + Nombre(p));
            }
            for (int i = 0; i < l.Count; i++)
            {
                Control c = l[i];
                if (!rueda && (c.Left < 0 || c.Top < 0 || c.Right > borde + 1 || c.Bottom > bajo + 1)) Mal(donde + ": se sale " + Nombre(c) + " " + c.Bounds + " de " + padre.ClientSize);
                for (int j = i + 1; j < l.Count; j++)
                {
                    Rectangle r = Rectangle.Intersect(c.Bounds, l[j].Bounds);
                    if (r.Width > 1 && r.Height > 1) Mal(donde + ": se pisan " + Nombre(c) + " " + c.Bounds + " y " + Nombre(l[j]) + " " + l[j].Bounds);
                }
                Label t = c as Label;
                if (t != null && !(t is LinkLabel) && t.Text != "")
                {
                    bool nuestro = t is Letrero;
                    Size s = nuestro ? Trazo.MedirParrafo(t.Text, t.Font, t.Width) : TextRenderer.MeasureText(t.Text, t.Font, new Size(t.Width, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    int uno = nuestro ? Trazo.Ancho(t.Text, t.Font) : TextRenderer.MeasureText(t.Text, t.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
                    if (t.AutoEllipsis ? uno > t.Width + 2 : s.Height > t.Height + 1 || s.Width > t.Width + 1) Mal(donde + ": cortado " + Nombre(t) + " cabe " + t.Size + " y hace falta " + (t.AutoEllipsis ? uno + " de ancho" : s.ToString()));
                }
                if (c is ButtonBase || c is TextBoxBase || c is ListControl)
                {
                    if (string.IsNullOrEmpty(c.Text) && string.IsNullOrEmpty(c.AccessibleName)) Mal(donde + ": sin nombre para quien no ve la pantalla: " + c.GetType().Name + " " + c.Bounds);
                    if (c is Button && c.Width < c.PreferredSize.Width - 1) Mal(donde + ": no cabe el texto de " + Nombre(c) + " " + c.Width + " de " + c.PreferredSize.Width);
                }
                if (c is ListView && (Nativo.GetWindowLong(c.Handle, -16) & 0x100000) != 0) Mal(donde + ": le ha salido la barra de abajo a " + Nombre(c) + " " + c.Bounds + ", dentro " + c.ClientSize);
                if (!(c is ListView) && !(c is ComboBox)) Repasa(donde, c);
            }
        }
        /// <summary>Con el tabulador se recorre todo en el orden en que se lee: de arriba abajo y de izquierda a derecha, o una columna detras de otra. En una fila de botones, el principal va antes.</summary>
        static void Teclado(string donde, Control padre)
        {
            Control antes = null; Rectangle r = Rectangle.Empty; HashSet<Control> vistos = new HashSet<Control>();
            for (Control c = padre.GetNextControl(null, true); c != null && vistos.Add(c); c = padre.GetNextControl(c, true))
            {
                if (!c.TabStop || !c.CanSelect || !c.Visible || c.Width < 2 || c is Form || c is ScrollableControl) continue;
                Rectangle b = c.RectangleToScreen(c.ClientRectangle); int medio = Tema.P(6);
                for (Control p = c.Parent; p != null && p != padre.Parent; p = p.Parent) b.Intersect(p.RectangleToScreen(p.ClientRectangle));
                if (b.Width < 2 || b.Height < 2) continue;                              // en una lista que se desplaza, mas abajo de lo que se ve
                b = padre.RectangleToClient(b);
                bool primero = antes is Boton && ((Boton)antes).Principal && c is Boton;
                if (antes != null && (b.Bottom <= r.Top + medio && b.Left < r.Right || (!primero && b.Top < r.Bottom - medio && b.Bottom > r.Top + medio && b.Right <= r.Left + medio)))
                    Mal(donde + ": con el tabulador se vuelve atrás, de " + Nombre(antes) + " " + r.Location + " a " + Nombre(c) + " " + b.Location);
                antes = c; r = b;
            }
        }
        static void Mira(string nombre) { Mira(nombre, w); }
        static void Mira(string nombre, Form f)
        {
            Espera(30); miradas++;
            if (f.Width < f.ClientSize.Width || f.Height < f.ClientSize.Height) Mal(nombre + ": Windows la ha recortado a " + f.Size);
            Repasa(nombre, f);
            if (f == w) { Teclado(nombre, Campo<Control>(w, "contenido")); Teclado(nombre + ", el menú", Campo<Control>(w, "lado")); } else Teclado(nombre, f);
            if (carpeta == null) return;
            using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(carpeta, nombre + ".png"), ImageFormat.Png); }
        }

        static void Todo(string tamano, string color)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Console.WriteLine(e.Exception); fallos++; };
            string yo = " " + Instalacion.Usuario;
            Datos.Poner("aceptada" + yo, true); Datos.Poner("avisado", true); Datos.Poner("cuenta anterior" + yo, "Ana"); Datos.Poner("actualizarse", true); Datos.Poner("bajar", true);
            Tema.ElegirColor(color);
            PonDe(typeof(Cuenta), "sesion", "x"); PonDe(typeof(Cuenta), "nombre", "Ana"); PonDe(typeof(Cuenta), "codigo", "A3F-91K");
            File.WriteAllText(Datos.RutaRegistro, Registro(), Encoding.UTF8);
            v = new Vigilante();
            Pon(v, "ahora", Un(Fase.Esperando, 0));
            Hacer(tamano);
            Console.WriteLine("escala " + Tema.Escala.ToString(CultureInfo.InvariantCulture) + ", dentro " + w.ClientSize.Width + "x" + w.ClientSize.Height + ", color " + Tema.ColorClave);

            Panel(); Juego(); Aplicaciones(); Partidas(); Estado1(); Ajustes(); Sala1(); Entrar(); Sueltas(); Asistente();
            Pon(w, "salir", true); w.Dispose();
            SinSala(tamano);
        }
        static void Hacer(string tamano)
        {
            w = new Muda(v); Campo<NotifyIcon>(w, "bandeja").Visible = false; Campo<System.Windows.Forms.Timer>(w, "reloj").Stop();
            string[] t = tamano.Split('x');
            w.StartPosition = FormStartPosition.Manual; w.Location = new Point(-9000, 0); w.ShowInTaskbar = false;
            Size pide = new Size(Tema.P(int.Parse(t[0])), Tema.P(int.Parse(t[1])));
            w.MinimumSize = Size.Empty; w.ClientSize = pide;
            w.Show(); Espera(200);
            if (w.ClientSize != pide) Mal("la ventana de la prueba mide " + w.ClientSize + " y tenia que medir " + pide);
        }
        /// <summary>Como se ve mientras la sala no este publicada: sin su apartado, sin cuenta y sin nombrarla.</summary>
        static void SinSala(string tamano)
        {
            PonDe(typeof(Sala), "servidor", ""); PonDe(typeof(Cuenta), "sesion", ""); PonDe(typeof(Cuenta), "salas", new List<string[]>());
            Hacer(tamano);
            Pon(w, "cuentasEn", DateTime.UtcNow.AddHours(1));
            foreach (string p in new string[] { "Panel", "Juego", "Aplicaciones", "Partidas", "Estado", "Ajustes" })
            {
                w.Ir(p); Espera(p == "Partidas" ? 400 : 60);
                if (p == "Panel") { Pon(v, "ahora", Un(Fase.Partida, 143)); Refresca(); Mira("sinsala-panel-jugando"); Pon(v, "ahora", Un(Fase.Esperando, 0)); Refresca(); }
                Mira("sinsala-" + p.ToLower()); Nombrada("sinsala-" + p.ToLower(), w);
            }
            Pon(w, "salir", true); w.Dispose();
            using (Nuevo n = new Hojita()) { Fuera(n); n.Show(); Mira("sinsala-novedades", n); if ((string)typeof(Sala).GetField("PUBLICADO", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetRawConstantValue() == "") Nombrada("sinsala-novedades", n); n.Close(); }      // con servidor, la hoja habla de ella a proposito
            using (Instalador i = new Asiste(null))
            {
                Abre(i); Mira("sinsala-instalar-1", i); Nombrada("sinsala-instalar-1", i);
                Pon(i, "en", 1); Llama(i, "Ver"); Mira("sinsala-instalar-2", i); Nombrada("sinsala-instalar-2", i);
            }
        }
        /// <summary>Que en ningun sitio se hable de lo que todavia no hay.</summary>
        static void Nombrada(string donde, Control c)
        {
            foreach (string t in new string[] { c.Text, c.AccessibleName, c.AccessibleDescription })
                if (t != null && System.Text.RegularExpressions.Regex.IsMatch(t, @"\bsala\b|cuenta de|tu cuenta|contraseña|m[uú]sica|\bchat\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) Mal(donde + ": nombra la sala: " + t);
            foreach (Control h in c.Controls) if (h.Visible) Nombrada(donde, h);
        }

        // ---------------------------------------------------------------- una por una
        static void Refresca() { Llama(w, "Refrescar"); Espera(20); }
        static void Panel()
        {
            List<KeyValuePair<string, long>> cerradas = Campo<List<KeyValuePair<string, long>>>(v, "cerradas");
            Label prueba = Campo<Label>(w, "prueba"), semana = Campo<Label>(w, "semana");
            Pon(w, "serieVieja", new double[0]);
            w.Ir("Panel"); Espera(250); Refresca();
            Pon(w, "serieVieja", new double[0]); Pon(w, "cuentasEn", DateTime.UtcNow.AddHours(1)); prueba.Text = semana.Text = ""; Refresca(); Mira("panel-vacio");
            foreach (string s in new string[] { "Google Chrome;812", "Discord;430", "Spotify;295", "Steam;240", "Epic Games Launcher;180", "Microsoft Teams;160", "Adobe Creative Cloud Desktop Service Helper;96" })
                cerradas.Add(new KeyValuePair<string, long>(s.Split(';')[0], long.Parse(s.Split(';')[1]) << 20));
            prueba.Text = "Con el programa: 61 FPS de media en 14 partidas. Sin él: 60 en 5. Sin diferencia clara todavía."; semana.Text = "Esta semana: 9 partidas a 62 FPS de media, 3 más que la anterior.";
            Pon(w, "serieVieja", Serie(150, 61, 2)); Refresca(); Llama(Campo<Dictionary<string, Hoja>>(w, "paginas")["Panel"], "Acomodar"); Mira("panel");
            Pon(w, "hayNueva", true); Campo<Boton>(w, "nueva").Text = "Descargar la versión nueva (2.9)"; Llama(Campo<Dictionary<string, Hoja>>(w, "paginas")["Panel"], "Acomodar"); Mira("panel-version-nueva"); Pon(w, "hayNueva", false);
            Pon(v, "ahora", Un(Fase.Cliente, 0)); Pon(w, "cierraLol", true); Refresca(); Mira("panel-cliente"); Pon(w, "cierraLol", false);
            Pon(v, "control", true); Refresca(); Mira("panel-cliente-control"); Pon(v, "control", false);
            Estado e = Un(Fase.Partida, 64); e.Motivo = "otro programa: Google Chrome"; Pon(v, "ahora", e); Refresca(); Mira("panel-jugando-64");
            Pon(v, "ahora", Un(Fase.Partida, 143)); Refresca(); Mira("panel-jugando-143");
            e = Un(Fase.Partida, 1040); Pon(v, "ahora", e); Refresca(); Mira("panel-jugando-1040");
            e = Un(Fase.Partida, 38); e.Limite = 62; e.RamLibreMB = 640; e.Motivo = "el portátil baja la velocidad por calor o por falta de energía"; Pon(v, "ahora", e); Pon(v, "control", true); Refresca(); Mira("panel-jugando-38-control"); Pon(v, "control", false);
            Pon(v, "ahora", Un(Fase.Partida, 0)); Refresca(); Mira("panel-jugando-sin-fps");
            Pon(v, "ahora", Un(Fase.Esperando, 0)); Pon(w, "serieVieja", Serie(150, 143, 2)); Refresca(); Mira("panel-143");
            Pon(w, "primera", true); Refresca(); Mira("panel-primera"); Pon(w, "primera", false); Refresca();
        }
        static void Juego()
        {
            w.Ir("Juego"); Espera(60);
            Tabla l = Campo<Tabla>(w, "juegos"); l.Items.Clear();
            string[][] j = { new string[] { "League of Legends", "Riot Games", "Prioridad total" }, new string[] { "VALORANT", "Riot Games", "" }, new string[] { "Counter-Strike 2", "Steam", "" }, new string[] { "Grand Theft Auto V Enhanced Premium Online Edition con un nombre larguísimo", "Epic Games", "" }, new string[] { "Minecraft Launcher", "Añadido a mano", "" } };
            foreach (string[] x in j) l.Items.Add(new ListViewItem(x)).Name = x[0];
            Mira("juego"); l.Items[2].Selected = true; Espera(20); Mira("juego-elegido");
        }
        static void Aplicaciones()
        {
            Label resumen = Campo<Label>(w, "resumenApps");
            Action llena = delegate
            {
                Tabla l = Campo<Tabla>(w, "instaladas"), s = Campo<Tabla>(w, "sistema"); Pon(w, "cargando", true); l.Items.Clear(); s.Items.Clear();
                for (int i = 0; i < 40; i++) { ListViewItem x = new ListViewItem(new string[] { i % 9 == 4 ? "Microsoft Visual C++ 2015-2022 Redistributable (x64) con el nombre muy largo" : "Aplicación " + (i + 1), i % 3 == 0 ? "Navegador" : i % 3 == 1 ? "Mensajes y llamadas" : "Programa", i < 6 ? "Abierta, " + (900 - i * 120) + " MB" : "" }); x.Tag = i % 4 != 1; x.Checked = i % 4 != 1; l.Items.Add(x); }
                for (int i = 0; i < 30; i++) s.Items.Add(new ListViewItem(new string[] { "Servicio " + i, i % 2 == 0 ? "La abre Windows con cada juego: solo se frena" : "Parte de Windows" }));
                Pon(w, "cargando", false); Campo<Pestana>(w, "verInstaladas").Text = "Instaladas (40)"; Campo<Pestana>(w, "verSistema").Text = "Del sistema (30)";
                resumen.Text = "Esta es la lista para League of Legends. Marcada: se cierra al abrir el cliente de LoL, y en la partida solo se frena. Desmarca las que quieras conservar. Las del sistema nunca se cierran; algunas solo ceden el paso durante la partida. LoL, Vanguard y los controladores no se cierran ni se frenan.";
                Campo<Dictionary<string, Hoja>>(w, "paginas")["Aplicaciones"].Acomodar();
            };
            w.Ir("Aplicaciones"); Espera(60); llena(); Mira("aplicaciones");
            Campo<Pestana>(w, "verSistema").PerformClick(); Mira("aplicaciones-sistema"); Campo<Pestana>(w, "verInstaladas").PerformClick();
            Pon(w, "primera", true); Campo<Boton>(w, "empezar").Visible = Campo<Label>(w, "piePrimera").Visible = true; Campo<Dictionary<string, Hoja>>(w, "paginas")["Aplicaciones"].Acomodar(); Mira("aplicaciones-primera");
            Pon(w, "primera", false); Campo<Boton>(w, "empezar").Visible = Campo<Label>(w, "piePrimera").Visible = false; Campo<Dictionary<string, Hoja>>(w, "paginas")["Aplicaciones"].Acomodar();
        }
        static void Partidas()
        {
            w.Ir("Partidas"); Espera(400);
            Llama(w, "PonerPartidas", new List<Jugada>()); Mira("partidas-ninguna");
            Llama(w, "PonerPartidas", Jugadas(1, 61)); Mira("partidas-una");
            Llama(w, "PonerPartidas", Jugadas(20, 61)); Mira("partidas");
            Llama(w, "PonerPartidas", Jugadas(60, 187)); Llama(w, "VerPartida", 14); Mira("partidas-187");
        }
        static void Estado1()
        {
            w.Ir("Estado"); Mira("estado");
            Type vista = typeof(Ventana).GetNestedType("Vista", DENTRO);
            Pon(w, "vista", Enum.Parse(vista, "Buscando")); Campo<Label>(w, "veredicto").Text = "Buscando la causa"; Campo<Label>(w, "progreso").Text = "Revisando: el disco…"; Campo<Avance>(w, "avance").Valor = 45;
            Campo<Dictionary<string, Hoja>>(w, "paginas")["Estado"].Acomodar(); Mira("estado-buscando");
            Diagnostico d = new Diagnostico(delegate { });
            d.Lista.Add(Uno(Nivel.Grave, "El portátil baja la velocidad por calor", "En las últimas tres partidas el procesador trabajó al 62 % de su velocidad. Con el equipo caliente se pierden hasta 20 FPS.", null, null, "Apoya el portátil en una superficie dura, nunca en la cama.", "Limpia las rejillas de ventilación con aire.", "Si sigue igual, hay que cambiar la pasta térmica: lo hace cualquier técnico."));
            d.Lista.Add(Uno(Nivel.Aviso, "El inicio rápido está activado", "Tras varios días sin reiniciar, Windows arrastra lo que tenía abierto.", "Quitar el inicio rápido", null));
            d.Lista.Add(Uno(Nivel.Aviso, "Archivos temporales: 6,2 GB", "Se pueden borrar sin perder nada.", "Borrar los temporales", "Se borraron 6,2 GB de archivos temporales."));
            d.Lista.Add(Uno(Nivel.Bien, "El disco responde bien", "Lee en 0,4 ms de media.", null, null));
            Llama(w, "Ensenar", d, "PANAS 2.8\nprueba de código\n" + new string('x', 900), null, false); Mira("estado-hecho");
            Llama(w, "Ensenar", new Diagnostico(delegate { }), "PANAS 2.8", "Se cortó la conexión con el servicio de Windows que da las medidas.", false); Mira("estado-fallo");
            Pon(w, "vista", Enum.Parse(vista, "Hecho")); d.Lista.RemoveAll(delegate(Hallazgo x) { return x.Nivel != Nivel.Bien; }); while (Campo<FlowLayoutPanel>(w, "tarjetas").Controls.Count > 0) Campo<FlowLayoutPanel>(w, "tarjetas").Controls[0].Dispose();
            Llama(w, "Ensenar", d, "PANAS 2.8", null, false); Mira("estado-limpio");
        }
        static string Registro()
        {
            StringBuilder s = new StringBuilder(); string ayer = DateTime.Now.AddDays(-1).ToString("dd'/'MM"), hoy = DateTime.Now.ToString("dd'/'MM");
            s.Append(ayer + " 21:04:11  Panas crew game boost 2.8 empieza.\r\n" + ayer + " 21:10:02  EMPIEZA PARTIDA de League of Legends.\r\n" + ayer + " 21:10:05  Frenados: Google Chrome, Discord, Spotify.\r\n" + ayer + " 21:44:30  Terminó la partida: 61 FPS de media, 41 de mínimo.\r\n");
            for (int i = 0; i < 12; i++) s.Append(hoy + " 0" + (i % 9) + ":1" + (i % 6) + ":00  El programa apuntó algo en su registro, con una frase algo más larga de lo normal (" + i + ").\r\n");
            return s.ToString();
        }
        static void Ajustes()
        {
            w.Ir("Ajustes"); Espera(60); Mira("ajustes");
            foreach (Interruptor i in Campo<List<Interruptor>>(Campo<Columna>(w, "columna"), "filas")) i.Tag = true;
            Pon(w, "hayGraficos", true); Campo<Label>(w, "deQuien").Text = "Gráficos de Teamfight Tactics"; Campo<Dictionary<string, Hoja>>(w, "paginas")["Ajustes"].Acomodar(); Mira("ajustes-todo");
            Columna c = Campo<Columna>(w, "columna"); c.AutoScrollPosition = new Point(0, 9999); Mira("ajustes-abajo"); c.AutoScrollPosition = Point.Empty;
        }
        /// <summary>Cada una, «nombre» o «nombre: quien, quien». Como si lo acabara de contestar el servidor.</summary>
        static void Salas(params string[] n)
        {
            List<string[]> l = new List<string[]>();
            foreach (string s in n) { string[] q = s.Split(new string[] { ": " }, 2, StringSplitOptions.None); l.Add(new string[] { "id" + q[0], q[0], q.Length > 1 ? q[1].Replace(", ", "\n") : "" }); }
            PonDe(typeof(Cuenta), "salas", l); Llama(w, "SegunCuenta"); Llama(w, "MirarSalas", false);
        }
        /// <summary>Desde este equipo se esta hablando en esa sala, o en ninguna.</summary>
        static void En(string s) { PonDe(typeof(Sala), "donde", s == null ? "" : "id" + s); }
        static void Sala1()
        {
            // Aqui no hay servidor: se hace como que ya se le esta preguntando, para que nadie mas cambie lo que se ensena.
            while ((int)Que(typeof(Cuenta), "latiendo").GetValue(null) == 1) Espera(20);
            PonDe(typeof(Cuenta), "latiendo", 1);
            w.Ir("Sala de voz"); PonDe(typeof(Cuenta), "callado", true); Salas(); Mira("sala-ninguna"); Salas("Los panas: Beto", "Torneo & amigos"); Mira("sala-sin-conexion");
            PonDe(typeof(Cuenta), "callado", false); Salas(); Mira("sala-todavia-ninguna"); Salas("Los panas"); Mira("sala-una");
            Control tarjeta = Campo<List<TarjetaSala>>(w, "salas")[0];
            Salas("Los panas: Beto, Carla"); Mira("sala-con-gente");
            if (Campo<List<TarjetaSala>>(w, "salas")[0] != tarjeta) Mal("al entrar alguien se rehace la tarjeta de la sala, con el boton que se esta pulsando");
            if (tarjeta.Text != "Los panas: Beto, Carla" || Campo<Dictionary<string, Opcion>>(w, "menu")["Sala de voz"].Gente != 2) Mal("no se dice quien hay en la sala: " + tarjeta.Text);
            En("Los panas"); Salas("Los panas: Beto, Carla", "Torneo & amigos: Dani"); Mira("sala-dentro");
            if (Campo<List<TarjetaSala>>(w, "salas")[0].Text != "Los panas: Tú, Beto, Carla") Mal("estando dentro no se dice: " + Campo<List<TarjetaSala>>(w, "salas")[0].Text);
            En(null);
            PonDe(typeof(Cuenta), "admin", true); PonDe(typeof(Cuenta), "avisos", 2); PonDe(typeof(Cuenta), "nombre", "Un nombre de veinticuatro");
            Salas("Los panas", "Partidas de los viernes por la noche: Beto, Carla, Un nombre de veinticuatro, Otro nombre de veinticinc, WWWWWWWWWWWWWWWWWWWWWWWW, Dani, Eva, Félix, Gala, Hugo", "Música y nada más: Un nombre de veinticuatro", "Torneo & amigos", "Una sala con el nombre más largo posible: WWWWWWWWWWWWWWWWWWWWWWWW, WWWWWWWWWWWWWWWWWWWWWWWW, WWWWWWWWWWWWWWWWWWWWWWWW, WWWWWWWWWWWWWWWWWWWWWWWW, WWWWWWWWWWWWWWWWWWWWWWWW"); Llama(w, "DiceSala", "No se pudo abrir la sala: no hay conexión con el servidor. Hay que revisar internet y probar otra vez."); Llama(w, "DiceSalas", "Hay una ventana de la sala que no se cierra. Hay que cerrarla y probar otra vez."); Mira("sala-varias");
            Llama(w, "DiceSala", ""); Llama(w, "DiceSalas", "");
            Salas("1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12: Beto"); Mira("sala-doce"); w.Ir("Ajustes"); Mira("ajustes-administrador"); w.Ir("Panel");
            PonDe(typeof(Cuenta), "admin", false); PonDe(typeof(Cuenta), "avisos", 0); PonDe(typeof(Cuenta), "nombre", "Ana"); Salas("Los panas");
        }
        static void Entrar()
        {
            PonDe(typeof(Cuenta), "sesion", ""); Llama(w, "SegunCuenta"); Espera(40);
            Acceso x = Campo<Acceso>(w, "acceso"); Type paso = typeof(Acceso).GetNestedType("Paso", DENTRO);
            foreach (string p in new string[] { "Crear", "Entrar", "Olvido", "Bloqueada" }) { Llama(x, "Poner", Enum.Parse(paso, p)); Mira("acceso-" + p.ToLower()); }
            Llama(x, "Poner", Enum.Parse(paso, "Crear"));
            Llama(x, "Decir", "Ya hay una cuenta con ese nombre. Para usarla, pulsa «Entrar con una cuenta que ya existe»; si es de otra persona, cambia el nombre o la contraseña.", false); Mira("acceso-crear-mal");
            PonDe(typeof(Cuenta), "sesion", "x"); Llama(w, "SegunCuenta");
        }
        static void Sueltas()
        {
            File.WriteAllText(Path.Combine(Datos.Carpeta, "codigo.txt"), "[GRAVE] El PC se apagó de golpe mientras dormía 7 veces en 2 semanas");
            using (Nuevo n = new Hojita()) { Fuera(n); n.Show(w); Mira("novedades", n); n.Close(); }
            using (Form f = Cuadro.Hacer(null, "Quitado. Todo quedó como antes.", "Aceptar", null)) { Fuera(f); f.Show(); Mira("cuadro", f); }
            using (Form f = Cuadro.Hacer(null, "Windows y tus juegos vuelven a como estaban y se quita " + Datos.NOMBRE + ". ¿Seguro?", "Desinstalar", "Cancelar")) { Fuera(f); f.Show(); Mira("cuadro-pregunta", f); }
            using (Form f = Cuadro.Hacer(null, string.Join("\n", new string[60]).Replace("\n", "Una línea de un aviso larguísimo que no cabe entero en la pantalla y hay que poder bajar.\n"), "Aceptar", "Cancelar")) { Fuera(f); f.Show(); Mira("cuadro-largo", f); }
        }
        static void Fuera(Form f) { f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-9000, 0); f.ShowInTaskbar = false; GC.KeepAlive(f.Handle); }
        /// <summary>El asistente, con su tamano entero: con Location o ClientSize, WinForms lo recorta al de la pantalla.</summary>
        static void Abre(Instalador i) { i.ShowInTaskbar = false; SetWindowPos(i.Handle, IntPtr.Zero, -9000, 0, 0, 0, 0x15); i.Show(); }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int w, int alto, uint que);

        /// <summary>El asistente, paso a paso y con lo que puede salir mal. No instala nada: solo se mira.</summary>
        static void Asistente()
        {
            using (Instalador i = new Asiste(null))
            {
                Abre(i); Mira("instalar-1-bienvenida", i);
                Action<int> va = delegate(int n) { Pon(i, "en", n); Llama(i, "Ver"); };
                va(1); Mira("instalar-2-permisos", i); Campo<CheckBox>(i, "acepto").Checked = true; Pon(i, "sinPermiso", true); va(1); Mira("instalar-2-permisos-no", i);
                va(2); Mira("instalar-3-carpeta", i); Campo<TextBox>(i, "carpeta").Text = "Juegos sin disco"; Mira("instalar-3-carpeta-mal", i);
                va(3); Campo<Avance>(i, "barra").Valor = 60; Campo<Label>(i, "paso").Text = "Creando los accesos directos…"; va(3); Mira("instalar-4-copia", i);
                Llama(i, "Fin", new object[] { null }); Mira("instalar-5-final", i);
                Llama(i, "Fin", new IOException("x", unchecked((int)0x80070020))); Mira("instalar-5-fallo", i);
            }
            string sitio = Path.Combine(Datos.Carpeta, "asistente"); Directory.CreateDirectory(sitio);
            File.WriteAllBytes(Path.Combine(sitio, Instalacion.EXE), Actualizar.Falso("1.5", "return 0;"));
            using (Instalador i = new Asiste(sitio)) { Abre(i); Mira("instalar-actualiza", i); }
            File.WriteAllBytes(Path.Combine(sitio, Instalacion.EXE), Actualizar.Falso("99.10", "return 0;"));
            using (Instalador i = new Asiste(sitio)) { Abre(i); Mira("instalar-ya-hay-otra", i); }
        }
    }
}
