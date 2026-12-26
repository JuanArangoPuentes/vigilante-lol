using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Asistente de instalacion: bienvenida, permisos, carpeta, copia y final. A la izquierda, la rueda del mago dice en que paso se va.</summary>
    class Instalador : Form
    {
        internal const int ANCHO = 760, ALTO = 520;                     // a escala 1
        const int PIE = 60, FOTO = 340;
        readonly Panel[] paginas = new Panel[5];
        readonly Pasos rueda = new Pasos();
        readonly Panel pie = new Panel();
        readonly Boton atras = new Boton("Atrás", false), sigue = new Boton("Siguiente", true), cancela = new Boton("Cancelar", false), igual = new Boton("Instalar la " + Novedades.Version + " de todos modos", false);
        readonly CheckBox acepto = Tema.Casilla("Permitir todo lo anterior", false), escritorio = Tema.Casilla("Crear un acceso directo en el escritorio", true), abrir = Tema.Casilla("Abrir " + Datos.NOMBRE, true);
        readonly TextBox carpeta;
        readonly Avance barra = new Avance();
        readonly Label paso, pega, fin, final, admin;
        int en, vista = -1;
        bool instalando, fallo, abre;
        readonly string antes, nueva;                   // donde esta instalado, o null; y su version, si es mas nueva que esta
        bool sinPermiso;                                // se le pidio y dijo que no

        /// <param name="conPermiso">viene de pulsar «Dar permiso»: sigue donde lo dejo.</param>
        public Instalador(bool conPermiso) : this(conPermiso, Instalacion.Instalada) { }
        public Instalador(bool conPermiso, string antes)
        {
            this.antes = antes; nueva = antes == null ? null : Novedades.MasNueva(Path.Combine(antes, Instalacion.EXE));
            AutoScaleMode = AutoScaleMode.None;
            Tema.Medir();
            if (!Datos.Simular)                                         // con la letra muy grande y una pantalla baja, el pie quedaria fuera
            {
                Rectangle libre = Screen.FromPoint(MousePosition).WorkingArea;
                Tema.Escala = Math.Max(.75f, Math.Min(Tema.Escala, Math.Min((libre.Width - 16) / (float)ANCHO, (libre.Height - 48 * Tema.Escala) / ALTO)));
            }
            Text = "Instalar " + Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto; Font = Tema.F(10.5f);
            ClientSize = new Size(Tema.P(ANCHO), Tema.P(ALTO)); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }
            Tema.Barra(this);
            GC.KeepAlive(Handle);                                       // ya tiene tamaño y sitio: se crea aqui

            int abajo = ClientSize.Height - Tema.P(PIE), x = Tema.P(FOTO + 24);
            rueda.SetBounds(0, 0, Tema.P(FOTO), abajo);
            for (int i = 0; i < paginas.Length; i++)
            {
                Panel p = paginas[i] = new Panel(); p.Visible = false;
                p.SetBounds(x, Tema.P(20), ClientSize.Width - x - Tema.P(24), abajo - Tema.P(28)); Controls.Add(p);
            }

            bool actualiza = antes != null;
            Titulo(0, nueva != null ? "Ya hay una versión más nueva" : actualiza ? "Actualizar " + Datos.NOMBRE : Datos.NOMBRE);
            Parrafo(0, nueva != null ? "Está puesta la versión " + nueva + " y este instalador es el de la " + Novedades.Version + ": no hace falta instalar nada."
                : actualiza ? "Ya está instalado. Se va a poner la versión " + Novedades.Version + " y se conservan tus ajustes." : "Versión " + Novedades.Version + ". Dedica todo el PC al juego que elijas.");
            if (nueva != null) Parrafo(0, "Si aun así se instala la " + Novedades.Version + ", la " + nueva + " no volverá a ponerse sola.");
            else
            {
                List<string> que = new List<string>(new string[] { "Antes de jugar cierra las aplicaciones que elijas, y durante la partida frena lo que sobra.", "Da prioridad al juego y pone la energía al máximo. Al terminar, Windows vuelve a como estaba.", "Mide los FPS de cada partida y dice por qué va lento." });
                if (Sala.Hay) que.Add("Sala de voz con chat, pantalla compartida y música.");
                paginas[0].Controls.Add(new Vinetas(Tema.F(10), que.ToArray()));
                Parrafo(0, "Se abre solo al encender el PC, sin ventana, y se queda junto al reloj.");
            }

            Titulo(1, "Permisos");
            Parrafo(1, "Para funcionar necesita:");
            Vinetas v = new Vinetas(Tema.F(9.75f), "Abrirse solo al encender el PC, sin preguntar cada vez.", "Ver qué programas hay, cerrar los que elijas al jugar y leer los registros de rendimiento del juego.", "Dar prioridad al juego, poner la energía al máximo y pausar servicios de Windows al jugar. Al terminar lo devuelve todo.",
                "Bajar los gráficos del juego si va por debajo de 70 FPS, cerrar la ventana del cliente de LoL durante la partida y evitar que el Wi-Fi busque redes. Se cambia en Ajustes.",
                "Mirar en GitHub si hay una versión nueva y medir tu conexión." + (Sala.Hay ? " La cuenta, el chat y las listas van al servidor de la sala. La música se pide a YouTube y a Spotify." : " No envía datos personales."));
            v.Hueco = 6; paginas[1].Controls.Add(v);
            admin = Parrafo(1, "");
            paginas[1].Controls.Add(acepto);
            acepto.CheckedChanged += delegate { Ver(); };

            Titulo(2, "Dónde se instala");
            Parrafo(2, "Elige la carpeta o deja la que viene.");
            Campo hueco = new Campo(0, "Carpeta"); carpeta = hueco.Caja; carpeta.Text = antes ?? Instalacion.Defecto;
            Boton examina = new Boton("Examinar…", false); examina.Alto = 34;
            Panel fila = new Panel(); Size b = examina.PreferredSize;
            fila.Size = new Size(paginas[2].Width, b.Height); examina.SetBounds(fila.Width - b.Width, 0, b.Width, b.Height); hueco.SetBounds(0, 0, examina.Left - Tema.P(8), b.Height);
            fila.Controls.Add(hueco); fila.Controls.Add(examina); paginas[2].Controls.Add(fila);
            examina.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.Description = "Dentro se creará la carpeta «" + Datos.NOMBRE + "»."; d.SelectedPath = Instalacion.Madre(carpeta.Text);
                    if (d.ShowDialog(this) == DialogResult.OK) carpeta.Text = Path.GetFileName(d.SelectedPath) == Datos.NOMBRE ? d.SelectedPath : Path.Combine(d.SelectedPath, Datos.NOMBRE);
                }
            };
            pega = Parrafo(2, "");
            carpeta.TextChanged += delegate { Ver(); };
            paginas[2].Controls.Add(escritorio);
            escritorio.Checked = !actualiza || Instalacion.EnEscritorio;          // si se quito, no vuelve

            Titulo(3, actualiza ? "Actualizando" : "Instalando");
            barra.Height = Tema.P(12); paginas[3].Controls.Add(barra);
            paso = Parrafo(3, "");

            fin = Titulo(4, "");
            final = Parrafo(4, "");
            paginas[4].Controls.Add(abrir);

            pie.BackColor = Tema.Panel; pie.SetBounds(0, abajo, ClientSize.Width, Tema.P(PIE));
            pie.Paint += delegate(object o, PaintEventArgs e) { using (SolidBrush q = new SolidBrush(Tema.Borde)) e.Graphics.FillRectangle(q, 0, 0, pie.Width, Trazo.Raya); };
            pie.Controls.AddRange(new Control[] { cancela, sigue, atras, igual });
            sigue.TabIndex = 0; atras.TabIndex = 1; igual.TabIndex = 2; cancela.TabIndex = 3;
            Controls.Add(pie); Controls.Add(rueda);
            atras.Click += delegate { en = en == 4 ? 2 : en - 1; Ver(); };
            igual.Click += delegate { en = 1; Ver(); };
            cancela.Click += delegate { Close(); };
            sigue.Click += delegate { Seguir(); };
            AcceptButton = sigue;
            if (conPermiso) { acepto.Checked = true; en = 2; }
            Ver();
        }

        Label Titulo(int p, string t) { Label l = Hoja.Titulo(t); l.Margin = new Padding(0, 0, 0, Tema.P(6)); paginas[p].Controls.Add(l); return l; }
        Label Parrafo(int p, string t) { Label l = Hoja.Gris(t); l.Margin = new Padding(0, 0, 0, Tema.P(10)); paginas[p].Controls.Add(l); return l; }

        /// <summary>Una cosa debajo de otra, cada una con el alto que necesite.</summary>
        static void Apilar(Panel p)
        {
            int y = 0, w = p.Width;
            foreach (Control c in p.Controls)
            {
                Label l = c as Label; Vinetas v = c as Vinetas;
                if (l != null) { Hoja.Pon(l, 0, y, w); if (l.Text != "") y = l.Bottom + l.Margin.Bottom; continue; }
                Size s = c is CheckBox ? c.GetPreferredSize(new Size(w, 0)) : new Size(w, v != null ? v.AltoPara(w) : c.Height);
                c.SetBounds(0, y, s.Width, s.Height); y = c.Bottom + Tema.P(12);
            }
        }

        void Ver()
        {
            string no = en == 2 ? Instalacion.Pega(carpeta.Text) : null;
            if (en == 2)
            {
                long libre = 0;
                try { libre = new DriveInfo(carpeta.Text.Substring(0, 1)).AvailableFreeSpace >> 30; } catch { }
                pega.Text = no ?? "Ocupa menos de 1 MB. Libre en ese disco: " + libre + " GB.";
                pega.ForeColor = no == null ? Tema.Tenue : Tema.Aviso;
            }
            bool pedir = en == 1 && Permisos.PuedeSubir;
            if (en == 1)
            {
                admin.Text = Datos.EsAdmin ? "Permiso de administrador: concedido." : pedir ? sinPermiso ? "Sin el permiso no se puede instalar. Pulsa el botón y, cuando Windows pregunte, «Sí»." : "Al pulsar el botón, Windows te pedirá el permiso de administrador. Pulsa «Sí»."
                    : "Sin permiso de administrador funciona a medias: no podrá pausar servicios ni medir los FPS de todos los juegos.";
                admin.ForeColor = Datos.EsAdmin ? Tema.Bien : pedir && !sinPermiso ? Tema.Tenue : Tema.Aviso;
            }
            bool sobra = en == 0 && nueva != null;                  // ya hay una mas nueva: lo normal es abrirla
            igual.Visible = sobra; atras.Visible = en == 1 || en == 2 || (en == 4 && fallo); cancela.Visible = en < 3 && !sobra; sigue.Visible = en != 3;
            sigue.Text = sobra ? "Abrir el programa" : en == 2 ? (antes != null && nueva == null ? "Actualizar" : "Instalar") : en == 4 ? "Terminar" : pedir ? "Dar permiso de administrador" : "Siguiente";
            sigue.Enabled = en == 1 ? acepto.Checked : no == null;
            int x = pie.Width - Tema.P(24);
            foreach (KeyValuePair<Boton, bool> b in new KeyValuePair<Boton, bool>[] { Con(cancela, en < 3 && !sobra), Con(sigue, en != 3), Con(atras, en == 1 || en == 2 || (en == 4 && fallo)), Con(igual, sobra) })
            {
                if (!b.Value) continue;
                Size s = b.Key.PreferredSize; x -= s.Width; b.Key.SetBounds(x, (pie.Height - s.Height) / 2, s.Width, s.Height); x -= Tema.P(8);
            }
            rueda.Actual = en; Apilar(paginas[en]);
            for (int i = 0; i < paginas.Length; i++) paginas[i].Visible = i == en;
            if (vista == en) return;
            vista = en;                                             // al llegar a una pagina, el teclado va a lo que toca hacer en ella
            if (en == 1 && !acepto.Checked) acepto.Select(); else if (sigue.Visible && sigue.Enabled) sigue.Select();
        }
        static KeyValuePair<Boton, bool> Con(Boton b, bool si) { return new KeyValuePair<Boton, bool>(b, si); }

        void Seguir()
        {
            abre = en == 0 && nueva != null;
            if (en == 4 || abre) { Close(); return; }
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
            string donde = carpeta.Text;
            bool conEscritorio = escritorio.Checked;
            Thread h = new Thread(delegate()
            {
                Exception error = null;
                try
                {
                    Instalacion.Instalar(donde, conEscritorio, delegate(int n, string t) { Invoke(new MethodInvoker(delegate { barra.Valor = n; paso.Text = t + "…"; Apilar(paginas[3]); })); });
                    if (nueva != null) Novedades.Mala = nueva;               // se ha querido volver a esta: que la otra no se ponga sola
                }
                catch (Exception e) { error = e; }
                Invoke(new MethodInvoker(delegate { Fin(error); }));
            });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
        }

        /// <param name="error">Por que no se pudo, o null.</param>
        void Fin(Exception error)
        {
            instalando = false; fallo = error != null; en = 4;
            fin.Text = fallo ? "No se pudo instalar" : "Listo";
            final.Text = fallo ? Motivo(error) : "Está en el menú Inicio y, si lo marcaste, en el escritorio. Desde ahora se abre solo al encender el PC y se queda junto al reloj: no hace falta acordarse de él.";
            final.ForeColor = fallo ? Tema.Grave : Tema.Tenue;
            abrir.Checked = abrir.Visible = !fallo;
            Ver();
        }

        /// <summary>Que ha pasado y que hacer. Con «Atrás» se vuelve a la carpeta.</summary>
        public static string Motivo(Exception e)
        {
            int n = e.HResult & 0xFFFF;                             // el numero de error de Windows
            return e is UnauthorizedAccessException ? "Windows no deja escribir en esa carpeta. Pulsa Atrás y elige otra."
                : n == 112 || n == 39 ? "No queda sitio en el disco. Libera espacio, pulsa Atrás y prueba otra vez."
                : n == 32 || n == 33 ? "Otro programa tiene cogido el archivo, casi siempre el antivirus. Espera un minuto, pulsa Atrás y prueba otra vez."
                : e.Message + " Pulsa Atrás y prueba otra vez.";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (instalando && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (!abre && !(en == 4 && abrir.Checked)) { Instalacion.NoDejarRastro(); return; }
            try { Process.Start(Path.Combine(abre ? antes : Instalacion.Instalada, Instalacion.EXE)).Dispose(); }
            catch (Exception x) { Cuadro.Decir(null, "No se pudo abrir el programa: " + x.Message); }
        }

        // ---------------------------------------------------------------- sin ventana
        /// <param name="abrir">true: al terminar abre el programa y comprueba que funciona. Lo usa la actualizacion automatica.</param>
        public static int Silencio(string carpeta, bool abrir)
        {
            string antes = Instalacion.Instalada;
            try
            {
                if (carpeta.StartsWith("--")) carpeta = antes ?? Instalacion.Defecto;
                string no = Instalacion.Pega(carpeta);
                if (no != null) throw new IOException(no);
                Instalacion.Instalar(carpeta, antes == null || Instalacion.EnEscritorio, delegate { });
                return !abrir || Instalacion.Estrenar(Path.Combine(Instalacion.Normal(carpeta), Instalacion.EXE), 20000, 20, Instalacion.PonerVersion) ? 0 : 1;
            }
            catch (Exception e)
            {
                Datos.Anotar("No se pudo instalar: " + e.Message);
                if (abrir && antes != null) Instalacion.Reabrir(Path.Combine(antes, Instalacion.EXE));          // puede haberse cerrado ya para cambiarlo
                return 1;
            }
        }

        public static int Quitar(bool silencio)
        {
            if (!silencio)
            {
                if (!Cuadro.Preguntar(null, "Windows y tus juegos vuelven a como estaban y se quita " + Datos.NOMBRE + ". ¿Seguro?", "Desinstalar", "Cancelar")) return 1;
                while (Config.LolAbierto()) if (!Cuadro.Preguntar(null, "Cierra LoL y su cliente para devolver también sus opciones.", "Ya está cerrado", "Cancelar")) return 1;
            }
            for (string j; (j = Graficos.Abierto()) != null; ) if (silencio || !Cuadro.Preguntar(null, "Cierra " + j + " para devolver sus gráficos.", "Ya está cerrado", "Cancelar")) return 1;
            string carpeta = Instalacion.Instalada ?? Instalacion.Defecto, no = Instalacion.Quitar();
            if (!silencio) Cuadro.Decir(null, no == "" ? "Quitado. Todo quedó como antes." : "Quitado. Esto no se pudo devolver: " + no);
            Instalacion.Borrar(carpeta);
            return 0;
        }
    }
}