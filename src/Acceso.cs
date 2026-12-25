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
        enum Paso { Crear, Entrar, Olvido, Bloqueada }

        readonly Retrato foto = new Retrato();
        readonly Panel hueco = new Panel(), centro = new Panel();       // el hueco se desplaza si algo no cabe; el centro lleva el formulario
        readonly Label titulo, texto, deNombre, deClave, deOtra, dice, aviso;
        readonly Campo nombre = new Campo(24, "Nombre de usuario"), clave = new Campo(100, "Contraseña"), otra = new Campo(100, "Repetir la contraseña");
        readonly CheckBox ver;
        readonly Boton hace, cambia;
        readonly LinkLabel olvido = new LinkLabel();
        Paso paso;
        bool trabajando, puesto;

        public Acceso()
        {
            Dock = DockStyle.Fill; BackColor = Tema.Fondo; Visible = false; Margin = Padding.Empty;
            foto.Linea = true;
            titulo = Hoja.Titulo(""); texto = Hoja.Gris(""); dice = Hoja.Texto("", Tema.F(10), Tema.Aviso); aviso = Hoja.Texto("", Tema.F(9), Tema.Tenue);
            deNombre = Hoja.Texto("Nombre de usuario", Tema.F(10), Tema.Texto); deClave = Hoja.Texto("Contraseña", Tema.F(10), Tema.Texto); deOtra = Hoja.Texto("Repetir la contraseña", Tema.F(10), Tema.Texto);
            aviso.Text = "El administrador puede ver el nombre de la cuenta, cuándo se usa el programa, qué versión tiene y en qué sala está, y también el chat de las salas. "
                + "Quien tiene el código de una sala ve quién está dentro. La contraseña no la ve nadie. La voz y la pantalla compartida van cifradas de un equipo a otro y no se guardan.";
            ver = Tema.Casilla("Mostrar la contraseña", false);
            hace = new Boton("", true); hace.Alto = 40; cambia = new Boton("", false); cambia.Alto = 40;
            olvido.Text = "¿Has olvidado tu contraseña?"; olvido.Font = Tema.F(10); olvido.AutoSize = true; olvido.LinkColor = olvido.ActiveLinkColor = Tema.Texto; olvido.LinkBehavior = LinkBehavior.AlwaysUnderline;
            clave.Caja.UseSystemPasswordChar = otra.Caja.UseSystemPasswordChar = true;
            ver.CheckedChanged += delegate { clave.Caja.UseSystemPasswordChar = otra.Caja.UseSystemPasswordChar = !ver.Checked; };
            olvido.LinkClicked += delegate { Poner(Paso.Olvido); };
            cambia.Click += delegate { Poner(paso == Paso.Entrar ? Paso.Crear : Paso.Entrar); };
            hace.Click += delegate { Hacer(); };
            foreach (Campo c in new Campo[] { nombre, clave, otra }) c.Caja.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode != Keys.Enter) return; e.SuppressKeyPress = true; Hacer(); };
            // El orden es tambien el del tabulador.
            centro.Controls.AddRange(new Control[] { titulo, texto, deNombre, nombre, deClave, clave, deOtra, otra, ver, dice, hace, cambia, olvido, aviso });
            hueco.AutoScroll = true; hueco.Controls.Add(centro); Tema.Oscuro(hueco);
            Controls.Add(hueco); Controls.Add(foto);
        }

        /// <summary>Se ensena. Quien ya habia entrado en este equipo encuentra su nombre puesto. Lo que se este escribiendo no se toca.</summary>
        public void Mostrar()
        {
            Visible = true; BringToFront();
            bool igual = puesto && (paso == Paso.Bloqueada) == Cuenta.Bloqueada;
            puesto = true;
            if (igual) return;
            if (Cuenta.Bloqueada) { Poner(Paso.Bloqueada); return; }
            if (nombre.Caja.Text == "") nombre.Caja.Text = Cuenta.Anterior;
            Poner(Cuenta.Anterior != "" ? Paso.Entrar : Paso.Crear);
        }
        /// <summary>Ya se ha entrado: la proxima vez empieza de nuevo.</summary>
        public void Quitar() { Visible = false; puesto = false; }

        void Poner(Paso p)
        {
            paso = p;
            bool claves = p == Paso.Crear || p == Paso.Entrar;
            titulo.Text = p == Paso.Crear ? "Crear una cuenta" : p == Paso.Entrar ? "Entrar" : p == Paso.Olvido ? "Contraseña olvidada" : "Cuenta bloqueada";
            texto.Text = p == Paso.Crear ? "Para usar el programa hace falta una cuenta. Se pide una sola vez en este equipo, y con ella se puede entrar también en otros."
                : p == Paso.Entrar ? "Con la cuenta creada en este equipo o en cualquier otro."
                : p == Paso.Olvido ? "Se avisa al administrador, que dará un enlace para poner una contraseña nueva."
                : "El administrador ha bloqueado la cuenta " + Cuenta.Nombre + " (" + Cuenta.Codigo + "). Mientras siga así, el programa no hace nada en este equipo.";
            nombre.Visible = deNombre.Visible = p != Paso.Bloqueada;
            clave.Visible = deClave.Visible = ver.Visible = claves;
            otra.Visible = deOtra.Visible = p == Paso.Crear;
            olvido.Visible = p == Paso.Entrar; aviso.Visible = claves;
            hace.Text = p == Paso.Crear ? "Crear cuenta" : p == Paso.Entrar ? "Entrar" : p == Paso.Olvido ? "Avisar al administrador" : "Comprobar otra vez";
            cambia.Text = p == Paso.Crear ? "Entrar con una cuenta que ya existe" : p == Paso.Entrar ? "Crear una cuenta nueva" : "Volver"; cambia.Visible = p != Paso.Bloqueada;
            Decir("", false);
            if (p == Paso.Bloqueada) return;
            TextBox primero = nombre.Caja.Text.Trim() == "" || p == Paso.Olvido ? nombre.Caja : clave.Caja;
            if (IsHandleCreated) BeginInvoke(new MethodInvoker(delegate { primero.Focus(); }));
        }

        void Decir(string t, bool bien) { dice.Text = t; dice.ForeColor = bien ? Tema.Bien : Tema.Aviso; Acomodar(); }

        void Hacer()
        {
            if (trabajando) return;
            string n = nombre.Caja.Text.Trim(), c = clave.Caja.Text;
            if (paso != Paso.Bloqueada && n == "") { Decir("Falta el nombre de usuario.", false); nombre.Caja.Focus(); return; }
            if ((paso == Paso.Crear || paso == Paso.Entrar) && c == "") { Decir("Falta la contraseña.", false); clave.Caja.Focus(); return; }
            if (paso == Paso.Crear && c != otra.Caja.Text) { Decir("Las dos contraseñas no son iguales.", false); otra.Caja.Focus(); return; }
            Paso p = paso;
            trabajando = true; hace.Enabled = cambia.Enabled = olvido.Enabled = false; Decir("Un momento…", true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string mal;
                try
                {
                    if (p == Paso.Olvido) mal = Cuenta.Olvido(n);
                    else if (p == Paso.Bloqueada) { string m = Cuenta.Latir(true); mal = Cuenta.Bloqueada ? m ?? "La cuenta sigue bloqueada." : null; }
                    else mal = Cuenta.Entrar(n, c, p == Paso.Crear);
                }
                catch (Exception e) { mal = "No se pudo: " + e.Message; Datos.Anotar("Error al entrar con la cuenta: " + e); }
                try { BeginInvoke(new MethodInvoker(delegate { Fin(p, mal); })); } catch (InvalidOperationException) { }          // el programa se esta cerrando
            });
        }
        void Fin(Paso p, string mal)
        {
            trabajando = false; hace.Enabled = cambia.Enabled = olvido.Enabled = true;
            if (mal != null) { Decir(mal, false); return; }
            if (p == Paso.Olvido) { Decir("Si hay una cuenta con ese nombre, el administrador recibirá el aviso y enviará un enlace. Comprueba que el nombre está bien escrito.", true); return; }
            clave.Caja.Text = otra.Caja.Text = ""; ver.Checked = false; Decir("", false);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Acomodar(); }

        /// <summary>El mago a la izquierda y el formulario a la derecha; en una ventana estrecha, solo el formulario. Los textos se miden: nunca salen cortados.</summary>
        void Acomodar()
        {
            int w = ClientSize.Width, a = ClientSize.Height;
            if (hace == null || centro.Controls.Count == 0 || w < Tema.P(200) || a < Tema.P(120)) return;
            bool cabe = w >= Tema.P(760);
            int margen = Tema.P(44), ancho = cabe ? Math.Min(Tema.P(400), w * 46 / 100) : Math.Min(Tema.P(430), w - Tema.P(48)), y = 0, corte = cabe ? w - ancho - margen - Tema.P(4) : 0;
            foto.Visible = cabe; if (cabe) foto.SetBounds(0, 0, corte, a);
            hueco.SetBounds(corte, 0, w - corte, a);

            y = Hoja.Pon(titulo, 0, y, ancho) + Tema.P(4); y = Hoja.Pon(texto, 0, y, ancho) + Tema.P(18);
            bool claves = paso == Paso.Crear || paso == Paso.Entrar;
            if (paso != Paso.Bloqueada) y = Renglon(deNombre, nombre, y, ancho);
            if (claves) y = Renglon(deClave, clave, y, ancho);
            if (paso == Paso.Crear) y = Renglon(deOtra, otra, y, ancho);
            if (claves) { ver.Location = new Point(0, y); y += ver.PreferredSize.Height + Tema.P(12); }
            dice.Visible = dice.Text != ""; if (dice.Text != "") y = Hoja.Pon(dice, 0, y, ancho) + Tema.P(12);
            Size b = hace.PreferredSize, c = cambia.PreferredSize;
            hace.Location = new Point(0, y);
            bool juntos = b.Width + Tema.P(8) + c.Width <= ancho;           // si no caben en la misma fila, uno debajo del otro
            cambia.Location = juntos ? new Point(b.Width + Tema.P(8), y) : new Point(0, y + b.Height + Tema.P(8));
            y += b.Height + (juntos || paso == Paso.Bloqueada ? 0 : c.Height + Tema.P(8)) + Tema.P(16);
            if (paso == Paso.Entrar) { olvido.Location = new Point(0, y); y += olvido.PreferredSize.Height + Tema.P(12); }
            if (claves) y = Hoja.Pon(aviso, 0, y + Tema.P(4), ancho);
            centro.SetBounds(cabe ? Tema.P(4) : Math.Max(0, (w - ancho) / 2) + hueco.AutoScrollPosition.X, Math.Max(Tema.P(14), (a - y) / 2 - Tema.P(8)) + hueco.AutoScrollPosition.Y, ancho + Tema.P(4), y + Tema.P(12));
        }
        static int Renglon(Label l, Campo c, int y, int ancho)
        {
            y = Hoja.Pon(l, 0, y, ancho) + Tema.P(3);
            c.SetBounds(0, y, ancho, Tema.P(34));
            return c.Bottom + Tema.P(12);
        }
    }
}
