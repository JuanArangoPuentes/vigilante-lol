using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>La pagina Panel: como va el equipo y el juego, segundo a segundo.</summary>
    partial class Ventana
    {
        Label estado, explica, nombreJuego, pieCurva, totalCerrado, prueba, semana;
        Boton nueva, ya, cambia;
        Instrumento aparato;
        Curva curva;
        Tabla cerradas;
        double[] serieVieja;
        long mayor = 1;                                 // lo que ocupaba el que mas, para las barras
        int segundos, cerradasVistas = -1;
        string quitado = "";                            // cuanto se ha quitado de segundo plano, detras de su titulo
        bool hayNueva;
        DateTime limpiando, cuentasEn;

        const string LIMPIAR = "Cerrar lo que sobra ya";

        Hoja PaginaPanel()
        {
            Hoja h = new Hoja(ColocaPanel);
            estado = Hoja.Titulo("Preparando"); explica = Hoja.Gris("");
            ya = new Boton(LIMPIAR, true); ya.Alto = 48; ya.Click += delegate { Limpiar(); };
            cambia = new Boton("Cambiar juego", false); cambia.Click += delegate { Ir("Juego"); };
            nueva = new Boton("", false); nueva.Icono = "\uE896"; nueva.Visible = false;
            nueva.Click += delegate { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Novedades.DESCARGA + "\""); };
            nombreJuego = Hoja.Texto("", Tema.Negrita(11), Tema.Texto); nombreJuego.TextAlign = ContentAlignment.MiddleLeft; nombreJuego.AutoEllipsis = true;
            aparato = new Instrumento();
            prueba = Hoja.Texto("", Tema.F(9.5f), Tema.Tenue); semana = Hoja.Texto("", Tema.F(9.5f), Tema.Tenue);
            pieCurva = Hoja.Rotulo("FPS de la última partida"); totalCerrado = Hoja.Rotulo("Quitado de segundo plano");
            curva = new Curva(); curva.Vacia = "Aquí se verán los FPS de las partidas.";
            cerradas = new Tabla(180, 70); cerradas.AltoFila = 26; cerradas.Estira = 0; cerradas.Celda = CeldaCerrada;
            h.Controls.AddRange(new Control[] { estado, explica, nueva, ya, cambia, nombreJuego, aparato, prueba, semana, pieCurva, totalCerrado, curva, cerradas });
            return h;
        }

        /// <summary>Lo primero manda: si la ventana es baja, sobran antes las frases, y despues la curva y la lista.</summary>
        void ColocaPanel(int w, int a)
        {
            bool juega = vigilante.Ahora.Fase == Fase.Partida, fila = !juega || vigilante.Control;
            int hueco = Tema.P(12), boton = hayNueva ? nueva.PreferredSize.Width + hueco : 0;
            bool lado = w - boton >= Trazo.Ancho(estado.Text, estado.Font) + Tema.P(4);               // el aviso de version nueva, a la derecha del titulo si cabe
            int y = Hoja.Pon(estado, 0, 0, lado ? w - boton : w);
            y = Hoja.Pon(explica, 0, y + Tema.P(2), lado ? w - boton : w) + hueco;
            nueva.Visible = hayNueva;
            if (hayNueva) { nueva.Location = lado ? new Point(w - nueva.PreferredSize.Width, 0) : new Point(0, y); if (!lado) y = nueva.Bottom + hueco; }
            ya.Visible = fila; cambia.Visible = nombreJuego.Visible = !juega;
            if (fila)
            {
                Size uno = ya.PreferredSize, otro = cambia.PreferredSize;
                int x = uno.Width + hueco + otro.Width + hueco;
                ya.Location = new Point(0, y);
                cambia.Location = new Point(uno.Width + hueco, y + (uno.Height - otro.Height) / 2);
                nombreJuego.SetBounds(x, y, Math.Max(0, w - x), uno.Height);
                y += uno.Height + Tema.P(14);
            }
            int rotulo = Tema.P(24), lista = rotulo + Tema.P(58), alto = Math.Max(Tema.P(90), Math.Min(aparato.AltoPara(w, contenido.Height), a - y));
            if (a - y - alto - hueco < lista) alto = Math.Max(alto, Math.Min(a - y, alto * 5 / 4));          // si la curva no va a caber, su sitio es para la aguja
            aparato.SetBounds(0, y, w, alto); y += alto + hueco;

            int izq = juega ? w : w * 62 / 100, der = juega ? 0 : w - izq - Tema.P(28);
            int frases = juega ? 0 : Math.Max(Hoja.Alto(prueba.Text, prueba.Font, izq - Tema.P(12)), Hoja.Alto(semana.Text, semana.Font, der));
            bool caben = frases > 0 && a - y >= frases + hueco + lista, listas = a - y >= lista;
            prueba.Visible = semana.Visible = caben;
            if (caben) { prueba.SetBounds(0, y, izq - Tema.P(12), frases); semana.SetBounds(w - der, y, der, frases); y += frases + hueco; }
            pieCurva.Visible = curva.Visible = listas; totalCerrado.Visible = cerradas.Visible = listas && !juega;
            if (!listas) return;
            pieCurva.SetBounds(0, y, izq, rotulo); curva.SetBounds(0, y + rotulo, izq, a - y - rotulo);
            totalCerrado.Text = Trazo.Ancho("Quitado de segundo plano" + quitado, totalCerrado.Font) <= der ? "Quitado de segundo plano" + quitado : "Quitado" + quitado;
            if (!juega) { totalCerrado.SetBounds(w - der, y, der, rotulo); cerradas.SetBounds(w - der, y + rotulo, der, a - y - rotulo); }
        }

        void CeldaCerrada(Graphics g, Rectangle r, ListViewItem i, int columna)
        {
            if (columna == 0 && i.Tag is long)                      // la barra va por debajo de las dos columnas
            {
                int todo = cerradas.ClientSize.Width, largo = (int)(todo * ((long)i.Tag / (double)mayor));
                using (SolidBrush b = new SolidBrush(Tema.Boton)) g.FillRectangle(b, 0, r.Top + 1, Math.Max(Tema.P(3), largo), r.Height - 3);
            }
            Trazo.Centro(g, i.SubItems[columna].Text, columna == 0 ? Tema.F(9.75f) : Tema.Letra(10), r, i.ForeColor == Tema.Tenue || columna == 1 ? Tema.Tenue : Tema.Texto, columna == 1 ? 1 : -1);
        }

        /// <summary>El boton del Panel, y el del menu junto al reloj.</summary>
        void Limpiar()
        {
            if (!Cuenta.Vale) { Mostrar(); return; }
            if (primera) { Mostrar(); Ir("Aplicaciones"); return; }
            vigilante.LimpiarYa(); limpiando = DateTime.UtcNow;
            Refrescar();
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
                EnVentana(delegate { if (prueba.Text == a && semana.Text == b) return; prueba.Text = a; semana.Text = b; paginas["Panel"].Acomodar(); });
            });
        }

        // ------------------------------------------------------------------ el uso del equipo, cuando no se juega
        Medidor medidor;
        bool creando;

        /// <summary>El primero de cada arranque tarda casi dos segundos: se prepara por detras, sin parar la ventana.</summary>
        void PedirMedidor()
        {
            if (creando || medidor != null) return;
            creando = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Medidor m = null;
                try { m = new Medidor(); } catch (Exception e) { Datos.Anotar("No se pudo medir el uso del equipo: " + e.Message); }
                if (m == null) return;
                bool puesto = false;
                try
                {
                    if (IsHandleCreated && !IsDisposed) { BeginInvoke(new MethodInvoker(delegate { creando = false; if (Visible && medidor == null && vigilante.Ahora.Fase != Fase.Partida) medidor = m; else m.Dispose(); })); puesto = true; }
                }
                catch (InvalidOperationException) { }               // el programa se esta cerrando
                if (!puesto) m.Dispose();
            });
        }
        void SoltarMedidor() { if (medidor == null) return; medidor.Dispose(); medidor = null; }

        /// <summary>Pone un texto y dice si con el cambia el sitio de lo demas.</summary>
        static bool Di(Label l, string t)
        {
            if (l.Text == t) return false;
            l.Text = t;
            return Hoja.Alto(t, l.Font, l.Width) != l.Height;
        }

        Fase faseVista = Fase.Esperando;
        bool controlVisto;

        void Refrescar()
        {
            Estado e = vigilante.Ahora;
            bool p = e.Fase == Fase.Partida;
            string t = Datos.NOMBRE + (p && e.Fps > 0 ? ": " + e.Fps.ToString("0") + " FPS" : "") + enSala;
            if (t.Length > 63) t = t.Substring(0, 62) + "…";                                // Windows no admite mas
            if (bandeja.Text != t) bandeja.Text = t;
            if (++segundos >= (Novedades.Supo ? 21600 : 600) && !p) { segundos = 0; Novedades.Mirar(); }
            if (callado > 0 && --callado == 0) Asentar();
            Abriendo();
            if (p) SoltarMedidor();
            if (!Visible || WindowState == FormWindowState.Minimized) return;
            if (Sala.Hay) MirarSalas(p);
            if (pagina != "Panel") return;

            bool mueve = e.Fase != faseVista || vigilante.Control != controlVisto, control = vigilante.Control;
            faseVista = e.Fase; controlVisto = control;
            string n = Novedades.Nueva;
            if (n != null && !hayNueva) { nueva.Text = "Descargar la versión nueva (" + n + ")"; hayNueva = mueve = true; }
            nombreJuego.Text = "Prioridad total: " + Juegos.Nombre;
            bool falta = !primera && !p && Juegos.Carpeta == null, cerrando = (DateTime.UtcNow - limpiando).TotalSeconds < 6;
            if (ya.Text != (primera ? "Revisar las aplicaciones" : LIMPIAR)) { ya.Text = primera ? "Revisar las aplicaciones" : LIMPIAR; mueve = true; }
            mueve |= Di(estado, primera ? "Falta un paso" : p ? "Jugando" : e.Fase == Fase.Cliente ? "LoL abierto" : falta ? "No aparece " + Juegos.Corto : "Listo para jugar");
            mueve |= Di(explica, primera ? "Entra en Aplicaciones, revisa la lista y pulsa «Así está bien: empezar». Hasta entonces no se toca nada."
                : p ? (control ? "Partida de comparación: el programa solo mide." : e.Motivo != "" && e.Motivo != Historia.RELLENO ? "Ahora lo frena: " + e.Motivo + "." : "Todo el equipo está dedicado al juego.")
                : cerrando ? "Cerrando lo que no hace falta…"
                : Cuenta.SinServidor ? "Sin conexión con el servidor: el programa funciona igual. La cuenta se pedirá cuando vuelva."
                : control ? "La próxima partida se juega sin cerrar nada, para comparar. Si se prefiere con todo activado, basta con pulsar «Cerrar lo que sobra ya»."
                : e.Fase == Fase.Cliente && Vigilante.ConBateria ? "El cargador no está puesto: con batería, el juego pierde muchos FPS. Conviene enchufarlo antes de empezar."
                : e.Fase == Fase.Cliente && cierraLol ? "Cierra el cliente de LoL del todo y vuelve a abrirlo una vez: así gastará menos procesador mientras se juega."
                : e.Fase == Fase.Cliente && e.Limpio ? "Ya se cerró lo que se podía cerrar. Todo listo para jugar."
                : e.Fase == Fase.Cliente ? "Lo que está de fondo ya le cede el paso a LoL. Cuando Vanguard termine de arrancar se cerrarán las aplicaciones marcadas."
                : falta ? "Elige otro juego en el apartado Juego, o instálalo." : "Abre el juego cuando quieras: del resto se encarga el programa.");

            double cpu = p ? e.Cpu : 0, gpu = p ? e.Grafica : 0;                      // sin medir todavia, la barra vacia
            bool hay = p;
            if (!p)
            {
                if (medidor == null) PedirMedidor(); else { medidor.Medir(-1); cpu = medidor.Cpu; gpu = medidor.Grafica; hay = true; }
            }
            if ((DateTime.UtcNow - cuentasEn).TotalSeconds > 300) Cuentas();
            double[] s = p ? e.Serie : serieVieja;
            if (s == null) s = serieVieja = Historia.Ultima();
            curva.Puntos = s;
            mueve |= Di(pieCurva, p ? "FPS de esta partida" : "FPS de la última partida");
            double media = 0, menos = 0, mas = 0;
            foreach (double f in s) { media += 1 / Math.Max(1, f); if (menos == 0 || f < menos) menos = f; if (f > mas) mas = f; }
            media = s.Length > 0 ? s.Length / media : 0;
            bool mide = Juegos.SeMide;
            Lectura[] l = new Lectura[] {
                new Lectura("Procesador", hay ? cpu.ToString("0") + "%" : "…", e.Limite < 90 ? "Frenado al " + e.Limite.ToString("0") + "%" : "En uso", cpu / 100, e.Limite < 90 ? Tema.Aviso : Tema.Texto),
                new Lectura("Gráfica", hay ? gpu.ToString("0") + "%" : "…", "En uso", gpu / 100, Tema.Texto),
                new Lectura("Memoria libre", (e.RamLibreMB / 1024).ToString("0.0") + " GB", "De " + (e.RamTotalMB / 1024).ToString("0") + " GB", e.RamTotalMB > 0 ? e.RamLibreMB / e.RamTotalMB : 0, e.RamLibreMB < 900 && e.RamTotalMB > 0 ? Tema.Grave : Tema.Texto) };
            aparato.Jugando = p;
            if (p) aparato.Poner(e.Fps, menos, mas, "FPS", e.Fps > 0 ? "" : mide ? "Midiendo" : "No se miden en este juego", e.Media, l);
            else aparato.Poner(mide ? media : 0, menos, mas, "FPS", !mide ? "No se miden en este juego" : media > 0 ? "Media de la última" : "Sin partidas todavía", 0, l);

            List<KeyValuePair<string, long>> c = vigilante.Cerradas;
            if (c.Count != cerradasVistas)
            {
                cerradasVistas = c.Count;
                long total = 0; mayor = 1;
                foreach (KeyValuePair<string, long> x in c) { total += x.Value; mayor = Math.Max(mayor, x.Value); }
                c.Sort(delegate(KeyValuePair<string, long> x, KeyValuePair<string, long> y) { return y.Value.CompareTo(x.Value); });
                cerradas.BeginUpdate(); cerradas.Items.Clear();
                foreach (KeyValuePair<string, long> x in c) { ListViewItem i = new ListViewItem(new string[] { x.Key, (x.Value >> 20) + " MB" }); i.Tag = x.Value; cerradas.Items.Add(i); }
                if (c.Count == 0) { ListViewItem i = new ListViewItem(new string[] { "Nada todavía", "" }); i.ForeColor = Tema.Tenue; cerradas.Items.Add(i); }
                cerradas.EndUpdate();
                quitado = c.Count == 0 ? "" : ": " + c.Count + " (" + (total >> 20).ToString("N0") + " MB)"; mueve = true;
            }
            if (mueve) paginas["Panel"].Acomodar();
        }
    }
}
