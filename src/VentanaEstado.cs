using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Lo que se mira en la revision, en dos columnas, mientras todavia no hay resultados que ensenar.</summary>
    class Repaso : Control
    {
        static readonly string[][] cosas = {
            new string[] { "\uE950", "Procesador", "Si baja la velocidad por calor o por falta de energía, y qué lo ocupa." },
            new string[] { "\uE964", "Memoria", "Cuánta hay, a qué velocidad trabaja y si se queda corta." },
            new string[] { "\uEDA2", "Disco", "El espacio libre, si lee lento o falla, y los archivos temporales." },
            new string[] { "\uE7F4", "Gráfica y pantalla", "El controlador, los cuelgues y si el juego usa la gráfica buena." },
            new string[] { "\uE770", "Windows", "La energía, el modo de juego, las actualizaciones y los apagados." },
            new string[] { "\uE71D", "Programas", "Lo que se abre solo con el equipo y si hay más de un antivirus." },
            new string[] { "\uE774", "Internet", "Si se pierden datos y si el retraso viene del router o de fuera." },
            new string[] { "\uE7FC", "El juego", "Cómo fueron las últimas partidas y los ajustes que quitan FPS." } };
        public Repaso()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false);
            BackColor = Tema.Fondo; AccessibleName = "Qué se revisa: " + string.Join(", ", Array.ConvertAll<string[], string>(cosas, delegate(string[] c) { return c[1]; }));
        }
        public static int AltoPara(int libre) { return Math.Min(libre, Tema.P(82) * 4); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            const TextFormatFlags F = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            int filas = cosas.Length / 2, alto = Height / filas, sep = Tema.P(28), ancho = (Width - sep) / 2;
            if (alto < Tema.P(30)) return;
            bool cabe = alto >= Tema.P(62);                         // en una ventana baja, solo el nombre
            using (Pen l = new Pen(Tema.Borde))
                for (int i = 0; i < cosas.Length; i++)
                {
                    int x = i % 2 * (ancho + sep), y = i / 2 * alto, t = Tema.P(46);
                    g.DrawLine(l, x, y, x + ancho, y);
                    TextRenderer.DrawText(g, cosas[i][0], Tema.Icono(24), new Rectangle(x, y + Tema.P(cabe ? 14 : 4), Tema.P(30), Tema.P(28)), Tema.Texto, F | TextFormatFlags.VerticalCenter);
                    TextRenderer.DrawText(g, cosas[i][1], Tema.Negrita(12), new Rectangle(x + t, y + Tema.P(cabe ? 10 : 7), ancho - t, Tema.P(22)), Tema.Texto, F | TextFormatFlags.EndEllipsis);
                    if (cabe) TextRenderer.DrawText(g, cosas[i][2], Tema.F(9.5f), new Rectangle(x + t, y + Tema.P(33), ancho - t, alto - Tema.P(36)), Tema.Tenue, F | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                }
        }
    }

    /// <summary>La pagina Estado: busca por que va lento el juego, arregla lo que puede y ensena lo que queda.</summary>
    partial class Ventana
    {
        enum Vista { Nada, Buscando, Hecho }
        Vista vista = Vista.Nada;
        Label veredicto, progreso, queMira, pideCodigo;
        Boton buscar, copiar;
        TextBox codigo;
        Repaso repaso;
        Avance avance;
        FlowLayoutPanel tarjetas;
        int pasos;

        Hoja PaginaEstado()
        {
            veredicto = Hoja.Titulo("¿El juego va lento?"); progreso = Hoja.Gris("La revisión mira todo el equipo y arregla lo que puede. Tarda menos de un minuto. Mejor con el juego cerrado.");
            buscar = new Boton("Buscar la causa y solucionarla", true); buscar.Alto = 48; buscar.Click += delegate { Buscar(false); };
            queMira = Hoja.Rotulo("Qué se revisa"); repaso = new Repaso(); avance = new Avance(); avance.Visible = false;
            pideCodigo = Hoja.Gris("¿Sigue lento? Copia este código y envíaselo a quien te pasó el programa."); pideCodigo.TextAlign = ContentAlignment.MiddleLeft;
            codigo = new TextBox();
            codigo.Multiline = true; codigo.ReadOnly = true; codigo.ScrollBars = ScrollBars.Vertical; codigo.Font = new Font("Consolas", Tema.P(12), GraphicsUnit.Pixel); codigo.BackColor = Tema.Hondo; codigo.ForeColor = Tema.Tenue; codigo.BorderStyle = BorderStyle.None; codigo.AccessibleName = "Código de ayuda";
            Tema.Oscuro(codigo);
            copiar = new Boton("Copiar código", false); copiar.Icono = "\uE8C8";
            copiar.Click += delegate { try { Clipboard.SetText(codigo.Text); copiar.Text = "Copiado"; } catch { copiar.Text = "Prueba otra vez"; } paginas["Estado"].Acomodar(); };

            tarjetas = new FlowLayoutPanel();
            tarjetas.AutoScroll = true; tarjetas.FlowDirection = FlowDirection.TopDown; tarjetas.WrapContents = false; tarjetas.Margin = Padding.Empty; tarjetas.BackColor = Tema.Fondo;
            Tema.Oscuro(tarjetas);
            Hoja h = new Hoja(ColocaEstado);
            h.Controls.AddRange(new Control[] { veredicto, progreso, buscar, avance, queMira, repaso, tarjetas, pideCodigo, copiar, codigo });
            return h;
        }

        void ColocaEstado(int w, int a)
        {
            int hueco = Tema.P(14), y = Hoja.Pon(progreso, 0, Hoja.Pon(veredicto, 0, 0, w) + Tema.P(2), w) + hueco;
            buscar.Location = new Point(0, y); buscar.Visible = vista != Vista.Buscando;
            avance.Visible = vista == Vista.Buscando;
            if (vista == Vista.Buscando) { avance.SetBounds(0, y + Tema.P(8), w, Tema.P(18)); y = avance.Bottom + Tema.P(22) + hueco; } else y = buscar.Bottom + hueco + Tema.P(4);
            bool fin = vista == Vista.Hecho;
            queMira.Visible = repaso.Visible = !fin;
            tarjetas.Visible = pideCodigo.Visible = copiar.Visible = fin;
            if (!fin) { queMira.SetBounds(0, y, w, Tema.P(26)); repaso.SetBounds(0, y + Tema.P(26), w, Math.Max(Tema.P(10), Repaso.AltoPara(a - y - Tema.P(26)))); codigo.Visible = false; return; }
            bool cabe = a - y > Tema.P(300);                        // con poca altura, el codigo se copia sin verlo
            codigo.Visible = cabe;
            int fila = copiar.Height, abajo = a - fila - (cabe ? Tema.P(80) : 0);
            pideCodigo.SetBounds(0, abajo, w - copiar.Width - hueco, fila); copiar.Location = new Point(w - copiar.Width, abajo);
            if (cabe) codigo.SetBounds(0, a - Tema.P(72), w, Tema.P(72));
            tarjetas.SetBounds(0, y, w, Math.Max(Tema.P(60), abajo - y - hueco));
            int ancho = tarjetas.ClientSize.Width - (tarjetas.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth) - Tema.P(4);
            if (ancho < Tema.P(200)) return;
            tarjetas.SuspendLayout();
            foreach (Control c in tarjetas.Controls) ((Tarjeta)c).Acomodar(ancho);
            tarjetas.ResumeLayout();
        }

        /// <param name="solo">true: lo lanza el programa tras una partida lenta, y avisa al terminar.</param>
        void Buscar(bool solo)
        {
            if (vista == Vista.Buscando) return;
            vista = Vista.Buscando; pasos = 0; avance.Valor = 0;
            veredicto.Text = "Buscando la causa"; progreso.Text = "Revisando el equipo…";
            while (tarjetas.Controls.Count > 0) tarjetas.Controls[0].Dispose();
            paginas["Estado"].Acomodar();
            Diagnostico d = new Diagnostico(delegate(string s) { EnVentana(delegate { progreso.Text = "Revisando: " + s + "…"; avance.Valor = Math.Min(95, ++pasos * 100 / 17); }); });
            d.SoloSiLibre = solo;
            Thread h = new Thread(delegate()
            {
                string texto = "", falla = null;
                try
                {
                    d.Hacer();
                    d.Solucionar();
                    texto = d.Codigo(vigilante.Cerradas);
                    try { File.WriteAllText(Path.Combine(Datos.Carpeta, "codigo.txt"), texto, Encoding.UTF8); } catch { }
                }
                catch (Exception e) { falla = e.Message; Datos.Anotar("La revisión del equipo no pudo terminar: " + e); }
                EnVentana(delegate { Ensenar(d, texto, falla, solo); });
            });
            h.IsBackground = true; h.SetApartmentState(ApartmentState.MTA); h.Start();
        }

        void Ensenar(Diagnostico d, string texto, string falla, bool solo)
        {
            List<Hallazgo> quedan = d.Pendientes;
            int hechos = d.Lista.FindAll(delegate(Hallazgo x) { return x.Hecho != null; }).Count;
            tarjetas.SuspendLayout();
            foreach (Hallazgo x in d.Lista) tarjetas.Controls.Add(new Tarjeta(x));
            tarjetas.ResumeLayout();
            string arregle = hechos == 0 ? "" : Frase.N(hechos, "cosa arreglada", "cosas arregladas") + ". ";
            Hallazgo causa = quedan.Find(delegate(Hallazgo x) { return !x.Sintoma; });
            veredicto.Text = falla != null ? "La revisión no pudo terminar" : causa != null ? causa.Titulo : quedan.Count == 0 ? "No queda nada por arreglar" : "Sin una causa clara";
            progreso.Text = falla != null ? "Se quedó a medias: " + falla
                : arregle + (quedan.Count == 0 ? "Juega una partida y mira si ya va mejor." : causa == null ? "Copia el código de abajo y envíaselo a quien te pasó el programa." : "Lo que queda está abajo, lo más importante primero: pulsa su botón o sigue lo que dice.");
            codigo.Text = texto.Replace("\n", "\r\n"); copiar.Text = "Copiar código";
            buscar.Text = "Buscar otra vez"; vista = Vista.Hecho;
            paginas["Estado"].Acomodar();
            if (!solo) return;
            if (Config.LolAbierto()) Datos.Poner("revisar", true);          // se quedo a medias: otro dia
            else if (falla == null) Aviso("Estado", Juegos.Corto + " fue lento: ya hay un diagnóstico", arregle + (causa != null ? causa.Titulo + ". " : "") + "Haz clic para verlo.", ToolTipIcon.Info);
        }
    }
}
