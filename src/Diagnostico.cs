using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VigilanteLoL
{
    enum Nivel { Grave, Aviso, Bien }

    class Hallazgo
    {
        public Nivel Nivel;
        public int Orden;
        public string Titulo, Detalle, Boton;
        /// <summary>Arregla el problema y devuelve que paso.</summary>
        public Func<string> Arreglo;
        /// <summary>Se puede arreglar sin preguntar: es reversible y no quita nada que el usuario vaya a echar de menos.</summary>
        public bool Solo;
        /// <summary>Dice que va lento, no por que.</summary>
        public bool Sintoma;
        /// <summary>Que se hizo, si ya esta arreglado.</summary>
        public string Hecho;
        /// <summary>Lo que tiene que hacer la persona a mano, paso a paso, cuando el programa no puede hacerlo el.</summary>
        public string[] Pasos;

        /// <summary>El detalle y, debajo, los pasos numerados.</summary>
        public string Texto
        {
            get
            {
                if (Hecho != null) return Hecho;
                if (Pasos == null || Pasos.Length == 0) return Detalle;
                System.Text.StringBuilder s = new System.Text.StringBuilder(Detalle).Append("\n\nPaso a paso:");
                for (int i = 0; i < Pasos.Length; i++) s.Append("\n  ").Append(i + 1).Append(") ").Append(Pasos[i]);
                return s.ToString();
            }
        }

        public string Arreglar()
        {
            string r;
            if (Datos.Simular) return Hecho = "[simulado] " + Boton;
            try { r = Arreglo(); } catch (Exception e) { r = "No se pudo: " + e.Message; }
            if (r.StartsWith("Listo") || r.StartsWith("Gráficos de LoL")) Hecho = r;
            Datos.Anotar(Titulo + " -> " + r);
            return r;
        }
    }

    /// <summary>Revisa el PC buscando por que LoL va mal. Solo mira; lo que cambia algo va en un boton.</summary>
    class Diagnostico
    {
        public readonly List<Hallazgo> Lista = new List<Hallazgo>();
        readonly Action<string> paso;
        readonly StringBuilder ficha = new StringBuilder();

        public Diagnostico(Action<string> paso) { this.paso = paso; }

        delegate void Prueba();
        delegate void Ponedor(Nivel n, string titulo, string detalle, string boton, Func<string> arreglo);

        public void Hacer()
        {
            List<Partida> h = Historia.Jugadas(20);
            Intentar("Historial de partidas", delegate { Historial(h); });
            Intentar("Memoria RAM", Memoria);
            Intentar("Disco", Disco);
            Intentar("Tarjeta gráfica", delegate { Grafica(h); });
            Intentar("Procesador (6 segundos de prueba)", Procesador);
            Intentar("Batería", Bateria);
            Intentar("Controladores del equipo", Controladores);
            Intentar("Archivos temporales", Temporales);
            if (Juegos.EsLol) Intentar("Opciones de LoL", OpcionesLol);
            Intentar("Opciones de Windows", Windows);
            Intentar("Programas que arrancan solos", Arranque);
            Intentar("Antivirus", Antivirus);
            Intentar("Errores guardados por Windows", Eventos);
            Intentar("Vanguard y apagados", Antitrampas);
            Intentar("Internet", Internet);
            if (Juegos.EsLol) Intentar("Conexión", Conexion);
            Ordenar();
        }

        void Intentar(string que, Prueba p)
        {
            if (SoloSiLibre && (Config.LolAbierto() || Vigilante.RiotOcupado(Foto.Tomar()))) return;         // se abrio LoL mientras tanto: no se le quita nada
            if (paso != null) paso(que);
            try { p(); }
            catch (Exception e) { ficha.AppendLine("(no se pudo revisar " + que + ": " + e.GetType().Name + ")"); }
        }

        void Poner(Nivel n, string titulo, string detalle) { Poner(n, titulo, detalle, null, null); }

        /// <summary>Le pone a lo ultimo encontrado el paso a paso para arreglarlo a mano.</summary>
        void Pasos(params string[] p) { Lista[Lista.Count - 1].Pasos = p; }

        /// <summary>Marca y modelo del PC, para decirle a la persona qué buscar en la página del fabricante.</summary>
        static string Equipo()
        {
            try
            {
                foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                {
                    string f = T(o, "Manufacturer"), m = T(o, "Model");
                    if (!m.StartsWith(f, StringComparison.OrdinalIgnoreCase)) m = (f + " " + m).Trim();         // HP ya lo repite en el modelo
                    if (m.Length > 2) return m;
                }
            }
            catch (Exception) { }
            return "tu modelo";
        }

        /// <summary>«10» u «11»: los menús de Windows no se llaman igual y hay que decirlo bien.</summary>
        static string Win { get { return Environment.OSVersion.Version.Build >= 22000 ? "11" : "10"; } }
        /// <summary>Como Poner, pero se arregla sin preguntar al pulsar el boton de buscar y solucionar.</summary>
        void PonerSolo(Nivel n, string titulo, string detalle, string boton, Func<string> arreglo) { Poner(n, titulo, detalle, boton, arreglo); Lista[Lista.Count - 1].Solo = true; }
        /// <summary>
        /// Como PonerSolo, pero solo la primera vez. Si el programa ya lo cambio y vuelve a estar igual, lo normal es que la
        /// persona lo quiera asi: se dice, con su boton, y no se toca.
        /// </summary>
        void PonerUnaVez(bool ya, string titulo, string detalle, string boton, Func<string> arreglo)
        {
            if (!ya) PonerSolo(Nivel.Aviso, titulo, detalle, boton, arreglo);
            else Poner(Nivel.Aviso, titulo, detalle + " El programa ya lo cambió una vez y después volvió a quedar así. Si fue a propósito, déjalo como está.", boton, arreglo);
        }
        /// <summary>Si el programa ya cambio una vez ese valor del registro. El apunte se llama como lo llama Cambios.Registro.</summary>
        public static bool YaCambiado(string clave, string nombre) { return Cambios.Buscar(false, "registro:" + Instalacion.Usuario, clave + "|" + nombre) != null; }
        double media;
        string causa = "";                                          // lo que mas freno la ultima partida, si se midio y se supo
        public bool SoloSiLibre;

        /// <summary>Arregla lo que se puede arreglar sin preguntar.</summary>
        public void Solucionar()
        {
            foreach (Hallazgo h in Lista)
            {
                if (!h.Solo || h.Arreglo == null || h.Hecho != null) continue;
                if (paso != null) paso("arreglando: " + h.Titulo);
                string r = h.Arreglar();
                if (h.Hecho == null) h.Detalle += " No se pudo hacer automáticamente: " + r;
            }
            Ordenar();
        }

        void Ordenar()
        {
            Lista.Sort(delegate(Hallazgo a, Hallazgo b)
            {
                int x = a.Hecho != null ? 2 : (int)a.Nivel == 2 ? 3 : (int)a.Nivel, y = b.Hecho != null ? 2 : (int)b.Nivel == 2 ? 3 : (int)b.Nivel;
                return x != y ? x.CompareTo(y) : a.Orden.CompareTo(b.Orden);
            });
        }

        /// <summary>Problemas que siguen sin arreglar.</summary>
        public List<Hallazgo> Pendientes { get { return Lista.FindAll(delegate(Hallazgo h) { return h.Hecho == null && h.Nivel != Nivel.Bien; }); } }
        void Poner(Nivel n, string titulo, string detalle, string boton, Func<string> arreglo)
        {
            Hallazgo h = new Hallazgo();
            h.Nivel = n; h.Orden = Lista.Count; h.Boton = boton; h.Arreglo = arreglo;
            h.Titulo = titulo.Replace("LoL", Juegos.Corto); h.Detalle = detalle.Replace("LoL", Juegos.Corto);         // los textos hablan de LoL; sirven para cualquier juego
            Lista.Add(h);
        }

        static List<ManagementBaseObject> Wmi(string espacio, string consulta)
        {
            List<ManagementBaseObject> l = new List<ManagementBaseObject>();
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(espacio, consulta))
            {
                s.Options.Timeout = TimeSpan.FromSeconds(20);
                foreach (ManagementBaseObject o in s.Get()) l.Add(o);
            }
            return l;
        }
        static string T(ManagementBaseObject o, string k) { object v = o[k]; return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim(); }
        static double N(ManagementBaseObject o, string k) { return Lol.Num(T(o, k)); }

        static string Calor
        {
            get
            {
                return Ajustes.DeMesa
                    ? "Abre la caja con el PC apagado, quita el polvo del disipador y comprueba que el ventilador del procesador gira. Si tiene más de 3 años, cambia la pasta térmica. No pegues la caja a la pared."
                    : "Limpia el polvo del ventilador, no lo uses sobre la cama, usa el cargador original y, si tiene más de 3 años, cambia la pasta térmica. Mira también si el fabricante trae un modo Rendimiento.";
            }
        }

        static Func<string> Abrir(string que)
        {
            // Las paginas se abren a traves del Explorador para que el navegador no herede los permisos altos.
            return delegate
            {
                if (que.IndexOf(":", StringComparison.Ordinal) > 0) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + que + "\"");
                else Process.Start(Path.Combine(Environment.SystemDirectory, que));
                return "Abierto.";
            };
        }

        // -------------------------------------------------------------------------------------------
        public void Historial(List<Partida> h) { Historial(h, h.Count == 0 ? "" : Historia.Causa(Historia.Partidas(), h[0].Fecha)); }

        /// <param name="freno">Lo que mas freno la ultima de esas partidas. Vacio, no se sabe.</param>
        public void Historial(List<Partida> h, string freno)
        {
            if (Juegos.Carpeta == null) { Poner(Nivel.Grave, "No aparece " + Juegos.Nombre + " en este equipo", "Ábrelo una vez y vuelve a buscar. Si ya no está instalado, elige otro en el apartado Juego."); return; }
            if (!Juegos.SeMide) { Poner(Nivel.Bien, "Los FPS de " + Juegos.Nombre + " no se pueden medir", PorQueNoSeMide(Juegos.DeRiot)); return; }
            if (h.Count == 0) { Poner(Nivel.Aviso, "Todavía no hay partidas que medir", "Juega una partida y vuelve a buscar: así se conocerán los FPS reales."); return; }
            double fps = 0, carga = 0, arranque = 0, mejor = 0;
            foreach (Partida p in h) { fps += p.Fps; carga += p.Carga; arranque += p.Arranque; mejor = Math.Max(mejor, p.Fps); }
            fps /= h.Count; carga /= h.Count; arranque /= h.Count; media = fps; causa = freno;
            // Lo que apunta LoL es lo que tarda este PC en leer la partida, no lo que se ve la pantalla de carga.
            string t = (h.Count == 1 ? "Media de tu última partida: " : "Media de tus últimas " + h.Count + " partidas: ") + fps.ToString("0") + " FPS." + (carga > 0 ? " Tu PC tarda " + carga.ToString("0") + " s en cargar la partida; el resto de la espera es por los demás jugadores." : "");
            ficha.AppendLine(t + " Gráfica usada: " + h[0].Grafica + ", " + h[0].Tamano + ", arranque " + arranque.ToString("0") + " s.");
            Poner(fps < 45 ? Nivel.Grave : fps < 55 ? Nivel.Aviso : Nivel.Bien, "LoL va a " + fps.ToString("0") + " FPS de media", t); Lista[Lista.Count - 1].Sintoma = true;
            if (causa != "" && fps < 60) Poner(Nivel.Aviso, "Lo que más frenó LoL en la última partida: " + causa, "Quedó medido durante la partida. Mira si abajo hay algo relacionado.");
            if (Juegos.EsLol && h.Count >= 5 && mejor < 31.5 && mejor > 28)
                Poner(Nivel.Grave, "Parece que LoL está limitado a 30 FPS", "Ninguna partida pasó de 30. En partida: Esc > Video > Límite de FPS, y ponlo en 60 u 80.");
            if (carga + arranque > 45)
                Poner(Nivel.Aviso, "La partida tarda mucho en cargar (" + (carga + arranque).ToString("0") + " s)", "Suele ser el disco o la memoria: mira lo que dicen esos apartados. Si los dos salen bien, en el cliente de LoL: engranaje > General > Iniciar reparación completa.");
        }

        public static string PorQueNoSeMide(bool deRiot)
        {
            return (deRiot ? "De los juegos de Riot solo se saben los de League of Legends, que los apunta él mismo. En los demás no se mide nada, por respeto a su antitrampas."
                : "Windows solo deja contarlos con permiso de administrador, y el programa está abierto sin él.") + " El resto de la revisión vale igual.";
        }

        void Memoria()
        {
            double total = Nativo.Memoria().Total / 1073741824.0, libre = Nativo.Memoria().Libre / 1073741824.0;
            int modulos = 0, huecos = 0;
            double hz = 0, puede = 0, puestos = 0;
            foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory")) { modulos++; puestos += N(o, "Capacity") / 1073741824.0; hz = Math.Max(hz, N(o, "ConfiguredClockSpeed")); puede = Math.Max(puede, N(o, "Speed")); }
            foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray")) huecos += (int)N(o, "MemoryDevices");
            ficha.AppendLine("RAM: " + total.ToString("0.0") + " GB, " + Frase.N(modulos, "módulo", "módulos") + " de " + huecos + ", " + hz + " MT/s (admite " + puede + "), instalados " + puestos.ToString("0") + " GB, libre " + libre.ToString("0.0") + " GB");
            Memoria(total, libre, modulos, Math.Max(puestos, total));          // la gráfica integrada se queda una parte
            Nativo.MEMORIA m = Nativo.Memoria();
            if (m.TotalPagina < m.Total * 1.05 && total < 20)
                Poner(Nivel.Grave, "La memoria virtual de Windows está apagada", "Sin ella los programas se cierran o se congelan al llenarse la RAM. En la ventana que se abre: Opciones avanzadas > Memoria virtual > Cambiar > marca Administrar automáticamente.", "Abrir ajuste", Abrir("SystemPropertiesPerformance.exe"));
        }

        /// <param name="total">GB que ve Windows.</param>
        /// <param name="puestos">GB instalados.</param>
        public void Memoria(double total, double libre, int modulos, double puestos)
        {
            if (puestos < 7.2)
            {
                Poner(Nivel.Grave, "Poca memoria RAM: " + puestos.ToString("0") + " GB", "Windows y LoL juntos necesitan más. Con menos de 8 GB Windows usa el disco como memoria y el juego se congela. Es la mejora que más se notaría.");
                Pasos("Mientras tanto, antes de jugar cierra el navegador: es lo que más memoria gasta (el programa cierra o frena lo que quede marcado).",
                    "Para arreglarlo de verdad hay que poner más memoria. Apunta lo que dice aquí arriba: " + puestos.ToString("0") + " GB, " + Frase.N(modulos, "módulo", "módulos") + ".",
                    "Llévalo a una tienda de informática con ese dato y pide subir a 16 GB; en un portátil es cambiar o añadir un módulo y se hace en minutos.",
                    "Si prefieres no gastar: Configuración > Sistema > " + (Win == "11" ? "Información" : "Acerca de") + " > Configuración avanzada del sistema > Rendimiento > Configuración > Opciones avanzadas > Memoria virtual, y deja que Windows la administre.");
            }
            else if (modulos == 1) Poner(Nivel.Aviso, "La RAM trabaja a media velocidad", "Hay un solo módulo. Con otro igual al lado la memoria va el doble de rápida, y con gráfica integrada eso sube bastante los FPS.");
            else Poner(Nivel.Bien, "Memoria RAM suficiente: " + total.ToString("0") + " GB", Frase.N(modulos, "módulo", "módulos") + ", " + libre.ToString("0.0") + " GB libres ahora.");
        }

        /// <summary>Numero del disco fisico que tiene esa letra, o null.</summary>
        static string NumeroDisco(char unidad)
        {
            foreach (ManagementBaseObject o in Wmi(@"root\Microsoft\Windows\Storage", "SELECT DriveLetter, DiskNumber FROM MSFT_Partition"))
                if (Convert.ToChar(o["DriveLetter"], CultureInfo.InvariantCulture) == char.ToUpperInvariant(unidad)) return T(o, "DiskNumber");
            return null;
        }

        /// <summary>true si la unidad es un disco mecanico. null si no se sabe.</summary>
        public static bool? EsMecanico(char unidad)
        {
            try
            {
                string n = NumeroDisco(unidad);
                foreach (ManagementBaseObject o in Wmi(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk"))
                    if (T(o, "DeviceId") == n) return T(o, "MediaType") == "3" ? true : T(o, "MediaType") == "4" ? false : (bool?)null;
            }
            catch { }
            return null;
        }

        void Disco()
        {
            foreach (ManagementBaseObject o in Wmi(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, MediaType, HealthStatus FROM MSFT_PhysicalDisk"))
            {
                ficha.AppendLine("Disco: " + T(o, "FriendlyName") + (T(o, "MediaType") == "3" ? " (mecánico)" : T(o, "MediaType") == "4" ? " (SSD)" : ""));
                if (N(o, "HealthStatus") == 1 || N(o, "HealthStatus") == 2) Poner(Nivel.Grave, "Windows avisa de que un disco está fallando", T(o, "FriendlyName") + ". Copia tus archivos cuanto antes: un disco así congela el PC y puede dejar de funcionar.");
            }
            string c = Juegos.Carpeta ?? Environment.SystemDirectory;
            foreach (char u in new HashSet<char> { char.ToUpperInvariant(c[0]), char.ToUpperInvariant(Environment.SystemDirectory[0]) })
            {
                DriveInfo d = new DriveInfo(u.ToString());
                double libre = d.AvailableFreeSpace / 1073741824.0;
                if (libre < 15) Poner(libre < 6 ? Nivel.Grave : Nivel.Aviso, "Queda poco espacio en " + d.Name.Substring(0, 2) + " (" + libre.ToString("0") + " GB)", "Con el disco lleno Windows y LoL van a tirones y las actualizaciones fallan. Deja al menos 20 GB.", "Liberar espacio", Abrir("ms-settings:storagesense"));
            }
            double v = SoloSiLibre ? -1 : Velocidad();              // la revision automatica no carga el disco
            bool? mecanico = EsMecanico(c[0]);
            ficha.AppendLine(Juegos.Corto + " en " + c.Substring(0, 2) + ", lectura " + (v <= 0 ? "sin medir" : v.ToString("0") + " MB/s") + ", mecánico=" + mecanico);
            if (mecanico == true) Mecanico(v, DiscoRapidoConSitio());
            else if (v > 0 && v < 90) Poner(Nivel.Aviso, "El disco de LoL lee lento (" + v.ToString("0") + " MB/s)", "Puede estar ocupado ahora mismo, muy lleno o gastado. Vuelve a buscar después de reiniciar.");
            else if (v > 0) Poner(Nivel.Bien, "El disco de LoL es rápido", v.ToString("0") + " MB/s leyendo archivos del juego.");
        }

        /// <param name="v">MB/s, o cero o menos si no se midio: no se quiso cargar el disco, o el juego no tiene un archivo grande que leer.</param>
        public void Mecanico(double v, string rapida)
        {
            Poner(Nivel.Grave, "LoL está en un disco mecánico", (v <= 0 ? "Un" : "Lee a " + v.ToString("0") + " MB/s; un") + " SSD lee más de 400 MB/s. Es la causa número uno de que LoL tarde en abrir y la pantalla de carga no acabe.");
            Pasos(PasosDeDisco(Juegos.Nombre, Juegos.DeRiot, rapida));
        }

        /// <summary>Como pasar el juego a un disco rapido: los de Riot, desde su cliente; los demas, desde la tienda de cada uno.</summary>
        /// <param name="rapida">La unidad que tiene sitio, o null si no se ha visto ninguna.</param>
        public static string[] PasosDeDisco(string juego, bool deRiot, string rapida)
        {
            const string TIENDA = " desde la tienda donde lo instalaste (en Steam: botón derecho sobre el juego > Propiedades > Archivos instalados > Mover)";
            if (rapida == null)
                return new string[] { "Mira si el PC tiene un disco rápido (SSD) con al menos 40 GB libres: abre el Explorador y pulsa «Este equipo».",
                    deRiot ? "Si lo tiene, en el Riot Client ve al engranaje > «Ajustes del juego» y mueve " + juego + " a ese disco."
                        : "Si lo tiene, mueve " + juego + " a ese disco" + TIENDA + ". Si no se puede mover, guarda una copia de tus partidas, desinstálalo y vuelve a instalarlo allí.",
                    "Si no lo tiene, lo que más va a cambiar es comprar un SSD (vale poco y es la mejora más grande para este PC).",
                    "Mientras tanto: no tengas el disco casi lleno y no abras programas pesados mientras carga la partida." };
            if (deRiot)
                return new string[] { "Cierra " + juego + " y el cliente de Riot del todo.",
                    "Abre el Riot Client, pulsa el engranaje (arriba a la derecha) y entra en «Ajustes del juego».",
                    "En " + juego + " pulsa «Cambiar» o «Mover» y elige una carpeta en " + rapida + " (por ejemplo " + rapida + "\\Riot Games).",
                    "Espera a que termine de mover los archivos y abre " + juego + " otra vez.",
                    "Si no te deja mover, desinstala " + juego + " desde el Riot Client y vuelve a instalarlo eligiendo " + rapida + "." };
            return new string[] { "Cierra " + juego + " del todo.",
                "Muévelo a " + rapida + TIENDA + ".",
                "Si no se puede mover, guarda una copia de tus partidas, desinstálalo y vuelve a instalarlo eligiendo " + rapida + ".",
                "Ábrelo otra vez y comprueba que funciona." };
        }

        /// <summary>Otra unidad que sea SSD y tenga sitio de sobra para el juego, o null.</summary>
        static string DiscoRapidoConSitio()
        {
            string suya = (Juegos.Carpeta ?? Environment.SystemDirectory).Substring(0, 2);
            Dictionary<string, bool> ssd = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed || d.Name.StartsWith(suya, StringComparison.OrdinalIgnoreCase)) continue;
                    if (d.AvailableFreeSpace < 40L << 30 || EsMecanico(d.Name[0]) != false) continue;
                    ssd[d.Name.Substring(0, 2)] = true;
                }
                catch (IOException) { }
            }
            foreach (string k in ssd.Keys) return k;
            return null;
        }

        /// <summary>Lee trozos salteados del archivo mas grande de LoL sin pasar por la cache de Windows.</summary>
        static double Velocidad()
        {
            string c = Juegos.Carpeta;
            if (c == null) return 0;
            FileInfo g = null;
            int vistos = 0;
            try
            {
                foreach (FileInfo i in new DirectoryInfo(Juegos.EsLol ? Path.Combine(c, @"Game\DATA\FINAL") : c).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    if (g == null || i.Length > g.Length) g = i;
                    if (++vistos > 5000) break;
                }
            }
            catch (UnauthorizedAccessException) { }
            const int BLOQUE = 1 << 20;
            if (g == null || g.Length < 64L * BLOQUE) return 0;
            IntPtr b = Nativo.VirtualAlloc(IntPtr.Zero, (UIntPtr)BLOQUE, 0x3000, 4);
            try
            {
                using (Microsoft.Win32.SafeHandles.SafeFileHandle h = Nativo.CreateFile(g.FullName, 0x80000000, 7, IntPtr.Zero, 3, 0x20000000, IntPtr.Zero))
                {
                    if (h.IsInvalid) return 0;
                    long leido = 0, bloques = g.Length / BLOQUE;
                    Random azar = new Random();
                    Stopwatch s = Stopwatch.StartNew();
                    while (s.ElapsedMilliseconds < 2500 && leido < 600L * BLOQUE)
                    {
                        long nuevo;
                        int n;
                        if (!Nativo.SetFilePointerEx(h, (long)(azar.NextDouble() * (bloques - 1)) * BLOQUE, out nuevo, 0) || !Nativo.ReadFile(h, b, BLOQUE, out n, IntPtr.Zero)) return 0;
                        leido += n;
                    }
                    return leido / 1048576.0 / s.Elapsed.TotalSeconds;
                }
            }
            finally { Nativo.VirtualFree(b, UIntPtr.Zero, 0x8000); }
        }

        static readonly Regex dedicada = new Regex(@"geforce|\b(gtx|rtx|quadro)\b|radeon\s*(\(tm\)\s*)?(rx|r9|r7|r5|hd|pro)\s*\w*\d{3}|intel.*\barc\b.*[ab]\d{3}", RegexOptions.IgnoreCase);
        static readonly Regex integrada = new Regex(@"intel.*(hd|uhd|iris)|radeon.*graphics$|vega \d+ ", RegexOptions.IgnoreCase);
        /// <summary>El adaptador que pone Windows cuando falta el controlador de verdad.</summary>
        static readonly Regex basica = new Regex("Microsoft Basic|B.sico de Microsoft|VGA est", RegexOptions.IgnoreCase);

        /// <summary>Una tarjeta gráfica, como la cuenta Windows.</summary>
        public class Video
        {
            public string Nombre = "", Version = "", Id = "", Hz = "";
            public DateTime Fecha;                                  // la del controlador
            public double Ancho, Alto;                              // a cero, no tiene ninguna pantalla
        }

        void Grafica(List<Partida> h)
        {
            List<Video> l = new List<Video>();
            foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT Name, DriverDate, DriverVersion, PNPDeviceID, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
            {
                Video v = new Video();
                v.Nombre = T(o, "Name"); v.Version = T(o, "DriverVersion"); v.Id = T(o, "PNPDeviceID"); v.Hz = T(o, "CurrentRefreshRate");
                v.Ancho = N(o, "CurrentHorizontalResolution"); v.Alto = N(o, "CurrentVerticalResolution");
                try { v.Fecha = ManagementDateTimeConverter.ToDateTime(T(o, "DriverDate")); } catch { }
                l.Add(v);
            }
            Grafica(l, h.Count > 0 ? h[0].Grafica : "", Ajustes.DeMesa);
        }

        /// <param name="usada">Con cual corrio la ultima partida, si el juego lo apunta.</param>
        public void Grafica(List<Video> tarjetas, string usada, bool deMesa)
        {
            string buena = null, pantallaEn = null;
            bool buenaConPantalla = false, tambienIntegrada = false;
            foreach (Video v in tarjetas)
            {
                string n = v.Nombre;
                DateTime f = v.Fecha;
                bool pantalla = v.Ancho > 0, falta = basica.IsMatch(n);
                ficha.AppendLine("Gráfica: " + n + ", controlador " + v.Version + " del " + f.ToString("yyyy-MM-dd") + (pantalla ? ", pantalla " + v.Ancho + "x" + v.Alto + " a " + v.Hz + " Hz" : ", sin pantalla"));
                if (falta)
                    Poner(Nivel.Grave, "Falta el controlador de la tarjeta gráfica", "Windows usa uno de emergencia y todo lo dibuja el procesador: LoL así no puede ir bien. Entra en Windows Update > Opciones avanzadas > Actualizaciones opcionales e instala el de video.", "Abrir Windows Update", Abrir("ms-settings:windowsupdate-optionalupdates"));
                if (!v.Id.StartsWith("PCI", StringComparison.OrdinalIgnoreCase)) continue;
                tambienIntegrada |= integrada.IsMatch(n) && !dedicada.IsMatch(n);
                if (dedicada.IsMatch(n)) { buena = n; buenaConPantalla |= pantalla; }
                else if (pantalla) pantallaEn = n;
                // El de emergencia lleva fecha de 2006: ahi no hay nada que poner al dia, falta el bueno, y eso ya esta dicho.
                if (!falta && f > DateTime.MinValue && (DateTime.Now - f).TotalDays > 540)
                {
                    string marca = n.IndexOf("nvidia", StringComparison.OrdinalIgnoreCase) >= 0 ? "NVIDIA" : n.IndexOf("intel", StringComparison.OrdinalIgnoreCase) >= 0 ? "Intel" : "AMD";
                    string web = marca == "NVIDIA" ? "https://www.nvidia.com/es-la/drivers/" : marca == "Intel" ? "https://www.intel.com/content/www/us/en/support/detect.html" : "https://www.amd.com/es/support/download/drivers.html";
                    Poner(Nivel.Aviso, "Controlador de video viejo (" + f.Year + ")", n + ". Actualizarlo desde la página del fabricante suele dar FPS y quitar congeladas.", "Ir a la página oficial", Abrir(web));
                    Pasos("Pulsa el botón de aquí al lado: abre la página oficial de " + marca + ".",
                        "Busca tu tarjeta: " + n + ".",
                        "Descarga el controlador más nuevo para Windows " + Win + " de 64 bits e instálalo. Acepta cuando Windows pida permiso.",
                        "Reinicia el PC (Inicio > Encendido > Reiniciar; apagar no basta).",
                        "Si la pantalla parpadea durante la instalación es normal: no toques nada hasta que termine.");
                }
            }
            if (deMesa && buena != null && !buenaConPantalla && pantallaEn != null)
                Poner(Nivel.Grave, "El cable de la pantalla está en el sitio equivocado", "Está conectado a la placa, así que la imagen sale de " + pantallaEn + " y tu " + buena + " no se usa. Con el PC apagado, pasa el cable a los conectores de la tarjeta gráfica: los que están más abajo, en horizontal. Es gratis y puede multiplicar los FPS.");
            if (!Juegos.EsLol && buena != null && tambienIntegrada && Juegos.Exe != null && !Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\" + GRAFICA, Juegos.Exe, "")).Contains("GpuPreference=2"))
                PonerSolo(Nivel.Aviso, "Windows puede estar usando la gráfica menos potente para LoL", "El PC tiene dos gráficas. Con esto se le dice que use siempre " + buena + ".", "Usar la potente", UsarPotente);
            if (buena != null && usada != "" && integrada.IsMatch(usada) && !dedicada.IsMatch(usada))
                PonerSolo(Nivel.Grave, "LoL está usando la gráfica menos potente", "El PC tiene " + buena + " pero LoL corre con " + usada + ". Con el botón se le dice a Windows que use la potente. Si es un PC de mesa, revisa también que el cable de la pantalla esté en la tarjeta y no en la placa.", "Usar la potente", UsarPotente);
            else if (usada != "" && integrada.IsMatch(usada) && buena == null)
                // Si la persona los devolvio a como los tenia, se le dice y no se tocan solos.
                (media > 0 && media < 50 && Config.Nivel == 0 && Datos.Si("bajar", true) && !Datos.Si("gráficos de la persona", false) ? PonerSolo : (Ponedor)Poner)(Nivel.Aviso, "LoL usa la gráfica integrada del procesador", SobreIntegrada(usada, Config.Nivel, causa.StartsWith("la tarjeta gráfica", StringComparison.Ordinal), deMesa), Config.Nivel == 0 ? "Gráficos en modo rápido" : null, delegate { return Config.Graficos(1); });
        }

        /// <summary>Que se puede hacer cuando no hay mas grafica que la del procesador. Con los graficos ya bajados, repetir que se bajen no ayuda.</summary>
        /// <param name="alLimite">Se midio en la ultima partida que lo que mas la freno fue la grafica.</param>
        public static string SobreIntegrada(string usada, int nivel, bool alLimite, bool deMesa)
        {
            return usada + (nivel == 0 ? " es justa para LoL: aquí lo que más FPS da es bajar los gráficos del juego."
                    : alLimite ? " es justa para LoL. Los gráficos del juego ya están bajados y, aun así, en la última partida la gráfica estuvo al límite."
                    : " es justa para LoL, pero los gráficos del juego ya están bajados: lo que limita ahora es el procesador.")
                + (deMesa && (nivel == 0 || alLimite) ? " Al ser un PC de mesa, también se le puede poner una tarjeta gráfica." : "");
        }

        const string GRAFICA = @"Software\Microsoft\DirectX\UserGpuPreferences";
        static string UsarPotente()
        {
            if (Juegos.Exe == null) return "No se encuentra el juego.";
            Cambios.Registro(GRAFICA, Juegos.Exe, "GpuPreference=2;", RegistryValueKind.String);
            return "Listo. Se nota en la próxima partida.";
        }

        double velocidad = 999;

        void Procesador()
        {
            foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                ficha.AppendLine("Procesador: " + T(o, "Name") + ", " + T(o, "NumberOfCores") + " núcleos, " + T(o, "NumberOfLogicalProcessors") + " hilos");
            if (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
                Poner(Nivel.Grave, "El portátil está con batería", "Con batería el procesador y la gráfica van a medias. Juega siempre enchufado y con su cargador original.");
            if (Ajustes.EnchufeLento()) Enchufe();

            // Quien gasta procesador sin que nadie haga nada.
            Dictionary<int, Proc> antes = new Dictionary<int, Proc>();
            foreach (Proc p in Foto.Tomar()) antes[p.Pid] = p;
            Stopwatch s = Stopwatch.StartNew();
            Thread.Sleep(2500);
            foreach (Proc p in Foto.Tomar())
            {
                Proc a;
                if (!antes.TryGetValue(p.Pid, out a) || a.Creado != p.Creado || Reglas.EsDeRiot(p) || p.Pid == Process.GetCurrentProcess().Id) continue;
                double uso = (p.Cpu - a.Cpu) / 1e7 / s.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
                if (uso > 12 && Regex.IsMatch(p.Nombre, "^(System|Secure System|Memory Compression|MsMpEng|TiWorker|TrustedInstaller|svchost|dwm|explorer|SearchIndexer|CompatTelRunner|WmiPrvSE|audiodg)$", RegexOptions.IgnoreCase))
                    Poner(Nivel.Aviso, "Windows está trabajando por detrás (" + uso.ToString("0") + "% del procesador)", "Suele ser el antivirus o una actualización. Espera a que termine antes de jugar, o reinicia.");
                else if (uso > 12) Poner(Nivel.Aviso, p.Nombre + " gasta el " + uso.ToString("0") + "% del procesador ahora mismo", "Si no sabes qué es, búscalo: un programa desconocido que gasta siempre así puede ser un virus minero. Pasa un análisis completo.", "Analizar con Windows", Abrir("windowsdefender://threat"));
            }

            if (SoloSiLibre) { ficha.AppendLine("(revisión automática: sin prueba de carga del procesador)"); return; }      // puede estar abriendose un juego
            bool sigue = true;
            List<Thread> carga = new List<Thread>();
            for (int i = 0; i < Environment.ProcessorCount; i++)
            {
                Thread t = new Thread(delegate() { double x = 1; while (Volatile.Read(ref sigue)) x = Math.Sqrt(x + 1.5); });
                t.IsBackground = true; t.Priority = ThreadPriority.Lowest; t.Start(); carga.Add(t);
            }
            double limite = 100, rinde = 999;
            using (Medidor m = new Medidor())
            {
                for (int i = 0; i < 6; i++) { Thread.Sleep(1000); m.Medir(0); if (i >= 3) { limite = Math.Min(limite, m.Limite); rinde = Math.Min(rinde, m.Rendimiento); } }
            }
            Volatile.Write(ref sigue, false);
            ficha.AppendLine("Bajo carga: límite " + limite.ToString("0") + "%, velocidad " + rinde.ToString("0") + "% de la nominal");
            Rinde(rinde, Ajustes.DeMesa);
        }

        /// <summary>
        /// El programa sube la energia con LoL abierto (en un portatil con Windows 10, solo en la partida). En un portatil, que es donde
        /// salen estos avisos, solo lo hace con LoL: con otro juego, decir que ya se encarga quitaria el motivo para dejarlo puesto.
        /// </summary>
        static bool SubeEnergia { get { return Datos.Si("energía", true) && Juegos.EsLol; } }

        public void Enchufe()
        {
            Poner(Nivel.Aviso, "Enchufado, Windows no está en «Mejor rendimiento»", "En los otros modos el procesador recibe menos energía: en un portátil de 15 W va un 20 % más lento, y se nota en todo, también en el cliente del juego. " + (SubeEnergia ? "Con LoL abierto el programa ya lo sube; con el botón queda así" : "Con el botón queda así") + " siempre que esté enchufado (con batería no cambia nada).", "Ponerlo siempre", delegate { return Ajustes.EnchufeAlMaximo(); });
        }

        /// <param name="rinde">A que parte de su velocidad aguanto la prueba, en %.</param>
        public void Rinde(double rinde, bool deMesa)
        {
            velocidad = rinde;
            if (rinde < 85)
            {
                Poner(Nivel.Grave, "El procesador se frena solo (va al " + rinde.ToString("0") + "% de su velocidad)", "Lo frena el propio equipo por calor o por falta de energía, y ningún programa puede saltárselo. " + Calor);
                if (!deMesa) Pasos("Muchas veces no es una avería: los portátiles reparten un tope de energía entre el procesador y la gráfica, y cuando los dos trabajan a la vez el equipo baja la velocidad para no pasarse.",
                    "Lo que sí se puede hacer: jugar enchufado, con Windows en «Mejor rendimiento»" + (SubeEnergia ? " (esto el programa ya lo pone durante la partida)." : "."),
                    "Limpiar el polvo del ventilador y no apoyar el portátil sobre la cama o el sofá; una base con ventilador ayuda.",
                    "Si tiene más de tres años, cambiar la pasta térmica en una tienda: suele devolver bastante velocidad.",
                    "Bajar los gráficos del juego reparte mejor ese tope: con menos trabajo para la gráfica, al procesador le queda más energía.");
            }
            else Poner(Nivel.Bien, "El procesador mantiene su velocidad", "Aguantó la prueba sin frenarse.");
        }

        // ------------------------------------------------------------------ salud del equipo
        /// <summary>
        /// Lo que le queda a la bateria frente a la que traia de fabrica.
        /// </summary>
        void Bateria()
        {
            if (Ajustes.DeMesa) return;
            double fabrica = 0, queda = 0;
            foreach (ManagementBaseObject o in Wmi(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData")) fabrica = Math.Max(fabrica, N(o, "DesignedCapacity"));
            foreach (ManagementBaseObject o in Wmi(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity")) queda = Math.Max(queda, N(o, "FullChargedCapacity"));
            if (fabrica <= 0 || queda <= 0) return;                 // hay portatiles que no lo publican
            double salud = queda / fabrica * 100;
            ficha.AppendLine("Batería: " + queda.ToString("0") + " de " + fabrica.ToString("0") + " mWh de fábrica (" + salud.ToString("0") + "%)");
            if (salud >= 80) { Poner(Nivel.Bien, "La batería está sana (" + salud.ToString("0") + "% de la capacidad de fábrica)", "Aguanta " + queda.ToString("0") + " de los " + fabrica.ToString("0") + " mWh que traía nueva."); return; }
            Poner(salud < 60 ? Nivel.Grave : Nivel.Aviso, "La batería está al " + salud.ToString("0") + "% de su capacidad",
                "Guarda " + queda.ToString("0") + " de los " + fabrica.ToString("0") + " mWh que traía de fábrica. Es desgaste normal: dura menos sin cargador. Muy gastada, puede apagar el portátil de golpe estando desenchufado.");
            Pasos("Conviene jugar siempre enchufado y con el cargador original.",
                "Para ver el detalle: abre el menú Inicio, escribe «cmd», pulsa Entrar y escribe «powercfg /batteryreport». Te dirá dónde dejó el informe.",
                "Si está por debajo del 60%, lo que toca es cambiarla: busca «batería» y el modelo del equipo (" + Equipo() + ") o llévalo a una tienda.",
                "Si la batería se ve hinchada o levanta el teclado, hay que dejar de usar el equipo y llevarlo a revisar.");
        }

        /// <summary>Dispositivos que Windows marca con problema: el triangulo amarillo del administrador de dispositivos.</summary>
        void Controladores()
        {
            List<string> malos = new List<string>(), firmware = new List<string>();
            foreach (ManagementBaseObject o in Wmi(@"root\cimv2", "SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 AND ConfigManagerErrorCode <> 22 AND ConfigManagerErrorCode <> 45"))
            {
                string n = T(o, "Name");
                if (n == "" || malos.Contains(n) || firmware.Contains(n)) continue;
                // El firmware (la BIOS) no es un controlador: fallar ahi tiene otro arreglo y otra importancia.
                if (Regex.IsMatch(n, "firmware|bios|uefi", RegexOptions.IgnoreCase)) { if (firmware.Count < 4) firmware.Add(n); }
                else if (malos.Count < 8) malos.Add(n);
            }
            Controladores(malos, firmware);
        }

        public void Controladores(List<string> malos, List<string> firmware)
        {
            ficha.AppendLine("Dispositivos con problema: " + (malos.Count + firmware.Count == 0 ? "ninguno" : string.Join(", ", malos.ToArray()) + " " + string.Join(", ", firmware.ToArray())));
            if (firmware.Count > 0)
            {
                Poner(Nivel.Aviso, "Windows no pudo instalar una actualización de la BIOS",
                    string.Join(", ", firmware.ToArray()) + ". El equipo sigue funcionando con la que tenía. La BIOS es lo que arranca el PC y gestiona el apagado y la suspensión: si el equipo no termina de apagarse bien o no despierta, ponerla al día es de lo primero que conviene probar.",
                    "Abrir dispositivos", Abrir("devmgmt.msc"));
                Pasos("Un motivo conocido es que la partición de arranque del disco no tenga sitio. Si Windows Update no puede, se prueba con el programa del propio fabricante.",
                    "Busca en Google «soporte» y el modelo del equipo (" + Equipo() + ") para entrar en su página oficial.",
                    "En Controladores y descargas, baja la BIOS más nueva (suele venir como un .exe que se ejecuta desde Windows).",
                    "Enchufa el cargador, cierra todo y ejecútala. No apagues el PC mientras trabaja: el equipo se reiniciará varias veces solo.",
                    "Si avisa de que falta espacio en la partición del sistema (EFI), eso lo tiene que ampliar alguien con herramientas de particiones; una tienda lo hace en un rato.");
            }
            if (malos.Count == 0) return;
            Poner(Nivel.Aviso, malos.Count == 1 ? "Un dispositivo del equipo no tiene bien su controlador" : malos.Count + " dispositivos no tienen bien su controlador",
                string.Join(", ", malos.ToArray()) + ". Windows " + (malos.Count == 1 ? "lo marca" : "los marca") + " con un triángulo amarillo. Si alguno es de red, de sonido o del chipset, el juego puede dar tirones aunque los FPS estén bien.",
                "Abrir dispositivos", Abrir("devmgmt.msc"));
            Pasos("Pulsa el botón de al lado: abre el Administrador de dispositivos de Windows.",
                "Busca las líneas con un triángulo amarillo.",
                "En cada una: botón derecho > Actualizar controlador > Buscar automáticamente.",
                "Si así no lo encuentra, busca en Google «soporte» y el modelo del equipo (" + Equipo() + "), y baja de su página los controladores de chipset, red y sonido para Windows " + Win + ".",
                "Reinicia el PC al terminar.");
        }

        /// <summary>Suma lo que ocupa una carpeta, sin pasarse de tiempo: hay temporales con miles de archivos.</summary>
        static long Pesa(string carpeta, Stopwatch s)
        {
            long n = 0;
            try
            {
                foreach (FileInfo f in new DirectoryInfo(carpeta).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    n += f.Length;
                    if (s.ElapsedMilliseconds > 4000) break;
                }
            }
            catch (Exception) { }                                   // una carpeta protegida corta la cuenta: vale con lo sumado
            return n;
        }

        /// <summary>Restos de instalaciones y de actualizaciones de Windows. Solo se miden; borrarlos lo hace Windows.</summary>
        void Temporales()
        {
            if (SoloSiLibre) return;                                // la revision automatica no carga el disco
            string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Stopwatch s = Stopwatch.StartNew();
            long total = 0;
            foreach (string d in new string[] { Path.GetTempPath(), Path.Combine(w, "Temp"), Path.Combine(w, @"SoftwareDistribution\Download") }) total += Pesa(d, s);
            double gb = total / 1073741824.0, libre = new DriveInfo(w.Substring(0, 1)).AvailableFreeSpace / 1073741824.0;
            ficha.AppendLine("Archivos temporales: al menos " + gb.ToString("0.0") + " GB, con " + libre.ToString("0") + " GB libres");
            if (gb < 3 || libre > 40) return;                       // si sobra sitio, borrarlos no cambia nada
            Poner(Nivel.Aviso, "Hay al menos " + gb.ToString("0.0") + " GB de archivos temporales",
                "Son restos de instalaciones y de actualizaciones. El espacio libre es de " + libre.ToString("0") + " GB, y con el disco casi lleno Windows va a tirones. Borrarlos no quita ningún programa ni ningún documento.",
                "Liberar espacio", Abrir("ms-settings:storagesense"));
            Pasos("Pulsa el botón de al lado: abre «Almacenamiento» en la configuración de Windows.",
                Win == "11" ? "Entra en «Archivos temporales»." : "Espera a que calcule y pulsa «Archivos temporales».",
                "Marca «Archivos temporales» y «Limpieza de Windows Update», y pulsa «Quitar archivos».",
                "Mejor no marcar «Descargas» ni «Papelera de reciclaje» sin mirar antes si hay algo que quieras guardar.");
        }

        public void OpcionesLol()
        {
            if (Config.Cliente("closeLeagueClientDuringGame") == false && Datos.Si("cliente ligero", true))
                PonerSolo(Nivel.Aviso, "El cliente de LoL sigue abierto mientras juegas", "Es una ventana pesada que se queda gastando memoria y procesador detrás de la partida. LoL trae una opción para cerrarla al jugar y volver a abrirla al terminar.", "Cerrarlo al jugar", delegate { return Config.PonerCliente("closeLeagueClientDuringGame", true); });
            if (Config.Cliente("potatoModeEnabled") == false)
                PonerUnaVez(Cambios.Buscar(false, "cliente", "potatoModeEnabled") != null, "El cliente de LoL no está en modo de bajos recursos", "Quita animaciones del cliente, que abre antes y pesa menos. No cambia nada en la partida.", "Activarlo", delegate { return Config.PonerCliente("potatoModeEnabled", true); });
            string vs = Config.Leer("WaitForVerticalSync"), modo = Config.Leer("WindowMode");
            ficha.AppendLine("LoL: " + Config.Leer("Width") + "x" + Config.Leer("Height") + ", ventana " + modo + ", vsync " + vs + ", sombras " + Config.Leer("ShadowQuality") + ", efectos " + Config.Leer("EffectsQuality") + ", entorno " + Config.Leer("EnvironmentQuality") + ", tope " + Config.Leer("FrameCapType"));
            int salidas;
            if (int.TryParse(Datos.Texto("ultima_salidas", "0"), out salidas)) Salidas(salidas, modo);
            if (vs == "1") Poner(Nivel.Aviso, "LoL tiene puesta la sincronización vertical", "Con un PC justo baja los FPS de golpe a la mitad. El modo rápido de gráficos la quita.", "Gráficos en modo rápido", delegate { return Config.Graficos(Math.Max(1, Config.Nivel)); });
        }

        /// <param name="veces">Las que se cambio de ventana en la ultima partida.</param>
        /// <param name="modo">Como esta puesto LoL: 0, a pantalla completa.</param>
        public void Salidas(int veces, string modo)
        {
            if (veces < 2 || modo != "0") return;
            Poner(Nivel.Aviso, "En la última partida se salió del juego " + veces + " veces", "A pantalla completa, LoL se queda parado uno o dos segundos cada vez que se cambia a otra ventana, y otra vez al volver. Esos tirones no son por falta de FPS.");
            Pasos("La música y su volumen se pueden manejar sin salir del juego: las teclas están en la ventana de la música, en «Teclas para manejarla sin salir del juego».",
                "Si hace falta cambiar de ventana a menudo, dentro de una partida: Esc > Video > Modo de ventana, y elegir «Sin bordes». Así el cambio es inmediato.",
                "«Sin bordes» puede costar algún FPS. Conviene jugar una partida con cada modo y quedarse con el que vaya mejor.");
        }

        void Windows()
        {
            TimeSpan e = TimeSpan.FromMilliseconds(Nativo.GetTickCount64());
            ficha.AppendLine("Windows " + Environment.OSVersion.Version + ", encendido hace " + e.TotalDays.ToString("0.0") + " días");
            if (e.TotalDays > 4) Poner(Nivel.Aviso, "El PC lleva " + e.TotalDays.ToString("0") + " días sin reiniciarse", "Apagar no cuenta: Windows guarda su estado. Usa Reiniciar una vez por semana.");
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                if (k != null) Poner(Nivel.Aviso, "Windows espera un reinicio para terminar de actualizarse", "Mientras tanto puede trabajar por detrás y frenar el juego. Reinicia antes de jugar.");
            BarraDeJuegos(Dword(CAPTURA, GRABA, 0), Dword(BARRA, MODO, 1));
            if (HayEdgeDeJuegos()) Poner(Nivel.Aviso, "Windows abre un navegador entero con cada partida",
                "Es «Microsoft Edge para Game Bar»: gasta unos 500 MB y procesador justo al empezar a jugar, y su ventana puede asomar y sacarte del juego. Tu navegador Edge normal no se toca. Si algún día lo quieres, se vuelve a poner desde la configuración de Edge.",
                "Quitarlo", QuitarEdgeDeJuegos);
        }

        // Donde guarda Windows la grabacion en segundo plano y el modo de juego de cada usuario.
        public const string CAPTURA = @"Software\Microsoft\Windows\CurrentVersion\GameDVR", GRABA = "HistoricalCaptureEnabled", BARRA = @"Software\Microsoft\GameBar", MODO = "AutoGameModeEnabled";
        public void BarraDeJuegos(int graba, int modo)
        {
            if (graba == 1) PonerUnaVez(YaCambiado(CAPTURA, GRABA), "Windows graba tus partidas sin que lo veas", "La grabación en segundo plano de la barra de juegos gasta gráfica todo el tiempo.", "Apagar grabación", delegate
            {
                Cambios.Registro(CAPTURA, GRABA, 0, RegistryValueKind.DWord);
                return "Listo. Grabación apagada.";
            });
            if (modo == 0) PonerUnaVez(YaCambiado(BARRA, MODO), "El modo de juego de Windows está apagado", "Evita que las actualizaciones molesten mientras juegas.", "Encenderlo", delegate
            {
                Cambios.Registro(BARRA, MODO, 1, RegistryValueKind.DWord);
                return "Listo. Modo de juego encendido.";
            });
        }

        const string EDGE_JUEGOS = "Microsoft.Edge.GameAssist";
        static bool HayEdgeDeJuegos()
        {
            return Inventario.Todos.Exists(delegate(Programa g) { return g.Clave.StartsWith("tienda:" + EDGE_JUEGOS + "_", StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>Lo quita solo para este usuario, con la orden de Windows para apps de la Tienda, sin dejar parada la ventana.</summary>
        static string QuitarEdgeDeJuegos()
        {
            if (Datos.Simular) return "Listo (simulado).";
            if (Config.LolAbierto() || Vigilante.RiotOcupado(Foto.Tomar()) || Nativo.PantallaCompleta()) return "Cierra antes el juego y su cliente, y vuelve a pulsar.";
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -Command \"Get-AppxPackage " + EDGE_JUEGOS + " | Remove-AppxPackage; exit @(Get-AppxPackage " + EDGE_JUEGOS + ").Count\"");
            i.UseShellExecute = false; i.CreateNoWindow = true;
            Process p = Process.Start(i);
            ThreadPool.QueueUserWorkItem(delegate
            {
                using (p)
                {
                    p.WaitForExit();
                    Datos.Anotar(p.ExitCode == 0 ? "Quitado «Microsoft Edge para Game Bar»." : "Windows no dejó quitar «Microsoft Edge para Game Bar». Quítalo en Configuración > Aplicaciones.");
                }
                Inventario.Renovar();
            });
            return "Listo: Windows lo está quitando, tarda unos segundos. Si Edge lo vuelve a instalar algún día, volverá a salir en este informe.";
        }

        static int Dword(string clave, string nombre, int defecto)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(clave))
            {
                object v = k == null ? null : k.GetValue(nombre);
                return v is int ? (int)v : defecto;
            }
        }

        const string RUN = VigilanteLoL.Arranque.RUN, APROBADO = VigilanteLoL.Arranque.APROBADO;

        void Arranque()
        {
            List<string> sobran = new List<string>(), nombres = new List<string>();
            int total = 0;
            using (RegistryKey r = Registry.CurrentUser.OpenSubKey(RUN), a = Registry.CurrentUser.OpenSubKey(APROBADO))
            {
                if (r == null) return;
                foreach (string n in r.GetValueNames())
                {
                    byte[] estado = a == null ? null : a.GetValue(n) as byte[];
                    if (estado != null && estado.Length > 0 && (estado[0] & 1) == 1) continue;      // ya esta apagado
                    total++;
                    Match m = Regex.Match(Convert.ToString(r.GetValue(n)), @"([^\\/""]+)\.exe", RegexOptions.IgnoreCase);
                    if (m.Success && Reglas.Prescindible(m.Groups[1].Value) && Datos.Decision(m.Groups[1].Value) != false) { sobran.Add(n); nombres.Add(m.Groups[1].Value); }
                }
            }
            ficha.AppendLine("Arrancan con el usuario: " + total + ", prescindibles " + sobran.Count);
            Arranque(sobran, nombres);
        }

        /// <param name="sobran">Como se llama cada uno en el arranque de Windows, y al lado, su programa.</param>
        public void Arranque(List<string> sobran, List<string> nombres)
        {
            if (sobran.Count == 0) { Poner(Nivel.Bien, "Arranque limpio", "No hay programas prescindibles arrancando con tu usuario."); return; }
            bool uno = sobran.Count == 1;
            Poner(Nivel.Aviso, Frase.N(sobran.Count, "programa se abre solo", "programas se abren solos") + " al encender el PC", string.Join(", ", nombres.ToArray())
                + (uno ? ". Sigue instalado y lo abres cuando quieras; solo deja de arrancar por su cuenta." : ". Siguen instalados y los abres cuando quieras; solo dejan de arrancar por su cuenta."), uno ? "Que no arranque solo" : "Que no arranquen solos", delegate
            {
                byte[] no = new byte[12];
                no[0] = 3;
                foreach (string n in sobran) Cambios.Registro(APROBADO, n, no, RegistryValueKind.Binary);
                return "Listo. Se nota al reiniciar.";
            });
        }

        void Antivirus()
        {
            List<string> l = new List<string>();
            foreach (ManagementBaseObject o in Wmi(@"root\SecurityCenter2", "SELECT displayName, productState FROM AntiVirusProduct"))
                if (((int)N(o, "productState") & 0xF000) == 0x1000 && !l.Contains(T(o, "displayName"))) l.Add(T(o, "displayName"));
            ficha.AppendLine("Antivirus activos: " + string.Join(", ", l.ToArray()));
            if (l.Count > 1) Poner(Nivel.Aviso, "Hay " + l.Count + " antivirus trabajando a la vez", string.Join(" y ", l.ToArray()) + ". Cada archivo que abre LoL se revisa varias veces. Deja uno solo.", "Ver programas", Abrir("ms-settings:appsfeatures"));
        }

        static int Contar(string registro, string filtro, params string[] discos)
        {
            int n = 0;
            EventLogQuery q = new EventLogQuery(registro, PathType.LogName, "*[System[" + filtro + " and TimeCreated[timediff(@SystemTime) <= 1209600000]]]");
            using (EventLogReader r = new EventLogReader(q))
                for (EventRecord e; n < 500 && (e = r.ReadEvent(TimeSpan.FromSeconds(5))) != null; e.Dispose())
                {
                    string de = discos.Length > 0 && e.Properties.Count > 0 ? Convert.ToString(e.Properties[0].Value) : "";
                    if (discos.Length == 0 || Array.Exists(discos, delegate(string x) { return x != null && de.StartsWith(@"\Device\Harddisk" + x + @"\", StringComparison.OrdinalIgnoreCase); })) n++;
                }
            return n;
        }

        /// <summary>Los sucesos del sistema de las ultimas horas en cuyos datos aparece eso: cuando fue cada uno y sus datos.</summary>
        static List<KeyValuePair<DateTime, string>> Sucesos(string filtro, int horas, string datos)
        {
            List<KeyValuePair<DateTime, string>> l = new List<KeyValuePair<DateTime, string>>();
            EventLogQuery q = new EventLogQuery("System", PathType.LogName, "*[System[" + filtro + " and TimeCreated[timediff(@SystemTime) <= " + (horas * 3600000L) + "]]]");
            using (EventLogReader r = new EventLogReader(q))
                for (EventRecord e; l.Count < 500 && (e = r.ReadEvent(TimeSpan.FromSeconds(5))) != null; e.Dispose())
                {
                    string x = e.TimeCreated.HasValue ? e.ToXml() : "";
                    if (x != "" && Regex.IsMatch(x, datos, RegexOptions.IgnoreCase)) l.Add(new KeyValuePair<DateTime, string>(e.TimeCreated.Value, x));
                }
            return l;
        }

        /// <summary>Cuantas veces paso desde entonces: los sucesos del mismo minuto cuentan como uno.</summary>
        static int Veces(List<KeyValuePair<DateTime, string>> sucesos, DateTime desde)
        {
            HashSet<long> minutos = new HashSet<long>();
            foreach (KeyValuePair<DateTime, string> s in sucesos) if (s.Key >= desde) minutos.Add(s.Key.Ticks / TimeSpan.TicksPerMinute);
            return minutos.Count;
        }

        /// <summary>Errores de Vanguard (VAN) y su motivo mas comun en un portatil: que Windows no se cierre o no despierte bien.</summary>
        void Antitrampas()
        {
            List<Partida> l = Lol.Historial(1);
            // Se cayo (7023, 7024, 7031, 7034) o no llego a arrancar (7000, 7009).
            Vanguard(Sucesos("Provider[@Name='Service Control Manager'] and (EventID=7000 or EventID=7009 or EventID=7023 or EventID=7024 or EventID=7031 or EventID=7034)", 48, "<Data Name='param[12]'>vgc</Data>"), l.Count > 0 ? l[0].Fecha : DateTime.MinValue);
            Apagados(Sucesos("Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41", 14 * 24, "."));
        }

        /// <param name="jugada">Cuando empezo la ultima partida de LoL. Sin Vanguard no se puede jugar: lo que fallara antes ya se arreglo solo.</param>
        public void Vanguard(List<KeyValuePair<DateTime, string>> fallos, DateTime jugada)
        {
            int todos = Veces(fallos, DateTime.MinValue), n = Veces(fallos, jugada);
            ficha.AppendLine("Vanguard falló en 2 días: " + todos + ", y desde la última partida de LoL: " + n);
            if (n == 0) return;
            Poner(Nivel.Grave, "Vanguard falló " + Frase.N(n, "vez", "veces") + (n < todos ? " desde la última partida de League of Legends" : " en 2 días"), "Es el antitrampas de Riot. Sin él, su cliente se vuelve lento, no carga cosas y se cierra con un error VAN.");
            Pasos("Cierra el juego y el Riot Client del todo: busca su icono junto al reloj, botón derecho y Salir.",
                "Reinicia el PC desde Inicio > Encendido > Reiniciar. Apagar y encender no vale: Windows guarda el estado y el fallo vuelve.",
                "Abre el juego y mira si el error se repite.",
                "Si se repite: Configuración > Aplicaciones > " + (Win == "11" ? "Aplicaciones instaladas" : "Aplicaciones y características") + ", busca «Riot Vanguard» y desinstálalo.",
                "Reinicia otra vez y abre el juego: Vanguard se instala solo y queda nuevo.");
        }

        /// <summary>
        /// Las veces que el PC arranco sin haberse apagado bien (suceso 41), segun lo que hacia entonces: {apagarse, dormir, estar
        /// encendido} y, de todas ellas, cuantas con pantallazo azul. SleepInProgress dice a que estado iba: 6 es apagarse, con
        /// inicio rapido o sin el, y de 2 a 5 son dormir e hibernar. Los portatiles que duermen con la red en marcha lo dicen en
        /// ConnectedStandbyInProgress.
        /// </summary>
        public static int[] Cortes(List<KeyValuePair<DateTime, string>> sucesos)
        {
            int[] n = new int[4];
            HashSet<long> minutos = new HashSet<long>();
            foreach (KeyValuePair<DateTime, string> s in sucesos)
            {
                if (!minutos.Add(s.Key.Ticks / TimeSpan.TicksPerMinute)) continue;
                n[Regex.IsMatch(s.Value, "'SleepInProgress'>6<") ? 0 : Regex.IsMatch(s.Value, "'SleepInProgress'>[2-5]<|'ConnectedStandbyInProgress'>true<", RegexOptions.IgnoreCase) ? 1 : 2]++;
                if (Regex.IsMatch(s.Value, "'BugcheckCode'>[1-9]")) n[3]++;
            }
            return n;
        }

        public void Apagados(List<KeyValuePair<DateTime, string>> sucesos)
        {
            int[] n = Cortes(sucesos);
            int apagando = n[0], dormido = n[1], despierto = n[2], azul = n[3];
            ficha.AppendLine("Apagados de golpe en 14 días: " + (apagando + dormido + despierto) + " (al apagarse " + apagando + ", dormido " + dormido + ", encendido " + despierto + "; con pantallazo azul " + azul + ")");
            string[] fabricante = apagando + dormido == 0 ? null : new string[] { "Busca en Google «soporte» y el modelo de tu PC (" + Equipo() + ") para entrar en la página de su fabricante.",
                "En esa página, en Controladores y descargas, baja la BIOS más nueva. Enchufa el cargador antes de instalarla y no apagues el PC mientras lo hace.",
                "Baja también los controladores de chipset y de gestión de energía de esa misma página." };
            if (apagando > 0)
            {
                Poner(Nivel.Grave, "El PC no terminó de apagarse bien " + Frase.N(apagando, "vez", "veces") + " en 2 semanas", "Al apagarlo, Windows no llegó a cerrarse o no pudo retomar después lo que había guardado, y arrancó de cero. Eso deja a medias Windows y el antitrampas: de ahí pueden venir los errores VAN y que el cliente vaya lento. Lo primero que conviene probar es quitar el inicio rápido, con el que Windows no se cierra del todo al apagar.");
                Pasos("Abre el menú Inicio, escribe «Panel de control» y ábrelo. Entra en Hardware y sonido > Opciones de energía > «Elegir la acción de los botones de inicio/apagado».",
                    "Pulsa arriba «Cambiar la configuración no disponible actualmente», quita abajo la marca de «Activar inicio rápido (recomendado)» y pulsa «Guardar cambios». Si no aparece o ya estaba sin marcar, sigue con los demás pasos.",
                    "Mientras tanto, usa Reiniciar, o mantén pulsada la tecla Mayús (Shift) al pulsar Inicio > Encendido > Apagar: así Windows se cierra del todo.",
                    "Si vuelve a pasar, lo siguiente es la BIOS. " + fabricante[0], fabricante[1], fabricante[2]);
            }
            if (dormido > 0)
            {
                Poner(Nivel.Grave, "El PC se apagó de golpe mientras dormía " + Frase.N(dormido, "vez", "veces") + " en 2 semanas", "Se suspende y no consigue despertar, así que arranca de cero, y eso deja a medias Windows y el antitrampas (por eso salen errores VAN y el cliente va lento).");
                Pasos("Mientras no esté arreglado: apaga el PC desde Inicio > Encendido > Apagar, con la tecla Mayús (Shift) pulsada, en vez de cerrar la tapa o dejarlo solo.",
                    fabricante[0], fabricante[1], fabricante[2],
                    Win == "11" ? "Abre Configuración > Sistema > Energía y batería > Tiempos de espera de pantalla y suspensión y pon «Nunca» en suspensión mientras compruebas si deja de pasar."
                                : "Abre Configuración > Sistema > Inicio/apagado y suspensión y pon «Nunca» en suspensión mientras compruebas si deja de pasar.");
            }
            if (azul > 0) Poner(Nivel.Grave, "Windows se cayó con pantallazo azul " + Frase.N(azul, "vez", "veces") + " en 2 semanas", "Suele ser un controlador o la memoria RAM. Actualiza los controladores desde la página del fabricante y pasa el Diagnóstico de memoria de Windows.");
            else if (despierto > 1) Poner(Nivel.Aviso, "El PC se apagó de golpe encendido " + Frase.N(despierto, "vez", "veces") + " en 2 semanas", "Sin pantallazo azul suele ser la corriente, la batería, el calor o mantener pulsado el botón. Si pasa jugando, mira el cargador o la fuente.");
        }

        void Eventos()
        {
            int calor = Contar("System", "Provider[@Name='Microsoft-Windows-Kernel-Processor-Power'] and EventID=37"), video = Contar("System", "Provider[@Name='Display'] and EventID=4101"),
                hardware = Contar("System", "Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2)"), disco = Contar("System", "Provider[@Name='disk'] and (EventID=7 or EventID=11 or EventID=51 or EventID=153)", NumeroDisco(Environment.SystemDirectory[0]), NumeroDisco((Juegos.Carpeta ?? Environment.SystemDirectory)[0])),
                memoria = Contar("System", "Provider[@Name='Microsoft-Windows-Resource-Exhaustion-Detector'] and EventID=2004");
            Eventos(calor, video, hardware, disco, memoria);
        }

        public void Eventos(int calor, int video, int hardware, int disco, int memoria)
        {
            ficha.AppendLine("Últimos 14 días: procesador frenado " + calor + ", video reiniciado " + video + ", errores de hardware " + hardware + ", de disco " + disco + ", memoria agotada " + memoria);
            if (video > 0) Poner(Nivel.Grave, "El controlador de video se colgó " + Frase.N(video, "vez", "veces") + " en 2 semanas", "Eso se ve como pantalla congelada unos segundos. Reinstala el controlador desde la página del fabricante y vigila el calor.");
            if (disco > 3) Poner(Nivel.Grave, "El disco dio " + Frase.N(disco, "error", "errores") + " en 2 semanas", "Puede estar fallando o tener mal el cable. Copia tus archivos y pide que alguien lo revise.");
            if (hardware > 0) Poner(Nivel.Grave, "Windows anotó " + Frase.N(hardware, "error grave", "errores graves") + " de hardware", "Suelen venir de la RAM, del calor o de subir la velocidad del procesador. Si tienes overclock, quítalo.");
            if (memoria > 0) Poner(Nivel.Grave, "El PC se quedó sin memoria " + Frase.N(memoria, "vez", "veces") + " en 2 semanas", "El programa cierra o frena lo que sobra, pero conviene ampliar la memoria.");
            if (calor > 0 && velocidad < 85) Poner(Nivel.Aviso, "El equipo frenó el procesador " + Frase.N(calor, "vez", "veces") + " en 2 semanas", "Casi siempre es calor. " + Calor);
        }

        void Internet()
        {
            double[] r = Red.Probar();
            Internet(r, Red.Canal(), r[2] < 0 && Red.Responde());
        }

        /// <param name="r">Lo que devuelve Red.Probar.</param>
        /// <param name="mudo">Hay internet, pero esta red no deja medir: no es un problema.</param>
        public void Internet(double[] r, int canal, bool mudo)
        {
            const int PERDIDOS = 3;                                 // uno o dos sin respuesta son normales
            ficha.AppendLine("Internet: router " + (r[0] < 0 ? "sin respuesta" : r[0].ToString("0") + " ms (peor " + r[1].ToString("0") + ", perdidos " + r[5] + " de " + r[6] + ")")
                + ", fuera " + (r[2] < 0 ? "sin respuesta" : r[2].ToString("0") + " ms (peor " + r[3].ToString("0") + ", perdidos " + r[4] + " de " + r[6] + ")") + ", canal Wi-Fi " + canal);
            string remedio = canal > 0 && canal <= 14 ? "Estás en la banda de 2,4 GHz: pásate a la red de 5 GHz o usa un cable." : canal > 0 ? "Acércate al router o usa un cable." : "Cambia el cable de red o prueba otro puerto del router.";
            if (mudo) return;
            if (r[2] < 0) Poner(Nivel.Aviso, "Internet no responde", "Revisa la conexión antes de jugar.");
            else if (r[4] >= PERDIDOS) Poner(Nivel.Aviso, "Se pierden " + r[4] + " de cada " + r[6] + " paquetes de internet", "Es lo que más se nota al jugar en línea: los personajes se quedan quietos o saltan de sitio aunque los FPS estén bien. "
                + (r[5] == 0 ? "Hasta tu router no se pierde ninguno, así que el fallo está en el router o fuera de tu casa: reinícialo y, si sigue igual, llama a tu operador."
                : r[0] >= 0 && r[5] >= PERDIDOS ? "Ya se pierden entre este equipo y tu router. " + remedio
                : remedio + " Si sigue igual, reinicia el router o llama a tu operador."));        // un router que no contesta nunca no dice nada: muchos no lo hacen
            else if (r[0] > 15 || r[1] > 100) Poner(Nivel.Aviso, "La conexión con tu router tiene tirones (hasta " + r[1].ToString("0") + " ms)", remedio);
            else if (r[2] > 150 || r[3] > 400) Poner(Nivel.Aviso, "Internet va lento fuera de tu casa (" + r[2].ToString("0") + " ms)", "Mira si alguien está descargando o viendo video. Si no, es tu operador.");
            else Poner(Nivel.Bien, "Internet responde bien", r[2].ToString("0") + " ms hasta fuera" + (r[0] < 0 ? "." : " y " + r[0].ToString("0") + " ms hasta tu router."));
        }

        void Conexion()
        {
            foreach (string d in Lol.CarpetasPartidas())
            {
                string[] f = Directory.GetFiles(d, "*_netstats.csv");
                if (f.Length == 0) continue;
                List<Muestra> l = LectorPartida.Todas(f[0]);
                if (l.Count < 20) continue;
                Conexion(l);
                return;
            }
        }

        public void Conexion(List<Muestra> l)
        {
            double ping = 0;
            int perdidos = 0;
            foreach (Muestra m in l) { ping += m.Ping; perdidos += m.Perdidos; }
            ping /= l.Count;
            ficha.AppendLine("Red en la última partida: ping " + ping.ToString("0") + " ms, perdidos " + perdidos + ", " + l[0].Adaptador);
            string t = "Ping medio " + ping.ToString("0") + " ms y " + Frase.N(perdidos, "paquete perdido", "paquetes perdidos");
            if (perdidos > l.Count || ping > 180) Poner(Nivel.Aviso, "En la última partida también falló internet", t + ". Eso hace que los personajes se queden quietos aunque los FPS estén bien. " + (l[0].Adaptador.StartsWith("Wireless", StringComparison.OrdinalIgnoreCase) ? "Prueba con cable." : "Reinicia el router y mira si alguien está descargando."));
            else Poner(Nivel.Bien, "Internet no es el problema", t + " en la última partida.");
        }

        /// <summary>
        /// Todo lo que hace falta para entender el problema a distancia, en un texto que se pega en un chat.
        /// Sin nombre de usuario, de PC ni de jugador.
        /// </summary>
        public string Codigo(List<KeyValuePair<string, long>> cerradas)
        {
            StringBuilder s = new StringBuilder("=== CÓDIGO DE " + Datos.NOMBRE.ToUpperInvariant() + " " + Novedades.Version + " === " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n");
            s.Append("Informe generado por " + Datos.NOMBRE + " (github.com/" + Novedades.REPO + ") en un equipo donde " + Juegos.Nombre + " va lento. Para quien lo revise: indicar la causa más probable, los pasos que debe seguir el usuario y, si el programa puede resolverlo por su cuenta, qué conviene cambiar en la próxima versión.\n");
            s.Append("\n## Qué encontró\n");
            foreach (Hallazgo h in Lista) s.Append(h.Hecho != null ? "[arreglado] " : h.Nivel == Nivel.Grave ? "[GRAVE] " : h.Nivel == Nivel.Aviso ? "[AVISO] " : "[bien] ").Append(h.Titulo).Append(": ").Append(h.Texto).Append('\n');
            s.Append("\n## Equipo\n").Append(ficha.ToString().Replace("\r", ""));
            s.Append("De mesa: " + Ajustes.DeMesa + ". Administrador: " + Datos.EsAdmin + ". Gráficos puestos por el programa: nivel " + Config.Nivel + ". Prioridad buscada: " + Ajustes.PrioridadBuscada + "\n");
            s.Append("\n## Últimas partidas (fecha, FPS, s de carga, s de arranque)\n");
            foreach (Partida p in Historia.Jugadas(8)) s.Append(p.Fecha.ToString("MM-dd HH:mm") + "  " + p.Fps.ToString("0") + "  " + p.Carga.ToString("0") + "  " + p.Arranque.ToString("0") + "\n");
            double[] serie = Historia.Ultima();
            if (!Juegos.EsLol && serie.Length > 2) s.Append("\n## Última partida, FPS cada 10 s\n" + string.Join(" ", Array.ConvertAll(serie, delegate(double x) { return x.ToString("0"); })) + "\n");
            List<Muestra> m = Juegos.EsLol ? Lol.UltimaPartida() : new List<Muestra>();
            if (m.Count > 2)
            {
                s.Append("\n## Última partida, cada 30 s (FPS/pausa en ms/ping)\n");
                for (int i = 0; i < m.Count; i += 3)
                {
                    double fps = 9999, pausa = 0, ping = 0;                     // lo peor de cada tres muestras
                    for (int j = i; j < m.Count && j < i + 3; j++) { fps = Math.Min(fps, m[j].Fps); pausa = Math.Max(pausa, m[j].Pausa); ping = Math.Max(ping, m[j].Ping); }
                    s.Append(fps.ToString("0") + "/" + pausa.ToString("0") + "/" + ping.ToString("0") + " ");
                }
                s.Append('\n');
            }
            try { if (File.Exists(Historia.RutaMedidas)) s.Append("\n## Cómo iba el PC en la última partida\n").Append(File.ReadAllText(Historia.RutaMedidas, Encoding.UTF8).Replace("\r", "")); } catch (IOException) { }
            s.Append("\n## Cerró para jugar\n");
            foreach (KeyValuePair<string, long> c in cerradas) s.Append(c.Key + " (" + (c.Value >> 20) + " MB), ");
            s.Append("\n\n## Abierto ahora\n");
            int n = 0;
            foreach (App a in App.Lista(Foto.Tomar())) if (n++ < 25) s.Append(a.Titulo + " (" + a.Trato + ", " + (a.Memoria >> 20) + " MB" + (a.ConVentana ? ", con ventana" : "") + "), ");
            s.Append("\n\n## Lo último que anotó\n");
            try
            {
                string[] l = File.ReadAllLines(Datos.RutaRegistro, Encoding.UTF8);
                for (int i = Math.Max(0, l.Length - 60); i < l.Length; i++) s.Append(l[i]).Append('\n');
            }
            catch (IOException) { }
            s.Append("=== FIN DEL CÓDIGO ===");
            string t = s.ToString();
            foreach (string privado in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName, Environment.MachineName })
                if (privado.Length > 2) t = Regex.Replace(t, @"(?<!\w)" + Regex.Escape(privado) + @"(?!\w)", "<usuario>", RegexOptions.IgnoreCase);
            return t;
        }
    }
}