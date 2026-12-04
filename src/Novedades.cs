using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>Mira en GitHub si hay una version nueva. No descarga ni instala nada: solo avisa.</summary>
    static class Novedades
    {
        public const string REPO = "JuanArangoPuentes/vigilante-lol";
        public const string DESCARGA = "https://github.com/" + REPO + "/releases/latest/download/Instalar-PanasCrewGameBoost.exe";

        static readonly Version mia = Assembly.GetExecutingAssembly().GetName().Version;
        public static string Version { get { return mia.Major + "." + mia.Minor; } }
        /// <summary>La version nueva, o null si esta es la ultima.</summary>
        public static volatile string Nueva;

        public static void Mirar()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
                    HttpWebRequest r = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + REPO + "/releases/latest");
                    r.UserAgent = Instalacion.ID; r.Timeout = r.ReadWriteTimeout = 15000;
                    using (WebResponse s = r.GetResponse())
                    using (StreamReader l = new StreamReader(s.GetResponseStream()))
                    {
                        Match m = Regex.Match(l.ReadToEnd(), "\"tag_name\"\\s*:\\s*\"v(\\d+)\\.(\\d+)");
                        if (!m.Success) return;
                        int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
                        Nueva = a > mia.Major || (a == mia.Major && b > mia.Minor) ? a + "." + b : null;
                    }
                }
                catch { }                                           // sin internet no pasa nada
            });
        }
    }
}