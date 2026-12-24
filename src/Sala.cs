using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// La sala de voz. Es una ventana de Edge, que ya viene con Windows, sin barra ni pestañas y con su propia carpeta: no
    /// comparte nada con el navegador de la persona, y se abre sin los permisos altos del programa. La pagina va dentro del
    /// programa y se la sirve el mismo, solo a este equipo. Por ahi se hablan: el programa le dice quien es el usuario,
    /// cuando se pulsa la tecla para hablar y si hay una partida; la ventana le guarda sus ajustes.
    /// </summary>
    static class Sala
    {
        /// <summary>El servidor que presenta a la gente. Vacio: todavia no hay, y el apartado no se ensena.</summary>
        const string PUBLICADO = "";
        static readonly string servidor = !Datos.EsAdmin && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PANAS_SALA")) ? Environment.GetEnvironmentVariable("PANAS_SALA") : PUBLICADO;
        public static bool Hay { get { return servidor != ""; } }

        // ---------------------------------------------------------------- usuario
        const string LETRAS = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";            // sin I, L, O ni U, que se confunden
        static readonly object candado = new object();

        public static string Usuario { get { return Datos.Texto("sala usuario", ""); } }
        public static string Clave { get { return Datos.Texto("sala clave", ""); } }

        /// <summary>Se crea una vez y no sale de este equipo mas que para que el servidor compruebe el codigo.</summary>
        static string Secreto
        {
            get
            {
                lock (candado)
                {
                    string s = Datos.Texto("sala secreto", "");
                    if (Regex.IsMatch(s, "^[0-9a-f]{32}$")) return s;
                    Datos.Poner("sala secreto", s = Azar(16));
                    return s;
                }
            }
        }

        /// <summary>
        /// El codigo unico de este usuario: dos personas pueden llamarse igual, pero no tener el mismo. Sale del secreto,
        /// asi que nadie puede usar el de otro. Es la misma cuenta que hace el servidor (logica.js).
        /// </summary>
        public static string Codigo { get { return CodigoDe(Secreto); } }
        public static string CodigoDe(string secreto)
        {
            byte[] b;
            using (SHA256 h = SHA256.Create()) b = h.ComputeHash(Encoding.UTF8.GetBytes("panas-usuario:" + secreto));
            ulong n = 0;
            for (int i = 0; i < 5; i++) n = n << 8 | b[i];
            char[] c = new char[8];
            for (int i = 7; i >= 0; i--) { c[i] = LETRAS[(int)(n & 31)]; n >>= 5; }
            return new string(c, 0, 4) + "-" + new string(c, 4, 4);
        }

        static string Azar(int bytes)
        {
            byte[] b = new byte[bytes];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        }

        static readonly string[] palabras = ("barco bosque cobre dado disco duende faro fuego gato globo grillo hielo hongo isla jade lago lanza leon lobo luna mago mapa mono nube oro oso pala panda pato perla piedra pino pirata plata pluma "
            + "puma queso radio rana rayo reloj rey roca sable sapo selva sol sombra tambor tigre torre trueno tucan vapor viento volcan zorro abeja ancla arena arpa bala burro cable").Split(' ');

        /// <summary>Una clave que se puede decir en voz alta y que nadie va a acertar.</summary>
        public static string Inventar()
        {
            byte[] b = new byte[16];
            using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            string s = "";
            for (int i = 0; i < 3; i++) s += palabras[BitConverter.ToUInt32(b, i * 4) % palabras.Length] + "-";
            return s + (BitConverter.ToUInt32(b, 12) % 9000 + 1000);
        }

        // ---------------------------------------------------------------- la ventana
        const string TITULO = "Sala de Panas crew", MUSICA = "Música de Panas crew";          // los mismos que pone la pagina
        public static readonly string Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Datos.NOMBRE + @"\sala");

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int como);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        /// <summary>Su ventana, o cero. Tiene que ser de Edge y verse (minimizada cuenta): el titulo solo no basta.</summary>
        static IntPtr Ventana(string titulo)
        {
            for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "Chrome_WidgetWin_1", titulo)) != IntPtr.Zero; ) if (IsWindowVisible(h)) return h;
            return IntPtr.Zero;
        }

        static int hora = -99999;
        static volatile bool vista;
        /// <summary>Hay una sala abierta. Su ventana es de Edge, asi que mientras tanto Edge ni se cierra ni se frena.</summary>
        public static bool Abierta
        {
            get
            {
                if (!Hay) return false;
                if (ventana != null) return true;
                if (unchecked((uint)(Environment.TickCount - hora)) > 2000) { hora = Environment.TickCount; vista = Ventana(TITULO) != IntPtr.Zero || Ventana(MUSICA) != IntPtr.Zero; }
                return vista;
            }
        }

        static string Edge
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

        /// <summary>Lo justo para una llamada: nada de extensiones, sincronizar ni traducir.</summary>
        public const string LIGERO = " --no-first-run --no-default-browser-check --disable-extensions --disable-sync --autoplay-policy=no-user-gesture-required --disable-background-timer-throttling"
            + " --disable-features=Translate,msEdgeSidebarV2,msUndersideButton,msEdgeShoppingAssistant,SpareRendererForSitePerProcess";

        /// <summary>Abre la sala, o trae la que ya hay. Devuelve por que no, o null.</summary>
        /// <param name="soloMusica">Sin entrar en la sala ni usar el microfono.</param>
        public static string Abrir(bool soloMusica)
        {
            IntPtr h = Ventana(TITULO);                                  // en la sala tambien esta la musica
            if (h == IntPtr.Zero && soloMusica) h = Ventana(MUSICA);
            if (h != IntPtr.Zero) { if (IsIconic(h)) ShowWindow(h, 9); SetForegroundWindow(h); return null; }
            string edge = Edge;
            if (edge == null) return "La sala necesita Microsoft Edge y no aparece en este equipo.";
            Servir();
            // Por un acceso directo y a traves del Explorador: asi Edge corre como el usuario, sin permisos de administrador.
            string lnk = Path.Combine(Datos.Carpeta, "sala.lnk");
            Instalacion.Acceso(lnk, edge, "--app=\"" + Direccion + (soloMusica ? "#musica" : "") + "\" --user-data-dir=\"" + Carpeta + "\" --window-size=1040,720" + LIGERO);
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + lnk + "\"").Dispose();
            hora = -99999;
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(8000); try { File.Delete(lnk); } catch (Exception) { } });
            return null;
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
            Hilo("sala", delegate { while (true) { TcpClient c; try { c = oido.AcceptTcpClient(); } catch (Exception) { return; } Hilo("sala: una conexión", delegate { using (c) try { Atender(c); } catch (Exception) { } }); } });
            Hilo("sala: la tecla", Vigilar);
        }
        static void Hilo(string nombre, ThreadStart que) { Thread h = new Thread(que); h.IsBackground = true; h.Name = nombre; h.Start(); }

        static string Campo(string cabecera, string nombre)
        {
            Match m = Regex.Match(cabecera, "^" + nombre + ":[ \t]*([^\r\n]*?)[ \t]*\r$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }

        static void Atender(TcpClient c)
        {
            c.NoDelay = true; c.ReceiveTimeout = c.SendTimeout = 5000;
            NetworkStream s = c.GetStream();
            StringBuilder b = new StringBuilder();
            for (int x; !(b.Length > 3 && b[b.Length - 1] == '\n' && b[b.Length - 2] == '\r' && b[b.Length - 3] == '\n'); b.Append((char)x)) if (b.Length > 8192 || (x = s.ReadByte()) < 0) return;
            string cab = b.ToString();
            Match m = Regex.Match(cab, @"^GET /([0-9a-f]{32})/([a-z]*(?:\.[a-z]{2,4})?) HTTP/1\.1\r\n");
            // El nombre del equipo tambien se mira: que ninguna web pueda llegar aqui haciendose pasar por este equipo.
            if (!m.Success || m.Groups[1].Value != ficha || Campo(cab, "Host") != "127.0.0.1:" + puerto) { Responder(s, "404 Not Found", "text/plain", new byte[0]); return; }
            string f = m.Groups[2].Value;
            if (f == "programa")
            {
                if (Campo(cab, "Origin") != Origen || Campo(cab, "Sec-WebSocket-Key") == "") { Responder(s, "403 Forbidden", "text/plain", new byte[0]); return; }
                Hablar(c, s, Campo(cab, "Sec-WebSocket-Key"));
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
                if (f == "index.html") d = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(d).Replace("wss://*.workers.dev", servidor));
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
        static volatile NetworkStream ventana;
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

        static void Hablar(TcpClient c, NetworkStream s, string clave)
        {
            string acepta;
            using (SHA1 h = SHA1.Create()) acepta = Convert.ToBase64String(h.ComputeHash(Encoding.ASCII.GetBytes(clave + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            byte[] r = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + acepta + "\r\n\r\n");
            s.Write(r, 0, r.Length);
            c.ReceiveTimeout = 0;
            NetworkStream otra = ventana;
            jugando = Reglas.EnPartida; tecla = 0;
            Decir(s, "{\"t\":\"hola\",\"usuario\":" + Comillas(Usuario) + ",\"codigo\":" + Comillas(Codigo) + ",\"secreto\":" + Comillas(Secreto) + ",\"clave\":" + Comillas(Clave) + ",\"servidor\":" + Comillas(servidor)
                + ",\"juego\":" + (jugando ? "true" : "false") + ",\"ajustes\":" + Comillas(Datos.Texto("sala ajustes", "")) + "}");
            Decir(s, "{\"t\":\"listas\",\"listas\":" + Listas + "}");
            ventana = s; abierta.Set();
            if (otra != null) { Decir(otra, "{\"t\":\"otra\"}"); try { otra.Close(); } catch (Exception) { } }
            try
            {
                byte[] p = new byte[8];
                while (Leer(s, p, 2))
                {
                    int n = p[1] & 127, que = p[0] & 15;
                    if ((p[1] & 128) == 0) break;
                    if (n == 126) { if (!Leer(s, p, 2)) break; n = p[0] << 8 | p[1]; }
                    else if (n == 127) { if (!Leer(s, p, 8) || (p[0] | p[1] | p[2] | p[3] | p[4]) != 0) break; n = p[5] << 16 | p[6] << 8 | p[7]; if (n > MUCHO) break; }
                    byte[] k = new byte[4], d = new byte[n];
                    if (!Leer(s, k, 4) || !Leer(s, d, n) || que == 8) break;
                    for (int i = 0; i < n; i++) d[i] ^= k[i & 3];
                    if (que == 1) Oir(Encoding.UTF8.GetString(d));
                }
            }
            catch (Exception) { }                                       // la ventana se ha cerrado
            if (ventana == s) { ventana = null; tecla = 0; abierta.Reset(); hora = -99999; Sonido.Callar(); lock (suenan) suenan.Clear(); }
        }

        const int MUCHO = 1 << 20;                                       // 500 canciones por lista caben de sobra
        static string RutaListas { get { return Path.Combine(Datos.Carpeta, "listas.txt"); } }
        /// <summary>Las listas de canciones, tal como las manda la ventana.</summary>
        static string Listas
        {
            get
            {
                try { string l = File.Exists(RutaListas) ? File.ReadAllText(RutaListas, Encoding.UTF8).Trim() : ""; return l.StartsWith("[") && l.EndsWith("]") ? l : "[]"; }
                catch (IOException) { return "[]"; }
            }
        }

        static void Oir(string t)
        {
            const string AJUSTES = "{\"t\":\"ajustes\",\"ajustes\":", LISTAS = "{\"t\":\"listas\",\"listas\":";
            Match m = Regex.Match(t, "^\\{\"t\":\"(tecla|capta|suenan)\",\"(?:vk|pid)\":(\\d{1,9})\\}$");
            if (m.Success)
            {
                int n = int.Parse(m.Groups[2].Value);
                NetworkStream s = ventana;
                if (m.Groups[1].Value == "tecla") tecla = n > 0 && n < 255 ? n : 0;
                else if (s != null) ThreadPool.QueueUserWorkItem(delegate { if (m.Groups[1].Value == "suenan") Decir(s, LosQueSuenan()); else Captar(s, n); });
                return;
            }
            // Solo paginas de YouTube y de Spotify, y en el navegador de la persona: esta ventana no abre nada mas.
            m = Regex.Match(t, @"^\{""t"":""(abrir|titulo)"",""url"":""(https://(?:www\.youtube\.com|open\.spotify\.com)/[\w./?=&%+-]{0,1500})""\}$");
            if (m.Success)
            {
                string u = m.Groups[2].Value;
                if (m.Groups[1].Value == "titulo") { NetworkStream s = ventana; ThreadPool.QueueUserWorkItem(delegate { if (s != null) Decir(s, Titulo(u)); }); return; }
                Suena(Navegador);
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + u + "\"").Dispose();
                return;
            }
            if (t.IndexOfAny(new char[] { '\r', '\n' }) >= 0) return;
            if (t.StartsWith(AJUSTES, StringComparison.Ordinal) && t.Length < 16000) Datos.Poner("sala ajustes", t.Substring(AJUSTES.Length, t.Length - AJUSTES.Length - 1));
            else if (t.StartsWith(LISTAS + "[", StringComparison.Ordinal) && t.EndsWith("]}"))
            {
                string f = RutaListas;
                File.WriteAllText(f + ".nuevo", t.Substring(LISTAS.Length, t.Length - LISTAS.Length - 1), Encoding.UTF8);
                if (File.Exists(f)) File.Replace(f + ".nuevo", f, null); else File.Move(f + ".nuevo", f);
            }
        }

        // ---------------------------------------------------------------- musica en otro programa
        static readonly HashSet<string> suenan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void Suena(string ruta) { if (ruta != null) lock (suenan) suenan.Add(ruta); }
        /// <summary>
        /// Con el se esta oyendo musica: se abrio desde aqui, o se comparte su sonido con la sala. Al abrir el juego no se
        /// cierra ni se frena, que la cortaria. Dura lo que dure abierta la ventana de la sala o de la musica.
        /// </summary>
        public static bool PoneMusica(string ruta) { if (ruta == null) return false; lock (suenan) return suenan.Contains(ruta); }

        /// <summary>Los programas que estan sonando ahora, menos esta misma ventana.</summary>
        static string LosQueSuenan()
        {
            uint yo;
            GetWindowThreadProcessId(Ventana(TITULO), out yo);
            StringBuilder s = new StringBuilder();
            try
            {
                foreach (Proc p in Sonido.Suenan((int)yo))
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

        /// <summary>El navegador que la persona tiene elegido en Windows.</summary>
        static string Navegador
        {
            get
            {
                string id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice", "ProgId", null) as string;
                string orden = id == null ? null : Registry.GetValue(@"HKEY_CLASSES_ROOT\" + id + @"\shell\open\command", "", null) as string;
                Match m = Regex.Match(orden ?? "", "^\"([^\"]+\\.exe)\"|^(\\S+\\.exe)", RegexOptions.IgnoreCase);
                return m.Success ? m.Groups[1].Value + m.Groups[2].Value : null;
            }
        }

        /// <summary>El titulo de un video, segun el servicio publico de YouTube. La ventana no puede pedirlo ella.</summary>
        static string Titulo(string url)
        {
            string titulo = "", autor = "";
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create("https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString(url));
                r.Timeout = r.ReadWriteTimeout = 5000;
                using (WebResponse x = r.GetResponse()) using (StreamReader l = new StreamReader(x.GetResponseStream(), Encoding.UTF8))
                {
                    string j = l.ReadToEnd();
                    titulo = Regex.Match(j, "\"title\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.){0,300}\")").Groups[1].Value; autor = Regex.Match(j, "\"author_name\"\\s*:\\s*(\"(?:[^\"\\\\]|\\\\.){0,120}\")").Groups[1].Value;
                }
            }
            catch (Exception) { }                                       // sin titulo tambien se puede guardar
            return "{\"t\":\"titulo\",\"url\":" + Comillas(url) + ",\"titulo\":" + (titulo == "" ? "\"\"" : titulo) + ",\"autor\":" + (autor == "" ? "\"\"" : autor) + "}";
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
