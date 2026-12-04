using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Windows.Forms;

namespace VigilanteLoL
{
    /// <summary>Cambios de Windows que solo duran lo que dura la partida.</summary>
    static class Ajustes
    {
        const uint ALTA = 0x80, SOBRE_NORMAL = 0x8000, BAJO_NORMAL = 0x4000;
        static readonly Guid MAXIMO = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");        // "Mejor rendimiento"
        static readonly Guid AHORRADOR = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        static readonly Guid EQUILIBRADO = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

        static readonly Guid ALTO = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

        /// <summary>PC de mesa: sin bateria. Cambia que conviene hacer y que aconsejar.</summary>
        public static bool DeMesa { get { return SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery; } }

        // Indexador, telemetria y descargas de Windows. Solo se paran; su tipo de inicio no se toca.
        static readonly string[] servicios = { "WSearch", "DiagTrack", "BITS", "DoSvc" };

        // ---------- prioridad del juego ----------
        public static uint PrioridadBuscada
        {
            get { return Environment.ProcessorCount >= 6 ? ALTA : SOBRE_NORMAL; }   // con pocos nucleos, Alta dejaria sin CPU al sonido y la red
        }

        static int BaseBuscada { get { return PrioridadBuscada == ALTA ? 13 : 10; } }

        /// <summary>Se mira en la lista de procesos de Windows: no hace falta abrir el juego para saberlo.</summary>
        public static bool JuegoBajo(Proc juego)
        {
            return !Datos.Simular && juego.Nombre.Equals(Lol.JUEGO, StringComparison.OrdinalIgnoreCase) && juego.Base != BaseBuscada;
        }

        /// <summary>Lo unico que se toca del juego, y solo una vez por partida si nadie la cambia: su prioridad.</summary>
        public static bool SubirJuego(Proc juego)
        {
            juego.Base = BaseBuscada;                           // esta foto ya esta atendida: no abrirlo otra vez por ella
            IntPtr h = juego.Abrir(Nativo.AJUSTAR);
            if (h == IntPtr.Zero) return false;
            try { return Nativo.SetPriorityClass(h, PrioridadBuscada); }
            finally { Nativo.CloseHandle(h); }
        }

        // ---------- programas de fondo ----------
        public static bool Frenar(Proc p)
        {
            if (Datos.Simular) return true;
            IntPtr h = p.Abrir(Nativo.AJUSTAR);
            if (h == IntPtr.Zero) return false;
            try
            {
                uint antes = Nativo.GetPriorityClass(h);
                if (antes == 0) return false;
                if (antes == BAJO_NORMAL) antes = 0x20;         // heredada de un padre ya frenado: lo suyo es Normal
                Cambios.Apuntar(true, "proceso", p.Pid + ":" + p.Creado, antes.ToString(CultureInfo.InvariantCulture));
                Nativo.SetPriorityClass(h, BAJO_NORMAL);
                Ahorro(h, 1);
                int disco = 1;                                  // 1 = baja; 2 = normal
                Nativo.NtSetInformationProcess(h, 33, ref disco, 4);
                return true;
            }
            finally { Nativo.CloseHandle(h); }
        }

        static void Ahorro(IntPtr h, uint estado)
        {
            Nativo.AHORRO a = new Nativo.AHORRO();
            a.Version = 1; a.Control = estado; a.Estado = estado;   // control 0 = que decida Windows, como de fabrica
            Nativo.SetProcessInformation(h, 4, ref a, 12);
        }

        static void Soltar(string que, string antes)
        {
            string[] c = que.Split(':');
            Proc p = new Proc();
            p.Pid = int.Parse(c[0], CultureInfo.InvariantCulture);
            p.Creado = long.Parse(c[1], CultureInfo.InvariantCulture);
            IntPtr h = p.Abrir(Nativo.AJUSTAR);
            if (h == IntPtr.Zero) return;                           // ya se cerro
            Nativo.SetPriorityClass(h, uint.Parse(antes, CultureInfo.InvariantCulture));
            Ahorro(h, 0);
            int disco = 2;
            Nativo.NtSetInformationProcess(h, 33, ref disco, 4);
            Nativo.CloseHandle(h);
        }

