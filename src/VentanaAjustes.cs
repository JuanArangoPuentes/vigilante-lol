using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Una columna que se desplaza si no cabe entera. Dentro, cada cosa debajo de la anterior con una raya fina entre ellas.</summary>
    class Columna : Panel
    {
        readonly List<Interruptor> filas = new List<Interruptor>();
        bool dentro;
        public Columna()
        {
            AutoScroll = true; BackColor = Tema.Fondo; Margin = Padding.Empty; DoubleBuffered = true;
            Tema.Oscuro(this);
        }
        public void Poner(Interruptor i) { filas.Add(i); Controls.Add(i); }
        public void Acomodar()
        {
            if (dentro || ClientSize.Width < Tema.P(80)) return;
            dentro = true; SuspendLayout();
            int aire = Tema.P(11), ancho = Width - SystemInformation.VerticalScrollBarWidth - Tema.P(4), y = Tema.P(1);         // el hueco de la barra se guarda siempre: asi nada salta al aparecer
            foreach (Interruptor i in filas)
            {
                if (!(bool)i.Tag) { i.Visible = false; continue; }
                i.Visible = true;
                i.SetBounds(0, y + aire + AutoScrollPosition.Y, ancho, i.AltoPara(ancho));
                y += i.Height + aire * 2;
            }
            AutoScrollMinSize = new Size(0, y);
            ResumeLayout(true); dentro = false;                      // con el reparto hecho: si no, la barra se queda con el largo de antes
            Invalidate();
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Acomodar(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen l = new Pen(Tema.Borde))
                foreach (Interruptor i in filas) if ((bool)i.Tag) e.Graphics.DrawLine(l, 0, i.Bottom + Tema.P(11), i.Right, i.Bottom + Tema.P(11));
        }
        protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }
    }

    /// <summary>Las paginas Sala de voz y Ajustes.</summary>
    partial class Ventana
    {
        // ------------------------------------------------------------------ sala de voz
        TextBox codigoSala;
        Campo campoSala;
        Label tituloSala, deSala, cuentaSala, tusSalas, sinSalas, diceSalas, pideSala, diceSala, quienDa, comoSeOye, queMusica;
        readonly List<TarjetaSala> salas = new List<TarjetaSala>();
        Hoja hojaSala;

        Hoja PaginaSala()
        {
            tituloSala = Hoja.Titulo("Sala de voz"); deSala = Hoja.Gris("Para hablar, compartir la pantalla, escribir y enviar archivos a otras personas que tengan el programa.");
            cuentaSala = Hoja.Texto("", Tema.Negrita(12), Tema.Texto); cuentaSala.TextAlign = ContentAlignment.TopRight;
            tusSalas = Hoja.Rotulo("Salas"); sinSalas = Hoja.Gris("");
            pideSala = Hoja.Rotulo("Código de una sala"); campoSala = new Campo(20, "Código de una sala"); codigoSala = campoSala.Caja; codigoSala.CharacterCasing = CharacterCasing.Upper;
            Boton unirse = new Boton("Unirse", false), musica = new Boton("Solo música", false); musica.Icono = "\uE8D6";
            diceSala = Hoja.Texto("", Tema.F(10), Tema.Aviso); diceSalas = Hoja.Texto("", Tema.F(10), Tema.Aviso); diceSalas.TextAlign = ContentAlignment.MiddleLeft;
            quienDa = Hoja.Gris("El código lo da el administrador. Solo hay que ponerlo una vez: la sala se queda en esta lista.");
            comoSeOye = Hoja.Gris("Al entrar ya se puede hablar. Se usan los audífonos si hay unos conectados, y el micrófono y los altavoces del equipo solo si no los hay. La supresión de ruido, los volúmenes y la tecla para hablar están en Configuración, dentro de la sala.");
            queMusica = Hoja.Gris("Abre el buscador y las listas de canciones sin entrar en ninguna sala ni usar el micrófono."); queMusica.TextAlign = ContentAlignment.MiddleLeft;
            musica.Click += delegate { AbrirSala("#musica", null, DiceSala); };
            unirse.Click += delegate
            {
                string c = codigoSala.Text.Trim();
                if (c == "") { DiceSala("Falta el código."); codigoSala.Focus(); return; }
                unirse.Enabled = false; DiceSala("Comprobando el código…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string[] s = null;
                    string mal;
                    try { mal = Cuenta.Unirse(c, out s); } catch (Exception e) { mal = "No se pudo: " + e.Message; Datos.Anotar("Error al unirse a una sala: " + e); }
                    EnVentana(delegate { unirse.Enabled = true; DiceSala(mal ?? ""); if (mal != null) return; codigoSala.Text = ""; LlenarSala(); AbrirSala("", s, DiceSala); });
                });
            };
            codigoSala.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; unirse.PerformClick(); } };
            hojaSala = Hoja.Larga(delegate(int w, int a)
            {
                int hueco = Tema.P(14), cuenta = Tema.P(280);
                cuentaSala.SetBounds(w - cuenta, Tema.P(10), cuenta, Tema.P(24));
                int y = Hoja.Pon(deSala, 0, Hoja.Pon(tituloSala, 0, 0, w - cuenta - hueco) + Tema.P(2), w) + hueco + Tema.P(4);
                int junto = Trazo.Ancho(tusSalas.Text, tusSalas.Font) + hueco, linea = Math.Max(Tema.P(26), Hoja.Alto(diceSalas.Text, diceSalas.Font, w - junto));
                tusSalas.SetBounds(0, y, junto, Tema.P(26)); diceSalas.SetBounds(junto, y - Tema.P(3), w - junto, linea); y += linea + Tema.P(2);
                foreach (TarjetaSala t in salas) { t.SetBounds(0, y, w, t.Height); y += t.Height + Tema.P(8); }
                y = (salas.Count > 0 ? y : Hoja.Pon(sinSalas, 0, y, w) + Tema.P(8)) + hueco;
                pideSala.SetBounds(0, y, w, Tema.P(26)); y += Tema.P(28);
                campoSala.SetBounds(0, y, Tema.P(280), campoSala.Height); unirse.Location = new Point(campoSala.Right + Tema.P(8), y);
                diceSala.SetBounds(unirse.Right + Tema.P(12), y + Tema.P(7), Math.Max(0, w - unirse.Right - Tema.P(12)), Hoja.Alto(diceSala.Text, diceSala.Font, Math.Max(Tema.P(60), w - unirse.Right - Tema.P(12))));
                y = Math.Max(campoSala.Bottom, diceSala.Bottom) + Tema.P(8);
                y = Hoja.Pon(quienDa, 0, y, w) + hueco + Tema.P(8);
                int boton = musica.PreferredSize.Width + hueco, fila = Math.Max(musica.Height, Hoja.Alto(queMusica.Text, queMusica.Font, w - boton));
                musica.Location = new Point(0, y + (fila - musica.Height) / 2); queMusica.SetBounds(boton, y, w - boton, fila); y += fila + hueco + Tema.P(8);
                return Hoja.Pon(comoSeOye, 0, y, w);
            });
            hojaSala.Controls.AddRange(new Control[] { tituloSala, deSala, cuentaSala, tusSalas, diceSalas, sinSalas, pideSala, campoSala, unirse, diceSala, quienDa, musica, queMusica, comoSeOye });
            return hojaSala;
        }
        void DiceSala(string t) { Dice(diceSala, t); }
        void DiceSalas(string t) { Dice(diceSalas, t); }
        void Dice(Label donde, string t) { if (donde.Text == t) return; donde.Text = t; hojaSala.Acomodar(); }

        /// <summary>Cada segundo, con la ventana a la vista: quien hay en las salas. Se pregunta mas a menudo en su pagina, menos si la ventana no esta delante, y nunca jugando.</summary>
        void MirarSalas(bool jugando)
        {
            if (!Cuenta.Vale) return;
            bool aqui = pagina == "Sala de voz";
            if (!jugando) Cuenta.Pronto(ActiveForm != this ? 120 : aqui ? 30 : 60);
            List<string[]> l = Cuenta.Salas; string como = Sala.Donde + (Cuenta.Callado ? "|no contesta" : "");
            if (l == salasVistas && como == comoVistas) return;
            salasVistas = l; comoVistas = como;
            int n = 0;
            if (!Cuenta.Callado) foreach (string[] s in l) n += TarjetaSala.Gente(s).Length;
            menu["Sala de voz"].Gente = n;
            if (aqui) LlenarSala();
        }
        List<string[]> salasVistas; string comoVistas;

        // Abrir la sala puede tardar unos segundos (a veces hay que cerrar antes una ventana que se quedo suelta), y Edge otros tantos.
        DateTime abriendo;
        Action<string> abriendoDice;
        void AbrirSala(string que, string[] sala, Action<string> dice)
        {
            if ((DateTime.UtcNow - abriendo).TotalSeconds < 10) return;
            abriendo = DateTime.UtcNow; abriendoDice = dice;
            if (que != "#admin") dice(que == "" ? "Abriendo la sala…" : "Abriendo la música…");
            Thread h = new Thread(delegate()
            {
                string mal;
                try { mal = Sala.Abrir(que, sala); }
                catch (Exception e) { mal = "No se pudo abrir: " + e.Message; Datos.Anotar("No se pudo abrir la sala: " + e); }
                EnVentana(delegate { if (mal == null) return; abriendo = DateTime.MinValue; abriendoDice = null; dice(mal); });
            });
            h.IsBackground = true; h.Priority = ThreadPriority.Highest; h.SetApartmentState(ApartmentState.STA); h.Start();
        }
        /// <summary>Cada segundo: cuando la ventana ya se ve, sobra el «Abriendo».</summary>
        void Abriendo()
        {
            if (abriendoDice == null || ((DateTime.UtcNow - abriendo).TotalSeconds < 10 && !Sala.Abierta)) return;
            Action<string> dice = abriendoDice;
            abriendoDice = null; abriendo = DateTime.MinValue; dice("");
        }

        void LlenarSala()
        {
            cuentaSala.Text = Cuenta.Nombre + "   " + Cuenta.Codigo;
            List<string[]> l = Cuenta.Salas; bool iguales = l.Count == salas.Count;
            for (int i = 0; iguales && i < l.Count; i++) iguales = salas[i].Es(l[i]);
            if (!iguales)
            {
                foreach (TarjetaSala t in salas) t.Dispose();
                salas.Clear();
                foreach (string[] s in l) { TarjetaSala t = new TarjetaSala(s, delegate(string[] esta) { AbrirSala("", esta, DiceSalas); }); salas.Add(t); hojaSala.Controls.Add(t); t.TabIndex = tusSalas.TabIndex; }
            }
            // En acento, donde hay alguien con quien hablar; si no hay nadie en ninguna, la primera.
            string donde = Sala.Donde; bool sabe = !Cuenta.Callado, alguien = donde != "" || (sabe && l.Exists(delegate(string[] s) { return TarjetaSala.Gente(s).Length > 0; }));
            for (int i = 0; i < l.Count; i++) salas[i].Poner(l[i], donde == l[i][0], sabe, donde != l[i][0] && (alguien ? sabe && TarjetaSala.Gente(l[i]).Length > 0 : i == 0));
            sinSalas.Visible = salas.Count == 0;
            sinSalas.Text = Cuenta.Callado ? "No se han podido ver las salas: no hay conexión con el servidor." : Cuenta.Admin ? "Todavía no hay ninguna sala. Se crean en Administración." : "Todavía no hay ninguna sala.";
            hojaSala.Acomodar();
        }

        // ------------------------------------------------------------------ ajustes
        Desplegable graficos;
        Interruptor arranca, bajar, ligero, wifi, resolucion, solo, comparar, porJuego, reabrir;
        Label tituloAjustes, deQuien, deColor, nombreColor, cuenta, tituloRegistro;
        Muestras muestras;
        TextBox registro;
        Columna columna;
        Boton cierraSesion;

        Interruptor Ajuste(string titulo, string aclaracion, string clave, bool defecto)
        {
            Interruptor i = new Interruptor(titulo, aclaracion, Datos.Si(clave, defecto));
            i.Tag = true;                                           // si se ensena: depende del juego elegido
            i.CheckedChanged += delegate { if (!cargando) Datos.Poner(clave, i.Checked); };
            columna.Poner(i);
            return i;
        }

        Hoja PaginaAjustes()
        {
            tituloAjustes = Hoja.Titulo("Ajustes");
            columna = new Columna();
            arranca = new Interruptor("Abrirse solo al encender el PC", "Sin ventana, junto al reloj: así los juegos van siempre optimizados.", Arranque.Quiere);
            arranca.Tag = true; columna.Poner(arranca);
            arranca.CheckedChanged += delegate
            {
                if (cargando) return;
                try { Arranque.Poner(arranca.Checked); }
                catch (Exception e) { LlenarAjustes(); Cuadro.Decir(this, "Windows no ha dejado cambiarlo: " + e.Message); }
            };
            bajar = Ajuste("Bajar los gráficos lo necesario para pasar de 70 FPS", "Solo los del juego elegido, y con el juego cerrado.", "bajar", true);
            resolucion = Ajuste("Permitir bajar también la resolución", "La imagen se ve más pequeña. Sin esto no se toca nunca.", "resolución", false);
            // Al quitarlo, la resolución vuelve a la tuya en cuanto se pueda; al ponerlo, no se baja hasta que haga falta.
            resolucion.CheckedChanged += delegate { if (!cargando && !resolucion.Checked && Graficos.Nivel > 1) { Datos.Poner(Pendiente, 1); Datos.Poner("reponer", true); } };
            ligero = Ajuste("Cerrar la ventana del cliente de LoL mientras se juega", "Gana procesador. Vuelve a abrirse sola al terminar.", "cliente ligero", true);
            wifi = Ajuste("Que el Wi-Fi no busque otras redes mientras se juega", "Evita tirones de internet.", "wifi", true);
            porJuego = Ajuste("Una lista de aplicaciones distinta para cada juego", "Si no, la misma lista vale para todos.", "por juego", false);
            reabrir = Ajuste("Volver a abrir los programas al terminar", "Unos minutos después de jugar, los que tenían su ventana abierta. Los de la Tienda de Windows, no.", "reabrir", false);
            comparar = Ajuste("Jugar alguna partida sin cerrar nada, para comparar", "Solo si faltan para saber cuántos FPS se ganan con el programa. Tres como mucho.", "comparar", true);
            solo = Ajuste("Instalar la versión nueva cuando la haya", "Automáticamente y con el juego cerrado.", "actualizarse", true);

            deQuien = Hoja.Rotulo(""); deQuien.AutoEllipsis = true;
            graficos = new Desplegable(); graficos.AccessibleName = "Gráficos del juego";
            graficos.Items.AddRange(new object[] { "Sin cambios", "Rápidos (más FPS)", "Lo más ligero posible" });
            graficos.SelectionChangeCommitted += delegate { CambiaGraficos(); };
            deColor = Hoja.Rotulo("Color"); nombreColor = Hoja.Texto("", Tema.Letra(10.5f), Tema.Tenue); nombreColor.TextAlign = ContentAlignment.TopRight;
            muestras = new Muestras(); muestras.AccessibleName = "Color del programa";
            muestras.Cambia += delegate { nombreColor.Text = NombreColor(); CambiaColor(); };
            cuenta = Hoja.Rotulo(""); cuenta.TextAlign = ContentAlignment.MiddleLeft;
            cierraSesion = new Boton("Cerrar sesión", false); cierraSesion.Alto = 28;
            cierraSesion.Click += delegate
            {
                if (!Cuadro.Preguntar(this, "Para volver a usar el programa en este equipo habrá que entrar otra vez con el nombre y la contraseña.", "Cerrar sesión", "Cancelar")) return;
                cierraSesion.Enabled = false;
                ThreadPool.QueueUserWorkItem(delegate { Cuenta.Salir(); EnVentana(delegate { cierraSesion.Enabled = true; }); });
            };
            tituloRegistro = Hoja.Rotulo("Lo que ha hecho el programa");
            registro = new TextBox();
            Tema.Oscuro(registro);
            registro.Multiline = true; registro.ReadOnly = true; registro.ScrollBars = ScrollBars.Vertical; registro.BackColor = Tema.Hondo; registro.ForeColor = Tema.Tenue; registro.BorderStyle = BorderStyle.None; registro.Font = Tema.F(9); registro.AccessibleName = "Lo que ha hecho el programa";
            Boton q = new Boton("Deshacer todo y desinstalar", false);
            q.Click += delegate { Process.Start(Assembly.GetExecutingAssembly().Location, "--quitar"); };
            Hoja h = new Hoja(delegate(int w, int a)
            {
                int arriba = Hoja.Pon(tituloAjustes, 0, 0, w) + Tema.P(8), der = Math.Min(Tema.P(290), w * 38 / 100), x = w - der, hueco = Tema.P(14);
                columna.SetBounds(0, arriba, x - Tema.P(18), a - arriba); columna.Acomodar();
                int y = arriba;
                deQuien.Visible = graficos.Visible = hayGraficos;
                if (hayGraficos) { deQuien.SetBounds(x, y, der, Tema.P(24)); graficos.SetBounds(x, y + Tema.P(26), der, graficos.Height); y = graficos.Bottom + hueco; }
                deColor.SetBounds(x, y, der / 2, Tema.P(24)); nombreColor.SetBounds(x + der / 2, y + Tema.P(2), der - der / 2, Tema.P(22)); y += Tema.P(26);
                muestras.SetBounds(x, y, der, Tema.P(38)); y = muestras.Bottom + hueco;
                cuenta.Visible = cierraSesion.Visible = Sala.Hay;
                if (Sala.Hay)
                {
                    Size b = cierraSesion.PreferredSize;
                    bool junto = Trazo.Ancho(cuenta.Text, cuenta.Font) <= der - b.Width - Tema.P(10);         // un nombre largo ocupa su renglon, y el boton baja
                    cuenta.SetBounds(x, y, junto ? der - b.Width - Tema.P(10) : der, junto ? b.Height : Hoja.Alto(cuenta.Text, cuenta.Font, der));
                    if (!junto) y = cuenta.Bottom + Tema.P(4);
                    cierraSesion.Location = new Point(junto ? w - b.Width : x, y); y += b.Height + hueco;
                }
                tituloRegistro.SetBounds(x, y, der, Tema.P(24)); y += Tema.P(26);
                q.Location = new Point(x, a - q.Height);
                registro.SetBounds(x, y, der, Math.Max(Tema.P(40), q.Top - y - Tema.P(12)));
            });
            h.Controls.AddRange(new Control[] { tituloAjustes, columna, deQuien, graficos, deColor, nombreColor, muestras, cuenta, cierraSesion, tituloRegistro, registro, q });
            return h;
        }
        bool hayGraficos;

        static string NombreColor()
        {
            foreach (string[] c in Tema.Colores) if (c[0] == Tema.ColorClave) return c[1];
            return "";
        }

        void CambiaGraficos()
        {
            string r;
            int antes = Graficos.Nivel;
            try { r = Graficos.Poner(graficos.SelectedIndex); } catch (Exception e) { r = "No se pudo: " + e.Message; }
            if (r.StartsWith("Gráficos"))
            {
                Datos.Poner(Pendiente, "");
                // Elegir la resolución a mano manda: se respeta la decisión y no se deshace ni se rehace sola.
                if (graficos.SelectedIndex == 2 || Graficos.Nivel < 2) Datos.Poner("resolución", graficos.SelectedIndex == 2);
                if (Graficos.Nivel < antes) { Datos.Poner("bajar", false); r += " Ya no se bajarán solos."; }
            }
            LlenarAjustes();
            Cuadro.Decir(this, r);
        }

        void LlenarAjustes()
        {
            hayGraficos = Graficos.Hay;
            bajar.Tag = resolucion.Tag = hayGraficos; ligero.Tag = Lol.Carpeta != null;
            cuenta.Text = "Cuenta: " + Cuenta.Nombre + "   " + Cuenta.Codigo;
            deQuien.Text = "Gráficos de " + Juegos.Corto;
            nombreColor.Text = NombreColor();
            cargando = true;                                        // poner los valores no cuenta como decisión de la persona
            graficos.SelectedIndex = Math.Max(0, Math.Min(2, Graficos.Nivel));
            arranca.Checked = Arranque.Quiere && !Arranque.Apagado;
            bajar.Checked = Datos.Si("bajar", true); wifi.Checked = Datos.Si("wifi", true);
            resolucion.Checked = Datos.Si("resolución", false);
            solo.Checked = Datos.Si("actualizarse", true);
            comparar.Checked = Datos.Si("comparar", true);
            porJuego.Checked = Datos.PorJuego;
            reabrir.Checked = Datos.Si("reabrir", false);
            ligero.Checked = Datos.Si("cliente ligero", true);
            cargando = false;
            string[] l = new string[0];
            try { if (File.Exists(Datos.RutaRegistro)) l = File.ReadAllLines(Datos.RutaRegistro, Encoding.UTF8); } catch (IOException) { }
            StringBuilder s = new StringBuilder();
            dia = "";
            for (int i = Math.Max(0, l.Length - 400); i < l.Length; i++) s.Append(EnClaro(l[i]));          // lo de siempre esta en el archivo
            registro.Text = s.Length == 0 ? "Todavía nada." : s.ToString();
            registro.SelectionStart = registro.TextLength;
            registro.ScrollToCaret();
            paginas["Ajustes"].Acomodar();
        }

        string dia = "";
        static readonly string[] meses = { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
        /// <summary>Una linea del registro como se lee: el dia una sola vez, y despues la hora sin segundos.</summary>
        string EnClaro(string l)
        {
            Match m = Regex.Match(l, @"^(\d\d)/(\d\d) (\d\d:\d\d):\d\d  (.*)$");
            if (!m.Success) return l.Trim() == "" ? "" : l + "\r\n";
            string r = "", d = m.Groups[1].Value + "/" + m.Groups[2].Value;
            int mes = int.Parse(m.Groups[2].Value);
            if (d != dia) { r = (dia == "" ? "" : "\r\n") + (d == DateTime.Now.ToString("dd'/'MM") ? "Hoy" : int.Parse(m.Groups[1].Value) + " de " + meses[Math.Max(0, Math.Min(11, mes - 1))]) + "\r\n"; dia = d; }
            return r + m.Groups[3].Value + "  " + m.Groups[4].Value + "\r\n";
        }

        void Anotado(string l) { EnVentana(delegate { if (pagina == "Ajustes" && Visible) registro.AppendText(EnClaro(l)); }); }
    }
}
