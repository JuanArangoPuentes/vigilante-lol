using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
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
            "El panel dice ahora si el programa sube de verdad los FPS: compara las partidas jugadas con él y sin él. Si faltan para comparar, alguna (tres como mucho) se juega sin cerrar nada. Se puede apagar en Ajustes.",
            "El panel resume también la semana: media de FPS, cuántas partidas y lo que más frenó el juego. Las partidas de práctica ya no cuentan.",
            "Al terminar cada partida sale un aviso con la media y con lo que más la frenó.",
            "La revisión del apartado Estado mira ahora la batería, los controladores del equipo y los archivos temporales, con su paso a paso para cada cosa.",
            "El programa ya sabe bajar los gráficos de los juegos hechos con Unity, de Minecraft y de Roblox, además de los de League of Legends, Team Fortress 2 y el motor Unreal.",
            "Dos opciones nuevas en Ajustes: recordar una lista de programas distinta para cada juego, y volver a abrir al terminar de jugar lo que se cerró para la partida.",
        };

        /// <summary>Un fallo que esta version corrige. Solo se le ensena a quien lo padecia en su equipo.</summary>
        public class Arreglo
        {
            public string Texto;
            public Func<bool> LoTuvo;
            public Arreglo(string texto, Func<bool> loTuvo) { Texto = texto; LoTuvo = loTuvo; }
        }

        /// <summary>
        /// Fallos corregidos en esta version. Cada uno sabe mirar en el diario del equipo si de verdad le paso aqui:
        /// al que no le pasaba, no se le ensena, para que la hoja sea corta y hable solo de lo suyo.
        /// </summary>
        public static readonly Arreglo[] Arreglos = {
            new Arreglo("La lista de «Lo que ha hecho el programa», en Ajustes, salía aplastada y casi no se podía leer.", PanelDeAjustes),
        };

        /// <summary>Los que de verdad le pasaron a este equipo.</summary>
        public static List<string> Tuyos()
        {
            List<string> l = new List<string>();
            foreach (Arreglo a in Arreglos)
            {
                try { if (a.LoTuvo()) l.Add(a.Texto); }
                catch (Exception) { }                               // una comprobacion rota no puede tirar la hoja
            }
            return l;
        }

        static string[] diario;

        /// <summary>El diario del programa en este equipo: lo que hizo y cuando.</summary>
        static string[] Diario()
        {
            if (diario != null) return diario;
            try { diario = File.Exists(Datos.RutaRegistro) ? File.ReadAllLines(Datos.RutaRegistro, Encoding.UTF8) : new string[0]; }
            catch (IOException) { diario = new string[0]; }
            return diario;
        }

        /// <summary>Le pasó a todo el que venga de una versión anterior: la lista de Ajustes se quedaba sin sitio.</summary>
        static bool PanelDeAjustes() { return Diario().Length > 0; }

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