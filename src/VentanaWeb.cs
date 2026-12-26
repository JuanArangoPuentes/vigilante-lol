using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// La ventana de la sala, la de la musica o la de la administracion. Va en un proceso aparte, sin los permisos altos del
    /// programa. Cerrarla con la X no corta nada: si se esta en una sala o suena musica, se esconde y todo sigue; con un video de
    /// YouTube se queda en la barra de tareas, que su reproductor no puede sonar escondido del todo. Se sale con «Salir» o desde el
    /// icono junto al reloj. Si el equipo no tiene el navegador integrado se abre una ventana de Edge, y ahi
    /// cerrar si es salir.
    /// </summary>
    sealed class VentanaWeb : Form
    {
        public const string SALA = "Sala de Panas crew", MUSICA = "Música de Panas crew", PANEL = "Administración de Panas crew";          // los mismos titulos que pone la pagina
        /// <summary>Lo que el programa le pide a una de estas ventanas: 1, que se vea; 2, que se cierre de verdad.</summary>
        public static readonly uint AVISO = Nativo.RegisterWindowMessage("PanasCrewGameBoost.VentanaWeb");
        public const int VERSE = 1, IRSE = 2;

        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int como);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr como);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out MARCO m);
        [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out MARCO m);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int que, out MARCO m, int largo);
        [StructLayout(LayoutKind.Sequential)] struct MARCO { public int Izquierda, Arriba, Derecha, Abajo; }

        /// <summary>Solo se abre la pagina que sirve el programa en este mismo equipo.</summary>
        public static bool Vale(string url) { return Regex.IsMatch(url, @"^http://127\.0\.0\.1:\d{2,5}/[0-9a-f]{32}/(#musica|#admin)?$"); }

        public static int Correr(string url)
        {
            if (!Vale(url)) return 1;
            PorPantalla();
            Turno(YO, true);                                            // cuanto antes: abrirse es lo que mas le cuesta
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object o, System.Threading.ThreadExceptionEventArgs e) { Datos.Anotar("Error en la ventana de la sala: " + e.Exception); };
            if (Integrado.Motor == null) return PorEdge(url) ? 0 : 1;
            Application.Run(new VentanaWeb(url));
            return 0;
        }
        /// <summary>
        /// La ventana se ajusta a la escala de cada pantalla. Se ve nitida en todas y, ademas, hace falta: cuando un programa que no
        /// declara su escala comparte la pantalla con el navegador integrado, Windows le deja a este una marca (HIGHDPIAWARE) y desde
        /// entonces solo se abre para quien va asi. A los demas les contesta que «no esta en el estado correcto».
        /// </summary>
        static void PorPantalla()
        {
            try { if (SetThreadDpiAwarenessContext(new IntPtr(-4)) == IntPtr.Zero) SetThreadDpiAwarenessContext(new IntPtr(-3)); }
            catch (EntryPointNotFoundException) { }                     // Windows viejo
        }
        static bool PorEdge(string url)
        {
            string edge = Sala.Edge;
            if (edge == null) { Cuadro.Decir(null, "La sala necesita Microsoft Edge y no aparece en este equipo."); return false; }
            Process.Start(edge, "--app=\"" + url + "\" --user-data-dir=\"" + Path.Combine(Sala.Carpeta, "edge") + "\" --window-size=1040,720" + Sala.LIGERO).Dispose();
            return true;
        }

        readonly string url, sitio;
        readonly Label espera = new Label();
        readonly Timer limite = new Timer(), olvido = new Timer(), adios = new Timer(), turno = new Timer(), mira = new Timer();
        Integrado web;
        string viva = "";                                               // lo que se cortaria al cerrar: «sala», «musica» o nada
        bool cierra, lista, apurado, entera, antesGrande;
        bool abre;                                                      // hay algo que tiene que sonar y todavia no ha podido empezar
        bool tapada;                                                    // tiene encima otra que no deja ver nada de ella
        bool sola;                                                      // el programa ya no esta: ni el icono junto al reloj, para volver a ella
        bool video, dejada;                                             // si esta puesto el reproductor de YouTube, y si se ha cerrado con la X sin dejar lo que suena
        int caidas, corre;                                              // cuantas veces se ha caido, y hasta cuando va entera a la par del juego: 0 si ya no

        VentanaWeb(string url)
        {
            this.url = url;
            string que = url.EndsWith("#musica") ? "musica" : url.EndsWith("#admin") ? "admin" : "sala";
            sitio = Path.Combine(Sala.Carpeta, "ventana de " + que + ".txt");
            Tema.Medir();
            AutoScaleMode = AutoScaleMode.None;
            Text = que == "musica" ? MUSICA : que == "admin" ? PANEL : SALA;
            BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(10.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { Icon = SystemIcons.Application; }
            Tema.Barra(this);
            Colocar();
            espera.Text = "Abriendo…"; espera.ForeColor = Tema.Tenue; espera.TextAlign = ContentAlignment.MiddleCenter; espera.Dock = DockStyle.Fill;
            Controls.Add(espera);
            // Si el navegador integrado no contesta, mejor una ventana de Edge que ninguna. Si ha arrancado y solo va lento, porque el
            // equipo es viejo o un juego llena el procesador, se le espera otro tanto: abrir Edge ademas iria todavia peor.
            limite.Interval = 20000; limite.Tick += delegate
            {
                if (!lista && !apurado && Cuelgan().Count > 1) { apurado = true; Correr(25000); return; }
                limite.Stop(); if (!lista) Rendirse("el navegador integrado no contesta");
            };
            adios.Interval = 900; adios.Tick += delegate { adios.Stop(); Fuera(); };
            olvido.Interval = 600000; olvido.Tick += delegate { olvido.Stop(); if (viva == "" && (!Visible || dejada)) Irse(); };
            turno.Tick += delegate { Turno(); };
            mira.Interval = 1500; mira.Tick += delegate { Mirar(); };
            if (Antes != null) Antes(this);
        }
        /// <summary>En las pruebas, para ponerla fuera de la pantalla y que no le quite el teclado a nadie.</summary>
        internal static Action<Form> Antes = null;
        /// <summary>Y para que el navegador lleve ademas un microfono de mentira.</summary>
        internal static string Extra = "";
        protected override bool ShowWithoutActivation { get { return Antes != null; } }

        // ---------------------------------------------------------------- donde se deja
        void Colocar()
        {
            Rectangle z = Screen.FromPoint(MousePosition).WorkingArea;
            MinimumSize = new Size(Math.Min(Tema.P(480), z.Width), Math.Min(Tema.P(420), z.Height));
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(Math.Min(Tema.P(1040), z.Width), Math.Min(Tema.P(720), z.Height));
            try
            {
                int[] n = Array.ConvertAll(File.ReadAllText(sitio).Split(' '), int.Parse);
                Rectangle r = new Rectangle(n[0], n[1], n[2], n[3]);
                Rectangle donde = Screen.FromRectangle(r).WorkingArea, dentro = Rectangle.Intersect(donde, r);
                if (r.Width < MinimumSize.Width || r.Height < MinimumSize.Height || dentro.Width < Tema.P(200) || dentro.Height < Tema.P(200) || r.Top < donde.Top - Tema.P(8)) return;          // ya no esta esa pantalla
                StartPosition = FormStartPosition.Manual; Bounds = r;
                if (n[4] == 1) WindowState = FormWindowState.Maximized;
            }
            catch (Exception) { }                                       // la primera vez
        }
        void Apuntar()
        {
            if (entera) return;
            Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            try { File.WriteAllText(sitio, r.X + " " + r.Y + " " + r.Width + " " + r.Height + " " + (WindowState == FormWindowState.Maximized ? 1 : 0)); } catch (Exception) { }
        }

        // ---------------------------------------------------------------- la pagina
        protected override void OnShown(EventArgs e) { base.OnShown(e); Empezar(); }

        void Empezar()
        {
            lista = apurado = false; limite.Start(); Correr(25000);        // algo mas que el limite: sin turno tampoco se enteraria de que ha pasado
            try
            {
                string perfil = Path.Combine(Sala.Carpeta, "ventana");
                Directory.CreateDirectory(perfil);
                web = new Integrado(Handle, url);
                web.Lista = delegate { lista = true; limite.Stop(); Correr(20000); web.Medir(ClientSize); mira.Start(); Verla(); if (SeVe && ActiveForm == this) web.Foco(); espera.Visible = false; };
                web.Mal = delegate(string que) { Luego(delegate { Rendirse(que); }); };
                web.Dice = delegate(string t) { Luego(delegate { Oir(t); }); };
                web.Cerrarse = delegate { Luego(Fuera); };
                web.Agrandar = delegate { Luego(Agrandar); };
                web.Enlace = Abrir;
                web.Caido = delegate(bool entero) { Luego(delegate { Levantar(entero); }); };
                web.Crear(perfil, Sala.LIGERO + Extra);
            }
            catch (Exception e) { Rendirse(e.Message); }
        }
        /// <summary>Cuando acabe de avisar: cerrar el navegador mientras esta hablando lo deja a medias.</summary>
        void Luego(MethodInvoker que) { if (IsHandleCreated && !IsDisposed) BeginInvoke(que); }

        void Rendirse(string porque)
        {
            Datos.Anotar("No se pudo usar el navegador integrado: " + porque);
            limite.Stop();
            if (!PorEdge(url)) { Fuera(); return; }
            Hide(); Fuera();
        }
        /// <summary>Se ha caido la pagina, o el navegador entero. Vuelve a entrar sola en la sala; si no hay manera, se cierra.</summary>
        void Levantar(bool entero)
        {
            if (cierra) return;
            if (++caidas > 5) { Fuera(); return; }
            if (!entero) { web.Recargar(); return; }
            web.Dispose(); espera.Visible = true;
            Empezar();
        }
        /// <summary>Un enlace del chat se abre en el navegador de la persona, y solo si es una pagina web.</summary>
        static void Abrir(string u)
        {
            Uri d;
            if (Uri.TryCreate(u, UriKind.Absolute, out d) && (d.Scheme == "http" || d.Scheme == "https")) try { Process.Start(d.AbsoluteUri).Dispose(); } catch (Exception) { }
        }

        /// <summary>Lo que cuenta la pagina: que se cortaria al cerrar, o que hay algo que la persona tiene que ver.</summary>
        void Oir(string t)
        {
            if (t == "ensena") { Asomar(); return; }
            if (t == "hola") { web.Decir("proceso " + web.Proceso); return; }      // para no ofrecerle a la persona su propio sonido
            if (!t.StartsWith("vive")) return;
            bool habia = video;
            List<string> o = new List<string>(t.Split(' '));           // vive, que, si hay un video, si algo esta arrancando y si falta el programa
            viva = o.Count > 1 ? o[1] : ""; video = o.Contains("video"); abre = o.Contains("abre"); sola = o.Contains("sola");
            Verla();
            if (dejada && video != habia && !sola) Apartar();
            olvido.Stop();
            if (viva == "" && (!Visible || dejada)) olvido.Start();     // cerrada y sin nada que oir: al rato, fuera
            if (viva != "") { corre = 0; Turno(); } else Correr(5000);
        }

        /// <summary>
        /// Con el procesador lleno, un juego (que en partida va un escalon por encima de lo normal) deja sin turno a lo demas: la
        /// ventana no se abriria nunca y la voz saldria a trozos. Mientras se abre va entera a la par del juego, y despues, si se esta
        /// en una sala o suena musica, solo el sonido: es muy poco trabajo, pero tiene que hacerse a su hora. Al acabar sigue asi unos
        /// segundos: le queda despedirse de los demas y, casi siempre, cerrarse. El navegador cambia lo suyo cuando le parece, asi que
        /// se repasa.
        /// </summary>
        void Turno()
        {
            bool corriendo = corre != 0 && unchecked(corre - Environment.TickCount) > 0, si = corriendo || viva != "";
            turno.Interval = corriendo ? 250 : 5000; turno.Enabled = si;
            List<int> l = corriendo ? Cuelgan() : web.Procesos; l.Add(YO);
            foreach (int pid in l) Turno(pid, si);
        }
        void Correr(int ms) { corre = unchecked(Environment.TickCount + ms) | 1; Turno(); }
        internal static void Turno(int pid, bool si)
        {
            const uint NORMAL = 0x20, SOBRE_NORMAL = 0x8000;
            IntPtr h = Nativo.OpenProcess(Nativo.AJUSTAR | Nativo.CONSULTAR, false, pid);
            if (h == IntPtr.Zero) return;
            uint va = Nativo.GetPriorityClass(h);
            if (si ? va != SOBRE_NORMAL : va == SOBRE_NORMAL) Nativo.SetPriorityClass(h, si ? SOBRE_NORMAL : NORMAL);
            Nativo.CloseHandle(h);
        }

        static readonly int YO = Process.GetCurrentProcess().Id;
        /// <summary>El navegador de esta ventana y lo que el abre. Mientras se abre todavia no se le puede preguntar.</summary>
        static List<int> Cuelgan()
        {
            List<Proc> foto = Foto.Tomar(), l = foto.FindAll(delegate(Proc p) { return p.Pid == YO; });
            foto = foto.FindAll(delegate(Proc p) { return p.Nombre == "msedgewebview2"; });
            for (int i = 0; i < l.Count; i++) { Proc padre = l[i]; l.AddRange(foto.FindAll(delegate(Proc p) { return p.Padre == padre.Pid && p.Creado >= padre.Creado; })); }
            return l.ConvertAll(delegate(Proc p) { return p.Pid; });
        }

        // ---------------------------------------------------------------- verse, esconderse y cerrarse
        bool SeVe { get { return Visible && WindowState != FormWindowState.Minimized; } }
        void Mostrar()
        {
            olvido.Stop(); dejada = false;
            Show();
            if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9);      // como estaba: puede ser maximizada
            if (Antes == null) Activate();
        }
        /// <summary>Vuelve a la barra de tareas sin ponerse delante de nada: puede haber un juego.</summary>
        void Asomar() { if (!Visible) ShowWindow(Handle, 7); }
        void Esconder() { Apuntar(); dejada = true; Apartar(); web.Decir("oculta"); }
        /// <summary>Se quita de en medio. Con un video de YouTube, a la barra de tareas: sus normas no dejan que suene escondido del todo.</summary>
        void Apartar()
        {
            if (!video) Hide();
            else if (Visible) WindowState = FormWindowState.Minimized;
            else ShowWindow(Handle, 7);                                 // estaba escondida: aparece en la barra, sin ponerse delante de nada
        }
        /// <summary>La pagina sale de la sala, avisa a los demas y se cierra ella. Si no contesta, se cierra igual.</summary>
        void Irse()
        {
            if (cierra) return;
            if (!lista) { Fuera(); return; }
            web.Decir("adios"); adios.Start(); Correr(5000);
        }
        void Fuera() { cierra = true; Close(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!cierra && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (viva != "" && !sola) Esconder(); else Irse();
                return;
            }
            Apuntar();
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { base.OnFormClosed(e); if (web != null) web.Dispose(); }

        void Agrandar() { Agrandar(web.Entera); }
        void Agrandar(bool si)
        {
            if (entera == si) return;
            if (si) { antesGrande = WindowState == FormWindowState.Maximized; Apuntar(); }
            entera = si;
            SuspendLayout();
            if (si && antesGrande) WindowState = FormWindowState.Normal;           // si no, se quedaria con el hueco de la barra de tareas
            FormBorderStyle = si ? FormBorderStyle.None : FormBorderStyle.Sizable;
            WindowState = si || antesGrande ? FormWindowState.Maximized : FormWindowState.Normal;
            ResumeLayout(true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)AVISO && AVISO != 0) { if (m.WParam.ToInt32() == VERSE) Mostrar(); else if (m.WParam.ToInt32() == IRSE) Irse(); return; }
            if (m.Msg == 0x02E0 && WindowState == FormWindowState.Normal)          // WM_DPICHANGED: ha pasado a una pantalla con otra escala, y Windows dice que tamaño le toca
            {
                MARCO r = (MARCO)Marshal.PtrToStructure(m.LParam, typeof(MARCO));
                SetBounds(r.Izquierda, r.Arriba, r.Derecha - r.Izquierda, r.Abajo - r.Arriba);
            }
            base.WndProc(ref m);
            if (m.Msg == 0x0003 && web != null) web.Movida();                      // WM_MOVE
        }
        void Al() { if (SeVe) dejada = false; if (web == null || !lista) return; if (SeVe) web.Medir(ClientSize); Verla(); }
        /// <summary>
        /// Escondida se le dice al navegador, para que no gaste en pintar. Pero lo primero que suena en una pagina no lo carga mientras no
        /// se vea: si alguien pone musica con la ventana quitada de en medio, hasta que arranque se le dice que se ve.
        /// </summary>
        void Verla() { web.Ver(SeVe && !tapada || abre); }
        void Mirar()
        {
            bool era = tapada; tapada = SeVe && Tapada();
            if (tapada == era || web == null || !lista) return;
            mira.Interval = tapada ? 400 : 1500; Verla();
        }
        /// <summary>
        /// Con un juego a pantalla completa delante no se ve nada de esta ventana, y pintar un video para nadie le quitaria grafica al
        /// juego. Solo se mira que ventanas hay por encima y que sitio ocupan. No cuentan las que pueden dejar ver lo de debajo, que es
        /// como son los rotulos que otros programas ponen sobre toda la pantalla.
        /// </summary>
        bool Tapada()
        {
            IntPtr yo = Handle;
            MARCO mio; int oculta;
            if (Nativo.DwmGetWindowAttribute(yo, 14, out oculta, 4) == 0 && oculta != 0) return true;          // esta en otro escritorio
            if (DwmGetWindowAttribute(yo, 9, out mio, 16) != 0) return false;                                  // lo que se ve, sin el borde invisible
            // Lo que asoma en cada pantalla: puede estar entre dos, y el juego tapar solo una.
            Rectangle toda = Rectangle.FromLTRB(mio.Izquierda, mio.Arriba, mio.Derecha, mio.Abajo);
            List<Rectangle> quedan = new List<Rectangle>();
            foreach (Screen s in Screen.AllScreens) { Rectangle r = Rectangle.Intersect(s.Bounds, toda); if (r.Width > 0 && r.Height > 0) quedan.Add(r); }
            if (quedan.Count == 0) quedan.Add(toda);
            Nativo.EnumWindows(delegate(IntPtr h, IntPtr nada)          // de la de arriba a la de abajo
            {
                MARCO m, forma;
                if (h == yo) return false;
                if (!Nativo.IsWindowVisible(h) || (Nativo.GetWindowLong(h, -20) & (0x20 | 0x80000 | 0x200000)) != 0 || !GetWindowRect(h, out m)) return true;
                Rectangle otra = Rectangle.FromLTRB(m.Izquierda, m.Arriba, m.Derecha, m.Abajo);
                if (!quedan.Exists(otra.Contains) || Nativo.DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0 || GetWindowRgnBox(h, out forma) != 0) return true;
                quedan.RemoveAll(otra.Contains);
                return quedan.Count > 0;
            }, IntPtr.Zero);
            return quedan.Count == 0;
        }
        protected override void OnClientSizeChanged(EventArgs e) { base.OnClientSizeChanged(e); Al(); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); Al(); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (web == null || !lista) return; Mirar(); web.Foco(); }
        protected override void Dispose(bool d) { if (d) { limite.Dispose(); olvido.Dispose(); adios.Dispose(); turno.Dispose(); mira.Dispose(); if (web != null) web.Dispose(); } base.Dispose(d); }
    }
}
