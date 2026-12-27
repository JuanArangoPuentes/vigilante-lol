using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// La sala de voz. Es una ventana aparte (VentanaWeb), con su propia carpeta: no comparte nada con el navegador de la
    /// persona, y se abre sin los permisos altos del programa. La pagina va dentro del programa y se la sirve el mismo, solo a
    /// este equipo. Por ahi se hablan: el programa le dice quien es, en que sala entra, cuando se pulsa la tecla para hablar y
    /// si hay una partida; la ventana le guarda sus ajustes y le cuenta que se cortaria si se cerrara.
    /// </summary>
    static class Sala
    {
        /// <summary>El servidor que presenta a la gente. Vacio: todavia no hay, y el apartado no se ensena.</summary>
        const string PUBLICADO = "wss://sala.panas-crew.workers.dev";
        static string servidor = !Datos.EsAdmin && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PANAS_SALA")) ? Environment.GetEnvironmentVariable("PANAS_SALA") : PUBLICADO;
        public static bool Hay { get { return servidor != ""; } }
        /// <summary>La misma direccion, para pedirle cosas.</summary>
        public static string Web { get { return "http" + servidor.Substring(2); } }

        static readonly object candado = new object();
        internal static string Azar(int bytes)
        {
            byte[] b = new byte[bytes];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        // ---------------------------------------------------------------- la ventana
        static volatile string[] cual;                                  // la sala elegida: identificador y nombre
        public static readonly string Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Datos.NOMBRE + @"\sala");

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder clase, int largo);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int como);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);

        /// <summary>La abrio este mismo programa. Tras una actualizacion el .exe de antes sigue ahi con otro final.</summary>
        static bool Nuestra(IntPtr h)
        {
            int pid; Nativo.GetWindowThreadProcessId(h, out pid);
            IntPtr p = Nativo.OpenProcess(Nativo.CONSULTAR, false, pid);
            if (p == IntPtr.Zero) return false;
            try { StringBuilder b = new StringBuilder(1024); int n = b.Capacity; return Nativo.QueryFullProcessImageName(p, 0, b, ref n) && b.ToString().StartsWith(Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase); }
            finally { Nativo.CloseHandle(p); }
        }
        /// <summary>Su ventana, o cero. Si es de Edge tiene que verse (minimizada cuenta); la propia puede estar escondida. El titulo solo no basta.</summary>
        static IntPtr Ventana(string titulo, bool deEdge)
        {
            for (IntPtr h = IntPtr.Zero; (h = Nativo.FindWindowEx(IntPtr.Zero, h, deEdge ? "Chrome_WidgetWin_1" : null, titulo)) != IntPtr.Zero; ) if (deEdge ? Nativo.IsWindowVisible(h) : Propia(h) && Nuestra(h)) return h;
            return IntPtr.Zero;
        }
        static IntPtr Ventana(string titulo) { IntPtr h = Ventana(titulo, false); return h != IntPtr.Zero ? h : Ventana(titulo, true); }
        static readonly string[] TITULOS = { VentanaWeb.SALA, VentanaWeb.MUSICA, VentanaWeb.PANEL };
        static bool Alguna(bool deEdge) { return Array.Exists(TITULOS, delegate(string t) { return Ventana(t, deEdge) != IntPtr.Zero; }); }

        static int hora = -99999;
        static volatile bool propia, deEdge;
        static void Mirar() { if (unchecked((uint)(Environment.TickCount - hora)) > 2000) { hora = Environment.TickCount; propia = Alguna(false); deEdge = Alguna(true); } }
        /// <summary>Hay una sala abierta, a la vista o escondida.</summary>
        public static bool Abierta { get { if (!Hay) return false; if (ventana != null) return true; Mirar(); return propia || deEdge; } }
        /// <summary>Y su ventana es de Edge, porque a este equipo le falta el navegador integrado: mientras tanto Edge ni se cierra ni se frena.</summary>
        public static bool EnEdge { get { if (!Hay) return false; Mirar(); return deEdge; } }

        public static string Edge
        {
            get
            {
                foreach (RegistryKey raiz in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
                    using (RegistryKey k = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"))
                    {
                        string f = k == null ? null : k.GetValue("") as string;
                        if (f != null && File.Exists(f)) return f;
                    }
                return null;
            }
        }

        /// <summary>
        /// Lo justo para una llamada: nada de extensiones, sincronizar ni traducir. Y que al esconder la ventana la pagina no pase a un
        /// segundo plano: con el procesador lleno, por un juego, la voz y la musica se cortaban hasta tres segundos al cerrarla. Lo
        /// ultimo deja mandar a los audifonos elegidos lo que suena en el reproductor de YouTube, que es de otra pagina (sala.js).
        /// Que no crezca mucho: con permisos altos Windows no admite ordenes de mas de 1.024 letras, y la mitad las pone el navegador.
        /// </summary>
        public const string LIGERO = " --no-first-run --no-default-browser-check --disable-extensions --disable-sync --autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding"
            + " --disable-features=Translate,msEdgeSidebarV2,msUndersideButton,msEdgeShoppingAssistant,SpareRendererForSitePerProcess --enable-features=PreferredAudioOutputDevices";

        /// <summary>Cuando se abrio la ultima ventana: la de la sala o la musica, y la del administrador.</summary>
        static readonly int[] lanzada = { Environment.TickCount - 60000, Environment.TickCount - 60000 };
        const uint TARDA = 12000, PACIENCIA = 30000;                    // lo que puede tardar en verse la ventana; y ya abierta, la pagina en hablar con el programa
        static uint Hace(bool esPanel) { return unchecked((uint)(Environment.TickCount - lanzada[esPanel ? 1 : 0])); }

        /// <summary>Abre una ventana, o trae la que ya hay. Puede tardar unos segundos: nunca desde el hilo de la ventana. Devuelve por que no, o null.</summary>
        /// <param name="que">"" la sala; "#musica", solo la musica, sin entrar ni usar el microfono; "#admin", el panel del administrador.</param>
        /// <param name="sala">En cual se entra.</param>
        public static string Abrir(string que, string[] sala)
        {
            bool esPanel = que == "#admin";
            if (sala != null)
            {
                bool otra = cual != null && cual[0] != sala[0];
                cual = sala;
                if (otra && enSala) Decir(ventana, "{\"t\":\"sala\"}");          // la que esta abierta se cambia a esta
            }
            IntPtr h = Ventana(esPanel ? VentanaWeb.PANEL : VentanaWeb.SALA);
            bool enLaSala = que == "#musica" && h != IntPtr.Zero;                              // alli tambien esta la musica: se le pide que la ensene
            if (enLaSala && enSala) Decir(ventana, "{\"t\":\"musica\"}");
            if (h == IntPtr.Zero && que == "#musica") h = Ventana(VentanaWeb.MUSICA);
            if (h != IntPtr.Zero && (enLaSala || (esPanel ? panel : ventana) != null || Hace(esPanel) < PACIENCIA)) { Traer(h); return null; }
            if (h != IntPtr.Zero)
            {
                // La abrio el programa antes de cerrarse o de actualizarse, y ya no puede hablar con el: se cambia por otra.
                Irse(h);
                for (int i = 0; i < 50 && IsWindow(h); i++) Thread.Sleep(100);
                if (IsWindow(h)) return "Hay una ventana de la sala que no se cierra. Hay que cerrarla y probar otra vez.";
            }
            else if (Hace(esPanel) < TARDA) return null;                   // ya se esta abriendo
            if (Integrado.Motor == null && Edge == null) return "La sala necesita Microsoft Edge y no aparece en este equipo.";
            Servir();
            long ahora = DateTime.UtcNow.ToFileTimeUtc();
            Lanzar(Direccion + que);
            hora = -99999; lanzada[esPanel ? 1 : 0] = Environment.TickCount;
            Hilo("sala: que se abra", delegate { DarTurno(ahora, esPanel); });
            return null;
        }
        /// <summary>Por un acceso directo y a traves del Explorador: asi la ventana corre como el usuario, sin permisos de administrador. Las pruebas la abren ellas.</summary>
        internal static Action<string> Lanzar = delegate(string url)
        {
            string lnk = Path.Combine(Datos.Carpeta, "sala.lnk");
            Instalacion.Acceso(lnk, Assembly.GetExecutingAssembly().Location, ORDEN + " \"" + url + "\"");
            using (Process p = Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + lnk + "\"")) try { p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch (Exception) { }
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(8000); try { File.Delete(lnk); } catch (Exception) { } });
        };

        /// <summary>
        /// Con el procesador lleno por un juego, a Windows se le van mas de diez segundos solo en arrancar la ventana, antes de que
        /// ella pueda hacer nada: en cuanto aparece se le da turno. El que lleva luego lo decide ella.
        /// </summary>
        static void DarTurno(long desde, bool esPanel)
        {
            string nombre = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location); HashSet<int> ya = new HashSet<int>();
            using (Process yo = Process.GetCurrentProcess()) ya.Add(yo.Id);
            NetworkStream era = esPanel ? panel : ventana, va;              // la que se acaba de cerrar puede no haberse ido del todo
            for (int i = 0; i < 120 && ((va = esPanel ? panel : ventana) == null || va == era); i++, Thread.Sleep(100))
                foreach (Proc p in Foto.Tomar()) if (p.Creado >= desde && p.Nombre == nombre && ya.Add(p.Pid)) VentanaWeb.Turno(p.Pid, true);
        }

        /// <summary>Con esto delante, el mismo .exe es solo la ventana: no pide permisos ni vigila nada.</summary>
        public const string ORDEN = "--sala";
        static bool Propia(IntPtr h) { StringBuilder c = new StringBuilder(64); return GetClassName(h, c, 64) > 0 && c.ToString().StartsWith("WindowsForms", StringComparison.Ordinal); }
        static void Traer(IntPtr h)
        {
            if (!Propia(h)) { if (IsIconic(h)) ShowWindow(h, 9); SetForegroundWindow(h); return; }
            int pid;
            Nativo.GetWindowThreadProcessId(h, out pid); Nativo.AllowSetForegroundWindow(pid);
            Nativo.PostMessage(h, VentanaWeb.AVISO, new IntPtr(VentanaWeb.VERSE), IntPtr.Zero);
        }
        static void Irse(IntPtr h) { if (Propia(h)) Nativo.PostMessage(h, VentanaWeb.AVISO, new IntPtr(VentanaWeb.IRSE), IntPtr.Zero); else Nativo.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }

        static volatile string viva = "";
        /// <summary>Lo que sigue en marcha aunque su ventana este escondida: «sala», «musica» o nada.</summary>
        public static string Viva { get { return viva; } }
        /// <summary>El nombre de la sala en la que se esta.</summary>
        public static string Nombre { get { string[] c = cual; return c == null ? "" : c[1]; } }
        /// <summary>Ha cambiado Viva, o (con true) se acaba de esconder la ventana. No llega en el hilo de la ventana del programa.</summary>
        public static event Action<bool> Cambio;
        static void Avisar(bool escondida) { Action<bool> c = Cambio; if (c != null) c(escondida); }
        static void Vive(string que) { if (viva == que) return; viva = que; Avisar(false); }

        static volatile string donde = "";
        /// <summary>En que sala se esta hablando ahora, o nada: lo dice su ventana. Va en cada señal: asi los demas ven quien hay antes de entrar.</summary>
        public static string Donde { get { return donde; } }
        /// <summary>Se acaba de entrar o de salir: se cuenta enseguida, sin esperar a la siguiente señal.</summary>
        static void Dentro(string sala) { if (sala == "") Paso.Cerrar(); if (donde == sala) return; donde = sala; Cuenta.Pronto(); }
        /// <summary>El servidor ya no deja pasar mas por hoy (Paso.cs), o vuelve a dejar. La ventana dice que pasa.</summary>
        internal static void SinPaso(bool si) { NetworkStream s = ventana; if (s != null) Decir(s, "{\"t\":\"sinpaso\",\"si\":" + (si ? "true" : "false") + "}"); }
        /// <summary>Se ha elegido otro color en Ajustes: las ventanas abiertas lo toman al momento.</summary>
        public static void Color() { foreach (NetworkStream s in new NetworkStream[] { ventana, panel }) if (s != null) Decir(s, "{\"t\":\"color\",\"color\":" + Comillas(Tema.ColorWeb) + "}"); }
        /// <summary>Se ha salido de la cuenta, o ya no vale: sus ventanas se cierran.</summary>
        public static void Cerrar() { Salir(); NetworkStream s = panel; if (s != null) Decir(s, "{\"t\":\"cierra\"}"); cual = null; }
        /// <summary>Se sale de la sala, o se para la musica: su ventana se cierra, este a la vista o no.</summary>
        public static void Salir() { NetworkStream s = ventana; if (s != null) Decir(s, "{\"t\":\"cierra\"}"); }
        /// <summary>El programa se cierra del todo, y con el sus ventanas. Se espera un poco a que salgan bien de la sala: si no, los demas las verian un rato colgadas.</summary>
        public static void Terminar()
        {
            if (!Hay || !Abierta) return;
            foreach (string t in TITULOS) { IntPtr h = Ventana(t); if (h != IntPtr.Zero) Irse(h); }
            for (int i = 0; i < 20 && Alguna(false); i++) Thread.Sleep(100);
        }

        // ---------------------------------------------------------------- servir la pagina, solo a este equipo
        const int PUERTO = 47815;                                       // siempre el mismo: con otro, Edge volveria a pedir permiso para el microfono
        static TcpListener oido;
        static int puerto;
        static readonly string ficha = Azar(16);                        // cambia cada vez que se abre el programa; sin ella no se contesta a nadie
        static string Origen { get { return "http://127.0.0.1:" + puerto; } }
        public static string Direccion { get { return Origen + "/" + ficha + "/"; } }

        public static void Servir()
        {
            lock (candado)
            {
                if (oido != null) return;
                for (int p = PUERTO; oido == null; p++)
                    try { TcpListener t = new TcpListener(IPAddress.Loopback, p); t.ExclusiveAddressUse = true; t.Start(); puerto = p; oido = t; }
                    catch (SocketException) { if (p > PUERTO + 10) throw; }
            }
            Hilo("sala", delegate { while (true) { TcpClient c; try { c = oido.AcceptTcpClient(); } catch (Exception) { Thread.Sleep(100); continue; } Hilo("sala: una conexión", delegate { using (c) try { Atender(c); } catch (Exception) { } }); } });
            Hilo("sala: la tecla", Vigilar);
        }
        /// <summary>Casi siempre duermen. Pero si un juego llena el procesador, ni la pagina ni la tecla de hablar pueden esperar turno.</summary>
        internal static void Hilo(string nombre, ThreadStart que) { Thread h = new Thread(que); h.IsBackground = true; h.Name = nombre; h.Priority = ThreadPriority.Highest; h.Start(); }

        /// <summary>Lo primero que dice quien llama, o quien contesta, hasta la linea en blanco. O null, si se calla antes o no acaba nunca.</summary>
        internal static string Cabecera(Stream s)
        {
            StringBuilder b = new StringBuilder();
            for (int x; !(b.Length > 3 && b[b.Length - 1] == '\n' && b[b.Length - 2] == '\r' && b[b.Length - 3] == '\n'); b.Append((char)x)) if (b.Length > 8192 || (x = s.ReadByte()) < 0) return null;
            return b.ToString();
        }
        /// <summary>Lo que un WebSocket tiene que contestar a esa clave.</summary>
        internal static string Acepta(string clave) { using (SHA1 h = SHA1.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.ASCII.GetBytes(clave + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"))); }
        internal static string Campo(string cabecera, string nombre)
        {
            Match m = Regex.Match(cabecera, "^" + nombre + ":[ \t]*([^\r\n]*?)[ \t]*\r$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }

        static void Atender(TcpClient c)
        {
            c.NoDelay = true; c.ReceiveTimeout = c.SendTimeout = 5000;
            NetworkStream s = c.GetStream();
            string cab = Cabecera(s);
            if (cab == null) return;
            Match m = Regex.Match(cab, @"^GET /([0-9a-f]{32})/([a-z]*(?:\.[a-z]{2,4})?) HTTP/1\.1\r\n");
            // El nombre del equipo tambien se mira: que ninguna web pueda llegar aqui haciendose pasar por este equipo.
            if (!m.Success || m.Groups[1].Value != ficha || Campo(cab, "Host") != "127.0.0.1:" + puerto) { Responder(s, "404 Not Found", "text/plain", new byte[0]); return; }
            string f = m.Groups[2].Value;
            if (f == "programa" || f == "musica" || f == "panel")
            {
                if (Campo(cab, "Origin") != Origen || Campo(cab, "Sec-WebSocket-Key") == "") { Responder(s, "403 Forbidden", "text/plain", new byte[0]); return; }
                Hablar(c, s, Campo(cab, "Sec-WebSocket-Key"), f);
                return;
            }
            if (f == "") f = "index.html";
            string tipo = f.EndsWith(".html") ? "text/html; charset=utf-8" : f.EndsWith(".css") ? "text/css; charset=utf-8" : f.EndsWith(".js") ? "text/javascript; charset=utf-8" : "image/jpeg";
            using (Stream r = Assembly.GetExecutingAssembly().GetManifestResourceStream(f == "logo.jpg" ? f : "sala/" + f))
            {
                if (r == null) { Responder(s, "404 Not Found", "text/plain", new byte[0]); return; }
                byte[] d = new byte[r.Length];
                for (int n = 0, k; n < d.Length && (k = r.Read(d, n, d.Length - n)) > 0; ) n += k;
                // La pagina solo puede hablar con el servidor de la sala, y con ningun otro sitio.
                if (f == "index.html") d = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(d).Replace("wss://*.workers.dev", servidor).Replace("https://*.workers.dev", Web));
                Responder(s, "200 OK", tipo, d);
            }
        }

        static void Responder(NetworkStream s, string que, string tipo, byte[] d)
        {
            byte[] c = Encoding.ASCII.GetBytes("HTTP/1.1 " + que + "\r\nContent-Type: " + tipo + "\r\nContent-Length: " + d.Length + "\r\nConnection: close\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\n"
                + "Cross-Origin-Resource-Policy: same-origin\r\nReferrer-Policy: no-referrer\r\n\r\n");
            s.Write(c, 0, c.Length); s.Write(d, 0, d.Length);
        }

        // ---------------------------------------------------------------- hablar con la ventana
        static volatile NetworkStream ventana, panel;                   // la de la sala o la musica, y la del administrador
        static volatile bool enSala;
        static volatile int tecla;
        static volatile bool jugando;
        static readonly ManualResetEvent abierta = new ManualResetEvent(false);

        static string Comillas(string t)
        {
            StringBuilder s = new StringBuilder("\"");
            foreach (char c in t) if (c == '"' || c == '\\') s.Append('\\').Append(c); else if (c < 32) s.AppendFormat("\\u{0:x4}", (int)c); else s.Append(c);
            return s.Append('"').ToString();
        }

        static void Decir(NetworkStream s, string t) { Decir(s, Encoding.UTF8.GetBytes(t), 0x81); }
        /// <param name="como">0x81 texto, 0x82 sonido.</param>
        static void Decir(NetworkStream s, byte[] d, byte como)
        {
            byte[] b = new byte[d.Length + 10];
            int n = 2;
            b[0] = como;
            if (d.Length < 126) b[1] = (byte)d.Length;
            else if (d.Length < 65536) { b[1] = 126; b[2] = (byte)(d.Length >> 8); b[3] = (byte)d.Length; n = 4; }
            else { b[1] = 127; for (int i = 0; i < 4; i++) b[6 + i] = (byte)(d.Length >> (24 - 8 * i)); n = 10; }
            Buffer.BlockCopy(d, 0, b, n, d.Length);
            try { lock (s) s.Write(b, 0, n + d.Length); } catch (Exception) { }          // se ha cerrado: se vera al leer
        }

        static bool Leer(NetworkStream s, byte[] b, int n)
        {
            for (int i = 0, k; i < n; i += k) if ((k = s.Read(b, i, n - i)) <= 0) return false;
            return true;
        }

        /// <param name="que">«programa», la sala; «musica», solo la musica; «panel», la del administrador.</param>
        static void Hablar(TcpClient c, NetworkStream s, string clave, string que)
        {
            byte[] r = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + Acepta(clave) + "\r\n\r\n");
            s.Write(r, 0, r.Length);
            c.ReceiveTimeout = 0;
            bool esPanel = que == "panel";
            NetworkStream otra = esPanel ? panel : ventana;
            string[] q = cual;
            if (!esPanel) { jugando = Reglas.EnPartida; tecla = 0; Teclas.Poner("", null, null); }
            Decir(s, "{\"t\":\"hola\",\"usuario\":" + Comillas(Cuenta.Nombre) + ",\"codigo\":" + Comillas(Cuenta.Codigo) + ",\"admin\":" + (Cuenta.Admin ? "true" : "false") + ",\"sesion\":" + Comillas(Cuenta.Sesion)
                + ",\"sala\":" + (q == null ? "null" : "{\"id\":" + Comillas(q[0]) + ",\"nombre\":" + Comillas(q[1]) + "}") + ",\"servidor\":" + Comillas(servidor)
                + ",\"juego\":" + (Reglas.EnPartida ? "true" : "false") + ",\"ajustes\":" + Comillas(Datos.Texto(AJUSTES, "")) + ",\"color\":" + Comillas(Tema.ColorWeb)
                + ",\"paso\":" + (que == "programa" ? Paso.Para : "null") + "}");
            Decir(s, "{\"t\":\"listas\",\"listas\":" + Listas + "}");
            if (esPanel) panel = s; else { ventana = s; enSala = que == "programa"; abierta.Set(); }
            lanzada[esPanel ? 1 : 0] = Environment.TickCount - 60000;           // ya se abrio: si la cierran, se puede abrir otra enseguida
            if (otra != null) { Decir(otra, "{\"t\":\"otra\"}"); try { otra.Close(); } catch (Exception) { } }
            try
            {
                byte[] p = new byte[8];
                MemoryStream junto = new MemoryStream();                // Edge manda a trozos los mensajes largos, como las listas
                while (Leer(s, p, 2))
                {
                    int n = p[1] & 127, tipo = p[0] & 15;
                    bool fin = (p[0] & 128) != 0;
                    if ((p[1] & 128) == 0) break;
                    if (n == 126) { if (!Leer(s, p, 2)) break; n = p[0] << 8 | p[1]; }
                    else if (n == 127) { if (!Leer(s, p, 8) || (p[0] | p[1] | p[2] | p[3] | p[4]) != 0) break; n = p[5] << 16 | p[6] << 8 | p[7]; if (n > MUCHO) break; }
                    byte[] k = new byte[4], d = new byte[n];
                    if (!Leer(s, k, 4) || !Leer(s, d, n) || tipo == 8) break;
                    if (tipo > 2) continue;                             // avisos del propio WebSocket
                    for (int i = 0; i < n; i++) d[i] ^= k[i & 3];
                    if (tipo != 0) junto.SetLength(0);
                    junto.Write(d, 0, n);
                    if (junto.Length > MUCHO) break;
                    if (!fin) continue;
                    if (!esPanel) try { Oir(Encoding.UTF8.GetString(junto.ToArray())); } catch (Exception e) { Datos.Anotar("No se pudo hacer lo que pedía la ventana de la sala: " + e.Message); }
                    junto.SetLength(0);
                }
            }
            catch (Exception) { }                                       // la ventana se ha cerrado
            if (panel == s) { panel = null; hora = -99999; }
            if (ventana == s) { ventana = null; enSala = false; Dentro(""); Vive(""); tecla = 0; abierta.Reset(); hora = -99999; Teclas.Poner("", null, null); Sonido.Callar(); lock (suenan) suenan.Clear(); }
        }

        const int MUCHO = 1 << 20;                                       // 500 canciones por lista caben de sobra
        static readonly string rutaListas = Path.Combine(Datos.Carpeta, "listas " + Instalacion.Usuario + ".txt");
        /// <summary>Las listas de canciones, tal como las manda la ventana.</summary>
        public static string Listas
        {
            get
            {
                try { string l = File.Exists(rutaListas) ? File.ReadAllText(rutaListas, Encoding.UTF8).Trim() : ""; return l.StartsWith("[") && l.EndsWith("]") ? l : "[]"; }
                catch (IOException) { return "[]"; }
            }
        }
        static void GuardarListas(string l) { Datos.Escribir(rutaListas, new List<string>(new string[] { l })); }
        static bool SonListas(string l) { return l.StartsWith("[") && l.EndsWith("]") && l.IndexOfAny(new char[] { '\r', '\n' }) < 0; }
        static string Apartadas(string codigo) { return Regex.IsMatch(codigo, "^[A-Z0-9-]{4,20}$") ? Path.Combine(Datos.Carpeta, "listas de la cuenta " + codigo + ".txt") : null; }
        /// <summary>Se sale de una cuenta sin haber podido subir sus listas: se guardan aparte, para cuando vuelva a entrar en este equipo.</summary>
        /// <param name="marca">Lo ultimo que se supo de las que tiene el servidor.</param>
        public static void Apartar(string codigo, long marca)
        {
            string f = Apartadas(codigo), l = Listas;
            if (f == null || l == "[]") return;
            try { Datos.Escribir(f, new List<string>(new string[] { marca.ToString(CultureInfo.InvariantCulture), l })); }
            catch (Exception e) { Datos.Anotar("No se pudieron guardar las listas de canciones: " + e.Message); }
        }
        /// <summary>Si se apartaron las de esa cuenta, vuelven a su sitio. Devuelve su marca, o -1 si no habia.</summary>
        public static long Recuperar(string codigo)
        {
            string f = Apartadas(codigo);
            if (f == null || !File.Exists(f)) return -1;
            try
            {
                string[] t = File.ReadAllLines(f, Encoding.UTF8);
                long n = -1;
                if (t.Length == 2 && SonListas(t[1]) && long.TryParse(t[0], NumberStyles.None, CultureInfo.InvariantCulture, out n)) GuardarListas(t[1]); else n = -1;
                File.Delete(f);
                return n;
            }
            catch (Exception e) { Datos.Anotar("No se pudieron recuperar las listas de canciones: " + e.Message); return -1; }
        }
        /// <summary>Las que tenia la cuenta en el servidor. Con null se quitan de este equipo.</summary>
        public static void PonerListas(string l)
        {
            try { if (l == null) File.Delete(rutaListas); else if (SonListas(l)) GuardarListas(l); }
            catch (Exception e) { Datos.Anotar("No se pudieron guardar las listas de canciones: " + e.Message); return; }
            NetworkStream s = ventana;
            if (s != null) Decir(s, "{\"t\":\"listas\",\"listas\":" + Listas + "}");
        }

        static readonly string AJUSTES = "sala ajustes " + Instalacion.Usuario;          // cada usuario de Windows, los suyos
        static void Oir(string t)
        {
            const string PONE = "{\"t\":\"ajustes\",\"ajustes\":", LISTAS = "{\"t\":\"listas\",\"listas\":";
            Match m = Regex.Match(t, "^\\{\"t\":\"vive\",\"que\":\"(sala|musica|)\"\\}$");
            if (m.Success) { Vive(m.Groups[1].Value); return; }
            if (t == "{\"t\":\"oculta\"}") { Avisar(true); return; }
            m = Regex.Match(t, "^\\{\"t\":\"(tecla|capta|suenan)\",\"(?:vk|pid)\":(\\d{1,9})\\}$");
            if (m.Success)
            {
                int n = int.Parse(m.Groups[2].Value);
                NetworkStream s = ventana;
                if (m.Groups[1].Value == "tecla") tecla = n > 0 && n < 255 ? n : 0;
                else if (s != null) ThreadPool.QueueUserWorkItem(delegate { if (m.Groups[1].Value == "suenan") Decir(s, LosQueSuenan(n)); else Captar(s, n); });
                return;
            }
            m = Regex.Match(t, "^\\{\"t\":\"teclas\",\"l\":\"((?:[1-9]:\\d{1,5}:\\d{1,3}(?:,(?=[1-9])|(?=\")))*)\"\\}$");
            if (m.Success)
            {
                NetworkStream s = ventana;
                if (s != null) Teclas.Poner(m.Groups[1].Value, delegate(int n) { Decir(s, "{\"t\":\"mando\",\"n\":" + n + "}"); }, delegate(string no) { Decir(s, "{\"t\":\"cogidas\",\"l\":\"" + no + "\"}"); });
                return;
            }
            m = Regex.Match(t, "^\\{\"t\":\"dentro\",\"sala\":\"([0-9a-f]{0,64})\"\\}$");
            if (m.Success) { if (enSala) Dentro(m.Groups[1].Value); return; }
            m = Regex.Match(t, "^\\{\"t\":\"paso\",\"sala\":\"([0-9a-f]{24})\",\"id\":\"([0-9a-f-]{36})\",\"clave\":\"([0-9a-f-]{36})\"\\}$");
            if (m.Success) { if (enSala) Paso.Abrir(servidor, m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value); return; }
            m = Regex.Match(t, "^\\{\"t\":\"camino\",\"va\":(true|false),\"aqui\":\"([a-z ]{0,40})\",\"alli\":\"([a-z ]{0,40})\"\\}$");
            if (m.Success)
            {
                // Para poder saber que paso: que caminos hay, nunca las direcciones ni con quien.
                Datos.Anotar(m.Groups[1].Value == "true" ? "Sala: la conexión con otra persona va por el servidor, porque directamente no se puede."
                    : "Sala: no se consigue conectar con otra persona. Caminos de este equipo: " + Caminos(m.Groups[2].Value) + ". Del otro: " + Caminos(m.Groups[3].Value) + ".");
                return;
            }
            m = Regex.Match(t, "^\\{\"t\":\"pide\",\"n\":(\\d{1,9}),\"a\":\"([\\w/-]{1,60})\",\"con\":\"([A-Za-z0-9+/=]{0,8000})\"\\}$");
            if (m.Success)
            {
                NetworkStream s = ventana;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    int codigo = 0; string d = "";
                    try { d = Recado.Traer(m.Groups[2].Value, m.Groups[3].Length == 0 ? null : Convert.FromBase64String(m.Groups[3].Value), out codigo); }
                    catch (Exception e) { codigo = 0; Datos.Anotar("No se pudo preguntar por una canción: " + e.Message); }
                    if (s != null) Decir(s, "{\"t\":\"pedido\",\"n\":" + m.Groups[1].Value + ",\"c\":" + codigo + ",\"d\":" + Comillas(d) + "}");
                });
                return;
            }
            if (t.IndexOfAny(new char[] { '\r', '\n' }) >= 0) return;
            if (t.StartsWith(PONE, StringComparison.Ordinal) && t.Length < 16000) Datos.Poner(AJUSTES, t.Substring(PONE.Length, t.Length - PONE.Length - 1));
            else if (t.StartsWith(LISTAS + "[", StringComparison.Ordinal) && t.EndsWith("]}"))
            {
                GuardarListas(t.Substring(LISTAS.Length, t.Length - LISTAS.Length - 1));
                Cuenta.ListasCambiadas();
            }
        }

        /// <summary>Los nombres que les da el navegador, en palabras.</summary>
        static string Caminos(string l)
        {
            string r = "";
            foreach (string[] c in new string[][] { new string[] { "host", "su propia red" }, new string[] { "srflx", "internet" }, new string[] { "relay", "el servidor" } }) if ((" " + l + " ").Contains(" " + c[0] + " ")) r += (r == "" ? "" : ", ") + c[1];
            return r == "" ? "ninguno" : r;
        }

        // ---------------------------------------------------------------- musica en otro programa
        static readonly HashSet<string> suenan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void Suena(string ruta) { if (ruta != null) lock (suenan) suenan.Add(ruta); }
        /// <summary>
        /// Su sonido se comparte con la sala: al abrir el juego no se cierra ni se frena, que lo cortaria. Dura lo que dure abierta
        /// la ventana de la sala.
        /// </summary>
        public static bool PoneMusica(string ruta) { if (ruta == null) return false; lock (suenan) return suenan.Contains(ruta); }

        /// <summary>Los programas que estan sonando ahora, menos esta misma ventana.</summary>
        /// <param name="suyo">El proceso del navegador integrado, que lo sabe la ventana. Si es de Edge, cero.</param>
        static string LosQueSuenan(int suyo)
        {
            int yo = suyo;
            if (yo == 0) Nativo.GetWindowThreadProcessId(Ventana(VentanaWeb.SALA), out yo);
            StringBuilder s = new StringBuilder();
            try
            {
                foreach (Proc p in Sonido.Suenan(yo))
                {
                    Programa g = Inventario.De(p.Ruta);
                    string n = g != null ? g.Nombre : Reglas.Ficha(p.Ruta)[1];
                    s.Append(s.Length > 0 ? "," : "").Append("{\"pid\":" + p.Pid + ",\"nombre\":" + Comillas(n.Length > 2 ? n : p.Nombre) + "}");
                }
            }
            catch (Exception e) { Datos.Anotar("No se pudo saber qué programas suenan: " + e.Message); }
            return "{\"t\":\"suenan\",\"l\":[" + s + "]}";
        }

        /// <summary>Le va pasando a la ventana el sonido de un programa. Con 0, deja de hacerlo.</summary>
        static void Captar(NetworkStream s, int pid)
        {
            if (pid == 0) { Sonido.Callar(); return; }
            Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Pid == pid; });
            string mal = p == null || Reglas.EsDeRiot(p) ? "Ese programa ya no está abierto." : Sonido.Captar(pid, delegate(byte[] d) { if (ventana == s) Decir(s, d, 0x82); });
            if (mal == null) Suena(p.Ruta); else Decir(s, "{\"t\":\"nocapta\",\"por\":" + Comillas(mal) + "}");
        }

        /// <summary>
        /// Solo con la sala abierta. Mira una unica tecla, la que la persona eligio para hablar, y nada mas del teclado: ni
        /// la guarda ni se la quita al juego. Es una pregunta a Windows; al juego no se le toca.
        /// </summary>
        static void Vigilar()
        {
            bool antes = false;
            while (true)
            {
                abierta.WaitOne();
                NetworkStream s = ventana;
                int vk = tecla;
                bool ahora = vk != 0 && (GetAsyncKeyState(vk) & 0x8000) != 0;
                if (s != null && ahora != antes) Decir(s, "{\"t\":\"tecla\",\"si\":" + (ahora ? "true" : "false") + "}");
                antes = ahora;
                if (s != null && jugando != Reglas.EnPartida) { jugando = !jugando; Decir(s, "{\"t\":\"juego\",\"si\":" + (jugando ? "true" : "false") + "}"); }
                Thread.Sleep(vk != 0 ? 12 : 400);
            }
        }
    }
}
