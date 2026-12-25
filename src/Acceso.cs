using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// Lo que se ve hasta entrar con una cuenta, en lugar del programa: crearla, entrar con la que ya se tiene, o avisar de
    /// que se ha olvidado la contraseña. Tambien es lo que ve una cuenta bloqueada.
    /// </summary>
    class Acceso : Panel
    {
        enum Hoja { Crear, Entrar, Olvido, Bloqueada }
        const TextFormatFlags AJUSTE = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        readonly Panel centro = new Panel();
        readonly Foto1 logo = new Foto1(Tema.P(72), Tema.P(12));
        readonly Label titulo, texto, deNombre, deClave, deOtra, dice, aviso;
        readonly TextBox nombre = Campo(24, "Nombre de usuario"), clave = Campo(100, "Contraseña"), otra = Campo(100, "Repetir la contraseña");
        readonly CheckBox ver;
        readonly Button hace, cambia;
        readonly LinkLabel olvido = new LinkLabel();
        Hoja hoja;
        bool trabajando;

        public Acceso()
        {
            Dock = DockStyle.Fill; BackColor = Tema.Fondo; AutoScroll = true; Visible = false;
            titulo = Texto(Tema.Negrita(18), Tema.Texto); texto = Texto(Tema.F(10), Tema.Tenue); dice = Texto(Tema.F(10), Tema.Aviso); aviso = Texto(Tema.F(8.5f), Tema.Tenue);
            deNombre = Texto(Tema.F(9.5f), Tema.Tenue); deClave = Texto(Tema.F(9.5f), Tema.Tenue); deOtra = Texto(Tema.F(9.5f), Tema.Tenue);
            deNombre.Text = "Nombre de usuario"; deClave.Text = "Contraseña"; deOtra.Text = "Repetir la contraseña";
            aviso.Text = "El administrador puede ver el nombre de la cuenta, cuándo se usa el programa, qué versión tiene y en qué sala está, y también el chat de las salas. "
                + "La contraseña no la ve nadie. La voz y la pantalla compartida van cifradas de un equipo a otro y no se guardan.";
            ver = Tema.Casilla("Mostrar la contraseña", false); ver.Font = Tema.F(9.5f); ver.ForeColor = Tema.Tenue;
            hace = Tema.Boton1("", true); cambia = Tema.Boton1("", false);
            olvido.Text = "¿Has olvidado tu contraseña?"; olvido.Font = Tema.F(9.5f); olvido.AutoSize = true; olvido.LinkColor = olvido.ActiveLinkColor = Tema.Texto; olvido.LinkBehavior = LinkBehavior.AlwaysUnderline;
            clave.UseSystemPasswordChar = otra.UseSystemPasswordChar = true;
            ver.CheckedChanged += delegate { clave.UseSystemPasswordChar = otra.UseSystemPasswordChar = !ver.Checked; };
            olvido.LinkClicked += delegate { Poner(Hoja.Olvido); };
            cambia.Click += delegate { Poner(hoja == Hoja.Entrar ? Hoja.Crear : Hoja.Entrar); };
            hace.Click += delegate { Hacer(); };
            foreach (TextBox c in new TextBox[] { nombre, clave, otra }) c.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode != Keys.Enter) return; e.SuppressKeyPress = true; Hacer(); };
            // El orden es tambien el del tabulador.
            centro.Controls.AddRange(new Control[] { logo, titulo, texto, deNombre, nombre, deClave, clave, deOtra, otra, ver, dice, hace, cambia, olvido, aviso });
            Controls.Add(centro);
        }

        static Label Texto(Font f, Color c) { Label l = new Label(); l.AutoSize = false; l.UseMnemonic = false; l.Font = f; l.ForeColor = c; return l; }
        static TextBox Campo(int largo, string para)
        {
            TextBox c = new TextBox();
            c.MaxLength = largo; c.Font = Tema.F(12); c.BackColor = Tema.Panel; c.ForeColor = Tema.Texto; c.BorderStyle = BorderStyle.FixedSingle; c.AccessibleName = para;
            return c;
        }

        /// <summary>Se ensena. Quien ya habia entrado en este equipo encuentra su nombre puesto.</summary>
        public void Mostrar()
        {
            Visible = true; BringToFront();
            if (Cuenta.Bloqueada) { Poner(Hoja.Bloqueada); return; }
            if (nombre.Text == "") nombre.Text = Cuenta.Anterior;
            Poner(Cuenta.Anterior != "" ? Hoja.Entrar : Hoja.Crear);
        }

        void Poner(Hoja h)
        {
            hoja = h;
            bool claves = h == Hoja.Crear || h == Hoja.Entrar;
            titulo.Text = h == Hoja.Crear ? "Crear una cuenta" : h == Hoja.Entrar ? "Entrar" : h == Hoja.Olvido ? "Contraseña olvidada" : "Cuenta bloqueada";
            texto.Text = h == Hoja.Crear ? "Para usar el programa hace falta una cuenta. Se pide una sola vez en este equipo, y con ella se puede entrar también en otros."
                : h == Hoja.Entrar ? "Con la cuenta creada en este equipo o en cualquier otro."
                : h == Hoja.Olvido ? "Se avisa al administrador, que dará un enlace para poner una contraseña nueva."
                : "El administrador ha bloqueado la cuenta " + Cuenta.Nombre + " (" + Cuenta.Codigo + "). Mientras siga así, el programa no hace nada en este equipo.";
            nombre.Visible = deNombre.Visible = h != Hoja.Bloqueada;
            clave.Visible = deClave.Visible = ver.Visible = claves;
            otra.Visible = deOtra.Visible = h == Hoja.Crear;
            olvido.Visible = h == Hoja.Entrar; aviso.Visible = claves;
            hace.Text = h == Hoja.Crear ? "Crear cuenta" : h == Hoja.Entrar ? "Entrar" : h == Hoja.Olvido ? "Avisar al administrador" : "Comprobar otra vez";
            cambia.Text = h == Hoja.Crear ? "Entrar con una cuenta que ya existe" : h == Hoja.Entrar ? "Crear una cuenta nueva" : "Volver"; cambia.Visible = h != Hoja.Bloqueada;
            Decir("", false);
            if (h == Hoja.Bloqueada) return;
            TextBox primero = nombre.Text.Trim() == "" || h == Hoja.Olvido ? nombre : clave;
            if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { primero.Focus(); }));
        }

        void Decir(string t, bool bien) { dice.Text = t; dice.ForeColor = bien ? Tema.Bien : Tema.Aviso; Acomodar(); }

        void Hacer()
        {
            if (trabajando) return;
            string n = nombre.Text.Trim(), c = clave.Text;
            if (hoja != Hoja.Bloqueada && n == "") { Decir("Falta el nombre de usuario.", false); nombre.Focus(); return; }
            if ((hoja == Hoja.Crear || hoja == Hoja.Entrar) && c == "") { Decir("Falta la contraseña.", false); clave.Focus(); return; }
            if (hoja == Hoja.Crear && c != otra.Text) { Decir("Las dos contraseñas no son iguales.", false); otra.Focus(); return; }
            Hoja h = hoja;
            trabajando = true; hace.Enabled = cambia.Enabled = olvido.Enabled = false; Decir("Un momento…", true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string mal;
                try
                {
                    if (h == Hoja.Olvido) mal = Cuenta.Olvido(n);
                    else if (h == Hoja.Bloqueada) { Cuenta.Latir(); mal = Cuenta.Bloqueada ? "La cuenta sigue bloqueada." : null; }
                    else mal = Cuenta.Entrar(n, c, h == Hoja.Crear);
                }
                catch (Exception e) { mal = "No se pudo: " + e.Message; Datos.Anotar("Error al entrar con la cuenta: " + e); }
                try { BeginInvoke(new MethodInvoker(delegate { Fin(h, mal); })); } catch (InvalidOperationException) { }          // el programa se esta cerrando
            });
        }
        void Fin(Hoja h, string mal)
        {
            trabajando = false; hace.Enabled = cambia.Enabled = olvido.Enabled = true;
            if (mal != null) { Decir(mal, false); return; }
            if (h == Hoja.Olvido) { Decir("Aviso enviado. El administrador dará un enlace: se abre, se escribe la contraseña nueva y ya se puede entrar aquí.", true); return; }
            clave.Text = otra.Text = ""; ver.Checked = false; Decir("", false);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Acomodar(); }

        /// <summary>Cada cosa debajo de la anterior y todo en el centro. Los textos se miden, asi que nunca salen cortados.</summary>
        void Acomodar()
        {
            if (titulo == null || centro.Controls.Count == 0) return;
            int ancho = Math.Min(Tema.P(430), Math.Max(Tema.P(280), ClientSize.Width - Tema.P(40))), y = 0;
            logo.Location = new Point((ancho - logo.Width) / 2, y); y = logo.Bottom + Tema.P(12);
            y = Baja(titulo, y, ancho, 4); y = Baja(texto, y, ancho, 14);
            foreach (Control[] p in new Control[][] { new Control[] { deNombre, nombre }, new Control[] { deClave, clave }, new Control[] { deOtra, otra } })
            {
                if (hoja == Hoja.Bloqueada || (p[1] == clave && hoja == Hoja.Olvido) || (p[1] == otra && hoja != Hoja.Crear)) continue;
                y = Baja((Label)p[0], y, ancho, 3); p[1].SetBounds(0, y, ancho, p[1].Height); y = p[1].Bottom + Tema.P(10);
            }
            if (hoja == Hoja.Crear || hoja == Hoja.Entrar) { ver.Location = new Point(0, y); y = ver.Bottom + Tema.P(8); }
            if (dice.Text != "") y = Baja(dice, y, ancho, 8); dice.Visible = dice.Text != "";
            hace.Location = new Point(0, y); cambia.Location = new Point(hace.PreferredSize.Width + Tema.P(8), y); y += hace.PreferredSize.Height + Tema.P(12);
            if (hoja == Hoja.Entrar) { olvido.Location = new Point(0, y); y = olvido.Bottom + Tema.P(8); }
            if (hoja == Hoja.Crear || hoja == Hoja.Entrar) y = Baja(aviso, y + Tema.P(6), ancho, 0);
            centro.SetBounds(Math.Max(Tema.P(20), (ClientSize.Width - ancho) / 2), Math.Max(Tema.P(14), (ClientSize.Height - y) / 2) + AutoScrollPosition.Y, ancho, y + Tema.P(10));
        }
        static int Baja(Label l, int y, int ancho, int hueco)
        {
            l.SetBounds(0, y, ancho, TextRenderer.MeasureText(l.Text, l.Font, new Size(ancho, 9999), AJUSTE).Height + Tema.P(2));
            return l.Bottom + Tema.P(hueco);
        }
    }
}
