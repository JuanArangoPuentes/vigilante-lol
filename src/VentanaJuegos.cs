using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Una pestaña: su nombre y, si es la abierta, una raya de acento debajo.</summary>
    class Pestana : Button
    {
        bool elegida, encima;
        public Pestana(string texto)
        {
            Text = texto; Font = Tema.Letra(11.5f); FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; UseMnemonic = false; Margin = Padding.Empty;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        public bool Elegida { get { return elegida; } set { if (elegida == value) return; elegida = value; Invalidate(); } }
        public int Ancho { get { return TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width + Tema.P(20); } }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); encima = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); encima = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(encima && !elegida ? Tema.Boton : Tema.Fondo)) g.FillRectangle(b, ClientRectangle);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, Tema.P(1), Width, Height - Tema.P(3)), elegida || encima ? Tema.Texto : Tema.Tenue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (SolidBrush b = new SolidBrush(elegida ? Tema.Acento : Tema.Borde)) g.FillRectangle(b, 0, Height - Tema.P(elegida ? 3 : 1), Width, Tema.P(elegida ? 3 : 1));
            if (Focused && ShowFocusCues) using (Pen l = new Pen(Tema.Texto, Tema.P(2))) g.DrawRectangle(l, Tema.P(1), Tema.P(1), Width - Tema.P(3), Height - Tema.P(6));
        }
    }

    /// <summary>Unas cuantas cifras grandes en fila, cada una con su nombre debajo.</summary>
    class Cifras : Control
    {
        string[][] datos = new string[0][];             // valor, nombre, y "x" si va en acento
        public Cifras() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); BackColor = Tema.Fondo; }
        public void Poner(params string[][] d)
        {
            datos = d;
            AccessibleName = string.Join(", ", Array.ConvertAll<string[], string>(d, delegate(string[] x) { return x[1] + ": " + x[0]; }));
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            const TextFormatFlags F = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            int x = 0, pie = Tema.P(18);
            for (int i = 0; i < datos.Length; i++)
            {
                Font f = Tema.Cifra(i == 0 ? 54 : 36), nombre = Tema.Letra(10);
                Size v = TextRenderer.MeasureText(datos[i][0], f, Size.Empty, F), t = TextRenderer.MeasureText(datos[i][1], nombre, Size.Empty, F);
                TextRenderer.DrawText(g, datos[i][0], f, new Rectangle(x, 0, v.Width + Tema.P(4), Height - pie), datos[i].Length > 2 ? Tema.Acento : Tema.Texto, F | TextFormatFlags.Bottom);
                TextRenderer.DrawText(g, datos[i][1], nombre, new Point(x, Height - pie), Tema.Tenue, F);
                x += Math.Max(v.Width, t.Width) + Tema.P(34);
            }
        }
    }

    /// <summary>Las paginas Juego, Aplicaciones y Partidas.</summary>
    partial class Ventana
    {
        /// <summary>Los iconos se sacan de los .exe por detras y se van poniendo a tandas: con cientos de programas tardan unos segundos.</summary>
        readonly Dictionary<string, Image> iconos = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        void Iconos(ListView l, Dictionary<string, string> exes)
        {
            List<KeyValuePair<string, string>> faltan = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> e in exes) if (!iconos.ContainsKey(e.Key)) faltan.Add(e);
            if (faltan.Count == 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, Image> listos = new Dictionary<string, Image>(); Stopwatch t = Stopwatch.StartNew();
                for (int n = 0; n < faltan.Count; n++)
                {
                    try { using (Icon i = Icon.ExtractAssociatedIcon(faltan[n].Value)) listos[faltan[n].Key] = i.ToBitmap(); } catch { }
                    if (listos.Count == 0 || (n < faltan.Count - 1 && t.ElapsedMilliseconds < 250)) continue;
                    Dictionary<string, Image> van = listos; listos = new Dictionary<string, Image>(); t.Restart();
                    EnVentana(delegate { foreach (KeyValuePair<string, Image> i in van) iconos[i.Key] = i.Value; l.Invalidate(); });
                }
            });
        }

        /// <summary>El icono y el nombre de un programa, en la primera columna.</summary>
        /// <param name="sin">El dibujo que se pone si no tiene icono, o mientras se lee.</param>
        void ConIcono(Graphics g, Rectangle r, ListViewItem i, int lado, string sin, Font f, Color c)
        {
            Image m;
            int l = Tema.P(lado), x = l + Tema.P(12);
            Rectangle sitio = new Rectangle(r.Left, r.Top + (r.Height - l) / 2, l, l);
            if (iconos.TryGetValue(i.Name, out m)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(m, sitio); }
            else Trazo.Icono(g, sin, lado * .8f, sitio, Tema.Filo);
            Celda(g, new Rectangle(r.Left + x, r.Top, r.Width - x, r.Height), i.Text, f, c, false);
        }
        static void Celda(Graphics g, Rectangle r, string t, Font f, Color c, bool derecha)
        {
            Trazo.Centro(g, t, f, r, c, derecha ? 1 : -1);
        }

        // ------------------------------------------------------------------ juego
        Tabla juegos;
        Boton prioridad;
        Label tituloJuego, deJuego;

        Hoja PaginaJuego()
        {
            tituloJuego = Hoja.Titulo("¿Qué juego tiene toda la prioridad?");
            deJuego = Hoja.Gris("Estos son los juegos que hay en el equipo. Al abrir el elegido, todo lo demás le cede el paso.");
            juegos = new Tabla(360, 200, 150); juegos.AltoFila = 44; juegos.Estira = 0; juegos.MultiSelect = false; juegos.HideSelection = false;
            juegos.Celda = delegate(Graphics g, Rectangle r, ListViewItem i, int c)
            {
                bool este = i.SubItems[2].Text != "";
                if (c == 0) ConIcono(g, r, i, 28, "\uE7FC", este ? Tema.Negrita(12) : Tema.F(10.5f), Tema.Texto);
                else Celda(g, r, i.SubItems[c].Text, c == 2 ? Tema.Negrita(11) : Tema.F(9.75f), c == 2 ? Tema.Acento : Tema.Tenue, c == 2);
            };
            prioridad = new Boton("Dar prioridad total", true); prioridad.Visible = false;
            Boton otro = new Boton("Añadir otro juego…", false);
            MethodInvoker elige = delegate
            {
                if (juegos.SelectedItems.Count == 0 || juegos.SelectedItems[0].Name == Juegos.Clave) return;
                Juegos.Elegir(juegos.SelectedItems[0].Name);
                serieVieja = null;
                LlenarJuegos();
            };
            prioridad.Click += delegate { elige(); };
            juegos.DoubleClick += delegate { elige(); };
            juegos.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = true; elige(); } };
            juegos.SelectedIndexChanged += delegate { VerPrioridad(); };
            otro.Click += delegate { OtroJuego(); };
            Hoja h = new Hoja(delegate(int w, int a)
            {
                int y = Hoja.Pon(deJuego, 0, Hoja.Pon(tituloJuego, 0, 0, w) + Tema.P(2), w) + Tema.P(12), abajo = a - otro.Height;
                juegos.SetBounds(0, y, w, Math.Max(Tema.P(60), abajo - y - Tema.P(12)));
                int x = 0;
                if (puedeDar) { prioridad.Location = new Point(0, abajo); x = prioridad.Right + Tema.P(8); }
                otro.Location = new Point(x, abajo);
            });
            h.Controls.AddRange(new Control[] { tituloJuego, deJuego, juegos, prioridad, otro });
            return h;
        }
        bool puedeDar;
        void VerPrioridad()
        {
            bool si = juegos.SelectedItems.Count > 0 && juegos.SelectedItems[0].Name != Juegos.Clave;
            if (si == puedeDar) return;
            puedeDar = prioridad.Visible = si;
            paginas["Juego"].Acomodar();
        }

        void OtroJuego()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Busca el programa del juego"; d.Filter = "Programas (*.exe)|*.exe";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (Reglas.EsRutaDeRiot(d.FileName)) { Cuadro.Decir(this, "Los juegos de Riot no se añaden a mano: League of Legends, VALORANT y Teamfight Tactics aparecen solos en la lista cuando están instalados."); return; }
                // Lo que esta en su carpeta se toma por el juego y no se cierra: en Descargas o en el Escritorio hay de todo.
                if (!Inventario.CarpetaPropia(d.FileName)) { Cuadro.Decir(this, "Ese programa está suelto en una carpeta donde hay más cosas. Pon el juego en una carpeta propia y vuelve a elegirlo."); return; }
                Datos.Poner("juego a mano", Datos.Texto("juego a mano", "") + "|" + d.FileName);
                Inventario.Renovar(); 
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();        // si justo se estaba leyendo, esa lectura no lo trae: se pide otra
                t.Interval = 4000; t.Tick += delegate { t.Dispose(); Inventario.Renovar(); }; t.Start();
            }
        }

        void LlenarJuegos()
        {
            Dictionary<string, string> exes = new Dictionary<string, string>();
            string estaba = juegos.SelectedItems.Count > 0 ? juegos.SelectedItems[0].Name : Juegos.Clave;
            juegos.BeginUpdate(); juegos.Items.Clear();
            foreach (string[] j in Juegos.Lista())
            {
                ListViewItem i = new ListViewItem(new string[] { j[1], j[2], j[0].Equals(Juegos.Clave, StringComparison.OrdinalIgnoreCase) ? "Prioridad total" : "" });
                i.Name = j[0]; i.Selected = j[0].Equals(estaba, StringComparison.OrdinalIgnoreCase);
                juegos.Items.Add(i);
                if (j[3] != null) exes[j[0]] = j[3];
            }
            juegos.EndUpdate();
            VerPrioridad();
            Iconos(juegos, exes);
        }

        // ------------------------------------------------------------------ aplicaciones
        Tabla instaladas, sistema;
        Pestana verInstaladas, verSistema;
        Boton empezar;
        Label tituloApps, resumenApps, piePrimera;

        Hoja PaginaAplicaciones()
        {
            tituloApps = Hoja.Titulo("Qué se quita para jugar"); resumenApps = Hoja.Gris("Buscando las aplicaciones de este equipo…");
            verInstaladas = new Pestana("Instaladas"); verSistema = new Pestana("Del sistema"); verInstaladas.Elegida = true;
            Boton todas = new Boton("Marcar todas", false), ninguna = new Boton("Quitar todas", false);
            todas.Alto = ninguna.Alto = 28;
            todas.Click += delegate { Marcar(true); }; ninguna.Click += delegate { Marcar(false); };
            instaladas = new Tabla(360, 200, 170); instaladas.AltoFila = 34; instaladas.Estira = 0; instaladas.CheckBoxes = true; instaladas.AccessibleName = "Aplicaciones instaladas";
            sistema = new Tabla(330, 400); sistema.AltoFila = 30; sistema.Estira = 1; sistema.Visible = false; sistema.AccessibleName = "Aplicaciones del sistema";
            instaladas.Celda = delegate(Graphics g, Rectangle r, ListViewItem i, int c)
            {
                if (c == 0) ConIcono(g, r, i, 22, "\uECAA", Tema.F(10), i.Checked ? Tema.Texto : Tema.Tenue);
                else Celda(g, r, i.SubItems[c].Text, Tema.F(9.5f), c == 2 && i.Checked ? Tema.Texto : Tema.Tenue, c == 2);
            };
            Action<bool> ver = delegate(bool mias) { verInstaladas.Elegida = instaladas.Visible = todas.Enabled = ninguna.Enabled = mias; verSistema.Elegida = sistema.Visible = !mias; };
            verInstaladas.Click += delegate { ver(true); }; verSistema.Click += delegate { ver(false); };
            instaladas.ItemChecked += delegate(object o, ItemCheckedEventArgs e) { if (!cargando) Anota(e.Item); };
            empezar = new Boton("Así está bien: empezar", true); empezar.Alto = 48; empezar.Visible = primera;
            piePrimera = Hoja.Gris("Hasta pulsar el botón no se toca nada. La lista se puede cambiar cuando se quiera."); piePrimera.TextAlign = ContentAlignment.MiddleLeft; piePrimera.Visible = primera;
            empezar.Click += delegate
            {
                foreach (ListViewItem i in instaladas.Items) Guardar(i);
                primera = false; empezar.Visible = piePrimera.Visible = false;
                Datos.Poner("aceptada " + Instalacion.Usuario, true);
                Ir("Panel");
            };
            Hoja h = new Hoja(delegate(int w, int a)
            {
                int y = Hoja.Pon(resumenApps, 0, Hoja.Pon(tituloApps, 0, 0, w) + Tema.P(2), w) + Tema.P(10), alto = Tema.P(34), x = verInstaladas.Ancho;
                verInstaladas.SetBounds(0, y, x, alto); verSistema.SetBounds(x, y, verSistema.Ancho, alto);
                ninguna.Location = new Point(w - ninguna.Width, y + Tema.P(2)); todas.Location = new Point(ninguna.Left - todas.Width - Tema.P(8), y + Tema.P(2));
                y += alto + Tema.P(6);
                int abajo = primera ? a - empezar.Height - Tema.P(12) : a;
                instaladas.SetBounds(0, y, w, Math.Max(Tema.P(60), abajo - y)); sistema.Bounds = instaladas.Bounds;
                if (!primera) return;
                empezar.Location = new Point(0, a - empezar.Height);
                piePrimera.SetBounds(empezar.Right + Tema.P(14), empezar.Top, w - empezar.Right - Tema.P(14), empezar.Height);
            });
            h.Controls.AddRange(new Control[] { tituloApps, resumenApps, verInstaladas, verSistema, todas, ninguna, instaladas, sistema, empezar, piePrimera });
            return h;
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
            Dictionary<string, bool?> varios = new Dictionary<string, bool?>();          // se guardan de una vez: el archivo se escribe entero
            cargando = true; instaladas.BeginUpdate();
            foreach (ListViewItem i in instaladas.Items)
            {
                i.Checked = si;
                bool? ahora = primera && !si ? false : si == (bool)i.Tag ? (bool?)null : si;
                if (Datos.Decision(i.Name) != ahora) varios[i.Name] = ahora;
            }
            instaladas.EndUpdate(); cargando = false;
            if (varios.Count > 0) Datos.Decidir(varios);
        }

        void Leido()
        {
            EnVentana(delegate
            {
                if (pagina == "Aplicaciones") LlenarAplicaciones();
                if (pagina == "Juego") LlenarJuegos();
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
            HashSet<string> vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Proc p in foto)                                // lo de Windows que esta en marcha
            {
                if (p.Sesion != Reglas.MiSesion || Reglas.EsDeRiot(p) || p.Ruta == null || !p.Ruta.StartsWith(Reglas.Windows, StringComparison.OrdinalIgnoreCase)) continue;
                string n = Reglas.Ficha(p.Ruta)[1];
                if (vistos.Add(n.Length > 2 ? n : p.Nombre)) s.Add(new ListViewItem(new string[] { n.Length > 2 ? n : p.Nombre, Inventario.WINDOWS }));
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
            resumenApps.Text = (Datos.PorJuego ? "Esta es la lista para " + Juegos.Nombre + ". " : "")
                + (Juegos.EsLol ? "Marcada: se cierra al abrir el cliente de LoL, y en la partida solo se frena." : "Marcada: se frena mientras se juega, y se cierra con «Cerrar lo que sobra ya», en el Panel.")
                + " Desmarca las que quieras conservar. Las del sistema nunca se cierran; algunas solo ceden el paso mientras se juega o con LoL abierto. LoL, Vanguard y los controladores no se cierran ni se frenan.";
            paginas["Aplicaciones"].Acomodar();
            Iconos(instaladas, exes);
        }

        static ListViewItem Linea(string clave, string nombre, string tipo, App abierta, bool defecto, bool proponer)
        {
            ListViewItem i = new ListViewItem(new string[] { nombre, tipo != "" ? tipo : "Programa", abierta == null ? "" : "Abierta, " + (abierta.Memoria >> 20) + " MB" });
            i.Name = clave; i.Tag = defecto;
            i.Checked = Datos.Decision(clave) ?? (defecto || proponer);
            return i;
        }

        // ------------------------------------------------------------------ partidas
        Label tituloPartidas, dePartidas, pieUna;
        Cifras cifras;
        Fajos fajos;
        Tabla partidas;
        Curva deUna;
        List<Jugada> jugadas = new List<Jugada>();

        Hoja PaginaPartidas()
        {
            tituloPartidas = Hoja.Titulo("Partidas"); dePartidas = Hoja.Gris(""); pieUna = Hoja.Rotulo("");
            cifras = new Cifras(); fajos = new Fajos(); deUna = new Curva(); deUna.Vacia = "De esta partida no se guardaron los FPS.";
            partidas = new Tabla(132, 80, 72, 160, 72, 220); partidas.AltoFila = 30; partidas.Estira = 5; partidas.MultiSelect = false; partidas.HideSelection = false; partidas.AccessibleName = "Partidas";
            partidas.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            string[] nombres = { "Fecha", "FPS medio", "Mínimo", "De mínimo a medio", "Tirones", "Lo que más la frenó" };
            for (int i = 0; i < nombres.Length; i++) partidas.Columns[i].Text = nombres[i];
            partidas.Celda = CeldaPartida;
            partidas.SelectedIndexChanged += delegate { if (!cargando && partidas.SelectedIndices.Count > 0) VerPartida(partidas.SelectedIndices[0]); };
            fajos.Elige += delegate(int i) { VerPartida(i); };
            Hoja h = new Hoja(delegate(int w, int a)
            {
                int y = Hoja.Pon(dePartidas, 0, Hoja.Pon(tituloPartidas, 0, 0, w) + Tema.P(2), w) + Tema.P(8), hueco = Tema.P(10);
                cifras.SetBounds(0, y, w, Tema.P(72)); y = cifras.Bottom + hueco;
                // La curva solo cuando queda sitio para ella y para unas cuantas filas.
                bool cabe = a - y > Tema.P(400), justa = a - y < Tema.P(300);
                fajos.SetBounds(0, y, w, justa ? Tema.P(104) : Tema.P(150)); y = fajos.Bottom + hueco;
                int abajo = cabe ? a - Tema.P(134) : a;
                partidas.SetBounds(0, y, w, Math.Max(Tema.P(60), abajo - y - (cabe ? hueco : 0)));
                pieUna.Visible = deUna.Visible = cabe;
                if (cabe) { pieUna.SetBounds(0, abajo, w, Tema.P(24)); deUna.SetBounds(0, abajo + Tema.P(24), w, a - abajo - Tema.P(24)); }
            });
            h.Controls.AddRange(new Control[] { tituloPartidas, dePartidas, cifras, fajos, partidas, pieUna, deUna });
            return h;
        }

        static string Dia(DateTime f)
        {
            double d = (DateTime.Today - f.Date).TotalDays;
            CultureInfo es = CultureInfo.GetCultureInfo("es-ES");
            string t = d == 0 ? "Hoy" : d == 1 ? "Ayer" : d > 1 && d < 7 ? f.ToString("dddd", es) : f.ToString("d MMM", es).TrimEnd('.');
            return char.ToUpper(t[0]) + t.Substring(1) + f.ToString(" HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>Que freno mas una partida. La frase de relleno no es una causa.</summary>
        static string Causa(Jugada j)
        {
            if (j.Abierto == false) return "El programa estaba cerrado";
            if (j.Modo == "sin") return "Jugada sin cerrar nada, para comparar";
            if (j.Causa == "" || j.Causa == Historia.RELLENO) return j.Abierto == null ? "" : "Nada en especial";
            return char.ToUpper(j.Causa[0]) + j.Causa.Substring(1);
        }

        /// <summary>Se leen por detras: en LoL salen de sus registros, que son muchos.</summary>
        void LlenarPartidas()
        {
            string de = Juegos.Clave;
            bool mide = Juegos.SeMide;
            dePartidas.Text = mide ? "Las últimas partidas de " + Juegos.Nombre + (Juegos.EsLol ? ", según los registros del propio juego." : ", medidas por el programa.") : "En " + Juegos.Nombre + " no se miden los FPS" + (Juegos.DeRiot ? "." : ": hace falta el permiso de administrador.");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Jugada> l;
                try { l = Balance.Jugadas(); } catch (Exception e) { Datos.Anotar("No se pudieron leer las partidas: " + e.Message); return; }
                EnVentana(delegate { if (de == Juegos.Clave) PonerPartidas(l); });
            });
        }
        void PonerPartidas(List<Jugada> l)
        {
            jugadas = l;
            DateTime hoy = DateTime.Now;
            double suma = 0, mejor = 0, peor = 0;
            int n = 0;
            foreach (Jugada j in l)
                if ((hoy - j.Fecha).TotalDays <= 7) { n++; suma += j.Fps; mejor = Math.Max(mejor, j.Fps); peor = peor == 0 ? j.Fps : Math.Min(peor, j.Fps); }
            Func<double, string> c = delegate(double d) { return d > 0 ? d.ToString("0") : "--"; };
            cifras.Poner(new string[] { c(n == 0 ? 0 : suma / n), "FPS de media esta semana" }, new string[] { c(mejor), "Mejor", "x" }, new string[] { c(peor), "Peor" }, new string[] { n.ToString(), n == 1 ? "Partida esta semana" : "Partidas esta semana" });
            fajos.Poner(l);
            cargando = true;
            partidas.BeginUpdate(); partidas.Items.Clear();
            foreach (Jugada j in l) { ListViewItem i = new ListViewItem(new string[] { Dia(j.Fecha), j.Fps.ToString("0"), j.Minimo > 0 ? j.Minimo.ToString("0") : "--", "", j.Tirones.ToString(), Causa(j) }); i.Tag = j; partidas.Items.Add(i); }
            partidas.EndUpdate();
            cargando = false;
            VerPartida(l.Count > 0 ? 0 : -1);
            paginas["Partidas"].Acomodar();
        }

        /// <summary>La misma partida elegida en los tres sitios: el grafico, la tabla y la curva.</summary>
        void VerPartida(int i)
        {
            fajos.Elegida = i;
            Jugada j = i >= 0 && i < jugadas.Count ? jugadas[i] : null;
            pieUna.Text = j == null ? "" : "FPS de la partida: " + Dia(j.Fecha).ToLower();
            deUna.Puntos = j == null ? new double[0] : j.Serie;
            if (j == null || (partidas.SelectedIndices.Count > 0 && partidas.SelectedIndices[0] == i)) return;
            cargando = true;
            partidas.SelectedIndices.Clear(); partidas.Items[i].Selected = partidas.Items[i].Focused = true; partidas.EnsureVisible(i);
            cargando = false;
        }

        void CeldaPartida(Graphics g, Rectangle r, ListViewItem i, int c)
        {
            Jugada j = (Jugada)i.Tag;
            if (c == 3)                                             // de donde a donde se movieron los FPS, en una escala de 0 a 120
            {
                Rectangle z = new Rectangle(r.Left, r.Top + r.Height / 2, r.Width - Tema.P(14), 1);
                double tope = Math.Max(120, Math.Ceiling(j.Fps / 60) * 60);
                using (Pen l = new Pen(Tema.Borde)) { g.DrawLine(l, z.Left, z.Top, z.Right, z.Top); for (double v = 60; v < tope; v += 60) { int x = z.Left + (int)(v / tope * z.Width); g.DrawLine(l, x, z.Top - Tema.P(3), x, z.Top + Tema.P(3)); } }
                if (j.Minimo <= 0) return;
                int de = z.Left + (int)(Math.Min(j.Minimo, j.Fps) / tope * z.Width), a = z.Left + (int)(j.Fps / tope * z.Width);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, 200, 200))) g.FillRectangle(b, de, z.Top - Tema.P(3), Math.Max(Tema.P(3), a - de), Tema.P(7));
                return;
            }
            bool nada = c == 5 && (j.Abierto != true || j.Modo == "sin" || i.SubItems[5].Text == "Nada en especial");
            Celda(g, r, i.SubItems[c].Text, c == 1 ? Tema.Negrita(12) : c == 2 || c == 4 ? Tema.Letra(11) : Tema.F(9.75f), c == 2 || nada || (c == 4 && j.Tirones == 0) ? Tema.Tenue : Tema.Texto, false);
        }
    }
}
