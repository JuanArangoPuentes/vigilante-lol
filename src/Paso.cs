using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace VigilanteLoL
{
    /// <summary>
    /// El paso por el servidor. Hay redes que no dejan ir de un equipo a otro: datos moviles, muchos operadores, la red de una
    /// residencia. Entonces la voz, la musica, la pantalla y los archivos van por el servidor de la sala, cifrados igual que
    /// siempre: el servidor no los puede abrir.
    ///
    /// Para el navegador esto es un servidor de paso corriente (TURN, RFC 8656) que solo atiende a este equipo. A cada llamada le
    /// da una direccion inventada, 10.x.x.x, y lo que se manda a la de otra persona va por una conexion normal (WebSocket) al
    /// servidor, que se lo entrega a su programa. El navegador prefiere siempre el camino directo: este, solo si no hay otro.
    /// </summary>
    static class Paso
    {
        const string USUARIO = "panas";
        /// <summary>Lo que sale se junta: un mensaje cada 40 milesimas lleve lo que lleve. El plan gratuito del servidor cuenta mensajes, no letras.</summary>
        const int CADA = 40;
        const int VIEJO = 400;                                          // lo que lleva esperando mas que esto ya no sirve: es voz de hace un rato
        const int CABE = 60000, ESPERAN = 4000, CORTO = 400;

        static readonly object candado = new object();
        static readonly string clave = Sala.Azar(16), marca = Sala.Azar(8);
        static readonly byte[] llave = Llave();
        static byte[] Llave() { using (MD5 h = MD5.Create()) return h.ComputeHash(Encoding.UTF8.GetBytes(USUARIO + ":" + USUARIO + ":" + clave)); }
        static readonly Stopwatch reloj = Stopwatch.StartNew();

        // ---------------------------------------------------------------- lo que ve el navegador
        static int puerto;
        /// <summary>Donde atiende y con que clave, para la ventana de la sala. Cambia cada vez que se abre el programa.</summary>
        public static string Para
        {
            get
            {
                try { return "{\"puerto\":" + Servir() + ",\"clave\":\"" + clave + "\"}"; }
                catch (SocketException) { return "null"; }              // se sigue igual, solo por el camino directo
            }
        }

        static int Servir()
        {
            lock (candado)
            {
                if (puerto != 0) return puerto;
                TcpListener t = new TcpListener(IPAddress.Loopback, 0); t.ExclusiveAddressUse = true; t.Start();
                puerto = ((IPEndPoint)t.LocalEndpoint).Port;
                Sala.Hilo("paso", delegate { while (true) { TcpClient c; try { c = t.AcceptTcpClient(); } catch (Exception) { return; } Sala.Hilo("paso: una llamada", delegate { using (c) try { Atender(c); } catch (Exception) { } }); } });
                Sala.Hilo("paso: lo que sale", Repartir);
                return puerto;
            }
        }

        /// <summary>Una llamada del navegador. Su direccion inventada es la de este equipo con este puerto.</summary>
        sealed class Via
        {
            public readonly NetworkStream S;
            public int Puerto;
            public readonly Dictionary<int, long> Destino = new Dictionary<int, long>();        // numero de canal: a quien
            public readonly Dictionary<long, int> Canal = new Dictionary<long, int>();
            public Via(NetworkStream s) { S = s; }
            public void Escribir(byte[] b) { lock (S) S.Write(b, 0, b.Length); }
        }
        static readonly Dictionary<int, Via> vias = new Dictionary<int, Via>();                 // por su puerto
        static int ultimo = 1023;

        /// <summary>Direccion y puerto en un solo numero.</summary>
        static long Junta(int a, int b, int c, int d, int alto, int bajo) { return (long)(uint)a << 40 | (long)(uint)(b << 16 | c << 8 | d) << 16 | (long)(uint)(alto << 8 | bajo); }

        static bool Leer(Stream s, byte[] b, int p, int n)
        {
            for (int k; n > 0; p += k, n -= k) if ((k = s.Read(b, p, n)) <= 0) return false;
            return true;
        }

        static void Atender(TcpClient c)
        {
            c.NoDelay = true; c.SendTimeout = 5000; c.ReceiveTimeout = 15000;                    // hasta que diga la clave
            Via v = new Via(c.GetStream());
            try
            {
                using (BufferedStream s = new BufferedStream(v.S, 1 << 16))
                    for (byte[] cab = new byte[4]; Leer(s, cab, 0, 4); )
                    {
                        int que = cab[0] << 8 | cab[1], n = cab[2] << 8 | cab[3];
                        if ((que & 0xC000) == 0x4000)                   // algo que llevar, por un canal
                        {
                            byte[] d = new byte[n + 3 & ~3]; long a;
                            if (!Leer(s, d, 0, d.Length)) return;
                            if (v.Destino.TryGetValue(que, out a)) Mandar(v, a, d, 0, n);
                            continue;
                        }
                        if ((que & 0xC000) != 0 || (n & 3) != 0) return;                         // esto no es para aqui
                        byte[] m = new byte[20 + n];
                        Buffer.BlockCopy(cab, 0, m, 0, 4);
                        if (!Leer(s, m, 4, 16 + n)) return;
                        Contestar(v, m, que);
                        if (v.Puerto != 0) c.ReceiveTimeout = 0;
                    }
            }
            finally { if (v.Puerto != 0) lock (vias) vias.Remove(v.Puerto); }
        }

        // Los nombres del protocolo: lo que se puede pedir, y los apartados de un mensaje.
        const int ENLAZAR = 0x0001, PEDIR = 0x0003, SEGUIR = 0x0004, PERMITIR = 0x0008, CANAL = 0x0009, ENVIAR = 0x0016, LLEGA = 0x0017;
        const int NOMBRE = 0x0006, FIRMA = 0x0008, FALLO = 0x0009, NUMERO = 0x000C, DURA = 0x000D, OTRO = 0x0012, DATOS = 0x0013, REINO = 0x0014, MARCA = 0x0015, INVENTADA = 0x0016, VISTA = 0x0020;
        static readonly byte[] AQUI = { 127, 0, 0, 1 };

        static void Contestar(Via v, byte[] m, int que)
        {
            int firma = 0, canal = 0, datos = 0, largo = 0; long otro = 0; string nombre = null; byte[] dura = { 0, 0, 2, 88 };       // diez minutos
            for (int p = 20; p + 4 <= m.Length && firma == 0; )
            {
                int t = m[p] << 8 | m[p + 1], n = m[p + 2] << 8 | m[p + 3], d = p + 4;
                if (d + n > m.Length) return;
                if (t == NOMBRE) nombre = Encoding.UTF8.GetString(m, d, n);
                else if (t == FIRMA && n == 20) firma = p;              // lo que venga detras no va firmado
                else if (t == NUMERO && n == 4) canal = m[d] << 8 | m[d + 1];
                else if (t == DURA && n == 4 && (m[d] | m[d + 1] | m[d + 2] | m[d + 3]) == 0) dura = new byte[4];
                else if (t == OTRO && n == 8 && m[d + 1] == 1) otro = Junta(m[d + 4] ^ 0x21, m[d + 5] ^ 0x12, m[d + 6] ^ 0xA4, m[d + 7] ^ 0x42, m[d + 2] ^ 0x21, m[d + 3] ^ 0x12);
                else if (t == DATOS) { datos = d; largo = n; }
                p = d + (n + 3 & ~3);
            }
            if (que == ENVIAR) { if (v.Puerto != 0 && otro != 0 && datos != 0) Mandar(v, otro, m, datos, largo); return; }
            if (que == ENLAZAR) { v.Escribir(new Carta(que | 0x100, m).Direccion(VISTA, AQUI, 9).Hecha(false)); return; }
            if (que != PEDIR && que != SEGUIR && que != PERMITIR && que != CANAL) return;
            if (firma == 0 || nombre != USUARIO || !Iguales(Firmar(m, firma), m, firma + 4)) { v.Escribir(Mal(que, m, 401, "Unauthorized").Pon(REINO, Encoding.ASCII.GetBytes(USUARIO)).Pon(MARCA, Encoding.ASCII.GetBytes(marca)).Hecha(false)); return; }
            Carta bien = new Carta(que | 0x100, m);
            if (que == PEDIR)
            {
                // La llamada empieza a la vez que se abre el paso, y puede llegar antes: se le espera. Lo que repita mientras tanto se contesta igual.
                if (!lista.WaitOne(8000)) { v.Escribir(Mal(que, m, 508, "Insufficient Capacity").Hecha(true)); return; }
                if (v.Puerto == 0) lock (vias) { do ultimo = ultimo >= 65000 ? 1024 : ultimo + 1; while (vias.ContainsKey(ultimo)); vias[v.Puerto = ultimo] = v; }
                bien.Direccion(INVENTADA, direccion, v.Puerto).Direccion(VISTA, AQUI, 9);
            }
            else if (v.Puerto == 0) { v.Escribir(Mal(que, m, 437, "Allocation Mismatch").Hecha(true)); return; }
            else if (que == CANAL)
            {
                if (otro == 0 || (canal & 0xC000) != 0x4000) { v.Escribir(Mal(que, m, 400, "Bad Request").Hecha(true)); return; }
                v.Destino[canal] = otro;
                lock (v.Canal) v.Canal[otro] = canal;
            }
            if (que == PEDIR || que == SEGUIR) bien.Pon(DURA, dura);
            v.Escribir(bien.Hecha(true));
        }

        /// <summary>Le ha llegado algo de otra persona a una llamada de este equipo.</summary>
        static void Entregar(Via v, byte[] b, int p, int n)
        {
            int canal; byte[] r;
            lock (v.Canal) if (!v.Canal.TryGetValue(Junta(b[p], b[p + 1], b[p + 2], b[p + 3], b[p + 6], b[p + 7]), out canal)) canal = 0;
            if (canal != 0)
            {
                r = new byte[4 + (n + 3 & ~3)];
                r[0] = (byte)(canal >> 8); r[1] = (byte)canal; r[2] = (byte)(n >> 8); r[3] = (byte)n;
                Buffer.BlockCopy(b, p + 10, r, 4, n);
            }
            else r = new Carta(LLEGA, null).Direccion(OTRO, new byte[] { b[p], b[p + 1], b[p + 2], b[p + 3] }, b[p + 6] << 8 | b[p + 7]).Pon(DATOS, b, p + 10, n).Hecha(false);
            try { v.Escribir(r); } catch (Exception) { }                // se acaba de colgar
        }

        static Carta Mal(int que, byte[] m, int numero, string texto)
        {
            byte[] t = Encoding.ASCII.GetBytes("    " + texto);
            t[0] = t[1] = 0; t[2] = (byte)(numero / 100); t[3] = (byte)(numero % 100);
            return new Carta(que | 0x110, m).Pon(FALLO, t);
        }
        static byte[] Firmar(byte[] m, int hasta)
        {
            byte[] c = new byte[hasta];
            Buffer.BlockCopy(m, 0, c, 0, hasta);
            int n = hasta + 4;                                          // el largo cuenta ya la firma (24) y no cuenta la cabecera (20)
            c[2] = (byte)(n >> 8); c[3] = (byte)n;
            using (HMACSHA1 h = new HMACSHA1(llave)) return h.ComputeHash(c);
        }
        static bool Iguales(byte[] a, byte[] m, int p)
        {
            int x = 0;
            for (int i = 0; i < a.Length; i++) x |= a[i] ^ m[p + i];
            return x == 0;
        }

        /// <summary>Un mensaje del protocolo: tipo, largo, a cual contesta y sus apartados.</summary>
        sealed class Carta
        {
            readonly MemoryStream s = new MemoryStream();
            /// <param name="de">A cual contesta, o null si no contesta a ninguno.</param>
            public Carta(int tipo, byte[] de)
            {
                Dos(tipo); Dos(0);
                if (de != null) s.Write(de, 4, 16);
                else { s.Write(new byte[] { 0x21, 0x12, 0xA4, 0x42 }, 0, 4); s.Write(Guid.NewGuid().ToByteArray(), 0, 12); }
            }
            void Dos(int n) { s.WriteByte((byte)(n >> 8)); s.WriteByte((byte)n); }
            public Carta Pon(int que, byte[] d) { return Pon(que, d, 0, d.Length); }
            public Carta Pon(int que, byte[] d, int p, int n)
            {
                Dos(que); Dos(n); s.Write(d, p, n);
                while ((s.Length & 3) != 0) s.WriteByte(0);
                return this;
            }
            public Carta Direccion(int que, byte[] ip, int puerto)
            {
                return Pon(que, new byte[] { 0, 1, (byte)(puerto >> 8 ^ 0x21), (byte)(puerto ^ 0x12), (byte)(ip[0] ^ 0x21), (byte)(ip[1] ^ 0x12), (byte)(ip[2] ^ 0xA4), (byte)(ip[3] ^ 0x42) });
            }
            public byte[] Hecha(bool firmada)
            {
                if (firmada) Pon(FIRMA, Firmar(s.ToArray(), (int)s.Length));
                byte[] b = s.ToArray();
                b[2] = (byte)(b.Length - 20 >> 8); b[3] = (byte)(b.Length - 20);
                return b;
            }
        }

        // ---------------------------------------------------------------- la conexion con el servidor
        static volatile ClientWebSocket tubo;
        static volatile byte[] direccion = { 10, 0, 0, 0 };             // la de este equipo: la pone el servidor, y para cada cuenta es siempre la misma
        static readonly ManualResetEvent lista = new ManualResetEvent(false);
        static volatile int vuelta;
        static volatile bool dicho;                                     // la ventana sabe que por hoy no queda paso
        static long visto;

        /// <summary>Se acaba de entrar en una sala: se abre el paso con el permiso que el servidor le ha dado a la ventana. Se queda abierto, callado, hasta salir.</summary>
        public static void Abrir(string servidor, string sala, string id, string permiso)
        {
            Uri donde = new Uri(servidor + "/sala/" + sala + "/paso"); int mia;
            lock (candado) mia = ++vuelta;
            Sala.Hilo("paso: el tubo", delegate { Mantener(mia, donde, "{\"t\":\"paso\",\"id\":\"" + id + "\",\"clave\":\"" + permiso + "\"}"); });
        }
        public static void Cerrar()
        {
            ClientWebSocket w;
            lock (candado) { vuelta++; w = tubo; tubo = null; lista.Reset(); }
            if (w != null) w.Abort();
        }

        static void Mantener(int mia, Uri donde, string saludo)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;              // TLS 1.2
                ServicePoint p = ServicePointManager.FindServicePoint(new Uri("http" + donde.AbsoluteUri.Substring(2)));
                p.UseNagleAlgorithm = false;                            // que Windows no espere a juntar mas
                p.ConnectionLimit = 10;                                 // con dos, que es lo de siempre, esta y la que la sustituye dejarian sin sitio a las de la cuenta
            }
            catch (Exception) { }
            bool gastado = false;
            for (int fallos = 0; mia == vuelta; fallos++)
            {
                for (int falta = gastado ? 600000 : fallos == 0 ? 0 : Math.Min(10000, 250 << Math.Min(fallos, 6)); falta > 0 && mia == vuelta; falta -= 1000) Thread.Sleep(Math.Min(falta, 1000));
                if (mia != vuelta) return;
                using (ClientWebSocket w = new ClientWebSocket())
                    try
                    {
                        w.Options.SetRequestHeader("Origin", "http://127.0.0.1:1");              // como la ventana: a otras webs, el servidor no les contesta
                        if (!w.ConnectAsync(donde, CancellationToken.None).Wait(15000)) continue;
                        Enviar(w, Encoding.UTF8.GetBytes(saludo), 0, WebSocketMessageType.Text);
                        byte[] b = new byte[1 << 17];
                        while (true)
                        {
                            int n = 0; WebSocketReceiveResult r;
                            do
                            {
                                Task<WebSocketReceiveResult> llega = w.ReceiveAsync(new ArraySegment<byte>(b, n, b.Length - n), CancellationToken.None);
                                if (tubo != w && !llega.Wait(15000)) throw new TimeoutException();                   // abre, pero no contesta
                                r = llega.Result; n += r.Count;
                            } while (!r.EndOfMessage && r.MessageType != WebSocketMessageType.Close && n < b.Length);
                            if (r.MessageType == WebSocketMessageType.Close || n == b.Length) break;
                            Interlocked.Exchange(ref visto, reloj.ElapsedMilliseconds);
                            if (r.MessageType == WebSocketMessageType.Binary) { Recibir(b, n); continue; }
                            string t = Encoding.UTF8.GetString(b, 0, n);
                            Match m = Regex.Match(t, "^\\{\"t\":\"paso\",\"ip\":\"10\\.(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})\"\\}$");
                            if (m.Success)
                            {
                                ClientWebSocket antes;
                                lock (candado)
                                {
                                    if (mia != vuelta) return;
                                    direccion = new byte[] { 10, (byte)int.Parse(m.Groups[1].Value), (byte)int.Parse(m.Groups[2].Value), (byte)int.Parse(m.Groups[3].Value) };
                                    antes = tubo; tubo = w; lista.Set();
                                }
                                if (antes != null) antes.Abort();       // el de antes de un corte de la sala: hasta ahora seguia llevando la voz
                                fallos = 0;
                                gastado = false;
                                if (dicho) { dicho = false; Sala.SinPaso(false); }
                            }
                            else if (t == "{\"t\":\"no\",\"por\":\"tope\"}") { gastado = dicho = true; Sala.SinPaso(true); break; }        // por hoy no hay mas: se vuelve a probar cada diez minutos
                            else if (t.StartsWith("{\"t\":\"no\"", StringComparison.Ordinal) || t.StartsWith("{\"t\":\"fuera\"", StringComparison.Ordinal)) return;           // ya no se esta en la sala, o la ventana traera otro permiso
                        }
                    }
                    catch (Exception) { }                               // se ha cortado, o no hay internet: otra vez
                    finally { lock (candado) if (tubo == w) { tubo = null; lista.Reset(); } }
            }
        }

        static void Enviar(ClientWebSocket w, byte[] b, int n, WebSocketMessageType como)
        {
            if (!w.SendAsync(new ArraySegment<byte>(b, 0, n > 0 ? n : b.Length), como, true, CancellationToken.None).Wait(10000)) throw new TimeoutException();
        }

        // Cada trozo: direccion del otro (4), su puerto (2), el de aqui (2), largo (2) y lo que se lleva. El servidor solo cambia la
        // direccion: al salir es la de a quien va; al llegar, la de quien lo manda.
        struct Trozo { public byte[] B; public long Cuando; }
        /// <summary>Lo corto pasa delante: es la voz, y un archivo o una pantalla pueden esperar.</summary>
        static readonly Queue<Trozo>[] colas = { new Queue<Trozo>(), new Queue<Trozo>() };
        static readonly AutoResetEvent hay = new AutoResetEvent(false);

        static void Mandar(Via v, long a, byte[] d, int p, int n)
        {
            if (tubo == null || a >> 40 != 10) return;                  // a las direcciones de verdad se va por el camino directo, no por aqui
            byte[] b = new byte[10 + n];
            for (int i = 0; i < 6; i++) b[i] = (byte)(a >> 40 - 8 * i);
            b[6] = (byte)(v.Puerto >> 8); b[7] = (byte)v.Puerto; b[8] = (byte)(n >> 8); b[9] = (byte)n;
            Buffer.BlockCopy(d, p, b, 10, n);
            lock (colas) { Queue<Trozo> q = colas[n < CORTO ? 0 : 1]; if (q.Count >= ESPERAN) q.Dequeue(); q.Enqueue(new Trozo { B = b, Cuando = reloj.ElapsedMilliseconds }); }
            hay.Set();
        }

        static void Repartir()
        {
            byte[] b = new byte[CABE], ping = Encoding.ASCII.GetBytes("ping"); long antes = -CADA, preguntado = 0; ClientWebSocket era = null;
            while (true)
            {
                bool algo = hay.WaitOne(5000);
                long falta = antes + CADA - reloj.ElapsedMilliseconds;
                if (algo && falta > 0) Thread.Sleep((int)falta);        // si hacia rato que no salia nada, sale ya
                int n = 0; long ya = reloj.ElapsedMilliseconds;
                lock (colas) foreach (Queue<Trozo> q in colas)
                    for (; q.Count > 0; q.Dequeue())
                    {
                        Trozo t = q.Peek();
                        if (ya - t.Cuando > VIEJO) continue;
                        if (n + t.B.Length > CABE) { hay.Set(); break; }
                        Buffer.BlockCopy(t.B, 0, b, n, t.B.Length); n += t.B.Length;
                    }
                ClientWebSocket w = tubo;
                if (w != era) { era = w; preguntado = 0; }
                if (w == null) continue;
                try
                {
                    // Hay cortes que no avisan. Se pregunta mas a menudo si esta pasando algo; contesta Cloudflare, sin despertar a la sala.
                    if (ya - preguntado >= (ya - antes < 10000 ? 4000 : 15000))
                    {
                        if (Interlocked.Read(ref visto) < preguntado) throw new TimeoutException();                 // a la pregunta de antes no ha contestado
                        preguntado = ya; Enviar(w, ping, 0, WebSocketMessageType.Text);
                    }
                    if (n > 0) { antes = ya; Enviar(w, b, n, WebSocketMessageType.Binary); }
                }
                catch (Exception) { try { w.Abort(); } catch (Exception) { } }           // quien lo mantiene abre otro
            }
        }

        static void Recibir(byte[] b, int n)
        {
            for (int p = 0, l; p + 10 <= n && p + 10 + (l = b[p + 8] << 8 | b[p + 9]) <= n; p += 10 + l)
            {
                Via v;
                lock (vias) vias.TryGetValue(b[p + 4] << 8 | b[p + 5], out v);
                if (v != null) Entregar(v, b, p, l);
            }
        }
    }
}
