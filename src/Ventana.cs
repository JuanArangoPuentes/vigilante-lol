using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    class Ventana : Form
    {
        readonly Vigilante vigilante;
        readonly NotifyIcon bandeja = new NotifyIcon();
        readonly System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer();
        readonly Panel contenido = new Panel();
        readonly FlowLayoutPanel lado = new FlowLayoutPanel();
        readonly Acceso acceso;                         // lo que tapa todo hasta entrar con una cuenta
        Button administracion;
        readonly Dictionary<string, Control> paginas = new Dictionary<string, Control>();
        readonly Dictionary<string, Button> menu = new Dictionary<string, Button>();
        bool salir, primera, cargando;
        string alClic = "Panel";                        // a donde lleva pulsar el aviso junto al reloj

        public Ventana(Vigilante v)
        {
            vigilante = v;
            primera = !Datos.Si("aceptada " + Instalacion.Usuario, false);
            using (Graphics g = CreateGraphics()) Tema.Escala = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(9.5f);
            ClientSize = new Size(Tema.P(1000), Tema.P(660)); MinimumSize = new Size(Tema.P(860), Tema.P(580)); StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { Icon = SystemIcons.Application; }
            Tema.Barra(this);

            lado.Dock = DockStyle.Left; lado.Width = Tema.P(190); lado.FlowDirection = FlowDirection.TopDown; lado.WrapContents = false; lado.BackColor = Tema.Panel;
            Foto1 foto = new Foto1(Tema.P(120), Tema.P(16)); foto.Margin = new Padding(Tema.P(35), Tema.P(20), 0, Tema.P(8)); lado.Controls.Add(foto);
            Label marca = Tema.Rotulo(Datos.NOMBRE, Tema.Negrita(11), Tema.Texto);
            marca.AutoSize = false; marca.Size = new Size(Tema.P(190), Tema.P(26)); marca.TextAlign = ContentAlignment.MiddleCenter; marca.Margin = new Padding(0, 0, 0, Tema.P(16)); lado.Controls.Add(marca);
            contenido.Dock = DockStyle.Fill; contenido.Padding = new Padding(Tema.P(24), Tema.P(20), Tema.P(16), Tema.P(16));
            Controls.Add(contenido); Controls.Add(lado);
            Pagina(lado, "Panel", PaginaPanel()); Pagina(lado, "Juego", PaginaJuego()); Pagina(lado, "Aplicaciones", PaginaAplicaciones()); Pagina(lado, "Estado", PaginaEstado()); if (Sala.Hay) Pagina(lado, "Sala de voz", PaginaSala()); Pagina(lado, "Ajustes", PaginaAjustes());
            if (Sala.Hay)
            {
                administracion = Opcion("Administración"); administracion.Click += delegate { Ir("Administración"); }; lado.Controls.Add(administracion);
                Controls.Add(acceso = new Acceso());
            }
            Label version = Tema.Rotulo("Versión " + Novedades.Version, Tema.F(8.5f), Tema.Tenue); version.Margin = new Padding(Tema.P(20), Tema.P(14), 0, 0); lado.Controls.Add(version);
            Ir(primera ? "Aplicaciones" : "Panel");
            SegunCuenta();
            Cuenta.Cambio += CambiaCuenta;
            Cuenta.Empezar();

            // Un programa con permisos altos no se entera de que el Explorador se reinicio y perderia su icono.
            try { Nativo.ChangeWindowMessageFilter(Nativo.RegisterWindowMessage("TaskbarCreated"), 1); } catch { }
            bandeja.Icon = Icon; bandeja.Text = Datos.NOMBRE; bandeja.Visible = true;
            bandeja.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Mostrar(); };
            bandeja.BalloonTipClicked += delegate { Mostrar(); Ir(alClic); };
            ContextMenuStrip m = new ContextMenuStrip();
            m.Items.Add("Abrir", null, delegate { Mostrar(); });
            m.Items.Add("Salir", null, delegate { Salir(); });
            bandeja.ContextMenuStrip = m;

            Datos.Anotado += Anotado;
            v.Termino += delegate(Resumen r) { EnVentana(delegate { Terminada(r); }); };
            v.Desocupado += Desocupado;
            v.Libre += EntrePartidas;
            Inventario.Leido += Leido;
            reloj.Interval = 1000; reloj.Tick += delegate { Refrescar(); }; reloj.Start();
            Novedades.Mirar();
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
        }
        public void Salir() { salir = true; Close(); Application.ExitThread(); }

        /// <summary>Al abrirse: mira si hay version nueva y, si acaba de actualizarse, ensena una vez lo que cambió.</summary>
        public void Estrenar()
        {
            Novedades.Mirar();
            string antes = Datos.Texto("novedades", "");
            Datos.Poner("novedades", Novedades.Version);
            if (antes == Novedades.Version) return;                         // la misma versión: ya se vio
            // Sin apuntar: o es una instalación nueva (y entonces no hay nada que contar) o viene de una versión
            // anterior a esta hoja. Se distinguen en que la vieja ya tenía la lista de programas aceptada.
            if (antes == "" && !Datos.Si("aceptada " + Instalacion.Usuario, false)) return;
            // Dentro del bucle de mensajes y sin bloquear: el panel y el icono del reloj tienen que seguir funcionando.
            BeginInvoke(new MethodInvoker(delegate
            {
                Nuevo n = new Nuevo();
                n.FormClosed += delegate { n.Dispose(); };
                n.Show();
                n.Activate();
            }));
        }

        /// <summary>Nunca encima de un juego: un globo puede sacarlo de la pantalla completa. Ahi solo queda en el registro.</summary>
        void Aviso(string pagina, string titulo, string texto, ToolTipIcon i)
        {
            if (Reglas.EnPartida || Nativo.PantallaCompleta()) { Datos.Anotar(titulo + ". " + texto); return; }
            alClic = pagina; bandeja.ShowBalloonTip(8000, titulo, texto, i);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!salir && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!Cuenta.Vale) { if (!Cuenta.Bloqueada) Aviso("Panel", "Falta un paso", "Haz clic aquí y entra con una cuenta. Hasta entonces el programa no hace nada.", ToolTipIcon.Warning); }
                else if (primera) Aviso("Aplicaciones", "Falta un paso", "Haz clic aquí, revisa la lista de aplicaciones y pulsa el botón Empezar.", ToolTipIcon.Warning);
                else if (!Datos.Si("avisado", false))
                {
                    Datos.Poner("avisado", true);
                    Aviso("Panel", "Sigue en segundo plano", "El programa queda junto al reloj. Para cerrarlo del todo: clic derecho > Salir.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && medidor != null) { medidor.Dispose(); medidor = null; }         // escondida no mide nada
        }

        // ------------------------------------------------------------------ menu
        void Pagina(FlowLayoutPanel lado, string nombre, Control c)
        {
            Button b = Opcion(nombre);
            b.Click += delegate { Ir(nombre); };
            lado.Controls.Add(b);
            menu[nombre] = b; paginas[nombre] = c;
            c.Dock = DockStyle.Fill; c.Visible = false;
            contenido.Controls.Add(c);
        }
        static Button Opcion(string nombre)
        {
            Button b = new Button();
            b.Text = nombre; b.ForeColor = Tema.Tenue; b.TextAlign = ContentAlignment.MiddleLeft; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Tema.Borde;
            b.Size = new Size(Tema.P(190), Tema.P(42)); b.Margin = new Padding(0); b.Padding = new Padding(Tema.P(18), 0, 0, 0); b.Font = Tema.F(11); b.Cursor = Cursors.Hand;
            return b;
        }

        /// <summary>Sin una cuenta permitida solo se ve la pantalla para entrar.</summary>
        void SegunCuenta()
        {
            if (acceso == null) return;
            bool vale = Cuenta.Vale;
            if (vale) acceso.Visible = false; else acceso.Mostrar();
            lado.Visible = contenido.Visible = vale;
            administracion.Visible = Cuenta.Admin;
            administracion.Text = "Administración" + (Cuenta.Avisos > 0 ? " (" + Cuenta.Avisos + ")" : "");
            if (paginas["Sala de voz"].Visible) LlenarSala();
            if (paginas["Ajustes"].Visible) LlenarAjustes();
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
            if (nombre == "Administración") { if (Cuenta.Admin) try { string mal = Sala.Abrir("#admin", null); if (mal != null) MessageBox.Show(this, mal, Text); } catch (Exception e) { Datos.Anotar("No se pudo abrir la administración: " + e.Message); } return; }
            foreach (KeyValuePair<string, Control> p in paginas)
            {
                p.Value.Visible = p.Key == nombre;
                menu[p.Key].BackColor = p.Key == nombre ? Tema.Fondo : Tema.Panel;
                menu[p.Key].ForeColor = p.Key == nombre ? Tema.Texto : Tema.Tenue;
            }
            if (nombre == "Panel") { serieVieja = null; Cuentas(); }
            if (nombre == "Juego") LlenarJuegos();
            if (nombre == "Aplicaciones") LlenarAplicaciones();
            if (nombre == "Ajustes") LlenarAjustes();
            if (nombre == "Estado") Acomodar();
            if (nombre == "Sala de voz") { diceSala.Text = ""; LlenarSala(); Cuenta.Pronto(); }          // puede haber salas nuevas, o no estar ya en alguna
        }

        static TableLayoutPanel Columna()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 1; t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); t.BackColor = Tema.Fondo;
            return t;
        }
        static FlowLayoutPanel Fila(params Control[] c)
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true; f.Margin = new Padding(0, 0, 0, Tema.P(10)); f.Controls.AddRange(c);
            return f;
        }
        /// <summary>Filas que miden lo suyo, y la marcada con * que ocupa lo que sobra.</summary>
        static void Filas(TableLayoutPanel t, string que)
        {
            foreach (char c in que) t.RowStyles.Add(c == '*' ? new RowStyle(SizeType.Percent, 100) : new RowStyle());
        }
        static ListView Lista(params int[] anchos)
        {
            ListView l = new ListView();
            Tema.Oscuro(l, "DarkMode_ItemsView");
            l.View = View.Details; l.FullRowSelect = true; l.BorderStyle = BorderStyle.None; l.BackColor = Tema.Panel; l.ForeColor = Tema.Texto; l.ShowItemToolTips = true;
            l.Dock = DockStyle.Fill; l.HeaderStyle = ColumnHeaderStyle.None; l.Margin = new Padding(0, 0, Tema.P(8), Tema.P(10));
            foreach (int a in anchos) l.Columns.Add("", Tema.P(a));
            l.SmallImageList = new ImageList(); l.SmallImageList.ColorDepth = ColorDepth.Depth32Bit; l.SmallImageList.ImageSize = new Size(Tema.P(22), Tema.P(22));
            return l;
        }

        /// <summary>Los iconos se sacan de los .exe por detras: con cientos de programas tardan.</summary>
        void Iconos(ListView l, Dictionary<string, string> exes)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, Image> listos = new Dictionary<string, Image>();
                foreach (KeyValuePair<string, string> e in exes)
                    try { using (Icon i = Icon.ExtractAssociatedIcon(e.Value)) listos[e.Key] = i.ToBitmap(); } catch { }
                EnVentana(delegate
                {
                    l.BeginUpdate();
                    foreach (KeyValuePair<string, Image> i in listos)
                    {
                        if (!l.SmallImageList.Images.ContainsKey(i.Key)) l.SmallImageList.Images.Add(i.Key, i.Value);
                        ListViewItem[] x = l.Items.Find(i.Key, false);
                        if (x.Length > 0) x[0].ImageKey = i.Key;
                    }
                    l.EndUpdate();
                });
            });
        }

        // ------------------------------------------------------------------ panel
        Label estado, explica, nombreJuego, pieCurva, totalCerrado, prueba, semana;
        Dato dFps, dCpu, dGpu, dRam;
        Curva curva;
        ListView cerradas;
        Button nueva;
        Medidor medidor;
        double[] serieVieja;
        int segundos, cerradasVistas = -1;

        Control PaginaPanel()
        {
            TableLayoutPanel t = Columna();
            nueva = Tema.Boton1("", true); nueva.Visible = false;
            nueva.Click += delegate { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Novedades.DESCARGA + "\""); };
            t.Controls.Add(nueva);
            t.Controls.Add(estado = Tema.Rotulo("Preparando", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(explica = Tema.Rotulo("", Tema.F(10.5f), Tema.Tenue));
            nombreJuego = Tema.Rotulo("", Tema.Negrita(10.5f), Tema.Texto); nombreJuego.Margin = new Padding(0, Tema.P(6), Tema.P(10), 0);
            Button cambia = Tema.Boton1("Cambiar juego", false); cambia.Click += delegate { Ir("Juego"); };
            Button ya = Tema.Boton1("Cerrar lo que sobra ya", true);
            ya.Click += delegate { if (primera) { Ir("Aplicaciones"); return; } vigilante.LimpiarYa(); explica.Text = "Cerrando lo que no hace falta..."; };
            t.Controls.Add(Fila(nombreJuego, cambia, ya));

            TableLayoutPanel d = new TableLayoutPanel();
            d.ColumnCount = 4; d.Dock = DockStyle.Fill; d.Height = Tema.P(96); d.Margin = new Padding(0, 0, 0, Tema.P(14));
            for (int i = 0; i < 4; i++) d.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            d.Controls.Add(dFps = new Dato("FPS")); d.Controls.Add(dCpu = new Dato("Procesador")); d.Controls.Add(dGpu = new Dato("Gráfica")); d.Controls.Add(dRam = new Dato("Memoria libre"));
            t.Controls.Add(d);

            TableLayoutPanel r = new TableLayoutPanel();
            r.ColumnCount = 2; r.Dock = DockStyle.Fill; r.AutoSize = true; r.Margin = new Padding(0, 0, 0, Tema.P(12));
            r.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58)); r.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            prueba = Tema.Rotulo("", Tema.F(9.5f), Tema.Tenue); semana = Tema.Rotulo("", Tema.F(9.5f), Tema.Tenue);
            prueba.AutoSize = false; semana.AutoSize = false;
            prueba.Dock = semana.Dock = DockStyle.Fill; prueba.Height = semana.Height = Tema.P(34);
            r.Controls.Add(prueba); r.Controls.Add(semana);
            t.Controls.Add(r);

            TableLayoutPanel b = new TableLayoutPanel();
            b.ColumnCount = 2; b.Dock = DockStyle.Fill; b.Margin = new Padding(0);
            b.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58)); b.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            b.RowStyles.Add(new RowStyle()); b.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            b.Controls.Add(pieCurva = Tema.Rotulo("FPS de la última partida", Tema.Negrita(10.5f), Tema.Texto));
            b.Controls.Add(totalCerrado = Tema.Rotulo("Quitado de segundo plano", Tema.Negrita(10.5f), Tema.Texto));
            b.Controls.Add(curva = new Curva());
            b.Controls.Add(cerradas = Lista(200, 70));
            cerradas.Columns[1].TextAlign = HorizontalAlignment.Right;
            t.Controls.Add(b);
            Filas(t, "------*");
            return t;
        }

        /// <summary>Lo que se gana con el programa y como va la semana. Lee las partidas guardadas: por detras y no cada segundo.</summary>
        void Cuentas()
        {
            cuentasEn = DateTime.UtcNow;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string a, b;
                try { a = Balance.Prueba(); b = Balance.Semana(); }
                catch (Exception e) { Datos.Anotar("No se pudieron hacer las cuentas de las partidas: " + e.Message); return; }
                EnVentana(delegate { prueba.Text = a; semana.Text = b; });
            });
        }
        DateTime cuentasEn;

        static Color Semaforo(double fps) { return fps <= 0 ? Tema.Tenue : fps < 40 ? Tema.Grave : fps < 55 ? Tema.Aviso : Tema.Bien; }

        void Refrescar()
        {
            Estado e = vigilante.Ahora;
            bool p = e.Fase == Fase.Partida;
            string t = p && e.Fps > 0 ? Datos.NOMBRE + ": " + e.Fps.ToString("0") + " FPS" : Datos.NOMBRE;
            if (bandeja.Text != t) bandeja.Text = t;
            if (++segundos % 43200 == 0 && !p) Novedades.Mirar();
            if (!Visible || !paginas["Panel"].Visible) return;

            string n = Novedades.Nueva;
            if (n != null) { nueva.Text = "Hay una versión nueva (" + n + "). Descargar"; nueva.Visible = true; }
            nombreJuego.Text = "Prioridad total: " + Juegos.Nombre;
            estado.Text = primera ? "Falta un paso" : p ? "Jugando" : e.Fase == Fase.Cliente ? "LoL abierto" : Juegos.Carpeta == null ? "No aparece " + Juegos.Corto : "Listo para jugar";
            explica.Text = primera ? "Entra en Aplicaciones, revisa la lista y pulsa Empezar. Hasta entonces no se toca nada."
                : p ? (vigilante.Control ? "Partida de comparación: el programa solo mide." : e.Motivo != "" ? "Ahora lo frena: " + e.Motivo : "Todo el equipo está dedicado al juego.")
                : vigilante.Control ? "La próxima partida se juega sin cerrar nada, para comparar. Si se prefiere con todo activado, basta con pulsar «Cerrar lo que sobra ya»."
                : e.Fase == Fase.Cliente && cierraLol ? "Cierra el cliente de LoL del todo y vuelve a abrirlo una vez: así gastará menos procesador mientras juegas."
                : e.Fase == Fase.Cliente ? "Cuando Vanguard termine de arrancar " + (Vigilante.SubeEnCliente ? "se sube la energía y " : "") + "se cierra todo lo demás, para que el cliente vaya suelto y la partida empiece limpia."
                : Juegos.Carpeta == null ? "Elige otro juego en el apartado Juego, o instálalo." : "Abre el juego cuando quieras: del resto se encarga el programa.";

            if (p && medidor != null) { medidor.Dispose(); medidor = null; }
            double cpu = e.Cpu, gpu = e.Grafica;
            if (!p)
            {
                if (medidor == null) medidor = new Medidor();
                medidor.Medir(-1);
                cpu = medidor.Cpu; gpu = medidor.Grafica;
            }
            if ((DateTime.UtcNow - cuentasEn).TotalSeconds > (prueba.Text == "" ? 3 : 300)) Cuentas();
            double[] s = p ? e.Serie : serieVieja;
            if (s == null) s = serieVieja = Historia.Ultima();
            curva.Puntos = s;
            pieCurva.Text = p ? "FPS de esta partida" : "FPS de la última partida";
            double media = 0;
            foreach (double f in s) media += 1 / Math.Max(1, f);
            media = s.Length > 0 ? s.Length / media : 0;
            if (p) dFps.Poner(e.Fps > 0 ? e.Fps.ToString("0") : "...", e.Media > 0 ? "Media " + e.Media.ToString("0") : "Midiendo", Semaforo(e.Fps));
            else dFps.Poner(media > 0 ? media.ToString("0") : "--", media > 0 ? "Media de la última" : "Sin partidas aún", Semaforo(media));
            dCpu.Poner(cpu.ToString("0") + "%", e.Limite < 90 ? "Frenado al " + e.Limite.ToString("0") + "%" : "En uso", Tema.Texto);
            dGpu.Poner(gpu.ToString("0") + "%", "En uso", Tema.Texto);
            dRam.Poner((e.RamLibreMB / 1024).ToString("0.0") + " GB", "De " + (e.RamTotalMB / 1024).ToString("0") + " GB", e.RamLibreMB < 900 && e.RamTotalMB > 0 ? Tema.Grave : Tema.Texto);

            List<KeyValuePair<string, long>> c = vigilante.Cerradas;
            if (c.Count == cerradasVistas) return;
            cerradasVistas = c.Count;
            long total = 0;
            cerradas.BeginUpdate(); cerradas.Items.Clear();
            foreach (KeyValuePair<string, long> x in c) { total += x.Value; cerradas.Items.Add(new ListViewItem(new string[] { x.Key, (x.Value >> 20) + " MB" })); }
            if (c.Count == 0) cerradas.Items.Add("Nada todavía").ForeColor = Tema.Tenue;
            cerradas.EndUpdate();
            totalCerrado.Text = c.Count == 0 ? "Quitado de segundo plano" : "Quitado de segundo plano: " + c.Count + " (" + (total >> 20) + " MB)";
        }

        // ------------------------------------------------------------------ juego
        ListView juegos;
        Button prioridad;

        Control PaginaJuego()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("¿A qué juego le doy toda la prioridad?", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(Tema.Rotulo("Estos son los juegos que hay en el PC. Al abrir el elegido, todo lo demás le cede el paso.", Tema.F(10), Tema.Tenue));
            t.Controls.Add(juegos = Lista(360, 160, 140));
            juegos.MultiSelect = false; juegos.HideSelection = false;
            prioridad = Tema.Boton1("Dar prioridad total", true);
            MethodInvoker elige = delegate
            {
                if (juegos.SelectedItems.Count == 0) return;
                Juegos.Elegir(juegos.SelectedItems[0].Name);
                serieVieja = null;
                LlenarJuegos();
            };
            prioridad.Click += delegate { elige(); };
            juegos.DoubleClick += delegate { elige(); };
            juegos.SelectedIndexChanged += delegate { prioridad.Visible = juegos.SelectedItems.Count > 0 && juegos.SelectedItems[0].Name != Juegos.Clave; };
            Button otro = Tema.Boton1("Añadir otro juego...", false);
            otro.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = "Busca el programa del juego"; d.Filter = "Programas (*.exe)|*.exe";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    Datos.Poner("juego a mano", Datos.Texto("juego a mano", "") + "|" + d.FileName);
                    Inventario.Renovar();
                }
            };
            t.Controls.Add(Fila(prioridad, otro));
            Filas(t, "--*-");
            return t;
        }

        void LlenarJuegos()
        {
            Dictionary<string, string> exes = new Dictionary<string, string>();
            juegos.BeginUpdate(); juegos.Items.Clear();
            foreach (string[] j in Juegos.Lista())
            {
                bool este = j[0].Equals(Juegos.Clave, StringComparison.OrdinalIgnoreCase);
                ListViewItem i = new ListViewItem(new string[] { j[1], j[2], este ? "Prioridad total" : "" });
                i.Name = j[0]; i.ImageKey = j[0];
                if (este) { i.Font = Tema.Negrita(10); i.Selected = true; } else i.ForeColor = Tema.Tenue;
                juegos.Items.Add(i);
                if (j[3] != null) exes[j[0]] = j[3];
            }
            juegos.EndUpdate();
            prioridad.Visible = false;
            Iconos(juegos, exes);
        }

        // ------------------------------------------------------------------ aplicaciones
        ListView instaladas, sistema;
        Button verInstaladas, verSistema, empezar;
        Label resumenApps;

        Control PaginaAplicaciones()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Qué se quita para jugar", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(resumenApps = Tema.Rotulo("Buscando las aplicaciones de este PC...", Tema.F(10), Tema.Tenue));
            resumenApps.MaximumSize = new Size(Tema.P(740), 0);
            verInstaladas = Tema.Boton1("Instaladas", true); verSistema = Tema.Boton1("Del sistema", false);
            Button todas = Tema.Boton1("Marcar todas", false), ninguna = Tema.Boton1("Quitar todas", false);
            todas.Click += delegate { Marcar(true); }; ninguna.Click += delegate { Marcar(false); };
            t.Controls.Add(Fila(verInstaladas, verSistema, todas, ninguna));
            Panel p = new Panel();
            p.Dock = DockStyle.Fill; p.Margin = new Padding(0, 0, 0, Tema.P(8));
            p.Controls.Add(instaladas = Lista(340, 200, 170)); p.Controls.Add(sistema = Lista(400, 300));
            instaladas.CheckBoxes = true; sistema.Visible = false;
            t.Controls.Add(p);
            verInstaladas.Click += delegate { sistema.Visible = false; instaladas.Visible = todas.Enabled = ninguna.Enabled = true; verInstaladas.BackColor = Tema.Boton; verSistema.BackColor = Tema.Panel; };
            verSistema.Click += delegate { instaladas.Visible = todas.Enabled = ninguna.Enabled = false; sistema.Visible = true; verSistema.BackColor = Tema.Boton; verInstaladas.BackColor = Tema.Panel; };
            instaladas.ItemChecked += delegate(object o, ItemCheckedEventArgs e) { if (!cargando) Anota(e.Item); };
            empezar = Tema.Boton1("Así está bien: empezar", true); empezar.Visible = primera;
            empezar.Click += delegate
            {
                foreach (ListViewItem i in instaladas.Items) Guardar(i);
                primera = false; empezar.Visible = false;
                Datos.Poner("aceptada " + Instalacion.Usuario, true);
                Ir("Panel");
            };
            t.Controls.Add(Fila(empezar));
            Filas(t, "---*-");
            return t;
        }

        /// <summary>Solo se guarda lo que la persona cambia: lo demas sigue lo que diga el programa.</summary>
        static void Guardar(ListViewItem i)
        {
            bool? antes = Datos.Decision(i.Name), ahora = i.Checked == (bool)i.Tag ? (bool?)null : i.Checked;
            if (antes != ahora) Datos.Decidir(i.Name, ahora);
        }
        /// <summary>Antes de empezar, un no se guarda siempre: si no, la lista lo volveria a marcar al rellenarse.</summary>
        void Anota(ListViewItem i) { if (primera && !i.Checked) Datos.Decidir(i.Name, false); else Guardar(i); }
        void Marcar(bool si)
        {
            cargando = true;
            foreach (ListViewItem i in instaladas.Items) { i.Checked = si; Anota(i); }
            cargando = false;
        }

        void Leido()
        {
            EnVentana(delegate
            {
                if (paginas["Aplicaciones"].Visible) LlenarAplicaciones();
                if (paginas["Juego"].Visible) LlenarJuegos();
            });
        }

        void LlenarAplicaciones()
        {
            if (!Inventario.Listo) return;                          // se llenara sola al terminar de leer
            List<Proc> foto = Foto.Tomar();
            Dictionary<string, App> abiertas = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
            foreach (App a in App.Lista(foto)) abiertas[a.Nombre] = a;
            Dictionary<string, string> exes = new Dictionary<string, string>();
            List<ListViewItem> l = new List<ListViewItem>(), s = new List<ListViewItem>();

            foreach (Programa p in Inventario.Todos)
            {
                App a;
                abiertas.TryGetValue(p.Clave, out a);
                if (p.Clave.Equals(Juegos.Clave, StringComparison.OrdinalIgnoreCase)) continue;
                if (p.Sistema != null || Reglas.EsDeWindows(p, "")) { s.Add(new ListViewItem(new string[] { p.Nombre, p.Sistema ?? "La abre Windows con cada juego: solo se frena" })); continue; }
                l.Add(Linea(p.Clave, p.Nombre, p.Tipo, a, Reglas.PorDefecto(p, "") == Trato.Cerrar, false));
                if (p.Exe != null || a != null) exes[p.Clave] = p.Exe ?? a.Procesos[0].Ruta;
            }
            foreach (App a in abiertas.Values)                      // abiertas, pero sin instalador
            {
                if (a.Programa != null) continue;
                string nombre = a.Procesos[0].Nombre;
                if (Reglas.EsDeWindows(null, nombre)) { s.Add(new ListViewItem(new string[] { a.Titulo, "La abre Windows con cada juego: solo se frena" })); continue; }
                l.Add(Linea(a.Nombre, a.Titulo, Reglas.Tipo(nombre), a, Reglas.PorDefecto(null, nombre) == Trato.Cerrar, primera && Reglas.Proponer(nombre)));
                exes[a.Nombre] = a.Procesos[0].Ruta;
            }
            HashSet<string> ya = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Proc p in foto)                                // lo de Windows que esta en marcha
            {
                if (p.Sesion != Reglas.MiSesion || Reglas.EsDeRiot(p) || p.Ruta == null || !p.Ruta.StartsWith(Reglas.Windows, StringComparison.OrdinalIgnoreCase)) continue;
                string n = Reglas.Ficha(p.Ruta)[1];
                if (ya.Add(n.Length > 2 ? n : p.Nombre)) s.Add(new ListViewItem(new string[] { n.Length > 2 ? n : p.Nombre, Inventario.WINDOWS }));
            }
            l.Sort(delegate(ListViewItem a, ListViewItem b)
            {
                int x = (b.SubItems[2].Text != "").CompareTo(a.SubItems[2].Text != "");
                return x != 0 ? x : string.Compare(a.Text, b.Text, StringComparison.CurrentCultureIgnoreCase);
            });
            s.Sort(delegate(ListViewItem a, ListViewItem b) { int x = string.Compare(a.SubItems[1].Text, b.SubItems[1].Text, StringComparison.Ordinal); return x != 0 ? x : string.Compare(a.Text, b.Text, StringComparison.CurrentCultureIgnoreCase); });

            cargando = true;
            instaladas.BeginUpdate(); instaladas.Items.Clear(); instaladas.Items.AddRange(l.ToArray()); instaladas.EndUpdate();
            sistema.BeginUpdate(); sistema.Items.Clear(); sistema.Items.AddRange(s.ToArray()); sistema.EndUpdate();
            cargando = false;
            verInstaladas.Text = "Instaladas (" + l.Count + ")"; verSistema.Text = "Del sistema (" + s.Count + ")";
            resumenApps.Text = (Datos.PorJuego ? "Esta es la lista para " + Juegos.Nombre + ". " : "") + (Juegos.EsLol ? "Marcada: se cierra al abrir el cliente de LoL, y en la partida solo se frena." : "Marcada: se frena mientras juegas, y se cierra si pulsas «Cerrar lo que sobra ya» en el Panel.") + " Desmarca las que quieras conservar. Las del sistema, " + (Juegos.EsLol ? "" : "tu juego, ") + "LoL, Vanguard y los controladores nunca se tocan.";
            Iconos(instaladas, exes);
        }

        static ListViewItem Linea(string clave, string nombre, string tipo, App abierta, bool defecto, bool proponer)
        {
            ListViewItem i = new ListViewItem(new string[] { nombre, tipo != "" ? tipo : "Programa", abierta == null ? "" : "Abierta, " + (abierta.Memoria >> 20) + " MB" });
            i.Name = clave; i.ImageKey = clave; i.Tag = defecto;
            i.Checked = Datos.Decision(clave) ?? (defecto || proponer);
            return i;
        }

        // ------------------------------------------------------------------ estado
        Label veredicto, progreso;
        Button buscar, copiar;
        TextBox codigo;
        TableLayoutPanel ayuda;
        FlowLayoutPanel tarjetas;

        Control PaginaEstado()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(veredicto = Tema.Rotulo("¿El juego va lento?", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(progreso = Tema.Rotulo("La revisión mira todo el PC y arregla lo que puede. Tarda menos de un minuto. Mejor con el juego cerrado.", Tema.F(10), Tema.Tenue));
            progreso.MaximumSize = new Size(Tema.P(740), 0);
            buscar = Tema.Boton1("Buscar la causa y solucionarla", true); buscar.Click += delegate { Buscar(false); };
            t.Controls.Add(Fila(buscar));

            ayuda = new TableLayoutPanel();
            ayuda.ColumnCount = 2; ayuda.Dock = DockStyle.Fill; ayuda.Height = Tema.P(112); ayuda.BackColor = Tema.Panel; ayuda.Margin = new Padding(0, 0, Tema.P(8), Tema.P(10)); ayuda.Padding = new Padding(Tema.P(12), Tema.P(8), Tema.P(4), Tema.P(8)); ayuda.Visible = false;
            ayuda.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ayuda.ColumnStyles.Add(new ColumnStyle());
            ayuda.Controls.Add(Tema.Rotulo("¿Sigue lento? Copia este código y envíaselo a quien te pasó el programa.", Tema.Negrita(10), Tema.Texto), 0, 0);
            codigo = new TextBox();
            codigo.Multiline = true; codigo.ReadOnly = true; codigo.ScrollBars = ScrollBars.Vertical; codigo.Dock = DockStyle.Fill; codigo.Font = new Font("Consolas", 8.5f); codigo.BackColor = Tema.Fondo; codigo.ForeColor = Tema.Tenue; codigo.BorderStyle = BorderStyle.None; codigo.Height = Tema.P(62);
            Tema.Oscuro(codigo);
            copiar = Tema.Boton1("Copiar código", true); copiar.Margin = new Padding(Tema.P(10), 0, Tema.P(8), 0);
            copiar.Click += delegate { try { Clipboard.SetText(codigo.Text); copiar.Text = "Copiado"; } catch { copiar.Text = "Prueba otra vez"; } };
            ayuda.Controls.Add(codigo, 0, 1); ayuda.Controls.Add(copiar, 1, 1);
            t.Controls.Add(ayuda);

            tarjetas = new FlowLayoutPanel();
            tarjetas.Dock = DockStyle.Fill; tarjetas.AutoScroll = true; tarjetas.FlowDirection = FlowDirection.TopDown; tarjetas.WrapContents = false; tarjetas.Margin = new Padding(0);
            Tema.Oscuro(tarjetas);
            tarjetas.Resize += delegate { Acomodar(); };
            t.Controls.Add(tarjetas);
            Filas(t, "----*");
            return t;
        }

        void Acomodar()
        {
            int a = tarjetas.ClientSize.Width - (tarjetas.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth) - Tema.P(4);
            if (a < 200) return;
            tarjetas.SuspendLayout();
            foreach (Control c in tarjetas.Controls) ((Tarjeta)c).Acomodar(a);
            tarjetas.ResumeLayout();
        }

        /// <param name="solo">true: lo lanza el programa tras una partida lenta, y avisa al terminar.</param>
        void Buscar(bool solo)
        {
            if (!buscar.Enabled) return;
            buscar.Enabled = false; ayuda.Visible = false;
            veredicto.Text = "Buscando la causa";
            while (tarjetas.Controls.Count > 0) tarjetas.Controls[0].Dispose();
            Diagnostico d = new Diagnostico(delegate(string s) { EnVentana(delegate { progreso.Text = "Revisando: " + s + "..."; }); });
            d.SoloSiLibre = solo;
            Thread h = new Thread(delegate()
            {
                d.Hacer();
                d.Solucionar();
                string texto = d.Codigo(vigilante.Cerradas);
                try { File.WriteAllText(Path.Combine(Datos.Carpeta, "codigo.txt"), texto, Encoding.UTF8); } catch { }
                EnVentana(delegate
                {
                    List<Hallazgo> quedan = d.Pendientes;
                    int hechos = d.Lista.FindAll(delegate(Hallazgo x) { return x.Hecho != null; }).Count;
                    tarjetas.SuspendLayout();
                    foreach (Hallazgo x in d.Lista) tarjetas.Controls.Add(new Tarjeta(x));
                    tarjetas.ResumeLayout();
                    string arregle = hechos == 0 ? "" : hechos + (hechos == 1 ? " cosa arreglada. " : " cosas arregladas. ");
                    Hallazgo causa = quedan.Find(delegate(Hallazgo x) { return !x.Sintoma; });
                    veredicto.Text = causa != null ? causa.Titulo : quedan.Count == 0 ? "No queda nada por arreglar" : "Sin una causa clara";
                    progreso.Text = arregle + (quedan.Count == 0 ? "Juega una partida y mira si ya va mejor." : causa == null ? "Copia el código de abajo y envíaselo a quien te pasó el programa." : "Lo que queda está abajo, lo más importante primero: pulsa su botón o sigue lo que dice.");
                    codigo.Text = texto.Replace("\n", "\r\n"); copiar.Text = "Copiar código"; ayuda.Visible = true;
                    buscar.Text = "Buscar otra vez"; buscar.Enabled = true;
                    Acomodar();
                    if (solo && Config.LolAbierto()) Datos.Poner("revisar", true);          // se quedo a medias: otro dia
                    else if (solo) Aviso("Estado", Juegos.Corto + " fue lento: ya hay un diagnóstico", arregle + (causa != null ? causa.Titulo + ". " : "") + "Haz clic para verlo.", ToolTipIcon.Info);
                });
            });
            h.IsBackground = true; h.SetApartmentState(ApartmentState.MTA); h.Start();
        }

        void Terminada(Resumen r)
        {
            serieVieja = null;
            Cuentas();
            if (r.Media > 0 && r.Segundos >= 300)
                Aviso(r.SinTocar ? "Panel" : "Estado", "Partida terminada: " + r.Media.ToString("0") + " FPS de media",
                    r.SinTocar ? "En esta no se cerró nada, a propósito, para poder comparar. Las siguientes van con todo activado."
                    : (r.Causa != "" ? "Lo que más la frenó: " + r.Causa + ". " : "") + (r.Media < 50 ? "Haz clic aquí para buscar la causa." : "Haz clic aquí para ver el detalle."), ToolTipIcon.Info);
            if (r.Media <= 0 || r.Segundos < 600 || r.SinTocar) return;      // una de control va peor a proposito: no se cambia nada por ella
            // Se bajan graficos por la media de FPS, salvo que buena parte de la partida la frenara otra cosa.
            int veces;
            r.Causas.TryGetValue(r.Causa, out veces);
            bool ajeno = System.Text.RegularExpressions.Regex.IsMatch(r.Causa, "^(otro programa|poca memoria|el disco|el portátil|el antivirus|Windows)") && veces * 2 > r.Segundos / 10;
            if (r.Juego == Juegos.LOL && Config.Nivel > 0 && Config.LosDeshizo())
            {
                Datos.Anotar("El cliente de LoL deshizo los gráficos rápidos. Se aplicarán con LoL cerrado.");
                Datos.Poner("gráficos con LoL cerrado", true); Datos.Poner("bajar_a", Config.Nivel); Datos.Poner("reponer", true);
            }
            else if (r.Topado && r.Media < OBJETIVO)
                Aviso("Panel", "El juego está limitado a " + r.Media.ToString("0") + " FPS", "No lo frena tu PC. Quita la sincronización vertical o sube el límite de FPS en los ajustes de video del juego.", ToolTipIcon.Info);
            else if (r.Juego == Juegos.Clave && !ajeno && Datos.Si("bajar", true) && Graficos.Hay && Graficos.Nivel < TopeSolo && r.Media < OBJETIVO) Datos.Poner(Pendiente, Graficos.Nivel + 1);
            if (r.Media < 50 || r.Trabas * 10 > r.Segundos / 10) Datos.Poner("revisar", true);
        }

        DateTime otraVez;
        const int OBJETIVO = 70;                                    // FPS que se buscan en una partida normal

        /// <summary>
        /// Hasta donde puede bajar los graficos por su cuenta. La resolucion (nivel 2) cambia el modo de la pantalla y
        /// se nota mucho: solo si el usuario lo permite. A mano siempre se puede elegir cualquiera.
        /// </summary>
        static int TopeSolo { get { return Datos.Si("resolución", false) ? 2 : 1; } }

        /// <summary>Nivel de graficos que espera a que se pueda poner, aparte para cada juego.</summary>
        static string Pendiente { get { return Juegos.EsLol ? "bajar_a" : "bajar_a " + Juegos.Clave; } }

        /// <summary>Entre partida y partida, tambien con el cliente abierto: deja el juego preparado para la siguiente.</summary>
        void EntrePartidas()
        {
            if (DateTime.UtcNow < otraVez) return;
            otraVez = DateTime.UtcNow.AddSeconds(15);               // se llama cada dos segundos y esto lee archivos
            if (!Graficos.Hay) return;
            if (Datos.Si("bajar", true) && !Graficos.Decidido && Datos.Texto(Pendiente, "") == "")
            {
                // No hace falta esperar a otra partida mala: se mira como iban las anteriores.
                double s = 0;
                List<Partida> h = Historia.Jugadas(6);
                foreach (Partida p in h) s += p.Fps;
                if (h.Count > 0 && s / h.Count < OBJETIVO) Datos.Poner(Pendiente, 1);          // el nivel 1 no toca la resolución
            }
            if (Juegos.EsLol && Config.Nivel > 0 && Datos.Texto("gráficos lista", "") != Config.LISTA && Datos.Texto(Pendiente, "") == "") { Datos.Poner(Pendiente, Config.Nivel); Datos.Poner("reponer", true); }
            int n;
            if (int.TryParse(Datos.Texto(Pendiente, ""), out n) && n > 0 && (Datos.Si("bajar", true) || Datos.Si("reponer", false)) && !Graficos.Estorba())
            {
                Datos.Poner(Pendiente, ""); Datos.Poner("reponer", false);
                string r;
                try { r = Graficos.Poner(n); }
                catch (Exception e) { Graficos.Dejar(); Datos.Anotar("No se pudieron cambiar los gráficos de " + Juegos.Nombre + ": " + e.Message); return; }
                EnVentana(delegate { Aviso("Ajustes", "Gráficos ajustados", r + " Es para pasar de " + OBJETIVO + " FPS. Puedes volver atrás en Ajustes.", ToolTipIcon.Info); });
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
                Datos.Anotar(quiere ? "El cliente de LoL se cerrará mientras juegas y volverá al terminar." : "El cliente de LoL seguirá abierto mientras juegas.");
                return;
            }
            cierraLol = quiere;
            if (!quiere || avisadoCierra) return;
            avisadoCierra = true;
            EnVentana(delegate { Aviso("Panel", "Cierra LoL una vez para ganar FPS", "Cierra el cliente de LoL del todo y vuelve a abrirlo. Así gastará menos procesador mientras juegas.", ToolTipIcon.Info); });
        }

        /// <summary>Con el juego del todo cerrado: busca por que fue lenta la ultima partida.</summary>
        void Desocupado()
        {
            if ((DateTime.UtcNow - vigilante.OciosoDesde).TotalMinutes < 3) return;        // puede estar a punto de abrir el juego
            string hoy = DateTime.Now.ToString("yyyy-MM-dd");
            // Con el PC libre es el momento de actualizarse: nunca jugando ni con el cliente abierto.
            if (Novedades.Nueva != null && Datos.Si("actualizarse", true) && !Config.LolAbierto() && !Nativo.PantallaCompleta()) { Novedades.Actualizarse(); return; }
            if (!Datos.Si("revisar", false) || Datos.Texto("revisado", "") == hoy) return;      // una vez al dia basta
            if (Nativo.PantallaCompleta() || Vigilante.RiotArrancando(Foto.Tomar())) return;    // se juega a otra cosa o se abre Riot
            Datos.Poner("revisar", false); Datos.Poner("revisado", hoy);
            EnVentana(delegate { Buscar(true); });
        }

        // ------------------------------------------------------------------ sala de voz
        TextBox codigoSala;
        Label cuentaSala, diceSala;
        FlowLayoutPanel salas;

        Control PaginaSala()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Sala de voz", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(Largo("Para hablar, compartir la pantalla, escribir y enviar archivos a otras personas que tengan el programa.", Tema.F(10), 10));
            t.Controls.Add(cuentaSala = Tema.Rotulo("", Tema.Negrita(11), Tema.Texto)); cuentaSala.Margin = new Padding(0, 0, 0, Tema.P(12));

            salas = new FlowLayoutPanel(); salas.AutoSize = true; salas.MaximumSize = new Size(Tema.P(740), 0); salas.Margin = new Padding(0, 0, 0, Tema.P(12));
            t.Controls.Add(salas);

            t.Controls.Add(Tema.Rotulo("Código de una sala", Tema.F(10), Tema.Texto));
            codigoSala = Campo(20); codigoSala.AccessibleName = "Código de una sala"; codigoSala.CharacterCasing = CharacterCasing.Upper;
            Button unirse = Tema.Boton1("Unirse", false), musica = Tema.Boton1("Solo música", false);
            diceSala = Tema.Rotulo("", Tema.F(10), Tema.Aviso); diceSala.Margin = new Padding(Tema.P(4), Tema.P(6), 0, 0);
            t.Controls.Add(Fila(codigoSala, unirse, diceSala));
            t.Controls.Add(Largo("El código lo da el administrador. Solo hay que ponerlo una vez: la sala se queda en esta lista.", Tema.F(9.5f), 16));
            t.Controls.Add(Largo("Al entrar ya se puede hablar. Se usan los audífonos si hay unos conectados, y el micrófono y los altavoces del equipo solo si no los hay. La supresión de ruido, los volúmenes y la tecla para hablar están en Configuración, dentro de la sala.", Tema.F(9.5f), 16));
            t.Controls.Add(Fila(musica));
            t.Controls.Add(Largo("Abre el buscador y las listas de canciones sin entrar en ninguna sala ni usar el micrófono.", Tema.F(9.5f), 0));
            musica.Click += delegate { AbrirSala("#musica", null); };
            unirse.Click += delegate
            {
                string c = codigoSala.Text.Trim();
                if (c == "") { diceSala.Text = "Falta el código."; codigoSala.Focus(); return; }
                unirse.Enabled = false; diceSala.Text = "Comprobando el código…";
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string[] s;
                    string mal = Cuenta.Unirse(c, out s);
                    EnVentana(delegate { unirse.Enabled = true; diceSala.Text = mal ?? ""; if (mal != null) return; codigoSala.Text = ""; LlenarSala(); AbrirSala("", s); });
                });
            };
            codigoSala.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; unirse.PerformClick(); } };
            return t;
        }
        void AbrirSala(string que, string[] sala) { try { diceSala.Text = Sala.Abrir(que, sala) ?? ""; } catch (Exception e) { diceSala.Text = "No se pudo abrir: " + e.Message; } }
        void LlenarSala()
        {
            cuentaSala.Text = Cuenta.Nombre + "   " + Cuenta.Codigo;
            salas.SuspendLayout();
            while (salas.Controls.Count > 0) salas.Controls[0].Dispose();
            foreach (string[] s in Cuenta.Salas)
            {
                string[] esta = s;
                Button b = Tema.Boton1("Entrar a " + s[1], true); b.UseMnemonic = false; b.Font = Tema.F(11); b.Margin = new Padding(0, 0, Tema.P(8), Tema.P(8));
                b.Click += delegate { AbrirSala("", esta); };
                salas.Controls.Add(b);
            }
            if (Cuenta.Salas.Count == 0) salas.Controls.Add(Tema.Rotulo(Cuenta.Admin ? "Todavía no hay ninguna sala. Se crean en Administración." : "Todavía no hay ninguna sala.", Tema.F(10), Tema.Tenue));
            salas.ResumeLayout();
        }
        static Label Largo(string texto, Font f, int abajo)
        {
            Label l = Tema.Rotulo(texto, f, Tema.Tenue);
            l.MaximumSize = new Size(Tema.P(720), 0); l.Margin = new Padding(0, 0, 0, Tema.P(abajo));
            return l;
        }
        static TextBox Campo(int largo)
        {
            TextBox c = new TextBox();
            c.MaxLength = largo; c.Width = Tema.P(300); c.Font = Tema.F(11); c.BackColor = Tema.Panel; c.ForeColor = Tema.Texto; c.BorderStyle = BorderStyle.FixedSingle; c.Margin = new Padding(0, 0, Tema.P(8), Tema.P(8));
            return c;
        }

        // ------------------------------------------------------------------ ajustes
        ComboBox graficos;
        CheckBox bajar, ligero, wifi, resolucion, solo, comparar, porJuego, reabrir;
        Label deQuien;
        TextBox registro;
        Control deLol, deCuenta;
        Label cuenta;

        Control PaginaAjustes()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Ajustes", Tema.Negrita(20), Tema.Texto));
            Label g = deQuien = Tema.Rotulo("", Tema.F(10), Tema.Texto);
            g.Margin = new Padding(0, Tema.P(5), Tema.P(8), 0);
            graficos = new ComboBox();
            graficos.DropDownStyle = ComboBoxStyle.DropDownList; graficos.FlatStyle = FlatStyle.Flat; graficos.BackColor = Tema.Panel; graficos.ForeColor = Tema.Texto; graficos.Width = Tema.P(300);
            graficos.Items.AddRange(new object[] { "Sin cambios", "Rápidos (más FPS)", "Rápidos y con menos resolución (imagen más pequeña)" });
            graficos.SelectionChangeCommitted += delegate
            {
                string r;
                int antes = Graficos.Nivel;
                try { r = Graficos.Poner(graficos.SelectedIndex); } catch (Exception e) { r = "No se pudo: " + e.Message; }
                if (r.StartsWith("Gráficos"))
                {
                    Datos.Poner(Pendiente, "");
                    // Elegir la resolución a mano manda: se respeta la decisión y no se deshace ni se rehace sola.
                    if (graficos.SelectedIndex == 2 || Graficos.Nivel < 2) { Datos.Poner("resolución", graficos.SelectedIndex == 2); cargando = true; resolucion.Checked = graficos.SelectedIndex == 2; cargando = false; }
                    if (Graficos.Nivel < antes) { bajar.Checked = false; r += " Ya no se bajarán solos."; }
                }
                LlenarAjustes();
                MessageBox.Show(this, r, Text);
            };
            t.Controls.Add(deLol = Fila(g, graficos));
            bajar = Tema.Casilla("Bajar los gráficos del juego lo necesario para pasar de 70 FPS", Datos.Si("bajar", true));
            bajar.CheckedChanged += delegate { Datos.Poner("bajar", bajar.Checked); };
            t.Controls.Add(bajar);
            resolucion = Tema.Casilla("Permitir bajar también la resolución (la imagen se ve más pequeña; sin esto no se toca nunca)", Datos.Si("resolución", false));
            resolucion.CheckedChanged += delegate
            {
                Datos.Poner("resolución", resolucion.Checked);
                if (cargando) return;
                // Al quitarlo, la resolución vuelve a la tuya en cuanto se pueda; al ponerlo, no se baja hasta que haga falta.
                if (!resolucion.Checked && Graficos.Nivel > 1) { Datos.Poner(Pendiente, 1); Datos.Poner("reponer", true); }
            };
            t.Controls.Add(resolucion);
            ligero = Tema.Casilla("Cerrar la ventana del cliente de LoL mientras juegas (gana procesador; vuelve a abrirse al terminar)", Datos.Si("cliente ligero", true));
            ligero.CheckedChanged += delegate { Datos.Poner("cliente ligero", ligero.Checked); };
            t.Controls.Add(ligero);
            wifi = Tema.Casilla("Que el Wi-Fi no busque otras redes mientras juegas (evita tirones de internet)", Datos.Si("wifi", true));
            wifi.CheckedChanged += delegate { Datos.Poner("wifi", wifi.Checked); };
            t.Controls.Add(wifi);
            porJuego = Tema.Casilla("Recordar una lista de programas distinta para cada juego (si no, la misma lista vale para todos)", Datos.PorJuego);
            porJuego.CheckedChanged += delegate { Datos.Poner("por juego", porJuego.Checked); };
            t.Controls.Add(porJuego);
            reabrir = Tema.Casilla("Volver a abrir al terminar de jugar los programas que se cerraron para la partida", Datos.Si("reabrir", false));
            reabrir.CheckedChanged += delegate { Datos.Poner("reabrir", reabrir.Checked); };
            t.Controls.Add(reabrir);
            comparar = Tema.Casilla("Si faltan partidas para comparar los FPS con el programa y sin él, jugar alguna (tres como mucho) sin cerrar nada", Datos.Si("comparar", true));
            comparar.CheckedChanged += delegate { Datos.Poner("comparar", comparar.Checked); };
            t.Controls.Add(comparar);
            solo = Tema.Casilla("Instalar la versión nueva automáticamente cuando la haya (con el juego cerrado; Windows pedirá permiso)", Datos.Si("actualizarse", true));
            solo.CheckedChanged += delegate { Datos.Poner("actualizarse", solo.Checked); };
            t.Controls.Add(solo);
            cuenta = Tema.Rotulo("", Tema.F(10), Tema.Texto); cuenta.Margin = new Padding(0, Tema.P(6), Tema.P(10), 0);
            Button sale = Tema.Boton1("Cerrar sesión", false);
            sale.Click += delegate
            {
                if (MessageBox.Show(this, "Para volver a usar el programa en este equipo habrá que entrar otra vez con el nombre y la contraseña.", Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
                sale.Enabled = false;
                ThreadPool.QueueUserWorkItem(delegate { Cuenta.Salir(); EnVentana(delegate { sale.Enabled = true; }); });
            };
            t.Controls.Add(deCuenta = Fila(cuenta, sale)); deCuenta.Margin = new Padding(0, Tema.P(8), 0, 0);
            Label h = Tema.Rotulo("Lo que ha hecho el programa", Tema.Negrita(11), Tema.Texto); h.Margin = new Padding(0, Tema.P(12), 0, Tema.P(6));
            t.Controls.Add(h);
            registro = new TextBox();
            Tema.Oscuro(registro);
            registro.Multiline = true; registro.ReadOnly = true; registro.ScrollBars = ScrollBars.Vertical; registro.Dock = DockStyle.Fill; registro.BackColor = Tema.Panel; registro.ForeColor = Tema.Tenue; registro.BorderStyle = BorderStyle.None; registro.Margin = new Padding(0, 0, Tema.P(8), Tema.P(10));
            t.Controls.Add(registro);
            Button q = Tema.Boton1("Deshacer todo y desinstalar", false);
            q.Click += delegate { Process.Start(Assembly.GetExecutingAssembly().Location, "--quitar"); };
            t.Controls.Add(Fila(q));
            Filas(t, "------------*-");
            return t;
        }

        void LlenarAjustes()
        {
            deLol.Visible = bajar.Visible = Graficos.Hay;
            resolucion.Visible = Graficos.Hay;
            ligero.Visible = Lol.Carpeta != null;
            deCuenta.Visible = Sala.Hay; cuenta.Text = "Cuenta: " + Cuenta.Nombre + "   " + Cuenta.Codigo;
            deQuien.Text = "Gráficos de " + Juegos.Corto + ":";
            cargando = true;                                        // poner los valores no cuenta como decisión del usuario
            graficos.SelectedIndex = Math.Max(0, Math.Min(2, Graficos.Nivel));
            resolucion.Checked = Datos.Si("resolución", false);
            solo.Checked = Datos.Si("actualizarse", true);
            comparar.Checked = Datos.Si("comparar", true);
            porJuego.Checked = Datos.PorJuego;
            reabrir.Checked = Datos.Si("reabrir", false);
            ligero.Checked = Datos.Si("cliente ligero", true);
            cargando = false;
            try { registro.Text = File.Exists(Datos.RutaRegistro) ? File.ReadAllText(Datos.RutaRegistro, Encoding.UTF8) : "Todavía nada."; } catch { }
            registro.SelectionStart = registro.TextLength;
            registro.ScrollToCaret();
        }

        void Anotado(string l) { EnVentana(delegate { if (registro.Visible) registro.AppendText(l + "\r\n"); }); }

        protected override void Dispose(bool d)
        {
            if (d) { Datos.Anotado -= Anotado; Inventario.Leido -= Leido; Cuenta.Cambio -= CambiaCuenta; reloj.Dispose(); bandeja.Dispose(); if (medidor != null) medidor.Dispose(); }
            base.Dispose(d);
        }
    }
}
