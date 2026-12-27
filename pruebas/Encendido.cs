using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// Que el programa este siempre encendido: lo que hace cuando lo abre Windows al entrar. Se prueba con el programa entero, en
    /// procesos de verdad, pero con sus propios datos y su propio nombre: el que este puesto en el equipo no se entera.
    /// </summary>
    static class Encendido
    {
        static int fallos;
        static void Ver(string que, bool ok, string dato = null) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + que + (dato == null ? "" : "  (" + dato + ")")); if (!ok) fallos++; }
        static bool Hasta(int ms, Func<bool> que) { for (int i = 0; i < ms; i += 100) { if (que()) return true; Thread.Sleep(100); } return que(); }

        /// <summary>El Main de verdad, con lo que se le ponga detras de «programa».</summary>
        public static int Programa(string[] a)
        {
            string[] b = new string[a.Length - 1]; Array.Copy(a, 1, b, 0, b.Length);
            int r = 0;
            Thread h = new Thread(delegate() { r = (int)typeof(Entrada).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { b }); });
            h.SetApartmentState(ApartmentState.STA); h.Start(); h.Join();
            return r;
        }
        static readonly List<Process> abiertos = new List<Process>();
        static Process Abrir(string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "programa --probar" + args); i.UseShellExecute = false; i.CreateNoWindow = true;
            i.EnvironmentVariables["PANAS_SALA"] = "ws://127.0.0.1:9";          // con un servidor que contesta y sin cuenta, en vez del menu saldria la hoja para entrar
            Process p = Process.Start(i); abiertos.Add(p); return p;
        }
        static List<IntPtr> Vistas(Process p) { return Foto.Escondidas(p.Id).FindAll(delegate(IntPtr h) { return Nativo.IsWindowVisible(h); }); }
        static bool Suya(IntPtr h) { return Nativo.Titulo(h) == Datos.NOMBRE; }
        /// <summary>
        /// Como una persona: la X de la de encima y, cuando ya no esta, la de la siguiente. Avisando a las dos a la vez, la segunda orden se
        /// puede perder: al pasarle el foco, Windows pregunta por la accesibilidad, y esa espera tira lo que haya en la cola.
        /// </summary>
        /// <returns>Lo que no se ha cerrado, o nada.</returns>
        static string Cerrar(Process p)
        {
            for (List<IntPtr> l = Vistas(p); l.Count > 0; l = Vistas(p))
            {
                Thread.Sleep(400); int habia = l.Count; IntPtr h = l[0];
                Nativo.PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero);
                if (!Hasta(5000, delegate { return Vistas(p).Count < habia; })) return "«" + Nativo.Titulo(h) + "» " + Mirilla.Clase(h) + " " + Mirilla.Sitio(h) + (Nativo.IsHungAppWindow(h) ? ", no responde" : "");
            }
            return null;
        }
        /// <summary>Las opciones del menu, de arriba abajo como se leen. Mal si dos se pisan o falta alguna.</summary>
        internal static bool MenuEnSuSitio(IntPtr ventana, out string donde)
        {
            string[] l = { "Panel", "Juego", "Aplicaciones", "Partidas", "Estado", "Ajustes" }; int y = Mirilla.Sitio(ventana).Top, x = Mirilla.Sitio(ventana).Left; bool bien = true; donde = "";
            foreach (string que in l)
            {
                IntPtr h = Mirilla.Dentro(ventana).Find(delegate(IntPtr q) { return Mirilla.Sitio(q).Left - x < 20 && Mirilla.Texto(q) == que; }); System.Drawing.Rectangle r = Mirilla.Sitio(h);
                if (h == IntPtr.Zero) { bien = false; continue; }
                donde += (donde == "" ? "" : ", ") + que + " " + (r.Top - Mirilla.Sitio(ventana).Top); bien &= r.Top >= y && r.Height > 0; y = r.Bottom;
            }
            return bien;
        }
        static int Decir(string exe, string args, out string dice)
        {
            ProcessStartInfo i = new ProcessStartInfo(exe, args); i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true;
            using (Process p = Process.Start(i)) { dice = p.StandardOutput.ReadToEnd().Trim(); return p.WaitForExit(10000) ? p.ExitCode : -1; }
        }
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr ficha, int que, IntPtr donde, int cabe, out int ocupa);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)] static extern IntPtr Otro(IntPtr h, uint que, IntPtr w, IntPtr l, uint modo, uint espera, out IntPtr r);
        /// <summary>Lo que hace el doble clic: pedir su ventana al que ya esta encendido. Y dice con que permisos lo ha pedido, y si Windows corta lo demas.</summary>
        public static int Ensena()
        {
            string nivel; IntPtr b = Marshal.AllocHGlobal(200); int n;
            using (System.Security.Principal.WindowsIdentity yo = System.Security.Principal.WindowsIdentity.GetCurrent()) nivel = GetTokenInformation(yo.Token, 25, b, 200, out n) ? new System.Security.Principal.SecurityIdentifier(Marshal.ReadIntPtr(b)).Value : "?";
            Marshal.FreeHGlobal(b); bool si = Ventana.Ensenar(), corta = false;
            for (IntPtr h = IntPtr.Zero, r; (h = Nativo.FindWindowEx(IntPtr.Zero, h, null, Datos.NOMBRE)) != IntPtr.Zero; ) corta |= Otro(h, Nativo.RegisterWindowMessage("PanasPrueba.otro"), IntPtr.Zero, IntPtr.Zero, 2, 1000, out r) == IntPtr.Zero && Marshal.GetLastWin32Error() == 5;
            Console.WriteLine("nivel " + nivel + ", lo demás " + (corta ? "lo corta" : "pasa")); return si ? 0 : 1;
        }
        static void Ceder() { EventWaitHandle e; if (EventWaitHandle.TryOpenExisting(Instalacion.UNICO + ".ceder", out e)) using (e) e.Set(); }

        public static int Probar()
        {
            if (!Datos.Simular) { Console.WriteLine("Hace falta PANAS_SIMULAR=1 y PANAS_DATOS, sin permisos de administrador."); return 2; }
            // ------------------------------------------------ la tarea de Windows
            string mal = null;
            try { Arranque.Validar(@"C:\Juegos de Ana & Beto\O'Brien\" + Instalacion.EXE); } catch (Exception e) { mal = e.Message; }
            Ver("Windows da por buena la tarea de arranque", mal == null, mal);
            string s = Arranque.Sesion; long t;
            Ver("sabe cuándo se entró en Windows", long.TryParse(s, out t) && t > 0 && DateTime.FromFileTime(t) < DateTime.Now && DateTime.FromFileTime(t) > DateTime.Now.AddMonths(-3), s == "" ? "nada" : DateTime.FromFileTime(t).ToString("dd/MM HH:mm"));

            try
            {
                Datos.Poner("aceptada " + Instalacion.Usuario, true); Datos.Poner("novedades", "0.1"); Datos.Poner("avisado", true);
                // ------------------------------------------------ lo abre Windows
                Process uno = Abrir(" " + Arranque.ORDEN);
                bool vista = false; Mutex m = null;
                bool encendido = Hasta(15000, delegate { vista |= Vistas(uno).Count > 0; return Mutex.TryOpenExisting(Instalacion.UNICO, out m); });
                if (m != null) m.Dispose();
                for (int i = 0; i < 60; i++) { vista |= Vistas(uno).Count > 0; Thread.Sleep(100); }
                Ver("al encender el PC se abre", encendido && !uno.HasExited);
                Ver("sin enseñar ninguna ventana, ni la de las novedades", !vista);
                // ------------------------------------------------ cada diez minutos Windows mira que siga
                double cpu = 0; int bien = 0; const int VECES = 5;
                for (int i = 0; i < VECES; i++) { Process p = Abrir(" " + Arranque.ORDEN); if (p.WaitForExit(10000) && p.ExitCode == 0) { bien++; cpu += p.TotalProcessorTime.TotalMilliseconds; } }
                Ver("si ya está encendido, el que abre Windows se va sin hacer nada", bien == VECES && Vistas(uno).Count == 0 && !uno.HasExited, (cpu / VECES).ToString("0") + " ms de procesador cada vez");
                // ------------------------------------------------ la persona lo abre desde el escritorio
                Stopwatch reloj = Stopwatch.StartNew();
                bool si = Ventana.Ensenar(), sale = Hasta(5000, delegate { return Vistas(uno).Exists(Suya); });
                Ver("al abrirlo desde el escritorio enseña su ventana, sin abrir otro", si && sale, reloj.ElapsedMilliseconds + " ms");
                string donde; Ver("centrada, y cabe entera en la pantalla", Mirilla.Centrada(Vistas(uno).Find(Suya), out donde), donde);
                donde = ""; Ver("y con el menú en su sitio", Hasta(3000, delegate { return Vistas(uno).Exists(delegate(IntPtr h) { string d; bool si2 = MenuEnSuSitio(h, out d); if (d != "") donde = d; return si2; }); }), donde);
                Ver("y entonces cuenta lo que ha cambiado", Hasta(5000, delegate { return Vistas(uno).Count == 2; }));
                string queda = Cerrar(uno); Ver("al cerrar la ventana sigue encendido", queda == null && !uno.WaitForExit(1500), queda);
                Process otra = Abrir("");
                Ver("abrirlo otra vez enseña el que hay", otra.WaitForExit(10000) && Hasta(5000, delegate { return Vistas(uno).Count == 1; }) && !uno.HasExited, Vistas(uno).Count + " ventanas");
                Cerrar(uno);
                // El programa va con permisos altos y quien hace doble clic, no: Windows corta los avisos de abajo arriba, menos los que el de arriba admita.
                // Sin administrador se prueba un escalon mas abajo: a un .exe marcado asi, Windows lo abre con menos permisos que los de la persona.
                string menos = Path.Combine(Datos.Carpeta, "con-menos.exe"), dice = ""; File.Copy(Assembly.GetExecutingAssembly().Location, menos, true);
                Decir("icacls.exe", "\"" + menos + "\" /setintegritylevel Low", out dice);
                bool contesta = Decir(menos, "ensena", out dice) == 0;
                Ver("también si quien lo abre tiene menos permisos que él", contesta && Hasta(5000, delegate { return Vistas(uno).Exists(Suya); }) && !uno.HasExited, dice);
                Cerrar(uno);
                // ------------------------------------------------ se cae
                uno.Kill(); uno.WaitForExit();
                Process dos = Abrir(" " + Arranque.ORDEN);
                Ver("si se cae, vuelve", !dos.WaitForExit(4000) && Vistas(dos).Count == 0);
                Ceder();
                Ver("cede el sitio al instalador", dos.WaitForExit(15000) && dos.ExitCode == 0);
                // ------------------------------------------------ lo cierra la persona
                Arranque.Cerrar();
                Process tres = Abrir(" " + Arranque.ORDEN);
                Ver("si lo cerró la persona, Windows no lo vuelve a abrir en esa sesión", tres.WaitForExit(10000) && tres.ExitCode == 0);
                Datos.Poner("cerrado " + Instalacion.Usuario, "132537600000000000");
                tres = Abrir(" " + Arranque.ORDEN);
                Ver("y al volver a encender el PC, sí", !tres.WaitForExit(4000));
                Ceder(); tres.WaitForExit(15000);
                Arranque.Cerrar();
                tres = Abrir("");
                Ver("o si lo abre ella", Hasta(15000, delegate { return Vistas(tres).Exists(Suya); }));
                Ceder(); tres.WaitForExit(15000);
                string f = File.ReadAllText(Path.Combine(Datos.Carpeta, "ajustes.txt"));
                Ver("y ya no consta como cerrado", f.Contains("cerrado " + Instalacion.Usuario + "=\r\n") || !f.Contains("cerrado " + Instalacion.Usuario));
                // ------------------------------------------------ el asistente, como lo ve quien lo acaba de descargar. Sin llegar a instalar nada
                {
                    ProcessStartInfo i = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "programa"); i.UseShellExecute = false; i.CreateNoWindow = true;
                    Process asiste = Process.Start(i); abiertos.Add(asiste); IntPtr a = IntPtr.Zero; const string SI = "Permitir todo lo anterior", PIDE = "Dar permiso de administrador";
                    Hasta(15000, delegate { a = Vistas(asiste).Find(delegate(IntPtr h) { return Nativo.Titulo(h) == "Instalar " + Datos.NOMBRE; }); return a != IntPtr.Zero && Mirilla.Que(a, "Siguiente") != IntPtr.Zero; });
                    Ver("el instalador sale centrado y entero", Mirilla.Centrada(a, out donde) && a != IntPtr.Zero, donde);
                    bool pasa = Mirilla.Pulsa(a, "Siguiente") && Hasta(3000, delegate { return Mirilla.Que(a, SI) != IntPtr.Zero; });
                    bool espera = Mirilla.Que(a, "Siguiente") == IntPtr.Zero && Mirilla.Que(a, PIDE) == IntPtr.Zero;
                    bool sigue = Mirilla.Pulsa(a, SI) && Hasta(3000, delegate { return Mirilla.Que(a, "Siguiente") != IntPtr.Zero || Mirilla.Que(a, PIDE) != IntPtr.Zero; });
                    Ver("sus botones responden, y sin permitirlo no deja seguir", pasa && espera && sigue, pasa + " " + espera + " " + sigue);
                    Ver("y «Cancelar» lo cierra", Mirilla.Pulsa(a, "Cancelar") && asiste.WaitForExit(5000));
                }
            }
            finally { foreach (Process p in abiertos) try { if (!p.HasExited) p.Kill(); } catch (Exception) { } }
            Console.WriteLine(fallos == 0 ? "TODO BIEN" : "FALLOS: " + fallos);
            return fallos;
        }
    }
}
