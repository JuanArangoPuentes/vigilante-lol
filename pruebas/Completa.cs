using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// Todo el recorrido con un LoL y un juego de mentira. Solo para una maquina desechable: cierra
    /// programas, para servicios e instala y desinstala de verdad. Va en tres partes que no dependen unas de otras
    /// (lol, juegos, instalar), cada una en su maquina, para que corran a la vez.
    /// </summary>
    static class Completa
    {
        static int fallos, subidas, partidas, negadas, cargador, cuentas, solas;
        static string dir;

        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) fallos++; }
        static Process Falso(string nombre, string modo) { return Falso(dir, nombre, modo); }
        static Process Falso(string carpeta, string nombre, string modo)
        {
            string f = Path.Combine(carpeta, nombre + ".exe");
            File.Copy(Path.Combine(dir, "falso.exe"), f, true);
            return Process.Start(new ProcessStartInfo(f, modo) { UseShellExecute = false });
        }
        static int Orden(string exe, string args, bool callada = true)
        {
            using (Process p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = callada })) return p.WaitForExit(90000) ? p.ExitCode : -999;
        }
        // ---- el programa instalado
        static string Tarea { get { return "\"" + Datos.NOMBRE + " " + Instalacion.Usuario + "\""; } }
        static bool EnArranque { get { return Orden("schtasks.exe", "/query /tn " + Tarea) == 0; } }
        /// <summary>El que este abierto y no sea ese, o null.</summary>
        static Process Abierto(int menos)
        {
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Instalacion.EXE))) if (p.Id != menos) return p;
            return null;
        }
        static int Vistas(Process p) { return Foto.Escondidas(p.Id).FindAll(delegate(IntPtr h) { return Nativo.IsWindowVisible(h); }).Count; }
        static string Plan()
        {
            using (Process p = Process.Start(new ProcessStartInfo("powercfg.exe", "/getactivescheme") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                return Regex.Match(p.StandardOutput.ReadToEnd(), "[0-9a-f]{8}-[0-9a-f-]{27}").Value;
        }

        /// <summary>El diario se escribe antes de cada cambio: si no sale ahi, no se toco.</summary>
        static bool Apuntado(params Process[] l)
        {
            foreach (string[] c in Cambios.Lista(true))
                foreach (Process p in l) if (c[0] == "proceso" && c[1].StartsWith(p.Id + ":")) return true;
            return false;
        }

        const ProcessPriorityClass NORMAL = ProcessPriorityClass.Normal, BAJA = ProcessPriorityClass.BelowNormal;
        static bool Van(ProcessPriorityClass c, params Process[] l) { return Array.TrueForAll(l, delegate(Process p) { p.Refresh(); return !p.HasExited && p.PriorityClass == c; }); }
        static Button Boton(Control c, string texto)
        {
            foreach (Control x in c.Controls)
            {
                Button b = x as Button;
                if (b != null && b.Text.StartsWith(texto)) return b;
                b = Boton(x, texto);
                if (b != null) return b;
            }
            return null;
        }
        static T Campo<T>(object o, string n) { return (T)o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
        static void Pulsar(Control b) { typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(b, new object[] { EventArgs.Empty }); }

        static void PrimerUso(Vigilante v)
        {
            try
            {
                using (Ventana w = new Ventana(v))
                {
                    GC.KeepAlive(w.Handle);
                    ListView l = Campo<ListView>(w, "instaladas");
                    w.Ir("Aplicaciones");
                    GC.KeepAlive(l.Handle);
                    Dictionary<string, bool> m = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    foreach (ListViewItem i in l.Items) { m[i.Name] = i.Checked; if (i.SubItems[2].Text != "") Console.WriteLine("         " + (i.Checked ? "[x] " : "[ ] ") + i.Text + " | " + i.SubItems[1].Text); }
                    Console.WriteLine("         en la lista: " + l.Items.Count + ", del sistema: " + Campo<ListView>(w, "sistema").Items.Count);
                    Ver("marca por defecto lo que no es del sistema", m["utweb"] && m["vivaldi"] && m["otrorara"] && m["cosarara"] && m["Discord"] && m["winword"]);
                    Ver("no marca la copia en la nube", !m["OneDrive"]);
                    Ver("no ensena los ventiladores, Vanguard ni el cliente", !m.ContainsKey("FireStorm") && !m.ContainsKey("FanControl") && !m.ContainsKey("vgtray") && !m.ContainsKey("LeagueClientUx"));
                    // Los programas de la maquina de pruebas se conservan: cerrarlos cortaria la prueba.
                    foreach (ListViewItem i in l.Items) if (Regex.IsMatch(i.Text + i.Name, "runner|hosted|provjob|agent|cosarara", RegexOptions.IgnoreCase)) { i.Checked = (bool)i.Tag; if (i.Checked) i.Checked = false; }
                    Pulsar(Boton(w, "Así está bien"));
                    w.Ir("Juego"); w.Ir("Estado"); w.Ir("Ajustes"); w.Ir("Panel");
                }
            }
            catch (Exception e) { Console.WriteLine(e); Ver("el primer uso no falla", false); }
        }

        const string EQUILIBRADO = "381b4222-f694-41f0-9685-ff5bb260df2e", ALTO = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        static Process discord, tray, ux, fondo, ventana, terca, rara, nube, ventilador, llamada, word, otra, gpu, educada, noquiere, barra, asistente, edge, suyo, reabierto;
        static readonly List<Process> todos = new List<Process>();
        static Process[] deWindows;
        static Vigilante v;

        /// <summary>Windows para estos servicios solo cuando llevan un rato sin usarse: se encienden justo antes de mirarlos.</summary>
        static void Encender()
        {
            foreach (string s in new string[] { "BITS", "DoSvc" })
                try { using (ServiceController c = new ServiceController(s)) { if (c.Status == ServiceControllerStatus.Stopped) c.Start(); c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15)); } }
                catch (Exception e) { Console.WriteLine("servicio " + s + ": " + e.Message); }
        }

        /// <summary>Espera a que pase algo, sin quedarse mas de la cuenta.</summary>
        static bool Hasta(int segundos, Func<bool> que)
        {
            for (int i = 0; i < segundos * 2; i++) { if (que()) return true; Thread.Sleep(500); }
            return que();
        }

        public static int Correr(string parte)
        {
            if (Environment.GetEnvironmentVariable("CI") != "true") { Console.WriteLine("Solo en una maquina de pruebas desechable (CI=true)."); return 2; }
            dir = AppDomain.CurrentDomain.BaseDirectory;
            Datos.Anotado += delegate(string s) { Console.WriteLine("         " + s); if (s.Contains("prioridad del juego")) subidas++; if (s.Contains("EMPIEZA PARTIDA")) partidas++; if (s.Contains("Rainmeter no quiso cerrarse") || s.Contains("Slack pidió no cerrarse")) negadas++; if (s.StartsWith("Con el cliente de LoL abierto (")) cuentas++; if (s.StartsWith("utweb vuelve a abrirse sola")) solas++; };
            Console.WriteLine("parte=" + parte + "  admin=" + Datos.EsAdmin + "  nucleos=" + Environment.ProcessorCount + "  datos=" + Datos.Carpeta);
            Prueba.Servidor("");
            if (parte == "lol") { Preparar(true); ConLol(); }
            else if (parte == "juegos") { Preparar(false); OtrosJuegos(); }
            else if (parte == "instalar") Resto();
            else { Console.WriteLine("Falta la parte: lol, juegos o instalar."); return 2; }
            if (v != null) v.Parar();
            if (parte == "juegos") { Console.WriteLine("LO QUE SE GUARDA Y SE DEVUELVE"); fallos += Motor.Correr(""); }      // con el vigilante parado: toca los mismos archivos
            foreach (Process x in todos) if (!x.HasExited) x.Kill();
            foreach (Process x in new Process[] { reabierto, edge }) if (x != null && !x.HasExited) x.Kill();
            Console.WriteLine(fallos == 0 ? "TODO BIEN" : fallos + " FALLOS");
            return fallos == 0 ? 0 : 1;
        }

        /// <summary>Abre los programas de mentira y el vigilante, y hace el primer uso.</summary>
        static void Preparar(bool conCliente)
        {
            discord = Falso("Discord", "fondo"); tray = Falso("vgtray", "fondo"); ux = conCliente ? Falso("LeagueClientUx", "fondo") : null;
            fondo = Falso("utweb", "fondo"); ventana = Falso("vivaldi", "ventana"); terca = Falso("Rainmeter", "terca"); rara = Falso("cosarara", "fondo");
            nube = Falso("OneDrive", "asoma"); ventilador = Falso("FanControl", "fondo"); llamada = Falso("Telegram", "fondo"); word = Falso("winword", "terca"); otra = Falso("otrorara", "ventana"); gpu = Falso("FireStorm", "fondo");
            educada = Falso("Spotify", "bandeja"); noquiere = Falso("Slack", "noquiere");
            // Lo que Windows abre con cada juego: cerrarlo lo haria volver y sacaria de la partida.
            barra = Falso("GameBar", "bandeja"); asistente = Falso("EdgeGameAssist", "fondo");
            string aparte = Path.Combine(dir, "aparte"); Directory.CreateDirectory(aparte);
            suyo = Falso(aparte, "msedge", "fondo");        // el que mantiene su asistente aunque no se juegue
            deWindows = new Process[] { barra, asistente, suyo };
            todos.AddRange(new Process[] { discord, tray, fondo, ventana, terca, rara, nube, ventilador, llamada, word, otra, gpu, educada, noquiere, barra, asistente, suyo });
            if (ux != null) todos.Add(ux);
            // Asi apunta Windows que un programa esta usando el microfono.
            string micro = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged\" + Path.Combine(dir, "Telegram.exe").Replace('\\', '#');
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(micro)) k.SetValue("LastUsedTimeStop", 0L, RegistryValueKind.QWord);
            Thread.Sleep(1500);
            // Un proceso nace con la prioridad baja de quien lo abre: se parte de Normal para ver quien la cambia.
            foreach (Process x in todos) x.PriorityClass = ProcessPriorityClass.Normal;
            Orden("powercfg.exe", "/setactive " + EQUILIBRADO);
            Encender();
            // Como en un portatil sin enchufar: solo cambia lo que se dice.
            typeof(Vigilante).GetField("gastaBateria", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, new Func<bool>(delegate { return true; }));
            v = new Vigilante();
            v.SinCargador += delegate { cargador++; };
            v.Empezar();

            Console.WriteLine("ANTES DE ACEPTAR LA LISTA");
            for (int i = 0; i < 60 && !Inventario.Listo; i++) Thread.Sleep(500);
            Thread.Sleep(8000);
            Ver("lee los programas del PC (" + Inventario.Todos.Count + ")", Inventario.Listo && Inventario.Todos.Count > 20);
            Ver("no toca nada", !fondo.HasExited && v.Ahora.Fase == Fase.Esperando);
            Console.WriteLine("PRIMER USO: LA LISTA Y EL BOTON EMPEZAR");
            Thread h = new Thread(delegate() { PrimerUso(v); });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
            Ver("acepta la lista", h.Join(60000) && Datos.Si("aceptada " + Instalacion.Usuario, false));
            Ver("solo guarda lo que decidio la persona", Datos.Decision("otrorara") == true && Datos.Decision("OneDrive") == null && Datos.Decision("vivaldi") == null);
        }

        static void ConLol()
        {
            Console.WriteLine("CLIENTE ABIERTO");
            Thread.Sleep(15000);
            Ver("sin Vanguard en marcha no cierra nada", v.Ahora.Fase == Fase.Cliente && !fondo.HasExited && !discord.HasExited && !ventana.HasExited);
            Ver("pero lo que esta de fondo ya cede el paso", Van(BAJA, fondo, rara, nube, noquiere) && Van(BAJA, deWindows) && Apuntado(rara));
            Ver("no lo que tiene ventana, ni lo que suena, ni la llamada", Van(NORMAL, ventana, terca, word, otra, discord, educada, llamada));
            Ver("ni nada de LoL, de Vanguard o de los ventiladores", Van(NORMAL, ux, tray, ventilador, gpu) && !Apuntado(ux, tray, ventilador, gpu));
            Ver("y la energia sube desde que se abre, que es cuando mas falta hace (PC de mesa: plan de alto rendimiento)", Plan() == ALTO);
            string asoma = Path.Combine(dir, "OneDrive.exe.asoma"); File.WriteAllText(asoma, "x");
            Ver("si alguien abre la ventana de uno frenado, vuelve a lo suyo en unos segundos", Hasta(8, delegate { return Van(NORMAL, nube); }) && !Apuntado(nube));
            File.Delete(asoma);
            Ver("y al cerrarla cede otra vez", Hasta(20, delegate { return Van(BAJA, nube); }));
            Process vgc = Falso("vgc", "fondo");
            vgc.PriorityClass = ProcessPriorityClass.Normal;
            Thread.Sleep(20000);
            Ver("ni mientras Vanguard arranca", !fondo.HasExited && !discord.HasExited && !ventana.HasExited);
            Ver("cuando termina de arrancar, cierra lo que esta de fondo", Hasta(100, delegate { return fondo.HasExited; }));
            Thread.Sleep(1000); Process vuelta = Falso("utweb", "fondo"); vuelta.PriorityClass = NORMAL; todos.Add(vuelta);       // algo la abre otra vez nada mas cerrarla
            Ver("y acaba con todo", Hasta(100, delegate { return v.Ahora.Limpio; }));
            Ver("tambien Discord sin llamada", discord.HasExited);
            Ver("lo que vuelve a abrirse solo se frena, sin insistir", Hasta(15, delegate { return Van(BAJA, vuelta) && solas == 1; }));
            Ver("y lo que tiene ventana, antes de empezar la partida", ventana.HasExited && otra.HasExited);
            Ver("avisa antes de cerrar y le da tiempo a guardar", educada.HasExited && File.Exists(Path.Combine(dir, "Spotify.exe.guardado")));
            Ver("si un programa pide no cerrarse, lo respeta", !noquiere.HasExited);
            Ver("no fuerza una ventana que no se quiere cerrar", !terca.HasExited && !word.HasExited);
            Ver("fase = Cliente", v.Ahora.Fase == Fase.Cliente);
            Ver("no corta una llamada", !llamada.HasExited);
            Ver("no mata la copia en la nube ni el control de ventiladores", !nube.HasExited && !ventilador.HasExited && !gpu.HasExited);
            Ver("apunta lo que cierra para el panel (" + v.Cerradas.Count + ")", v.Cerradas.Count >= 5);
            Ver("no cierra Game Bar, ni su asistente, ni el Edge que mantiene", Array.TrueForAll(deWindows, delegate(Process x) { return !x.HasExited; }));
            Ver("y la energia sigue alta", Plan() == ALTO);
            Ver("con bateria, avisa una sola vez de que conviene enchufarlo antes de jugar", cargador == 1);

            Console.WriteLine("EMPIEZA LA PARTIDA");
            // Windows para estos servicios solo cuando llevan un rato sin usarse: se encienden otra vez justo ahora.
            Encender();
            Process juego = Falso("League of Legends", "ventana");
            edge = Falso("msedge", "ventana");              // el que abre Game Bar al empezar
            edge.PriorityClass = ProcessPriorityClass.Normal;
            deWindows = new Process[] { barra, asistente, suyo, edge };
            Thread.Sleep(15000); juego.Refresh();
            Ver("apunta en que se fue el procesador con el cliente abierto", cuentas == 1);
            Ver("no toca el juego mientras arranca", juego.PriorityClass != ProcessPriorityClass.High && juego.PriorityClass != ProcessPriorityClass.AboveNormal);
            Thread.Sleep(45000); juego.Refresh();
            Ver("ni en el primer minuto", juego.PriorityClass != ProcessPriorityClass.High && juego.PriorityClass != ProcessPriorityClass.AboveNormal);
            Thread.Sleep(40000);
            foreach (Process x in todos) x.Refresh();
            foreach (Process x in deWindows) x.Refresh();
            vgc.Refresh(); Ver("no toca el servicio de Vanguard", !vgc.HasExited && vgc.PriorityClass == ProcessPriorityClass.Normal && !Apuntado(vgc));
            juego.Refresh();
            Ver("fase = Partida", v.Ahora.Fase == Fase.Partida);
            Ver("cierra el navegador con ventana y el desconocido que se acepto", ventana.HasExited && otra.HasExited);
            Ver("no fuerza al que no quiere cerrarse", !terca.HasExited && !word.HasExited);
            Ver("lo que ya se nego en el cliente no se reintenta, se frena", negadas == 2 && terca.PriorityClass == ProcessPriorityClass.BelowNormal && Apuntado(terca) && Apuntado(noquiere));
            Ver("no cierra el desconocido que se desmarco, lo frena", !rara.HasExited && rara.PriorityClass == ProcessPriorityClass.BelowNormal);
            Ver("sube la prioridad del juego cuando ya cargo", juego.PriorityClass == ProcessPriorityClass.AboveNormal);
            Ver("ni en la partida cierra Game Bar ni su Edge, los frena", Array.TrueForAll(deWindows, delegate(Process x) { return !x.HasExited && x.PriorityClass == ProcessPriorityClass.BelowNormal; }));
            Ver("no toca Vanguard ni el cliente", !tray.HasExited && !ux.HasExited && tray.PriorityClass == ProcessPriorityClass.Normal && ux.PriorityClass == ProcessPriorityClass.Normal);
            Ver("en partida tampoco corta la llamada, la nube ni los ventiladores", !llamada.HasExited && !nube.HasExited && !ventilador.HasExited && !gpu.HasExited);
            Ver("no frena los ventiladores ni la llamada", ventilador.PriorityClass == ProcessPriorityClass.Normal && gpu.PriorityClass == ProcessPriorityClass.Normal && llamada.PriorityClass == ProcessPriorityClass.Normal);
            Ver("ninguno de esos sale en el diario de cambios", !Apuntado(tray, ux, ventilador, gpu, llamada) && Apuntado(rara));
            Ver("PC de mesa: plan de alto rendimiento", Plan() == ALTO);
            Ver("abre el juego una sola vez", subidas == 0);
            juego.PriorityClass = ProcessPriorityClass.Normal;
            Thread.Sleep(65000); juego.Refresh();
            Ver("si el juego la baja, no insiste: un solo contacto por partida", juego.PriorityClass == ProcessPriorityClass.Normal);
            List<string> servicios = new List<string>();
            foreach (string[] c in Cambios.Lista(true)) if (c[0] == "servicio") servicios.Add(c[1]);
            Ver("pausa servicios de Windows: " + string.Join(", ", servicios.ToArray()), servicios.Count > 0);
            reabierto = Falso("vivaldi", "ventana"); reabierto.PriorityClass = NORMAL;
            Ver("lo que se abre en plena partida cede el paso enseguida", Hasta(8, delegate { return Van(BAJA, reabierto); }));
            Thread.Sleep(62000);
            Ver("y no se cierra", Van(BAJA, reabierto));
            Datos.Decidir("vivaldi", false);
            Ver("si se quita de la lista a mitad de partida, deja de estar frenado al momento", Hasta(20, delegate { reabierto.Refresh(); return reabierto.PriorityClass == ProcessPriorityClass.Normal; }) && !Apuntado(reabierto));
            Datos.Decidir("vivaldi", null);
            Ver("y si vuelve a la lista, el repaso lo frena otra vez", Hasta(70, delegate { reabierto.Refresh(); return reabierto.PriorityClass == ProcessPriorityClass.BelowNormal; }));

            Console.WriteLine("TERMINA LA PARTIDA");
            juego.Kill();
            Thread.Sleep(15000);
            Ver("con el cliente aun abierto, lo que tiene ventana vuelve a lo suyo", Hasta(10, delegate { return Van(NORMAL, terca, word, reabierto); }));
            Ver("y lo de fondo sigue cediendo el paso", Van(BAJA, rara, nube, vuelta));
            foreach (string s in servicios) using (ServiceController c = new ServiceController(s)) Ver("vuelve a encender " + s, c.Status == ServiceControllerStatus.Running || c.Status == ServiceControllerStatus.StartPending);
            Ver("la energia sigue alta", Plan() == ALTO && v.Ahora.Fase == Fase.Cliente);
            Ver("y lo que no quiso cerrarse no se vuelve a intentar", !terca.HasExited && !noquiere.HasExited);
            ux.Kill(); vgc.Kill();
            Thread.Sleep(10000);
            Ver("al cerrar LoL no deja nada apuntado", Cambios.Lista(true).Count == 0);
            Ver("devuelve el plan de energia", Plan() == EQUILIBRADO);
            Ver("y suelta lo que estaba frenado", Van(NORMAL, rara, nube, vuelta, terca, word, noquiere, reabierto));
            Ver("tambien Game Bar y su Edge, sin haberlos cerrado", Van(NORMAL, deWindows));
        }

        static void OtrosJuegos()
        {
            Console.WriteLine("OTRO JUEGO CON PRIORIDAD TOTAL");
            string carpeta = @"C:\JuegoDePrueba";
            Directory.CreateDirectory(carpeta);
            File.Copy(Path.Combine(dir, "falso.exe"), Path.Combine(carpeta, "MiJuego.exe"), true);
            Datos.Poner("juego a mano", Path.Combine(carpeta, "MiJuego.exe"));
            Inventario.Leer();
            List<string[]> lista = Juegos.Lista();
            Ver("LoL sale el primero", lista[0][0] == Juegos.LOL && Juegos.EsLol);
            Ver("aparece el juego anadido a mano", lista.Exists(delegate(string[] j) { return j[0] == carpeta; }));
            Juegos.Elegir(carpeta);
            Process lanzador = Falso(carpeta, "MiJuegoLauncher", "ventana"), selector = Falso(carpeta, "MiSelector", "ventana");
            Thread.Sleep(10000);
            Process mio = Falso(carpeta, "MiJuego", "dibuja");
            mio.PriorityClass = ProcessPriorityClass.Normal;
            Thread.Sleep(45000); mio.Refresh(); lanzador.Refresh();
            Console.WriteLine("         FPS medidos: " + v.Ahora.Fps.ToString("0.0") + (File.Exists(Path.Combine(carpeta, "MiJuego.exe.guardado")) ? " (" + File.ReadAllText(Path.Combine(carpeta, "MiJuego.exe.guardado")) + ")" : ""));
            Ver("lo detecta y no le cambia la prioridad", v.Ahora.Fase == Fase.Partida && mio.PriorityClass == ProcessPriorityClass.Normal);
            Ver("pasar del selector al juego no es otra partida", partidas == 1);
            Ver("no cierra su lanzador", !lanzador.HasExited);
            Ver("mide sus FPS sin tocarlo", v.Ahora.Fps > 45 && v.Ahora.Fps < 70);
            Juegos.Elegir(Juegos.LOL);
            Thread.Sleep(8000); mio.Refresh();
            Ver("si se elige otro juego a mitad, suelta el de antes", v.Ahora.Fase == Fase.Esperando);
            Juegos.Elegir(carpeta);
            Thread.Sleep(5000);
            mio.Kill(); Thread.Sleep(14000);
            Ver("al cerrar el juego no toma a su selector por otra partida", v.Ahora.Fase == Fase.Esperando);
            lanzador.Kill(); selector.Kill();
            Ver("guarda la partida para el panel", Historia.Partidas().Count >= 1 && Historia.Ultima().Length > 1);

            Console.WriteLine("UNA PARTIDA SIN TOCAR NADA, PARA COMPARAR");
            string[] serie = new string[90];
            for (int i = 0; i < serie.Length; i++) serie[i] = "60";
            for (int i = 3; i > 0; i--) File.AppendAllText(Path.Combine(Datos.Carpeta, "partidas.txt"), DateTime.Now.AddMinutes(-i).ToString("yyyy-MM-dd HH:mm") + "\t" + carpeta + "\t60.0\t50\t0\t\t" + string.Join(" ", serie) + "\tcon\r\n");
            Datos.Poner("cerro", "");                               // como recien encendido el PC
            Encender();
            mio = Falso(carpeta, "MiJuego", "dibuja");
            Thread.Sleep(50000);                                    // a los 30 segundos es cuando se tocaria todo
            foreach (Process x in todos) x.Refresh();
            Ver("reconoce que toca comparar", v.Control && v.Ahora.Fase == Fase.Partida);
            Ver("no frena, ni cierra, ni para, ni cambia nada", Cambios.Lista(true).Count == 0 && !ventana.HasExited && ventana.PriorityClass == ProcessPriorityClass.Normal && rara.PriorityClass == ProcessPriorityClass.Normal && Plan() == EQUILIBRADO);
            Ver("pero mide los FPS", v.Ahora.Fps > 45 && v.Ahora.Fps < 70);
            mio.Kill();
            Ver("termina", Hasta(20, delegate { return v.Ahora.Fase == Fase.Esperando; }));
            Ver("y queda apuntada como jugada sin el programa", Historia.Partidas()[0].Length == 8 && Historia.Partidas()[0][7] == "sin" && !v.Control);

            Console.WriteLine("VOLVER A ABRIR LO QUE SE CERRO");
            Func<int> cuantos = delegate { return Process.GetProcessesByName("vivaldi").Length; };
            foreach (Process x in new Process[] { discord, fondo, otra, educada, noquiere, terca, word }) if (!x.HasExited) x.Kill();        // para que solo quede uno que cerrar
            Datos.Poner("reabrir", true); Datos.Poner("comparar", false); Vigilante.EsperaReabrir = 5;
            Thread.Sleep(3000);
            v.LimpiarYa();
            Ver("el boton cierra el que tiene ventana", Hasta(90, delegate { return ventana.HasExited; }));
            Thread.Sleep(12000);
            Ver("y no lo vuelve a abrir antes de haber jugado", cuantos() == 0);
            mio = Falso(carpeta, "MiJuego", "dibuja");
            Ver("empieza el juego", Hasta(30, delegate { return v.Ahora.Fase == Fase.Partida; }) && cuantos() == 0);
            mio.Kill();
            Ver("al terminar de jugar lo vuelve a abrir", Hasta(45, delegate { return cuantos() > 0; }));
            foreach (Process x in Process.GetProcessesByName("vivaldi")) x.Kill();
            Datos.Poner("reabrir", false); Datos.Poner("comparar", true);

            Console.WriteLine("SIN CUENTA NO HACE NADA");
            Ver("sin nada en marcha", Hasta(20, delegate { return v.Ahora.Fase == Fase.Esperando; }));
            Datos.Poner("cuenta anterior " + Instalacion.Usuario, "Ana");       // salio de su cuenta: tiene que volver a entrar
            Prueba.Servidor("ws://127.0.0.1:9");
            Cuenta.Latir();
            mio = Falso(carpeta, "MiJuego", "dibuja");
            Thread.Sleep(45000);                                    // a los 30 segundos es cuando se tocaria todo
            rara.Refresh();
            Ver("con un juego abierto y sin cuenta no toca nada", !Cuenta.Vale && v.Ahora.Fase == Fase.Esperando && Cambios.Lista(true).Count == 0 && rara.PriorityClass == ProcessPriorityClass.Normal);
            Datos.Poner("cuenta anterior " + Instalacion.Usuario, "");
            Cuenta.Latir();
            Ver("quien nunca tuvo cuenta y ya lo usaba, sin servidor sigue como siempre", Cuenta.SinServidor && Hasta(20, delegate { return v.Ahora.Fase == Fase.Partida; }));
            Prueba.Servidor("");
            mio.Kill();
            Ver("y termina", Hasta(20, delegate { return v.Ahora.Fase == Fase.Esperando; }));
            Juegos.Elegir(Juegos.LOL);

            Console.WriteLine("GRAFICOS DE TF2 Y DE UNREAL");
            fallos += Prueba.Graficos2(@"C:\JuegosFalsos");

            Console.WriteLine("GRAFICOS DE UNITY, MINECRAFT Y ROBLOX");
            fallos += Prueba.Graficos3(@"C:\JuegosFalsos");

            Console.WriteLine("CUENTAS DE LAS PARTIDAS");
            fallos += Prueba.Cuentas(@"C:\JuegosFalsos");

            Console.WriteLine("SE VA LA LUZ A MITAD DE PARTIDA");
            Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Pid == rara.Id; });
            Ajustes.Frenar(p); rara.Refresh();
            Ver("frenado", rara.PriorityClass == ProcessPriorityClass.BelowNormal);
            Ajustes.Restaurar(); rara.Refresh();
            Ver("al volver a abrirse lo arregla", rara.PriorityClass == ProcessPriorityClass.Normal);
        }

        static void Resto()
        {
            Datos.Poner("aceptada " + Instalacion.Usuario, true);
            Inventario.Leer();
            Console.WriteLine("DESHACER CAMBIOS DEL REGISTRO");
            const string RAMA = @"Software\Panas-prueba";
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RAMA)) k.SetValue("b", new byte[] { 2, 0, 1 }, RegistryValueKind.Binary);
            Cambios.Registro(RAMA, "a", 1, RegistryValueKind.DWord);
            Cambios.Registro(RAMA, "b", new byte[] { 3 }, RegistryValueKind.Binary);
            Cambios.Registro(RAMA, @"C:\ruta con | raya.exe", "x", RegistryValueKind.String);
            string queda = Instalacion.DeshacerTodo();
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RAMA)) Ver("vuelve a como estaba (" + queda + ")", k.ValueCount == 1 && ((byte[])k.GetValue("b")).Length == 3);

            Console.WriteLine("LA SALA DE VOZ Y EL PROGRAMA");
            fallos += Prueba.SalaLocal(true);

            Console.WriteLine("DIAGNOSTICO Y CODIGO DE AYUDA");
            Diagnostico d = new Diagnostico(null);
            d.Hacer();
            string codigo = d.Codigo(new Vigilante().Cerradas);
            Console.WriteLine(codigo);
            Ver("ninguna revision falla", codigo.IndexOf("no se pudo revisar", StringComparison.Ordinal) < 0);
            Ver("el codigo esta entero y sin el nombre de usuario", codigo.Contains("FIN DEL CÓDIGO") && !Regex.IsMatch(codigo, @"\b" + Environment.UserName + @"\b", RegexOptions.IgnoreCase));

            Instalar();
        }

        static void Instalar()
        {
            Console.WriteLine("INSTALAR ENCIMA DE LA VERSION VIEJA");
            string viejo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Vigilante LoL"), tarea = "Vigilante LoL " + Instalacion.Usuario;
            Directory.CreateDirectory(Path.Combine(viejo, "datos"));
            File.WriteAllText(Path.Combine(viejo, @"datos\ajustes.txt"), "gráficos=1\r\n");
            Process antiguo = Falso(viejo, "VigilanteLoL", "fondo");
            Orden("schtasks.exe", "/create /f /tn \"" + tarea + "\" /tr notepad.exe /sc onlogon");
            string exe = Directory.GetFiles(Path.Combine(dir, @"..\salida"), "*.exe")[0], carpeta = @"C:\Mis juegos\" + Datos.NOMBRE, puesto = Path.Combine(carpeta, Instalacion.EXE);
            int r = Orden(exe, "--instalar \"" + carpeta + "\"");
            Ver("instala en la carpeta elegida (" + r + ")", r == 0 && File.Exists(puesto) && Instalacion.Instalada == carpeta);
            Ver("quita la version vieja y su arranque con Windows", antiguo.HasExited && !Directory.Exists(viejo) && Orden("schtasks.exe", "/query /tn \"" + tarea + "\"") != 0);
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Datos.NOMBRE + ".lnk"), menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Datos.NOMBRE + ".lnk");
            Ver("crea los accesos directos", File.Exists(lnk) && File.Exists(menu));
            bool escribe = false;
            foreach (FileSystemAccessRule a in Directory.GetAccessControl(carpeta).GetAccessRules(true, true, typeof(SecurityIdentifier)))
                if ((a.FileSystemRights & FileSystemRights.WriteData) != 0 && !Regex.IsMatch(a.IdentityReference.Value, "^S-1-5-(18|32-544)$")) escribe = true;
            Ver("solo un administrador puede cambiar el programa", !escribe);
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Instalacion.ID)) Ver("sale en las aplicaciones de Windows", k != null && (string)k.GetValue("DisplayName") == Datos.NOMBRE);

            // La tarea de verdad, la que lo abre al encender el PC: aqui se le pide a Windows que la lance.
            Ver("queda puesto para abrirse con Windows", EnArranque);
            Datos.Poner("novedades", "0.1");
            Process uno = null;
            r = Orden("schtasks.exe", "/run /tn " + Tarea);
            Ver("Windows lo abre (" + r + ")", Hasta(30, delegate { return (uno = Abierto(0)) != null; }));
            if (uno == null) { Orden("schtasks.exe", "/query /v /fo list /tn " + Tarea, false); uno = Process.Start(new ProcessStartInfo(puesto, Arranque.ORDEN) { UseShellExecute = false }); }
            Thread.Sleep(9000); uno.Refresh();
            Ver("sin ensenar ninguna ventana", !uno.HasExited && Vistas(uno) == 0);
            Orden("schtasks.exe", "/run /tn " + Tarea); Thread.Sleep(4000);
            Ver("cuando Windows mira que siga encendido, no abre otro", Abierto(uno.Id) == null && !uno.HasExited);
            uno.Kill(); uno.WaitForExit(); Process era = uno; uno = null;
            Orden("schtasks.exe", "/run /tn " + Tarea);
            Ver("y si se ha caido, vuelve", Hasta(30, delegate { return (uno = Abierto(era.Id)) != null; }));
            if (uno == null) uno = Process.Start(new ProcessStartInfo(puesto, Arranque.ORDEN) { UseShellExecute = false });
            Thread.Sleep(5000);

            // Al abrirlo desde el escritorio ensena la ventana del que ya esta. Viniendo de una versión anterior trae la hoja de
            // novedades: aquí se comprueba y se cierra, porque lo que mira el resto de la prueba es la ventana del programa.
            using (Process p = Process.Start(new ProcessStartInfo(puesto) { UseShellExecute = false })) Ver("al abrirlo desde el escritorio no se abre otro", p.WaitForExit(10000) && p.ExitCode == 0 && !uno.HasExited);
            Hasta(10, delegate { return Vistas(uno) == 2; }); uno.Refresh();
            IntPtr hoja = Foto.Escondidas(uno.Id).Find(delegate(IntPtr w) { return w != uno.MainWindowHandle && Nativo.IsWindowVisible(w); });
            Ver("tras actualizarse enseña la hoja de novedades", hoja != IntPtr.Zero);
            if (hoja != IntPtr.Zero) { Nativo.PostMessage(hoja, 0x10, IntPtr.Zero, IntPtr.Zero); Thread.Sleep(2500); uno.Refresh(); }
            Ver("se abre y ensena su ventana", !uno.HasExited && uno.MainWindowTitle == Datos.NOMBRE);
            Console.WriteLine("         memoria: " + (uno.PrivateMemorySize64 >> 20) + " MB");
            Process otro = Process.Start(new ProcessStartInfo(puesto) { UseShellExecute = false });
            Ver("abrirlo otra vez no abre otro", otro.WaitForExit(10000) && !uno.HasExited);
            TimeSpan cpu = uno.TotalProcessorTime;
            Nativo.PostMessage(uno.MainWindowHandle, 0x112, new IntPtr(0xF060), IntPtr.Zero); Thread.Sleep(3000); uno.Refresh();
            Ver("al cerrar la ventana sigue en segundo plano", !uno.HasExited && uno.MainWindowHandle == IntPtr.Zero);
            cpu = uno.TotalProcessorTime; Thread.Sleep(20000); uno.Refresh();
            double uso = (uno.TotalProcessorTime - cpu).TotalMilliseconds / 20000 / Environment.ProcessorCount * 100;
            Ver("en segundo plano casi no gasta (" + uso.ToString("0.00") + "% del procesador)", uso < 1);

            Console.WriteLine("ACTUALIZAR Y DESINSTALAR");
            r = Orden(exe, "--instalar --abrir \"" + carpeta + "\"");
            Ver("se actualiza con el programa abierto (" + r + ")", r == 0 && uno.HasExited && File.Exists(puesto));
            uno = Abierto(uno.Id); Ver("y como estaba sin ventana, el nuevo se abre igual", uno != null && Vistas(uno) == 0);
            r = Orden(puesto, "--quitar --silencio");
            Thread.Sleep(12000);
            Ver("se desinstala sin dejar rastro (" + r + ")", r == 0 && !EnArranque && Abierto(0) == null && !Directory.Exists(carpeta) && !Directory.Exists(Datos.Carpeta) && !File.Exists(lnk) && !File.Exists(menu) && Instalacion.Instalada == null);
            string[] espera; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager")) espera = k.GetValue("PendingFileRenameOperations") as string[] ?? new string[0];
            string[] quedan = Directory.GetFiles(Path.GetTempPath(), Instalacion.ID + "-*.tmp");
            Ver("lo unico que queda es el .exe que estaba abierto, y Windows lo borra al encender (" + quedan.Length + ")", quedan.Length == 1 && Array.Exists(espera, delegate(string s) { return s.EndsWith(Path.GetFileName(quedan[0]), StringComparison.OrdinalIgnoreCase); }));
            AMano(exe);
            Publicada(exe);
        }

        /// <summary>Como lo instala una persona: abre lo que ha descargado y va pulsando los botones.</summary>
        static void AMano(string exe)
        {
            Console.WriteLine("SE INSTALA A MANO, PULSANDO LOS BOTONES");
            string bajado = Path.Combine(dir, "Instalar-PanasCrewGameBoost (1).exe"), carpeta = Instalacion.Defecto, puesto = Path.Combine(carpeta, Instalacion.EXE); File.Copy(exe, bajado, true);
            Process p = Process.Start(new ProcessStartInfo(bajado) { UseShellExecute = false }), otro = null; IntPtr w = IntPtr.Zero;
            Func<string, bool> pulsa = delegate(string que) { bool ya = Hasta(20, delegate { w = Foto.Escondidas(p.Id).Find(delegate(IntPtr h) { return Nativo.IsWindowVisible(h); }); return w != IntPtr.Zero && Mirilla.Pulsa(w, que); }); Thread.Sleep(700); return ya; };
            Ver("empieza", pulsa("Siguiente"));
            Ver("sin permitirlo no deja seguir", w != IntPtr.Zero && Mirilla.Que(w, "Siguiente") == IntPtr.Zero && pulsa("Permitir todo lo anterior") && pulsa("Siguiente"));
            Ver("instala", pulsa("Instalar") && pulsa("Terminar") && p.WaitForExit(20000));
            Ver("queda puesto y se abrira con Windows", File.Exists(puesto) && Instalacion.VersionDe(puesto) == Instalacion.VersionDe(exe) && EnArranque);
            Ver("y se abre solo al terminar", Hasta(30, delegate { return (otro = Abierto(0)) != null && Vistas(otro) > 0; }));
            if (otro != null)
            {
                w = Foto.Escondidas(otro.Id).Find(delegate(IntPtr h) { return Nativo.IsWindowVisible(h); }); string donde;
                if (Prueba.Publicado)
                {
                    Func<string, bool> dentro = delegate(string que) { IntPtr h = Mirilla.Que(w, que); return h != IntPtr.Zero && Mirilla.Sitio(w).Contains(Mirilla.Sitio(h)); };
                    Ver("centrado y entero", Mirilla.Centrada(w, out donde)); Console.WriteLine("         " + donde);
                    Ver("y lo primero que pide es la cuenta, sin nada mas a la vista", Hasta(10, delegate { return dentro("Crear cuenta") && dentro("Entrar con una cuenta que ya existe"); }) && !Encendido.MenuEnSuSitio(w, out bajado) && bajado == "");
                }
                else
                {
                    Ver("centrado, entero y con el menu en su sitio", Mirilla.Centrada(w, out donde) & Encendido.MenuEnSuSitio(w, out bajado)); Console.WriteLine("         " + donde + "; " + bajado);
                    Ver("y lo primero que pide es revisar la lista", Mirilla.Que(w, "Así está bien: empezar") != IntPtr.Zero);
                }
            }
            int r = Orden(puesto, "--quitar --silencio");
            Ver("se quita entero (" + r + ")", r == 0 && Hasta(30, delegate { return !Directory.Exists(carpeta) && !Directory.Exists(Datos.Carpeta) && Abierto(0) == null; }));
        }

        /// <summary>
        /// Lo que va a pasar en los equipos que ya lo tienen: la version publicada, abierta y con sus datos, se cambia por esta igual
        /// que lo hace ella sola.
        /// </summary>
        static void Publicada(string exe)
        {
            Console.WriteLine("LA VERSION PUBLICADA SE ACTUALIZA A ESTA");
            string vieja = Path.Combine(dir, "publicada.exe"), nuevo = Path.Combine(dir, "nuevo.exe"), mal = "";
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;            // TLS 1.2
            bool hay = Hasta(30, delegate
            {
                try { using (WebClient w = new WebClient()) { w.Headers.Add("User-Agent", Instalacion.ID); w.DownloadFile(Novedades.DESCARGA, vieja); } return true; }
                catch (WebException e) { mal = " (" + e.Message + ")"; return false; }
            });
            Ver("se descarga la publicada" + mal, hay);
            if (!hay) return;
            Version de = Instalacion.VersionDe(vieja), a = Instalacion.VersionDe(exe);
            string carpeta = Instalacion.Defecto, puesto = Path.Combine(carpeta, Instalacion.EXE), partidas = Path.Combine(Datos.Carpeta, "partidas.txt");
            const string PARTIDA = "2026-12-01 20:15\tLeague of Legends\t61.0\t41\t3\tuna prueba\t60 61 62";
            int r = Orden(vieja, "--instalar");
            Ver("se instala la " + de + " (" + r + ")", r == 0 && Instalacion.VersionDe(puesto) == de);
            foreach (string s in new string[] { "aceptada " + Instalacion.Usuario, "avisado", "reabrir" }) Datos.Poner(s, true);
            Datos.Poner("bajar", false); File.AppendAllText(partidas, PARTIDA + "\r\n");
            Process uno = Process.Start(new ProcessStartInfo(puesto) { UseShellExecute = false }), otro = null;
            Ver("esta abierta", Hasta(20, delegate { uno.Refresh(); return !uno.HasExited && uno.MainWindowHandle != IntPtr.Zero; }));
            Thread.Sleep(4000);
            File.Copy(exe, nuevo, true);
            using (Process i = Process.Start(new ProcessStartInfo(nuevo, "--instalar --abrir") { UseShellExecute = true }))
            {
                Ver("la cierra y abre la " + a, Hasta(60, delegate
                {
                    return uno.HasExited && (otro = Abierto(uno.Id)) != null;
                }));
                Ver("el instalador termina bien", i.WaitForExit(60000) && i.ExitCode == 0);
            }
            string consta; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Instalacion.ID)) consta = k == null ? "nada" : Convert.ToString(k.GetValue("DisplayVersion"));
            Ver("queda puesta la " + a + " y asi consta en Windows (" + consta + ")", Instalacion.VersionDe(puesto) == a && consta == a.ToString());
            Ver("desde ahora se abre con Windows", EnArranque);
            Ver("conserva los ajustes y las partidas", !Datos.Si("bajar", true) && Datos.Si("reabrir", false) && File.ReadAllText(partidas).Contains(PARTIDA));
            if (otro != null)
            {
                IntPtr hoja = IntPtr.Zero;
                Hasta(10, delegate { otro.Refresh(); hoja = Foto.Escondidas(otro.Id).Find(delegate(IntPtr w) { return w != otro.MainWindowHandle && Nativo.IsWindowVisible(w); }); return hoja != IntPtr.Zero || a == de; });
                if (a != de) Ver("cuenta lo que trae de nuevo", hoja != IntPtr.Zero);
                if (hoja != IntPtr.Zero) Nativo.PostMessage(hoja, 0x10, IntPtr.Zero, IntPtr.Zero);
                Ver("y sigue abierta con su ventana", Hasta(10, delegate { otro.Refresh(); return !otro.HasExited && otro.MainWindowTitle == Datos.NOMBRE; }));
            }
            r = Orden(puesto, "--quitar --silencio");
            Ver("se quita entera (" + r + ")", r == 0 && Hasta(30, delegate { return !Directory.Exists(carpeta) && !Directory.Exists(Datos.Carpeta); }));
        }
    }
}
