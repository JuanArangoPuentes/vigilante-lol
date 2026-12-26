using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Lo que la ventana de la musica necesita saber de YouTube y de Spotify: que canciones hay detras de un enlace o con un nombre.
    /// A una pagina el navegador no la deja preguntarlo, y lo pregunta el programa a las mismas direcciones que usan las paginas de
    /// ellos: sin cuenta, sin cookies y diciendo quien es. Solo sabe pedir lo de esta lista, asi que por aqui no se llega a ningun
    /// otro sitio. No trae musica: de que suene se encarga el reproductor oficial de YouTube.
    /// </summary>
    static class Recado
    {
        static readonly string[][] SABE =
        {
            new string[] { "^ytm/(search|browse|next)$", "https://music.youtube.com/youtubei/v1/$1?prettyPrint=false" },
            new string[] { "^yt/(search)$", "https://www.youtube.com/youtubei/v1/$1?prettyPrint=false" },
            new string[] { "^oe/([A-Za-z0-9_-]{11})$", "https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D$1" },
            new string[] { "^sp/(track|album|playlist|artist)/([A-Za-z0-9]{22})$", "https://open.spotify.com/embed/$1/$2" },
            new string[] { "^spl/([A-Za-z0-9]{4,30})$", "https://spotify.link/$1" }
        };
        const string SOY = "Mozilla/5.0 (compatible; PanasCrewGameBoost)", DE_SPOTIFY = "https://open\\.spotify\\.com/[^\"'\\s<>\\\\]{5,200}";
        /// <summary>Cien canciones de una lista rondan uno; y peticiones a la vez, que con un juego delante no se nota.</summary>
        const int CABE = 6 << 20, A_LA_VEZ = 4;
        static readonly Semaphore turno = new Semaphore(A_LA_VEZ, A_LA_VEZ);
        /// <summary>En las pruebas, quien hace de YouTube y de Spotify.</summary>
        internal static string Desvio = "";

        /// <summary>La direccion de verdad, o null si no es algo que sepa pedir.</summary>
        internal static string Direccion(string que)
        {
            foreach (string[] s in SABE) if (Regex.IsMatch(que, s[0]) && !que.EndsWith("\n")) return Regex.Replace(que, s[0], s[1]);
            return null;
        }

        /// <param name="con">Lo que se manda, o nada.</param>
        /// <param name="codigo">Con que han contestado; 0 si no se ha podido llegar.</param>
        /// <returns>El texto, solo si ha ido bien.</returns>
        public static string Traer(string que, byte[] con, out int codigo)
        {
            codigo = 0;
            string u = Direccion(que);
            if (u == null || !turno.WaitOne(20000)) return "";
            try
            {
                if (!que.StartsWith("spl/")) return Pedir(u, con, out codigo, out u);
                // Un enlace corto lleva a otro sitio, y ese a otro. Solo se sigue por los de Spotify, y lo unico que se devuelve es donde acaba.
                for (int i = 0; i < 5; i++)
                {
                    string sigue, d = Pedir(u, null, out codigo, out sigue);
                    Match m = Regex.Match(sigue ?? d, DE_SPOTIFY);
                    if (m.Success) { codigo = 200; return m.Value; }
                    if (sigue == null || !Regex.IsMatch(sigue, @"^https://spotify\.(app\.)?link/")) { if (codigo < 400 && codigo > 0) codigo = 404; return ""; }
                    u = sigue;
                }
                return "";
            }
            finally { turno.Release(); }
        }

        static string Pedir(string u, byte[] con, out int codigo, out string sigue)
        {
            codigo = 0; sigue = null;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create(Desvio == "" ? u : Desvio + Uri.EscapeDataString(u));
                r.ServicePoint.ConnectionLimit = A_LA_VEZ; r.ServicePoint.Expect100Continue = false;
                r.UserAgent = SOY; r.Timeout = r.ReadWriteTimeout = 15000; r.AllowAutoRedirect = false; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                if (con != null) { r.Method = "POST"; r.ContentType = "application/json"; r.ContentLength = con.Length; using (Stream s = r.GetRequestStream()) s.Write(con, 0, con.Length); }
                using (HttpWebResponse x = (HttpWebResponse)r.GetResponse())
                {
                    codigo = (int)x.StatusCode;
                    if (codigo >= 300) { sigue = x.Headers["Location"]; return ""; }
                    using (Stream s = x.GetResponseStream()) using (MemoryStream m = new MemoryStream())
                    {
                        byte[] b = new byte[65536];
                        for (int n; (n = s.Read(b, 0, b.Length)) > 0; m.Write(b, 0, n)) if (m.Length > CABE) return "";
                        return Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length);
                    }
                }
            }
            catch (WebException e) { using (HttpWebResponse x = e.Response as HttpWebResponse) codigo = x == null ? 0 : (int)x.StatusCode; return ""; }
            catch (IOException) { codigo = 0; return ""; }              // se ha cortado a mitad
        }
    }
}
