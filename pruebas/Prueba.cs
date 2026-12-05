using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
namespace VigilanteLoL
{
    static class Prueba
    {
        /// <summary>Un TF2 y un juego Unreal de mentira: pone los dos niveles, imita lo que guarda el juego y lo deshace.</summary>
        public static int Graficos2(string raiz)
        {
            int mal = 0;
            Action<string, bool> ver = delegate(string q, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + q); if (!ok) mal++; };
            string tf = Path.Combine(raiz, @"Tf2Falso"), cfg = Path.Combine(tf, @"tf\cfg\config.cfg"), auto = Path.Combine(tf, @"tf\cfg\autoexec.cfg");
            Directory.CreateDirectory(Path.GetDirectoryName(cfg)); Directory.CreateDirectory(Path.Combine(tf, @"tf\custom\mihud"));
            File.WriteAllText(Path.Combine(tf, @"tf\gameinfo.txt"), "x"); File.WriteAllText(Path.Combine(tf, "tf_win64.exe"), "x");
            string original = "unbindall\r\nbind \"w\" \"+forward\"\r\nmat_antialias \"2\"\r\nmat_picmip \"-1\"\r\nname \"pana\"\r\n";
            File.WriteAllText(cfg, original); File.WriteAllText(auto, "sensitivity 2\r\n");
            string pro = "PanaJuego" + System.Diagnostics.Process.GetCurrentProcess().Id, ue = Path.Combine(raiz, "UnrealFalso"), bin = Path.Combine(ue, pro + @"\Binaries\Win64");
            string ini = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), pro + @"\Saved\Config\WindowsClient\GameUserSettings.ini");
            Directory.CreateDirectory(bin); Directory.CreateDirectory(Path.GetDirectoryName(ini));
            File.WriteAllText(Path.Combine(bin, pro + "-Win64-Shipping.exe"), "x");
            string uno = "[ScalabilityGroups]\r\nsg.ResolutionQuality=100.000000\r\nsg.ShadowQuality=3\r\nsg.TextureQuality=0\r\n[Otra]\r\nx=1\r\n";
            File.WriteAllText(ini, uno);
            Datos.Poner("juego a mano", Path.Combine(tf, "tf_win64.exe") + "|" + Path.Combine(ue, pro + ".exe"));
            File.WriteAllText(Path.Combine(ue, pro + ".exe"), "x");
            Inventario.Leer();

            Juegos.Elegir(tf);
            ver("reconoce TF2", Graficos.Hay && Juegos.Carpeta == tf);
            Console.WriteLine("         " + Graficos.Poner(1));
            string t = File.ReadAllText(auto);
            ver("escribe su bloque sin tocar lo del usuario", t.StartsWith("sensitivity 2") && t.Contains("r_shadows 0") && !t.Contains("mat_viewportscale") && File.ReadAllText(cfg) == original);
            Graficos.Poner(2);
            t = File.ReadAllText(auto);
            ver("el nivel 2 baja la resolucion y no repite el bloque", t.Contains("mat_viewportscale 0.75") && t.IndexOf(">>> Panas") == t.LastIndexOf(">>> Panas"));
            // Al salir, TF2 guarda los valores que tenia puestos.
            File.WriteAllText(cfg, original.Replace("mat_antialias \"2\"", "mat_antialias \"0\"").Replace("mat_picmip \"-1\"", "mat_picmip \"1\"") + "mat_viewportscale \"0.750000\"\r\ncl_interp \"0\"\r\n");
            Graficos.Poner(0);
            ver("al volver atras queda todo igual", File.ReadAllText(auto) == "sensitivity 2\r\n" && File.ReadAllText(cfg) == original && Graficos.Nivel == 0);

            Juegos.Elegir(ue);
            ver("reconoce un juego Unreal", Graficos.Hay);
            Graficos.Poner(2);
            t = File.ReadAllText(ini);
            ver("solo baja, y solo lo que existe", t.Contains("sg.ShadowQuality=0") && t.Contains("sg.ResolutionQuality=75") && t.Contains("sg.TextureQuality=0") && !t.Contains("sg.EffectsQuality"));
            ver("deshacer todo lo devuelve", Graficos.Deshacer(null) && File.ReadAllText(ini) == uno && Cambios.Lista(false).FindAll(delegate(string[] c) { return c[0] == "cvar" || c[0] == "unreal"; }).Count == 0);
            Juegos.Elegir(Juegos.LOL);
            Datos.Poner("juego a mano", "");
            Directory.Delete(tf, true); Directory.Delete(ue, true); Directory.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), pro), true);
            return mal;
        }

        static int Main(string[] a)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string modo = a.Length > 0 ? a[0] : "reglas";
            if (modo == "completa") return Completa.Correr();
            if (modo == "reglas")
            {
                DateTime t = DateTime.UtcNow;
                Inventario.Leer();
                List<Proc> f = Foto.Tomar();
                Console.WriteLine(f.Count + " procesos en " + (DateTime.UtcNow - t).TotalMilliseconds.ToString("0.0") + " ms; admin=" + Datos.EsAdmin + " datos=" + Datos.Carpeta);
                foreach (App x in App.Lista(f)) Console.WriteLine("{0,-9} {1,-34} {2,5} MB {3} {4} | {5}", x.Trato, x.Nombre, x.Memoria >> 20, x.ConVentana ? "VENTANA" : "       ", Reglas.Tipo(x.Nombre), x.Titulo);
            }
            else if (modo == "graficos") return Graficos2(a.Length > 1 ? a[1] : Path.Combine(Datos.Carpeta, "juegos"));
            else if (modo == "red")
            {
                int seg = a.Length > 1 ? int.Parse(a[1]) : 20;
                Datos.Anotado += delegate(string s) { Console.WriteLine(s); };
                Console.WriteLine("canal " + Red.Canal());
                double[] r = Red.Probar(); Console.WriteLine("antes:   router " + r[0] + " (peor " + r[1] + ")  fuera " + r[2] + " (peor " + r[3] + ")");
                Red.Empezar(); Thread.Sleep(2000);
                r = Red.Probar(); Console.WriteLine("durante: router " + r[0] + " (peor " + r[1] + ")  fuera " + r[2] + " (peor " + r[3] + ")");
                Thread.Sleep(seg * 1000);
                Console.WriteLine(Red.Terminar());
            }
            else if (modo == "inventario")
            {
                DateTime t = DateTime.UtcNow;
                Inventario.Leer();
                Console.WriteLine(Inventario.Todos.Count + " programas en " + (DateTime.UtcNow - t).TotalMilliseconds.ToString("0") + " ms");
                foreach (Programa p in Inventario.Todos) Console.WriteLine("{0,-26} | {1,-20} | {2,-42} | {3} | {4}", p.Sistema ?? (Reglas.PorDefecto(p, "") == Trato.Cerrar ? "[x]" : "[ ]"), p.Tipo, p.Nombre, p.Empresa, p.Clave);
            }
            else if (modo == "juegos")
            {
                Inventario.Leer();
                if (a.Length > 1) Datos.Poner("juego", a[1]);
                foreach (string[] j in Juegos.Lista()) Console.WriteLine("{0,-28} {1,-18} {2}", j[1], j[2], j[3]);
                Proc p = Juegos.Buscar(Foto.Tomar());
                Console.WriteLine("elegido: " + Juegos.Nombre + " en " + Juegos.Carpeta + "; jugando: " + (p == null ? "no" : p.Nombre));
            }
            else if (modo == "historial")
            {
                Console.WriteLine("LoL en " + Lol.Carpeta);
                foreach (Partida p in Lol.Historial(50)) Console.WriteLine("{0:dd/MM HH:mm} {1,5:0.0} fps  arranque {2,5:0.0}s  carga {3,6:0.0}s  {4} {5}", p.Fecha, p.Fps, p.Arranque, p.Carga, p.Tamano, p.Grafica);
            }
            else if (modo == "medir")
            {
                int seg = a.Length > 1 ? int.Parse(a[1]) : 60;
                Proc j = Foto.Buscar(Foto.Tomar(), Lol.JUEGO);
                if (j == null) { Console.WriteLine("sin partida"); return 1; }
                LectorPartida l = new LectorPartida(DateTime.FromFileTimeUtc(j.Creado).ToLocalTime());
                foreach (Muestra m in l.Nuevas()) Console.WriteLine("t={0,6:0} fps={1,5:0.0} pausa={2,4:0}ms ping={3,4:0} var={4,4:0.0} perd={5} {6}", m.Tiempo, m.Fps, m.Pausa, m.Ping, m.Variacion, m.Perdidos, m.Adaptador);
                Console.WriteLine("---- en vivo ----");
                using (Medidor d = new Medidor())
                    for (int i = 0; i < seg; i += 5)
                    {
                        Thread.Sleep(5000);
                        DateTime t = DateTime.UtcNow;
                        d.Medir(j.Pid);
                        double ms = (DateTime.UtcNow - t).TotalMilliseconds;
                        List<Muestra> n = l.Nuevas();
                        Console.WriteLine("cpu={0,3:0} limite={1,3:0} rinde={2,3:0} gpu={3,3:0} lecturas={4,5:0} disco={5,3:0} libre={6}MB medir={7:0}ms {8}", d.Cpu, d.Limite, d.Rendimiento, d.Grafica, d.Lecturas, d.DiscoOcupado, Nativo.Memoria().Libre >> 20, ms, n.Count > 0 ? "FPS " + n[n.Count - 1].Fps.ToString("0.0") : "");
                    }
            }
            else if (modo == "distribucion")
            {
                foreach (string d in Lol.CarpetasPartidas())
                {
                    LectorPartida l = new LectorPartida(Directory.GetCreationTime(d)); 
                    string[] f = Directory.GetFiles(d, "*_netstats.csv");
                    if (f.Length == 0) continue;
                    List<double> pausa = new List<double>(), fps = new List<double>();
                    foreach (Muestra m in LectorPartida.Todas(f[0])) if (m.Tiempo > 15) { pausa.Add(m.Pausa); fps.Add(m.Fps); }
                    if (fps.Count < 10) continue;
                    pausa.Sort(); fps.Sort();
                    Console.WriteLine("{0} n={1,4} fps p5={2,4:0} med={3,4:0} | pausa med={4,4:0} p75={5,4:0} p90={6,4:0} p98={7,5:0} max={8,6:0}", Path.GetFileName(d), fps.Count, fps[fps.Count / 20], fps[fps.Count / 2], pausa[pausa.Count / 2], pausa[pausa.Count * 3 / 4], pausa[pausa.Count * 9 / 10], pausa[pausa.Count * 98 / 100], pausa[pausa.Count - 1]);
                }
            }
            else if (modo == "energia")
            {
                Guid g;
                Console.WriteLine("lee=" + Nativo.PowerGetActualOverlayScheme(out g) + " modo=" + g);
                Guid ac, dc;
                try { Console.WriteLine("enchufado=" + Nativo.PowerGetUserConfiguredACPowerMode(out ac) + " " + ac + "  bateria=" + Nativo.PowerGetUserConfiguredDCPowerMode(out dc) + " " + dc + "  lento enchufado=" + Ajustes.EnchufeLento()); }
                catch (EntryPointNotFoundException) { Console.WriteLine("enchufado/bateria: no existe en este Windows"); }
                if (a.Length > 1) { Console.WriteLine("pone=" + Nativo.PowerSetActiveOverlayScheme(new Guid(a[1]))); Nativo.PowerGetActualOverlayScheme(out g); Console.WriteLine("ahora=" + g); }
            }
            else if (modo == "config")
            {
                string raiz = Path.Combine(Datos.Carpeta, "lolfalso"), real = Lol.Carpeta;
                Directory.CreateDirectory(Path.Combine(raiz, "Config")); Directory.CreateDirectory(Path.Combine(raiz, "Game"));
                foreach (string n in new string[] { "game.cfg", "LCULocalPreferences.yaml" }) File.Copy(Path.Combine(real, "Config", n), Path.Combine(raiz, "Config", n), true);
                typeof(Lol).GetField("carpeta", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, raiz);
                string cfg = Path.Combine(raiz, @"Config\game.cfg"), yml = Path.Combine(raiz, @"Config\LCULocalPreferences.yaml");
                byte[] a0 = File.ReadAllBytes(cfg), y0 = File.ReadAllBytes(yml);
                Console.WriteLine("guardia con cliente abierto: " + Config.Graficos(1));
                foreach (int n in new int[] { 1, 2, 1, 0 })
                {
                    Console.WriteLine(n + ": " + Config.AplicarGraficos(cfg, n) + " sombras=" + Config.Leer("ShadowQuality") + " efectos=" + Config.Leer("EffectsQuality") + " " + Config.Leer("Width") + "x" + Config.Leer("Height") + " nivel=" + Config.Nivel);
                }
                Console.WriteLine("game.cfg identico tras deshacer: " + Convert.ToBase64String(a0).Equals(Convert.ToBase64String(File.ReadAllBytes(cfg))));
                Config.AplicarGraficos(cfg, 1);
                File.WriteAllText(cfg, File.ReadAllText(cfg).Replace("ShadowQuality=0", "ShadowQuality=3"));
                Config.Deshacer();
                Console.WriteLine("respeta lo que cambio el usuario (3): " + Config.Leer("ShadowQuality") + ", lo demas vuelve (2): " + Config.Leer("EffectsQuality"));
                Console.WriteLine("cliente antes=" + Config.Cliente("closeLeagueClientDuringGame") + " -> " + Config.AplicarCliente(yml, "closeLeagueClientDuringGame", true, true) + " ahora=" + Config.Cliente("closeLeagueClientDuringGame"));
                Config.AplicarCliente(yml, "closeLeagueClientDuringGame", false, false);
                Console.WriteLine("yaml identico tras deshacer: " + Convert.ToBase64String(y0).Equals(Convert.ToBase64String(File.ReadAllBytes(yml))));
                Console.WriteLine("clave que no existe: " + Config.AplicarCliente(yml, "noExiste", true, true));
            }
            else if (modo == "vigilar")
            {
                Datos.Simular = !(a.Length > 2 && a[2] == "real");
                Datos.Anotado += delegate(string s) { Console.WriteLine(s); };
                Vigilante v = new Vigilante();
                v.Termino += delegate(Resumen r) { Console.WriteLine("RESUMEN media=" + r.Media + " trabas=" + r.Trabas); };
                v.Empezar();
                int seg = int.Parse(a[1]);
                for (int i = 0; i < seg; i += 10)
                {
                    Thread.Sleep(10000);
                    Estado e = v.Ahora;
                    Console.WriteLine("   {0} fps={1:0} media={2:0} cpu={3:0} gpu={4:0} limite={5:0} ram={6:0}/{7:0} {8}", e.Fase, e.Fps, e.Media, e.Cpu, e.Grafica, e.Limite, e.RamLibreMB, e.RamTotalMB, e.Motivo);
                }
                v.Parar();
            }
            return 0;
        }
    }
}
