using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
namespace VigilanteLoL
{
    static class Prueba
    {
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
