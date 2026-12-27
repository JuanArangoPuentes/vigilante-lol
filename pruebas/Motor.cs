using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// Lo que el programa guarda y devuelve: ajustes, diario de cambios, graficos, programas frenados, Riot y la cuenta cuando
    /// el servidor no contesta. Solo toca una carpeta de datos de prueba, una rama suya del registro y programas de mentira.
    /// </summary>
    static class Motor
    {
        const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static int mal;
        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) mal++; }
        static object Llama(Type t, string metodo, params object[] a) { return t.GetMethod(metodo, S).Invoke(null, a); }
        static string De(string archivo) { return Path.Combine(Datos.Carpeta, archivo); }
        static bool Releer(int veces) { typeof(Datos).GetField("leido", S).SetValue(null, false); return (bool)Llama(typeof(Datos), "Releer", veces); }
        static int Hilos(params ThreadStart[] que)
        {
            int fallos = 0;
            List<Thread> l = new List<Thread>();
            foreach (ThreadStart q in que) { ThreadStart este = q; Thread h = new Thread(delegate() { try { este(); } catch (Exception e) { Console.WriteLine(e.Message); Interlocked.Increment(ref fallos); } }); l.Add(h); h.Start(); }
            foreach (Thread h in l) h.Join();
            return fallos;
        }

        /// <param name="parte">El principio del nombre de una, o vacio para todas. Asi se pueden pasar varias a la vez, cada una con su carpeta de datos.</param>
        public static int Correr(string parte)
        {
            mal = 0;
            foreach (KeyValuePair<string, Action> p in new KeyValuePair<string, Action>[] {
                new KeyValuePair<string, Action>("LOS AJUSTES EN EL DISCO", EnDisco), new KeyValuePair<string, Action>("EL DIARIO DE CAMBIOS", Diario), new KeyValuePair<string, Action>("LOS GRAFICOS DE LOL", DeLol),
                new KeyValuePair<string, Action>("LA RESOLUCION EN UNITY", DeUnity), new KeyValuePair<string, Action>("LOS PROGRAMAS FRENADOS", Frenados), new KeyValuePair<string, Action>("CON EL CLIENTE DE LOL ABIERTO", ConCliente), new KeyValuePair<string, Action>("RIOT", Riot),
                new KeyValuePair<string, Action>("CARPETAS DE JUEGOS", Carpetas), new KeyValuePair<string, Action>("LA CUENTA SIN SERVIDOR", SinServidor) })
            {
                if (!p.Key.StartsWith(parte, StringComparison.OrdinalIgnoreCase)) continue;
                Console.WriteLine(p.Key);
                try { p.Value(); } catch (Exception e) { Console.WriteLine(e); Ver("no falla", false); }
            }
            return mal;
        }

        static void EnDisco()
        {
            string f = De("ajustes.txt");
            Datos.Poner("prueba uno", "1"); Datos.Decidir("MioUno", true);
            File.AppendAllText(f, "cerrar=DeOtro\r\nconservar=TambienDeOtro\r\ncerrar lol=SoloEnLol\r\n");
            Dictionary<string, bool?> varios = new Dictionary<string, bool?>(); varios["MioDos"] = true; varios["MioTres"] = false; varios["MioUno"] = null;
            Datos.Decidir(varios);
            string t = File.ReadAllText(f);
            Ver("lo que apunta otro usuario de Windows en las listas se queda", t.Contains("cerrar=DeOtro") && t.Contains("conservar=TambienDeOtro") && t.Contains("cerrar lol=SoloEnLol"));
            Ver("varios de una vez, y el que vuelve a lo de fabrica desaparece", t.Contains("cerrar=MioDos") && t.Contains("conservar=MioTres") && !t.Contains("MioUno") && Datos.Decision("MioDos") == true && Datos.Decision("MioTres") == false && Datos.Decision("MioUno") == null);
            File.WriteAllText(f, File.ReadAllText(f).Replace("cerrar=DeOtro\r\n", "")); Datos.Poner("prueba dos", "2");
            Ver("y lo que quita el otro no vuelve", !Regex.IsMatch(File.ReadAllText(f), "^cerrar=DeOtro\r?$", RegexOptions.Multiline));

            // Otro programa (una copia de seguridad, el antivirus) lo tiene cogido justo al abrir.
            using (ManualResetEvent cogido = new ManualResetEvent(false))
            {
                Thread h = new Thread(delegate() { using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { cogido.Set(); Thread.Sleep(700); } });
                h.Start(); cogido.WaitOne();
                Ver("cogido por otro al arrancar, espera y lo lee", Releer(20) && Datos.Texto("prueba dos", "") == "2"); h.Join();
                using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)) { Ver("si no lo suelta, lo dice y no se inventa nada", !Releer(2)); }
            }
            string tres = "prueba " + DateTime.UtcNow.Ticks;                      // nuevo cada vez: la carpeta puede ser la de otra pasada
            t = File.ReadAllText(f); Datos.Poner(tres, "3");
            Ver("y al guardar despues no pierde lo que habia", File.ReadAllText(f).Contains("cerrar=MioDos") && File.ReadAllText(f).Contains(tres + "=3") && File.ReadAllLines(f).Length > t.Split('\n').Length - 1);

            // Se va la luz justo al cambiar el archivo viejo por el nuevo.
            string suelto = f + ".999.nuevo";
            File.Move(f, suelto);
            Ver("si la luz se va a medio cambiarlo, vale el nuevo", Releer(2) && File.Exists(f) && !File.Exists(suelto) && Datos.Texto(tres, "") == "3" && Datos.Decision("MioDos") == true);
            File.Move(f, suelto);
            Thread v = new Thread(delegate() { Thread.Sleep(250); File.Move(suelto, f); }); v.Start();
            bool bien = Releer(20); v.Join();
            Ver("si solo es que otro lo esta cambiando ahora, espera a que vuelva", bien && File.Exists(f) && Datos.Texto("prueba dos", "") == "2");
        }

        static void Diario()
        {
            string f = De("permanente.txt");
            File.Delete(f);
            File.WriteAllText(f, "cfg\tA\t1|0\r\ncfg\tB\t2");                 // la ultima, cortada
            Ver("lo que quedo a medias no cuenta", Cambios.Lista(false).Count == 1);
            Cambios.Apuntar(false, "cfg", "C", "3|0");
            Ver("una linea cortada por un apagon no se da por buena ni se come la siguiente", Cambios.Lista(false).Count == 2 && Cambios.Buscar(false, "cfg", "A") != null && Cambios.Buscar(false, "cfg", "C")[2] == "3|0");
            using (FileStream s = new FileStream(f, FileMode.Append)) s.Write(new byte[64], 0, 64);
            Cambios.Apuntar(false, "cfg", "D", "4|0");
            Ver("ni un final lleno de ceros", Cambios.Buscar(false, "cfg", "C") != null && Cambios.Buscar(false, "cfg", "D") != null && Cambios.Buscar(false, "cfg", "D")[2] == "4|0");
            Cambios.Apuntar(false, "cfg", "D", "otra");
            Ver("se queda con el valor original, no con el segundo", Cambios.Buscar(false, "cfg", "D")[2] == "4|0");

            File.Delete(f);
            for (int i = 0; i < 40; i++) Cambios.Apuntar(false, "x", "viejo" + i, "1");
            List<string[]> hechos = Cambios.Lista(false);
            int fallos = Hilos(delegate { for (int i = 0; i < 40; i++) Cambios.Apuntar(false, "y", "nuevo" + i, "1"); }, delegate { foreach (string[] c in hechos) Cambios.Quitar(false, new List<string[]> { c }); });
            Ver("apuntar y deshacer a la vez no pierde ni resucita nada", fallos == 0 && Cambios.Lista(false).Count == 40 && Cambios.Lista(false).TrueForAll(delegate(string[] c) { return c[0] == "y"; }));
            Cambios.Quitar(false, Cambios.Lista(false));
            Ver("sin nada apuntado, el archivo desaparece", !File.Exists(f));
        }

        static void DeLol()
        {
            FieldInfo donde = typeof(Lol).GetField("carpeta", S);
            object real = donde.GetValue(null);
            string raiz = De("LolDePrueba"), cfg = Path.Combine(raiz, @"Config\game.cfg");
            Directory.CreateDirectory(Path.Combine(raiz, "Config")); Directory.CreateDirectory(Path.Combine(raiz, "Game"));
            const string ERA = "[General]\r\nHeight=1080\r\nWidth=1920\r\nWaitForVerticalSync=1\r\n\r\n[Performance]\r\nShadowQuality=3\r\nEffectsQuality=2\r\nEnvironmentQuality=4\r\nCharacterQuality=1\r\nEnableHUDAnimations=1\r\n";
            try
            {
                donde.SetValue(null, raiz);
                File.WriteAllText(cfg, ERA);
                Config.AplicarGraficos(cfg, 2);
                string puesto = File.ReadAllText(cfg);
                Ver("baja lo pesado y la resolucion", puesto.Contains("ShadowQuality=0") && puesto.Contains("Width=1600") && puesto.Contains("Height=900") && Config.Nivel == 2);
                Ver("al volver atras queda igual que estaba", Config.Deshacer() && File.ReadAllText(cfg) == ERA && Config.Nivel == 0 && Cambios.Lista(false).Count == 0);

                Config.AplicarGraficos(cfg, 2);
                File.WriteAllText(cfg, File.ReadAllText(cfg).Replace("Width=1600", "Width=1366"));
                Cambios.Apuntar(false, "registro:otro", @"Software\X|y", "nada");
                Config.Deshacer();
                string t = File.ReadAllText(cfg);
                Ver("si la persona cambio el ancho en LoL, ni el ancho ni el alto se tocan", t.Contains("Width=1366") && t.Contains("Height=900") && t.Contains("ShadowQuality=3") && t.Contains("EnvironmentQuality=4"));
                Ver("y lo apuntado de otras cosas sigue apuntado", Cambios.Lista(false).Count == 1 && Cambios.Lista(false)[0][0] == "registro:otro");
                Cambios.Quitar(false, Cambios.Lista(false));

                File.WriteAllText(cfg, ERA); File.SetLastWriteTimeUtc(cfg, new DateTime(2020, 1, 1));
                foreach (string k in new string[] { "A", "B", "C" }) Cambios.Apuntar(false, "cfg", k, "1|0");
                Config.Deshacer();
                Ver("si no hay nada que devolver, el archivo ni se escribe", File.GetLastWriteTimeUtc(cfg).Year == 2020);

                // El cliente guarda los suyos encima; la segunda vez, los ha cambiado la persona.
                Datos.Poner("gráficos con LoL cerrado", false); Datos.Poner("gráficos de la persona", false);
                Config.AplicarGraficos(cfg, 1);
                Ver("con los rapidos puestos no hay nada que reponer", !Config.Reponer() && Config.Nivel == 1);
                File.WriteAllText(cfg, ERA);
                Ver("la primera vez que vuelven solos, se reponen con LoL cerrado", Config.Reponer() && Datos.Si("gráficos con LoL cerrado", false) && Config.Nivel == 1 && !Config.DeLaPersona);
                Config.AplicarGraficos(cfg, 1);
                File.WriteAllText(cfg, ERA);
                Ver("la segunda, se quedan como los quiere la persona", !Config.Reponer() && Config.DeLaPersona && Config.Nivel == 0 && Cambios.Lista(false).Count == 0 && File.ReadAllText(cfg) == ERA);
                if (!Config.LolAbierto()) { Config.Graficos(1); Ver("y si luego los pide a mano, vuelve a mandar el programa", !Config.DeLaPersona && Config.Nivel == 1); }
                Config.Deshacer();

                // Las pruebas abren la ventana entera, que baja sola los graficos: no puede ser en el LoL de quien las pasa.
                bool simular = Datos.Simular; string fuera = Datos.Carpeta + " de verdad", suyo = Path.Combine(fuera, @"Config\game.cfg");
                Directory.CreateDirectory(Path.GetDirectoryName(suyo)); File.WriteAllText(suyo, ERA); File.SetLastWriteTimeUtc(suyo, new DateTime(2020, 1, 1));
                try
                {
                    donde.SetValue(null, fuera); Datos.Simular = true; Config.AplicarGraficos(suyo, 1); Config.Deshacer();
                    Ver("probando el programa, el LoL de verdad ni se escribe", File.GetLastWriteTimeUtc(suyo).Year == 2020 && File.ReadAllText(suyo) == ERA);
                    Datos.Simular = false; Config.AplicarGraficos(suyo, 1);
                    Ver("usandolo, si", File.ReadAllText(suyo).Contains("ShadowQuality=0") && Config.Deshacer() && File.ReadAllText(suyo) == ERA);
                }
                finally { Datos.Simular = simular; Directory.Delete(fuera, true); }
            }
            finally
            {
                donde.SetValue(null, real);
                foreach (string k in new string[] { "gráficos con LoL cerrado", "gráficos de la persona", "gráficos" }) Datos.Poner(k, k == "gráficos" ? (object)0 : false);
                Directory.Delete(raiz, true);
            }
        }

        static void DeUnity()
        {
            string raiz = De("UnityDePrueba"), clave = @"Software\PanaPrueba\Motor", era = Juegos.Clave;
            const string ANCHO = "Screenmanager Resolution Width_h182942802", ALTO = "Screenmanager Resolution Height_h2627697771", NATIVA = "Screenmanager Resolution Use Native_h1405027254", CALIDAD = "UnityGraphicsQuality_h1172827414";
            Directory.CreateDirectory(Path.Combine(raiz, "Juego_Data"));
            File.WriteAllText(Path.Combine(raiz, @"Juego_Data\app.info"), "PanaPrueba\nMotor"); File.WriteAllText(Path.Combine(raiz, "Juego.exe"), "x");
            Action<int, int, int, int> pon = delegate(int c, int w, int h, int n)
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(clave)) { k.SetValue(CALIDAD, c, RegistryValueKind.DWord); k.SetValue(ANCHO, w, RegistryValueKind.DWord); k.SetValue(ALTO, h, RegistryValueKind.DWord); k.SetValue(NATIVA, n, RegistryValueKind.DWord); }
            };
            Func<string, int> hay = delegate(string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(clave)) return (int)k.GetValue(n); };
            try
            {
                pon(3, 1920, 1080, 1);
                Datos.Poner("juego a mano", Path.Combine(raiz, "Juego.exe")); Inventario.Leer(); Juegos.Elegir(raiz);
                Graficos.Poner(2);
                Ver("baja la calidad y la resolucion", hay(CALIDAD) == 0 && hay(ANCHO) == 1440 && hay(ALTO) == 810 && hay(NATIVA) == 0);
                Graficos.Poner(0);
                Ver("al volver atras queda como estaba", hay(CALIDAD) == 3 && hay(ANCHO) == 1920 && hay(ALTO) == 1080 && hay(NATIVA) == 1);
                Graficos.Poner(2);
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(clave, true)) k.SetValue(ANCHO, 1280, RegistryValueKind.DWord);
                Graficos.Poner(0);
                Ver("si la persona cambio el ancho en el juego, la resolucion entera es suya", hay(ANCHO) == 1280 && hay(ALTO) == 810 && hay(NATIVA) == 0 && hay(CALIDAD) == 3 && Cambios.Lista(false).Count == 0);
            }
            finally
            {
                Juegos.Elegir(era); Datos.Poner("juego a mano", ""); Inventario.Leer();
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\PanaPrueba", false); Directory.Delete(raiz, true);
            }
        }

        static Process Falso(string nombre) { return Falso(nombre, "fondo"); }
        static Process Falso(string nombre, string modo)
        {
            string f = De(nombre + ".exe");
            File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "falso.exe"), f, true);
            ProcessStartInfo i = new ProcessStartInfo(f, modo); i.UseShellExecute = false; i.EnvironmentVariables["PANAS_LEJOS"] = "1";
            Process p = Process.Start(i);
            Thread.Sleep(400); p.PriorityClass = ProcessPriorityClass.Normal; return p;
        }
        static bool Va(Process p, ProcessPriorityClass c) { p.Refresh(); return !p.HasExited && p.PriorityClass == c; }
        static bool Hasta(int segundos, Func<bool> que) { for (int i = 0; i < segundos * 10; i++) { if (que()) return true; Thread.Sleep(100); } return que(); }
        static Proc DeLaFoto(Process p) { return Foto.Tomar().Find(delegate(Proc x) { return x.Pid == p.Id; }); }
        static bool Apuntado(Process p) { return Cambios.Lista(true).Exists(delegate(string[] c) { return c[0] == "proceso" && c[1].StartsWith(p.Id + ":"); }); }

        static void Frenados()
        {
            bool simular = Datos.Simular;
            Process a = Falso("cosauna"), b = Falso("cosados"), c = Falso("cosatres");
            try
            {
                Datos.Simular = false;                              // solo se actua sobre los tres de arriba
                File.Delete(De("temporal.txt"));
                c.PriorityClass = ProcessPriorityClass.Idle;
                bool? ra = Ajustes.Frenar(DeLaFoto(a)), rb = Ajustes.Frenar(DeLaFoto(b)), rc = Ajustes.Frenar(DeLaFoto(c));
                a.Refresh(); b.Refresh(); c.Refresh();
                Ver("frena, y apunta como estaban", ra == true && rb == true && a.PriorityClass == ProcessPriorityClass.BelowNormal && b.PriorityClass == ProcessPriorityClass.BelowNormal && Apuntado(a) && Apuntado(b));
                Ver("al que ya iba en «Baja» ni lo toca ni lo apunta", rc == null && c.PriorityClass == ProcessPriorityClass.Idle && !Apuntado(c));
                HashSet<string> cual = new HashSet<string>(); cual.Add(a.Id + ":" + DeLaFoto(a).Creado);
                Ajustes.Devolver(cual); a.Refresh(); b.Refresh();
                Ver("si uno hace falta en plena partida, solo ese vuelve a lo suyo", a.PriorityClass == ProcessPriorityClass.Normal && !Apuntado(a) && b.PriorityClass == ProcessPriorityClass.BelowNormal && Apuntado(b));

                // Otra persona con su sesion de Windows abierta y su propia partida.
                Proc ajeno = Foto.Tomar().Find(delegate(Proc x) { return x.Sesion != Reglas.MiSesion && x.Pid > 8; });
                if (ajeno != null)
                {
                    Cambios.Apuntar(true, "proceso", ajeno.Pid + ":" + ajeno.Creado, "32");
                    Ajustes.Restaurar(); b.Refresh();
                    Ver("al terminar suelta lo suyo y deja lo frenado por otra persona del equipo", b.PriorityClass == ProcessPriorityClass.Normal && Cambios.Lista(true).Count == 1 && Cambios.Lista(true)[0][1] == ajeno.Pid + ":" + ajeno.Creado);
                }
                File.Delete(De("temporal.txt"));

                // Al apagar Windows, primero lo que sobrevive al apagado. El plan es el que ya hay: no cambia nada.
                Guid plan = (Guid)Llama(typeof(Ajustes), "Plan");
                if (plan != Guid.Empty)
                {
                    bool deja = Nativo.PowerSetActiveScheme(IntPtr.Zero, ref plan) == 0;       // Windows Server, sin permisos altos, no: entonces tiene que seguir apuntado
                    Ajustes.Frenar(DeLaFoto(b)); Cambios.Apuntar(true, "plan", "energia", plan.ToString()); Cambios.Apuntar(true, "servicio", "NoExisteEseServicio", "encendido");
                    Ajustes.AlApagar(); b.Refresh();
                    Ver("al apagar Windows devuelve la energia" + (deja ? "" : ", o la deja apuntada si no se puede,") + " y no se entretiene con lo demas", (Cambios.Buscar(true, "plan", "energia") == null) == deja && Cambios.Buscar(true, "servicio", "NoExisteEseServicio") != null && Apuntado(b) && (Guid)Llama(typeof(Ajustes), "Plan") == plan);
                    Cambios.Quitar(true, Cambios.Lista(true).FindAll(delegate(string[] x) { return x[0] != "proceso"; })); Ajustes.Restaurar();
                }
            }
            finally { Datos.Simular = simular; foreach (Process p in new Process[] { a, b, c }) { p.Kill(); p.WaitForExit(3000); try { File.Delete(p.StartInfo.FileName); } catch (Exception) { } } }
        }

        /// <summary>
        /// El motor con el cliente abierto. Solo ve los programas de mentira que abre esta prueba: los demas del equipo no existen para el,
        /// y la energia no se toca.
        /// </summary>
        static void ConCliente()
        {
            const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic;
            const ProcessPriorityClass BAJA = ProcessPriorityClass.BelowNormal, NORMAL = ProcessPriorityClass.Normal;
            bool simular = Datos.Simular;
            List<Process> todos = new List<Process>(); List<string> dicho = new List<string>();
            Action<string> oye = delegate(string s) { lock (dicho) dicho.Add(s); };
            Func<string, bool> dijo = delegate(string s) { lock (dicho) return dicho.Exists(delegate(string x) { return x.Contains(s); }); };
            Vigilante v = new Vigilante();
            Func<string, string, Process> abre = delegate(string n, string modo) { Process p = Falso(n, modo); todos.Add(p); return p; };
            Func<List<Proc>> foto = delegate { List<Proc> l = Foto.Tomar(); return l.FindAll(delegate(Proc p) { return todos.Exists(delegate(Process x) { return x.Id == p.Pid; }); }); };
            Action<string, object> pon = delegate(string n, object x) { typeof(Vigilante).GetField(n, I).SetValue(v, x); };
            Func<string, object> lee = delegate(string n) { return typeof(Vigilante).GetField(n, I).GetValue(v); };
            Action<string, object[]> llama = delegate(string n, object[] a) { typeof(Vigilante).GetMethod(n, I).Invoke(v, a); };
            Func<string> cola = delegate { List<string> l = new List<string>(); foreach (App a in (Queue<App>)lee("cola")) l.Add(a.Nombre); l.Sort(); return string.Join(" ", l.ToArray()); };
            Action<bool> alivia = delegate(bool toca) { List<Proc> f = foto(); if (toca) pon("alivio", DateTime.MinValue); llama("VerVentanas", new object[] { f }); llama("Aliviar", new object[] { f }); };
            Func<bool> cierra = delegate { return Hasta(40, delegate { List<Proc> f = foto(); llama("VerVentanas", new object[] { f }); llama("Cerrar", new object[] { f }); Thread.Sleep(200); return cola() == "" && lee("pedido") == null; }); };
            Action<bool> encola = delegate(bool todo) { ((Queue<App>)lee("cola")).Clear(); llama("Encolar", new object[] { foto(), todo }); };
            Datos.Anotado += oye;
            try
            {
                Datos.Simular = false; File.Delete(De("temporal.txt"));
                Estado e = new Estado(); e.Fase = Fase.Cliente; pon("ahora", e); pon("alivia", true); pon("calma", 3);
                typeof(Reglas).GetField("edgeHora", S).SetValue(null, Environment.TickCount - 20000);
                Process barra = abre("EdgeGameAssist", "fondo"), edge = abre("msedge", "fondo"), fondo = abre("utweb", "fondo"), voz = abre("Discord", "fondo"), ventana = abre("vivaldi", "ventana"), nube = abre("OneDrive", "asoma");
                Ver("se abren los de mentira", Hasta(10, delegate { return Foto.Ventanas(true).ContainsKey(ventana.Id); }));

                alivia(true);
                Ver("lo de fondo cede el paso desde que se abre el cliente", Va(fondo, BAJA) && Va(nube, BAJA) && Va(barra, BAJA) && Va(edge, BAJA) && Apuntado(fondo));
                Ver("lo que tiene ventana no: alguien lo esta usando", Va(ventana, NORMAL) && !Apuntado(ventana));
                Ver("ni lo que suena, que se cortaria", Va(voz, NORMAL) && !Apuntado(voz));
                Ver("y lo cuenta una vez, no cada diez segundos", dijo("lo que está de fondo le cede el paso") && dijo("utweb"));
                int van = dicho.Count; alivia(true); Ver("sin repetirse", dicho.Count == van);

                File.WriteAllText(nube.StartInfo.FileName + ".asoma", "x");
                Ver("si alguien lo abre, vuelve a lo suyo en la vuelta siguiente", Hasta(5, delegate { return Foto.Ventanas(true).ContainsKey(nube.Id); }) && Hasta(1, delegate { alivia(false); return Va(nube, NORMAL); }) && !Apuntado(nube));
                File.Delete(nube.StartInfo.FileName + ".asoma");
                Ver("y al esconderlo otra vez, vuelve a ceder", Hasta(5, delegate { return !Foto.Ventanas(true).ContainsKey(nube.Id); }) && Hasta(1, delegate { alivia(true); return Va(nube, BAJA); }));

                encola(true);
                Ver("en la cola, lo que sobra; no el Edge que mantiene la barra de juegos de Windows (" + cola() + ")", cola() == "Discord utweb vivaldi");
                pon("calma", 0); llama("Cerrar", new object[] { foto() }); Thread.Sleep(300);
                Ver("con el cliente cargando algo, el cierre espera", cola() == "Discord utweb vivaldi" && !fondo.HasExited && !voz.HasExited && !ventana.HasExited);
                pon("calma", 1);
                Ver("y en cuanto se calma, se cierran", cierra() && fondo.HasExited && voz.HasExited && ventana.HasExited);
                Ver("la barra de juegos y su Edge siguen, cediendo el paso", Va(edge, BAJA) && Va(barra, BAJA));

                Process otra = abre("utweb", "fondo"); van = dicho.Count;
                alivia(true); encola(true);
                Ver("lo que vuelve solo no se cierra otra vez: se frena", cola() == "" && Va(otra, BAJA) && dijo("utweb vuelve a abrirse sola. Se deja de insistir: solo se frena."));
                llama("Olvidar", new object[0]); encola(true);
                Ver("ni la proxima vez que se abra LoL", cola() == "" && !otra.HasExited);
                ((HashSet<string>)lee("vuelven")).Clear(); encola(true);
                Ver("con el boton, si: lo ha pedido la persona", cola() == "utweb" && cierra() && otra.HasExited);

                // El navegador de la persona y el de la barra de juegos son el mismo programa.
                Directory.CreateDirectory(De("suyo")); Process suyo = abre(@"suyo\msedge", "ventana");
                Ver("abre su navegador", Hasta(10, delegate { return Foto.Ventanas(true).ContainsKey(suyo.Id); }));
                alivia(false); encola(true);
                Ver("con ventanas, Edge es un navegador como otro", cola() == "msedge" && cierra() && suyo.HasExited && dijo("Cerrado msedge"));
                Ver("y al irse sus ventanas, lo de la barra de juegos no se cierra", !edge.HasExited && !barra.HasExited && lee("pedido") == null && !dijo("msedge no "));
                alivia(true); Ver("vuelve a ceder el paso", Va(edge, BAJA));

                Process terco = abre("Rainmeter", "terca"); Hasta(10, delegate { return Foto.Ventanas(true).ContainsKey(terco.Id); });
                alivia(false); encola(true);
                Ver("el que no quiere cerrarse se queda, y a lo suyo, que alguien lo esta viendo", cola() == "Rainmeter" && cierra() && dijo("Rainmeter no quiso cerrarse") && Va(terco, NORMAL) && !Apuntado(terco));

                Process medias = abre("qbittorrent", "asoma"); medias.WaitForInputIdle(5000); alivia(false); encola(true);      // con su ventana escondida: se le avisa y se le espera
                bool toca = cola() == "qbittorrent"; llama("Cerrar", new object[] { foto() });
                Ver("mientras se cierra, cede el paso", toca && lee("pedido") != null && Va(medias, BAJA));
                Datos.Decidir("qbittorrent", false); llama("Cerrar", new object[] { foto() });
                Ver("si hace falta justo entonces, se queda y vuelve a lo suyo al momento", lee("pedido") == null && !medias.HasExited && Va(medias, NORMAL) && !Apuntado(medias));
                Datos.Decidir("qbittorrent", null); if (!medias.HasExited) { medias.Kill(); medias.WaitForExit(3000); }

                llama("Devolver", new object[0]);
                Ver("al cerrar LoL todo queda como estaba", Va(edge, NORMAL) && Va(barra, NORMAL) && Va(nube, NORMAL) && Cambios.Lista(true).Count == 0);
                pon("alivia", false); pon("alivio", DateTime.MinValue); encola(false);
                Ver("sin LoL abierto no se frena nada", Va(edge, NORMAL) && Va(nube, NORMAL) && Cambios.Lista(true).Count == 0);
            }
            finally
            {
                Datos.Anotado -= oye; Datos.Simular = simular;
                foreach (Process p in todos) { if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } try { File.Delete(p.StartInfo.FileName); } catch (Exception) { } }
            }

            // El pulso del cliente, con cuentas hechas a mano.
            Proc c = Hecho("LeagueClient", Reglas.MiSesion, 60), x2 = Hecho("LeagueClientUx", Reglas.MiSesion, 60), aparte = Hecho("chrome", Reglas.MiSesion, 60);
            Action<double> pulso = delegate(double nucleos) { pon("cargaHora", DateTime.UtcNow.AddSeconds(-2)); x2.Cpu += (long)(nucleos * 2e7); aparte.Cpu += 20 * 10000000L; llama("TomarPulso", new object[] { new List<Proc> { c, x2, aparte } }); };
            Func<Proc, bool> carga = delegate(Proc p) { return (bool)typeof(Vigilante).GetMethod("ClienteCargando", I).Invoke(v, new object[] { p }); };
            pon("calma", 0); pulso(1); pulso(4.5);
            Ver("sabe cuando el cliente esta cargando, sin contar a los demas", carga(c) && (int)lee("calma") == 0);
            pulso(1.2); Ver("una mirada tranquila no basta", carga(c));
            pulso(1.2); Ver("con dos seguidas, si", !carga(c));
            pulso(3); Ver("y si vuelve a moverse, se espera otra vez", carga(c));
            Ver("a los tres minutos no se espera mas", !carga(Hecho("LeagueClient", Reglas.MiSesion, 200)));

            // En que se fue el procesador.
            dicho.Clear(); Datos.Anotado += oye;
            Action<double, double> gasta = delegate(double suyo, double otro) { x2.Cpu += (long)(suyo * 1e7 * 60 * Environment.ProcessorCount / 100); aparte.Cpu += (long)(otro * 1e7 * 60 * Environment.ProcessorCount / 100); };
            List<Proc> tres = new List<Proc> { c, x2, aparte };
            llama("Contar", new object[] { tres }); gasta(30, 12); llama("Contar", new object[] { tres }); pon("usoDesde", ((DateTime)lee("usoHasta")).AddSeconds(-60));
            llama("ContarUso", new object[0]);
            Ver("apunta en que se fue el procesador con el cliente abierto", dijo("Con el cliente de LoL abierto (60 s), el procesador fue de media al 42%: LeagueClientUx 30%, chrome 12%."));
            dicho.Clear(); llama("ContarUso", new object[0]); Ver("y no lo repite", dicho.Count == 0);
            Datos.Anotado -= oye;
        }

        static Proc Hecho(string nombre, int sesion, double segundos) { Proc p = new Proc(); p.Pid = 999000 + nombre.Length; p.Nombre = nombre; p.Sesion = sesion; p.Creado = DateTime.UtcNow.AddSeconds(-segundos).ToFileTimeUtc(); return p; }
        static void Riot()
        {
            int yo = Reglas.MiSesion;
            foreach (string n in new string[] { "League of Legends", "TFTClient-Win64-Shipping", "VALORANT-Win64-Shipping", "2XKO-Win64-Shipping" }) if (!Reglas.EsJuegoDeRiot(Hecho(n, yo, 100))) Ver("reconoce " + n, false);
            Ver("reconoce los juegos de Riot, tambien el Teamfight Tactics nuevo", Reglas.EsJuegoDeRiot(Hecho("TFTClient-Win64-Shipping", yo, 100)));
            Ver("no confunde con ellos sus clientes ni otros programas", !Array.Exists(new string[] { "LeagueClient", "LeagueClientUx", "RiotClientServices", "Riot Client", "vgtray", "tftd64", "chrome" }, delegate(string n) { return Reglas.EsJuegoDeRiot(Hecho(n, yo, 100)); }));
            Ver("con un juego de Riot abierto no se cierra nada", Vigilante.RiotOcupado(new List<Proc> { Hecho("TFTClient-Win64-Shipping", yo, 500) }) && !Vigilante.RiotOcupado(new List<Proc> { Hecho("chrome", yo, 500) }));
            Ver("ni mientras Vanguard acaba de arrancar", Vigilante.RiotOcupado(new List<Proc> { Hecho("vgc", 0, 10) }) && !Vigilante.RiotOcupado(new List<Proc> { Hecho("vgc", 0, 120) }));
            Ver("el de otra persona del equipo no cuenta", !Reglas.EsJuegoDeRiot(Hecho("League of Legends", yo + 7, 500)));
            Ver("nada de lo suyo se cierra ni se frena nunca", Array.TrueForAll(new string[] { "TFTClient-Win64-Shipping", "TFTClient", "League of Legends", "LeagueClientUx", "vgc", "vgk", "vgtray", "RiotClientServices" }, delegate(string n) { return Reglas.Decidir(Hecho(n, yo, 500)) == Trato.Intocable; }));

            string raiz = De(@"Riot Games\Teamfight Tactics\Live\TFT\Binaries\Win64"), exe = Path.Combine(raiz, "TFTClient-Win64-Shipping.exe");
            Directory.CreateDirectory(raiz); File.WriteAllText(exe, "x");
            try
            {
                Datos.Poner("juego a mano", exe); Inventario.Leer();
                Ver("ni se puede colar como un juego cualquiera", !Inventario.Todos.Exists(delegate(Programa p) { return p.Tipo == Inventario.JUEGO && p.Sistema == null && p.Carpeta != null && p.Carpeta.StartsWith(De("Riot Games"), StringComparison.OrdinalIgnoreCase); }));
            }
            finally { Datos.Poner("juego a mano", ""); Inventario.Leer(); Directory.Delete(De("Riot Games"), true); }
        }

        static void Carpetas()
        {
            string suya = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), propia = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), "PanasPrueba");
            Directory.CreateDirectory(propia);
            Ver("un juego suelto en Descargas o en el Escritorio no sirve: alli hay de todo", !Inventario.CarpetaPropia(Path.Combine(suya, @"Downloads\juego.exe")) && !Inventario.CarpetaPropia(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "juego.exe")) && !Inventario.CarpetaPropia(@"C:\juego.exe"));
            Ver("en una carpeta suya, si", Inventario.CarpetaPropia(Path.Combine(propia, "juego.exe")));
            Directory.Delete(propia);
        }

        // ---------------------------------------------------------------- la cuenta, con un servidor de mentira
        static readonly List<string> pedido = new List<string>();
        static volatile string listasDelServidor;
        static TcpListener Servidor(int puerto)
        {
            TcpListener t = new TcpListener(IPAddress.Loopback, puerto); t.Start();
            Thread h = new Thread(delegate()
            {
                while (true)
                {
                    TcpClient c; try { c = t.AcceptTcpClient(); } catch (Exception) { return; }
                    using (c) try
                    {
                        NetworkStream s = c.GetStream(); StringBuilder b = new StringBuilder(); int x;
                        while (!b.ToString().EndsWith("\r\n\r\n") && (x = s.ReadByte()) >= 0) b.Append((char)x);
                        string que = Regex.Match(b.ToString(), @"^POST /api/(\S+)").Groups[1].Value;
                        byte[] d = new byte[int.Parse(Regex.Match(b.ToString(), @"Content-Length: (\d+)", RegexOptions.IgnoreCase).Groups[1].Value)];
                        for (int n = 0; n < d.Length; n += s.Read(d, n, d.Length - n)) { }
                        string cuerpo = Encoding.UTF8.GetString(d), sale = "{\"mal\":\"nada\"}";
                        lock (pedido) pedido.Add(que + " " + cuerpo);
                        if (que == "latido") sale = cuerpo.Contains("\"sesion\":\"\"") ? "{\"mal\":\"Hay que volver a entrar.\",\"fuera\":true,\"bloqueada\":false}" : "{\"nombre\":\"Ana\",\"codigo\":\"4B9A-Y287\",\"admin\":false,\"salas\":[],\"listas\":7}";
                        if (que == "entrar") sale = "{\"sesion\":\"" + new string('b', 64) + "\",\"nombre\":\"Ana\",\"codigo\":\"4B9A-Y287\",\"admin\":false}";
                        if (que == "guardar") { listasDelServidor = cuerpo; sale = "{\"cuando\":9}"; }
                        byte[] r = Encoding.UTF8.GetBytes(sale), cab = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + r.Length + "\r\nConnection: close\r\n\r\n");
                        s.Write(cab, 0, cab.Length); s.Write(r, 0, r.Length); s.Flush();
                    }
                    catch (Exception e) { Console.WriteLine("servidor de mentira: " + e.Message); }
                }
            });
            h.IsBackground = true; h.Start(); return t;
        }
        static void Pon(string campo, object v) { typeof(Cuenta).GetField(campo, S).SetValue(null, v); }

        static void SinServidor()
        {
            string u = Instalacion.Usuario, anterior = "cuenta anterior " + u, aceptada = "aceptada " + u, listas = De("listas " + u + ".txt"), aparte = De("listas de la cuenta 4B9A-Y287.txt"), teniaCuenta = Datos.Texto("cuenta " + u, "");
            bool habia = Datos.Si(aceptada, false);
            string era = Prueba.Servidor("ws://127.0.0.1:9");       // ahi no contesta nadie
            int avisos = 0; Action cuenta = delegate { avisos++; };
            TcpListener t = null;
            try
            {
                Cuenta.Cambio += cuenta;
                Pon("sesion", ""); Pon("codigo", ""); Pon("nombre", ""); Pon("bloqueada", false); Pon("callado", false);
                Datos.Poner(aceptada, true); Datos.Poner(anterior, ""); File.Delete(listas); File.Delete(aparte);
                Ver("sin cuenta, de entrada no se puede usar", !Cuenta.Vale);
                string por = Cuenta.Latir();
                Ver("si el servidor no contesta, quien ya lo usaba sigue como siempre", Cuenta.Vale && Cuenta.SinServidor && avisos == 1 && (por ?? "").Contains("No hay conexión"));
                Cuenta.Latir(); Ver("y no se repite el aviso cada vez que se pregunta", avisos == 1);
                Datos.Poner(aceptada, false); Ver("en un equipo recien estrenado, no", !Cuenta.Vale); Datos.Poner(aceptada, true);
                Datos.Poner(anterior, "Ana"); Ver("a quien salio de su cuenta, tampoco: tiene que volver a entrar", !Cuenta.Vale); Datos.Poner(anterior, "");
                Pon("sesion", new string('a', 64)); Pon("bloqueada", true); Ver("ni a una cuenta bloqueada", !Cuenta.Vale);
                por = Cuenta.Latir(true); Ver("y al comprobarla sin conexion no se dice que sigue bloqueada, sino que no hay conexion", (por ?? "").Contains("No hay conexión"));
                Pon("bloqueada", false); Ver("con una cuenta permitida, sin conexion se sigue usando", Cuenta.Vale);

                // Sale de la cuenta sin red, con canciones guardadas que no llegaron al servidor.
                Pon("nombre", "Ana"); Pon("codigo", "4B9A-Y287");
                const string MIAS = "[{\"id\":\"1\",\"nombre\":\"Lista 1\",\"canciones\":[]}]";
                File.WriteAllText(listas, MIAS); Datos.Poner("listas de " + u, 5); Datos.Poner("listas por subir " + u, true);
                Cuenta.Salir();
                Ver("al salir sin red, las listas sin subir quedan guardadas aparte", !File.Exists(listas) && File.Exists(aparte) && File.ReadAllText(aparte).Contains("Lista 1") && Cuenta.Sesion == "" && !Datos.Si("listas por subir " + u, false));

                t = Servidor(0);
                Prueba.Servidor("ws://127.0.0.1:" + ((IPEndPoint)t.LocalEndpoint).Port);
                avisos = 0; Datos.Poner(anterior, ""); Pon("callado", true);
                Ver("(sin cuenta y sin servidor, en marcha)", Cuenta.Vale);
                Cuenta.Latir();
                Ver("en cuanto el servidor contesta, se pide la cuenta", !Cuenta.Vale && !Cuenta.SinServidor && avisos == 1);
                Ver("entra", Cuenta.Entrar("Ana", "clave de prueba", false) == null && Cuenta.Vale && Cuenta.Codigo == "4B9A-Y287");
                for (int i = 0; i < 50 && listasDelServidor == null; i++) Thread.Sleep(100);
                Ver("y sus listas vuelven a su sitio y se suben, diciendo de cual partian", (listasDelServidor ?? "").Contains("Lista 1") && (listasDelServidor ?? "").Contains("\"desde\":5") && !File.Exists(aparte) && Sala.Listas.Contains("Lista 1") && Datos.Texto("listas de " + u, "") == "9" && !Datos.Si("listas por subir " + u, true));
                lock (pedido) Ver("la contraseña no viaja nunca", !pedido.Exists(delegate(string p) { return p.Contains("clave de prueba"); }));
            }
            finally
            {
                Cuenta.Cambio -= cuenta; if (t != null) t.Stop();
                Pon("sesion", ""); Pon("codigo", ""); Pon("nombre", ""); Pon("callado", false); Pon("bloqueada", false);
                Datos.Poner(aceptada, habia); Datos.Poner(anterior, ""); Datos.Poner("cuenta " + u, teniaCuenta); Datos.Poner("listas de " + u, 0); Datos.Poner("listas por subir " + u, false); File.Delete(listas); File.Delete(aparte);
                Prueba.Servidor(era);
            }
        }
    }
}