        /// <summary>Pide a un programa de fondo que suelte la RAM que no esta usando.</summary>
        public static void SoltarMemoria(Proc p)
        {
            if (Datos.Simular) return;
            IntPtr h = p.Abrir(Nativo.CUOTA);
            if (h == IntPtr.Zero) return;
            Nativo.EmptyWorkingSet(h);
            Nativo.CloseHandle(h);
        }

        // ---------- energia ----------
        static Guid Plan()
        {
            IntPtr g;
            if (Nativo.PowerGetActiveScheme(IntPtr.Zero, out g) != 0) return Guid.Empty;
            Guid r = (Guid)Marshal.PtrToStructure(g, typeof(Guid));
            Nativo.LocalFree(g);
            return r;
        }

        /// <summary>Windows guarda un modo para enchufado y otro para bateria: cada uno se devuelve a su sitio.</summary>
        static string Fuente() { return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? "bateria" : "enchufe"; }

        /// <summary>true si cambio algo.</summary>
        public static bool EnergiaAlMaximo()
        {
            if (Datos.Simular) return false;
            bool hizo = false;
            Guid plan = Plan(), modo;
            if (DeMesa && (plan == AHORRADOR || plan == EQUILIBRADO))
            {
                Cambios.Apuntar(true, "plan", "energia", plan.ToString());
                Guid a = ALTO;
                if (Nativo.PowerSetActiveScheme(IntPtr.Zero, ref a) == 0) return true;      // si ese plan no existe, sigue abajo
            }
            if (plan == AHORRADOR)
            {
                Cambios.Apuntar(true, "plan", "energia", plan.ToString());
                Guid e = EQUILIBRADO;
                hizo = Nativo.PowerSetActiveScheme(IntPtr.Zero, ref e) == 0;
            }
            try
            {
                if (Nativo.PowerGetActualOverlayScheme(out modo) == 0 && modo != MAXIMO)
                {
                    Cambios.Apuntar(true, "modo", Fuente(), modo.ToString());
                    hizo |= Nativo.PowerSetActiveOverlayScheme(MAXIMO) == 0;
                }
            }
            catch (EntryPointNotFoundException) { }                 // Windows viejo
            return hizo;
        }

        // ---------- servicios ----------
        public static int PausarServicios()
        {
            int n = 0;
            if (!Datos.EsAdmin || Datos.Simular) return 0;
            foreach (string s in servicios)
            {
                try
                {
                    using (ServiceController c = new ServiceController(s))
                    {
                        if (c.Status != ServiceControllerStatus.Running || !c.CanStop) continue;
                        // Parar uno para tambien los que dependen de el, y esos no volverian a encenderse.
                        if (Array.Exists(c.DependentServices, delegate(ServiceController d) { return d.Status != ServiceControllerStatus.Stopped; })) continue;
                        Cambios.Apuntar(true, "servicio", s, "encendido");
                        c.Stop();
                        n++;
                    }
                }
                catch { }                                           // no existe o no se deja: no pasa nada
            }
            return n;
        }

        // ---------- vuelta atras ----------
        /// <summary>Devuelve Windows a como estaba antes de la partida. Se puede llamar siempre.</summary>
        public static int Restaurar()
        {
            List<string[]> lista = Cambios.Lista(true), quedan = new List<string[]>();
            if (lista.Count == 0) return 0;
            foreach (string[] c in lista)
            {
                try
                {
                    if (c[0] == "proceso") Soltar(c[1], c[2]);
                    else if (c[0] == "plan") { Guid g = new Guid(c[2]); if (Nativo.PowerSetActiveScheme(IntPtr.Zero, ref g) != 0) quedan.Add(c); }
                    else if (c[0] == "modo") { if (c[1] != Fuente() || Nativo.PowerSetActiveOverlayScheme(new Guid(c[2])) != 0) quedan.Add(c); }
                    else if (c[0] == "servicio" && Array.IndexOf(servicios, c[1]) >= 0)
                        using (ServiceController s = new ServiceController(c[1]))
                        {
                            if (s.Status == ServiceControllerStatus.StopPending) s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                            if (s.Status == ServiceControllerStatus.Stopped) s.Start();
                        }
                }
                catch { quedan.Add(c); }
            }
            Cambios.Quedan(true, quedan);
            return lista.Count - quedan.Count;
        }
    }
}
