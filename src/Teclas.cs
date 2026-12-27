using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Teclas para manejar la musica sin salir del juego: a pantalla completa, cambiar de ventana lo deja parado uno o dos segundos.
    /// Se le encargan a Windows, que avisa cuando se pulsan: no se mira el teclado, y al juego no se le toca. Solo mientras hay una
    /// cancion puesta; despues vuelven a ser de los demas programas.
    /// </summary>
    static class Teclas
    {
        [StructLayout(LayoutKind.Sequential)] struct MENSAJE { public IntPtr Ventana; public uint Que; public IntPtr A, B; public uint Hora; public int X, Y; }
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr ventana, int id, uint con, uint tecla);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr ventana, int id);
        [DllImport("user32.dll")] static extern int GetMessage(out MENSAJE m, IntPtr ventana, uint desde, uint hasta);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MENSAJE m, IntPtr ventana, uint desde, uint hasta, uint quita);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint hilo, uint que, IntPtr a, IntPtr b);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        const uint PULSADA = 0x312, CAMBIAN = 0x8001;
        const uint VALEN = 1 | 2 | 4 | 0x4000;                          // Alt, Ctrl, Mayus, y que mantenerla pulsada cuente una sola vez

        static readonly object candado = new object();
        static uint hilo;
        static string quiere = "";
        static Action<int> pulsada;
        static Action<string> ocupadas;

        /// <param name="l">Cada una con su numero, lo que se pulsa a la vez y la tecla: «1:16387:75,2:16387:76». Vacio, ninguna.</param>
        /// <param name="alPulsar">Recibe el numero de la que se ha pulsado.</param>
        /// <param name="alPonerlas">Recibe los numeros de las que ya tiene cogidas otro programa, o nada si valen todas.</param>
        public static void Poner(string l, Action<int> alPulsar, Action<string> alPonerlas)
        {
            lock (candado)
            {
                quiere = l; pulsada = alPulsar; ocupadas = alPonerlas;
                if (hilo == 0)
                {
                    if (l == "") return;                                // quien no pone musica no tiene ni el hilo
                    ManualResetEvent ya = new ManualResetEvent(false);
                    Thread h = new Thread(delegate() { MENSAJE m; PeekMessage(out m, IntPtr.Zero, 0, 0, 0); hilo = GetCurrentThreadId(); ya.Set(); Esperar(); });
                    h.IsBackground = true; h.Name = "las teclas de la música"; h.Priority = ThreadPriority.Highest; h.Start(); ya.WaitOne();
                }
                PostThreadMessage(hilo, CAMBIAN, IntPtr.Zero, IntPtr.Zero);
            }
        }

        /// <summary>Duerme hasta que Windows avisa. Las teclas solo las puede poner y quitar el hilo que las espera.</summary>
        static void Esperar()
        {
            List<int> puestas = new List<int>();
            MENSAJE m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                try
                {
                    if (m.Que == PULSADA) { Action<int> f = pulsada; if (f != null) f(m.A.ToInt32()); }
                    if (m.Que != CAMBIAN) continue;
                    string l, no = ""; Action<string> dice;
                    lock (candado) { l = quiere; dice = ocupadas; }
                    foreach (int n in puestas) UnregisterHotKey(IntPtr.Zero, n);
                    puestas.Clear();
                    foreach (string x in l.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] p = x.Split(':');
                        int n = int.Parse(p[0], CultureInfo.InvariantCulture);
                        uint con = uint.Parse(p[1], CultureInfo.InvariantCulture) & VALEN, tecla = uint.Parse(p[2], CultureInfo.InvariantCulture);
                        if (tecla > 0 && tecla < 255 && RegisterHotKey(IntPtr.Zero, n, con, tecla)) puestas.Add(n); else no += (no == "" ? "" : ",") + n;
                    }
                    if (dice != null) dice(no);
                }
                catch (Exception e) { Datos.Anotar("No se pudieron poner las teclas de la música: " + e.Message); }
            }
        }
    }
}
