using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
        static int fallos, subidas, partidas, negadas;
        static string dir;

        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) fallos++; }
        static Process Falso(string nombre, string modo) { return Falso(dir, nombre, modo); }
        static Process Falso(string carpeta, string nombre, string modo)
        {
            string f = Path.Combine(carpeta, nombre + ".exe");
            File.Copy(Path.Combine(dir, "falso.exe"), f, true);
            return Process.Start(new ProcessStartInfo(f, modo) { UseShellExecute = false });
        }
        static int Orden(string exe, string args)
        {
            using (Process p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })) return p.WaitForExit(90000) ? p.ExitCode : -999;
        }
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
        static Process discord, tray, ux, fondo, ventana, terca, rara, nube, ventilador, llamada, word, otra, gpu, educada, noquiere, barra, asistente, edge, reabierto;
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
            Datos.Anotado += delegate(string s) { Console.WriteLine("         " + s); if (s.Contains("prioridad del juego")) subidas++; if (s.Contains("EMPIEZA PARTIDA")) partidas++; if (s.Contains("Rainmeter no quiso cerrarse") || s.Contains("Slack pidió no cerrarse")) negadas++; };
            Console.WriteLine("parte=" + parte + "  admin=" + Datos.EsAdmin + "  nucleos=" + Environment.ProcessorCount + "  datos=" + Datos.Carpeta);
            Prueba.Servidor("");
            if (parte == "lol") { Preparar(true); ConLol(); }
            else if (parte == "juegos") { Preparar(false); OtrosJuegos(); }
            else if (parte == "instalar") Resto();
            else { Console.WriteLine("Falta la parte: lol, juegos o instalar."); return 2; }
            if (v != null) v.Parar();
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
            nube = Falso("OneDrive", "fondo"); ventilador = Falso("FanControl", "fondo"); llamada = Falso("Telegram", "fondo"); word = Falso("winword", "terca"); otra = Falso("otrorara", "ventana"); gpu = Falso("FireStorm", "fondo");
            educada = Falso("Spotify", "bandeja"); noquiere = Falso("Slack", "noquiere");
            // Lo que Windows abre con cada juego: cerrarlo lo haria volver y sacaria de la partida.
            barra = Falso("GameBar", "bandeja"); asistente = Falso("EdgeGameAssist", "fondo");
            deWindows = new Process[] { barra, asistente };
            todos.AddRange(new Process[] { discord, tray, fondo, ventana, terca, rara, nube, ventilador, llamada, word, otra, gpu, educada, noquiere, barra, asistente });
            if (ux != null) todos.Add(ux);
            // Asi apunta Windows que un programa esta usando el microfono.
            string micro = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged\" + Path.Combine(dir, "Telegram.exe").Replace('\\', '#');
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(micro)) k.SetValue("LastUsedTimeStop", 0L, RegistryValueKind.QWord);
            Thread.Sleep(1500);
            // Un proceso nace con la prioridad baja de quien lo abre: se parte de Normal para ver quien la cambia.
            foreach (Process x in todos) x.PriorityClass = ProcessPriorityClass.Normal;
            Orden("powercfg.exe", "/setactive " + EQUILIBRADO);
            Encender();
            v = new Vigilante();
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
            Ver("ni sube la energia", Plan() == EQUILIBRADO);
            Process vgc = Falso("vgc", "fondo");
            vgc.PriorityClass = ProcessPriorityClass.Normal;
            Thread.Sleep(20000);
            Ver("ni mientras Vanguard arranca", !fondo.HasExited && !discord.HasExited && !ventana.HasExited);
            Thread.Sleep(100000);
            Ver("cierra lo que esta de fondo, tambien Discord sin llamada", fondo.HasExited && discord.HasExited);
            Ver("y lo que tiene ventana, antes de empezar la partida", ventana.HasExited && otra.HasExited);
            Ver("avisa antes de cerrar y le da tiempo a guardar", educada.HasExited && File.Exists(Path.Combine(dir, "Spotify.exe.guardado")));
            Ver("si un programa pide no cerrarse, lo respeta", !noquiere.HasExited);
            Ver("no fuerza una ventana que no se quiere cerrar", !terca.HasExited && !word.HasExited);
            Ver("fase = Cliente", v.Ahora.Fase == Fase.Cliente);
            Ver("no corta una llamada", !llamada.HasExited);
            Ver("no mata la copia en la nube ni el control de ventiladores", !nube.HasExited && !ventilador.HasExited && !gpu.HasExited);
            Ver("apunta lo que cierra para el panel (" + v.Cerradas.Count + ")", v.Cerradas.Count >= 5);
            Ver("no cierra Game Bar ni su asistente en el cliente", Array.TrueForAll(deWindows, delegate(Process x) { return !x.HasExited; }));
            Ver("con el cliente listo sube la energia (PC de mesa: plan de alto rendimiento)", Plan() == ALTO);

            Console.WriteLine("EMPIEZA LA PARTIDA");
            // Windows para estos servicios solo cuando llevan un rato sin usarse: se encienden otra vez justo ahora.
            Encender();
            Process juego = Falso("League of Legends", "ventana");
            edge = Falso("msedge", "ventana");              // el que abre Game Bar al empezar
            edge.PriorityClass = ProcessPriorityClass.Normal;
            deWindows = new Process[] { barra, asistente, edge };
            Thread.Sleep(15000); juego.Refresh();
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
            reabierto = Falso("vivaldi", "ventana");
            Thread.Sleep(65000); reabierto.Refresh();
            Ver("no cierra el navegador reabierto en plena partida, lo frena", !reabierto.HasExited && reabierto.PriorityClass == ProcessPriorityClass.BelowNormal);

            Console.WriteLine("TERMINA LA PARTIDA");
            juego.Kill();
            Thread.Sleep(15000); rara.Refresh(); terca.Refresh();
            Ver("devuelve la prioridad al frenado", rara.PriorityClass == ProcessPriorityClass.Normal && terca.PriorityClass == ProcessPriorityClass.Normal);
            foreach (string s in servicios) using (ServiceController c = new ServiceController(s)) Ver("vuelve a encender " + s, c.Status == ServiceControllerStatus.Running || c.Status == ServiceControllerStatus.StartPending);
            Ver("con el cliente aun abierto la energia sigue alta", Plan() == ALTO && v.Ahora.Fase == Fase.Cliente);
            Ver("y lo que no quiso cerrarse no se vuelve a intentar", !terca.HasExited && !noquiere.HasExited);
            ux.Kill(); vgc.Kill();
            Thread.Sleep(10000);
            Ver("al cerrar LoL no deja nada apuntado", Cambios.Lista(true).Count == 0);
            Ver("y devuelve el plan de energia", Plan() == EQUILIBRADO);
            foreach (Process x in deWindows) x.Refresh();
            Ver("y suelta Game Bar y su Edge, sin haberlos cerrado", Array.TrueForAll(deWindows, delegate(Process x) { return !x.HasExited && x.PriorityClass == ProcessPriorityClass.Normal; }));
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
            Prueba.Servidor("ws://127.0.0.1:9");
            mio = Falso(carpeta, "MiJuego", "dibuja");
            Thread.Sleep(45000);                                    // a los 30 segundos es cuando se tocaria todo
            rara.Refresh();
            Ver("con un juego abierto y sin cuenta no toca nada", !Cuenta.Vale && v.Ahora.Fase == Fase.Esperando && Cambios.Lista(true).Count == 0 && rara.PriorityClass == ProcessPriorityClass.Normal);
            Prueba.Servidor("");
            Ver("y en cuanto se puede usar, reconoce el juego", Hasta(20, delegate { return v.Ahora.Fase == Fase.Partida; }));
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
            bool arranca = false;
            foreach (RegistryKey z in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
                using (RegistryKey k = z.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) if (k != null) foreach (string n in k.GetValueNames()) if (Convert.ToString(k.GetValue(n)).Contains("Panas")) arranca = true;
            Ver("no arranca solo con Windows", !arranca);

            // Viniendo de una versión anterior enseña la hoja de novedades: aquí se comprueba y se cierra, porque
            // lo que mira el resto de la prueba es la ventana del programa.
            Datos.Poner("novedades", "0.1");
            Process uno = Process.Start(new ProcessStartInfo(puesto) { UseShellExecute = false });
            Thread.Sleep(9000); uno.Refresh();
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
            r = Orden(exe, "--instalar \"" + carpeta + "\"");
            Ver("se actualiza con el programa abierto (" + r + ")", r == 0 && uno.HasExited && File.Exists(puesto));
            r = Orden(puesto, "--quitar --silencio");
            Thread.Sleep(12000);
            Ver("se desinstala sin dejar rastro (" + r + ")", r == 0 && !Directory.Exists(carpeta) && !Directory.Exists(Datos.Carpeta) && !File.Exists(lnk) && !File.Exists(menu) && Instalacion.Instalada == null);
        }
    }
}
