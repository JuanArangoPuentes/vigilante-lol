using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace VigilanteLoL
{
    /// <summary>Mira en GitHub si hay una version nueva y, si el usuario quiere, se actualiza sola.</summary>
    static class Novedades
    {
        public const string REPO = "JuanArangoPuentes/vigilante-lol";
        /// <summary>El archivo que se publica, y como empiezan las carpetas donde se baja.</summary>
        public const string ARCHIVO = "Instalar-PanasCrewGameBoost.exe", BAJADA = Instalacion.ID + "-";
        public const string DESCARGA = "https://github.com/" + REPO + "/releases/latest/download/" + ARCHIVO;

        static readonly Version mia = Assembly.GetExecutingAssembly().GetName().Version;
        public static string Version { get { return mia.Major + "." + mia.Minor; } }
        /// <summary>La version nueva, o null si esta es la ultima.</summary>
        public static volatile string Nueva;
        static volatile string huella;                          // la que da GitHub del instalador de esa version, o null
        static int bajando;

        /// <summary>
        /// Lo que cambio en esta version, contado para alguien que no sabe de programas. Se ensena una vez al abrir
        /// despues de actualizarse. Cada version tiene su lista: a quien se salta alguna se le cuentan todas las que no ha visto.
        /// </summary>
        static readonly string[] deLa29 = {
            "Hace falta una cuenta para usar el programa: un nombre y una contraseña, sin correo ni requisitos. Se pide una sola vez en este equipo, y con ella se puede entrar también en otros.",
            "Sala de voz: para hablar, compartir la pantalla entera o una sola ventana, y escribir. El código de la sala lo da el administrador y se pone una sola vez. Antes de entrar ya se ve quién hay dentro.",
            "La sala usa los audífonos si hay unos conectados y, si no, el micrófono y los altavoces del equipo. Quita el ruido de fondo. En su configuración están los volúmenes y la tecla para hablar, para quien la prefiera.",
            "El chat guarda los mensajes y las imágenes. También se envían archivos de cualquier tamaño, y se ve cuánto falta para que terminen.",
            "Apartado nuevo, «Música»: se pega un enlace de YouTube o de Spotify, sea de una canción, de un disco o de una lista entera, y suena ahí mismo, sin abrir nada más, a solas o con toda la sala a la vez. También se busca por el nombre y se guarda en listas.",
            "Quien olvida la contraseña puede avisar al administrador desde el propio programa, y este le da un enlace para poner otra.",
            "El programa se abre solo al encender el PC, sin ventana, y se queda junto al reloj: los juegos van optimizados aunque nadie se acuerde de abrirlo. Se puede quitar en Ajustes.",
            "Aspecto nuevo en todo el programa: en el panel, el dedo del mago señala los FPS, con la curva de la partida y cuánta memoria ocupaba lo que se quitó de segundo plano. En Ajustes se elige entre cinco colores.",
            "Apartado nuevo, «Partidas»: la media, el mínimo, los tirones y lo que más frenó cada una de las últimas.",
            "La revisión del apartado Estado acierta más: distingue un apagado a medias de un corte de luz, cuenta los datos que se pierden en internet y no culpa a Vanguard de un fallo que ya se resolvió.",
            "La comparación entre jugar con el programa y sin él tiene en cuenta el mapa, para no dar por mejora lo que es casualidad.",
            "Actualizarse es más seguro: se comprueba que lo descargado es lo que se publicó y, si la versión nueva no funciona, vuelve sola la anterior.",
            "La ventana ya no se queda parada al abrirla ni al marcar todas las aplicaciones a la vez, y sale centrada también en pantallas pequeñas.",
        }, deLa30 = {
            "El cliente de LoL va más suelto: desde que se abre, lo que está de fondo le cede el paso y la energía sube, también con batería. Los programas que sobran se cierran cuando está tranquilo, no mientras carga.",
            "Teclas para la música con el juego delante: Ctrl + Alt + K la pausa o la sigue, Ctrl + Alt + L pasa a la siguiente, y con la coma o el punto se baja o se sube el volumen. Se cambian en el apartado «Música».",
            "Avisa si se va a jugar con el portátil sin el cargador puesto, que es cuando más FPS se pierden.",
        }, deLa31 = {
            "La sala funciona aunque las redes no dejen que dos equipos se conecten directamente, como pasa con los datos móviles y con algunos operadores: antes la llamada se quedaba en «Conectando…». Ahora va por el servidor, igual de cifrada. Hace falta esta versión en los dos equipos.",
        };
        /// <summary>La 2.9 nunca se publico: a quien la estuvo probando no se le repite lo que ya traia.</summary>
        /// <param name="antes">La version de la que viene.</param>
        public static string[] Cambios(string antes)
        {
            List<string> l = new List<string>(deLa31);
            if (antes != "3.0") l.InsertRange(0, deLa30);
            if (antes != "3.0" && antes != "2.9") l.InsertRange(0, deLa29);
            return l.ToArray();
        }

        /// <summary>Un fallo que esta version corrige. Solo se le ensena a quien lo padecia en su equipo.</summary>
        public class Arreglo
        {
            public string Texto;
            public Func<bool> LoTuvo;
            public Arreglo(string texto, Func<bool> loTuvo) { Texto = texto; LoTuvo = loTuvo; }
        }

        /// <summary>
        /// Fallos corregidos en esta version. Cada uno sabe mirar en lo que tiene apuntado el programa si de verdad le paso aqui:
        /// al que no le pasaba, no se le ensena, para que la hoja sea corta y hable solo de lo suyo.
        /// </summary>
        public static readonly Arreglo[] Arreglos = {
            new Arreglo("Con el cliente de LoL abierto se cerraba una y otra vez el Edge que mantiene la barra de juegos de Windows. Se vuelve a abrir solo al medio minuto, y mientras tanto el cliente iba a tirones. Ahora sigue abierto y cede el paso.", delegate { return Veces("registro.txt", "Cerrado Microsoft Edge (") > 1 && Veces("registro.txt", "Edge para Game Bar") > 0; }),          // Microsoft pone un espacio duro detras de su nombre
            new Arreglo("La revisión decía «se apagó de golpe mientras dormía» de cualquier apagado que no terminó bien. Ahora distingue uno de otro y da los pasos de cada caso.", delegate { return Veces("codigo.txt", "mientras dormía") > 0; }),
            new Arreglo("La revisión daba por grave un fallo de Vanguard aunque después se hubiera jugado con normalidad.", delegate { return Veces("codigo.txt", "Vanguard falló") > 0; }),
            new Arreglo("Como causa de los tirones salía «" + Historia.RELLENO + "», que no explica nada. Ahora, si no se sabe, no se da ninguna.", delegate { return Veces("registro.txt", Historia.RELLENO) > 0; }),
            new Arreglo("Una actualización que fallaba se volvía a intentar sin parar y llenaba el registro.", delegate { return Veces("registro.txt", "No se pudo instalar la actualización") > 3; }),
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

        /// <summary>Cuantas lineas de ese archivo del programa dicen eso. Si no existe, falla: no le paso.</summary>
        static int Veces(string archivo, string que) { return Array.FindAll(File.ReadAllLines(Path.Combine(Datos.Carpeta, archivo), Encoding.UTF8), delegate(string l) { return l.Contains(que); }).Length; }

        // ---------------------------------------------------------------- actualizarse
        const string INTENTO = "actualizar intento", LANZADO = "|instalador";
        static readonly HashSet<string> dichos = new HashSet<string>();
        /// <summary>La version que no se instala sola: se cerro con un error al abrirla, o la persona volvio a una de antes.</summary>
        public static string Mala { get { return Datos.Texto("versión mala", ""); } set { Datos.Poner("versión mala", value); } }

        /// <summary>
        /// Baja la version nueva de la pagina del programa y la instala encima. Solo se hace con el PC libre, nunca jugando.
        /// true si acaba de empezar o sigue en ello; false si no hay nada que hacer o aun no toca repetir.
        /// </summary>
        public static bool Actualizarse()
        {
            // Lo que se instalo para todo el equipo solo lo cambia un administrador: sin permiso se cerraria para nada.
            bool puede = Instalacion.Instalada != null && (Datos.EsAdmin || !Instalacion.ParaTodos);
            return Empezar(puede ? Nueva : null, DateTime.UtcNow, Traer);
        }

        /// <param name="trabajo">Baja e instala esa version. Va en otro hilo.</param>
        public static bool Empezar(string nueva, DateTime ahora, Action<string> trabajo)
        {
            string intento = Datos.Texto(INTENTO, "");
            if (bajando == 1 || Instalando(intento, ahora)) return true;
            if (!Toca(nueva, Mala, intento, ahora)) return false;
            if (Interlocked.Exchange(ref bajando, 1) == 1) return true;
            Datos.Poner(INTENTO, nueva + "|" + ahora.Ticks);         // al empezar: asi cuenta tambien lo que se corte a medias
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { trabajo(nueva); }
                catch (Exception e)
                {
                    string mal = "No se pudo instalar la actualización: " + e.GetBaseException().Message.TrimEnd('.', ' ') + ". Se probará más tarde; también se puede descargar desde el panel.";
                    if (dichos.Add(mal)) Datos.Anotar(mal);          // el mismo fallo se cuenta una vez, no cada hora
                }
                finally { bajando = 0; }
            });
            return true;
        }

        /// <summary>Minutos desde el ultimo intento, o -1. Se apunta «version|cuando», y «|instalador» si se llego a abrir.</summary>
        static double Hace(string intento, DateTime ahora)
        {
            string[] t = intento.Split('|');
            long n;
            return t.Length > 1 && long.TryParse(t[1], out n) ? (ahora.Ticks - n) / (double)TimeSpan.TicksPerMinute : -1;
        }

        /// <summary>El instalador se abrio hace nada: estara cerrando este programa.</summary>
        public static bool Instalando(string intento, DateTime ahora) { double m = Hace(intento, ahora); return intento.EndsWith(LANZADO) && m >= 0 && m < 2; }

        /// <summary>
        /// Si hay que intentarlo. Lo que no se pudo bajar se repite a la hora. Si el instalador se abrio y seguimos en la version
        /// vieja, algo le pasa: al dia siguiente, o cada poco se cerraria y se volveria a abrir el programa.
        /// </summary>
        public static bool Toca(string nueva, string mala, string intento, DateTime ahora)
        {
            if (nueva == null || nueva == mala) return false;
            double m = Hace(intento, ahora);
            return !intento.StartsWith(nueva + "|") || m < 0 || m >= (intento.EndsWith(LANZADO) ? 24 * 60 : 60);
        }

        static void Traer(string nueva)
        {
            try { Preguntar(); } catch (Exception) { }               // lo que se sabe puede ser de hace horas
            nueva = Nueva;
            if (nueva == null || nueva == Mala) return;              // se ha retirado
            Lanzar(Bajar(DESCARGA, Raiz, huella), nueva);
        }

        /// <summary>Abre el instalador recien bajado, que cierra este programa y pone el nuevo.</summary>
        public static void Lanzar(string f, string nueva)
        {
            string cuando = nueva + "|" + DateTime.UtcNow.Ticks;
            Datos.Anotar("Instalando la versión " + nueva + ".");
            Datos.Poner(INTENTO, cuando + LANZADO);                  // antes de abrirlo: lo primero que hace es cerrar este programa
            ProcessStartInfo i = new ProcessStartInfo(f, "--instalar --abrir");
            i.UseShellExecute = true; i.WorkingDirectory = Environment.SystemDirectory;
            try { using (Process.Start(i)) { } }
            catch (Exception) { Datos.Poner(INTENTO, cuando); Tirar(Path.GetDirectoryName(f)); throw; }
        }

        /// <summary>Con permisos altos, donde solo escribe un administrador: en la temporal, otro programa podria cambiar lo bajado antes de abrirlo.</summary>
        static string Raiz { get { return Datos.EsAdmin ? Datos.Carpeta : Path.GetTempPath(); } }

        /// <summary>Baja el instalador a una carpeta nueva y da su ruta. Si lo que llega no vale, lo borra y da error.</summary>
        public static string Bajar(string direccion, string raiz, string huella)
        {
            string d = Path.Combine(raiz, BAJADA + Guid.NewGuid().ToString("N")), f = Path.Combine(d, ARCHIVO);
            try
            {
                Directory.CreateDirectory(d);
                using (WebClient w = new WebClient())
                {
                    w.Headers.Add("User-Agent", Instalacion.ID);
                    w.DownloadFile(direccion, f);
                }
                string no = NoVale(f, huella);
                if (no != null) throw new IOException(no);
                return f;
            }
            catch (Exception) { Tirar(d); throw; }
        }

        /// <summary>Por que no se puede abrir lo bajado, o null: tiene que ser igual a lo publicado, este mismo programa y mas nuevo que el puesto.</summary>
        /// <param name="huella">SHA-256 de lo publicado. null si GitHub no la da.</param>
        public static string NoVale(string f, string huella)
        {
            if (huella != null)
                using (SHA256CryptoServiceProvider s = new SHA256CryptoServiceProvider())
                using (FileStream l = File.OpenRead(f))
                    if (!huella.Equals(BitConverter.ToString(s.ComputeHash(l)).Replace("-", ""), StringComparison.OrdinalIgnoreCase)) return "lo que se ha bajado no es igual a lo publicado en GitHub";
            return FileVersionInfo.GetVersionInfo(f).ProductName != Datos.NOMBRE || MasNueva(f) == null ? "lo que se ha bajado no es la versión nueva de este programa" : null;
        }

        /// <summary>La version de ese .exe si es mas nueva que esta, o null. Solo cuentan los dos primeros numeros: los otros cambian en cada compilacion.</summary>
        public static string MasNueva(string exe)
        {
            Version v = Instalacion.VersionDe(exe);
            return v != null && v > mia ? v.ToString() : null;
        }

        static void Tirar(string d) { try { Directory.Delete(d, true); } catch (Exception) { } }

        /// <summary>Al abrir el programa: fuera lo que quedo de la ultima actualizacion.</summary>
        public static void Limpiar()
        {
            // Lo puso el instalador para que una version de antes no se actualizase sola. Con esta ya hay a donde seguir.
            if (Datos.Texto("actualizarse", "") == "espera") Datos.Poner("actualizarse", true);
            // El instalador sigue vivo un rato, mirando si esta version funciona. El .exe de antes, cuando ya se ve que si.
            new Thread(delegate() { Limpiar(Raiz, Assembly.GetExecutingAssembly().Location, 30000, 300000); }) { IsBackground = true }.Start();
        }

        /// <param name="esperas">Lo que se espera antes de cada pasada. El .exe de antes se borra tras la ultima.</param>
        public static void Limpiar(string raiz, string exe, params int[] esperas)
        {
            try
            {
                string[] viejas = Directory.GetDirectories(raiz, BAJADA + "*");          // las de ahora: la que se baje luego no se toca
                foreach (int ms in esperas) { Thread.Sleep(ms); foreach (string d in viejas) Tirar(d); }
                Instalacion.Fuera(exe + Instalacion.ANTERIOR);
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- mirar si hay otra
        public static void Mirar() { ThreadPool.QueueUserWorkItem(delegate { try { Preguntar(); Supo = true; } catch (Exception) { } }); }       // sin internet no pasa nada
        /// <summary>Se ha podido preguntar. Recien encendido el PC aun puede no haber internet: hasta entonces se mira mas a menudo.</summary>
        public static volatile bool Supo;

        static void Preguntar()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + REPO + "/releases/latest");
            r.UserAgent = Instalacion.ID; r.Timeout = r.ReadWriteTimeout = 15000;
            using (WebResponse s = r.GetResponse())
            using (StreamReader l = new StreamReader(s.GetResponseStream()))
            {
                string h;
                Version v = Leer(l.ReadToEnd(), out h);
                if (v == null) return;
                huella = h; Nueva = v > mia ? v.ToString() : null;
            }
        }

        /// <summary>De la respuesta de GitHub, la version publicada (o null) y la huella del instalador, si la trae.</summary>
        public static Version Leer(string json, out string huella)
        {
            huella = null;
            Dictionary<string, object> r = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            Match m = Regex.Match(T(r, "tag_name"), @"^v(\d{1,5})\.(\d{1,5})");
            if (!m.Success) return null;
            object l;
            if (r.TryGetValue("assets", out l) && l is object[])
                foreach (object a in (object[])l)
                {
                    Dictionary<string, object> x = a as Dictionary<string, object>;
                    Match h = Regex.Match(T(x, "digest"), "^sha256:([0-9a-fA-F]{64})$");
                    if (T(x, "name") == ARCHIVO && h.Success) huella = h.Groups[1].Value;
                }
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        }
        static string T(Dictionary<string, object> r, string k) { object v; return r != null && r.TryGetValue(k, out v) ? v as string ?? "" : ""; }
    }
}