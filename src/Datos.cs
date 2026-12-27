using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace VigilanteLoL
{
    static class Frase
    {
        /// <summary>«1 vez», «3 veces».</summary>
        public static string N(double n, string uno, string varios) { return n + " " + (n == 1 ? uno : varios); }
    }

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
        // Lo que ha puesto este proceso: los ajustes y, por juego y programa, lo decidido en las listas.
        static readonly HashSet<string> mios = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, bool?> decidido = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        static bool leido;                                      // ya se leyo el archivo entero: antes no se escribe encima
        public static event Action<string> Anotado;
        /// <summary>Con true solo se anota lo que se haria; no se cierra ni se cambia nada.</summary>
        public static bool Simular;
        /// <summary>En las pruebas solo se escribe en los juegos que ponen ellas en su carpeta, nunca en los de verdad.</summary>
        public static bool Ajeno(string ruta) { return Simular && !Path.GetFullPath(ruta).StartsWith(Path.GetFullPath(Carpeta) + @"\", StringComparison.OrdinalIgnoreCase); }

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
            if (!Releer(20) && !Permisos.PuedeSubir) Anotar("No se pudieron leer los ajustes: los tiene cogidos otro programa. Se probará otra vez al guardar.");
        }

        /// <summary>Lo que hay en el disco, con lo de este proceso encima. Puede tenerlo cogido un instante otro programa: se espera.</summary>
        static bool Releer(int veces)
        {
            for (int i = 0; ; i++)
            {
                try { Leer(i >= veces); return leido = true; }
                catch (Exception) { if (i >= veces) return false; System.Threading.Thread.Sleep(100); }
            }
        }

        static void Leer(bool ultima)
        {
            string f = Path.Combine(Carpeta, "ajustes.txt"), n = File.Exists(f) ? null : Suelto(f);
            // Se esta cambiando ahora mismo por el nuevo, o la luz se fue a medio cambiarlo. Si no vuelve, vale el nuevo: se escribio entero antes.
            if (n != null) { if (!ultima) throw new FileNotFoundException(); File.Move(n, f); }
            string[] t = File.Exists(f) ? File.ReadAllLines(f, Encoding.UTF8) : new string[0];
            if (t.Length == 0 && leido) return;                 // se ha borrado con el programa abierto: vale lo que se sabe
            cerrar.Clear(); conservar.Clear(); suyas.Clear();
            foreach (string l in t)
            {
                int i = l.IndexOf('=');
                if (i <= 0) continue;
                string k = l.Substring(0, i), v = l.Substring(i + 1);
                if (k == "cerrar") cerrar.Add(v);
                else if (k == "conservar") conservar.Add(v);
                else if (k.StartsWith("cerrar ", StringComparison.Ordinal) || k.StartsWith("conservar ", StringComparison.Ordinal)) Lista(k).Add(v);
                else if (!mios.Contains(k)) ajustes[k] = v;
            }
            foreach (KeyValuePair<string, bool?> d in decidido) { int i = d.Key.IndexOf('\t'); Apuntado(d.Key.Substring(0, i), d.Key.Substring(i + 1), d.Value); }
        }

        /// <summary>El ultimo archivo nuevo que se quedo sin poner en su sitio, o null.</summary>
        static string Suelto(string f)
        {
            string r = null;
            if (Directory.Exists(Carpeta)) foreach (string n in Directory.GetFiles(Carpeta, Path.GetFileName(f) + ".*.nuevo")) if (r == null || File.GetLastWriteTimeUtc(n) > File.GetLastWriteTimeUtc(r)) r = n;
            return r;
        }

        /// <summary>Lo decidido para un programa, en la lista de todos o, si se dice cual, en la de un juego.</summary>
        static void Apuntado(string juego, string nombre, bool? valor)
        {
            HashSet<string> si = juego == "" ? cerrar : Lista("cerrar " + juego), no = juego == "" ? conservar : Lista("conservar " + juego);
            si.Remove(nombre); no.Remove(nombre);
            if (valor.HasValue) (valor.Value ? si : no).Add(nombre);
        }

        static void Guardar()
        {
            // Dos usuarios de Windows pueden tener el programa abierto a la vez, con el mismo archivo: lo que haya puesto el otro se queda.
            // Si no hay forma de leerlo no se escribe encima: se perderian las listas. Queda para la proxima vez que se guarde algo.
            if (!Releer(leido ? 3 : 20) && !leido) return;
            List<string> l = new List<string>();
            foreach (KeyValuePair<string, string> a in ajustes) l.Add(a.Key + "=" + a.Value);
            foreach (string c in cerrar) l.Add("cerrar=" + c);
            foreach (string c in conservar) l.Add("conservar=" + c);
            foreach (KeyValuePair<string, HashSet<string>> s in suyas) foreach (string c in s.Value) l.Add(s.Key + "=" + c);
            try { Escribir(Path.Combine(Carpeta, "ajustes.txt"), l); }
            catch (Exception e) { Anotar("No se pudieron guardar los ajustes: " + e.Message); }
        }

        /// <summary>O queda entero el nuevo o queda entero el viejo, tambien si se va la luz: se cambia cuando ya esta en el disco.</summary>
        public static void Escribir(string f, List<string> lineas)
        {
            string n = f + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".nuevo";
            byte[] b = Encoding.UTF8.GetBytes(lineas.Count == 0 ? "" : string.Join("\r\n", lineas.ToArray()) + "\r\n");
            using (FileStream s = new FileStream(n, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(b, 0, b.Length); s.Flush(true); }
            for (int i = 0; ; i++)
            {
                try { if (File.Exists(f)) File.Replace(n, f, null); else File.Move(n, f); return; }
                catch (IOException) { if (i >= 5) { try { File.Delete(n); } catch { } throw; } System.Threading.Thread.Sleep(60); }       // lo tiene cogido otro un instante
            }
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
        public static void Decidir(string nombre, bool? valor) { Dictionary<string, bool?> uno = new Dictionary<string, bool?>(); uno[nombre] = valor; Decidir(uno); }
        /// <summary>Varios de una vez, y un solo guardado.</summary>
        public static void Decidir(Dictionary<string, bool?> cuales)
        {
            if (cuales.Count == 0) return;
            string juego = PorJuego ? Juegos.Clave : "";
            lock (candado)
            {
                foreach (KeyValuePair<string, bool?> c in cuales) { decidido[juego + "\t" + c.Key] = c.Value; Apuntado(juego, c.Key, c.Value); }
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
                ajustes[k] = v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture); mios.Add(k);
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
                if (!File.Exists(Ruta(temporal))) return r;
                string t = File.ReadAllText(Ruta(temporal), Encoding.UTF8);
                // Un corte de luz puede dejar la ultima linea a medias. Se apunta antes de cambiar, asi que ese cambio no llego a hacerse.
                foreach (string l in t.Substring(0, t.LastIndexOf('\n') + 1).Split('\n'))
                {
                    string[] c = l.TrimEnd('\r').Split('\t');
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
                string l = tipo + "\t" + que + "\t" + antes + "\r\n";
                using (FileStream f = new FileStream(Ruta(temporal), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
                {
                    long fin = f.Length;                    // lo que quedara a medias se quita, para que no se tome por bueno
                    for (; fin > 0; fin--) { f.Seek(fin - 1, SeekOrigin.Begin); if (f.ReadByte() == '\n') break; }
                    if (fin < f.Length) f.SetLength(fin);
                    byte[] b = Encoding.UTF8.GetBytes(l);
                    f.Seek(0, SeekOrigin.End); f.Write(b, 0, b.Length);
                    // Los procesos frenados no sobreviven a un apagon: por ellos no se espera al disco, que son muchos y justo al empezar.
                    f.Flush(tipo != "proceso");
                }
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
                Datos.Escribir(Ruta(temporal), pendientes.ConvertAll(delegate(string[] c) { return string.Join("\t", c); }));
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
