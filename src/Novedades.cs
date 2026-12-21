using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
            "Durante la partida ya no se cierra ningún programa. Eso era lo que hacía asomar un trozo de ventana del navegador y sacaba del juego.",
            "Si el juego y el programa se abren a la vez, ahora se espera a que el cliente termine de cargar antes de tocar nada.",
            "La resolución la decide el usuario: en Ajustes se elige si el programa puede bajarla. Si se activa, al empezar la partida la pantalla se pone igual que el juego y al terminar vuelve a la habitual.",
            "El programa se actualiza solo cuando hay una versión nueva y muestra esta hoja con los cambios. Se puede desactivar en Ajustes.",
            "El informe del apartado Estado explica ahora, paso a paso y para este equipo, lo que hay que hacer a mano cuando el programa no puede resolverlo.",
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
            new Arreglo("Se te abría un trozo de ventana del navegador y te sacaba del juego a mitad de partida.", NavegadorEnPartida),
            new Arreglo("El cliente del juego se quedaba colgado en la pantalla de carga al abrirlo.", CerroMientrasCargaba),
            new Arreglo("La partida se veía unas veces pequeña y otras a pantalla completa, sin un criterio claro.", BajoLaResolucion),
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

        static bool Hora(string l, out DateTime t)
        {
            t = DateTime.MinValue;
            return l.Length > 14 && DateTime.TryParseExact(l.Substring(0, 14), "dd/MM HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        }

        static readonly Regex navegador = new Regex(@"(Cerrado|frenado|Freno) .*(brave|chrome|edge|opera|vivaldi|firefox|navegador)", RegexOptions.IgnoreCase);

        /// <summary>Se cerro o freno un navegador con la partida ya empezada: eso es lo que hacia asomar su ventana.</summary>
        static bool NavegadorEnPartida()
        {
            bool dentro = false;
            foreach (string l in Diario())
            {
                if (l.IndexOf("EMPIEZA PARTIDA", StringComparison.Ordinal) >= 0) dentro = true;
                else if (l.IndexOf("TERMINA PARTIDA", StringComparison.Ordinal) >= 0) dentro = false;
                else if (dentro && navegador.IsMatch(l)) return true;
            }
            return false;
        }

        /// <summary>Se cerraron programas en los dos primeros minutos del cliente, que es cuando se quedaba colgado.</summary>
        static bool CerroMientrasCargaba()
        {
            DateTime abierto = DateTime.MinValue, t;
            foreach (string l in Diario())
            {
                if (!Hora(l, out t)) continue;
                if (l.IndexOf("Cliente de LoL abierto", StringComparison.Ordinal) >= 0) abierto = t;
                else if (abierto != DateTime.MinValue && (t - abierto).TotalSeconds >= 0 && (t - abierto).TotalSeconds <= 120
                    && (l.IndexOf("Cerrado ", StringComparison.Ordinal) >= 0 || l.IndexOf("Se cierran ", StringComparison.Ordinal) >= 0 || l.IndexOf("Cierro ", StringComparison.Ordinal) >= 0)) return true;
            }
            return false;
        }

        /// <summary>El programa le habia bajado la resolucion del juego por su cuenta.</summary>
        static bool BajoLaResolucion() { return Datos.Texto("gráficos", "0") == "2"; }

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