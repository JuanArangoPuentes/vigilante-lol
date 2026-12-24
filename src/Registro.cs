using System;
using System.Drawing;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>
    /// Recomienda crear un usuario para la sala de voz. Sale una vez por version mientras no haya usuario: al instalar el
    /// programa y al actualizarlo. Se puede dejar para luego: esta tambien en el apartado «Sala de voz».
    /// </summary>
    class Registro : Form
    {
        const TextFormatFlags AJUSTE = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        /// <summary>Se ha creado el usuario.</summary>
        public event Action Creado;

        public static bool Toca { get { return Sala.Hay && Sala.Usuario == "" && Datos.Texto("sala preguntado", "") != Novedades.Version; } }

        public Registro()
        {
            Datos.Poner("sala preguntado", Novedades.Version);
            Text = Datos.NOMBRE; BackColor = Tema.Fondo; ForeColor = Tema.Texto;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) Tema.Escala = g.DpiX / 96f;
            Tema.Barra(this);
            int borde = Tema.P(26), util = Tema.P(460), y = Tema.P(22);
            y = Parrafo("Crear un usuario", Tema.Negrita(16), Tema.Texto, borde, y, util) + Tema.P(4);
            y = Parrafo("El programa tiene ahora una sala de voz para hablar mientras se juega, compartir la pantalla y enviar mensajes y archivos. Para entrar hace falta un nombre de usuario.", Tema.F(10.5f), Tema.Texto, borde, y, util) + Tema.P(14);
            TextBox nombre = new TextBox();
            nombre.Font = Tema.F(12); nombre.BackColor = Tema.Panel; nombre.ForeColor = Tema.Texto; nombre.BorderStyle = BorderStyle.FixedSingle; nombre.MaxLength = 24; nombre.AccessibleName = "Nombre de usuario";
            nombre.SetBounds(borde, y, util, Tema.P(32)); Controls.Add(nombre);
            y = nombre.Bottom + Tema.P(10);
            y = Parrafo("Código único: " + Sala.Codigo, Tema.Negrita(10.5f), Tema.Texto, borde, y, util);
            y = Parrafo("Lo crea el programa y distingue a dos personas que elijan el mismo nombre.", Tema.F(9.5f), Tema.Tenue, borde, y, util) + Tema.P(16);
            Button crea = Tema.Boton1("Crear usuario", true), luego = Tema.Boton1("Ahora no", false);
            crea.Location = new Point(borde, y); Controls.Add(crea);
            luego.Location = new Point(crea.Right + Tema.P(8), y); Controls.Add(luego);
            crea.Enabled = false; nombre.TextChanged += delegate { crea.Enabled = nombre.Text.Trim() != ""; };
            crea.Click += delegate { Datos.Poner("sala usuario", nombre.Text.Trim()); Datos.Anotar("Creado el usuario de la sala de voz."); Close(); if (Creado != null) Creado(); };
            luego.Click += delegate { Close(); };
            AcceptButton = crea; CancelButton = luego;
            ClientSize = new Size(util + borde * 2, crea.Bottom + Tema.P(22));
        }

        /// <summary>Pone un parrafo y devuelve donde acaba.</summary>
        int Parrafo(string texto, Font f, Color c, int x, int y, int ancho)
        {
            Label l = new Label();
            l.AutoSize = false; l.UseMnemonic = false; l.Font = f; l.ForeColor = c; l.Text = texto;
            l.SetBounds(x, y, ancho, TextRenderer.MeasureText(texto, f, new Size(ancho, 9999), AJUSTE).Height + Tema.P(2));
            Controls.Add(l);
            return l.Bottom;
        }
    }
}
