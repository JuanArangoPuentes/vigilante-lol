using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;

namespace VigilanteLoL
{
    /// <summary>
    /// Una conexion WebSocket con el servidor, llevada a mano. La que trae .NET reparte el trabajo entre hilos suyos, que van a la
    /// prioridad de cualquiera: con un juego llenando el procesador se quedaban sin turno, y la voz, muda. Aqui lee y escribe
    /// quien llama, y nadie mas. Pueden ser dos hilos a la vez, uno leyendo y otro escribiendo.
    /// </summary>
    sealed class Tubo : IDisposable
    {
        public const int TEXTO = 1, TROZOS = 2;
        const int CIERRA = 8, SIGUES = 9, SIGO = 10;                    // avisos del propio WebSocket
        /// <summary>Lo mas que se puede enviar de una vez.</summary>
        public const int CABE = 65535;

        readonly Socket k;
        readonly Stream va, viene;
        readonly byte[] sale = new byte[CABE + 8];
        static readonly RandomNumberGenerator azar = RandomNumberGenerator.Create();

        /// <summary>Se conecta y saluda. Si no hay internet, el servidor no esta o quien contesta no es el, falla.</summary>
        public Tubo(Uri a)
        {
            bool seguro = a.Scheme == "wss";
            k = Conectar(a.DnsSafeHost, a.Port > 0 ? a.Port : seguro ? 443 : 80);
            try
            {
                k.NoDelay = true; k.SendTimeout = 10000; k.ReceiveTimeout = 15000;
                va = new NetworkStream(k, true);
                if (seguro) { SslStream s = new SslStream(va, false); va = s; s.AuthenticateAsClient(a.DnsSafeHost, null, (SslProtocols)3072, false); }          // TLS 1.2
                viene = new BufferedStream(va, 1 << 16);                // solo para leer: lo que se escribe no pasa por el
                byte[] b = new byte[16]; azar.GetBytes(b);
                string clave = Convert.ToBase64String(b);
                b = Encoding.ASCII.GetBytes("GET " + a.AbsolutePath + " HTTP/1.1\r\nHost: " + a.Authority + "\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: " + clave
                    + "\r\nOrigin: http://127.0.0.1:1\r\n\r\n");         // como la ventana: a otras webs, el servidor no les contesta
                va.Write(b, 0, b.Length);
                string cab = Sala.Cabecera(viene);
                if (cab == null || !cab.StartsWith("HTTP/1.1 101 ", StringComparison.Ordinal) || Sala.Campo(cab, "Sec-WebSocket-Accept") != Sala.Acepta(clave)) throw new IOException("quien contesta no es el servidor de la sala");
            }
            catch (Exception) { k.Close(); throw; }
        }

        /// <summary>Prueba las direcciones de ese nombre, una detras de otra. Lo normal de Windows es esperar veinte segundos en cada una. Primero las IPv4: hay redes que dicen tener IPv6, y no va.</summary>
        static Socket Conectar(string nombre, int puerto)
        {
            Exception por = null;
            IPAddress[] l = Dns.GetHostAddresses(nombre);
            Array.Sort(l, delegate(IPAddress x, IPAddress y) { return x.AddressFamily.CompareTo(y.AddressFamily); });
            foreach (IPAddress ip in l)
            {
                Socket k = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    k.Blocking = false;
                    try { k.Connect(ip, puerto); } catch (SocketException e) { if (e.SocketErrorCode != SocketError.WouldBlock) throw; }
                    List<Socket> si = new List<Socket> { k }, no = new List<Socket> { k };
                    Socket.Select(null, si, no, 5000000);
                    if (si.Count == 0) throw new SocketException((int)SocketError.TimedOut);
                    k.Blocking = true;
                    return k;
                }
                catch (SocketException e) { k.Close(); por = e; }
            }
            throw por ?? new SocketException((int)SocketError.HostNotFound);
        }

        /// <summary>Cuanto se espera a que llegue algo, en milisegundos. Con 0, lo que haga falta.</summary>
        public int Plazo { set { k.ReceiveTimeout = value; } }

        /// <param name="como">TEXTO o TROZOS.</param>
        public void Enviar(int como, byte[] d, int n)
        {
            lock (sale)
            {
                int p = 2;
                sale[0] = (byte)(0x80 | como);
                if (n < 126) sale[1] = (byte)(0x80 | n); else { sale[1] = 0x80 | 126; sale[2] = (byte)(n >> 8); sale[3] = (byte)n; p = 4; }
                byte[] m = new byte[4]; azar.GetBytes(m);               // lo que envia un cliente va siempre revuelto: lo pide el protocolo
                Buffer.BlockCopy(m, 0, sale, p, 4); p += 4;
                for (int i = 0; i < n; i++) sale[p + i] = (byte)(d[i] ^ m[i & 3]);
                va.Write(sale, 0, p + n);
            }
        }

        /// <summary>El siguiente mensaje entero. Devuelve cuanto ocupa, o -1 si se ha cerrado o lo que llega no se entiende.</summary>
        public int Recibir(byte[] b, out bool texto)
        {
            byte[] c = new byte[8]; int hay = 0;
            texto = false;
            while (Paso.Leer(viene, c, 0, 2))
            {
                int como = c[0] & 15, n = c[1]; bool fin = (c[0] & 128) != 0;
                if (n == 126) { if (!Paso.Leer(viene, c, 0, 2)) break; n = c[0] << 8 | c[1]; }
                else if (n == 127) { if (!Paso.Leer(viene, c, 0, 8) || (c[0] | c[1] | c[2] | c[3] | c[4]) != 0) break; n = c[5] << 16 | c[6] << 8 | c[7]; }
                else if (n > 127) break;
                if (como > 7)
                {
                    byte[] x = new byte[125];
                    if (n > 125 || !Paso.Leer(viene, x, 0, n) || como == CIERRA) break;
                    if (como == SIGUES) Enviar(SIGO, x, n);
                    continue;
                }
                if (hay + n > b.Length || !Paso.Leer(viene, b, hay, n)) break;
                if (como != 0) texto = como == TEXTO;
                hay += n;
                if (fin) return hay;
            }
            return -1;
        }

        /// <summary>Se corta ya, este haciendo lo que este haciendo otro hilo.</summary>
        public void Cortar() { k.Close(); }
        public void Dispose() { try { va.Dispose(); } catch (Exception) { } k.Close(); }
    }
}
