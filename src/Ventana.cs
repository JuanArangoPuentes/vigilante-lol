using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    static class Tema
    {
        public static readonly Color Fondo = Color.FromArgb(18, 21, 26), Panel = Color.FromArgb(27, 31, 38), Borde = Color.FromArgb(44, 50, 60),
            Texto = Color.FromArgb(233, 236, 240), Tenue = Color.FromArgb(160, 168, 180), Bien = Color.FromArgb(70, 190, 140),
            Aviso = Color.FromArgb(232, 170, 60), Grave = Color.FromArgb(235, 100, 88), Boton = Color.FromArgb(38, 98, 78);
        public static float Escala = 1;
        public static int P(int px) { return (int)Math.Round(px * Escala); }
        public static Font F(float t) { return new Font("Segoe UI", t); }
        public static Font Negrita(float t) { return new Font("Segoe UI Semibold", t); }

        public static Button Boton1(string t, bool fuerte)
        {
            Button b = new Button();
            b.Text = t; b.FlatStyle = FlatStyle.Flat; b.ForeColor = Texto; b.BackColor = fuerte ? Boton : Panel;
            b.FlatAppearance.BorderColor = fuerte ? Bien : Borde; b.FlatAppearance.MouseOverBackColor = fuerte ? Color.FromArgb(48, 118, 94) : Borde;
            b.AutoSize = true; b.Padding = new Padding(P(8), P(3), P(8), P(3)); b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false; b.Margin = new Padding(0, 0, P(8), 0);
            return b;
        }
        /// <summary>Barras de desplazamiento oscuras, como el resto.</summary>
        public static void Oscuro(Control c)
        {
            c.HandleCreated += delegate { try { Nativo.SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
        }
        public static Label Rotulo(string t, Font f, Color c)
        {
            Label l = new Label();
            l.Text = t; l.Font = f; l.ForeColor = c; l.AutoSize = true; l.Margin = new Padding(0, 0, 0, P(6)); l.UseMnemonic = false;
            return l;
        }
    }

    /// <summary>Un resultado del diagnostico, con su boton para arreglarlo si lo hay.</summary>
    class Tarjeta : Panel
    {
        readonly Label titulo, detalle;
        readonly Button boton;
        readonly Color color;

        public Tarjeta(Hallazgo h)
        {
            color = h.Nivel == Nivel.Grave ? Tema.Grave : h.Nivel == Nivel.Aviso ? Tema.Aviso : Tema.Bien;
            BackColor = Tema.Panel; Margin = new Padding(0, 0, 0, Tema.P(8)); DoubleBuffered = true;
            titulo = Tema.Rotulo((h.Nivel == Nivel.Grave ? "Grave: " : h.Nivel == Nivel.Aviso ? "Aviso: " : "Bien: ") + h.Titulo, Tema.Negrita(10.5f), Tema.Texto);
            detalle = Tema.Rotulo(h.Detalle, Tema.F(9.5f), Tema.Tenue);
            titulo.AutoSize = detalle.AutoSize = false;
            Controls.Add(titulo); Controls.Add(detalle);
            if (h.Boton == null || h.Arreglo == null) return;
            boton = Tema.Boton1(h.Boton, true);
            Controls.Add(boton);
            boton.Click += delegate
            {
                boton.Enabled = false;
                string r;
                try { r = h.Arreglo(); } catch (Exception e) { r = "No se pudo: " + e.Message; }
                detalle.Text = r; detalle.ForeColor = Tema.Texto;
                boton.Enabled = !r.StartsWith("Listo");
                Datos.Anotar(h.Titulo + " -> " + r);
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

    class Ventana : Form
    {
        readonly Vigilante vigilante;
        readonly NotifyIcon bandeja = new NotifyIcon();
        readonly System.Windows.Forms.Timer reloj = new System.Windows.Forms.Timer();
        readonly Panel contenido = new Panel();
        readonly Dictionary<string, Control> paginas = new Dictionary<string, Control>();
        readonly Dictionary<string, Button> menu = new Dictionary<string, Button>();
        bool salir, primera, cargando;
        readonly bool oculto;

        Label estado, explica, fps, fpsPie, recursos, actividad, progreso;
        CheckBox arranque, bajar;
        ComboBox graficos;
        FlowLayoutPanel tarjetas;
        Button diagnosticar, copiar;
        ListView programas;
        TextBox registro;
        string informe = "";

        public Ventana(Vigilante v, bool oculto)
        {
            vigilante = v; this.oculto = oculto;
            primera = !Datos.Si("visto", false);
            using (Graphics g = CreateGraphics()) Tema.Escala = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Vigilante LoL"; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(9.5f);
            ClientSize = new Size(Tema.P(900), Tema.P(600)); MinimumSize = new Size(Tema.P(760), Tema.P(520)); StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { Icon = SystemIcons.Application; }

            FlowLayoutPanel lado = new FlowLayoutPanel();
            lado.Dock = DockStyle.Left; lado.Width = Tema.P(170); lado.FlowDirection = FlowDirection.TopDown; lado.WrapContents = false; lado.BackColor = Tema.Panel; lado.Padding = new Padding(0, Tema.P(14), 0, 0);
            contenido.Dock = DockStyle.Fill; contenido.Padding = new Padding(Tema.P(24), Tema.P(20), Tema.P(24), Tema.P(16));
            Controls.Add(contenido); Controls.Add(lado);
            Pagina(lado, "Inicio", Inicio()); Pagina(lado, "Diagnóstico", PaginaDiagnostico()); Pagina(lado, "Programas", PaginaProgramas()); Pagina(lado, "Registro", PaginaRegistro());
            Ir(primera ? "Programas" : "Inicio");

            if (Datos.Texto("ultima_media", "") == "")
            {
                List<Partida> h = Lol.Historial(1);                 // que la primera vez ya se vea algo real
                if (h.Count > 0) Datos.Poner("ultima_media", h[0].Fps);
            }
            // Un programa con permisos altos no se entera de que el Explorador se reinicio y perderia su icono.
            try { Nativo.ChangeWindowMessageFilter(Nativo.RegisterWindowMessage("TaskbarCreated"), 1); } catch { }
            bandeja.Icon = Icon; bandeja.Text = "Vigilante LoL"; bandeja.Visible = true;
            bandeja.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Mostrar(); };
            bandeja.BalloonTipClicked += delegate { Mostrar(); };
            ContextMenuStrip m = new ContextMenuStrip();
            m.Items.Add("Abrir", null, delegate { Mostrar(); });
            m.Items.Add("Salir hasta reiniciar", null, delegate { Datos.Poner("salido", Instalacion.Sesion()); Salir(); });
            bandeja.ContextMenuStrip = m;

            Datos.Anotado += Anotado;
            v.Termino += delegate(Resumen r) { EnVentana(delegate { Terminada(r); }); };
            v.Desocupado += AplicarPendiente;
            reloj.Interval = 1000; reloj.Tick += delegate { Refrescar(); }; reloj.Start();
        }

        protected override void SetVisibleCore(bool v)
        {
            base.SetVisibleCore(v && (!oculto || mostrada));        // al arrancar con Windows se queda en la bandeja
        }
        bool mostrada;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int si = 1;
            try { Nativo.DwmSetWindowAttribute(Handle, 20, ref si, 4); } catch { }
        }

        void EnVentana(MethodInvoker f)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(f); } catch (InvalidOperationException) { }
        }

        public void Mostrar()
        {
            mostrada = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }
        public void Salir() { salir = true; Close(); Application.ExitThread(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!salir && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (primera) bandeja.ShowBalloonTip(8000, "Todavía no vigilo", "Falta un paso: haz clic aquí, revisa la lista y pulsa el botón verde.", ToolTipIcon.Warning);
                else if (!Datos.Si("avisado", false))
                {
                    Datos.Poner("avisado", true);
                    bandeja.ShowBalloonTip(6000, "Sigo vigilando", "Estoy aquí, junto al reloj. Haz clic para abrirme.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        // ------------------------------------------------------------------ menu
        void Pagina(FlowLayoutPanel lado, string nombre, Control c)
        {
            Button b = new Button();
            b.Text = nombre; b.TextAlign = ContentAlignment.MiddleLeft; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.FlatAppearance.MouseOverBackColor = Tema.Borde;
            b.Size = new Size(Tema.P(170), Tema.P(42)); b.Margin = new Padding(0); b.Padding = new Padding(Tema.P(18), 0, 0, 0); b.Font = Tema.F(11); b.Cursor = Cursors.Hand;
            b.Click += delegate { Ir(nombre); };
            lado.Controls.Add(b);
            menu[nombre] = b; paginas[nombre] = c;
            c.Dock = DockStyle.Fill; c.Visible = false;
            contenido.Controls.Add(c);
        }

        void Ir(string nombre)
        {
            foreach (KeyValuePair<string, Control> p in paginas)
            {
                p.Value.Visible = p.Key == nombre;
                menu[p.Key].BackColor = p.Key == nombre ? Tema.Fondo : Tema.Panel;
                menu[p.Key].ForeColor = p.Key == nombre ? Tema.Texto : Tema.Tenue;
            }
            if (nombre == "Programas") LlenarProgramas();
            if (nombre == "Registro") LlenarRegistro();
            if (nombre == "Diagnóstico") Acomodar();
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

        // ------------------------------------------------------------------ inicio
        Control Inicio()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(estado = Tema.Rotulo("Vigilando", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(explica = Tema.Rotulo("", Tema.F(10.5f), Tema.Tenue));
            t.Controls.Add(fps = Tema.Rotulo("--", Tema.Negrita(44), Tema.Bien));
            fps.Margin = new Padding(-Tema.P(9), Tema.P(4), 0, 0);           // la letra grande trae hueco a la izquierda
            t.Controls.Add(fpsPie = Tema.Rotulo("", Tema.F(10), Tema.Tenue));
            t.Controls.Add(recursos = Tema.Rotulo("", Tema.F(10), Tema.Texto));
            recursos.Margin = new Padding(0, Tema.P(4), 0, Tema.P(16));

            Button ya = Tema.Boton1("Limpiar ahora", true);
            ya.Click += delegate { if (primera) { Ir("Programas"); return; } vigilante.LimpiarYa(); explica.Text = "Cerrando lo que no hace falta..."; };
            Button d = Tema.Boton1("Buscar por qué va mal", false);
            d.Click += delegate { Ir("Diagnóstico"); if (informe == "") Diagnosticar(); };
            t.Controls.Add(Fila(ya, d));

            Label g = Tema.Rotulo("Gráficos de LoL:", Tema.F(10), Tema.Texto);
            g.Margin = new Padding(0, Tema.P(5), Tema.P(8), 0);
            graficos = new ComboBox();
            graficos.DropDownStyle = ComboBoxStyle.DropDownList; graficos.FlatStyle = FlatStyle.Flat; graficos.BackColor = Tema.Panel; graficos.ForeColor = Tema.Texto; graficos.Width = Tema.P(300);
            graficos.Items.AddRange(new object[] { "Como los tengo", "Rápidos (más FPS)", "Rápidos y con menos resolución" });
            graficos.SelectedIndex = Math.Max(0, Math.Min(2, Config.Nivel));
            graficos.SelectionChangeCommitted += delegate
            {
                string r;
                try { r = Config.Graficos(graficos.SelectedIndex); } catch (Exception e) { r = "No se pudo: " + e.Message; }
                graficos.SelectedIndex = Math.Max(0, Math.Min(2, Config.Nivel));
                MessageBox.Show(this, r, Text);
            };
            t.Controls.Add(Fila(g, graficos));

            bajar = Casilla("Si una partida va mal, bajar los gráficos para la siguiente", Datos.Si("bajar", true));
            bajar.CheckedChanged += delegate { Datos.Poner("bajar", bajar.Checked); };
            arranque = Casilla("Abrir con Windows y vigilar siempre", Instalacion.Activa);
            arranque.CheckedChanged += delegate { if (!cargando) Arranque(arranque.Checked); };
            t.Controls.Add(bajar); t.Controls.Add(arranque);

            actividad = Tema.Rotulo("", Tema.F(9), Tema.Tenue);
            actividad.Margin = new Padding(0, Tema.P(14), 0, 0);
            t.Controls.Add(actividad);
            t.Controls.Add(new Panel());
            return t;
        }

        static CheckBox Casilla(string t, bool si)
        {
            CheckBox c = new CheckBox();
            c.Text = t; c.Checked = si; c.AutoSize = true; c.Margin = new Padding(0, 0, 0, Tema.P(4)); c.Font = Tema.F(10);
            return c;
        }

        void Arranque(bool si)
        {
            try { if (si) Instalacion.Poner(); else Instalacion.Quitar(); }
            catch (Exception e) { MessageBox.Show(this, "No se pudo: " + e.Message, Text); }
            cargando = true; arranque.Checked = Instalacion.Activa; cargando = false;
        }

        void Refrescar()
        {
            Estado e = vigilante.Ahora;
            bandeja.Text = e.Fase == Fase.Partida && e.Fps > 0 ? "Vigilante LoL: " + e.Fps.ToString("0") + " FPS" : "Vigilante LoL";
            if (!Visible) return;
            bool p = e.Fase == Fase.Partida;
            if (primera)
            {
                estado.Text = "Falta un paso";
                explica.Text = "Entra en Programas, revisa la lista y pulsa el botón verde. Hasta entonces no toco nada.";
            }
            else estado.Text = p ? "En partida" : e.Fase == Fase.Cliente ? "LoL abierto" : "Vigilando";
            if (!primera) explica.Text = p ? (e.Motivo != "" ? "Ahora lo frena: " + e.Motivo : "Todo el PC está dedicado a LoL.")
                : e.Fase == Fase.Cliente ? "Estoy cerrando lo que no hace falta, poco a poco." : "Cuando abras LoL me pongo a trabajar. No tienes que hacer nada.";
            string ultima = Datos.Texto("ultima_media", "");
            fps.Text = p ? (e.Fps > 0 ? e.Fps.ToString("0") : "...") : ultima != "" ? Lol.Num(ultima).ToString("0") : "--";
            double v = p ? e.Fps : Lol.Num(ultima);
            fps.ForeColor = v == 0 ? Tema.Tenue : v < 40 ? Tema.Grave : v < 55 ? Tema.Aviso : Tema.Bien;
            string causa = Datos.Texto("ultima_causa", "");
            fpsPie.Text = p ? "FPS ahora" + (e.Media > 0 ? ". Media de la partida: " + e.Media.ToString("0") : ". Se miden a los 15 segundos de partida.")
                : ultima != "" ? "FPS de media en la última partida" + (causa != "" ? ". Lo que más la frenó: " + causa : "") : "Aquí verás los FPS de tus partidas";
            recursos.Text = "Memoria libre: " + (e.RamLibreMB / 1024).ToString("0.0") + " de " + (e.RamTotalMB / 1024).ToString("0") + " GB"
                + (p ? "     Procesador: " + e.Cpu.ToString("0") + "%     Gráfica: " + e.Grafica.ToString("0") + "%" + (e.Limite < 90 ? "     Procesador frenado al " + e.Limite.ToString("0") + "%" : "") : "");
        }

        readonly Queue<string> ultimas = new Queue<string>();
        void Anotado(string l)
        {
            EnVentana(delegate
            {
                ultimas.Enqueue(l);
                while (ultimas.Count > 4) ultimas.Dequeue();
                actividad.Text = string.Join("\r\n", ultimas.ToArray());
                if (registro.Visible) registro.AppendText(l + "\r\n");
            });
        }

        void Terminada(Resumen r)
        {
            if (r.Media <= 0 || r.Segundos < 600) return;
            // Solo se bajan graficos si el problema era dibujar, no internet ni otro programa.
            bool dibujar = r.Causa == "" || r.Causa.StartsWith("la tarjeta") || r.Causa.StartsWith("el procesador") || r.Causa.StartsWith("un momento");
            if (r.Media < 45 && dibujar && bajar.Checked && Config.Nivel < 2) Datos.Poner("bajar_a", Config.Nivel + 1);
        }

        /// <summary>Con LoL del todo cerrado aplica el cambio de graficos que quedo pendiente.</summary>
        void AplicarPendiente()
        {
            int n;
            if (!int.TryParse(Datos.Texto("bajar_a", ""), out n) || n < 1 || Config.LolAbierto()) return;
            Datos.Poner("bajar_a", "");
            string r = Config.Graficos(n);
            EnVentana(delegate
            {
                graficos.SelectedIndex = Math.Max(0, Math.Min(2, Config.Nivel));
                bandeja.ShowBalloonTip(8000, "Gráficos de LoL ajustados", r + " La última partida fue lenta. Puedes volver atrás en Inicio.", ToolTipIcon.Info);
            });
        }

        // ------------------------------------------------------------------ diagnostico
        Control PaginaDiagnostico()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Por qué va mal LoL", Tema.Negrita(20), Tema.Texto));
            t.Controls.Add(progreso = Tema.Rotulo("Reviso el PC entero en menos de un minuto. Mejor con LoL cerrado.", Tema.F(10), Tema.Tenue));
            diagnosticar = Tema.Boton1("Revisar el PC", true); diagnosticar.Click += delegate { Diagnosticar(); };
            copiar = Tema.Boton1("Copiar informe", false); copiar.Enabled = false;
            copiar.Click += delegate { try { Clipboard.SetText(informe); progreso.Text = "Informe copiado. Pégalo en el chat de quien te ayude."; } catch { progreso.Text = "No se pudo copiar. Prueba otra vez."; } };
            t.Controls.Add(Fila(diagnosticar, copiar));
            tarjetas = new FlowLayoutPanel();
            tarjetas.Dock = DockStyle.Fill; tarjetas.AutoScroll = true; tarjetas.FlowDirection = FlowDirection.TopDown; tarjetas.WrapContents = false; tarjetas.Margin = new Padding(0);
            Tema.Oscuro(tarjetas);
            tarjetas.Resize += delegate { Acomodar(); };
            t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.Controls.Add(tarjetas);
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

        void Diagnosticar()
        {
            if (!diagnosticar.Enabled) return;
            diagnosticar.Enabled = copiar.Enabled = false;
            while (tarjetas.Controls.Count > 0) tarjetas.Controls[0].Dispose();
            Diagnostico d = new Diagnostico(delegate(string s) { EnVentana(delegate { progreso.Text = "Revisando: " + s + "..."; }); });
            Thread h = new Thread(delegate()
            {
                d.Hacer();
                EnVentana(delegate
                {
                    informe = d.Informe();
                    try { File.WriteAllText(Path.Combine(Datos.Carpeta, "diagnostico.txt"), informe, Encoding.UTF8); } catch { }
                    int graves = 0, avisos = 0;
                    tarjetas.SuspendLayout();
                    foreach (Hallazgo x in d.Lista) { tarjetas.Controls.Add(new Tarjeta(x)); if (x.Nivel == Nivel.Grave) graves++; else if (x.Nivel == Nivel.Aviso) avisos++; }
                    tarjetas.ResumeLayout();
                    Acomodar();
                    progreso.Text = graves + avisos == 0 ? "No encontré nada malo en el PC." : "Encontré " + (graves > 0 ? graves + (graves == 1 ? " problema grave y " : " problemas graves y ") : "") + avisos + (avisos == 1 ? " aviso." : " avisos.") + " Empieza por arriba.";
                    diagnosticar.Enabled = copiar.Enabled = true;
                });
            });
            h.IsBackground = true; h.SetApartmentState(ApartmentState.MTA); h.Start();
        }

        // ------------------------------------------------------------------ programas
        Control PaginaProgramas()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Qué cierro al jugar", Tema.Negrita(20), Tema.Texto));
            Label l = Tema.Rotulo("Marcado: se cierra al empezar la partida. Sin marcar: se queda. LoL, Riot, Vanguard, Windows, el antivirus y los controladores no salen aquí porque nunca se tocan.", Tema.F(10), Tema.Tenue);
            l.MaximumSize = new Size(Tema.P(640), 0);
            t.Controls.Add(l);
            programas = new ListView();
            Tema.Oscuro(programas);
            programas.View = View.Details; programas.CheckBoxes = true; programas.FullRowSelect = true; programas.BorderStyle = BorderStyle.None; programas.BackColor = Tema.Panel; programas.ForeColor = Tema.Texto;
            programas.Dock = DockStyle.Fill; programas.HeaderStyle = ColumnHeaderStyle.None; programas.Margin = new Padding(0, 0, 0, Tema.P(10));
            programas.Columns.Add("Programa", Tema.P(300)); programas.Columns.Add("Tipo", Tema.P(190)); programas.Columns.Add("Memoria", Tema.P(90), HorizontalAlignment.Right);
            t.Controls.Add(programas);
            t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle());
            Button ok = Tema.Boton1(primera ? "Así está bien: vigila siempre" : "Guardar", true);
            ok.Click += delegate
            {
                Dictionary<string, bool> d = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                foreach (ListViewItem i in programas.Items) if (i.Checked != (bool)i.Tag) d[i.Name] = i.Checked;
                Datos.Decidir(d);
                if (primera)
                {
                    primera = false; ok.Text = "Guardar";
                    Datos.Poner("visto", true);
                    arranque.Checked = true;
                }
                Ir("Inicio");
            };
            t.Controls.Add(Fila(ok));
            return t;
        }

        void LlenarProgramas()
        {
            programas.BeginUpdate();
            programas.Items.Clear();
            foreach (App a in App.Lista(Foto.Tomar()))
            {
                string tipo = Reglas.Tipo(a.Nombre);
                ListViewItem i = new ListViewItem(new string[] { a.Titulo, tipo != "" ? tipo : a.Trato == Trato.Conservar ? "Se usa al jugar" : "Otro programa", (a.Memoria >> 20) + " MB" });
                i.Name = a.Nombre;
                i.Checked = a.Trato == Trato.Cerrar || (primera && a.ConVentana && a.Trato == Trato.Frenar && Reglas.Proponer(a.Nombre));
                i.Tag = a.Trato == Trato.Cerrar;                // lo que haria el programa solo
                programas.Items.Add(i);
            }
            programas.EndUpdate();
        }

        // ------------------------------------------------------------------ registro
        Control PaginaRegistro()
        {
            TableLayoutPanel t = Columna();
            t.Controls.Add(Tema.Rotulo("Lo que he hecho", Tema.Negrita(20), Tema.Texto));
            registro = new TextBox();
            Tema.Oscuro(registro);
            registro.Multiline = true; registro.ReadOnly = true; registro.ScrollBars = ScrollBars.Vertical; registro.Dock = DockStyle.Fill; registro.BackColor = Tema.Panel; registro.ForeColor = Tema.Texto; registro.BorderStyle = BorderStyle.None; registro.Margin = new Padding(0, 0, 0, Tema.P(10));
            t.Controls.Add(registro);
            t.RowStyles.Add(new RowStyle()); t.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle());
            Button q = Tema.Boton1("Deshacer todo y quitar del PC", false);
            q.Click += delegate
            {
                if (Config.LolAbierto()) { MessageBox.Show(this, "Cierra LoL y su cliente primero, para devolver también sus opciones.", Text); return; }
                if (MessageBox.Show(this, "Devuelvo Windows y LoL a como estaban y borro este programa. ¿Seguro?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                string r = Instalacion.DeshacerTodo();
                if (r != "") MessageBox.Show(this, "Esto no lo pude devolver: " + r, Text);
                Salir();
                Instalacion.Borrar();
            };
            t.Controls.Add(Fila(q));
            return t;
        }

        void LlenarRegistro()
        {
            try { registro.Text = File.Exists(Datos.RutaRegistro) ? File.ReadAllText(Datos.RutaRegistro, Encoding.UTF8) : "Todavía nada."; } catch { }
            registro.SelectionStart = registro.TextLength;
            registro.ScrollToCaret();
        }

        protected override void Dispose(bool d)
        {
            if (d) { Datos.Anotado -= Anotado; reloj.Dispose(); bandeja.Dispose(); }
            base.Dispose(d);
        }
    }
}
