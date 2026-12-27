using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Una pagina de la ventana. Se coloca a mano midiendo los textos: asi nada sale cortado, sea cual sea el tamaño o la escala.</summary>
    class Hoja : Panel
    {
        readonly Action<int, int> coloca;
        readonly Func<int, int, int> larga;
        bool dentro;

        /// <param name="coloca">Pone cada cosa en su sitio con ese ancho y ese alto.</param>
        public Hoja(Action<int, int> coloca) { this.coloca = coloca; BackColor = Tema.Fondo; DoubleBuffered = true; Margin = Padding.Empty; }
        Hoja(Func<int, int, int> larga, bool rueda) : this(null) { this.larga = larga; AutoScroll = rueda; Tema.Oscuro(this); }
        /// <param name="coloca">Lo mismo, y devuelve donde acaba: si no cabe a lo alto, la pagina se desplaza.</param>
        public static Hoja Larga(Func<int, int, int> coloca) { return new Hoja(coloca, true); }

        public void Acomodar()
        {
            if (dentro || ClientSize.Width < Tema.P(120) || ClientSize.Height < Tema.P(80)) return;         // minimizada, o aun sin tamaño
            dentro = true;
            SuspendLayout();
            try
            {
                if (larga == null) { coloca(ClientSize.Width, ClientSize.Height); return; }
                int y = larga(Width, Height);
                if (y > Height) y = larga(Width - SystemInformation.VerticalScrollBarWidth - Tema.P(6), Height);        // hace falta la barra: otra vez, dejandole su sitio
                AutoScrollMinSize = new Size(0, y > Height ? y : 0);
                foreach (Control c in Controls) c.Top += AutoScrollPosition.Y;
            }
            // Siempre, aunque parezca que nada ha cambiado: si esto viene de que Windows acaba de poner una barra, lo que se le pida entonces se pierde y la barra se queda.
            finally { ResumeLayout(false); if (larga != null) PerformLayout(); dentro = false; }
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Acomodar(); }

        /// <summary>Lo que ocupa un texto en ese ancho.</summary>
        public static int Alto(string t, Font f, int ancho) { return t == "" ? 0 : Trazo.MedirParrafo(t, f, ancho).Height + Tema.P(2); }

        /// <summary>Un texto en su sitio, con todo el alto que necesite. Devuelve donde acaba.</summary>
        public static int Pon(Label l, int x, int y, int ancho)
        {
            l.SetBounds(x, y, ancho, Alto(l.Text, l.Font, ancho));
            return l.Bottom;
        }

        public static Label Texto(string t, Font f, Color c) { Label l = Tema.Rotulo(t, f, c); l.AutoSize = false; l.Margin = Padding.Empty; return l; }
        public static Label Titulo(string t) { return Texto(t, Tema.Negrita(24), Tema.Texto); }
        public static Label Gris(string t) { return Texto(t, Tema.F(10), Tema.Tenue); }
        public static Label Rotulo(string t) { return Texto(t, Tema.Negrita(12), Tema.Texto); }
    }

    /// <summary>
    /// La ventana del programa: el menu a la izquierda y una pagina a la derecha. Cada pagina esta en su archivo
    /// (VentanaPanel, VentanaJuegos, VentanaEstado, VentanaAjustes); aqui va el marco y lo que se hace al terminar de jugar.
    /// </summary>
    partial class Ventana : Form
    {
        readonly Vigilante vigilante;
        readonly NotifyIcon bandeja = new NotifyIcon();
        readonly System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer();
        readonly Panel contenido = new Panel();
        readonly Hoja lado;
        readonly Label version;
        readonly Acceso acceso;                         // lo que tapa todo hasta entrar con una cuenta
        readonly Opcion administracion;
        readonly ToolStripItem volverSala, dejarSala, rayaSala;          // en el menu del icono, mientras se esta en una sala o suena musica
        readonly Dictionary<string, Hoja> paginas = new Dictionary<string, Hoja>();
        readonly Dictionary<string, Opcion> menu = new Dictionary<string, Opcion>();
        readonly List<Opcion> opciones = new List<Opcion>();
        string pagina = "";                             // la que se ve
        bool salir, primera, cargando, valia;
        string alClic = "Panel";                        // a donde lleva pulsar el aviso junto al reloj

        /// <param name="oculta">Se queda junto al reloj, sin ventana, hasta que alguien la pida.</param>
        public Ventana(Vigilante v, bool oculta = false)
        {
            vigilante = v; this.oculta = oculta; if (oculta) callado = 20;
            primera = !Datos.Si("aceptada " + Instalacion.Usuario, false);
            Tema.Medir();
            AutoScaleMode = AutoScaleMode.None;
            Text = Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(9.75f); DoubleBuffered = true;
            ClientSize = new Size(Tema.P(1000), Tema.P(660)); StartPosition = FormStartPosition.CenterScreen;
            // En un portatil con la letra al 125 % la pantalla se queda en 1280x672: nunca mas grande de lo que cabe.
            Rectangle z = Screen.FromPoint(MousePosition).WorkingArea;
            MinimumSize = new Size(Math.Min(Tema.P(876), z.Width), Math.Min(Tema.P(599), z.Height));
            Size = new Size(Math.Min(Width, z.Width), Math.Min(Height, z.Height));
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { Icon = SystemIcons.Application; }
            Tema.Barra(this);
            GC.KeepAlive(Handle);                                       // ya tiene tamaño y sitio: se crea aqui, que enseguida le llegan avisos de otros hilos

            Marca marca = new Marca(); Cielo cielo = new Cielo();
            version = Hoja.Texto("Versión " + Novedades.Version, Tema.F(9), Tema.Tenue);
            lado = new Hoja(delegate(int w, int a)
            {
                marca.SetBounds(0, Tema.P(8), w, Tema.P(80));
                int y = Tema.P(96), alto = Hoja.Alto(version.Text, version.Font, w);
                List<Opcion> l = opciones.FindAll(delegate(Opcion o) { return o != administracion || Cuenta.Admin; });
                int fila = Math.Min(Tema.P(40), (a - y - alto - Tema.P(20)) / Math.Max(1, l.Count));          // en una pantalla pequeña con la letra grande no caben a su alto
                foreach (Opcion o in l) { o.SetBounds(0, y, w, fila); y += fila; }
                version.SetBounds(Tema.P(16), Math.Max(y + Tema.P(6), a - alto - Tema.P(14)), w - Tema.P(20), alto);
                int libre = version.Top - y - Tema.P(28), mide = Math.Min(libre, Tema.P(120));               // el adorno, solo si sobra sitio
                bool cabe = mide >= Tema.P(84);
                cielo.Visible = cabe;
                if (cabe) cielo.SetBounds((w - mide * Cielo.ANCHO / Cielo.ALTO) / 2, version.Top - mide - Tema.P(18), mide * Cielo.ANCHO / Cielo.ALTO, mide);
            });
            lado.Dock = DockStyle.Left; lado.Width = Tema.P(184); lado.BackColor = Tema.Panel;
            lado.Controls.Add(marca);
            contenido.Dock = DockStyle.Fill; contenido.BackColor = Tema.Fondo; contenido.Padding = new Padding(Tema.P(24), Tema.P(18), Tema.P(24), Tema.P(16));
            Controls.Add(contenido); Controls.Add(lado);

            Pagina("Panel", "\uEC4A", PaginaPanel()); Pagina("Juego", "\uE7FC", PaginaJuego()); Pagina("Aplicaciones", "\uE71D", PaginaAplicaciones()); Pagina("Partidas", "\uE81C", PaginaPartidas());
            Pagina("Estado", "\uE95E", PaginaEstado()); if (Sala.Hay) { Pagina("Sala de voz", "\uE720", PaginaSala()); Pon("Música", "\uE8D6"); } Pagina("Ajustes", "\uE713", PaginaAjustes());
            if (Sala.Hay)
            {
                administracion = Pon("Administración", Opcion.SOMBRERO);
                Controls.Add(acceso = new Acceso());
            }
            lado.Controls.Add(version); lado.Controls.Add(cielo);
            lado.Acomodar();                                            // si la ventana cabe tal cual, ya no cambia de tamaño y nadie mas lo colocaria
            Ir(primera ? "Aplicaciones" : "Panel");
            SegunCuenta();
            Cuenta.Cambio += CambiaCuenta;
            Cuenta.Empezar();

            // Un programa con permisos altos no se entera de que el Explorador se reinicio y perderia su icono.
            try { foreach (uint x in new uint[] { Nativo.RegisterWindowMessage("TaskbarCreated"), ENSENA }) Nativo.ChangeWindowMessageFilter(x, 1); } catch { }
            bandeja.Icon = Icon; bandeja.Text = Datos.NOMBRE; bandeja.Visible = true;
            bandeja.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Mostrar(); };
            bandeja.BalloonTipClicked += delegate { Mostrar(); Ir(alClic); };
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new MenuOscuro(); m.ShowImageMargin = false; m.Font = Tema.F(9.75f);
            volverSala = m.Items.Add("", null, delegate { if (Sala.Viva == "musica") Ir("Música"); else AbrirSala("", null, DiceSalas); });
            dejarSala = m.Items.Add("", null, delegate { Sala.Salir(); });
            m.Items.Add(rayaSala = new ToolStripSeparator());
            volverSala.Visible = dejarSala.Visible = rayaSala.Visible = false;
            Sala.Cambio += CambiaSala;
            m.Items.Add("Abrir", null, delegate { Mostrar(); });
            m.Items.Add("Cerrar lo que sobra ya", null, delegate { Limpiar(); });
            m.Items.Add(new ToolStripSeparator());
            ToolStripItem cierra = m.Items.Add("Salir", null, delegate { Arranque.Cerrar(); Salir(); });
            m.Opening += delegate { cierra.Text = Arranque.Quiere && !Arranque.Apagado ? "Salir (vuelve al encender el PC)" : "Salir"; };
            foreach (ToolStripItem i in m.Items) i.ForeColor = Tema.Texto;
            bandeja.ContextMenuStrip = m;

            Datos.Anotado += Anotado;
            v.Termino += delegate(Resumen r) { EnVentana(delegate { Terminada(r); }); };
            v.SinCargador += delegate { EnVentana(delegate { Aviso("Panel", "El cargador no está puesto", "Con batería, Windows le da menos energía al procesador y el juego pierde muchos FPS. Conviene enchufarlo antes de empezar la partida.", ToolTipIcon.Warning); }); };
            v.Desocupado += Desocupado;
            v.Libre += EntrePartidas;
            Inventario.Leido += Leido;
            reloj.Interval = 1000; reloj.Tick += delegate { Refrescar(); }; reloj.Start();
        }

        void EnVentana(MethodInvoker f)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(f); } catch (InvalidOperationException) { }
        }

        public void Mostrar()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Inventario.Renovar();                                   // puede haber programas o juegos nuevos
            if (porContar) Contar();
        }

        // ------------------------------------------------------------------ siempre encendido, sin ventana
        bool oculta, porContar;
        int callado;                                    // segundos que faltan para decir algo, tras abrirse sin ventana
        static readonly uint ENSENA = Nativo.RegisterWindowMessage(Instalacion.UNICO + ".ensena");
        /// <summary>Al empezar, Windows Forms ensena siempre la ventana del programa. Si se ha abierto solo, esa vez se deja pasar.</summary>
        protected override void SetVisibleCore(bool v) { if (v && oculta) { oculta = false; v = false; } base.SetVisibleCore(v); }

        /// <summary>Le pide su ventana al que ya esta encendido. false si no hay ninguno o no contesta.</summary>
        public static bool Ensenar()
        {
            for (IntPtr h = IntPtr.Zero, r; (h = Nativo.FindWindowEx(IntPtr.Zero, h, null, Datos.NOMBRE)) != IntPtr.Zero; )
            {
                int pid;
                Nativo.GetWindowThreadProcessId(h, out pid); Nativo.AllowSetForegroundWindow(pid);
                if (Nativo.SendMessageTimeout(h, ENSENA, IntPtr.Zero, IntPtr.Zero, 2, 5000, out r) != IntPtr.Zero && r == new IntPtr(1)) return true;
            }
            return false;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)ENSENA && ENSENA != 0) { EnVentana(Mostrar); m.Result = new IntPtr(1); return; }
            base.WndProc(ref m);
        }

        /// <summary>Un rato despues de abrirse solo, con el escritorio ya asentado: el icono otra vez, por si la barra aun no estaba, y lo que haya que decir.</summary>
        void Asentar()
        {
            bandeja.Visible = false; bandeja.Visible = true;
            if (Visible || FaltaPaso() || !porContar || Datos.Texto("avisada", "") == Novedades.Version) return;
            if (Aviso("Panel", "Versión " + Novedades.Version + " instalada", "Haz clic aquí para ver lo que cambia.", ToolTipIcon.Info)) Datos.Poner("avisada", Novedades.Version);
        }
        /// <summary>Lo que falta para que el programa haga algo, dicho desde el icono. false si no falta nada.</summary>
        bool FaltaPaso()
        {
            if (!Cuenta.Vale) { if (!Cuenta.Bloqueada) Aviso("Panel", "Falta un paso", "Haz clic aquí y entra con una cuenta. Hasta entonces el programa no hace nada.", ToolTipIcon.Warning); }
            else if (primera) Aviso("Aplicaciones", "Falta un paso", "Haz clic aquí, revisa la lista de aplicaciones y pulsa «Así está bien: empezar».", ToolTipIcon.Warning);
            else return false;
            return true;
        }
        /// <summary>Del todo: tambien se sale de la sala y se para la musica.</summary>
        public void Salir() { salir = true; Hide(); bandeja.Visible = false; Sala.Terminar(); Close(); Application.ExitThread(); }

        string enSala = "";                             // lo que anade al texto del icono
        void CambiaSala(bool escondida) { EnVentana(delegate { SegunSala(escondida); }); }
        /// <summary>Lo que sigue en marcha con su ventana escondida se dice en el icono junto al reloj, y desde ahi se vuelve o se corta.</summary>
        void SegunSala(bool escondida)
        {
            string v = Sala.Viva; bool dentro = v == "sala";
            volverSala.Visible = dejarSala.Visible = rayaSala.Visible = v != "";
            volverSala.Text = dentro ? "Volver a la sala" : "Ver la música"; dejarSala.Text = dentro ? "Salir de la sala" : "Parar la música";
            enSala = dentro ? "\nEn la sala " + Sala.Nombre : v != "" ? "\nSuena música" : "";
            if (escondida && v != "" && !Datos.Si("avisado " + v, false)
                && Aviso(dentro ? "Sala de voz" : "Música", dentro ? "Sigue en la sala" : "La música sigue sonando", "La ventana se ha escondido. Para " + (dentro ? "volver o salir" : "volver a verla o pararla") + ": clic derecho en el icono junto al reloj.", ToolTipIcon.Info)) Datos.Poner("avisado " + v, true);
        }

        /// <summary>Al abrirse: mira si hay version nueva y, si acaba de actualizarse, ensena una vez lo que cambió.</summary>
        public void Estrenar()
        {
            Novedades.Mirar();
            string antes = Datos.Texto("novedades", "");
            if (antes == Novedades.Version) return;                         // la misma versión: ya se vio
            // Sin apuntar: o es una instalación nueva (y entonces no hay nada que contar) o viene de una versión
            // anterior a esta hoja. Se distinguen en que la vieja ya tenía la lista de programas aceptada.
            if (antes == "" && !Datos.Si("aceptada " + Instalacion.Usuario, false)) { Datos.Poner("novedades", Novedades.Version); return; }
            if (oculta) porContar = true; else Contar();                    // sin ventana no salta nada: se cuenta cuando se abra
        }
        void Contar()
        {
            string antes = Datos.Texto("novedades", ""); porContar = false; Datos.Poner("novedades", Novedades.Version);
            // Dentro del bucle de mensajes y sin bloquear: el panel y el icono del reloj tienen que seguir funcionando.
            BeginInvoke(new MethodInvoker(delegate
            {
                Nuevo n = new Nuevo(antes);
                n.FormClosed += delegate { n.Dispose(); };
                n.Show();
                n.Activate();
            }));
        }

        /// <summary>Nunca encima de un juego: un globo puede sacarlo de la pantalla completa. Ahi solo queda en el registro.</summary>
        bool Aviso(string pagina, string titulo, string texto, ToolTipIcon i)
        {
            if (Reglas.EnPartida || Nativo.PantallaCompleta()) { Datos.Anotar(titulo + ". " + texto); return false; }
            alClic = pagina; bandeja.ShowBalloonTip(8000, titulo, texto, i);
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!salir && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!FaltaPaso() && !Datos.Si("avisado", false))
                {
                    Datos.Poner("avisado", true);
                    Aviso("Panel", "Sigue en segundo plano", "El programa queda junto al reloj. Para cerrarlo del todo: clic derecho > Salir.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (e.CloseReason == CloseReason.WindowsShutDown) vigilante.Apagar();           // Windows da unos segundos: primero, lo que sobrevive al apagado
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) SoltarMedidor();                          // escondida no mide nada
        }
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (pagina == "Sala de voz") Cuenta.Pronto();           // puede haber salas nuevas, o no estar ya en alguna
        }

        // ------------------------------------------------------------------ menu
        void Pagina(string nombre, string icono, Hoja h)
        {
            menu[nombre] = Pon(nombre, icono); paginas[nombre] = h;
            h.Dock = DockStyle.Fill; h.Visible = false;
            contenido.Controls.Add(h);
        }
        Opcion Pon(string nombre, string icono)
        {
            Opcion o = new Opcion(nombre, icono);
            o.Click += delegate { Ir(nombre); };
            opciones.Add(o); lado.Controls.Add(o);
            return o;
        }

        /// <summary>Sin una cuenta permitida solo se ve la pantalla para entrar.</summary>
        void SegunCuenta()
        {
            if (acceso == null) return;
            bool vale = Cuenta.Vale;
            if (vale) acceso.Quitar(); else acceso.Mostrar();
            lado.Visible = contenido.Visible = vale;
            administracion.Visible = Cuenta.Admin; administracion.Cuantos = Cuenta.Avisos;
            administracion.Text = "Administración" + (Cuenta.Avisos > 0 ? " (" + Cuenta.Avisos + ")" : "");
            lado.Acomodar();
            if (pagina == "Sala de voz") LlenarSala();
            if (pagina == "Ajustes") LlenarAjustes();
            if (valia && !vale && !Visible) Aviso("Panel", Cuenta.Bloqueada ? "Cuenta bloqueada" : "Hay que volver a entrar", (Cuenta.Bloqueada ? "El administrador ha bloqueado la cuenta." : "Haz clic aquí para entrar con la cuenta.") + " Hasta entonces el programa no hace nada.", ToolTipIcon.Warning);
            valia = vale;
        }
        int pedidas;
        void CambiaCuenta()
        {
            EnVentana(delegate
            {
                SegunCuenta();
                int n = Cuenta.Avisos;
                if (n > pedidas) Aviso("Administración", "Contraseña olvidada", (n == 1 ? "Una persona necesita" : n + " personas necesitan") + " un enlace para cambiar su contraseña. Haz clic aquí para crearlo.", ToolTipIcon.Info);
                pedidas = n;
            });
        }

        public void Ir(string nombre)
        {
            string suya = nombre == "Música" ? "#musica" : nombre == "Administración" ? "#admin" : null;          // estas se abren en su ventana
            if (suya != null) { if (Sala.Hay && (suya == "#musica" || Cuenta.Admin)) AbrirSala(suya, null, delegate(string mal) { if (mal != "") Cuadro.Decir(this, mal); }); return; }
            if (!paginas.ContainsKey(nombre)) nombre = "Panel";
            pagina = nombre;
            if (nombre == "Panel") { serieVieja = null; Cuentas(); }
            if (nombre == "Juego") LlenarJuegos();
            if (nombre == "Aplicaciones") LlenarAplicaciones();
            if (nombre == "Partidas") LlenarPartidas();
            if (nombre == "Ajustes") LlenarAjustes();
            if (nombre == "Sala de voz") { DiceSala(""); DiceSalas(""); LlenarSala(); Cuenta.Pronto(); }
            foreach (KeyValuePair<string, Hoja> p in paginas) { p.Value.Visible = p.Key == nombre; menu[p.Key].Elegida = p.Key == nombre; }
            paginas[nombre].Acomodar();
            if (nombre == "Panel") Refrescar();
        }

        /// <summary>El color se eligio de nuevo: se repinta todo, y la ventana de la sala lo toma al momento.</summary>
        void CambiaColor() { Invalidate(true); Sala.Color(); }

        // ------------------------------------------------------------------ al terminar de jugar
        const int OBJETIVO = 70;                                    // FPS que se buscan en una partida normal

        /// <summary>
        /// Hasta donde puede bajar los graficos por su cuenta. La resolucion (nivel 2) cambia el modo de la pantalla y
        /// se nota mucho: solo si el usuario lo permite. A mano siempre se puede elegir cualquiera.
        /// </summary>
        static int TopeSolo { get { return Datos.Si("resolución", false) ? 2 : 1; } }

        /// <summary>El programa puede bajar los graficos por su cuenta. En LoL no, si la persona ya puso dos veces los suyos.</summary>
        static bool BajaSolo { get { return Datos.Si("bajar", true) && Graficos.Hay && !(Juegos.EsLol && Config.DeLaPersona); } }

        /// <summary>Nivel de graficos que espera a que se pueda poner, aparte para cada juego.</summary>
        static string Pendiente { get { return Juegos.EsLol ? "bajar_a" : "bajar_a " + Juegos.Clave; } }

        void Terminada(Resumen r)
        {
            serieVieja = null;
            Cuentas();
            if (pagina == "Partidas") LlenarPartidas();
            bool hayCausa = r.Causa != "" && r.Causa != Historia.RELLENO;
            if (r.Media > 0 && r.Segundos >= 300)
                Aviso(r.SinTocar ? "Panel" : r.Media < 50 ? "Estado" : "Partidas", "Partida terminada: " + r.Media.ToString("0") + " FPS de media",
                    r.SinTocar ? "En esta no se cerró nada, a propósito, para poder comparar. Las siguientes van con todo activado."
                    : (hayCausa ? "Lo que más la frenó: " + r.Causa + ". " : "") + (r.Media < 50 ? "Haz clic aquí para buscar la causa." : "Haz clic aquí para ver el detalle."), ToolTipIcon.Info);
            if (r.Media <= 0 || r.Segundos < 600 || r.SinTocar) return;      // una de control va peor a proposito: no se cambia nada por ella
            // Se bajan graficos por la media de FPS, salvo que buena parte de la partida la frenara otra cosa.
            int veces;
            r.Causas.TryGetValue(r.Causa, out veces);
            bool ajeno = Regex.IsMatch(r.Causa, "^(otro programa|poca memoria|el disco|el portátil|el antivirus|Windows|salir del juego)") && veces * 2 > r.Segundos / 10;
            if (r.Juego == Juegos.LOL && Config.Reponer()) { Datos.Poner("bajar_a", Config.Nivel); Datos.Poner("reponer", true); }
            else if (r.Topado && r.Media < OBJETIVO)
                Aviso("Panel", "El juego está limitado a " + r.Media.ToString("0") + " FPS", "No lo frena el equipo. Quita la sincronización vertical o sube el límite de FPS en los ajustes de video del juego.", ToolTipIcon.Info);
            // Menos resolucion solo ayuda a la grafica: si no va cargada, no se gana nada.
            else if (r.Juego == Juegos.Clave && !ajeno && BajaSolo && Graficos.Nivel < TopeSolo && r.Media < OBJETIVO && (Graficos.Nivel == 0 || r.Grafica >= 75)) Datos.Poner(Pendiente, Graficos.Nivel + 1);
            if (r.Media < 50 || r.Trabas * 10 > r.Segundos / 10) Datos.Poner("revisar", true);
        }

        DateTime otraVez;
        /// <summary>Entre partida y partida, tambien con el cliente abierto: deja el juego preparado para la siguiente.</summary>
        void EntrePartidas()
        {
            if (DateTime.UtcNow < otraVez) return;
            otraVez = DateTime.UtcNow.AddSeconds(15);               // se llama cada dos segundos y esto lee archivos
            if (!Graficos.Hay) return;
            if (BajaSolo && !Graficos.Decidido && Datos.Texto(Pendiente, "") == "")
            {
                // No hace falta esperar a otra partida mala: se mira como iban las anteriores.
                double s = 0;
                List<Partida> h = Historia.Jugadas(6);
                foreach (Partida p in h) s += p.Fps;
                if (h.Count > 0 && s / h.Count < OBJETIVO) Datos.Poner(Pendiente, 1);          // el nivel 1 no toca la resolución
            }
            if (Juegos.EsLol && Config.Nivel > 0 && Datos.Texto("gráficos lista", "") != Config.LISTA && Datos.Texto(Pendiente, "") == "") { Datos.Poner(Pendiente, Config.Nivel); Datos.Poner("reponer", true); }
            int n;
            bool repone = Datos.Si("reponer", false);
            if (int.TryParse(Datos.Texto(Pendiente, ""), out n) && n > 0 && (repone || BajaSolo) && !Graficos.Estorba())
            {
                Datos.Poner(Pendiente, ""); Datos.Poner("reponer", false);
                string r;
                try { r = Graficos.Poner(n); }
                catch (Exception e) { Graficos.Dejar(); Datos.Anotar("No se pudieron cambiar los gráficos de " + Juegos.Nombre + ": " + e.Message); return; }
                EnVentana(delegate { Aviso("Ajustes", "Gráficos ajustados", r + (repone ? "" : " Es para pasar de " + OBJETIVO + " FPS.") + " Se puede volver atrás en Ajustes.", ToolTipIcon.Info); });
            }
            if (Juegos.EsLol) ClienteLigero();
        }

        volatile bool cierraLol;                                    // hay que cerrar LoL del todo una vez para que se ponga la opcion
        bool avisadoCierra;

        /// <summary>
        /// El cliente gasta tanto procesador como el propio juego, y LoL trae una opcion para cerrarlo mientras se
        /// juega. Se pone una vez; si despues la cambia el usuario en LoL, se respeta.
        /// </summary>
        void ClienteLigero()
        {
            const string OPCION = "closeLeagueClientDuringGame";
            bool quiere = Datos.Si("cliente ligero", true);
            string puesto = Datos.Texto("cliente ligero puesto", "");
            bool? hay = Config.Cliente(OPCION);
            cierraLol = false;
            if (!hay.HasValue) return;
            if (hay == quiere) { if (puesto != (quiere ? "1" : "0")) Datos.Poner("cliente ligero puesto", quiere); return; }
            if (puesto == (quiere ? "1" : "0")) { Datos.Poner("cliente ligero", hay.Value); Datos.Poner("cliente ligero puesto", hay.Value); return; }
            if (!Config.LolAbierto())
            {
                if (!Config.PonerCliente(OPCION, quiere).StartsWith("Listo")) return;
                Datos.Poner("cliente ligero puesto", quiere);
                Datos.Anotar(quiere ? "El cliente de LoL se cerrará mientras se juega y volverá al terminar." : "El cliente de LoL seguirá abierto mientras se juega.");
                return;
            }
            cierraLol = quiere;
            if (!quiere || avisadoCierra) return;
            avisadoCierra = true;
            EnVentana(delegate { Aviso("Panel", "Cierra LoL una vez para aplicar un ajuste", "Cierra el cliente de LoL del todo y vuelve a abrirlo. Así gastará menos procesador mientras se juega.", ToolTipIcon.Info); });
        }

        /// <summary>Con el juego del todo cerrado: se actualiza, o busca por que fue lenta la ultima partida.</summary>
        void Desocupado()
        {
            if ((DateTime.UtcNow - vigilante.OciosoDesde).TotalMinutes < 3) return;        // puede estar a punto de abrir el juego
            string hoy = DateTime.Now.ToString("yyyy-MM-dd");
            // Actualizarse reinicia el programa: ni en mitad de una llamada, ni con programas que aun hay que volver a abrir.
            bool nueva = Novedades.Nueva != null && Datos.Si("actualizarse", true) && !Sala.Abierta && !vigilante.PorReabrir;
            bool revisar = Datos.Si("revisar", false) && Datos.Texto("revisado", "") != hoy;        // una vez al dia basta
            if (!nueva && !revisar) return;
            // Nunca jugando, a lo que sea, ni con algo de Riot abriendose.
            if (Nativo.PantallaCompleta() || Vigilante.RiotOcupado(Foto.Tomar())) return;
            // Con el PC libre es el momento de actualizarse, si tampoco esta abierto el cliente.
            if (nueva && !Config.LolAbierto() && Novedades.Actualizarse()) return;
            if (!revisar) return;
            Datos.Poner("revisar", false); Datos.Poner("revisado", hoy);
            EnVentana(delegate { Buscar(true); });
        }

        protected override void Dispose(bool d)
        {
            if (d) { Datos.Anotado -= Anotado; Inventario.Leido -= Leido; Cuenta.Cambio -= CambiaCuenta; Sala.Cambio -= CambiaSala; reloj.Dispose(); bandeja.Dispose(); SoltarMedidor(); }
            base.Dispose(d);
        }
    }
}
