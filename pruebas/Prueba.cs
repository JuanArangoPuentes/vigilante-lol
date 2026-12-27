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

        /// <summary>Juegos de mentira de las familias nuevas: Unity (registro), Minecraft y Roblox (sus archivos).</summary>
        public static int Graficos3(string raiz)
        {
            int mal = 0;
            Action<string, bool> ver = delegate(string q, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + q); if (!ok) mal++; };
            string pro = "PanaUnity" + System.Diagnostics.Process.GetCurrentProcess().Id;
            string uni = Path.Combine(raiz, "UnityFalso"), datos = Path.Combine(uni, "JuegoUnity_Data"), clave = @"Software\PanaPrueba\" + pro;
            Directory.CreateDirectory(datos);
            File.WriteAllText(Path.Combine(datos, "app.info"), "PanaPrueba\n" + pro + "\n");
            File.WriteAllText(Path.Combine(uni, "JuegoUnity.exe"), "x");
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(clave))
            {
                k.SetValue("UnityGraphicsQuality_h1172827414", 3, Microsoft.Win32.RegistryValueKind.DWord);
                k.SetValue("Screenmanager Resolution Width_h182942802", 1600, Microsoft.Win32.RegistryValueKind.DWord);
                k.SetValue("Screenmanager Resolution Height_h2627697771", 900, Microsoft.Win32.RegistryValueKind.DWord);
                k.SetValue("Volumen_h123", 1, Microsoft.Win32.RegistryValueKind.DWord);
            }
            string mine = Path.Combine(raiz, "MinecraftFalso"), opciones = Path.Combine(mine, "options.txt");
            Directory.CreateDirectory(mine);
            string antesMine = "version:3465\ngraphicsMode:2\nrenderDistance:12\nparticles:0\nentityShadows:true\nao:true\nlang:es_es\n".Replace("\n", "\r\n");
            File.WriteAllText(opciones, antesMine);
            File.WriteAllText(Path.Combine(mine, "MinecraftLauncher.exe"), "x");

            Datos.Poner("juego a mano", Path.Combine(uni, "JuegoUnity.exe") + "|" + Path.Combine(mine, "MinecraftLauncher.exe"));
            Inventario.Leer();

            Juegos.Elegir(uni);
            ver("reconoce un juego Unity", Graficos.Hay);
            Console.WriteLine("         " + Graficos.Poner(2));
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(clave))
                ver("baja la calidad y la resolucion, y no toca lo demas", (int)k.GetValue("UnityGraphicsQuality_h1172827414") == 0
                    && (int)k.GetValue("Screenmanager Resolution Width_h182942802") == 1200 && (int)k.GetValue("Screenmanager Resolution Height_h2627697771") == 675 && (int)k.GetValue("Volumen_h123") == 1);
            Graficos.Poner(0);
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(clave))
                ver("al volver atras queda como estaba", (int)k.GetValue("UnityGraphicsQuality_h1172827414") == 3
                    && (int)k.GetValue("Screenmanager Resolution Width_h182942802") == 1600 && (int)k.GetValue("Screenmanager Resolution Height_h2627697771") == 900);

            Juegos.Elegir(mine);
            ver("reconoce Minecraft", Graficos.Hay);
            Graficos.Poner(1);
            string t = File.ReadAllText(opciones);
            ver("baja lo pesado, tambien las particulas, y no anade opciones", t.Contains("graphicsMode:0") && t.Contains("renderDistance:6") && t.Contains("particles:2")
                && t.Contains("entityShadows:false") && t.Contains("ao:false") && t.Contains("lang:es_es") && !t.Contains("mipmapLevels"));
            Graficos.Poner(0);
            ver("al volver atras el archivo queda igual", File.ReadAllText(opciones) == antesMine);

            string rbx = Path.Combine(raiz, "RobloxFalso"), ajustes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\GlobalBasicSettings_13.xml");
            bool suyo = File.Exists(ajustes);                       // en un PC con Roblox de verdad no se toca nada
            if (!suyo)
            {
                Directory.CreateDirectory(rbx);
                File.WriteAllText(Path.Combine(rbx, "RobloxPlayerBeta.exe"), "x");
                Directory.CreateDirectory(Path.GetDirectoryName(ajustes));
                string antesRbx = "<roblox><Item class=\"UserGameSettings\"><Properties><int name=\"GraphicsQualityLevel\">8</int><token name=\"SavedQualityLevel\">7</token></Properties></Item></roblox>";
                File.WriteAllText(ajustes, antesRbx);
                Datos.Poner("juego a mano", Path.Combine(rbx, "RobloxPlayerBeta.exe"));
                Inventario.Leer();
                Juegos.Elegir(rbx);
                ver("reconoce Roblox", Graficos.Hay);
                Graficos.Poner(1);
                ver("deja la calidad al minimo", File.ReadAllText(ajustes).Contains(">1</int>") && File.ReadAllText(ajustes).Contains(">1</token>"));
                Graficos.Poner(0);
                ver("al volver atras el archivo queda igual", File.ReadAllText(ajustes) == antesRbx);
                File.Delete(ajustes);
                Directory.Delete(rbx, true);
            }

            Juegos.Elegir(Juegos.LOL);
            Datos.Poner("juego a mano", "");
            Inventario.Leer();
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\PanaPrueba", false);
            Directory.Delete(uni, true); Directory.Delete(mine, true);
            return mal;
        }

        /// <summary>
        /// Las cuentas de las partidas: que se compara, cuando toca una sin tocar nada y que frase sale en el panel. Con un
        /// juego cualquiera, y con un LoL de mentira que tiene sus propios registros.
        /// </summary>
        public static int Cuentas(string raiz)
        {
            int mal = 0;
            Action<string, bool> ver = delegate(string q, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + q); if (!ok) mal++; };
            string f = Path.Combine(Datos.Carpeta, "partidas.txt"), lol = Path.Combine(raiz, "LolFalso"), era = Juegos.Clave;
            string guardado = File.Exists(f) ? File.ReadAllText(f) : null;
            System.Reflection.FieldInfo donde = typeof(Lol).GetField("carpeta", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            object real = donde.GetValue(null);
            System.Globalization.CultureInfo num = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                DateTime hoy = DateTime.Now;
                int puntos = 90;
                Action<string, DateTime, double, string, string> apuntar = delegate(string juego, DateTime cuando, double fps, string causa, string modo)
                {
                    string[] serie = new string[puntos];
                    for (int k = 0; k < puntos; k++) serie[k] = "60";
                    File.AppendAllText(f, cuando.ToString("yyyy-MM-dd HH:mm", num) + "\t" + juego + "\t" + fps.ToString("0.0", num) + "\t40\t2\t" + causa + "\t" + string.Join(" ", serie) + (modo == "" ? "" : "\t" + modo) + "\r\n");
                };

                Console.WriteLine("         -- un juego cualquiera");
                // Sin permiso de administrador ese juego no se puede medir y el programa no hace estas cuentas: aqui se le dan los datos.
                Func<bool> toca = delegate { return Balance.Quiere && Balance.TocaControl(Balance.Jugadas()); };
                Func<string> compara = delegate { return Balance.Prueba(Balance.Jugadas()); }, semana = delegate { return Balance.Semana(Balance.Jugadas(), DateTime.Now); };
                Datos.Poner("juego", "prueba"); Datos.Poner("comparar", true);
                File.WriteAllText(f, "");
                puntos = 5;
                for (int k = 0; k < 4; k++) apuntar("prueba", hoy.AddDays(-1), 90, "", "con");
                ver("las partidas cortas no cuentan para comparar", !toca() && compara().Contains("0 de 3 partidas con"));
                File.WriteAllText(f, ""); puntos = 90;
                ver("sin partidas no se deja ninguna sin tocar", !toca());
                apuntar("prueba", hoy.AddDays(-1), 60, "el disco", "con");
                ver("tras la primera, la siguiente tampoco", !toca());
                apuntar("prueba", hoy.AddDays(-1), 62, "", "con"); apuntar("prueba", hoy.AddDays(-1), 58, "el disco", "con");
                ver("con tres normales, la cuarta se juega sin tocar nada", toca());
                apuntar("prueba", hoy.AddDays(-1), 50, "", "sin");
                ver("recien hecha una, no toca otra", !toca());
                apuntar("prueba", hoy.AddDays(-1), 99, "", "mixta");
                apuntar("prueba", hoy.AddDays(-2), 49, "", "sin"); apuntar("prueba", hoy.AddDays(-3), 51, "", "sin");
                apuntar("prueba", hoy, 61, "", "con"); apuntar("prueba", hoy, 63, "", "con"); apuntar("prueba", hoy, 64, "", "con");
                ver("con tres sin tocar ya no se insiste", !toca());
                string p = compara(), s = semana();
                Console.WriteLine("         " + p); Console.WriteLine("         " + s);
                ver("la comparacion sale con las dos medias y la diferencia, sin las que quedaron a medias", p.Contains("61 FPS (6 partidas)") && p.Contains("50 (3 partidas)") && p.Contains("+11 FPS"));
                ver("la semana cuenta todas y dice la causa que se repite", s.Contains("10 partidas") && s.Contains("el disco"));
                Datos.Poner("gráficos desde prueba", hoy.AddHours(-1).ToString("yyyy-MM-dd HH:mm", num));
                ver("si se cambian los graficos, se empieza a comparar de cero", compara().Contains("3 de 3 partidas con él y 0 de 3"));
                Datos.Poner("gráficos desde prueba", "");
                File.WriteAllText(f, "");
                foreach (double x in new double[] { 50, 60, 70 }) { apuntar("prueba", hoy.AddDays(-1), x, "", "con"); apuntar("prueba", hoy.AddDays(-1), x - 2, "", "sin"); }
                ver("no presume de una diferencia que puede ser casualidad", compara().Contains("sin diferencia clara"));
                File.WriteAllText(f, "");
                for (int k = 0; k < 3; k++) apuntar("prueba", hoy.AddDays(-1), 60, "", "con");
                Datos.Poner("comparar", false);
                ver("apagado en Ajustes, no se deja ninguna sin tocar", !toca());
                Datos.Poner("comparar", true);

                Console.WriteLine("         -- LoL, con sus propios registros");
                Datos.Poner("juego", Juegos.LOL);
                Directory.CreateDirectory(Path.Combine(lol, "Game"));
                donde.SetValue(null, lol);
                Action<DateTime, double, int, int, int> registro = delegate(DateTime cuando, double fps, int gente, int minutos, int alto)
                {
                    string d = Path.Combine(lol, @"Logs\GameLogs\" + cuando.ToString("yyyy-MM-ddTHH-mm-ss", num)), g = Path.Combine(d, "x_r3dlog.txt");
                    Directory.CreateDirectory(d);
                    System.Text.StringBuilder b = new System.Text.StringBuilder("000001.000| ALWAYS|   R3D| InitDevice(XRes = " + alto * 16 / 9 + ", YRes = " + alto + ")\r\n");
                    for (int vez = 0; vez < 2; vez++)                // LoL escribe la plantilla mas de una vez
                        for (int k = 0; k < gente; k++) b.Append("000006.512| ALWAYS|  ROST| CONNECTION READY | Team" + (gente > 10 ? "Order " + k : (k < 5 ? "Order " : "Chaos ") + k % 5) + ") 'x' - Champion(Lux)\r\n");
                    b.Append((minutos * 60).ToString("000000", num) + ".000| ALWAYS|   FPS| Average FPS:           " + fps.ToString("0.00", num) + "\r\n");
                    File.WriteAllText(g, b.ToString()); File.SetCreationTime(g, cuando);
                };
                File.WriteAllText(f, "");
                registro(hoy.AddDays(-20), 30, 10, 25, 720);         // de antes de usar el programa: no se sabe
                for (int k = 0; k < 3; k++) { DateTime d = hoy.AddDays(-6).AddHours(k * 0.5); apuntar(Juegos.LOL, d, 10, "", ""); registro(d.AddMinutes(1), 60 + k * 2, 10, 25, 720); }
                registro(hoy.AddDays(-6).AddHours(3), 20, 10, 25, 720);         // programa cerrado, pero recien usado: el PC seguia limpio
                ver("aprende de los registros de LoL las partidas con el programa", Balance.Prueba().Contains("3 de 3 partidas con él y 0 de 3"));
                ver("y si faltan de las otras, pide jugar una sin tocar nada", Balance.TocaControl());
                for (int k = 0; k < 3; k++) registro(hoy.AddDays(-3).AddHours(k), 50 + k, 10, 25, 720);
                registro(hoy.AddDays(-2), 200, 1, 60, 720);          // practica
                registro(hoy.AddDays(-2).AddHours(1), 90, 10, 5, 720);          // muy corta
                registro(hoy.AddDays(-2).AddHours(2), 90, 10, 25, 1080);        // otra resolucion
                registro(hoy.AddDays(-2).AddHours(3), 90, 18, 25, 720);         // otro modo de juego
                registro(hoy.AddHours(-1), 51, 10, 25, 720);
                p = Balance.Prueba(); s = Balance.Semana();
                Console.WriteLine("         " + p); Console.WriteLine("         " + s);
                ver("compara solo las iguales: ni practica, ni cortas, ni otra resolucion, ni otro modo", p.Contains("62 FPS (3 partidas)") && p.Contains("51 (4 partidas)") && p.Contains("+11 FPS"));
                ver("con las jugadas sin el programa ya no hace falta sacrificar ninguna", !Balance.TocaControl());
                ver("la semana no cuenta la de practica", s.Contains("11 partidas"));

                // Con las medidas de cada 10 segundos: 20 trozos a 60, uno a 30, otro congelado casi un segundo, y la carga, que no cuenta.
                Action<DateTime, string> medidas = delegate(DateTime cuando, string cada)
                {
                    System.Text.StringBuilder b = new System.Text.StringBuilder("game.time,stats.duration,game.frametime_average,game.frametime_variance,network.rtt_average,network.rtt_jitter,network.packets_lost,network.adapter\r\n");
                    int seg = 6;
                    foreach (string c in cada.Split(' ')) { string[] y = c.Split('/'); b.Append(seg + ",10," + (1 / Lol.Num(y[0])).ToString("0.000000", num) + "," + (y.Length > 1 ? y[1] : "0") + ",0.04,0.002,0,Wireless\r\n"); seg += 10; }
                    File.WriteAllText(Path.Combine(lol, @"Logs\GameLogs\" + cuando.ToString("yyyy-MM-ddTHH-mm-ss", num) + @"\x_netstats.csv"), b.ToString());
                };
                DateTime ult = hoy.AddMinutes(-40), pra = hoy.AddMinutes(-5);
                string veinte = string.Join(" ", new List<string>(new string[20]).ConvertAll(delegate(string x) { return "60"; }).ToArray());
                registro(ult, 99, 10, 25, 720); medidas(ult, "144 " + veinte + " 30 60/0.002");
                registro(pra, 200, 1, 10, 720); medidas(pra, "200 200 200 200 200 200 200 200 200");
                Jugada u = Balance.Jugadas()[0];
                Console.WriteLine("         " + u.Fps.ToString("0.0") + " de media, minimo " + u.Minimo.ToString("0.0") + ", " + u.Tirones + " tirones, " + u.Serie.Length + " trozos, abierto: " + u.Abierto);
                ver("de cada partida sabe la media, el minimo y los tirones, sin contar la carga", Math.Abs(u.Fps - 57.4) < 0.1 && Math.Abs(u.Minimo - 30) < 0.1 && u.Tirones == 2 && u.Serie.Length == 22 && u.Abierto == false);
                ver("la ultima partida nunca es una de practica", Historia.Ultima().Length == 22 && Lol.UltimaPartida().Count == 22);
                medidas(ult, "144 " + veinte); registro(ult, 98, 10, 25, 720); File.SetLastWriteTime(Path.Combine(lol, @"Logs\GameLogs\" + ult.ToString("yyyy-MM-ddTHH-mm-ss", num) + @"\x_r3dlog.txt"), hoy.AddMinutes(1));
                ver("si el registro cambia, se vuelve a leer", Balance.Jugadas()[0].Serie.Length == 20);
            }
            catch (Exception e) { Console.WriteLine(e); ver("las cuentas de las partidas no fallan", false); }
            finally
            {
                donde.SetValue(null, real);
                Datos.Poner("juego", era);
                if (guardado == null) File.Delete(f); else File.WriteAllText(f, guardado);
                if (Directory.Exists(lol)) Directory.Delete(lol, true);
            }
            return mal;
        }

        /// <summary>El programa que se instala sale con servidor, aunque aqui dentro se haya quitado para probar otra cosa.</summary>
        public static bool Publicado { get { return (string)typeof(Sala).GetField("PUBLICADO", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetRawConstantValue() != ""; } }

        /// <summary>Cambia el servidor de las cuentas y devuelve el que habia. Con servidor hace falta una cuenta para todo; con el vacio, no.</summary>
        public static string Servidor(string cual)
        {
            System.Reflection.FieldInfo f = typeof(Sala).GetField("servidor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            string era = (string)f.GetValue(null); f.SetValue(null, cual); return era;
        }

        /// <summary>Donde sale la ventana de la sala. Se crea, pero no llega a verse.</summary>
        static bool Sitios(string url)
        {
            string f = Path.Combine(Sala.Carpeta, "ventana de sala.txt"); bool bien = true; Directory.CreateDirectory(Sala.Carpeta);
            System.Drawing.Rectangle z = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition).WorkingArea, dejada = new System.Drawing.Rectangle(z.X + 20, z.Y + 10, z.Width - 60, z.Height - 40);
            foreach (string s in new string[] { null, dejada.X + " " + dejada.Y + " " + dejada.Width + " " + dejada.Height + " 0", "90000 90000 900 600 0", "basura" })
            {
                if (s == null) File.Delete(f); else File.WriteAllText(f, s);
                using (System.Windows.Forms.Form w = (System.Windows.Forms.Form)Activator.CreateInstance(typeof(VentanaWeb), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, new object[] { url }, null))
                {
                    GC.KeepAlive(w.Handle); System.Drawing.Rectangle r = w.Bounds;
                    bool va = s != null && s.EndsWith(" 0") && !s.StartsWith("9") ? r == dejada : z.Contains(r) && Math.Abs(r.Left + r.Right - z.Left - z.Right) < 4 && Math.Abs(r.Top + r.Bottom - z.Top - z.Bottom) < 4;
                    if (!va) { Console.WriteLine("         con «" + s + "» sale en " + r + ", y la pantalla es " + z); bien = false; }
                }
            }
            File.Delete(f); return bien;
        }
        /// <summary>Lo que el programa sirve a la ventana de la sala: a quien contesta, a quien no, y lo que le cuenta.</summary>
        public static int SalaLocal(bool conTecla)
        {
            int mal = 0;
            Action<string, bool> ver = delegate(string q, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + q); if (!ok) mal++; };
            Directory.CreateDirectory(Datos.Carpeta);
            string de = " " + Instalacion.Usuario, AJUSTES = "sala ajustes" + de, donde = Path.Combine(Datos.Carpeta, "listas" + de + ".txt"), suya = Datos.Texto("cuenta" + de, "");
            Datos.Poner(AJUSTES, ""); File.Delete(donde);
            string mismo = Path.Combine(Datos.Carpeta, "ajustes.txt");
            File.AppendAllText(mismo, "cuenta de otro=lo suyo\r\n" + AJUSTES + "=lo del otro\r\n"); Datos.Poner(AJUSTES, "lo mio");
            ver("lo que apunta otro usuario de Windows en el mismo archivo no se pierde", File.ReadAllText(mismo).Contains("cuenta de otro=lo suyo") && File.ReadAllText(mismo).Contains(AJUSTES + "=lo mio") && Datos.Texto("cuenta de otro", "") == "lo suyo");
            Datos.Poner("cuenta de otro", ""); Datos.Poner(AJUSTES, "");
            string era = Servidor("ws://127.0.0.1:9");              // uno que no contesta
            bool suya1 = false;
            Action<string, object> pon = delegate(string q, object v) { typeof(Cuenta).GetField(q, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, v); };
            ver("la contraseña se estira igual que en la pagina para cambiarla", Cuenta.Estirar("José Ñandú", "clave de prueba") == "1e3ca85032d9df1ac83e03afb5bcf5ee73b884fb182773b449761686d67d4b42" && Cuenta.Estirar("JOSE nandu", "clave de prueba") == "1e3ca85032d9df1ac83e03afb5bcf5ee73b884fb182773b449761686d67d4b42");
            pon("sesion", new string('a', 64)); pon("nombre", "Ana \"la\" Ñata"); pon("codigo", "4B9A-Y287");
            ver("la orden que abre el navegador cabe de sobra en lo que admite Windows con permisos altos", Sala.LIGERO.Length + 520 < 1024);          // las otras las pone el navegador, con la carpeta de la persona
            Sala.Servir();
            Uri u = new Uri(Sala.Direccion);
            string casa = u.Host + ":" + u.Port, ficha = u.AbsolutePath;
            Func<string, string> pide = delegate(string cabecera)
            {
                using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient(u.Host, u.Port))
                {
                    c.ReceiveTimeout = 3000;
                    byte[] b = System.Text.Encoding.ASCII.GetBytes(cabecera.Replace("\n", "\r\n"));
                    c.GetStream().Write(b, 0, b.Length);
                    using (MemoryStream m = new MemoryStream()) { try { c.GetStream().CopyTo(m); } catch (IOException) { } return System.Text.Encoding.UTF8.GetString(m.ToArray()); }
                }
            };
            ver("la primera vez su ventana sale centrada y cabe entera; despues, donde se dejo; y si esa pantalla ya no esta, centrada", Sitios(Sala.Direccion));
            string escapa = ""; System.Reflection.MethodInfo no = typeof(Integrado).GetMethod("Bien", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            foreach (uint q in new uint[] { 0x80070057, 0x80070005, 0x80004001, 0x80004003, 0x8000FFFF, 0x8007139F, 0x8007000E }) try { no.Invoke(null, new object[] { unchecked((int)q) }); escapa += q.ToString("X") + " "; } catch (System.Reflection.TargetInvocationException e) { if (!(e.InnerException is System.Runtime.InteropServices.COMException)) escapa += q.ToString("X") + " "; }
            ver("si el navegador integrado se niega a algo, la ventana no se cae " + escapa, escapa == "");
            string r = pide("GET " + ficha + " HTTP/1.1\nHost: " + casa + "\n\n");
            ver("sirve la ventana", r.StartsWith("HTTP/1.1 200") && r.Contains("<title>Sala de Panas crew") && r.TrimEnd().EndsWith("</html>"));
            foreach (string f in new string[] { "sala.js", "voz.js", "red.js", "charla.js", "ritmo.js", "musica.js", "tele.js", "catalogo.js", "listas.js", "pestana.js", "atajos.js", "grifo.js", "puerta.js", "aparatos.js", "programa.js", "admin.js", "estilo.css", "logo.jpg" }) if (!pide("GET " + ficha + f + " HTTP/1.1\nHost: " + casa + "\n\n").StartsWith("HTTP/1.1 200")) ver("falta " + f, false);
            ver("sin la ficha no contesta", pide("GET /" + new string('0', 32) + "/ HTTP/1.1\nHost: " + casa + "\n\n").StartsWith("HTTP/1.1 404") && pide("GET / HTTP/1.1\nHost: " + casa + "\n\n").StartsWith("HTTP/1.1 404"));
            ver("ni a una web que se haga pasar por este equipo", pide("GET " + ficha + " HTTP/1.1\nHost: malo.example\n\n").StartsWith("HTTP/1.1 404"));
            ver("ni a rutas raras", pide("GET " + ficha + "../ajustes.txt HTTP/1.1\nHost: " + casa + "\n\n").StartsWith("HTTP/1.1 404") && pide("GET " + ficha + "nada.js HTTP/1.1\nHost: " + casa + "\n\n").StartsWith("HTTP/1.1 404"));
            const string WS = "Upgrade: websocket\nConnection: Upgrade\nSec-WebSocket-Version: 13\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\n\n";
            ver("ni a otra pagina que quiera hablar con el programa", pide("GET " + ficha + "programa HTTP/1.1\nHost: " + casa + "\nOrigin: https://malo.example\n" + WS).StartsWith("HTTP/1.1 403"));
            using (System.Net.WebSockets.ClientWebSocket w = new System.Net.WebSockets.ClientWebSocket())
            {
                w.Options.SetRequestHeader("Origin", "http://" + casa);
                w.ConnectAsync(new Uri("ws://" + casa + ficha + "programa"), CancellationToken.None).Wait(5000);
                byte[] b = new byte[8192];
                Func<int, string> oye = delegate(int ms)
                {
                    CancellationTokenSource x = new CancellationTokenSource(ms);
                    try { return System.Text.Encoding.UTF8.GetString(b, 0, w.ReceiveAsync(new ArraySegment<byte>(b), x.Token).Result.Count); } catch (AggregateException) { return ""; }
                };
                Action<string> di = delegate(string t) { w.SendAsync(new ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(t)), System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None).Wait(3000); };
                string h = oye(3000);
                ver("le dice a la ventana quien es, con las comillas bien puestas", h.Contains("\"usuario\":\"Ana \\\"la\\\" Ñata\"") && h.Contains("\"codigo\":\"4B9A-Y287\"") && h.Contains("\"sesion\":\"aaaa") && h.Contains("\"admin\":false,") && h.Contains("\"sala\":null"));
                ver("y le da sus listas de canciones", oye(3000) == "{\"t\":\"listas\",\"listas\":[]}");
                ver("con la sala abierta lo sabe", Sala.Abierta || !Sala.Hay);
                di("{\"t\":\"ajustes\",\"ajustes\":{\"modo\":\"tecla\",\"vk\":127}}"); di("basura"); di("{\"t\":\"tecla\",\"vk\":99999}"); di("{\"t\":\"tecla\",\"vk\":127}");
                for (int i = 0; i < 20 && Datos.Texto(AJUSTES, "") == ""; i++) Thread.Sleep(100);
                ver("guarda sus ajustes y aguanta mensajes raros", Datos.Texto(AJUSTES, "") == "{\"modo\":\"tecla\",\"vk\":127}");
                if (conTecla)
                {
                    Thread.Sleep(600);                              // F16: una tecla que no hace nada en ningun sitio, y que no es ninguna de las de la musica
                    keybd_event(127, 0, 0, UIntPtr.Zero); string baja = oye(1500); Thread.Sleep(120); keybd_event(127, 0, 2, UIntPtr.Zero); string sube = oye(1500);
                    ver("avisa al pulsar y al soltar la tecla elegida", baja == "{\"t\":\"tecla\",\"si\":true}" && sube == "{\"t\":\"tecla\",\"si\":false}");
                    keybd_event(125, 0, 0, UIntPtr.Zero); Thread.Sleep(60); keybd_event(125, 0, 2, UIntPtr.Zero);
                }
                // Las teclas de la musica. Con Ctrl, Alt y Mayus a la vez y las teclas F13 a F15, que no estan en casi ningun teclado: no se le quitan a nadie.
                bool libres = Libre(124) && Libre(125) && Libre(126); RegisterHotKey(IntPtr.Zero, 78, 7, 125);
                di("{\"t\":\"teclas\",\"l\":\"1:16391:124,2:16391:125,3:7:126\"}"); string cg = oye(3000);
                ver("las teclas de la musica se le encargan a Windows, y dice cual tiene ya otro programa " + cg, libres && cg == "{\"t\":\"cogidas\",\"l\":\"2\"}" && !Libre(124) && !Libre(126)); UnregisterHotKey(IntPtr.Zero, 78);
                if (conTecla)
                {
                    Action<byte> pulsa = delegate(byte k) { foreach (byte x in new byte[] { 17, 18, 16, k }) keybd_event(x, 0, 0, UIntPtr.Zero); Thread.Sleep(60); foreach (byte x in new byte[] { k, 16, 18, 17 }) keybd_event(x, 0, 2, UIntPtr.Zero); };
                    pulsa(124); string una = oye(2000); pulsa(126); string tres = oye(2000);
                    ver("y al pulsarlas avisa a la ventana, tenga lo que tenga delante " + una + tres, una == "{\"t\":\"mando\",\"n\":1}" && tres == "{\"t\":\"mando\",\"n\":3}");
                }
                di("{\"t\":\"teclas\",\"l\":\"9:16391:999,8:x:1\"}"); di("{\"t\":\"teclas\",\"l\":\"4:7:255\"}"); cg = oye(3000); ver("no se cree cualquier cosa " + cg, cg == "{\"t\":\"cogidas\",\"l\":\"4\"}");
                di("{\"t\":\"teclas\",\"l\":\"\"}"); cg = oye(3000); ver("sin musica, vuelven a ser de los demas", cg == "{\"t\":\"cogidas\",\"l\":\"\"}" && Libre(124) && Libre(126));
                di("{\"t\":\"teclas\",\"l\":\"1:16391:124\"}"); oye(3000); suya1 = !Libre(124);
                string larga = "{\"t\":\"listas\",\"listas\":[{\"id\":\"1\",\"nombre\":\"Lista 1\",\"canciones\":[" + new string(' ', 90000) + "]}]}";
                byte[] largo = System.Text.Encoding.UTF8.GetBytes(larga);          // a trozos, como lo manda Edge
                for (int i = 0; i < largo.Length; i += 30000) w.SendAsync(new ArraySegment<byte>(largo, i, Math.Min(30000, largo.Length - i)), System.Net.WebSockets.WebSocketMessageType.Text, i + 30000 >= largo.Length, CancellationToken.None).Wait(3000);
                for (int i = 0; i < 20 && !File.Exists(donde); i++) Thread.Sleep(100);
                Thread.Sleep(200); ver("guarda las listas de canciones, aunque sean largas", File.Exists(donde) && new FileInfo(donde).Length > 90000 && File.ReadAllText(donde).StartsWith("[{\"id\":\"1\""));
                foreach (string x in new string[] { "https://malo.example/", "ytm/../../malo", "ytm/player", "sp/track/corto", "" }) di("{\"t\":\"pide\",\"n\":7,\"a\":\"" + x + "\",\"con\":\"\"}");
                const string NO = "{\"t\":\"pedido\",\"n\":7,\"c\":0,\"d\":\"\"}";                    // a las otras tres, ni eso
                string np = oye(3000) + oye(3000); ver("lo que no es de la lista ni lo pregunta: contesta que no ha llegado", np == NO + NO);
                di("{\"t\":\"suenan\",\"pid\":0}"); string sn = oye(6000); ver("dice que programas suenan (" + sn.Length + ")", sn.StartsWith("{\"t\":\"suenan\",\"l\":[") && sn.EndsWith("]}"));
                di("{\"t\":\"capta\",\"pid\":999999999}"); string nc = oye(6000); ver("y si el que se elige ya no esta, lo dice", nc.StartsWith("{\"t\":\"nocapta\""));
                string bien = Direcciones(); ver("de las canciones solo pregunta a YouTube y a Spotify " + bien, bien == "" && Suenan() == 0);
                using (System.Diagnostics.Process yo = System.Diagnostics.Process.GetCurrentProcess()) ver("lo que pone musica no se cierra al jugar", ProtegeYo(yo.MainModule.FileName));
                File.Delete(donde);
                Reglas.EnPartida = true; string j = oye(2000); Reglas.EnPartida = false;
                ver("de otras teclas no dice nada, y avisa de que empieza una partida", j == "{\"t\":\"juego\",\"si\":true}");
                w.Abort();
                bool suelta = false; for (int i = 0; i < 30 && !suelta; i++) { Thread.Sleep(100); suelta = Libre(124); }
                ver("al cerrarse la ventana se sueltan solas", suya1 && suelta);
            }
            pon("sesion", ""); pon("nombre", ""); pon("codigo", ""); Datos.Poner(AJUSTES, ""); Datos.Poner("cuenta" + de, suya); Datos.Poner("listas por subir" + de, false);
            Servidor(era);
            return mal;
        }
        /// <summary>
        /// Los datos de este equipo de mentira. Con permisos altos el programa no deja elegir la carpeta, y en GitHub las pruebas
        /// van asi: sin esto, todos los equipos serian el mismo.
        /// </summary>
        static void EnCarpeta(string cual)
        {
            const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Directory.CreateDirectory(cual);
            typeof(Datos).GetField("Carpeta", S).SetValue(null, cual);
            DeNuevo();
        }
        /// <summary>Como si el programa se acabara de abrir: olvida lo que sabe y vuelve a leer sus ajustes del disco.</summary>
        static bool DeNuevo()
        {
            const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            foreach (string que in new string[] { "ajustes", "suyas", "decidido" }) ((System.Collections.IDictionary)typeof(Datos).GetField(que, S).GetValue(null)).Clear();
            foreach (string que in new string[] { "mios", "cerrar", "conservar" }) ((HashSet<string>)typeof(Datos).GetField(que, S).GetValue(null)).Clear();
            typeof(Datos).GetField("leido", S).SetValue(null, false);
            return (bool)typeof(Datos).GetMethod("Releer", S).Invoke(null, new object[] { 2 });
        }

        /// <summary>El programa sin su ventana: hace lo que le mandan por la entrada, una orden por linea, y contesta con una linea.</summary>
        static int SalaViva(string servidor, string carpeta)
        {
            EnCarpeta(carpeta);
            // Con permisos altos el programa no acepta otro servidor por el entorno: aqui se le pone a mano.
            Servidor(servidor);
            Sala.Servir();
            Console.WriteLine(Sala.Direccion); Console.WriteLine(Sala.LIGERO); Console.WriteLine(Datos.Carpeta);
            Console.InputEncoding = System.Text.Encoding.UTF8;
            for (string l; (l = Console.In.ReadLine()) != null; )
            {
                string[] o = l.Trim('\uFEFF').Split('\t'), s = null;
                string r = "";
                if (o[0] == "crear" || o[0] == "entrar") r = Cuenta.Entrar(o[1], o[2], o[0] == "crear");
                else if (o[0] == "unirse") { r = Cuenta.Unirse(o[1], out s); if (s != null) typeof(Sala).GetField("cual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, s); }
                else if (o[0] == "latir") Cuenta.Latir();
                else if (o[0] == "olvido") r = Cuenta.Olvido(o[1]);
                else if (o[0] == "salir") Cuenta.Salir();
                else if (o[0] == "desvio") Recado.Desvio = o[1];            // YouTube y Spotify, de mentira
                else if (o[0] == "ventana") AbrirVentana();
                else if (o[0] == "abre") r = PideVentana(o.Length > 1 ? o[1] : "");
                else if (" equis como tapa vela ".Contains(" " + o[0] + " ")) { Console.WriteLine(DeFuera(o[0], o[1])); continue; }
                else if (o[0] == "destapa") laVentana.Invoke(new Action(tapa.Close));
                else if (o[0] == "guarda") { Console.WriteLine(Guardar(o[1])); continue; }
                else if (o[0] == "icono") { Console.WriteLine(((string)laVentana.Invoke(new Func<string>(delegate { return ElIcono(o.Length > 1 ? o[1] : null); }))).Replace("\n", " / ")); continue; }
                else if (" textos pulsa escribe foto ".Contains(" " + o[0] + " ")) { try { r = (string)laVentana.Invoke(new Func<string>(delegate { return EnLaVentana(o); })); } catch (Exception e) { r = "ERROR " + e.Message; } Console.WriteLine(r.Replace("\t", " ").Replace("\r", "").Replace("\n", " ")); continue; }
                Console.WriteLine((r ?? "") + "\t" + Cuenta.Vale + "\t" + Cuenta.Nombre + "\t" + Cuenta.Codigo + "\t" + Cuenta.Bloqueada + "\t" + Cuenta.Salas.Count + "\t" + Sala.Listas + "\t" + Datos.Texto("cuenta " + Instalacion.Usuario, ""));
            }
            return 0;
        }
        /// <summary>
        /// Como al pulsar «Entrar». Si contesta «lanza», la ventana la abre la prueba. Va aparte porque, con solo nombrar un campo de Sala
        /// en SalaViva, .NET la prepara antes de que se le cambie la carpeta, y sus archivos irian a otra.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static string PideVentana(string que) { bool lanza = false; Sala.Lanzar = delegate { lanza = true; }; return Sala.Abrir(que, null) ?? (lanza ? "lanza" : "ya está"); }
        /// <summary>La ventana de verdad de la sala. Con PANAS_LEJOS se abre fuera de la pantalla y sin ponerse delante: no molesta a quien use el equipo. El numero es su sitio, para que las de dos pruebas a la vez no se tapen.</summary>
        static int LaVentana(string url)
        {
            int r = 1; string otra = Environment.GetEnvironmentVariable("PANAS_DATOS");
            if (!string.IsNullOrEmpty(otra)) { EnCarpeta(otra); typeof(Sala).GetField("Carpeta").SetValue(null, Path.Combine(otra, "sala")); }
            const string MAS = "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS"; VentanaWeb.Extra = " " + Environment.GetEnvironmentVariable(MAS); Environment.SetEnvironmentVariable(MAS, null);          // por el mismo camino que las del programa
            int lejos; if (int.TryParse(Environment.GetEnvironmentVariable("PANAS_LEJOS"), out lejos) && lejos > 0) VentanaWeb.Antes = delegate(System.Windows.Forms.Form f) { f.StartPosition = System.Windows.Forms.FormStartPosition.Manual; f.Location = new System.Drawing.Point(-2500 - 1500 * lejos, 0); f.ShowInTaskbar = false; };
            Thread h = new Thread(delegate() { System.Windows.Forms.Application.EnableVisualStyles(); r = VentanaWeb.Correr(url); });
            h.SetApartmentState(ApartmentState.STA); h.Start(); h.Join();
            return r;
        }
        /// <summary>Lo que hace un juego a pantalla completa: ponerse delante. O un rotulo de otro programa, que ocupa lo mismo pero deja ver lo de debajo.</summary>
        sealed class Tapa : System.Windows.Forms.Form
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out System.Drawing.Rectangle r);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int ancho, int alto, int como);
            readonly IntPtr de;
            public Tapa(IntPtr de, bool velo) { this.de = de; FormBorderStyle = System.Windows.Forms.FormBorderStyle.None; AutoScaleMode = System.Windows.Forms.AutoScaleMode.None; ShowInTaskbar = false; if (velo) Opacity = 0.3; }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override System.Windows.Forms.CreateParams CreateParams { get { System.Windows.Forms.CreateParams p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }          // ni coge el teclado ni sale en la barra
            protected override void OnShown(EventArgs e) { base.OnShown(e); System.Drawing.Rectangle r; GetWindowRect(de, out r); SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, r.Width - r.X, r.Height - r.Y, 0x10); }          // ahi, ancho y alto son el otro borde
        }
        static Tapa tapa;
        /// <summary>La ventana de la sala o de la musica que abrio esta prueba, vista desde fuera: «equis» le pulsa la X; «como» dice como esta; «tapa» y «vela» le ponen otra encima.</summary>
        static string DeFuera(string que, string titulo)
        {
            for (IntPtr h = IntPtr.Zero; (h = Nativo.FindWindowEx(IntPtr.Zero, h, null, titulo)) != IntPtr.Zero; )
            {
                int pid; Nativo.GetWindowThreadProcessId(h, out pid);
                Proc p = Foto.Tomar().Find(delegate(Proc x) { return x.Pid == pid; });
                if (p == null || !System.Reflection.Assembly.GetExecutingAssembly().Location.Equals(p.Ruta, StringComparison.OrdinalIgnoreCase)) continue;
                if (que == "equis") { Nativo.PostMessage(h, 0x0112, new IntPtr(0xF060), IntPtr.Zero); return "pulsada"; }
                if (que == "tapa" || que == "vela") { laVentana.Invoke(new Action(delegate { tapa = new Tapa(h, que == "vela"); tapa.Show(); })); return "puesta"; }
                return !Nativo.IsWindowVisible(h) ? "escondida" : (Nativo.GetWindowLong(h, -16) & 0x20000000) != 0 ? "minimizada" : "a la vista";
            }
            return "no está";
        }
        /// <summary>El cuadro de «Guardar como» que ha abierto la ventana de la sala: escribe la ruta letra a letra, como una persona, y acepta.</summary>
        static string Guardar(string ruta)
        {
            List<Proc> foto = Foto.Tomar(); string yo = System.Reflection.Assembly.GetExecutingAssembly().Location, r = "no está";
            Nativo.EnumWindows(delegate(IntPtr h, IntPtr nada)
            {
                if (Mirilla.Clase(h) != "#32770" || !Nativo.IsWindowVisible(h)) return true;
                int pid; Nativo.GetWindowThreadProcessId(h, out pid);
                // El cuadro no lo saca el navegador, sino un ayudante suyo: se sube por la familia hasta dar con esta prueba.
                Proc de = foto.Find(delegate(Proc x) { return x.Pid == pid; });
                for (int i = 0; i < 4 && de != null && !yo.Equals(de.Ruta, StringComparison.OrdinalIgnoreCase); i++) { Proc hijo = de; de = foto.Find(delegate(Proc x) { return x.Pid == hijo.Padre && x.Creado <= hijo.Creado; }); }
                if (de == null || !yo.Equals(de.Ruta, StringComparison.OrdinalIgnoreCase)) return true;
                IntPtr caja = Mirilla.Dentro(h).Find(delegate(IntPtr c) { return Mirilla.Clase(c) == "Edit"; });          // la unica que se ve: el nombre
                if (caja == IntPtr.Zero) return true;
                // Recien abierto, puede no hacer caso aun o poner encima el nombre que propone el: se insiste hasta que se cierra.
                r = "no se cierra";
                for (int i = 0; i < 10 && r != "escrito"; i++)
                {
                    if (Mirilla.Texto(caja) != ruta) Mirilla.Escribe(caja, ruta);
                    Thread.Sleep(300);
                    if (Mirilla.Texto(caja) == ruta) Nativo.PostMessage(h, 0x111, new IntPtr(1), IntPtr.Zero);
                    Thread.Sleep(500);
                    if (!Nativo.IsWindowVisible(h)) r = "escrito";
                }
                return false;
            }, IntPtr.Zero);
            return r;
        }
        /// <summary>El icono junto al reloj: lo que dice y su menu; o pulsa una de sus opciones.</summary>
        static string ElIcono(string pulsa)
        {
            System.Windows.Forms.NotifyIcon n = (System.Windows.Forms.NotifyIcon)typeof(Ventana).GetField("bandeja", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(laVentana);
            string r = n.Text;
            foreach (System.Windows.Forms.ToolStripItem i in n.ContextMenuStrip.Items)
            {
                if (!i.Available || i is System.Windows.Forms.ToolStripSeparator) continue;
                r += " | " + i.Text;
                if (i.Text == pulsa) { i.PerformClick(); return "pulsado"; }
            }
            return pulsa == null ? r : "NO ESTA";
        }
        static Ventana laVentana;
        /// <summary>La ventana del programa, fuera de la pantalla: se maneja y se fotografia sin molestar.</summary>
        static void AbrirVentana()
        {
            using (ManualResetEvent lista = new ManualResetEvent(false))
            {
                Thread h = new Thread(delegate()
                {
                    System.Windows.Forms.Application.EnableVisualStyles();
                    laVentana = new Ventana(new Vigilante());
                    laVentana.StartPosition = System.Windows.Forms.FormStartPosition.Manual; laVentana.Location = new System.Drawing.Point(-4000, 0); laVentana.ShowInTaskbar = false;
                    laVentana.Shown += delegate { lista.Set(); };
                    System.Windows.Forms.Application.Run(laVentana);
                });
                h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
                lista.WaitOne(20000);
            }
        }
        static void Recorrer(System.Windows.Forms.Control c, Action<System.Windows.Forms.Control> a) { foreach (System.Windows.Forms.Control x in c.Controls) if (x.Visible) { a(x); Recorrer(x, a); } }
        static string EnLaVentana(string[] o)
        {
            string r = "";
            if (o[0] == "textos") Recorrer(laVentana, delegate(System.Windows.Forms.Control c) { if (c.Text != "") r += c.Text + (c.Enabled ? "" : " [apagado]") + " | "; });
            else if (o[0] == "foto")
            {
                using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(laVentana.Width, laVentana.Height)) { laVentana.DrawToBitmap(b, new System.Drawing.Rectangle(System.Drawing.Point.Empty, b.Size)); b.Save(o[1]); }
            }
            else
            {
                System.Windows.Forms.Control q = null;
                Recorrer(laVentana, delegate(System.Windows.Forms.Control c) { if (q == null && (o[0] == "escribe" ? c.AccessibleName == o[1] && c is System.Windows.Forms.TextBox : c.Text == o[1] && !(c is System.Windows.Forms.Label && !(c is System.Windows.Forms.LinkLabel)))) q = c; });
                if (q == null) return "NO ESTA";
                if (!q.Enabled) return "APAGADO";
                if (o[0] == "escribe") q.Text = o.Length > 2 ? o[2] : "";
                else if (q is System.Windows.Forms.LinkLabel) typeof(System.Windows.Forms.LinkLabel).GetMethod("OnLinkClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(q, new object[] { new System.Windows.Forms.LinkLabelLinkClickedEventArgs(((System.Windows.Forms.LinkLabel)q).Links[0]) });
                else ((System.Windows.Forms.Button)q).PerformClick();
            }
            return r;
        }
        static HashSet<string> LosQueSuenan { get { return (HashSet<string>)typeof(Sala).GetField("suenan", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); } }
        static int Suenan() { return LosQueSuenan.Count; }
        /// <summary>A donde pregunta por las canciones, y a donde no hay manera de que pregunte.</summary>
        static string Direcciones()
        {
            string id = "3AhXZa8sUQht0UEdBJgpGc", mal = "";
            string[][] si =
            {
                new string[] { "ytm/search", "https://music.youtube.com/youtubei/v1/search?prettyPrint=false" }, new string[] { "ytm/browse", "https://music.youtube.com/youtubei/v1/browse?prettyPrint=false" },
                new string[] { "yt/search", "https://www.youtube.com/youtubei/v1/search?prettyPrint=false" }, new string[] { "oe/T_FkEw27XJ0", "https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3DT_FkEw27XJ0" },
                new string[] { "sp/playlist/" + id, "https://open.spotify.com/embed/playlist/" + id }, new string[] { "spl/hRkBrwub9xb", "https://spotify.link/hRkBrwub9xb" }
            };
            foreach (string[] x in si) if (Recado.Direccion(x[0]) != x[1]) mal += x[0] + " ";
            foreach (string x in new string[] { "", "ytm/", "ytm/player", "ytm/search/../player", "yt/next", "yt/search\n", "oe/corto", "oe/T_FkEw27XJ0&x=1", "sp/user/" + id, "sp/track/" + id + "/x", "sp/track/../" + id, "spl/a.b/c", "spl/", "https://malo.example/", "file:///C:/Windows/win.ini" }) if (Recado.Direccion(x) != null) mal += "«" + x + "» ";
            return mal;
        }
        static bool ProtegeYo(string ruta) { LosQueSuenan.Add(ruta); bool r = Sala.PoneMusica(ruta.ToUpperInvariant()); LosQueSuenan.Clear(); return r && !Sala.PoneMusica(ruta); }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte tecla, byte codigo, uint como, UIntPtr extra);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr ventana, int id, uint con, uint tecla);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr ventana, int id);
        /// <summary>Si nadie tiene cogida esa tecla con Ctrl, Alt y Mayus. La suelta enseguida.</summary>
        static bool Libre(uint tecla) { bool si = RegisterHotKey(IntPtr.Zero, 77, 7, tecla); if (si) UnregisterHotKey(IntPtr.Zero, 77); return si; }

        static int Main(string[] a)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string modo = a.Length > 0 ? a[0] : "reglas";
            if (modo == Sala.ORDEN) return LaVentana(a[1]);             // la ventana de la sala, como la abre el programa
            if (modo == "completa") return Completa.Correr(a.Length > 1 ? a[1] : "");
            if (modo == "reglas")
            {
                DateTime t = DateTime.UtcNow;
                Inventario.Leer();
                List<Proc> f = Foto.Tomar();
                Console.WriteLine(f.Count + " procesos en " + (DateTime.UtcNow - t).TotalMilliseconds.ToString("0.0") + " ms; admin=" + Datos.EsAdmin + " datos=" + Datos.Carpeta);
                foreach (App x in App.Lista(f)) Console.WriteLine("{0,-9} {1,-34} {2,5} MB {3} {4} | {5}", x.Trato, x.Nombre, x.Memoria >> 20, x.ConVentana ? "VENTANA" : "       ", Reglas.Tipo(x.Nombre), x.Titulo);
            }
            else if (modo == "graficos") return Graficos2(a.Length > 1 ? a[1] : Path.Combine(Datos.Carpeta, "juegos")) + Graficos3(a.Length > 1 ? a[1] : Path.Combine(Datos.Carpeta, "juegos"));
            else if (modo == "motor") return Motor.Correr(a.Length > 1 ? a[1] : "");
            else if (modo == "revision") return Revision.Probar();
            else if (modo == "actualizar") return Actualizar.Probar();
            else if (modo == "encendido") return Encendido.Probar();           // que se abra solo, sin ventana, y siga abierto
            else if (modo == "ensena") return Encendido.Ensena();
            else if (modo == "programa") return Encendido.Programa(a);         // el programa entero, como lo abre Windows
            else if (modo == "paginas") return Paginas.Correr(a);              // la ventana entera, pagina por pagina
            else if (modo == "dedo") return Dedos.Probar();                    // la mano gira, y lo demas no se mueve
            else if (modo == "muestra") return Escaparate.Correr(a);           // fotos de las piezas dibujadas
            else if (modo == "sala") return SalaLocal(false);
            else if (modo == "sonido")                                  // quien suena, y como llega el sonido de uno
            {
                List<Proc> l = Sonido.Suenan(0);
                Console.WriteLine("suenan: " + string.Join(", ", l.ConvertAll(delegate(Proc p) { return p.Nombre + " (" + p.Pid + ")"; }).ToArray()));
                if (a.Length < 2) return 0;
                int trozos = 0; long n = 0; double e = 0, x = 0, y = 0;
                string mal = Sonido.Captar(int.Parse(a[1]), delegate(byte[] b)
                {
                    trozos++;
                    for (int i = 0; i + 3 < b.Length; i += 4) { double v = BitConverter.ToInt16(b, i) / 32768.0, w = 2 * Math.PI * 1000 * n++ / 48000; e += v * v; x += v * Math.Cos(w); y += v * Math.Sin(w); }
                });
                if (mal != null) { Console.WriteLine(mal); return 1; }
                Thread.Sleep(2500); Sonido.Callar(); Thread.Sleep(300);
                Console.WriteLine("llegan " + trozos + " trozos, " + (n / 48000.0).ToString("0.00") + " s; volumen " + (10 * Math.Log10(e / Math.Max(1, n) + 1e-12)).ToString("0") + " dB, de ellos en 1000 Hz " + (20 * Math.Log10(2 * Math.Sqrt(x * x + y * y) / Math.Max(1, n) / Math.Sqrt(2) + 1e-9)).ToString("0") + " dB");
            }
            else if (modo == "estira") Console.WriteLine(Cuenta.Estirar(a[1], a[2]));
            else if (modo == "sala-viva") return SalaViva(a[1], a[2]);         // para sala/pruebas/entero.mjs
            else if (modo == "cuentas") return Cuentas(a.Length > 1 ? a[1] : Path.Combine(Datos.Carpeta, "juegos"));
            else if (modo == "tubo") using (Tubo t = new Tubo(new Uri(a[1])))           // lo primero que dice el servidor. A una sala que no existe se le contesta sin despertar a nadie
            {
                byte[] b = new byte[1 << 16]; bool texto; int n = t.Recibir(b, out texto);
                Console.WriteLine(n < 0 ? "cerrado" : texto ? System.Text.Encoding.UTF8.GetString(b, 0, n) : n + " bytes");
            }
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
            else if (modo == "balance") { Console.WriteLine(Balance.Prueba()); Console.WriteLine(Balance.Semana()); Console.WriteLine("toca sin tocar nada: " + Balance.TocaControl()); }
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
