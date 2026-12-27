using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.CSharp;

namespace VigilanteLoL
{
    /// <summary>
    /// Que instalar y actualizar no deje a nadie sin programa. Todo pasa en una carpeta propia, con .exe de mentira y un servidor
    /// en este mismo equipo: no toca el programa que haya puesto, ni su registro, ni sus accesos directos, y no ensena ventanas.
    /// </summary>
    static class Actualizar
    {
        const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic, I = BindingFlags.Instance | BindingFlags.NonPublic;
        const string INTENTO = "actualizar intento";
        static int mal;
        static string raiz;

        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) mal++; }
        static bool Falla<T>(Action que) where T : Exception { try { que(); return false; } catch (T) { return true; } }
        static bool Hasta(int segundos, Func<bool> que)
        {
            for (int i = 0; i < segundos * 20; i++) { if (que()) return true; Thread.Sleep(50); }
            return que();
        }
        static string Carpeta(string nombre) { string d = Path.Combine(raiz, nombre); Directory.CreateDirectory(d); return d; }
        static byte[] B(string t) { return Encoding.UTF8.GetBytes(t); }
        static string Hay(string f) { return File.Exists(f) ? File.ReadAllText(f) : null; }
        /// <summary>El .exe, el que se iba a poner y el de antes.</summary>
        static bool Quedan(string exe, string este, string nuevo, string anterior) { return Hay(exe) == este && Hay(exe + ".nuevo") == nuevo && Hay(exe + ".anterior") == anterior; }
        static FileStream Coger(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None); }
        static void Luego(int ms, Action que) { new Thread(delegate() { Thread.Sleep(ms); que(); }) { IsBackground = true }.Start(); }
        static string Diario() { return Hay(Datos.RutaRegistro) ?? ""; }
        static int Veces(string t, string que) { return t.Split(new string[] { que }, StringSplitOptions.None).Length - 1; }

        /// <summary>Un programa de mentira con esa version. Al abrirse deja una linea en «.visto», y luego hace lo que se le diga.</summary>
        internal static byte[] Falso(string version, string cuerpo) { return Falso(version, cuerpo, Datos.NOMBRE); }
        internal static byte[] Falso(string version, string cuerpo, string producto)
        {
            string f = Path.Combine(raiz ?? Datos.Carpeta, Guid.NewGuid().ToString("N") + ".exe");
            CompilerParameters p = new CompilerParameters(new string[0], f);
            p.GenerateExecutable = true; p.CompilerOptions = "/target:winexe";
            CompilerResults r = new CSharpCodeProvider().CompileAssemblyFromSource(p, "using System; using System.IO; using System.Reflection; using System.Threading; [assembly: AssemblyVersion(\"" + version + ".0.0\")] [assembly: AssemblyProduct(\"" + producto
                + "\")] static class F { static int Main(string[] a) { File.AppendAllText(Assembly.GetExecutingAssembly().Location + \".visto\", \"" + version + " \" + string.Join(\"|\", a) + \"\\n\"); " + cuerpo + " } }");
            if (r.Errors.HasErrors) throw new Exception(r.Errors[0].ToString());
            byte[] b = File.ReadAllBytes(f);
            File.Delete(f);
            return b;
        }

        public static int Probar()
        {
            mal = 0;
            raiz = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "actualizar-" + Process.GetCurrentProcess().Id);
            Directory.CreateDirectory(raiz);
            string[] claves = { INTENTO, "versión mala", "novedades", "actualizarse" }, antes = Array.ConvertAll(claves, delegate(string k) { return Datos.Texto(k, k == "actualizarse" ? "1" : ""); });
            foreach (KeyValuePair<string, Action> p in new KeyValuePair<string, Action>[] {
                new KeyValuePair<string, Action>("CAMBIAR EL .EXE", Cambio), new KeyValuePair<string, Action>("COPIAR EL PROGRAMA", Copia), new KeyValuePair<string, Action>("LA CARPETA, ESCRITA DE CUALQUIER FORMA", Carpetas),
                new KeyValuePair<string, Action>("ACCESOS DIRECTOS", Accesos), new KeyValuePair<string, Action>("CADA CUANTO SE INTENTA", Intentos), new KeyValuePair<string, Action>("LO QUE RESPONDE GITHUB", Respuesta),
                new KeyValuePair<string, Action>("BAJAR LA VERSION NUEVA", Descarga), new KeyValuePair<string, Action>("LO QUE QUEDA DE OTRAS VECES", Restos), new KeyValuePair<string, Action>("LA VERSION NUEVA NO FUNCIONA", Caida),
                new KeyValuePair<string, Action>("EL ASISTENTE", Asistente), new KeyValuePair<string, Action>("LO QUE SE CUENTA AL ACTUALIZARSE", Contado) })
            {
                Console.WriteLine(p.Key);
                try { p.Value(); } catch (Exception e) { Console.WriteLine(e); Ver("no falla", false); }
            }
            for (int i = 0; i < claves.Length; i++) Datos.Poner(claves[i], antes[i]);
            for (int i = 0; i < 20 && Directory.Exists(raiz); i++) try { Directory.Delete(raiz, true); } catch (Exception) { Thread.Sleep(500); }          // alguno de mentira puede seguir abierto
            return mal;
        }

        static void Cambio()
        {
            string c = Carpeta("cambio"), exe = Path.Combine(c, Instalacion.EXE);
            Instalacion.Preparar(exe, B("uno"), 0); Instalacion.Cambiar(exe, 0);
            Ver("la primera vez, sin nada que cambiar, también se pone", Quedan(exe, "uno", null, null) && !Instalacion.Volver(exe, 0) && Quedan(exe, "uno", null, null));
            Instalacion.Preparar(exe, B("dos"), 0);
            Ver("mientras se escribe el nuevo, el que hay sigue entero", Quedan(exe, "uno", "dos", null));
            Instalacion.Cambiar(exe, 0);
            Ver("se cambia y queda guardado el de antes", Quedan(exe, "dos", null, "uno"));
            Instalacion.Preparar(exe, B("tres"), 0); Instalacion.Cambiar(exe, 0);
            Ver("con otro guardado de la vez anterior, también", Quedan(exe, "tres", null, "dos"));
            Ver("la vuelta atrás deja el de antes, sin restos", Instalacion.Volver(exe, 0) && Quedan(exe, "dos", null, null));

            FileStream s = Coger(exe);
            Luego(700, s.Dispose);
            Instalacion.Preparar(exe, B("tres"), 0); Instalacion.Cambiar(exe, 6);
            Ver("si otro programa lo tiene cogido un momento, espera", Quedan(exe, "tres", null, "dos"));
            Instalacion.Preparar(exe, B("cuatro"), 0);
            using (Coger(exe)) Ver("si no lo suelta, da error", Falla<IOException>(delegate { Instalacion.Cambiar(exe, 1); }));
            Ver("y sigue el que había", Hay(exe) == "tres");
            File.SetAttributes(exe, FileAttributes.ReadOnly);
            Luego(700, delegate { File.SetAttributes(exe, FileAttributes.Normal); });
            Instalacion.Cambiar(exe, 6);
            Ver("si lo que da un momento es «acceso denegado», también espera", Quedan(exe, "cuatro", null, "tres"));

            // Windows puede dejar el cambio a medias: ya ha guardado el de antes y no ha puesto el nuevo.
            File.Delete(exe); Instalacion.Preparar(exe, B("cinco"), 0); Instalacion.Cambiar(exe, 0);
            Ver("un cambio a medias se termina", Quedan(exe, "cinco", null, "tres"));
            File.Delete(exe); Instalacion.Preparar(exe, B("seis"), 0);
            using (Coger(exe + ".nuevo")) Ver("y si no se puede terminar, vuelve el de antes", Falla<IOException>(delegate { Instalacion.Cambiar(exe, 1); }) && File.Exists(exe));
            Ver("entero", Hay(exe) == "tres");

            // Sin permiso para escribir en la carpeta.
            FileSystemAccessRule no = new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.CreateFiles, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny);
            DirectorySecurity ds = Directory.GetAccessControl(c);
            File.Delete(exe + ".nuevo"); ds.AddAccessRule(no); Directory.SetAccessControl(c, ds);
            Ver("sin permiso da error y no toca nada", Falla<UnauthorizedAccessException>(delegate { Instalacion.Preparar(exe, B("siete"), 0); }) && Quedan(exe, "tres", null, null));
            Luego(700, delegate { ds.RemoveAccessRule(no); Directory.SetAccessControl(c, ds); });
            Instalacion.Preparar(exe, B("siete"), 6);
            Ver("si el permiso falta solo un momento, espera", Quedan(exe, "tres", "siete", null));

            // Abierto en otra sesion de Windows, que no se puede cerrar desde esta.
            File.WriteAllBytes(exe, Falso("1.5", "Thread.Sleep(3000); File.AppendAllText(Assembly.GetExecutingAssembly().Location + \".visto\", \"acaba\"); return 0;"));
            using (Process p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }))
            {
                Hasta(10, delegate { return File.Exists(exe + ".visto"); });
                Instalacion.Cambiar(exe, 0);
                Ver("con el programa abierto también se cambia, y el abierto sigue", Hay(exe) == "siete" && !p.HasExited);
                p.WaitForExit(10000);
            }
        }

        static void Copia()
        {
            string c = Carpeta(@"copia\Panas"), exe = Path.Combine(c, Instalacion.EXE), notas = Path.Combine(c, "mis notas.txt"), otra = Path.Combine(raiz, @"copia\otra");
            int cerrado = 0;
            Action cerrar = delegate { cerrado++; };
            Instalacion.Copiar(c, B("uno"), 0, cerrar);
            File.WriteAllText(notas, "mías");
            Instalacion.Copiar(c, B("dos"), 0, cerrar);
            Ver("copia y guarda el de antes", cerrado == 2 && Quedan(exe, "dos", null, "uno"));
            string visto = null;
            Instalacion.Copiar(c, B("tres"), 0, delegate { visto = Hay(exe) + " " + Hay(exe + ".nuevo"); });
            Ver("no cierra el programa hasta tener el nuevo ya escrito", visto == "dos tres" && Quedan(exe, "tres", null, "dos"));
            cerrado = 0;
            Directory.CreateDirectory(exe + ".nuevo");                       // asi no hay forma de escribirlo, tampoco siendo administrador
            Ver("si no se puede escribir, da error sin haber cerrado nada", Falla<UnauthorizedAccessException>(delegate { Instalacion.Copiar(c, B("cuatro"), 0, cerrar); }) && cerrado == 0 && Hay(exe) == "tres");
            Directory.Delete(exe + ".nuevo");
            using (Coger(exe)) Ver("si falla después de cerrar, da error", Falla<IOException>(delegate { Instalacion.Copiar(c, B("cuatro"), 0, cerrar); }) && cerrado == 1);
            Ver("y queda el que había, sin restos", Quedan(exe, "tres", null, "dos"));
            Ver("si falla en una carpeta nueva, no la deja", Falla<IOException>(delegate { Instalacion.Copiar(otra, B("uno"), 0, delegate { throw new IOException("prueba"); }); }) && !Directory.Exists(otra));
            Instalacion.Vaciar(c, Instalacion.EXE);
            Ver("al quitarlo se van sus tres archivos y se queda lo de la persona", Quedan(exe, null, null, null) && Hay(notas) == "mías");
            File.Delete(notas);
            foreach (string f in new string[] { exe, exe + ".nuevo", exe + ".anterior" }) File.WriteAllText(f, "x");
            Instalacion.Vaciar(c, Instalacion.EXE);
            Ver("y si no hay nada más, también la carpeta", !Directory.Exists(c));
        }

        static void Carpetas()
        {
            string c = Carpeta(@"formas\Panas crew"), exe = Path.Combine(c, Instalacion.EXE), enlace = Path.Combine(raiz, @"formas\enlace"), lejos = Carpeta(@"formas\lejos");
            string[] formas = { c.Replace('\\', '/'), c + "\\", c + "\\\\", c + "/", " " + c + "  ", c.Replace(@"\Panas crew", @"\\Panas crew"), c + @"\.", lejos + @"\..\Panas crew", c.ToLowerInvariant() };
            File.WriteAllText(exe, "uno");
            Ver("todas las formas de escribirla son la misma carpeta", Array.TrueForAll(formas, delegate(string f) { return Instalacion.Normal(f).Equals(c, StringComparison.OrdinalIgnoreCase); }));
            Ver("y todas valen para instalar", Array.TrueForAll(formas, delegate(string f) { return Instalacion.Pega(f) == null; }));
            foreach (string f in formas) Instalacion.Dejar(Path.Combine(f, Instalacion.EXE), exe);
            Ver("escrita de otra forma no se borra el programa recién puesto", Hay(exe) == "uno");
            using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c mklink /J \"" + enlace + "\" \"" + c + "\" >nul") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(10000);
            Instalacion.Dejar(Path.Combine(enlace, Instalacion.EXE), exe);
            Ver("ni si se llega a ella por un enlace", Directory.Exists(enlace) && Hay(exe) == "uno");
            Directory.Delete(enlace);
            string viejo = Path.Combine(lejos, Instalacion.EXE);
            File.WriteAllText(viejo, "x"); File.WriteAllText(viejo + ".anterior", "x"); File.SetLastWriteTimeUtc(viejo, new DateTime(2020, 1, 1));
            Instalacion.Dejar(viejo, exe);
            Ver("al mudarse de verdad, la de antes desaparece", !Directory.Exists(lejos) && Hay(exe) == "uno");

            foreach (string f in new string[] { "", "   ", "C:algo", @"\algo", @"\\servidor\algo", @"C:\", "C:/", @"C:\a<b", @"%TEMP%\Panas", "C:\\a\"b", "Panas" })
                if (Instalacion.Pega(f) == null) Ver("no se puede instalar en «" + f + "»", false);
            string ajena = Carpeta(@"formas\ajena"), rota = Carpeta(@"formas\rota");
            File.WriteAllText(Path.Combine(ajena, "foto.txt"), "x"); File.WriteAllText(Path.Combine(rota, Instalacion.EXE + ".nuevo"), "x");
            Ver("con cosas de otro no vale; con restos de una instalación cortada, sí", Instalacion.Pega(ajena) != null && Instalacion.Pega(rota) == null);
            string siempre = Path.GetDirectoryName(Instalacion.Defecto);
            Ver("«Examinar» no falla con la casilla vacía o rara", Instalacion.Madre("") == siempre && Instalacion.Madre("  ") == siempre && Instalacion.Madre("C:\\a<b") == siempre && Instalacion.Madre("C:\\") == siempre && Instalacion.Madre(c + "/") == Path.GetDirectoryName(c));

            // Al pedir permiso se vuelve a abrir con los mismos argumentos.
            string eco = Path.Combine(Carpeta("argumentos"), "eco.exe");
            File.WriteAllBytes(eco, Falso("1.5", "return 0;"));
            using (Process p = Process.Start(new ProcessStartInfo(eco, Permisos.Junta(new string[] { "--instalar", @"C:\Mis juegos\", @"D:\x\\", "--abrir" })) { UseShellExecute = false })) p.WaitForExit(10000);
            Ver("una carpeta acabada en barra llega entera al pedir permiso", Hay(eco + ".visto") == "1.5 --instalar|C:\\Mis juegos\\|D:\\x\\\\|--abrir\n");
        }

        static void Accesos()
        {
            string c = Carpeta("accesos"), menu = Path.Combine(c, "menu.lnk"), icono = Path.Combine(c, "escritorio.lnk"), exe = Path.Combine(c, Instalacion.EXE);
            DateTime viejo = new DateTime(2020, 1, 1);
            Func<string, bool> igual = delegate(string f) { return File.Exists(f) && File.GetLastWriteTimeUtc(f) == viejo; };
            Instalacion.Accesos(menu, icono, exe, true, true);
            Ver("al instalar se crean los dos", File.Exists(menu) && File.Exists(icono));
            File.SetLastWriteTimeUtc(menu, viejo); File.SetLastWriteTimeUtc(icono, viejo);
            Instalacion.Accesos(menu, icono, exe, true, false);
            Ver("al actualizar se quedan como están", igual(menu) && igual(icono));
            File.Delete(icono);
            Instalacion.Accesos(menu, icono, exe, false, false);
            Ver("el del escritorio no vuelve si se quitó", !File.Exists(icono) && igual(menu));
            File.Delete(menu);
            Instalacion.Accesos(menu, icono, exe, false, false);
            Ver("el del menú Inicio vuelve si falta", File.Exists(menu) && !File.Exists(icono));
            File.SetLastWriteTimeUtc(menu, viejo);
            Instalacion.Accesos(menu, icono, exe, true, true);
            Ver("si cambia de carpeta se rehacen", File.Exists(menu) && !igual(menu) && File.Exists(icono));
        }

        static void Intentos()
        {
            DateTime t = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            string bajada = "99.1|" + t.Ticks, abierto = bajada + "|instalador";
            Func<string, double, bool> toca = delegate(string i, double minutos) { return Novedades.Toca("99.1", "", i, t.AddMinutes(minutos)); };
            Ver("sin intentos, toca; sin versión nueva, no", toca("", 0) && !Novedades.Toca(null, "", "", t));
            Ver("si no se pudo bajar, a la hora", !toca(bajada, 0.05) && !toca(bajada, 59) && toca(bajada, 61));
            Ver("si se abrió el instalador y sigue la vieja, al día siguiente", !toca(abierto, 3) && !toca(abierto, 61) && !toca(abierto, 23 * 60) && toca(abierto, 25 * 60));
            Ver("otra versión más nueva no espera", Novedades.Toca("99.2", "", abierto, t.AddMinutes(3)) && Novedades.Toca("99.10", "", abierto, t.AddMinutes(3)));
            Ver("la que se marcó como mala, nunca; la siguiente, sí", !Novedades.Toca("99.1", "99.1", "", t) && !Novedades.Toca("99.1", "99.1", abierto, t.AddDays(9)) && Novedades.Toca("99.2", "99.1", abierto, t));
            Ver("con el reloj cambiado o el apunte roto no se queda parado", toca(abierto, -600) && toca("99.1|", 0) && toca("99.1|x|instalador", 0) && toca("basura", 0));
            Ver("recién abierto el instalador, sigue en ello dos minutos", Novedades.Instalando(abierto, t.AddMinutes(1)) && !Novedades.Instalando(abierto, t.AddMinutes(2.1)) && !Novedades.Instalando(bajada, t.AddMinutes(1)) && !Novedades.Instalando("", t));

            // Lo mismo, como lo llama el programa: cada tres segundos.
            Datos.Poner(INTENTO, ""); Novedades.Mala = "";
            FieldInfo bajando = typeof(Novedades).GetField("bajando", S);
            Func<bool> quieto = delegate { return (int)bajando.GetValue(null) == 0; };
            int veces = 0; string apuntado = null, malo = "Se ha cortado la red " + Process.GetCurrentProcess().Id;
            ManualResetEvent sigue = new ManualResetEvent(false);
            Action<string> corta = delegate { apuntado = Datos.Texto(INTENTO, ""); veces++; sigue.WaitOne(20000); throw new WebException(malo + "."); };
            bool uno = Novedades.Empezar("99.1", t, corta), dos = Hasta(10, delegate { return veces == 1; }) && Novedades.Empezar("99.1", t.AddSeconds(3), corta);
            Ver("empieza, con el intento apuntado de antes", uno && apuntado == bajada);
            Ver("mientras baja dice que sigue en ello y no empieza otra", dos && veces == 1);
            sigue.Set(); Hasta(10, quieto);
            bool si = false;
            for (int i = 2; i < 1200; i++) si |= Novedades.Empezar("99.1", t.AddSeconds(3 * i), corta);
            Ver("si falla, no se repite cada tres segundos durante una hora", !si && veces == 1);
            Ver("a la hora, sí", Novedades.Empezar("99.1", t.AddMinutes(61), corta) && Hasta(10, delegate { return veces == 2 && quieto(); }));
            Novedades.Empezar("99.1", t.AddMinutes(123), corta); Hasta(10, delegate { return veces == 3 && quieto(); });
            Ver("tres veces el mismo fallo, una línea en el diario", veces == 3 && Veces(Diario(), malo) == 1);
            Datos.Poner(INTENTO, abierto);
            Ver("con el instalador recién abierto no empieza otra, y dice que sigue en ello", Novedades.Empezar("99.1", t.AddMinutes(1), corta) && Novedades.Empezar(null, t.AddMinutes(1), corta) && veces == 3);
            Ver("si el instalador falló, no se repite en todo el día", !Novedades.Empezar("99.1", t.AddMinutes(4), corta) && !Novedades.Empezar("99.1", t.AddHours(20), corta) && veces == 3);
            Novedades.Mala = "99.1";
            Ver("la mala no se intenta ni pasado un año", !Novedades.Empezar("99.1", t.AddDays(365), corta) && veces == 3);
            Datos.Poner(INTENTO, ""); Novedades.Mala = "";
            Novedades.Nueva = "99.1";
            if (Instalacion.Instalada == null || (Instalacion.ParaTodos && !Datos.EsAdmin))          // aqui no puede: no llega a bajar nada
                Ver("sin instalar, o instalado para todos y sin permiso, no lo intenta", !Novedades.Actualizarse() && Datos.Texto(INTENTO, "") == "");
            Novedades.Nueva = null;
            Ver("sin nada nuevo no hace nada", !Novedades.Actualizarse() && Datos.Texto(INTENTO, "") == "");
        }

        static void Respuesta()
        {
            string buena = new string('a', 32) + new string('7', 32), otra = new string('b', 64), h;
            Func<string, string, string> archivo = delegate(string nombre, string huella) { return "{\"url\":\"x\",\"uploader\":{\"login\":\"y\",\"id\":1},\"digest\":" + huella + ",\"size\":646656,\"name\":\"" + nombre + "\"}"; };
            Func<string, string, string> todo = delegate(string etiqueta, string archivos) { return "{\"url\":\"x\",\"tag_name\":\"" + etiqueta + "\",\"name\":\"Panas\",\"draft\":false,\"assets\":[" + archivos + "],\"body\":\"dice \\\"tag_name\\\":\\\"v88.8\\\" y \\\"digest\\\":\\\"sha256:" + otra + "\\\"\"}"; };
            string viejo = archivo("VigilanteLoL.exe", "\"sha256:" + otra + "\""), bien = archivo(Novedades.ARCHIVO, "\"sha256:" + buena + "\"");
            Ver("lee la versión y la huella del instalador, no la de otro archivo", Novedades.Leer(todo("v2.10", viejo + "," + bien), out h).Equals(new Version(2, 10)) && h == buena
                && Novedades.Leer(todo("v2.10", bien + "," + viejo), out h).Equals(new Version(2, 10)) && h == buena);
            Ver("si GitHub no da la huella, no se inventa", Novedades.Leer(todo("v3.0", viejo + "," + archivo(Novedades.ARCHIVO, "null")), out h).Equals(new Version(3, 0)) && h == null && Novedades.Leer(todo("v3.0", viejo), out h) != null && h == null
                && Novedades.Leer("{\"tag_name\":\"v3.0\"}", out h) != null && h == null && Novedades.Leer(todo("v3.0", archivo(Novedades.ARCHIVO, "\"md5:123\"")), out h) != null && h == null);
            Ver("lo que no es una versión no vale", Novedades.Leer(todo("beta", bien), out h) == null && Novedades.Leer("{\"message\":\"API rate limit exceeded\"}", out h) == null && Novedades.Leer("[]", out h) == null && Falla<Exception>(delegate { string x; Novedades.Leer("<html>", out x); }));
        }

        static string Huella(byte[] b) { using (SHA256 s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

        /// <summary>Un servidor en este equipo que contesta una vez.</summary>
        /// <param name="corte">Cuanto se calla de lo que promete, como una bajada que se corta.</param>
        static string Servir(byte[] b, int corte)
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            Luego(0, delegate
            {
                try
                {
                    using (TcpClient c = l.AcceptTcpClient())
                    using (NetworkStream s = c.GetStream())
                    {
                        s.Read(new byte[8192], 0, 8192);
                        byte[] cab = B("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + b.Length + "\r\nConnection: close\r\n\r\n");
                        s.Write(cab, 0, cab.Length); s.Write(b, 0, b.Length - corte);
                    }
                }
                catch (Exception) { }
                l.Stop();
            });
            return "http://127.0.0.1:" + ((IPEndPoint)l.LocalEndpoint).Port + "/" + Novedades.ARCHIVO;
        }

        static void Descarga()
        {
            string d = Carpeta("bajar"), nada = Carpeta("bajar mal");
            byte[] bueno = Falso("99.1", "return 0;"), otro = Falso("99.1", "return 0;", "Otra cosa"), igual = Falso(Novedades.Version, "return 0;"), web = B("<html>Entra en la wifi</html>");
            string f = Novedades.Bajar(Servir(bueno, 0), d, Huella(bueno)), g = Novedades.Bajar(Servir(bueno, 0), d, null);
            Ver("baja a una carpeta nueva dentro de la que toca, cada vez a otra", Hay(f) != null && Hay(g) != null && f != g && Path.GetFileName(f) == Novedades.ARCHIVO && Path.GetDirectoryName(Path.GetDirectoryName(f)) == d
                && Path.GetFileName(Path.GetDirectoryName(f)).StartsWith(Novedades.BAJADA));
            Func<byte[], int, string, bool> mala = delegate(byte[] b, int corte, string huella) { return Falla<Exception>(delegate { Novedades.Bajar(Servir(b, corte), nada, huella); }) && Directory.GetFileSystemEntries(nada).Length == 0; };
            Ver("si la huella no coincide no vale, y no queda nada", mala(bueno, 0, Huella(otro)));
            Ver("si se corta a medias, tampoco", mala(bueno, 700, Huella(bueno)));
            Ver("otro programa no vale, ni la misma versión, ni una página web", mala(otro, 0, Huella(otro)) && mala(otro, 0, null) && mala(igual, 0, Huella(igual)) && mala(web, 0, Huella(web)) && mala(web, 0, null));
            TcpListener l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int puerto = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop();
            Ver("sin servidor da error y no queda nada", Falla<WebException>(delegate { Novedades.Bajar("http://127.0.0.1:" + puerto + "/x", nada, null); }) && Directory.GetFileSystemEntries(nada).Length == 0);
        }

        /// <summary>A cada equipo se le ensenan solo los fallos que tuvo.</summary>
        static void Contado()
        {
            string codigo = Path.Combine(Datos.Carpeta, "codigo.txt"), era = Hay(codigo), diario = Hay(Datos.RutaRegistro);
            Func<int> salen = delegate { return Novedades.Tuyos().Count; };
            try
            {
                File.Delete(codigo); File.Delete(Datos.RutaRegistro);
                Ver("sin nada apuntado, ninguno", salen() == 0);
                File.WriteAllText(codigo, "[GRAVE] Vanguard falló 1 vez en 2 días\r\n[GRAVE] El PC se apagó de golpe mientras dormía 7 veces en 2 semanas\r\n", Encoding.UTF8);
                Ver("los de la revisión, si salieron en ella", salen() == 2);
                File.WriteAllText(Datos.RutaRegistro, "25/12 11:28:37  TIRON (35 FPS): " + Historia.RELLENO + ".\r\n", Encoding.UTF8);
                Ver("el de las causas, si está en el registro", salen() == 3);
                string mal = "25/12 11:28:37  No se pudo instalar la actualización: x\r\n";
                File.WriteAllText(Datos.RutaRegistro, mal + mal, Encoding.UTF8); int pocas = salen();
                File.WriteAllText(Datos.RutaRegistro, mal + mal + mal + mal, Encoding.UTF8);
                Ver("un fallo suelto al actualizarse no es el de los reintentos; cuatro seguidos, sí", pocas == 2 && salen() == 3);
                string cierra = "26/12 17:24:47  Cerrado Microsoft Edge (753 MB).\r\n26/12 17:54:11  Cerrado Microsoft Edge (547 MB).\r\n";
                File.WriteAllText(Datos.RutaRegistro, cierra, Encoding.UTF8); pocas = salen();
                File.WriteAllText(Datos.RutaRegistro, cierra + "26/12 17:58:19  Microsoft\u00A0Edge para Game Bar frenado: sigue abierto, pero cede el paso al juego.\r\n", Encoding.UTF8);
                Ver("el del cliente a tirones, solo si ese Edge era el de la barra de juegos", pocas == 2 && salen() == 3);
                Ver("a quien viene de la 3.0 o de la 2.9 no se le repite lo que ya sabe", Novedades.Cambios("3.0").Length == 1 && Novedades.Cambios("2.9").Length == 4 && Novedades.Cambios("2.8").Length > 13 && Novedades.Cambios("")[0] == Novedades.Cambios("2.8")[0]);
            }
            finally
            {
                if (era == null) File.Delete(codigo); else File.WriteAllText(codigo, era, Encoding.UTF8);
                if (diario == null) File.Delete(Datos.RutaRegistro); else File.WriteAllText(Datos.RutaRegistro, diario, Encoding.UTF8);
            }
        }
        static void Restos()
        {
            string c = Carpeta("restos"), exe = Path.Combine(c, Instalacion.EXE), una = Path.Combine(c, Novedades.BAJADA + "una"), cogida = Path.Combine(c, Novedades.BAJADA + "cogida"), luego = Path.Combine(c, Novedades.BAJADA + "luego"), foto = Path.Combine(Carpeta(@"restos\mias"), "foto.txt");
            foreach (string f in new string[] { exe, exe + ".anterior", foto, Path.Combine(c, "ajustes.txt") }) File.WriteAllText(f, "x");
            foreach (string d in new string[] { una, cogida }) { Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, Novedades.ARCHIVO), "x"); }
            Thread h = new Thread(delegate() { Novedades.Limpiar(c, exe, 700, 300); });
            using (Coger(Path.Combine(cogida, Novedades.ARCHIVO)))           // el instalador sigue vivo, mirando si la version nueva funciona
            {
                h.Start(); Thread.Sleep(300);
                Ver("no se dan prisa: el instalador y el .exe de antes pueden hacer falta", Directory.Exists(una) && File.Exists(exe + ".anterior"));
                Directory.CreateDirectory(luego);
                h.Join();
            }
            Ver("fuera lo bajado otras veces y el .exe de antes", !Directory.Exists(una) && Quedan(exe, "x", null, null));
            Ver("lo que se baja después y lo que no es suyo se queda", Directory.Exists(luego) && File.Exists(foto) && File.Exists(Path.Combine(c, "ajustes.txt")));
            Ver("si una está cogida no pasa nada: cae a la siguiente", Directory.Exists(cogida));
            Novedades.Limpiar(c, exe, 0);
            Ver("a la siguiente", !Directory.Exists(cogida));
            Datos.Poner("actualizarse", "espera"); Novedades.Limpiar();
            Ver("al abrir una versión que ya sabe esperar, vuelve a actualizarse sola", Datos.Si("actualizarse", false));
            Datos.Poner("actualizarse", false); Novedades.Limpiar();
            Ver("si la persona lo tenía apagado, sigue apagado", !Datos.Si("actualizarse", true));
        }

        /// <summary>Pone uno nuevo encima de uno viejo y lo estrena, como el instalador. Devuelve lo que dice y que version se apunta.</summary>
        static bool Estrena(string exe, byte[] viejo, byte[] nuevo, int ms, out string registro)
        {
            string r = null;
            Novedades.Mala = ""; Datos.Poner("novedades", "88.8"); Datos.Poner("actualizarse", true);
            if (viejo != null) File.WriteAllBytes(exe, viejo);
            Instalacion.Preparar(exe, nuevo, 0); Instalacion.Cambiar(exe, 0);
            bool ok = Instalacion.Estrenar(exe, ms, 6, delegate(string v) { r = v; });
            registro = r;
            return ok;
        }

        static void Caida()
        {
            byte[] viejo = Falso("1.5", "return 0;"), reciente = Falso("3.0", "return 0;"), cae = Falso("99.1", "return 3;");
            string exe = Path.Combine(Carpeta("cae"), Instalacion.EXE), r, visto = exe + ".visto";
            Stopwatch s = Stopwatch.StartNew();
            bool ok = Estrena(exe, viejo, cae, 20000, out r);
            Ver("se cae al abrirse: vuelve la de antes, sin restos", !ok && s.ElapsedMilliseconds < 15000 && Equals(Instalacion.VersionDe(exe), new Version(1, 5)) && !File.Exists(exe + ".anterior") && !File.Exists(exe + ".nuevo"));
            Ver("y se abre, después de probar la nueva", Hasta(10, delegate { return Hay(visto) == "99.1 \n1.5 \n"; }));
            Ver("Windows vuelve a enseñar la versión de antes", r == "1.5");
            Ver("la que se cae queda marcada, y no se cuenta como novedad la de antes", Novedades.Mala == Novedades.Version && Datos.Texto("novedades", "") == "1.5");
            Ver("lo deja escrito en el diario", Diario().Contains("La versión " + Novedades.Version + " se cierra con un error nada más abrirse. Ha vuelto la 1.5, y la " + Novedades.Version + " no se instalará sola otra vez."));
            Ver("una versión que no sabe esperar deja de actualizarse sola", Datos.Texto("actualizarse", "") == "espera");
            Estrena(exe = Path.Combine(Carpeta("cae otra"), Instalacion.EXE), reciente, cae, 20000, out r);
            Ver("una que sí sabe, sigue", r == "3.0" && Datos.Si("actualizarse", false));

            ok = Estrena(exe = Path.Combine(Carpeta("sale"), Instalacion.EXE), viejo, Falso("99.1", "return 0;"), 20000, out r);
            Ver("si la persona le da a Salir, está bien", ok && r == null && Novedades.Mala == "" && Equals(Instalacion.VersionDe(exe), new Version(99, 1)) && File.Exists(exe + ".anterior"));
            ok = Estrena(exe = Path.Combine(Carpeta("apaga"), Instalacion.EXE), viejo, Falso("99.1", "return 0x40010004;"), 20000, out r);
            Ver("si lo cierra Windows al apagarse, también", ok && Novedades.Mala == "" && Equals(Instalacion.VersionDe(exe), new Version(99, 1)));
            ok = Estrena(exe = Path.Combine(Carpeta("sigue"), Instalacion.EXE), viejo, Falso("99.1", "Thread.Sleep(5000); return 3;"), 1000, out r);
            Ver("si sigue abierta pasado el rato, está bien", ok && Novedades.Mala == "" && Equals(Instalacion.VersionDe(exe), new Version(99, 1)));

            // El que falla deja cerrado el programa: se abre el que hay, pero solo si no sigue abierto.
            visto = exe + ".visto"; Instalacion.Reabrir(exe);
            Thread.Sleep(1000);
            Ver("si el programa sigue abierto no se abre otra vez", Hay(visto) == "99.1 \n");
            Thread.Sleep(5000); Instalacion.Reabrir(exe);
            Ver("si se cerró, se vuelve a abrir", Hasta(10, delegate { return Hay(visto) == "99.1 \n99.1 \n"; }));
            Instalacion.Reabrir(Path.Combine(raiz, "no esta.exe"));

            // El antivirus se lleva el nuevo en cuanto llega.
            exe = Path.Combine(Carpeta("quitado"), Instalacion.EXE); File.WriteAllBytes(exe, viejo);
            Instalacion.Preparar(exe, cae, 0); Instalacion.Cambiar(exe, 0); File.Delete(exe);
            Ver("si el nuevo desaparece, vuelve el de antes y se abre", !Instalacion.Estrenar(exe, 20000, 6, delegate { }) && Equals(Instalacion.VersionDe(exe), new Version(1, 5)) && Hasta(10, delegate { return Hay(exe + ".visto") == "1.5 \n"; }));
            ok = Estrena(exe = Path.Combine(Carpeta("sola"), Instalacion.EXE), null, cae, 20000, out r);
            Ver("si se cae y no había otra, lo dice y no se queda dando vueltas", !ok && r == null && Hay(exe + ".visto") == "99.1 \n" && Diario().TrimEnd().EndsWith("se cierra con un error nada más abrirse."));
        }

        static T Campo<T>(object o, string n) { return (T)o.GetType().GetField(n, I).GetValue(o); }
        static void Pulsar(Control b) { typeof(Control).GetMethod("OnClick", I).Invoke(b, new object[] { EventArgs.Empty }); }
        /// <summary>Si se veria con la ventana abierta: aqui no se abre.</summary>
        static bool SeVe(Control c) { return (bool)typeof(Control).GetMethod("GetState", I).Invoke(c, new object[] { 2 }); }
        static string Botones(Instalador w)
        {
            Control pie = Campo<Button>(w, "sigue").Parent;
            List<string> l = new List<string>();
            pie.PerformLayout();
            foreach (Control c in pie.Controls) if (SeVe(c)) { l.Add(c.Text); if (c.Left < 0 || c.Bottom > pie.Height) l.Add("NO CABE"); }
            return string.Join("|", l.ToArray());
        }
        static string Textos(Instalador w)
        {
            Panel p = Campo<Panel[]>(w, "paginas")[Campo<int>(w, "en")];
            List<string> l = new List<string>();
            p.PerformLayout();
            foreach (Control c in p.Controls) if (SeVe(c)) { l.Add(c.Text); if (c.Bottom > p.Height || c.Right > p.Width) l.Add("NO CABE"); }
            return string.Join("\n", l.ToArray());
        }

        static void Asistente()
        {
            string v = Novedades.Version, vieja = Carpeta("asistente vieja"), nueva = Carpeta("asistente nueva"), rara = Carpeta("asistente rara"), t;
            File.WriteAllBytes(Path.Combine(vieja, Instalacion.EXE), Falso("1.5", "return 0;")); File.WriteAllBytes(Path.Combine(nueva, Instalacion.EXE), Falso("99.10", "return 0;")); File.WriteAllText(Path.Combine(rara, Instalacion.EXE), "roto");
            Exception fallo = null;
            Thread h = new Thread(delegate()
            {
                try
                {
                    // Como en Entrada, para que el texto mida lo mismo. Por dentro, porque la funcion de Windows Forms no deja si ya hubo otra ventana.
                    Application.EnableVisualStyles(); typeof(Control).GetField("UseCompatibleTextRenderingDefault", S).SetValue(null, false);
                    using (Instalador w = new Instalador(false, vieja))
                    {
                        t = Textos(w);
                        Ver("con una más vieja, actualiza", t.StartsWith("Actualizar " + Datos.NOMBRE) && t.Contains("Se va a poner la versión " + v + " y se conservan tus ajustes.") && Botones(w) == "Cancelar|Siguiente");
                        typeof(Instalador).GetField("sinPermiso", I).SetValue(w, true);
                        string todo = "", pie = "";
                        for (int i = 0; i < 3; i++) { typeof(Instalador).GetField("en", I).SetValue(w, i); typeof(Instalador).GetMethod("Ver", I).Invoke(w, null); todo += Textos(w) + "\n"; pie += Botones(w) + "\n"; }
                        Ver("dice que baja los gráficos, cierra el cliente y toca el Wi-Fi, y que se puede cambiar", todo.Contains("\nBajar los gráficos del juego si va por debajo de 70 FPS, cerrar la ventana del cliente de LoL durante la partida y evitar que el Wi-Fi busque redes. Se cambia en Ajustes."));
                        Ver("no se dice que devuelve lo que no devuelve", todo.Contains("pausar servicios de Windows al jugar. Al terminar lo devuelve todo.\n"));
                        Ver("cabe todo", !(todo + pie).Contains("NO CABE"));
                        Ver("nada en primera persona", !Regex.IsMatch(todo, @"\b(voy|he|puedo|estoy|mi|mis|nuestr\w+)\b", RegexOptions.IgnoreCase));
                        MethodInfo fin = typeof(Instalador).GetMethod("Fin", I);
                        fin.Invoke(w, new object[] { new UnauthorizedAccessException("Acceso denegado") });
                        Ver("si falla, el título lo dice y debajo están la causa y qué hacer", Textos(w) == "No se pudo instalar\nWindows no deja escribir en esa carpeta. Pulsa Atrás y elige otra." && Botones(w) == "Terminar|Atrás");
                        Pulsar(Campo<Button>(w, "atras"));
                        Ver("y con «Atrás» se vuelve a la carpeta", Textos(w).StartsWith("Dónde se instala") && Campo<TextBox>(w, "carpeta").Text == vieja);
                        fin.Invoke(w, new object[] { null });
                        Ver("si a la segunda va bien, no queda rastro del fallo", Textos(w).StartsWith("Listo\nEstá en el menú Inicio") && Textos(w).EndsWith("Abrir " + Datos.NOMBRE) && Campo<CheckBox>(w, "abrir").Checked && Botones(w) == "Terminar");
                    }
                    using (Instalador w = new Instalador(false, nueva))
                    {
                        t = Textos(w);
                        Ver("con una más nueva, lo dice", t.StartsWith("Ya hay una versión más nueva\nEstá puesta la versión 99.10 y este instalador es el de la " + v + ":") && !t.Contains("Siguiente"));
                        Ver("ofrece abrirla y, aparte, poner esta", Botones(w) == "Abrir el programa|Instalar la " + v + " de todos modos");
                        Pulsar(Campo<Button>(w, "igual"));
                        Ver("si se insiste, sigue como siempre y cabe", Textos(w).StartsWith("Permisos\n") && Botones(w).EndsWith("|Atrás") && Botones(w).StartsWith("Cancelar|") && !Botones(w).Contains("NO CABE"));
                        Pulsar(Campo<Button>(w, "atras"));
                        Ver("y se puede volver", Botones(w).StartsWith("Abrir el programa|"));
                        Pulsar(Campo<Button>(w, "sigue"));
                        Ver("«Abrir el programa» lo abre", Hasta(10, delegate { return Hay(Path.Combine(nueva, Instalacion.EXE) + ".visto") == "99.10 \n"; }));
                    }
                    using (Instalador w = new Instalador(false, rara)) Ver("si no se sabe qué versión hay, actualiza", Textos(w).StartsWith("Actualizar "));
                    using (Instalador w = new Instalador(false, null)) Ver("sin nada puesto, instala", Textos(w).StartsWith(Datos.NOMBRE + "\n") && Campo<CheckBox>(w, "escritorio").Checked);
                }
                catch (Exception e) { fallo = e; }
            });
            h.SetApartmentState(ApartmentState.STA); h.Start(); h.Join();
            if (fallo != null) { Console.WriteLine(fallo); Ver("no falla", false); }
            Ver("cada causa, con lo que hay que hacer", Instalador.Motivo(new IOException("x", unchecked((int)0x80070070))).StartsWith("No queda sitio en el disco.") && Instalador.Motivo(new IOException("x", unchecked((int)0x80070020))).StartsWith("Otro programa tiene cogido el archivo")
                && Instalador.Motivo(new IOException("Esa carpeta no vale. Elige otra.")) == "Esa carpeta no vale. Elige otra. Pulsa Atrás y prueba otra vez.");
        }
    }
}
