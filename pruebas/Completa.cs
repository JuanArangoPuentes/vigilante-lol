using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// Partida completa con un LoL de mentira. Solo para una maquina desechable: cierra programas,
    /// para servicios e instala la tarea de arranque de verdad.
    /// </summary>
    static class Completa
    {
        static int fallos, subidas;
        static string dir;

        static void Ver(string que, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que); if (!ok) fallos++; }
        static Process Falso(string nombre, string modo)
        {
            string f = Path.Combine(dir, nombre + ".exe");
            File.Copy(Path.Combine(dir, "falso.exe"), f, true);
            return Process.Start(new ProcessStartInfo(f, modo) { UseShellExecute = false });
        }
        static int Orden(string exe, string args)
        {
            using (Process p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode; }
        }

        static string Plan()
        {
            using (Process p = Process.Start(new ProcessStartInfo("powercfg.exe", "/getactivescheme") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
            {
                string t = p.StandardOutput.ReadToEnd();
                return System.Text.RegularExpressions.Regex.Match(t, "[0-9a-f]{8}-[0-9a-f-]{27}").Value;
            }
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

        static void PrimerUso(Vigilante v)
        {
            try
            {
                using (Ventana w = new Ventana(v, true))
                {
                    GC.KeepAlive(w.Handle);
                    ListView l = (ListView)typeof(Ventana).GetField("programas", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(w);
                    GC.KeepAlive(l.Handle);
                    Dictionary<string, bool> m = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                    foreach (ListViewItem i in l.Items) { m[i.Name] = i.Checked; Console.WriteLine("         " + (i.Checked ? "[x] " : "[ ] ") + i.Name); }
                    Ver("marca lo prescindible y lo desconocido con ventana", m["utweb"] && m["vivaldi"] && m["otrorara"]);
                    Ver("no marca lo desconocido de fondo, Word, la nube ni la llamada", !m["cosarara"] && !m["winword"] && !m["OneDrive"] && !m["Telegram"]);
                    Ver("no ensena los ventiladores, Vanguard ni el cliente", !m.ContainsKey("FireStorm") && !m.ContainsKey("FanControl") && !m.ContainsKey("vgtray") && !m.ContainsKey("LeagueClientUx"));
                    // Los programas de la maquina de pruebas se dejan como estan: cerrarlos cortaria la prueba.
                    foreach (ListViewItem i in l.Items) if (i.Name != "otrorara") i.Checked = (bool)i.Tag;
                    typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Boton(w, "Así está bien"), new object[] { EventArgs.Empty });
                }
            }
            catch (Exception e) { Console.WriteLine(e); Ver("el primer uso no falla", false); }
        }

        public static int Correr()
        {
            if (Environment.GetEnvironmentVariable("CI") != "true") { Console.WriteLine("Solo en una maquina de pruebas desechable (CI=true)."); return 2; }
            dir = AppDomain.CurrentDomain.BaseDirectory;
            Datos.Anotado += delegate(string s) { Console.WriteLine("         " + s); if (s.Contains("prioridad de LoL")) subidas++; };
            Console.WriteLine("admin=" + Datos.EsAdmin + "  nucleos=" + Environment.ProcessorCount + "  datos=" + Datos.Carpeta);

            Process discord = Falso("Discord", "fondo"), tray = Falso("vgtray", "fondo"), ux = Falso("LeagueClientUx", "fondo");
            Process fondo = Falso("utweb", "fondo"), ventana = Falso("vivaldi", "ventana"), terca = Falso("Rainmeter", "terca"), rara = Falso("cosarara", "fondo");
            Process nube = Falso("OneDrive", "fondo"), ventilador = Falso("FanControl", "fondo"), llamada = Falso("Telegram", "fondo"), word = Falso("winword", "terca"), otra = Falso("otrorara", "ventana"), gpu = Falso("FireStorm", "fondo");
            // Asi apunta Windows que un programa esta usando el microfono.
            string micro = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged\" + Path.Combine(dir, "Telegram.exe").Replace('\\', '#');
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(micro)) k.SetValue("LastUsedTimeStop", 0L, RegistryValueKind.QWord);
            Thread.Sleep(1500);
            // Un proceso nace con la prioridad baja de quien lo abre: se parte de Normal para ver quien la cambia.
            Console.WriteLine("prioridad al nacer: yo=" + Process.GetCurrentProcess().PriorityClass + " vgtray=" + tray.PriorityClass + " Discord=" + discord.PriorityClass);
            foreach (Process x in new Process[] { discord, tray, ux, fondo, ventana, terca, rara, nube, ventilador, llamada, word, otra, gpu }) x.PriorityClass = ProcessPriorityClass.Normal;
            const string EQUILIBRADO = "381b4222-f694-41f0-9685-ff5bb260df2e", ALTO = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
            Orden("powercfg.exe", "/setactive " + EQUILIBRADO);
            Console.WriteLine("plan=" + Plan() + " de mesa=" + Ajustes.DeMesa);
            foreach (string s in new string[] { "BITS", "DiagTrack", "DoSvc", "WSearch" })
                try { using (ServiceController c = new ServiceController(s)) { if (c.Status == ServiceControllerStatus.Stopped) c.Start(); c.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15)); Console.WriteLine("servicio encendido: " + s); } }
                catch (Exception e) { Console.WriteLine("servicio " + s + ": " + e.Message); }
            Vigilante v = new Vigilante();
            v.Empezar();

            Console.WriteLine("ANTES DE ACEPTAR LA LISTA");
            Thread.Sleep(8000);
            Ver("no toca nada", !fondo.HasExited && v.Ahora.Fase == Fase.Esperando);
            Console.WriteLine("PRIMER USO: LA VENTANA Y EL BOTON VERDE");
            Thread h = new Thread(delegate() { PrimerUso(v); });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
            Ver("acepta la lista", h.Join(60000) && Datos.Si("visto", false));
            Ver("deja puesto el arranque con Windows", Orden("schtasks.exe", "/query /tn \"" + Instalacion.Tarea + "\"") == 0);
            Ver("solo guarda lo que decidio la persona", Datos.Decision("otrorara") == true && Datos.Decision("OneDrive") == null && Datos.Decision("Telegram") == null && Datos.Decision("cosarara") == null);

            Console.WriteLine("CLIENTE ABIERTO");
            Thread.Sleep(12000);
            Ver("cierra lo que esta de fondo", fondo.HasExited);
            Ver("respeta lo que tiene ventana", !ventana.HasExited && !terca.HasExited);
            Ver("fase = Cliente", v.Ahora.Fase == Fase.Cliente);
            Ver("no corta una llamada", !llamada.HasExited);
            Ver("no mata la copia en la nube ni el control de ventiladores", !nube.HasExited && !ventilador.HasExited);

            Console.WriteLine("EMPIEZA LA PARTIDA");
            Process juego = Falso("League of Legends", "ventana");
            Thread.Sleep(30000);
            juego.Refresh(); rara.Refresh(); tray.Refresh(); ux.Refresh(); discord.Refresh();
            Ver("fase = Partida", v.Ahora.Fase == Fase.Partida);
            Ver("cierra el navegador con ventana y el desconocido que se acepto", ventana.HasExited && otra.HasExited);
            Ver("no fuerza al que no quiere cerrarse", !terca.HasExited);
            Ver("no cierra el desconocido, lo frena", !rara.HasExited && rara.PriorityClass == ProcessPriorityClass.BelowNormal);
            Ver("sube la prioridad del juego", juego.PriorityClass == (Environment.ProcessorCount >= 6 ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal));
            Ver("no toca Vanguard, el cliente ni Discord", !tray.HasExited && !ux.HasExited && !discord.HasExited && tray.PriorityClass == ProcessPriorityClass.Normal && ux.PriorityClass == ProcessPriorityClass.Normal && discord.PriorityClass == ProcessPriorityClass.Normal);
            ventilador.Refresh(); nube.Refresh(); llamada.Refresh(); word.Refresh();
            Ver("en partida tampoco corta la llamada ni cierra Word, la nube o los ventiladores", !llamada.HasExited && !word.HasExited && !nube.HasExited && !ventilador.HasExited && !gpu.HasExited);
            Ver("no frena los ventiladores ni la llamada", ventilador.PriorityClass == ProcessPriorityClass.Normal && llamada.PriorityClass == ProcessPriorityClass.Normal);
            Ver("ninguno de esos sale en el diario de cambios", !Apuntado(tray, ux, discord, ventilador, gpu, llamada) && Apuntado(rara));
            Ver("PC de mesa: plan de alto rendimiento", Plan() == ALTO);
            Ver("abre el juego una sola vez", subidas == 0);
            juego.PriorityClass = ProcessPriorityClass.Normal;
            Thread.Sleep(5000); juego.Refresh();
            Ver("si la prioridad baja, la vuelve a subir", juego.PriorityClass != ProcessPriorityClass.Normal);
            List<string> servicios = new List<string>();
            foreach (string[] c in Cambios.Lista(true)) if (c[0] == "servicio") servicios.Add(c[1]);
            Console.WriteLine("         servicios pausados: " + string.Join(", ", servicios.ToArray()));
            Ver("pausa servicios de Windows", servicios.Count > 0);
            foreach (string s in servicios) using (ServiceController c = new ServiceController(s)) Ver("parado " + s, c.Status == ServiceControllerStatus.Stopped || c.Status == ServiceControllerStatus.StopPending);
            Process reabierto = Falso("vivaldi", "ventana");
            Thread.Sleep(65000);
            Ver("respeta el navegador reabierto en plena partida", !reabierto.HasExited);

            Console.WriteLine("TERMINA LA PARTIDA");
            juego.Kill(); ux.Kill();
            Thread.Sleep(15000); rara.Refresh();
            Ver("devuelve la prioridad al frenado", rara.PriorityClass == ProcessPriorityClass.Normal);
            Ver("no deja nada apuntado", Cambios.Lista(true).Count == 0);
            Ver("devuelve el plan de energia", Plan() == EQUILIBRADO);
            foreach (string s in servicios) using (ServiceController c = new ServiceController(s)) Ver("vuelve a encender " + s, c.Status == ServiceControllerStatus.Running || c.Status == ServiceControllerStatus.StartPending);

            Console.WriteLine("SE VA LA LUZ A MITAD DE PARTIDA");
            Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Pid == rara.Id; });
            Ajustes.Frenar(p); rara.Refresh();
            Ver("frenado", rara.PriorityClass == ProcessPriorityClass.BelowNormal);
            Ajustes.Restaurar(); rara.Refresh();
            Ver("al volver a abrirse lo arregla", rara.PriorityClass == ProcessPriorityClass.Normal);
            v.Parar();

            Console.WriteLine("DESHACER CAMBIOS DEL REGISTRO");
            const string RAMA = @"Software\VigilanteLoL-prueba";
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RAMA)) k.SetValue("b", new byte[] { 2, 0, 1 }, RegistryValueKind.Binary);
            Cambios.Registro(RAMA, "a", 1, RegistryValueKind.DWord);
            Cambios.Registro(RAMA, "b", new byte[] { 3 }, RegistryValueKind.Binary);
            Cambios.Registro(RAMA, @"C:\ruta con | raya.exe", "x", RegistryValueKind.String);
            string queda = Instalacion.DeshacerTodo();
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RAMA))
                Ver("vuelve a como estaba (" + queda + ")", k.ValueCount == 1 && ((byte[])k.GetValue("b")).Length == 3);

            Console.WriteLine("ARRANQUE CON WINDOWS");
            Directory.CreateDirectory(Path.GetDirectoryName(Instalacion.Copia));
            File.Copy(Path.Combine(dir, @"..\salida\VigilanteLoL.exe"), Instalacion.Copia, true);
            File.SetLastWriteTime(Instalacion.Copia, DateTime.Now);
            Instalacion.Poner();
            string copia = Instalacion.Copia;
            Ver("copia el programa a Archivos de programa", File.Exists(copia));
            Ver("crea la tarea", Orden("schtasks.exe", "/query /tn \"" + Instalacion.Tarea + "\"") == 0);
            Ver("la tarea arranca el programa", Orden("schtasks.exe", "/run /tn \"" + Instalacion.Tarea + "\"") == 0);
            Thread.Sleep(6000);
            Process[] vivos = Process.GetProcessesByName("VigilanteLoL");
            Ver("queda uno abierto y oculto (" + vivos.Length + ")", vivos.Length == 1 && vivos[0].MainWindowHandle == IntPtr.Zero);
            Process otro = Process.Start(new ProcessStartInfo(Instalacion.Copia) { UseShellExecute = false });
            Ver("abrirlo otra vez ensena la ventana del primero y se va", otro.WaitForExit(10000));
            Thread.Sleep(2000);
            if (vivos.Length > 0) { vivos[0].Refresh(); Ver("la ventana se ve", vivos[0].MainWindowHandle != IntPtr.Zero); }
            foreach (Process x in Process.GetProcessesByName("VigilanteLoL")) { x.Kill(); x.WaitForExit(); }
            Instalacion.Quitar();
            Ver("quita la tarea", Orden("schtasks.exe", "/query /tn \"" + Instalacion.Tarea + "\"") != 0);

            Console.WriteLine("DIAGNOSTICO");
            Diagnostico d = new Diagnostico(null);
            d.Hacer();
            string informe = d.Informe();
            Console.WriteLine(informe);
            Ver("ninguna revision falla", informe.IndexOf("no se pudo revisar", StringComparison.Ordinal) < 0);
            foreach (Process x in new Process[] { discord, tray, terca, rara, reabierto, nube, ventilador, llamada, word, gpu }) if (!x.HasExited) x.Kill();
            Console.WriteLine(fallos == 0 ? "TODO BIEN" : fallos + " FALLOS");
            return fallos == 0 ? 0 : 1;
        }
    }
}