using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VigilanteLoL
{
    enum Fase { Esperando, Cliente, Partida }

    /// <summary>Lo que la ventana ensena. Se cambia entero, nunca a medias.</summary>
    class Estado
    {
        public Fase Fase;
        public double Fps, Media, Cpu, Grafica, Limite = 100, RamLibreMB, RamTotalMB, Ping;
        public string Motivo = "";
        public double[] Serie = new double[0];          // FPS de la partida, uno cada 10 segundos
        public bool Limpio;                             // en el cliente: ya se cerro lo que se podia cerrar
    }

    /// <summary>Resultado de una partida vigilada.</summary>
    class Resumen
    {
        public double Media, Minimo, Grafica;           // Grafica: su uso medio en %, 0 si no se sabe
        public int Trabas, Segundos;
        public bool Topado;                             // FPS clavados: los limita la sincronizacion o un tope, no el PC
        public bool SinTocar;                           // partida de control: el programa midio y no toco nada
        public bool Mixta;                              // a medias (se pulso el boton o se empezo a mirar tarde): no sirve para comparar
        public string Juego;                            // con cual se empezo: el elegido puede cambiar a mitad
        public string Causa = "";
        public Dictionary<string, int> Causas = new Dictionary<string, int>();
    }

    class Vigilante
    {
        readonly Thread hilo;
        readonly ManualResetEvent parar = new ManualResetEvent(false);
        volatile Estado ahora = new Estado();
        public Estado Ahora { get { return ahora; } }
        public event Action<Resumen> Termino;
        public event Action Desocupado;                 // ni juego ni cliente abiertos
        public event Action Libre;                      // no se esta jugando, aunque el cliente este abierto

        // --- partida en curso ---
        Proc juego;
        int ausente, sinVentana;
        bool subido;                                    // la prioridad del juego: una vez por partida, y nada mas
        /// <summary>Partida de control: no se cierra ni se cambia nada, solo se mide, para poder comparar.</summary>
        volatile bool control;
        public bool Control { get { return control; } }
        bool barrido;
        string clienteVisto = "";
        DateTime finPartida;
        /// <summary>Desde cuando no hay ni juego ni cliente abiertos.</summary>
        public DateTime OciosoDesde = DateTime.UtcNow;
        bool esLol;
        List<Muestra> Nuevas() { return esLol ? lector.Nuevas() : cuadros != null ? cuadros.Nuevas() : new List<Muestra>(); }
        LectorPartida lector;                           // con LoL
        Cuadros cuadros;                                // con los demas
        Medidor medidor;
        Resumen res;
        DateTime inicio, repaso, medida;
        readonly List<double> fps = new List<double>();
        string ultimaCausa = "";
        int seguidas;
        Muestra anterior;

        bool energiaCliente;                            // ya se subio la energia en esta apertura del cliente
        PowerLineStatus lineaVista;
        /// <summary>PC de mesa, o portatil con el cargador puesto.</summary>
        public static bool Enchufado { get { return Ajustes.DeMesa || SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online; } }
        /// <summary>
        /// Con el cliente abierto se sube la energia si esta enchufado y se puede devolver luego a su sitio aunque se
        /// desenchufe: PC de mesa, o Windows 11 (modo por fuente). En Windows 10 solo en la partida, como antes.
        /// </summary>
        public static bool SubeEnCliente { get { return Datos.Si("energía", true) && Enchufado && (Ajustes.DeMesa || Ajustes.PorFuente); } }

        bool delBoton;                                  // lo que hay en la cola lo pidio la persona con el boton
        bool clienteBarrido;                            // al empezar la partida ya se habia empezado a cerrar en el cliente
        volatile bool limpiar;
        /// <summary>Cierra ahora lo que no hace falta, sin esperar a la partida.</summary>
        public void LimpiarYa() { limpiar = true; }

        // --- cierre gradual ---
        class Pedido { public App App; public DateTime Cuando, Visto, Despedido; }
        readonly List<KeyValuePair<string, long>> cerradas = new List<KeyValuePair<string, long>>();
        /// <summary>Lo que se ha cerrado desde que se abrio LoL, con la memoria que ocupaba.</summary>
        public List<KeyValuePair<string, long>> Cerradas { get { lock (cerradas) return new List<KeyValuePair<string, long>>(cerradas); } }
        /// <summary>Lo que se cerro y lo habia abierto la persona: se le puede devolver al terminar de jugar.</summary>
        readonly List<string> reabrir = new List<string>();
        /// <summary>Al terminar de jugar hay programas que volver a abrir: hasta entonces el programa no se puede reiniciar.</summary>
        public bool PorReabrir { get { return reabrir.Count > 0 && Datos.Si("reabrir", false); } }
        /// <summary>Ya se jugo (o al menos se abrio LoL) desde que se cerraron: si se cerro con el boton para jugar luego, aun no toca.</summary>
        bool volver;
        /// <summary>Segundos sin juego ni cliente para dar por terminado el rato de jugar.</summary>
        public static int EsperaReabrir = 180;

        readonly Queue<App> cola = new Queue<App>();
        Pedido pedido;
        readonly HashSet<string> frenados = new HashSet<string>();
        readonly HashSet<string> avisados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);     // «Freno X», una vez por partida
        // Todo por instancia (pid:creado), no por nombre: si la persona lo vuelve a abrir es otro y tiene su intento.
        readonly HashSet<string> negadas = new HashSet<string>();        // no quiso cerrarse o pidio que no
        readonly HashSet<string> reabiertas = new HashSet<string>();     // Windows lo volvio a abrir solo nada mas cerrarlo
        readonly HashSet<string> aManoVistos = new HashSet<string>();    // se le vio ventana: lo abrio la persona
        readonly Dictionary<string, DateTime> cerradoEn = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        const int REABRE = 120;                                          // segundos: si vuelve antes, no lo abrio nadie

        static string Clave(Proc p) { return p.Pid + ":" + p.Creado; }
        bool Dejada(App a) { return a.Procesos.Exists(delegate(Proc p) { return negadas.Contains(Clave(p)) || reabiertas.Contains(Clave(p)); }); }
        void Olvidar() { negadas.Clear(); reabiertas.Clear(); aManoVistos.Clear(); cerradoEn.Clear(); }

        /// <summary>Con LoL abierto, cada vuelta: lo que tiene ventana visible lo esta usando la persona.</summary>
        void VerVentanas(List<Proc> foto)
        {
            Dictionary<int, List<IntPtr>> v = Foto.Ventanas(true);
            foreach (Proc p in foto) if (v.ContainsKey(p.Pid)) aManoVistos.Add(Clave(p));
        }

        // --- consumo por proceso ---
        Dictionary<string, long[]> consumo = new Dictionary<string, long[]>();
        DateTime consumoHora;

        public Vigilante()
        {
            hilo = new Thread(Bucle);
            hilo.IsBackground = true;
            hilo.Name = "motor";
        }

        public void Empezar()
        {
            int n = Ajustes.Restaurar();
            if (n > 0) Datos.Anotar("De una partida anterior quedaba " + Frase.N(n, "ajuste", "ajustes") + " por devolver. Windows ya está como estaba.");
            Inventario.Renovar();
            hilo.Start();
        }

        /// <summary>Windows se apaga: no hay tiempo de esperar a nada. Se llama antes que a Parar.</summary>
        public void Apagar() { parar.Set(); Ajustes.AlApagar(); }

        /// <summary>Para y deja Windows como estaba.</summary>
        public void Parar()
        {
            parar.Set();
            if (hilo.IsAlive) hilo.Join(8000);
            if (cuadros != null) { cuadros.Dispose(); cuadros = null; }
            Red.Terminar();
            Ajustes.Restaurar();
        }

        void Bucle()
        {
            int espera = 2000;
            while (!parar.WaitOne(espera))
            {
                try { espera = Vuelta(); }
                catch (Exception e)
                {
                    Datos.Anotar("Fallo en la vigilancia (continúa): " + e.GetType().Name + " " + e.Message);
                    espera = 5000;
                }
            }
        }

        int Vuelta()
        {
            List<Proc> foto = Foto.Tomar();
            if (juego != null && res.Juego != Juegos.Clave) Fin();          // el usuario ha elegido otro
            // Mientras siga vivo es el mismo juego, aunque su ventana parpadee al cargar o al cambiar de pantalla.
            Proc j = juego == null ? null : foto.Find(delegate(Proc p) { return p.Pid == juego.Pid && p.Creado == juego.Creado; });
            // Hay juegos que se quedan junto al reloj al cerrarlos (Roblox): un minuto sin ventana es haber terminado.
            if (j != null && !esLol) { sinVentana = Foto.Ventanas(true).ContainsKey(j.Pid) ? 0 : sinVentana + 1; if (sinVentana > 30) j = null; }
            // Lo primero que abre ventana puede ser un selector de servidores: si aparece otro mucho mas grande, ese es el juego.
            Proc otro = j != null && esLol ? null : Juegos.Buscar(foto);
            if (otro != null && selectores.Contains(otro.Pid + ":" + otro.Creado)) otro = null;
            if (j == null) j = otro;
            else if (otro != null && otro.Creado > j.Creado && otro.Memoria > 2 * j.Memoria) { Relevo(otro); j = otro; }
            bool cliente = Juegos.EsLol && ClienteAbierto(foto);
            // Hasta que se acepta la lista no se toca nada, y sin una cuenta permitida tampoco, salvo acabar bien la partida que ya
            // estuviera en marcha. Actualizarse, si: el arreglo de lo que no deje entrar puede venir justo ahi.
            bool lista = Datos.Si("aceptada " + Instalacion.Usuario, false) && Inventario.Listo;
            if (!lista || (!Cuenta.Vale && juego == null))
            {
                if (lista) limpiar = false;
                if (ahora.Fase != Fase.Esperando || cola.Count > 0) { cola.Clear(); pedido = null; Ajustes.Restaurar(); Olvidar(); control = energiaCliente = false; }
                Publicar(Fase.Esperando);
                if (j != null || cliente || foto.Exists(Reglas.EsJuegoDeRiot)) { OciosoDesde = DateTime.UtcNow; return 3000; }
                Action solo = Desocupado;
                if (solo != null) solo();
                return 3000;
            }
            if (j != null && (juego == null || j.Pid != juego.Pid || j.Creado != juego.Creado))
            {
                if (juego != null) Fin();
                Inicio(j);
            }
            // Se juega a otro de Riot, que no es el elegido: hasta que termine no se cierra nada, y lo que quedara pendiente se olvida.
            bool otroDeRiot = juego == null && foto.Exists(Reglas.EsJuegoDeRiot);
            if (otroDeRiot)
            {
                if (limpiar || cola.Count > 0 || pedido != null) Datos.Anotar("Hay un juego de Riot abierto: no se cierra ningún programa hasta que termine.");
                limpiar = false; cola.Clear(); pedido = null;
            }
            if (juego != null || cliente || otroDeRiot) OciosoDesde = DateTime.UtcNow;
            // El boton tambien espera a Vanguard: cerrar programas mientras arranca puede tumbarlo.
            if (limpiar && !porEmpezar && (juego != null || !RiotOcupado(foto)))
            {
                limpiar = false; delBoton = true;
                volver = false;                                             // lo cierra para jugar ahora: no se devuelve hasta que haya jugado
                if (control && juego != null) res.Mixta = true;             // esta partida ya no sirve de comparacion
                control = false;
                Olvidar(); cola.Clear(); pedido = null;
                Encolar(foto, true);
                Datos.Anotar(juego != null ? "En la partida no se cierra nada: lo que sobra queda frenado." : cola.Count == 0 ? "No hay nada que cerrar."
                    : cola.Count == 1 ? "Se cierra 1 programa que no hace falta." : "Se cierran " + cola.Count + " programas que no hacen falta.");
            }
            if (juego != null || cliente) VerVentanas(foto);
            // Al enchufar o desenchufar fuera de partida: lo de la otra fuente se devuelve (en Windows 10 solo se puede
            // con esa fuente puesta) y con bateria no se deja nada subido.
            PowerLineStatus linea = SystemInformation.PowerStatus.PowerLineStatus;
            if (linea != lineaVista)
            {
                lineaVista = linea;
                if (juego == null && Ajustes.EnergiaPendiente())
                {
                    bool dejar = cliente && SubeEnCliente;
                    Ajustes.Restaurar(dejar);
                    if (!dejar) energiaCliente = false;
                }
            }
            if (juego != null)
            {
                ausente = j == null ? ausente + 1 : 0;
                if (ausente >= 3) { Fin(); return 2000; }
                if (j == null) return 2000;
                EnPartida(foto, j);
                return 2000;
            }

            if (cliente)
            {
                if (ahora.Fase != Fase.Cliente)
                {
                    // Tras una partida es el mismo LoL: se recuerda lo que ya se dejo de cerrar y no se vuelve a pelear.
                    if (ahora.Fase == Fase.Esperando)
                    {
                        control = Limpio(foto) && Balance.TocaControl();
                        Datos.Anotar(control ? "Cliente de LoL abierto. Esta partida se juega SIN TOCAR NADA, para medir cómo va el equipo por su cuenta y poder comparar."
                            : "Cliente de LoL abierto. Cuando Vanguard termine de arrancar se cerrarán las aplicaciones marcadas.");
                        lock (cerradas) cerradas.Clear();
                        Olvidar();
                        avisadoCarga = false;
                    }
                    // Tras una partida enchufado la energia se quedo alta: no se vuelve a subir (respeta un cambio a mano).
                    energiaCliente = ahora.Fase == Fase.Partida && Ajustes.EnergiaSubida();
                }
                Proc c = ClienteLol(foto);
                if (c != null && c.Pid + ":" + c.Creado != clienteVisto)
                {
                    clienteVisto = c.Pid + ":" + c.Creado;
                    // Vuelve solo tras una partida de LoL y ya se habia cerrado todo: se respeta lo que se abrio despues.
                    barrido = barrido && res != null && res.Juego == Juegos.LOL && (DateTime.UtcNow - finPartida).TotalSeconds < 120;
                    repaso = DateTime.MinValue;
                }
                // Solo queda la ventana del Riot Client: LoL ya se cerro y la energia vuelve a como estaba.
                if (c == null && energiaCliente) { energiaCliente = false; Ajustes.Restaurar(); }
                if (!VanguardListo(foto))
                {
                    // Solo esta la ventana del Riot Client: lo que se haya pedido con el boton se cierra igual.
                    if (c == null && delBoton && (cola.Count > 0 || pedido != null) && !RiotOcupado(foto)) Cerrar(foto);
                    Publicar(Fase.Cliente);
                    return 2000;
                }
                if (!energiaCliente && SubeEnCliente && !control)
                {
                    // El cliente tambien sufre con poca energia: en un portatil con 15 W, el modo de ahorro le quita
                    // un 20 % de velocidad. Solo enchufado, y una vez por apertura para respetar un cambio a mano. En
                    // portatiles solo el modo de enchufe, que no afecta a la bateria; el plan no va por fuente.
                    energiaCliente = true;
                    if (Ajustes.EnergiaAlMaximo(Ajustes.DeMesa)) Datos.Anotar("Energía en modo de mejor rendimiento mientras LoL esté abierto: el cliente también va más suelto.");
                }
                Action libre = Libre;
                if (libre != null) libre();
                if (DateTime.UtcNow >= repaso && !control && !otroDeRiot && !ClienteCargando(foto, c))
                {
                    if (!barrido && Datos.Si("precarga", true)) ThreadPool.QueueUserWorkItem(delegate
                    {
                        if (Lol.Carpeta != null && Diagnostico.EsMecanico(Lol.Carpeta[0]) == true) Config.Precargar();
                    });
                    // La primera vez, todo, tambien lo que tiene ventana: asi la partida empieza con el PC ya limpio.
                    repaso = DateTime.UtcNow.AddSeconds(180); delBoton = false;
                    Encolar(foto, !barrido);
                    barrido = true;
                }
                Cerrar(foto);
                Publicar(Fase.Cliente, barrido && !control && cola.Count == 0 && pedido == null);
                return 2000;
            }

            if (ahora.Fase != Fase.Esperando) { cola.Clear(); pedido = null; Ajustes.Restaurar(); Olvidar(); control = false; volver = true; }
            // Entre partida y partida LoL cierra su cliente unos segundos: se espera a que de verdad se haya acabado de jugar.
            if (volver && reabrir.Count > 0 && (DateTime.UtcNow - OciosoDesde).TotalSeconds >= EsperaReabrir && !Nativo.PantallaCompleta() && !RiotOcupado(foto)) Reabrir();
            Publicar(Fase.Esperando);
            if (cola.Count > 0 || pedido != null) { if (!RiotOcupado(foto)) Cerrar(foto); return 1500; }
            Action d = Libre + Desocupado;
            if (d != null) d();
            return 3000;
        }

        static Proc ClienteLol(List<Proc> foto)
        {
            Proc c = null;                                          // el mas antiguo: los demas son ayudantes suyos
            foreach (Proc p in foto) if (p.Sesion == Reglas.MiSesion && p.Nombre.StartsWith("LeagueClient", StringComparison.OrdinalIgnoreCase) && (c == null || p.Creado < c.Creado)) c = p;
            return c;
        }

        /// <summary>
        /// Vanguard arranca a la vez que el cliente, y si el PC esta ocupado en ese momento puede fallar. No se
        /// cierra ni se mueve nada hasta que su servicio lleva un rato en marcha. Solo se mira la lista de procesos.
        /// </summary>
        static bool VanguardListo(List<Proc> foto)
        {
            const long SEGUNDO = 10000000;
            long ya = DateTime.UtcNow.ToFileTimeUtc();
            Proc c = ClienteLol(foto), g = foto.Find(delegate(Proc p) { return p.Nombre.Equals("vgc", StringComparison.OrdinalIgnoreCase); });
            if (c == null) return false;                            // solo esta abierto el cliente de Riot
            return g != null ? ya - g.Creado > 30 * SEGUNDO && ya - c.Creado > 30 * SEGUNDO : ya - c.Creado > 180 * SEGUNDO;
        }

        // --- el cliente de LoL mientras carga ---
        Dictionary<string, long> cargaCliente = new Dictionary<string, long>();
        DateTime cargaHora;
        bool avisadoCarga;

        /// <summary>
        /// El cliente de LoL tarda en pintar su ventana y mientras gasta procesador y disco. Cerrar programas justo
        /// entonces lo deja congelado en la pantalla de carga: se espera a que se calme, como mucho tres minutos.
        /// </summary>
        bool ClienteCargando(List<Proc> foto, Proc c)
        {
            if (c == null) return false;
            if (DateTime.UtcNow.ToFileTimeUtc() - c.Creado > 1800000000) return false;          // 3 minutos y se deja de esperar
            Dictionary<string, long> nuevo = new Dictionary<string, long>();
            double seg = (DateTime.UtcNow - cargaHora).TotalSeconds, nucleos = 0;
            foreach (Proc p in foto)
            {
                if (p.Sesion != Reglas.MiSesion || !p.Nombre.StartsWith("League", StringComparison.OrdinalIgnoreCase)) continue;
                string k = p.Pid + ":" + p.Creado;
                long antes;
                if (cargaCliente.TryGetValue(k, out antes)) nucleos += (p.Cpu - antes) / 1e7;
                nuevo[k] = p.Cpu;
            }
            cargaCliente = nuevo; cargaHora = DateTime.UtcNow;
            if (seg < 1 || seg > 30) return true;                   // sin dos fotos seguidas no se sabe: se espera
            // Quieto gasta algo mas de un nucleo (es asi de pesado); cargando pasa de dos.
            if (nucleos / seg < 2) return false;
            if (!avisadoCarga) { avisadoCarga = true; Datos.Anotar("El cliente de LoL está cargando: no se cierra nada hasta que termine."); }
            return true;
        }

        /// <summary>Hay un juego de Riot en marcha, o Vanguard o el cliente de LoL acaban de abrirse, sea cual sea el juego elegido: no se cierra nada.</summary>
        public static bool RiotOcupado(List<Proc> foto)
        {
            if (foto.Exists(Reglas.EsJuegoDeRiot)) return true;
            Proc g = foto.Find(delegate(Proc p) { return p.Nombre.Equals("vgc", StringComparison.OrdinalIgnoreCase); });
            if (g != null && DateTime.UtcNow.ToFileTimeUtc() - g.Creado < 300000000) return true;         // 30 segundos
            return ClienteLol(foto) != null && !VanguardListo(foto);
        }

        /// <summary>El cliente de LoL, o el de Riot cuando se esta viendo (en la bandeja esta siempre).</summary>
        static bool ClienteAbierto(List<Proc> foto)
        {
            Dictionary<int, List<IntPtr>> v = null;
            foreach (Proc p in foto)
            {
                if (p.Sesion != Reglas.MiSesion) continue;
                if (p.Nombre.Equals("LeagueClient", StringComparison.OrdinalIgnoreCase) || p.Nombre.Equals("LeagueClientUx", StringComparison.OrdinalIgnoreCase)) return true;
                if (!p.Nombre.Equals("Riot Client", StringComparison.OrdinalIgnoreCase) && !p.Nombre.Equals("RiotClientUx", StringComparison.OrdinalIgnoreCase)) continue;
                if (v == null) v = Foto.Ventanas(false);
                if (v.ContainsKey(p.Pid)) return true;
            }
            return false;
        }

        void Publicar(Fase f) { Publicar(f, false); }
        void Publicar(Fase f, bool limpio)
        {
            Estado e = new Estado();
            e.Fase = f; e.Limpio = limpio;
            Nativo.MEMORIA m = Nativo.Memoria();
            e.RamLibreMB = m.Libre / 1048576.0; e.RamTotalMB = m.Total / 1048576.0;
            if (f == Fase.Partida)
            {
                e.Fps = fps.Count > 0 ? fps[fps.Count - 1] : 0;
                e.Media = Promedio(fps);
                if (medidor != null) { e.Cpu = medidor.Cpu; e.Grafica = medidor.Grafica; if (medidor.Frenado) e.Limite = medidor.Rendimiento; }
                e.Motivo = ultimaCausa;
                e.Serie = fps.ToArray();
                if (anterior != null) e.Ping = anterior.Ping;
            }
            ahora = e;
        }

        public static double Promedio(List<double> l)
        {
            double s = 0;
            foreach (double d in l) s += 1 / d;         // FPS medios de verdad: cuadros entre tiempo
            return l.Count == 0 ? 0 : l.Count / s;
        }
        public static double Mediana(List<double> l)
        {
            if (l.Count == 0) return 0;
            List<double> c = new List<double>(l);
            c.Sort();
            return c[c.Count / 2];
        }

        // ------------------------------------------------------------------ partida
        readonly HashSet<string> selectores = new HashSet<string>();

        /// <summary>Lo que parecia el juego era su selector. Sigue siendo la misma partida: no se vuelve a cerrar nada.</summary>
        void Relevo(Proc j)
        {
            selectores.Add(juego.Pid + ":" + juego.Creado);
            juego = j; subido = false; sinVentana = 0; consumo.Clear(); fps.Clear();
            if (cuadros != null) { cuadros.Dispose(); cuadros = new Cuadros(j.Pid); }
        }

        /// <summary>
        /// Desde que se encendio el PC no se ha cerrado nada para jugar. Si ya se cerro, medir "sin el programa"
        /// seria mentira: el equipo seguiria limpio. La sesion empieza cuando arranca el Explorador de Windows.
        /// </summary>
        static bool Limpio(List<Proc> foto)
        {
            long ultimo, sesion = long.MaxValue;
            if (!long.TryParse(Datos.Texto("cerro", ""), out ultimo)) return true;
            foreach (Proc p in foto) if (p.Sesion == Reglas.MiSesion && p.Nombre.Equals("explorer", StringComparison.OrdinalIgnoreCase)) sesion = Math.Min(sesion, p.Creado);
            return sesion != long.MaxValue && ultimo < sesion;
        }

        void Inicio(Proc j)
        {
            // Cada partida da un intento a todo lo que la persona abrio, tambien en el cliente. Lo que Windows reabre solo, o
            // lo que se nego a cerrarse, no se vuelve a pelear mientras siga siendo el mismo: se frena.
            avisados.Clear();
            if (ahora.Fase == Fase.Esperando) { lock (cerradas) cerradas.Clear(); Olvidar(); control = Limpio(Foto.Tomar()) && Balance.TocaControl(); }
            juego = j; ausente = 0; subido = false; sinVentana = 0; Reglas.EnPartida = true;
            inicio = DateTime.FromFileTimeUtc(j.Creado).ToLocalTime();
            esLol = Juegos.EsLol;
            if (esLol) lector = new LectorPartida(inicio);
            else if (Juegos.SeMide && !Datos.Simular) cuadros = new Cuadros(j.Pid);
            medidor = new Medidor();
            res = new Resumen();
            res.Juego = Juegos.Clave;
            res.SinTocar = control;
            Historia.Medida(null, null, null);
            fps.Clear(); ultimaCausa = ""; seguidas = 0; anterior = null; graficaSuma = 0; graficaVeces = 0; soltada.Clear();
            clienteBarrido = barrido;
            if (cola.Count > 0 || pedido != null) barrido = false;     // se quedo a medias: se acaba al volver al cliente, no en la partida
            frenados.Clear(); consumo.Clear(); cola.Clear(); pedido = null;
            medida = DateTime.UtcNow.AddSeconds(10);
            repaso = DateTime.UtcNow.AddSeconds(60);

            // Si el vigilante se reinicia a mitad de partida no vuelve a cerrar las ventanas que el usuario reabrio.
            string marca = j.Pid + ":" + j.Creado.ToString(CultureInfo.InvariantCulture);
            bool nueva = Datos.Texto("partida", "") != marca;
            if (nueva) Datos.Poner("partida", marca);
            else { control = false; res.SinTocar = false; }
            // Se empezo a mirar con la partida ya en marcha: media iria sin el programa y media con el. No se compara.
            res.Mixta = !nueva || (!control && DateTime.UtcNow.ToFileTimeUtc() - j.Creado > 1800000000);
            Datos.Anotar("EMPIEZA PARTIDA. " + (control ? "Para comparar: no se toca nada, solo se mide." : nueva ? "Lo que siga abierto se frena y toda la prioridad va para " + Juegos.Nombre + "." : "Continúa la vigilancia de la partida que ya estaba."));

            porEmpezar = true; partidaNueva = nueva;
            // La pantalla, antes de que el juego dibuje nada: si ya esta en su resolucion, no tiene que cambiarla el,
            // y deja de salir unas veces pequena y otras entera. Vuelve sola al terminar la partida.
            if (Datos.Si("resolución", false) && esLol && !control && DateTime.UtcNow.ToFileTimeUtc() - j.Creado < 200000000)
            {
                int w = (int)Lol.Num(Config.Leer("Width")), h = (int)Lol.Num(Config.Leer("Height"));
                if (Ajustes.PantallaComoElJuego(w, h)) Datos.Anotar("Pantalla a " + w + "x" + h + ", igual que el juego. Vuelve a la habitual al terminar.");
            }
        }

        bool porEmpezar, partidaNueva;

        /// <summary>
        /// Al abrirse el juego lo revisa el antitrampas: en ese medio minuto no se cierra, ni se para, ni se cambia nada.
        /// </summary>
        bool EnMarcha(Proc j)
        {
            if (DateTime.UtcNow.ToFileTimeUtc() - j.Creado < 300000000) return false;
            if (!porEmpezar) return true;
            porEmpezar = false;
            if (control) return true;                   // partida de control: ni energía, ni servicios, ni cierres
            if (Datos.Si("energía", true) && (esLol || Ajustes.DeMesa) && Ajustes.EnergiaAlMaximo()) Datos.Anotar("Energía en modo de mejor rendimiento mientras dure la partida.");
            int s = Datos.Si("servicios", true) ? Ajustes.PausarServicios() : 0;
            if (s > 0) Datos.Anotar((s == 1 ? "Pausado 1 servicio" : "Pausados " + s + " servicios") + " de Windows (telemetría y descargas de fondo). Vuelve" + (s == 1 ? "" : "n") + " al terminar.");
            if (Datos.Si("wifi", true)) Red.Empezar();
            // Con LoL ya se cerro todo en el cliente: lo que tiene ventana lo abrio la persona despues, y cerrarlo con el juego
            // a pantalla completa puede sacarla de la partida. Se frena. En los demas juegos este es el unico momento.
            Encolar(Foto.Tomar(), partidaNueva && !(esLol && clienteBarrido));
            return true;
        }

        /// <summary>
        /// El unico contacto con el juego: subirle la prioridad una vez por partida, cuando ya cargo (LoL se la cambia el
        /// mismo mientras carga). Si despues la baja, se deja: abrir el juego una y otra vez es lo que no quiere ver Vanguard.
        /// </summary>
        void Subir(Proc j)
        {
            if (control || subido || DateTime.UtcNow.ToFileTimeUtc() - j.Creado < 900000000) return;       // 90 segundos
            subido = true;
            if (Ajustes.JuegoBajo(j)) Ajustes.SubirJuego(j);
        }

        void EnPartida(List<Proc> foto, Proc j)
        {
            if (EnMarcha(j)) { Subir(j); Cerrar(foto); }
            if (!porEmpezar && DateTime.UtcNow >= repaso) { repaso = DateTime.UtcNow.AddSeconds(60); Encolar(foto, false); }
            if (DateTime.UtcNow >= medida)
            {
                medida = DateTime.UtcNow.AddSeconds(5);
                medidor.Medir(juego.Pid);
                if (fps.Count > 0 && medidor.Grafica > 0) { graficaSuma += medidor.Grafica; graficaVeces++; }
                Despertar(foto);
                List<KeyValuePair<Proc, double[]>> gasto = Gasto(foto);
                if (!porEmpezar) { foreach (Muestra m in Nuevas()) { Historia.Medida(m, medidor, gasto); Mirar(m, gasto); } Colgado(gasto); }
            }
            Publicar(Fase.Partida);
        }

        void Fin()
        {
            Reglas.EnPartida = false;
            if (Cambios.Buscar(true, "pantalla", "resolución") != null && Ajustes.PantallaComoEstaba()) Datos.Anotar("Pantalla devuelta a la resolución habitual.");
            res.Segundos = (int)(DateTime.Now - inicio).TotalSeconds;
            foreach (Muestra m in Nuevas()) if (m.Tiempo > 15) fps.Add(m.Fps);
            if (cuadros != null) { cuadros.Dispose(); cuadros = null; }
            res.Media = Promedio(fps);
            res.Grafica = graficaVeces > 0 ? graficaSuma / graficaVeces : 0;
            if (fps.Count > 15)
            {
                List<double> o = new List<double>(fps);
                o.Sort();
                res.Topado = o[o.Count * 9 / 10] - o[o.Count / 4] < 2;
            }
            int mas = 0;
            foreach (KeyValuePair<string, int> c in res.Causas) if (c.Value > mas) { mas = c.Value; res.Causa = c.Key; }
            string red = Red.Terminar();
            if (red != "") Datos.Anotar(red);
            medidor.Dispose(); medidor = null; porEmpezar = false; finPartida = DateTime.UtcNow;
            juego = null; cola.Clear(); pedido = null;
            if (control) { control = false; barrido = false; }  // solo esa: la siguiente se juega con todo
            repaso = DateTime.UtcNow.AddSeconds(60);            // el cliente se esta volviendo a abrir: nada de cierres ahora
            // Con el cliente de LoL aun abierto la energia se queda alta: bajarla justo cuando se recarga lo hace ir lento.
            bool sigue = esLol && Juegos.EsLol && SubeEnCliente && ClienteLol(Foto.Tomar()) != null;
            int n = Ajustes.Restaurar(sigue);
            Datos.Anotar("TERMINA PARTIDA" + (res.SinTocar && !res.Mixta ? " (sin tocar nada, para comparar). " : ". ") + (res.Media > 0 ? "Media " + res.Media.ToString("0") + " FPS, mínimo " + res.Minimo.ToString("0") + ", tirones " + res.Trabas + ". " : "")
                + (res.Causa != "" && res.Causa != Historia.RELLENO ? "Lo que más la frenó: " + res.Causa + ". " : "") + "Windows quedó como estaba (" + Frase.N(n, "ajuste devuelto", "ajustes devueltos") + ")"
                + (sigue && Ajustes.EnergiaSubida() ? "; la energía sigue alta hasta cerrar LoL." : "."));
            if (res.Media > 0)
            {
                Historia.Guardar(inicio, fps, res);
                Datos.Poner("ultima_media", res.Media.ToString("0.0", CultureInfo.InvariantCulture));
                Datos.Poner("ultima_causa", res.Causa);
            }
            Action<Resumen> t = Termino;
            if (t != null) t(res);
        }

        // ------------------------------------------------------------------ cerrar poco a poco
        /// <param name="todo">true: tambien lo que tiene ventana. Solo al empezar la partida.</param>
        void Encolar(List<Proc> foto, bool todo)
        {
            if (cola.Count > 0 || pedido != null || control) return;
            // En partida no se cierra NADA. Cerrar manda mensajes a las ventanas de otros programas, y los navegadores
            // responden ensenando un trozo de ventana: eso saca del juego a pantalla completa en mitad de una pelea.
            if (juego != null)
            {
                foreach (App x in App.Lista(foto)) if (x.Trato == Trato.Frenar || x.Trato == Trato.Cerrar) Frenar(x);
                return;
            }
            Dictionary<int, List<IntPtr>> vistas = Foto.Ventanas(true);        // una vez por repaso, no por programa
            foreach (App a in App.Lista(foto))
            {
                if (a.Trato == Trato.Frenar) Frenar(a);
                if (a.Trato != Trato.Cerrar) continue;
                bool aMano = AMano(a, foto, vistas);
                if (aMano) foreach (Proc p in a.Procesos) reabiertas.Remove(Clave(p));     // ahora lo usa la persona: vuelve a tener su intento
                if (Dejada(a)) { Frenar(a); continue; }                      // no se deja cerrar: en partida, al menos cede el paso
                if (EsAyudante(a, foto)) continue;
                if (a.ConVentana && a.Programa != null && a.Programa.Tipo == Inventario.JUEGO) continue;      // se esta jugando a otra cosa
                if (aMano && !todo) continue;                   // lo abrio a proposito: se respeta hasta la proxima partida
                cola.Enqueue(a);
            }
        }

        /// <summary>
        /// Lo abrio la persona: tiene ventana, o lo lanzo el escritorio de Windows (menu Inicio, acceso directo, barra de
        /// tareas). Asi se distingue aunque despues lo mande a la bandeja. Lo que Windows reabre solo no viene del escritorio.
        /// </summary>
        bool AMano(App a, List<Proc> foto, Dictionary<int, List<IntPtr>> vistas)
        {
            const long TRES_MINUTOS = 1800000000;                   // en unidades de 100 ns
            if (a.ConVentana) return true;
            foreach (Proc p in a.Procesos)
            {
                if (vistas.ContainsKey(p.Pid) || aManoVistos.Contains(Clave(p))) return true;
                // Lo que arranca solo al iniciar sesion tambien es hijo del escritorio: eso no cuenta.
                Proc padre = foto.Find(delegate(Proc x) { return x.Pid == p.Padre && x.Creado <= p.Creado; });
                if (padre != null && padre.Sesion == p.Sesion && padre.Nombre.Equals("explorer", StringComparison.OrdinalIgnoreCase) && p.Creado - padre.Creado > TRES_MINUTOS) return true;
            }
            return false;
        }

        /// <summary>Lo abrio otra aplicacion que sigue en marcha: se cerrara cuando se cierre ella.</summary>
        static bool EsAyudante(App a, List<Proc> foto)
        {
            if (a.ConVentana || a.Programa != null) return false;
            foreach (Proc p in a.Procesos)
            {
                Proc padre = foto.Find(delegate(Proc x) { return x.Pid == p.Padre && x.Creado <= p.Creado; });
                if (padre != null && Reglas.Decidir(padre) != Trato.Intocable && Reglas.Clave(padre) != a.Nombre) return true;
            }
            return false;
        }

        static string TipoDe(Programa g, string nombre) { return g != null && g.Tipo != "" ? g.Tipo : Reglas.Tipo(nombre); }
        static string TipoDe(App a) { return TipoDe(a.Programa, a.Procesos[0].Nombre); }

        void Frenar(App a)
        {
            if (juego == null) return;                          // en el cliente todavia no hace falta
            if (Reglas.Suena(TipoDe(a))) return;                // la voz, la musica o el directo se cortarian
            bool alguno = false;
            foreach (Proc p in a.Procesos) alguno |= Frenar(p);
            if (alguno && avisados.Add(a.Nombre)) Datos.Anotar(a.Titulo + " frenado: sigue abierto, pero cede el paso al juego.");
        }

        /// <summary>Un proceso, una vez por partida.</summary>
        bool Frenar(Proc p)
        {
            string k = Clave(p);
            if (!frenados.Add(k)) return false;
            bool? r = Ajustes.Frenar(p);
            if (r == null) frenados.Remove(k);                  // ya cede mas que eso el solo; si luego sube, se frena entonces
            return r == true;
        }

        /// <summary>
        /// Con algo ya frenado empieza una llamada, se abre la sala de voz o se quita de la lista: se le devuelve lo suyo al
        /// momento, para que no se corte. Cuando deje de hacer falta, el repaso lo vuelve a frenar.
        /// </summary>
        void Despertar(List<Proc> foto)
        {
            if (frenados.Count == 0) return;
            HashSet<string> l = new HashSet<string>();
            string quien = null;
            foreach (Proc p in foto)
            {
                string k = Clave(p);
                if (!frenados.Contains(k) || Reglas.Decidir(p) != Trato.Conservar) continue;
                l.Add(k);
                Programa g = Inventario.De(p.Ruta);
                if (quien == null) quien = g != null ? g.Nombre : p.Nombre;
            }
            if (l.Count == 0) return;
            Ajustes.Devolver(l);
            frenados.ExceptWith(l);
            Datos.Anotar(quien + " deja de estar frenado: hace falta ahora.");
        }

        /// <summary>Un programa por vuelta, para que cerrar no provoque el tiron que se quiere evitar.</summary>
        void Cerrar(List<Proc> foto)
        {
            if (juego != null) { cola.Clear(); pedido = null; return; }         // en partida no se cierra nada
            if (pedido != null)
            {
                App a = pedido.App;
                App viva = App.Lista(foto).Find(delegate(App x) { return x.Nombre.Equals(a.Nombre, StringComparison.OrdinalIgnoreCase); });
                if (viva == null) { Cerrado(a); pedido = null; return; }
                if (viva.Trato != Trato.Cerrar) { pedido = null; return; }      // empezo una llamada, por ejemplo
                if (viva.ConVentana || Foto.TieneVentana(viva))
                {
                    pedido.Visto = DateTime.UtcNow;
                    if ((DateTime.UtcNow - pedido.Cuando).TotalSeconds < 8) return;
                    foreach (Proc p in viva.Procesos) negadas.Add(Clave(p));        // puede estar preguntando si guarda: no se fuerza
                    Datos.Anotar(a.Titulo + " no quiso cerrarse (quizá pregunta algo). Se deja abierto.");
                    Frenar(viva);
                    pedido = null;
                    return;
                }
                if (pedido.Despedido == DateTime.MinValue)
                {
                    if ((DateTime.UtcNow - pedido.Visto).TotalSeconds >= 12) Despedir(viva);        // antes, que termine de guardar
                    return;
                }
                if ((DateTime.UtcNow - pedido.Despedido).TotalSeconds < 5) return;
                if (Matar(viva) || !SigueViva(viva)) Cerrado(a);
                else NoSeDeja(viva);
                pedido = null;
                return;
            }
            if (cola.Count == 0) return;
            App b = cola.Dequeue();
            App real = App.Lista(foto).Find(delegate(App x) { return x.Nombre.Equals(b.Nombre, StringComparison.OrdinalIgnoreCase); });
            if (real == null || real.Trato != Trato.Cerrar) return;
            if (real.ConVentana && !b.ConVentana) return;       // la abrio mientras esperaba turno: se respeta
            if (Dejada(real)) return;
            DateTime cuando, primero = DateTime.MaxValue;
            bool antes = false;
            if (cerradoEn.TryGetValue(b.Nombre, out cuando))
                foreach (Proc p in real.Procesos)
                {
                    DateTime c = DateTime.FromFileTimeUtc(p.Creado);
                    if (c <= cuando) antes = true;              // ya estaba cuando se cerro: no se dejo cerrar
                    else if (c < primero) primero = c;
                }
            if (antes) { NoSeDeja(real); return; }
            double tras = primero == DateTime.MaxValue ? -1 : (primero - cuando).TotalSeconds;
            if (tras >= 0 && tras < REABRE && !AMano(real, foto, Foto.Ventanas(true)))
            {
                // Volvio nada mas cerrarlo sin que nadie lo abriera: lo reabre Windows. Cerrarlo otra vez gasta mas que dejarlo.
                foreach (Proc p in real.Procesos) reabiertas.Add(Clave(p));
                Datos.Anotar(b.Titulo + " vuelve a abrirse sola. Se deja de insistir: " + (juego != null ? "solo se frena." : "en la partida solo se frenará."));
                Frenar(real);
                return;
            }
            if (Datos.Simular)
            {
                foreach (Proc p in real.Procesos) negadas.Add(Clave(p));
                Datos.Anotar("[simulado] cerraría " + real.Titulo + " (" + Frase.N(real.Procesos.Count, "proceso", "procesos") + ", " + (real.Memoria >> 20) + " MB" + (real.ConVentana ? ", con ventana" : "") + ")");
                return;
            }
            pedido = new Pedido();
            pedido.App = real; pedido.Cuando = DateTime.UtcNow;
            if (!real.ConVentana && !Foto.TieneVentana(real)) { Despedir(real); return; }
            Dictionary<int, List<IntPtr>> ventanas = Foto.Ventanas(true);
            foreach (Proc p in real.Procesos)
            {
                List<IntPtr> l;
                if (ventanas.TryGetValue(p.Pid, out l)) foreach (IntPtr w in l) Nativo.PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero);
            }
            pedido.Visto = DateTime.UtcNow;
        }

        /// <summary>
        /// Lo mismo que hace Windows al apagar el PC: avisa al programa para que guarde lo suyo y se cierre.
        /// Si contesta que no, se deja abierto.
        /// </summary>
        void Despedir(App a)
        {
            List<IntPtr> v = new List<IntPtr>();
            foreach (Proc p in a.Procesos) if (Reglas.Decidir(p) == Trato.Cerrar) v.AddRange(Foto.Escondidas(p.Pid));
            pedido.Despedido = DateTime.UtcNow;
            DateTime tope = DateTime.UtcNow.AddSeconds(4);
            for (int paso = 0; paso < 2; paso++)
                foreach (IntPtr w in v)
                {
                    IntPtr r;
                    if (DateTime.UtcNow > tope) return;
                    // 0x11 = ¿puedo cerrarte?   0x16 = cierro
                    if (Nativo.SendMessageTimeout(w, paso == 0 ? 0x11u : 0x16u, new IntPtr(paso), new IntPtr(1), 2, 1000, out r) == IntPtr.Zero || paso == 1 || r != IntPtr.Zero) continue;
                    foreach (Proc p in a.Procesos) negadas.Add(Clave(p));
                    Datos.Anotar(a.Titulo + " pidió no cerrarse. Se deja abierto.");
                    Frenar(a);
                    pedido = null;
                    return;
                }
            if (v.Count == 0) { if (Matar(a) || !SigueViva(a)) Cerrado(a); else NoSeDeja(a); pedido = null; }          // sin nada a lo que avisar
        }

        /// <summary>true si termino alguno de sus procesos.</summary>
        static bool Matar(App a)
        {
            bool alguno = false;
            foreach (Proc p in a.Procesos)
            {
                if (Reglas.Decidir(p) != Trato.Cerrar) continue;
                IntPtr h = p.Abrir(Nativo.TERMINAR);
                if (h == IntPtr.Zero) continue;
                alguno |= Nativo.TerminateProcess(h, 0);
                Nativo.CloseHandle(h);
            }
            return alguno;
        }

        /// <summary>Si no se pudo terminar ninguno, puede que ya se hubiera ido solo: se mira con una foto nueva.</summary>
        static bool SigueViva(App a)
        {
            List<Proc> ahora = Foto.Tomar();
            return a.Procesos.Exists(delegate(Proc p) { return Reglas.Decidir(p) == Trato.Cerrar && ahora.Exists(delegate(Proc x) { return x.Pid == p.Pid && x.Creado == p.Creado; }); });
        }

        /// <summary>No hubo forma (por ejemplo, va como administrador y yo no): no se reintenta mientras sea el mismo.</summary>
        void NoSeDeja(App a)
        {
            foreach (Proc p in a.Procesos) negadas.Add(Clave(p));
            Datos.Anotar(a.Titulo + " no se deja cerrar. Se deja abierto" + (juego != null ? " y frenado." : "."));
            Frenar(a);
        }

        void Cerrado(App a)
        {
            cerradoEn[a.Nombre] = DateTime.UtcNow;
            lock (cerradas) cerradas.Add(new KeyValuePair<string, long>(a.Titulo, a.Memoria));
            Datos.Anotar("Cerrado " + a.Titulo + " (" + (a.Memoria >> 20) + " MB).");
            Datos.Poner("cerro", DateTime.UtcNow.ToFileTimeUtc());
            // Solo lo que tenia ventana: eso lo abrio la persona y es lo que puede echar de menos al terminar.
            if (!Datos.Si("reabrir", false) || !a.ConVentana || a.Procesos.Count == 0) return;
            // El principal es el que no abrio ninguno de los suyos; los demas son ayudantes.
            Proc raiz = a.Procesos.Find(delegate(Proc p) { return !a.Procesos.Exists(delegate(Proc x) { return x.Pid == p.Padre && x.Creado <= p.Creado; }); });
            string r = raiz == null ? null : raiz.Ruta;
            // Las de la Tienda no se pueden abrir por su archivo: Windows ensenaria un error.
            if (r != null && r.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0 && !reabrir.Contains(r)) reabrir.Add(r);
        }

        /// <summary>
        /// Al terminar de jugar, devuelve lo que se cerro para la partida. Se abre a traves del Explorador de
        /// Windows para que ningun programa herede los permisos altos del vigilante.
        /// </summary>
        void Reabrir()
        {
            if (reabrir.Count == 0) return;
            List<string> l = new List<string>(reabrir);
            reabrir.Clear(); volver = false;
            if (!Datos.Si("reabrir", false) || Datos.Simular) return;
            int n = 0;
            string explorador = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            List<Proc> foto = Foto.Tomar();
            foreach (string r in l)
            {
                try
                {
                    string nombre = Path.GetFileNameWithoutExtension(r);        // primero el nombre: asi no se abre ningun otro proceso para mirarlo
                    if (!File.Exists(r) || foto.Exists(delegate(Proc p) { return p.Nombre.Equals(nombre, StringComparison.OrdinalIgnoreCase) && r.Equals(p.Ruta, StringComparison.OrdinalIgnoreCase); })) continue;    // ya lo abrio la persona
                    Process.Start(explorador, "\"" + r + "\"").Dispose();
                    n++;
                }
                catch (Exception e) { Datos.Anotar("No se pudo volver a abrir " + Path.GetFileName(r) + ": " + e.Message); }
            }
            if (n > 0) Datos.Anotar("Se vuelven a abrir " + n + (n == 1 ? " programa que se cerró" : " programas que se cerraron") + " para jugar.");
        }

        // ------------------------------------------------------------------ por que se traba
        /// <summary>Por proceso ajeno al juego: % de CPU del equipo y MB/s de disco desde la ultima vez.</summary>
        List<KeyValuePair<Proc, double[]>> Gasto(List<Proc> foto)
        {
            List<KeyValuePair<Proc, double[]>> l = new List<KeyValuePair<Proc, double[]>>();
            Dictionary<string, long[]> nuevo = new Dictionary<string, long[]>();
            double seg = (DateTime.UtcNow - consumoHora).TotalSeconds;
            foreach (Proc p in foto)
            {
                string k = p.Pid + ":" + p.Creado;
                long[] a, b = new long[] { p.Cpu, p.Disco };
                nuevo[k] = b;
                if (p.Pid == juego.Pid || seg > 60 || !consumo.TryGetValue(k, out a)) continue;
                double cpu = (b[0] - a[0]) / 1e7 / seg / Environment.ProcessorCount * 100, disco = (b[1] - a[1]) / 1048576.0 / seg;
                if (cpu >= 4 || disco >= 8) l.Add(new KeyValuePair<Proc, double[]>(p, new double[] { cpu, disco }));
            }
            consumo = nuevo; consumoHora = DateTime.UtcNow;
            l.Sort(delegate(KeyValuePair<Proc, double[]> x, KeyValuePair<Proc, double[]> y) { return y.Value[0].CompareTo(x.Value[0]); });
            return l;
        }

        DateTime otroColgado;

        void Colgado(List<KeyValuePair<Proc, double[]>> gasto)
        {
            List<IntPtr> v;
            if (fps.Count == 0) return;                             // todavia en la pantalla de carga: ahi no responder es normal
            if (!Foto.Ventanas(false).TryGetValue(juego.Pid, out v) || !Nativo.IsHungAppWindow(v[0])) return;
            bool anotar = DateTime.UtcNow >= otroColgado;
            if (anotar) otroColgado = DateTime.UtcNow.AddSeconds(60);
            Causa("el juego dejó de responder", gasto, anotar);      // nunca se cierra el juego: suele volver solo
        }

        /// <summary>Si esos 10 segundos fueron un tiron. En partidas sanas la pausa mas larga ronda los 100 ms; medio segundo ya se nota.</summary>
        public static bool VaLento(Muestra m, double normal, int van, bool lol) { return m.Fps < (lol ? 35 : 25) || m.Pausa > 500 || (van > 6 && m.Fps < normal * 0.65); }

        void Mirar(Muestra m, List<KeyValuePair<Proc, double[]>> gasto)
        {
            anterior = m;
            if (m.Tiempo < 15) return;                          // todavia cargando
            double normal = Mediana(fps);
            fps.Add(m.Fps);
            if (res.Minimo == 0 || m.Fps < res.Minimo) res.Minimo = m.Fps;

            int perdidos = m.Perdidos;                          // son los de estos 10 segundos
            if (perdidos >= 8 || m.Ping > 250 || m.Variacion > 60)
                Causa("internet (" + (perdidos >= 8 ? perdidos + " paquetes perdidos" : "ping " + m.Ping.ToString("0") + " ms") + ")", gasto, false);

            if (!VaLento(m, normal, fps.Count, esLol)) { seguidas = 0; ultimaCausa = ""; return; }
            seguidas++;
            res.Trabas++;
            Causa(null, gasto, seguidas == 1 || seguidas % 6 == 0);
        }

        double graficaSuma; int graficaVeces;
        readonly Dictionary<string, DateTime> soltada = new Dictionary<string, DateTime>();
        /// <summary>
        /// Pide a un programa de fondo la memoria que no usa. Como mucho cada dos minutos: vaciarlo otra vez al momento solo le
        /// haria volver a leerlo todo del disco, justo cuando falta memoria.
        /// </summary>
        bool Vaciar(Proc p)
        {
            DateTime c; string k = Clave(p);
            if (soltada.TryGetValue(k, out c) && (DateTime.UtcNow - c).TotalSeconds < 120) return false;
            soltada[k] = DateTime.UtcNow;
            Ajustes.SoltarMemoria(p);
            return true;
        }

        /// <summary>Averigua que lo esta frenando y hace lo que se pueda al momento. En una partida de control, solo lo averigua.</summary>
        void Causa(string c, List<KeyValuePair<Proc, double[]>> gasto, bool anotar)
        {
            Nativo.MEMORIA m = Nativo.Memoria();
            double libre = m.Libre / 1048576.0, total = m.Total / 1048576.0;
            string hecho = "";

            // Otros programas gastando: se frenan ya, sin esperar al repaso.
            foreach (KeyValuePair<Proc, double[]> g in gasto)
            {
                Trato t = Reglas.Decidir(g.Key);
                if (!control && (t == Trato.Frenar || t == Trato.Cerrar) && !Reglas.Suena(TipoDe(Inventario.De(g.Key.Ruta), g.Key.Nombre)) && Frenar(g.Key)) hecho = g.Key.Nombre + " frenado";
                if (g.Value[0] >= 12 && medidor.Cpu > 85 && c == null)
                    c = (g.Key.Nombre.Equals("MsMpEng", StringComparison.OrdinalIgnoreCase) ? "el antivirus de Windows analizando"
                        : g.Key.Nombre.Equals("TiWorker", StringComparison.OrdinalIgnoreCase) || g.Key.Nombre.Equals("TrustedInstaller", StringComparison.OrdinalIgnoreCase) ? "Windows instalando actualizaciones"
                        : "otro programa usando el procesador: " + g.Key.Nombre);
            }
            if (libre < Math.Max(700, total * 0.08) || (medidor.Lecturas > 400 && libre < total * 0.2))
            {
                if (c == null) c = "poca memoria RAM libre";
                int n = 0;
                if (!control) foreach (App a in App.Lista(Foto.Tomar()))
                    if (a.Trato == Trato.Frenar) foreach (Proc p in a.Procesos) if (Vaciar(p)) n++;
                if (n > 0) hecho = Frase.N(n, "proceso de fondo liberó memoria", "procesos de fondo liberaron memoria");
                repaso = DateTime.MinValue;                     // repasar ya lo que se pueda cerrar
            }
            if (c == null && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline) c = "el portátil está con batería";
            if (c == null && medidor.Frenado) c = "el procesador se frena solo por calor o energía (al " + medidor.Rendimiento.ToString("0") + "%)";
            if (c == null && medidor.Grafica > 85) c = "la tarjeta gráfica está al límite";
            if (c == null && medidor.DiscoOcupado > 80) c = "el disco está saturado";
            if (c == null && medidor.Cpu > 88) c = "el procesador está al límite";
            if (c == null) c = Historia.RELLENO;
            ultimaCausa = c;
            string clave = c.IndexOf('(') > 0 ? c.Substring(0, c.IndexOf('(')).Trim() : c;
            int v;
            res.Causas.TryGetValue(clave, out v);
            res.Causas[clave] = v + 1;
            if (anotar) Datos.Anotar("TIRÓN" + (fps.Count > 0 ? " (" + fps[fps.Count - 1].ToString("0") + " FPS" + (anterior != null && anterior.Pausa > 500 ? ", congelada de hasta " + (anterior.Pausa / 1000).ToString("0.0") + " s" : "") + ")" : "") + ": " + c + (hecho != "" ? ". Reacción: " + hecho : "") + ".");
        }
    }
}
