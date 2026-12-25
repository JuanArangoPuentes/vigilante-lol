using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace VigilanteLoL
{
    /// <summary>
    /// La cuenta con la que se usa el programa. Se entra una vez en cada equipo y no se vuelve a pedir. La contraseña no se
    /// guarda ni sale de aqui: al servidor le llega un resumen suyo, y lo que queda en el equipo es una sesion que Windows
    /// cifra para este usuario. Sin conexion vale lo ultimo que se supo.
    /// </summary>
    static class Cuenta
    {
        static readonly object candado = new object();
        static readonly string de = " " + Instalacion.Usuario;                  // cada usuario de Windows, la suya
        static string sesion = "", nombre = "", codigo = "";
        static bool admin, bloqueada;
        static volatile List<string[]> salas = new List<string[]>();
        static volatile int avisos;

        /// <summary>Ha cambiado algo de la cuenta. Llega desde cualquier hilo.</summary>
        public static event Action Cambio;

        public static string Sesion { get { lock (candado) return sesion; } }
        public static string Nombre { get { lock (candado) return nombre; } }
        /// <summary>Distingue a dos personas que se llamen igual. Lo da el servidor.</summary>
        public static string Codigo { get { lock (candado) return codigo; } }
        public static bool Admin { get { lock (candado) return admin; } }
        public static bool Bloqueada { get { lock (candado) return bloqueada; } }
        /// <summary>Sus salas: identificador, nombre y quien mas hay dentro ahora, un nombre por renglon.</summary>
        public static List<string[]> Salas { get { return salas; } }
        /// <summary>Solo para el administrador: cuantas personas esperan un enlace para cambiar su contraseña.</summary>
        public static int Avisos { get { return avisos; } }
        /// <summary>El nombre con el que se entro la ultima vez en este equipo.</summary>
        public static string Anterior { get { return Datos.Texto("cuenta anterior" + de, ""); } }
        /// <summary>Se puede usar el programa: con una cuenta permitida, o mientras no haya servidor publicado.</summary>
        public static bool Vale { get { if (!Sala.Hay) return true; lock (candado) if (sesion != "") return !bloqueada; return SinServidor; } }
        /// <summary>
        /// El servidor no contesta, y en este equipo ya se usaba el programa sin haber tenido nunca una cuenta: sigue
        /// funcionando como hasta ahora, y la cuenta se pide en cuanto conteste. Quien salio de la suya tiene que volver a entrar.
        /// </summary>
        public static bool SinServidor { get { return callado && Sala.Hay && Sesion == "" && Anterior == "" && Datos.Si("aceptada " + Instalacion.Usuario, false); } }
        /// <summary>La ultima vez que se le pregunto algo, el servidor no contesto.</summary>
        public static bool Callado { get { return callado; } }
        static volatile bool callado;

        static Cuenta()
        {
            string[] f = Datos.Texto("cuenta" + de, "").Split('\t');
            if (f.Length != 5) return;
            try { sesion = Encoding.ASCII.GetString(ProtectedData.Unprotect(Convert.FromBase64String(f[0]), null, DataProtectionScope.CurrentUser)); }
            catch (CryptographicException) { return; }                          // de otro equipo o de otro usuario: hay que volver a entrar
            catch (FormatException) { return; }
            nombre = f[1]; codigo = f[2]; admin = f[3] == "1"; bloqueada = f[4] == "1";
        }
        static void Guardar()
        {
            Datos.Poner("cuenta" + de, sesion == "" ? "" : string.Join("\t", new string[] { Convert.ToBase64String(ProtectedData.Protect(Encoding.ASCII.GetBytes(sesion), null, DataProtectionScope.CurrentUser)), nombre, codigo, admin ? "1" : "0", bloqueada ? "1" : "0" }));
        }
        static void Avisar() { Action a = Cambio; if (a != null) a(); }
        /// <summary>Apunta si el servidor contesta. Sin cuenta, de eso puede depender que el programa se use.</summary>
        static void Contesta(bool si)
        {
            bool antes = Vale;
            callado = !si;
            if (Vale == antes) return;
            Datos.Anotar(si ? "El servidor de las cuentas vuelve a contestar: hace falta una cuenta para seguir usando el programa." : "El servidor de las cuentas no contesta. El programa funciona igual; la cuenta se pedirá cuando vuelva.");
            Avisar();
        }

        // ---------------------------------------------------------------- hablar con el servidor
        static string T(Dictionary<string, object> r, string k) { object v; return r.TryGetValue(k, out v) ? v as string : null; }
        static bool Si(Dictionary<string, object> r, string k) { object v; return r.TryGetValue(k, out v) && v is bool && (bool)v; }
        static long N(Dictionary<string, object> r, string k) { object v; return r.TryGetValue(k, out v) && (v is int || v is long || v is decimal) ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : 0; }

        /// <summary>Pide algo y espera la respuesta, asi que nunca desde el hilo de la ventana. Si no contesta, trae «mal» y «sinred».</summary>
        /// <param name="d">Nombre y valor, nombre y valor...</param>
        static Dictionary<string, object> Pedir(string que, params object[] d)
        {
            Dictionary<string, object> m = new Dictionary<string, object>();
            for (int i = 0; i + 1 < d.Length; i += 2) m[(string)d[i]] = d[i + 1];
            string mal = "No hay conexión con el servidor. Hay que revisar internet y probar otra vez.";
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
                JavaScriptSerializer j = new JavaScriptSerializer();
                byte[] b = Encoding.UTF8.GetBytes(j.Serialize(m));
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create(Sala.Web + "/api/" + que);
                r.Method = "POST"; r.ContentType = "application/json"; r.UserAgent = Instalacion.ID; r.Timeout = r.ReadWriteTimeout = 15000; r.ServicePoint.Expect100Continue = false;
                using (Stream s = r.GetRequestStream()) s.Write(b, 0, b.Length);
                using (WebResponse x = r.GetResponse()) using (StreamReader l = new StreamReader(x.GetResponseStream(), Encoding.UTF8))
                {
                    Dictionary<string, object> o = j.DeserializeObject(l.ReadToEnd()) as Dictionary<string, object>;
                    if (o != null) { Contesta(true); return o; }
                }
            }
            catch (WebException e)
            {
                if (e.Response != null) e.Response.Close();
                if (e.Status == WebExceptionStatus.ProtocolError) mal = "El servidor no puede atender ahora mismo. Hay que probar más tarde.";
                if (e.Status == WebExceptionStatus.TrustFailure) mal = "Windows no da por buena la conexión con el servidor. Casi siempre es porque la fecha o la hora del equipo no están bien.";
            }
            catch (Exception) { }                                               // lo que ha llegado no es del servidor: por ejemplo, la pagina de entrada de una wifi publica
            Contesta(false);
            m.Clear(); m["mal"] = mal; m["sinred"] = true;
            return m;
        }

        /// <summary>El nombre como lo va a guardar el servidor (central.js).</summary>
        static string Limpio(string n)
        {
            n = Regex.Replace(n.Normalize(NormalizationForm.FormC), "[\\u0000-\\u001f\\u007f-\\u009f\\u00ad\\u061c\\u180e\\u200b-\\u200f\\u2028-\\u202e\\u2060-\\u206f\\ufeff\\ufff0-\\uffff<>]", "");
            n = Regex.Replace(n, "[ \\u00a0\\u1680\\u2000-\\u200a\\u202f\\u205f\\u3000]+", " ").Trim(' ');
            if (n.Length > 24) n = n.Substring(0, 24);
            return n.Length > 0 && char.IsHighSurrogate(n[n.Length - 1]) ? n.Substring(0, n.Length - 1) : n;
        }

        /// <summary>
        /// Lo que se envia en lugar de la contraseña. Son 600.000 vueltas para que nadie pueda deshacerlo probando, y hace la
        /// misma cuenta la pagina para cambiarla (puertas.js). Mayusculas y tildes del nombre dan igual; solo se pasan a
        /// minusculas de la A a la Z, porque con las letras raras cada sistema tiene su tabla y no saldria lo mismo.
        /// </summary>
        public static string Estirar(string nombre, string clave)
        {
            StringBuilder s = new StringBuilder("panas-cuenta:");
            foreach (char c in nombre.Normalize(NormalizationForm.FormKD)) if (c < 0x300 || c > 0x36F) s.Append(c >= 'A' && c <= 'Z' ? (char)(c + 32) : c);
            byte[] c8 = Encoding.UTF8.GetBytes(clave), sal = Encoding.UTF8.GetBytes(s.ToString()), sale = new byte[32];
            IntPtr con; int mal = Nativo.BCryptOpenAlgorithmProvider(out con, "SHA256", null, 8);          // lo hace Windows: unas ocho veces mas rapido que .NET
            if (mal == 0) try { mal = Nativo.BCryptDeriveKeyPBKDF2(con, c8, c8.Length, sal, sal.Length, 600000, sale, sale.Length, 0); } finally { Nativo.BCryptCloseAlgorithmProvider(con, 0); }
            if (mal != 0) throw new CryptographicException("Windows no ha podido preparar la contraseña (" + mal.ToString("X8") + ").");
            return BitConverter.ToString(sale).Replace("-", "").ToLowerInvariant();
        }

        // ---------------------------------------------------------------- entrar y salir
        /// <summary>Entra con la cuenta, o la crea. Devuelve por que no, o null.</summary>
        public static string Entrar(string quien, string clave, bool nueva)
        {
            string n;
            try { n = Limpio(quien); } catch (ArgumentException) { return "Ese nombre no se puede usar."; }
            if (n.Length < 2) return "El nombre tiene que tener al menos 2 letras.";
            if (clave.Length < 4) return "La contraseña tiene que tener al menos 4 caracteres.";
            Dictionary<string, object> r = Pedir(nueva ? "registrar" : "entrar", "nombre", n, "clave", Estirar(n, clave));
            if (T(r, "sesion") == null) return T(r, "mal") ?? "El servidor no ha contestado bien. Hay que probar otra vez.";
            Sala.PonerListas(null);                                             // las de quien estuviera antes; las suyas llegan enseguida
            long marca = Sala.Recuperar(T(r, "codigo") ?? "");                  // o las que no llegaron a subirse la ultima vez que salio
            lock (candado)
            {
                sesion = T(r, "sesion"); nombre = T(r, "nombre") ?? n; codigo = T(r, "codigo") ?? ""; admin = Si(r, "admin"); bloqueada = false;
                Guardar(); Datos.Poner("cuenta anterior" + de, nombre); Datos.Poner("listas de" + de, Math.Max(0, marca)); Datos.Poner("listas por subir" + de, marca >= 0);
            }
            Datos.Anotar(nueva ? "Cuenta creada: " + nombre + "." : "Se ha entrado con la cuenta " + nombre + ".");
            Latir();
            Avisar();
            return null;
        }

        /// <summary>Avisa al administrador de que hace falta un enlace para cambiar la contraseña.</summary>
        public static string Olvido(string quien) { return T(Pedir("olvido", "nombre", quien), "mal"); }

        public static void Salir()
        {
            string s = Sesion;
            Subir();
            Pedir("salir", "sesion", s);
            Olvidar();
            Datos.Anotar("Se ha salido de la cuenta.");
            Avisar();
        }
        static void Olvidar()
        {
            if (Datos.Si("listas por subir" + de, false)) { Sala.Apartar(Codigo, Marca); Datos.Poner("listas por subir" + de, false); }
            lock (candado) { sesion = nombre = codigo = ""; admin = bloqueada = false; salas = new List<string[]>(); avisos = 0; Guardar(); }
            Sala.PonerListas(null); Sala.Cerrar();
        }

        // ---------------------------------------------------------------- señales de vida
        static Timer reloj;
        static int latiendo;
        static volatile bool otra;
        static int ultima = Environment.TickCount - 999999;
        /// <summary>Cada cinco minutos, y al abrir: asi el administrador ve quien esta, y el programa se entera de lo que haya cambiado.</summary>
        public static void Empezar() { if (Sala.Hay && reloj == null) reloj = new Timer(delegate { Latir(); }, null, 1000, 300000); }
        public static void Pronto() { if (Sala.Hay) ThreadPool.QueueUserWorkItem(delegate { Latir(); }); }
        /// <summary>Lo mismo, si hace ya esos segundos que no se pregunta.</summary>
        public static void Pronto(int cada) { if (unchecked((uint)(Environment.TickCount - ultima)) >= cada * 1000) { ultima = Environment.TickCount; Pronto(); } }

        /// <summary>Sin cuenta tambien se pregunta: asi se sabe si el servidor contesta. Devuelve null si la cuenta vale, o por que no.</summary>
        /// <param name="espera">Lo ha pedido la persona: si ya se esta preguntando, se espera y se pregunta otra vez.</param>
        public static string Latir(bool espera = false)
        {
            // Si justo ahora se esta preguntando, esa respuesta puede ser de antes de lo que ha cambiado: al acabar se pregunta otra vez.
            while (Interlocked.Exchange(ref latiendo, 1) == 1) { if (espera) Thread.Sleep(100); else { otra = true; Thread.MemoryBarrier(); if (latiendo == 1) return null; } }
            string mal;
            try { otra = false; ultima = Environment.TickCount; mal = Preguntar(); } finally { Interlocked.Exchange(ref latiendo, 0); }
            return otra ? Latir(espera) : mal;
        }
        static string Preguntar()
        {
            string s = Sesion;
            Dictionary<string, object> r = s == "" ? Pedir("latido", "sesion", s) : Pedir("latido", "sesion", s, "version", Novedades.Version, "sala", Sala.Donde);
            if (Si(r, "sinred")) return T(r, "mal");
            if (s == "" || s != Sesion) return null;
            bool antes = Bloqueada;
            if (Si(r, "fuera"))
            {
                if (!Si(r, "bloqueada")) { Olvidar(); Datos.Anotar("La cuenta ya no está abierta en este equipo: hay que volver a entrar."); Avisar(); return "Hay que volver a entrar."; }
                if (antes) return "La cuenta sigue bloqueada.";
                lock (candado) { bloqueada = true; Guardar(); }
                Sala.Cerrar(); Datos.Anotar("El administrador ha bloqueado esta cuenta."); Avisar();
                return "El administrador ha bloqueado esta cuenta.";
            }
            if (T(r, "nombre") == null) return "El servidor no ha contestado bien. Hay que probar otra vez.";
            List<string[]> l = new List<string[]>();
            object x; object[] todas = r.TryGetValue("salas", out x) ? x as object[] : null;
            foreach (object o in todas ?? new object[0]) { Dictionary<string, object> q = o as Dictionary<string, object>; if (q != null && T(q, "id") != null) l.Add(new string[] { T(q, "id"), T(q, "nombre") ?? "Sala", Nombres(q, "dentro") }); }
            string era;
            lock (candado)
            {
                era = nombre + codigo + admin + bloqueada + avisos + Junta(salas);
                nombre = T(r, "nombre"); codigo = T(r, "codigo") ?? codigo; admin = Si(r, "admin"); bloqueada = false; avisos = (int)N(r, "avisos"); salas = l;
                if (era == nombre + codigo + admin + bloqueada + avisos + Junta(l)) era = null; else Guardar();
            }
            if (antes) Datos.Anotar("La cuenta vuelve a estar permitida.");
            if (era != null) Avisar();
            if (Datos.Si("listas por subir" + de, false)) Subir(); else if (N(r, "listas") > Marca) Bajar();
            return null;
        }
        static string Nombres(Dictionary<string, object> r, string k)
        {
            object v; object[] l = r.TryGetValue(k, out v) ? v as object[] : null;
            return l == null ? "" : string.Join("\n", Array.ConvertAll<object, string>(l, delegate(object o) { return o as string ?? ""; }));
        }
        static string Junta(List<string[]> l) { return string.Join("|", l.ConvertAll(delegate(string[] s) { return s[0] + s[1]; }).ToArray()); }

        // ---------------------------------------------------------------- salas
        /// <summary>Con el codigo que da el administrador. Devuelve por que no, o null.</summary>
        public static string Unirse(string cual, out string[] sala)
        {
            Dictionary<string, object> r = Pedir("unirse", "sesion", Sesion, "codigo", cual);
            object x; Dictionary<string, object> s = r.TryGetValue("sala", out x) ? x as Dictionary<string, object> : null;
            sala = s == null ? null : new string[] { T(s, "id"), T(s, "nombre") ?? "Sala" };
            if (sala == null || sala[0] == null) { sala = null; return T(r, "mal") ?? "El servidor no ha contestado bien. Hay que probar otra vez."; }
            Latir();
            return null;
        }

        // ---------------------------------------------------------------- las listas de canciones van con la cuenta
        static long Marca { get { long n; return long.TryParse(Datos.Texto("listas de" + de, "0"), NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : 0; } }
        static Timer subir;
        /// <summary>La ventana ha cambiado las listas. Se suben un poco despues, por si vienen mas cambios seguidos.</summary>
        public static void ListasCambiadas()
        {
            Datos.Poner("listas por subir" + de, true);
            lock (candado) { if (subir == null) subir = new Timer(delegate { Subir(); }, null, 3000, Timeout.Infinite); else subir.Change(3000, Timeout.Infinite); }
        }
        static void Subir()
        {
            string s = Sesion, l = Sala.Listas;
            if (s == "" || !Datos.Si("listas por subir" + de, false)) return;
            Dictionary<string, object> r = Pedir("guardar", "sesion", s, "listas", l, "desde", Marca);
            long n = N(r, "cuando"); string juntas = T(r, "listas");
            if (n == 0 || s != Sesion) return;                                  // se vuelve a intentar en la siguiente señal
            bool quietas = Sala.Listas == l;
            // Tambien se habian cambiado en otro equipo, y vuelven juntas. Si mientras tanto han cambiado aqui, se juntan a la siguiente.
            if (juntas != null) { if (!quietas) return; Sala.PonerListas(juntas); }
            Datos.Poner("listas de" + de, n);
            if (quietas) Datos.Poner("listas por subir" + de, false);
        }
        static void Bajar()
        {
            string s = Sesion;
            Dictionary<string, object> r = Pedir("traer", "sesion", s);
            string l = T(r, "listas");
            if (l == null || s != Sesion || Datos.Si("listas por subir" + de, false)) return;
            Sala.PonerListas(l); Datos.Poner("listas de" + de, N(r, "cuando"));
        }
    }
}
