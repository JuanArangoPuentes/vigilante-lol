using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>Carpeta de datos, ajustes y registro de actividad.</summary>
    static class Datos
    {
        public const string NOMBRE = "Panas crew game boost";
        public static readonly bool EsAdmin;
        public static readonly string Carpeta;
        static readonly object candado = new object();
        static readonly Dictionary<string, string> ajustes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> cerrar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> conservar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Listas aparte para un juego concreto, cuando el usuario quiere una distinta para cada uno.
        static readonly Dictionary<string, HashSet<string>> suyas = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        public static event Action<string> Anotado;
        /// <summary>Con true solo se anota lo que se haria; no se cierra ni se cambia nada.</summary>
        public static bool Simular;

        static Datos()
        {
            EsAdmin = Permisos.Admin;

            string otra = Environment.GetEnvironmentVariable("PANAS_DATOS");
            // Con permisos altos, los datos van donde un usuario normal no puede plantar ni cambiar nada.
            Carpeta = EsAdmin ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), NOMBRE + @"\datos")
                : !string.IsNullOrEmpty(otra) ? otra
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), NOMBRE + @"\datos");
            Simular = !EsAdmin && Environment.GetEnvironmentVariable("PANAS_SIMULAR") == "1";
            if (!Permisos.PuedeSubir) try { Directory.CreateDirectory(Carpeta); } catch { }       // sin carpeta no se puede apuntar, y sin apuntar no se cambia nada
            try { Leer(); } catch { }
        }

        static void Leer()
        {
            string f = Path.Combine(Carpeta, "ajustes.txt");
            if (!File.Exists(f)) return;
            foreach (string l in File.ReadAllLines(f, Encoding.UTF8))
            {
                int i = l.IndexOf('=');
                if (i <= 0) continue;
                string k = l.Substring(0, i), v = l.Substring(i + 1);
                if (k == "cerrar") cerrar.Add(v);
                else if (k == "conservar") conservar.Add(v);
                else if (k.StartsWith("cerrar ", StringComparison.Ordinal) || k.StartsWith("conservar ", StringComparison.Ordinal)) Lista(k).Add(v);
                else ajustes[k] = v;
            }
        }

        static void Guardar()
        {
            List<string> l = new List<string>();
            foreach (KeyValuePair<string, string> a in ajustes) l.Add(a.Key + "=" + a.Value);
            foreach (string c in cerrar) l.Add("cerrar=" + c);
            foreach (string c in conservar) l.Add("conservar=" + c);
            foreach (KeyValuePair<string, HashSet<string>> s in suyas) foreach (string c in s.Value) l.Add(s.Key + "=" + c);
            string f = Path.Combine(Carpeta, "ajustes.txt");
            try
            {
                File.WriteAllLines(f + ".nuevo", l.ToArray(), Encoding.UTF8);
                if (File.Exists(f)) File.Replace(f + ".nuevo", f, null); else File.Move(f + ".nuevo", f);
            }
            catch (Exception e) { Anotar("No se pudieron guardar los ajustes: " + e.Message); }
        }

        /// <summary>El usuario quiere una lista de programas distinta para cada juego.</summary>
        public static bool PorJuego { get { return Si("por juego", false); } }

        /// <summary>La lista guardada con ese nombre ("cerrar lol", "conservar lol"...). Se crea si no estaba.</summary>
        static HashSet<string> Lista(string clave)
        {
            HashSet<string> s;
            if (!suyas.TryGetValue(clave, out s)) suyas[clave] = s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return s;
        }

        /// <summary>
        /// Lo que el usuario decidio para un programa: true cerrar, false conservar, null nada. Con una lista por
        /// juego, lo que diga la del juego elegido manda; si ahi no dice nada, vale lo decidido para todos.
        /// </summary>
        public static bool? Decision(string nombre)
        {
            string juego = PorJuego ? Juegos.Clave : null;
            lock (candado)
            {
                if (juego != null)
                {
                    if (Lista("conservar " + juego).Contains(nombre)) return false;
                    if (Lista("cerrar " + juego).Contains(nombre)) return true;
                }
                if (conservar.Contains(nombre)) return false;
                if (cerrar.Contains(nombre)) return true;
                return null;
            }
        }
        /// <param name="valor">true cerrar, false conservar, null lo que diga el programa.</param>
        public static void Decidir(string nombre, bool? valor)
        {
            string juego = PorJuego ? Juegos.Clave : null;
            lock (candado)
            {
                if (juego != null)
                {
                    Lista("cerrar " + juego).Remove(nombre); Lista("conservar " + juego).Remove(nombre);
                    if (valor == true) Lista("cerrar " + juego).Add(nombre);
                    if (valor == false) Lista("conservar " + juego).Add(nombre);
                    Guardar();
                    return;
                }
                cerrar.Remove(nombre); conservar.Remove(nombre);
                if (valor == true) cerrar.Add(nombre);
                if (valor == false) conservar.Add(nombre);
                Guardar();
            }
        }

        public static string Texto(string k, string defecto)
        {
            string v;
            lock (candado) return ajustes.TryGetValue(k, out v) ? v : defecto;
        }
        public static bool Si(string k, bool defecto) { return Texto(k, defecto ? "1" : "0") == "1"; }
        public static void Poner(string k, object v)
        {
            lock (candado)
            {
                ajustes[k] = v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture);
                Guardar();
            }
        }

        public static string RutaRegistro { get { return Path.Combine(Carpeta, "registro.txt"); } }

        public static void Anotar(string texto)
        {
            string l = DateTime.Now.ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture) + "  " + texto;
            lock (candado)
            {
                try
                {
                    FileInfo f = new FileInfo(RutaRegistro);
                    if (f.Exists && f.Length > 512 * 1024)
                    {
                        string[] t = File.ReadAllLines(RutaRegistro, Encoding.UTF8);
                        File.WriteAllLines(RutaRegistro, new List<string>(t).GetRange(t.Length / 2, t.Length - t.Length / 2).ToArray(), Encoding.UTF8);
                    }
                    File.AppendAllText(RutaRegistro, l + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
            Action<string> a = Anotado;
            if (a != null) a(l);
        }
    }

    /// <summary>
    /// Todo cambio se apunta en disco ANTES de hacerlo. Si el programa muere o se va la luz, al volver
    /// a abrirse lo devuelve a su sitio. Los "temporales" se deshacen al acabar la partida; los
    /// "permanentes", solo si el usuario pulsa Deshacer todo.
    /// </summary>
    static class Cambios
    {
        static readonly object candado = new object();
        static string Ruta(bool temporal) { return Path.Combine(Datos.Carpeta, temporal ? "temporal.txt" : "permanente.txt"); }

        public static List<string[]> Lista(bool temporal)
        {
            List<string[]> r = new List<string[]>();
            lock (candado)
            {
                if (File.Exists(Ruta(temporal)))
                    foreach (string l in File.ReadAllLines(Ruta(temporal), Encoding.UTF8))
                    {
                        string[] c = l.Split('\t');
                        if (c.Length == 3) r.Add(c);
                    }
            }
            return r;
        }

        /// <summary>Apunta como estaba algo. Si ya estaba apuntado se respeta el primero, que es el original.</summary>
        public static void Apuntar(bool temporal, string tipo, string que, string antes)
        {
            lock (candado)
            {
                foreach (string[] c in Lista(temporal)) if (c[0] == tipo && c[1] == que) return;
                File.AppendAllText(Ruta(temporal), tipo + "\t" + que + "\t" + antes + "\r\n", Encoding.UTF8);
            }
        }

        /// <summary>
        /// Borra del diario lo que ya se devolvio. Lee y escribe dentro del candado: lo que otro hilo apunte o quite
        /// mientras tanto se conserva.
        /// </summary>
        public static void Quitar(bool temporal, List<string[]> hechos)
        {
            lock (candado)
            {
                List<string[]> l = Lista(temporal);
                l.RemoveAll(delegate(string[] c) { return hechos.Exists(delegate(string[] h) { return h[0] == c[0] && h[1] == c[1] && h[2] == c[2]; }); });
                Quedan(temporal, l);
            }
        }

        /// <summary>Lo apuntado de un tipo y para una cosa, o null.</summary>
        public static string[] Buscar(bool temporal, string tipo, string que)
        {
            return Lista(temporal).Find(delegate(string[] c) { return c[0] == tipo && c[1] == que; });
        }

        /// <summary>Deja apuntado solo lo que no se pudo deshacer, para reintentarlo.</summary>
        public static void Quedan(bool temporal, List<string[]> pendientes)
        {
            lock (candado)
            {
                if (pendientes.Count == 0) { File.Delete(Ruta(temporal)); return; }
                List<string> l = new List<string>();
                foreach (string[] c in pendientes) l.Add(string.Join("\t", c));
                File.WriteAllLines(Ruta(temporal), l.ToArray(), Encoding.UTF8);
            }
        }

        /// <summary>Cambia un valor del registro del usuario guardando el anterior.</summary>
        public static void Registro(string clave, string nombre, object valor, RegistryValueKind tipo)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(clave))
            {
                object antes = k.GetValue(nombre);
                string a = antes == null ? "nada" : antes is int ? "n:" + ((int)antes).ToString(CultureInfo.InvariantCulture)
                    : antes is byte[] ? "b:" + Convert.ToBase64String((byte[])antes) : "t:" + antes;
                Apuntar(false, "registro:" + Instalacion.Usuario, clave + "|" + nombre, a);
                k.SetValue(nombre, valor, tipo);
            }
        }

        public static void DeshacerRegistro(string que, string antes)
        {
            int i = que.IndexOf('|');           // el nombre puede llevar barras (rutas de .exe)
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(que.Substring(0, i)))
            {
                string n = que.Substring(i + 1);
                if (antes == "nada") k.DeleteValue(n, false);
                else if (antes.StartsWith("n:")) k.SetValue(n, int.Parse(antes.Substring(2), CultureInfo.InvariantCulture), RegistryValueKind.DWord);
                else if (antes.StartsWith("b:")) k.SetValue(n, Convert.FromBase64String(antes.Substring(2)), RegistryValueKind.Binary);
                else k.SetValue(n, antes.Substring(2), RegistryValueKind.String);
            }
        }
    }
}
