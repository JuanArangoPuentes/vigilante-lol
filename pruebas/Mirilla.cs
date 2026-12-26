using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Las ventanas de otro proceso vistas desde fuera, como las ve una persona: que pone en cada cosa, donde esta, y pulsarla o escribir en ella.</summary>
    static class Mirilla
    {
        [StructLayout(LayoutKind.Sequential)] struct MARCO { public int Izquierda, Arriba, Derecha, Abajo; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out MARCO m);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Nativo.CadaVentana f, IntPtr nada);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, StringBuilder l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        public static Rectangle Sitio(IntPtr h) { MARCO m; GetWindowRect(h, out m); return Rectangle.FromLTRB(m.Izquierda, m.Arriba, m.Derecha, m.Abajo); }
        public static string Clase(IntPtr h) { StringBuilder s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
        /// <summary>Lo que pone. A un control de otro proceso hay que preguntarselo a el (WM_GETTEXT): GetWindowText no lo da.</summary>
        public static string Texto(IntPtr h) { StringBuilder s = new StringBuilder(300); SendMessage(h, 0xD, new IntPtr(299), s); return s.ToString(); }
        /// <summary>Todo lo que se ve dentro de una ventana.</summary>
        public static List<IntPtr> Dentro(IntPtr ventana)
        {
            List<IntPtr> l = new List<IntPtr>();
            EnumChildWindows(ventana, delegate(IntPtr h, IntPtr nada) { if (Nativo.IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero);
            return l;
        }
        /// <summary>El boton o la casilla con ese texto, si se ve y se puede pulsar. Cero si no.</summary>
        public static IntPtr Que(IntPtr ventana, string texto) { return Dentro(ventana).Find(delegate(IntPtr h) { return IsWindowEnabled(h) && Texto(h) == texto; }); }
        public static bool Pulsa(IntPtr ventana, string texto) { IntPtr h = Que(ventana, texto); return h != IntPtr.Zero && Nativo.PostMessage(h, 0xF5, IntPtr.Zero, IntPtr.Zero); }          // BM_CLICK
        /// <summary>Cambia lo que ponga por ese texto, letra a letra.</summary>
        public static void Escribe(IntPtr caja, string texto) { SendMessage(caja, 0xB1, IntPtr.Zero, new IntPtr(-1)); foreach (char q in texto) SendMessage(caja, 0x102, new IntPtr(q), IntPtr.Zero); }          // EM_SETSEL y WM_CHAR
        /// <summary>En medio de la pantalla, sin que nada quede fuera ni detras de la barra de tareas.</summary>
        public static bool Centrada(IntPtr h, out string donde)
        {
            Rectangle w = Sitio(h), z = Screen.PrimaryScreen.WorkingArea; donde = w.X + "," + w.Y + " " + w.Width + "x" + w.Height + " en " + z.Width + "x" + z.Height;
            return Math.Abs(w.Left + w.Right - z.Left - z.Right) < 6 && w.Top >= z.Top && w.Bottom <= z.Bottom;
        }
    }
}
