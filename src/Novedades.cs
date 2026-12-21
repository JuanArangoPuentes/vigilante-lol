using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>Mira en GitHub si hay una version nueva y, si el usuario quiere, se actualiza sola.</summary>
    static class Novedades
    {
        public const string REPO = "JuanArangoPuentes/vigilante-lol";
        public const string DESCARGA = "https://github.com/" + REPO + "/releases/latest/download/Instalar-PanasCrewGameBoost.exe";

        static readonly Version mia = Assembly.GetExecutingAssembly().GetName().Version;
        public static string Version { get { return mia.Major + "." + mia.Minor; } }
        /// <summary>La version nueva, o null si esta es la ultima.</summary>
        public static volatile string Nueva;
        static int bajando;

        /// <summary>
        /// Lo que cambio en esta version, contado para alguien que no sabe de programas. Se ensena una vez al abrir
        /// despues de actualizarse. Al subir una version nueva se cambia esta lista.
        /// </summary>
        public static readonly string[] Cambios = {
            "Durante la partida ya no se cierra ningún programa. Eso era lo que hacía asomar un trozo de ventana del navegador y sacaba del juego.",
            "Si el juego y el programa se abren a la vez, ahora se espera a que el cliente termine de cargar antes de tocar nada.",
            "La resolución la decide el usuario: en Ajustes se elige si el programa puede bajarla. Si se activa, al empezar la partida la pantalla se pone igual que el juego y al terminar vuelve a la habitual.",
            "El programa se actualiza solo cuando hay una versión nueva y muestra esta hoja con los cambios. Se puede desactivar en Ajustes.",
            "El informe del apartado Estado explica ahora, paso a paso y para este equipo, lo que hay que hacer a mano cuando el programa no puede resolverlo.",
        };

        /// <summary>
        /// Baja la version nueva de la pagina del programa y la instala encima. Windows pedira permiso, como en
        /// cualquier instalacion. Solo se hace con el PC libre, nunca jugando.
        /// </summary>
        public static void Actualizarse()
        {
            string nueva = Nueva;
            if (nueva == null || Instalacion.Instalada == null || Interlocked.Exchange(ref bajando, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string f = Path.Combine(Path.GetTempPath(), Instalacion.ID + "-" + nueva + ".exe");
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
                    using (WebClient w = new WebClient())
                    {
                        w.Headers.Add("User-Agent", Instalacion.ID);
                        File.Delete(f);
                        w.DownloadFile(DESCARGA, f);                 // siempre la misma direccion, la del repositorio
                    }
                    // No se ejecuta nada que no sea este mismo programa y mas nuevo que el que hay puesto.
                    FileVersionInfo v = FileVersionInfo.GetVersionInfo(f);
                    Version t = v.FileVersion == null ? new Version(0, 0) : new Version(v.FileVersion);
                    if (v.ProductName != Datos.NOMBRE || t.Major < mia.Major || (t.Major == mia.Major && t.Minor <= mia.Minor))
                    {
                        Datos.Anotar("La descarga no corresponde a la versión nueva: no se instala.");
                        File.Delete(f);
                        return;
                    }
                    Datos.Anotar("Instalando la versión " + nueva + ". Windows pedirá permiso.");
                    ProcessStartInfo i = new ProcessStartInfo(f, "--instalar --abrir");
                    i.UseShellExecute = true;
                    Process.Start(i).Dispose();
                }
                catch (Exception e) { Datos.Anotar("No se pudo instalar la actualización: " + e.Message + ". Se puede descargar a mano desde el panel."); }
                finally { bajando = 0; }
            });
        }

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