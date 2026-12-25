using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Internet mientras se juega. Con Wi-Fi, Windows busca otras redes cada cierto tiempo y en cada busqueda la
    /// conexion se corta una decima de segundo o mas: aqui se le pide que no lo haga durante la partida. Es una
    /// llamada documentada que Windows deshace solo al cerrar, aunque el programa muera.
    /// </summary>
    static class Red
    {
        [DllImport("wlanapi.dll")]
        static extern uint WlanOpenHandle(uint version, IntPtr nada, out uint negociada, out IntPtr h);
        [DllImport("wlanapi.dll")]
        static extern uint WlanCloseHandle(IntPtr h, IntPtr nada);
        [DllImport("wlanapi.dll")]
        static extern uint WlanEnumInterfaces(IntPtr h, IntPtr nada, out IntPtr lista);
        [DllImport("wlanapi.dll")]
        static extern uint WlanSetInterface(IntPtr h, ref Guid tarjeta, int que, uint largo, ref int valor, IntPtr nada);
        [DllImport("wlanapi.dll")]
        static extern uint WlanQueryInterface(IntPtr h, ref Guid tarjeta, int que, IntPtr nada, out uint largo, out IntPtr dato, IntPtr tipo);
        [DllImport("wlanapi.dll")]
        static extern void WlanFreeMemory(IntPtr p);

        const int BUSCAR = 2, EN_DIRECTO = 3, CANAL = 8;
        static readonly object candado = new object();
        static IntPtr manija = IntPtr.Zero;
        static Timer pulso;
        static readonly List<double> casa = new List<double>(), fuera = new List<double>();
        static int perdidos, vueltas;

        /// <summary>Tarjetas Wi-Fi conectadas ahora.</summary>
        static List<Guid> Tarjetas(IntPtr h)
        {
            List<Guid> l = new List<Guid>();
            IntPtr p;
            if (WlanEnumInterfaces(h, IntPtr.Zero, out p) != 0) return l;
            int n = Marshal.ReadInt32(p);
            for (int i = 0; i < n; i++)
            {
                IntPtr t = new IntPtr(p.ToInt64() + 8 + i * 532L);          // identificador (16), nombre (512) y estado (4)
                if (Marshal.ReadInt32(t, 528) == 1) l.Add((Guid)Marshal.PtrToStructure(t, typeof(Guid)));
            }
            WlanFreeMemory(p);
            return l;
        }

        static int Leer(IntPtr h, Guid g, int que)
        {
            uint n; IntPtr d;
            if (WlanQueryInterface(h, ref g, que, IntPtr.Zero, out n, out d, IntPtr.Zero) != 0) return -1;
            int v = Marshal.ReadInt32(d);
            WlanFreeMemory(d);
            return v;
        }

        /// <summary>true si se juega por Wi-Fi y acepto no interrumpir.</summary>
        static bool Calmar()
        {
            bool si = false;
            foreach (Guid g0 in Tarjetas(manija))
            {
                Guid g = g0;
                int uno = 1, cero = 0;
                if (Leer(manija, g, EN_DIRECTO) == 1) { si = true; continue; }          // Windows lo apaga si la conexion se cae
                si |= WlanSetInterface(manija, ref g, EN_DIRECTO, 4, ref uno, IntPtr.Zero) == 0;
                WlanSetInterface(manija, ref g, BUSCAR, 4, ref cero, IntPtr.Zero);
            }
            return si;
        }

        public static void Empezar()
        {
            lock (candado)
            {
                if (pulso != null) return;
                casa.Clear(); fuera.Clear(); perdidos = vueltas = 0;
                uint v;
                try
                {
                    if (WlanOpenHandle(2, IntPtr.Zero, out v, out manija) != 0) manija = IntPtr.Zero;
                    else if (Calmar()) Datos.Anotar("Wi-Fi en modo juego: no buscará otras redes mientras juegas.");
                }
                catch (DllNotFoundException) { manija = IntPtr.Zero; }              // PC sin Wi-Fi
                pulso = new Timer(delegate { Pulso(); }, null, 3000, 5000);
            }
        }

        /// <summary>Deja el Wi-Fi como estaba. Devuelve como fue la conexion, o vacio si no hay datos.</summary>
        public static string Terminar()
        {
            lock (candado)
            {
                if (pulso == null) return "";
                pulso.Dispose(); pulso = null;
                if (manija != IntPtr.Zero) WlanCloseHandle(manija, IntPtr.Zero);
                manija = IntPtr.Zero;
                return Resumen(casa, fuera, perdidos);
            }
        }

        static void Pulso()
        {
            if (!Monitor.TryEnter(candado)) return;                                 // la vuelta anterior aun no acaba
            try
            {
                if (pulso == null) return;
                if (manija != IntPtr.Zero && ++vueltas % 3 == 0) try { Calmar(); } catch (Exception) { }
            }
            finally { Monitor.Exit(candado); }
            double a, b;
            try { a = Eco(Puerta()); b = Eco(FUERA); }
            catch (Exception) { return; }                           // la tarjeta puede desaparecer a media partida
            lock (candado)
            {
                if (a >= 0) casa.Add(a);
                if (b >= 0) fuera.Add(b); else perdidos++;
            }
        }

        static readonly IPAddress FUERA = IPAddress.Parse("1.1.1.1");

        static IPAddress Puerta()
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) return g.Address;
            }
            return null;
        }

        /// <summary>Milisegundos, o -1 si no contesta.</summary>
        static double Eco(IPAddress a)
        {
            if (a == null) return -1;
            try { using (Ping p = new Ping()) { PingReply r = p.Send(a, 1000); return r.Status == IPStatus.Success ? r.RoundtripTime : -1; } }
            catch (PingException) { return -1; }
        }

        static double Parte(List<double> l, double cuanto) { List<double> o = new List<double>(l); o.Sort(); return o[(int)Math.Min(o.Count - 1, o.Count * cuanto)]; }

        static string Resumen(List<double> c, List<double> f, int sin)
        {
            if (f.Count < 5) return "";                             // hay redes que no dejan pasar el ping
            string s = "Internet durante la partida: ";
            if (c.Count > 4) s += "hasta tu router " + Parte(c, 0.5).ToString("0") + " ms (los peores, " + Parte(c, 0.95).ToString("0") + "), ";
            s += "hasta fuera " + Parte(f, 0.5).ToString("0") + " ms (los peores, " + Parte(f, 0.95).ToString("0") + ")";
            return s + (sin > 0 ? ", " + sin + " sin respuesta" : "") + ".";
        }

        /// <summary>
        /// Prueba corta para el diagnostico: {router mediana, router peor, fuera mediana, fuera peor}, -1 si no contesta nunca, y
        /// detras cuantos se perdieron hacia fuera, cuantos hacia el router y de cuantos.
        /// </summary>
        public static double[] Probar()
        {
            List<double> c = new List<double>(), f = new List<double>();
            IPAddress p = Puerta();
            for (int i = 0; i < 15; i++) { c.Add(Eco(p)); f.Add(Eco(FUERA)); Thread.Sleep(150); }
            return Cuentas(c, f);
        }

        /// <summary>Las cuentas de esa prueba, con lo que tardo cada intento: -1, sin respuesta. Los perdidos no entran en los tiempos.</summary>
        public static double[] Cuentas(List<double> c, List<double> f)
        {
            Predicate<double> llega = delegate(double ms) { return ms >= 0; };
            List<double> a = c.FindAll(llega), b = f.FindAll(llega);
            return new double[] { a.Count > 0 ? Parte(a, 0.5) : -1, a.Count > 0 ? Parte(a, 1) : -1, b.Count > 0 ? Parte(b, 0.5) : -1, b.Count > 0 ? Parte(b, 1) : -1,
                f.Count - b.Count, c.Count - a.Count, f.Count };
        }

        /// <summary>Hay internet aunque el ping este bloqueado.</summary>
        public static bool Responde()
        {
            try { using (TcpClient c = new TcpClient()) return c.BeginConnect(FUERA, 443, null, null).AsyncWaitHandle.WaitOne(3000) && c.Connected; }
            catch (Exception) { return false; }
        }

        /// <summary>Canal del Wi-Fi: de 1 a 14 es la banda lenta de 2,4 GHz. 0 si no hay Wi-Fi.</summary>
        public static int Canal()
        {
            uint v; IntPtr h;
            try
            {
                if (WlanOpenHandle(2, IntPtr.Zero, out v, out h) != 0) return 0;
                int c = 0;
                foreach (Guid g in Tarjetas(h)) c = Math.Max(c, Leer(h, g, CANAL));
                WlanCloseHandle(h, IntPtr.Zero);
                return c;
            }
            catch (DllNotFoundException) { return 0; }
        }
    }
}
