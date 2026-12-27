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
        const uint SOBRE_NORMAL = 0x8000, BAJO_NORMAL = 0x4000, INACTIVO = 0x40;
        static readonly Guid MAXIMO = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");        // "Mejor rendimiento"
        static readonly Guid AHORRADOR = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        static readonly Guid EQUILIBRADO = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");

        static readonly Guid ALTO = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

        /// <summary>PC de mesa: sin bateria. Cambia que conviene hacer y que aconsejar.</summary>
        public static bool DeMesa { get { return SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery; } }

        // Telemetria y descargas de Windows. Solo se paran; su tipo de inicio no se toca. El indexador (WSearch) ya no:
        // Windows lo vuelve a encender solo a los pocos segundos y pararlo solo costaba un reinicio del servicio.
        static readonly string[] servicios = { "DiagTrack", "BITS", "DoSvc" };
        // Lo que se puede encontrar apuntado y hay que volver a encender, tambien de versiones anteriores.
        static readonly string[] devolver = { "WSearch", "DiagTrack", "BITS", "DoSvc" };

        // ---------- prioridad del juego ----------
        /// <summary>Un escalon, no Alta: con Alta los controladores y el antitrampas se quedan sin turno y no da mas FPS.</summary>
        public static uint PrioridadBuscada { get { return SOBRE_NORMAL; } }

        const int BaseBuscada = 10;
        /// <summary>La que se ve en la lista de procesos cuando uno esta frenado.</summary>
        public const int BaseFrenada = 6;

        /// <summary>Se mira en la lista de procesos de Windows: no hace falta abrir el juego para saberlo.</summary>
        public static bool JuegoBajo(Proc juego)
        {
            return !Datos.Simular && Juegos.SubePrioridad && juego.Base != BaseBuscada;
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
        /// <summary>true si lo ha frenado, false si no se pudo, y null si ya iba mas abajo que eso: ni se toca ni se apunta.</summary>
        public static bool? Frenar(Proc p)
        {
            if (Datos.Simular) return true;
            IntPtr h = p.Abrir(Nativo.AJUSTAR);
            if (h == IntPtr.Zero) return false;
            try
            {
                uint antes = Nativo.GetPriorityClass(h);
                if (antes == 0) return false;
                if (antes == INACTIVO) return null;             // las pestañas de fondo de un navegador, por ejemplo: esto las subiria
                if (antes == BAJO_NORMAL) antes = 0x20;         // heredada de un padre ya frenado: lo suyo es Normal
                Cambios.Apuntar(true, "proceso", p.Pid + ":" + p.Creado, antes.ToString(CultureInfo.InvariantCulture));
                Nativo.SetPriorityClass(h, BAJO_NORMAL);
                p.Base = BaseFrenada;                           // esta foto ya esta atendida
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

        /// <summary>Devuelve lo suyo a unos procesos frenados sin esperar al final de la partida: hacen falta ahora.</summary>
        public static void Devolver(HashSet<string> cuales)
        {
            List<string[]> l = Cambios.Lista(true).FindAll(delegate(string[] c) { return c[0] == "proceso" && cuales.Contains(c[1]); });
            foreach (string[] c in l) Soltar(c[1], c[2]);
            if (l.Count > 0) Cambios.Quitar(true, l);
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

        /// <summary>
        /// El modo guardado para una fuente ("enchufe" o "bateria"). Se lee y se escribe cada uno en su sitio: asi,
        /// si se enchufa o desenchufa a mitad, no se le pone a una fuente el modo de la otra. false en Windows 10.
        /// </summary>
        static bool ModoDe(string fuente, out Guid g)
        {
            g = Guid.Empty;
            try { return (fuente == "enchufe" ? Nativo.PowerGetUserConfiguredACPowerMode(out g) : Nativo.PowerGetUserConfiguredDCPowerMode(out g)) == 0; }
            catch (EntryPointNotFoundException) { return false; }
        }

        static bool PonerModo(string fuente, Guid g)
        {
            try { return (fuente == "enchufe" ? Nativo.PowerSetUserConfiguredACPowerMode(ref g) : Nativo.PowerSetUserConfiguredDCPowerMode(ref g)) == 0; }
            catch (EntryPointNotFoundException) { return false; }
        }

        /// <summary>
        /// Portatil que, enchufado, no esta en «Mejor rendimiento»: recibe menos vatios y todo va mas lento. Los modos
        /// solo cuentan con el plan Equilibrado; con otro plan no se avisa.
        /// </summary>
        public static bool EnchufeLento()
        {
            Guid g;
            return !DeMesa && Plan() == EQUILIBRADO && ModoDe("enchufe", out g) && g != MAXIMO;
        }

        /// <summary>
        /// Lo pide el usuario desde Estado: «Mejor rendimiento» siempre que este enchufado, no solo al jugar. Se apunta
        /// como cambio permanente, para que «Deshacer todo» lo devuelva a como estaba.
        /// </summary>
        public static string EnchufeAlMaximo()
        {
            if (Datos.Simular) return "Listo (simulado).";
            string[] t = Cambios.Buscar(true, "modo", "enchufe");          // si LoL esta abierto, el original es el apuntado
            Guid antes;
            string original = t != null ? t[2] : ModoDe("enchufe", out antes) ? antes.ToString() : null;
            if (original == null || !PonerModo("enchufe", MAXIMO)) return "No se pudo. Cámbialo en Configuración > Sistema > Energía y batería > Modo de energía.";
            Cambios.Apuntar(false, "modo", "enchufe", original);
            if (t != null) Cambios.Quitar(true, new List<string[]> { t });         // ya no se devuelve al cerrar LoL
            return "Listo. Con el cargador puesto, Windows irá siempre en «Mejor rendimiento».";
        }

        /// <summary>Devuelve el modo de una fuente. En Windows 10 solo se puede con esa fuente puesta.</summary>
        public static bool DevolverModo(string fuente, string modo)
        {
            Guid g = new Guid(modo);
            return PonerModo(fuente, g) || (fuente == Fuente() && Nativo.PowerSetActiveOverlayScheme(g) == 0);
        }

        /// <summary>Windows 11: el modo de cada fuente se puede leer y devolver aunque no sea la que esta puesta.</summary>
        public static bool PorFuente { get { Guid g; return ModoDe("enchufe", out g); } }

        /// <summary>true si cambio algo.</summary>
        public static bool EnergiaAlMaximo() { return EnergiaAlMaximo(true); }

        /// <param name="tocarPlan">false: solo el modo. El plan vale para enchufado y bateria a la vez.</param>
        public static bool EnergiaAlMaximo(bool tocarPlan)
        {
            if (Datos.Simular) return false;
            bool hizo = false;
            Guid plan = Plan(), modo;
            if (tocarPlan && DeMesa && (plan == AHORRADOR || plan == EQUILIBRADO))
            {
                bool nuevo = Cambios.Buscar(true, "plan", "energia") == null;
                Cambios.Apuntar(true, "plan", "energia", plan.ToString());
                Guid a = ALTO;
                if (Nativo.PowerSetActiveScheme(IntPtr.Zero, ref a) == 0) return true;
                // Ese plan no existe: no se apunta un cambio que no se hizo, y se sigue abajo.
                if (nuevo) Cambios.Quitar(true, new List<string[]> { new string[] { "plan", "energia", plan.ToString() } });
            }
            if (tocarPlan && plan == AHORRADOR)
            {
                Cambios.Apuntar(true, "plan", "energia", plan.ToString());
                Guid e = EQUILIBRADO;
                hizo = Nativo.PowerSetActiveScheme(IntPtr.Zero, ref e) == 0;
            }
            // En Windows 11, el de enchufado y el de bateria a la vez: si se quita o se pone el cargador a mitad, el juego sigue igual.
            if (PorFuente)
            {
                foreach (string cual in new string[] { "enchufe", "bateria" })
                    if (!(cual == "bateria" && DeMesa) && ModoDe(cual, out modo) && modo != MAXIMO)
                    {
                        Cambios.Apuntar(true, "modo", cual, modo.ToString());
                        hizo |= PonerModo(cual, MAXIMO);
                    }
                return hizo;
            }
            string f = Fuente();
            try
            {
                if (Nativo.PowerGetActualOverlayScheme(out modo) == 0 && modo != MAXIMO)
                {
                    Cambios.Apuntar(true, "modo", f, modo.ToString());
                    hizo |= Nativo.PowerSetActiveOverlayScheme(MAXIMO) == 0;
                }
            }
            catch (EntryPointNotFoundException) { }                 // Windows viejo
            return hizo;
        }

        // ---------- resolucion de la pantalla ----------
        /// <summary>
        /// Pone la pantalla del PC en la misma resolucion que el juego: asi el juego no tiene que cambiarla al entrar
        /// y la imagen no baila. Es temporal (no se guarda en Windows) y se devuelve al terminar la partida.
        /// </summary>
        public static bool PantallaComoElJuego(int ancho, int alto)
        {
            if (Datos.Simular || ancho < 640 || alto < 480) return false;
            Nativo.MODO m = new Nativo.MODO();
            m.Tamano = (ushort)Marshal.SizeOf(typeof(Nativo.MODO));
            if (!Nativo.EnumDisplaySettings(null, Nativo.MODO_ACTUAL, ref m)) return false;
            if (m.Ancho == (uint)ancho && m.Alto == (uint)alto) return false;       // ya la tiene: no se toca
            string antes = m.Ancho.ToString(CultureInfo.InvariantCulture) + "x" + m.Alto.ToString(CultureInfo.InvariantCulture);
            m.Ancho = (uint)ancho; m.Alto = (uint)alto; m.Campos = Nativo.ANCHO_ALTO;
            if (Nativo.ChangeDisplaySettings(ref m, Nativo.PROBAR) != 0) return false;      // esta pantalla no admite ese modo
            Cambios.Apuntar(true, "pantalla", "resolución", antes);                 // apuntado antes de cambiar: si algo falla, se devuelve
            if (Nativo.ChangeDisplaySettings(ref m, Nativo.TEMPORAL) == 0) return true;
            PantallaComoEstaba();
            return false;
        }

        /// <summary>Devuelve la pantalla a la resolucion que tiene guardada Windows.</summary>
        public static bool PantallaComoEstaba()
        {
            try { return Nativo.ChangeDisplaySettings(IntPtr.Zero, 0) == 0; }
            catch (EntryPointNotFoundException) { return false; }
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
        public static int Restaurar() { return Restaurar(false, false); }

        /// <param name="dejarEnergia">true: el cliente de LoL sigue abierto, y la energia se queda alta mientras se pueda devolver luego (Queda).</param>
        /// <param name="dejarFrenados">true: por lo mismo, los programas frenados siguen cediendo el paso.</param>
        public static int Restaurar(bool dejarEnergia, bool dejarFrenados)
        {
            List<string[]> lista = Cambios.Lista(true), quedan = new List<string[]>();
            if (lista.Count == 0) return 0;
            List<Proc> foto = lista.Exists(delegate(string[] c) { return c[0] == "proceso"; }) ? Foto.Tomar() : null;
            foreach (string[] c in lista)
            {
                if ((dejarEnergia && Queda(c)) || (dejarFrenados && c[0] == "proceso") || DeOtraSesion(c, foto)) { quedan.Add(c); continue; }
                try { if (!Devuelto(c)) quedan.Add(c); }
                catch { quedan.Add(c); }
            }
            // Solo se borra lo devuelto: lo que otro hilo apunto o quito mientras tanto se respeta.
            List<string[]> hechos = lista.FindAll(delegate(string[] c) { return !quedan.Contains(c); });
            Cambios.Quitar(true, hechos);
            return hechos.Count;                                // lo que se deja a proposito no cuenta como devuelto
        }

        /// <summary>Hace la vuelta atras de un apunte. false si no se ha podido.</summary>
        static bool Devuelto(string[] c)
        {
            if (c[0] == "proceso") Soltar(c[1], c[2]);
            else if (c[0] == "plan") { Guid g = new Guid(c[2]); return Nativo.PowerSetActiveScheme(IntPtr.Zero, ref g) == 0; }
            else if (c[0] == "modo") return DevolverModo(c[1], c[2]);
            else if (c[0] == "pantalla") return PantallaComoEstaba();
            else if (c[0] == "servicio" && Array.IndexOf(devolver, c[1]) >= 0)
                using (ServiceController s = new ServiceController(c[1]))
                {
                    if (s.Status == ServiceControllerStatus.StopPending) s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                    if (s.Status == ServiceControllerStatus.Stopped) s.Start();
                }
            return true;
        }

        /// <summary>Un programa frenado por otra persona que tiene su partida en marcha en el mismo equipo, en su propia sesion de Windows.</summary>
        static bool DeOtraSesion(string[] c, List<Proc> foto)
        {
            return c[0] == "proceso" && foto.Exists(delegate(Proc p) { return p.Sesion != Reglas.MiSesion && p.Pid + ":" + p.Creado == c[1]; });
        }

        /// <summary>
        /// Windows se esta apagando y puede cortar en cualquier momento. Solo lo que sobrevive al apagado: la energia y la
        /// pantalla. Los programas se van con el, y los servicios vuelven solos al encender.
        /// </summary>
        public static void AlApagar()
        {
            List<string[]> hechos = new List<string[]>();
            foreach (string[] c in Cambios.Lista(true))
                if (c[0] == "plan" || c[0] == "modo" || c[0] == "pantalla") try { if (Devuelto(c)) hechos.Add(c); } catch (Exception) { }
            if (hechos.Count > 0) Cambios.Quitar(true, hechos);
        }

        /// <summary>
        /// Lo que se deja subido con el cliente abierto: el plan solo en PC de mesa, y el modo solo si luego se puede devolver aunque se
        /// enchufe o se desenchufe a mitad (Windows 11). Lo demas se devuelve.
        /// </summary>
        static bool Queda(string[] c) { return (c[0] == "plan" && DeMesa) || (c[0] == "modo" && (PorFuente || (DeMesa && c[1] == "enchufe"))); }

        /// <summary>Queda la energia subida a proposito (y apuntada para devolverla al cerrar LoL).</summary>
        public static bool EnergiaSubida() { return Cambios.Lista(true).Exists(Queda); }

        /// <summary>Hay algo de energia sin devolver, de la fuente que sea.</summary>
        public static bool EnergiaPendiente()
        {
            return Cambios.Lista(true).Exists(delegate(string[] c) { return c[0] == "plan" || c[0] == "modo"; });
        }
    }
}
