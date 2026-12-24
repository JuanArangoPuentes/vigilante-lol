using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Asistente de instalacion: bienvenida, permisos, carpeta, copia y final.</summary>
    class Instalador : Form
    {
        readonly Panel[] paginas = new Panel[5];
        readonly Button atras = Tema.Boton1("Atrás", false), sigue = Tema.Boton1("Siguiente", true), cancela = Tema.Boton1("Cancelar", false);
        readonly CheckBox acepto = Tema.Casilla("Le doy permiso para hacer todo esto", false), escritorio = Tema.Casilla("Crear un acceso directo en el escritorio", true), abrir = Tema.Casilla("Abrir " + Datos.NOMBRE, true);
        readonly TextBox carpeta = new TextBox();
        readonly ProgressBar barra = new ProgressBar();
        Label paso, pega, final;
        int en;
        bool instalando;
        readonly string antes = Instalacion.Instalada;

        bool sinPermiso;                                // se le pidio y dijo que no
        Label admin;

        /// <param name="conPermiso">viene de pulsar «Dar permiso»: sigue donde lo dejo.</param>
        public Instalador(bool conPermiso)
        {
            using (Graphics g = CreateGraphics()) Tema.Escala = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Instalar " + Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(10);
            ClientSize = new Size(Tema.P(720), Tema.P(460)); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }
            Tema.Barra(this);

            PictureBox foto = new PictureBox();
            foto.SetBounds(0, 0, Tema.P(250), ClientSize.Height);
            foto.Paint += delegate(object o, PaintEventArgs e)
            {
                // Se recorta para llenar la columna sin deformar la imagen.
                float alto = Tema.Logo.Height, ancho = alto * foto.Width / foto.Height;
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(Tema.Logo, foto.ClientRectangle, new RectangleF(Math.Max(0, (Tema.Logo.Width - ancho) * 0.3f), 0, ancho, alto), GraphicsUnit.Pixel);
            };
            Controls.Add(foto);

            for (int i = 0; i < paginas.Length; i++)
            {
                FlowLayoutPanel p = new FlowLayoutPanel();
                p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false;
                p.SetBounds(foto.Width + Tema.P(26), Tema.P(24), ClientSize.Width - foto.Width - Tema.P(50), ClientSize.Height - Tema.P(90));
                p.Visible = false; Controls.Add(p); paginas[i] = p;
            }
            bool actualiza = antes != null;
            Titulo(0, actualiza ? "Actualizar " + Datos.NOMBRE : Datos.NOMBRE);
            Parrafo(0, actualiza ? "Ya lo tienes instalado. Voy a poner la versión " + Novedades.Version + " y conservar tus ajustes." : "Dedica todo el PC al juego que elijas: cierra lo que no hace falta, le da prioridad total y te dice por qué va lento.");
            Parrafo(0, "Solo trabaja cuando tú lo abres. Pulsa Siguiente para continuar.");

            Titulo(1, "Permisos");
            Parrafo(1, "Para funcionar necesita:");
            foreach (string t in new string[] { "Ver qué programas hay y cerrar los que elijas al jugar.", "Dar prioridad al juego, poner la energía al máximo y pausar servicios de Windows mientras juegas. Al terminar lo devuelve todo.", "Leer los registros de rendimiento del juego.", "Mirar en GitHub si hay una versión nueva y medir tu conexión con un ping. No envía datos tuyos." }) Parrafo(1, "•  " + t);
            admin = Parrafo(1, "");
            paginas[1].Controls.Add(acepto);
            acepto.CheckedChanged += delegate { Ver(); };

            Titulo(2, "Dónde se instala");
            Parrafo(2, "Elige la carpeta o deja la que viene.");
            TableLayoutPanel fila = new TableLayoutPanel();
            fila.ColumnCount = 2; fila.Width = paginas[2].Width - Tema.P(4); fila.Height = Tema.P(40);
            fila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); fila.ColumnStyles.Add(new ColumnStyle());
            carpeta.Text = antes ?? Instalacion.Defecto; carpeta.Dock = DockStyle.Fill; carpeta.BackColor = Tema.Panel; carpeta.ForeColor = Tema.Texto; carpeta.BorderStyle = BorderStyle.FixedSingle; carpeta.Margin = new Padding(0, Tema.P(4), Tema.P(8), 0);
            Button examina = Tema.Boton1("Examinar...", false);
            examina.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.Description = "Dentro se creará la carpeta «" + Datos.NOMBRE + "»."; d.SelectedPath = Path.GetDirectoryName(carpeta.Text);
                    if (d.ShowDialog(this) == DialogResult.OK) carpeta.Text = Path.GetFileName(d.SelectedPath) == Datos.NOMBRE ? d.SelectedPath : Path.Combine(d.SelectedPath, Datos.NOMBRE);
                }
            };
            fila.Controls.Add(carpeta, 0, 0); fila.Controls.Add(examina, 1, 0);
            paginas[2].Controls.Add(fila);
            pega = Parrafo(2, "");
            carpeta.TextChanged += delegate { Ver(); };
            paginas[2].Controls.Add(escritorio);

            Titulo(3, "Instalando");
            paso = Parrafo(3, "");
            barra.Width = paginas[3].Width - Tema.P(10); barra.Height = Tema.P(18); barra.Style = ProgressBarStyle.Continuous;
            paginas[3].Controls.Add(barra);

            Titulo(4, "Listo");
            final = Parrafo(4, "");
            paginas[4].Controls.Add(abrir);

            FlowLayoutPanel pie = new FlowLayoutPanel();
            pie.FlowDirection = FlowDirection.RightToLeft; pie.SetBounds(foto.Width, ClientSize.Height - Tema.P(56), ClientSize.Width - foto.Width - Tema.P(12), Tema.P(46));
            pie.Controls.AddRange(new Control[] { cancela, sigue, atras });
            Controls.Add(pie);
            atras.Click += delegate { en--; Ver(); };
            cancela.Click += delegate { Close(); };
            sigue.Click += delegate { Seguir(); };
            AcceptButton = sigue;
            if (conPermiso) { acepto.Checked = true; en = 2; }
            Ver();
        }

        void Titulo(int p, string t)
        {
            Label l = Tema.Rotulo(t, Tema.Negrita(18), Tema.Texto);
            l.MaximumSize = new Size(paginas[p].Width - Tema.P(8), 0); l.Margin = new Padding(-Tema.P(3), 0, 0, Tema.P(12));
            paginas[p].Controls.Add(l);
        }
        Label Parrafo(int p, string t)
        {
            Label l = Tema.Rotulo(t, Tema.F(10), Tema.Tenue);
            l.MaximumSize = new Size(paginas[p].Width - Tema.P(8), 0); l.Margin = new Padding(0, 0, 0, Tema.P(8));
            paginas[p].Controls.Add(l);
            return l;
        }

        void Ver()
        {
            for (int i = 0; i < paginas.Length; i++) paginas[i].Visible = i == en;
            string no = en == 2 ? Instalacion.Pega(carpeta.Text) : null;
            if (pega != null && en == 2)
            {
                long libre = 0;
                try { libre = new DriveInfo(carpeta.Text.Substring(0, 1)).AvailableFreeSpace >> 30; } catch { }
                pega.Text = no ?? "Ocupa menos de 1 MB. Libre en ese disco: " + libre + " GB.";
                pega.ForeColor = no == null ? Tema.Tenue : Tema.Aviso;
            }
            bool pedir = en == 1 && Permisos.PuedeSubir;
            if (admin != null && en == 1)
            {
                admin.Text = Datos.EsAdmin ? "Permiso de administrador: concedido." : pedir ? (sinPermiso ? "No se dio el permiso, y sin él no se puede instalar. " : "") + "Al pulsar el botón, Windows te pedirá el permiso de administrador. Pulsa «Sí»."
                    : "Sin permiso de administrador funciona a medias: no podrá pausar servicios ni medir los FPS de todos los juegos.";
                admin.ForeColor = Datos.EsAdmin ? Tema.Bien : pedir && !sinPermiso ? Tema.Texto : Tema.Aviso;
            }
            atras.Visible = en == 1 || en == 2; cancela.Visible = en < 3;
            sigue.Visible = en != 3; sigue.Text = en == 2 ? (antes != null ? "Actualizar" : "Instalar") : en == 4 ? "Terminar" : pedir ? "Dar permiso de administrador" : "Siguiente";
            sigue.Enabled = en == 1 ? acepto.Checked : no == null;
        }

        void Seguir()
        {
            if (en == 4) { Close(); return; }
            if (en == 1 && Permisos.PuedeSubir)
            {
                if (Permisos.Subir(new string[] { "--con-permiso" })) { Close(); return; }
                sinPermiso = true;
                Ver();
                return;
            }
            en++;
            Ver();
            if (en != 3) return;
            instalando = true;
            string donde = carpeta.Text.TrimEnd('\\');
            bool conEscritorio = escritorio.Checked;
            Thread h = new Thread(delegate()
            {
                string error = null;
                try { Instalacion.Instalar(donde, conEscritorio, delegate(int n, string t) { Invoke(new MethodInvoker(delegate { barra.Value = n; paso.Text = t + "..."; })); }); }
                catch (Exception e) { error = e.Message; }
                Invoke(new MethodInvoker(delegate
                {
                    instalando = false;
                    en = 4;
                    final.Text = error == null ? "Está en el menú Inicio y, si lo marcaste, en el escritorio. Ábrelo antes de jugar: se queda junto al reloj mientras juegas." : "No se pudo instalar: " + error;
                    if (error != null) { abrir.Checked = false; abrir.Visible = false; final.ForeColor = Tema.Grave; }
                    Ver();
                }));
            });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (instalando && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (en == 4 && abrir.Checked) Process.Start(Path.Combine(Instalacion.Instalada, Instalacion.EXE));
            else Instalacion.NoDejarRastro();
        }

        // ---------------------------------------------------------------- sin ventana
        public static int Silencio(string carpeta) { return Silencio(carpeta, false); }

        /// <param name="abrir">true: al terminar vuelve a abrir el programa. Lo usa la actualizacion automatica.</param>
        public static int Silencio(string carpeta, bool abrir)
        {
            try
            {
                carpeta = carpeta.StartsWith("--") ? Instalacion.Instalada ?? Instalacion.Defecto : carpeta;
                string no = Instalacion.Pega(carpeta);
                if (no != null) throw new IOException(no);
                Instalacion.Instalar(carpeta, true, delegate { });
                if (abrir) Process.Start(Path.Combine(Instalacion.Instalada ?? carpeta, Instalacion.EXE)).Dispose();
                return 0;
            }
            catch (Exception e) { Datos.Anotar("No se pudo instalar: " + e.Message); return 1; }
        }

        public static int Quitar(bool silencio)
        {
            if (!silencio)
            {
                if (MessageBox.Show("Windows y tus juegos vuelven a como estaban y se quita " + Datos.NOMBRE + ". ¿Seguro?", Datos.NOMBRE, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
                while (Config.LolAbierto())
                    if (MessageBox.Show("Cierra LoL y su cliente para devolver también sus opciones.", Datos.NOMBRE, MessageBoxButtons.RetryCancel, MessageBoxIcon.Information) != DialogResult.Retry) return 1;
            }
            for (string j; (j = Graficos.Abierto()) != null; )
                if (silencio || MessageBox.Show("Cierra " + j + " para devolver sus gráficos.", Datos.NOMBRE, MessageBoxButtons.RetryCancel, MessageBoxIcon.Information) != DialogResult.Retry) return 1;
            string carpeta = Instalacion.Instalada ?? Instalacion.Defecto, no = Instalacion.Quitar();
            if (!silencio) MessageBox.Show(no == "" ? "Quitado. Todo quedó como antes." : "Quitado. Esto no se pudo devolver: " + no, Datos.NOMBRE);
            Instalacion.Borrar(carpeta);
            return 0;
        }
    }
}