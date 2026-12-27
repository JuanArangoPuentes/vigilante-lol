using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace VigilanteLoL
{
    /// <summary>
    /// La revision del equipo y la comparacion de FPS, con datos inventados: que se decide y que se dice. No depende del PC
    /// donde corre ni cambia nada de Windows, y deja los ajustes y las partidas como estaban.
    /// </summary>
    static class Revision
    {
        static int mal;
        static void Ver(string q, bool ok) { Console.WriteLine((ok ? "  ok     " : "  FALLO  ") + q); if (!ok) mal++; }
        static readonly CultureInfo num = CultureInfo.InvariantCulture;
        static string Raiz { get { return Path.Combine(Datos.Carpeta, "revision"); } }

        /// <summary>Los ajustes que cambian estas pruebas, y lo que vale cada uno si nadie lo ha puesto.</summary>
        static readonly string[,] ajustes = { { "juego", Juegos.LOL }, { "comparar", "1" }, { "energía", "1" }, { "bajar", "1" }, { "gráficos", "0" }, { "gráficos de la persona", "0" }, { "ultima_causa", "" }, { "ultima_salidas", "" } };

        public static int Probar()
        {
            mal = 0;
            string f = Path.Combine(Datos.Carpeta, "partidas.txt"), guardado = File.Exists(f) ? File.ReadAllText(f) : null;
            string[] eran = new string[ajustes.GetLength(0)];
            for (int i = 0; i < eran.Length; i++) { eran[i] = Datos.Texto(ajustes[i, 0], ajustes[i, 1]); Datos.Poner(ajustes[i, 0], ajustes[i, 1]); }
            FieldInfo lol = Campo(typeof(Lol), "carpeta"), valorant = Campo(typeof(Juegos), "valorant");
            object deLol = lol.GetValue(null), deValorant = valorant.GetValue(null);
            try
            {
                string falso = Path.Combine(Raiz, "LolFalso"), otro = Path.Combine(Raiz, "ValorantFalso");
                Directory.CreateDirectory(Path.Combine(falso, "Game")); Directory.CreateDirectory(Path.Combine(falso, "Config")); Directory.CreateDirectory(otro);
                lol.SetValue(null, falso); valorant.SetValue(null, otro);
                File.WriteAllText(f, "");
                Sorteo();
                Comparar();
                Mapas(falso);
                Apagados();
                Vanguard();
                Causa(falso, f);
                Historial();
                Grafica();
                Salidas(falso);
                Internet();
                OtroJuego(falso, f);
                UnaVez(falso);
                Energia();
                Textos();
                Codigo(falso);
            }
            catch (Exception e) { Console.WriteLine(e); Ver("la revision no falla", false); }
            finally
            {
                lol.SetValue(null, deLol); valorant.SetValue(null, deValorant);
                for (int i = 0; i < eran.Length; i++) Datos.Poner(ajustes[i, 0], eran[i]);
                if (guardado == null) File.Delete(f); else File.WriteAllText(f, guardado);
                if (Directory.Exists(Raiz)) Directory.Delete(Raiz, true);
            }
            return mal;
        }

        static FieldInfo Campo(Type t, string nombre) { return t.GetField(nombre, BindingFlags.NonPublic | BindingFlags.Static); }

        /// <summary>Lo encontrado que lleva eso en el titulo, o null.</summary>
        static Hallazgo Con(Diagnostico d, string titulo) { return d.Lista.Find(delegate(Hallazgo h) { return h.Titulo.Contains(titulo); }); }
        static string Todo(Diagnostico d)
        {
            return string.Join("\n", d.Lista.ConvertAll(delegate(Hallazgo h) { return h.Titulo + "\n" + h.Texto + "\n" + h.Boton; }).ToArray());
        }
        static bool Dice(string t, params string[] trozos) { return Array.TrueForAll(trozos, delegate(string x) { return t.Contains(x); }); }

        // ------------------------------------------------------------------------------------------- comparacion
        /// <summary>Los FPS medios de 32 partidas de LoL jugadas todas igual en un mismo PC. No hay entre ellas mas diferencia que el mapa y la suerte.</summary>
        static readonly string[] monton = { "Bilgewater 62 60 62 63 50 55 50 59 51 50", "Default 64 65 59 71 65 61 51 66 70 66 53", "Bloom 54 53 57 51 51 54 45", "Milkshake_SRS 63 64 66 62" };

        static Jugada Una(string mapa, double fps, string modo)
        {
            Jugada j = new Jugada();
            j.Mapa = mapa; j.Fps = fps; j.Modo = modo; j.Fecha = DateTime.Now;
            return j;
        }
        static void Varias(List<Jugada> l, string mapa, string modo, params double[] fps) { foreach (double x in fps) l.Add(Una(mapa, x, modo)); }

        static List<Jugada> Monton()
        {
            List<Jugada> l = new List<Jugada>();
            foreach (string t in monton) { string[] c = t.Split(' '); for (int i = 1; i < c.Length; i++) l.Add(Una(c[0], Lol.Num(c[i]), "")); }
            return l;
        }

        /// <summary>Saca del monton unas con el programa y otras sin el. Lo unico que cambia entre las dos clases es lo que se le sume a las primeras.</summary>
        static List<Jugada> Sacar(Random azar, int con, int sin, double suma)
        {
            List<Jugada> quedan = Monton(), l = new List<Jugada>();
            for (int i = 0; i < con + sin; i++)
            {
                int k = azar.Next(quedan.Count);
                l.Add(Una(quedan[k].Mapa, quedan[k].Fps + (i < con ? suma : 0), i < con ? "con" : "sin"));
                quedan.RemoveAt(k);
            }
            return l;
        }

        /// <summary>La cuenta que se hacia antes: dos errores, el de cada clase por su lado y sin mirar el mapa. Si anunciaria una diferencia.</summary>
        static bool Antes(List<Jugada> l)
        {
            double[] media = new double[2], error = new double[2];
            for (int i = 0; i < 2; i++)
            {
                List<Jugada> x = l.FindAll(delegate(Jugada j) { return j.Modo == (i == 0 ? "con" : "sin"); });
                if (x.Count < 3) return false;
                foreach (Jugada j in x) media[i] += j.Fps / x.Count;
                foreach (Jugada j in x) error[i] += (j.Fps - media[i]) * (j.Fps - media[i]) / x.Count / (x.Count - 1);
            }
            return Math.Abs(media[0] - media[1]) >= Math.Max(1, 2 * Math.Sqrt(error[0] + error[1]));
        }

        /// <summary>Los FPS que se dicen de diferencia, o cero si no se anuncia ninguna.</summary>
        static int Anuncia(string frase) { Match m = Regex.Match(frase, @": ([+-]\d+) FPS\.$"); return m.Success ? int.Parse(m.Groups[1].Value, num) : 0; }

        static void Sorteo()
        {
            Console.WriteLine("         -- comparar con y sin el programa: partidas al azar, sin ninguna diferencia de verdad");
            const int VECES = 10000;
            foreach (int[] c in new int[][] { new int[] { 3, 3 }, new int[] { 9, 3 }, new int[] { 15, 3 }, new int[] { 15, 5 } })
            {
                Random azar = new Random(1);
                double antes = 0, ahora = 0;
                for (int i = 0; i < VECES; i++)
                {
                    List<Jugada> l = Sacar(azar, c[0], c[1], 0);
                    if (Antes(l)) antes++;
                    if (Anuncia(Balance.Prueba(l)) != 0) ahora++;
                }
                antes *= 100.0 / VECES; ahora *= 100.0 / VECES;
                Ver("con " + c[0] + " y " + c[1] + " partidas, anuncia una diferencia falsa el " + ahora.ToString("0.0", num) + " % de las veces (antes, el " + antes.ToString("0.0", num) + " %)", ahora < 3 && ahora < antes / 4);
            }

            // Como se juega de verdad: de una en una, dejando sin tocar la que toca y mirando el panel despues de cada una.
            int alguna = 0, era = 0;
            Random suerte = new Random(1);
            for (int i = 0; i < 1000; i++)
            {
                List<Jugada> todas = Sacar(suerte, 20, 0, 0), l = new List<Jugada>();
                bool a = false, b = false;
                foreach (Jugada j in todas)
                {
                    j.Modo = Balance.TocaControl(l) ? "sin" : "con";
                    l.Insert(0, j);
                    a |= Anuncia(Balance.Prueba(l)) != 0; b |= Antes(l);
                }
                if (a) alguna++;
                if (b) era++;
            }
            Ver("mirando tras cada una de 20 partidas, alguna vez sale una falsa en el " + (alguna / 10.0).ToString("0.0", num) + " % de los casos (antes, en el " + (era / 10.0).ToString("0.0", num) + " %)", alguna < 60 && alguna < era / 3);

            int ve = 0; double suma = 0;
            suerte = new Random(1);
            for (int i = 0; i < VECES; i++)
            {
                int d = Anuncia(Balance.Prueba(Sacar(suerte, 15, 5, 12)));
                if (d != 0) { ve++; suma += d; }
            }
            Ver("si de verdad se ganan 12 FPS, con 15 y 5 partidas lo ve el " + (ve * 100.0 / VECES).ToString("0", num) + " % de las veces, y dice " + (suma / Math.Max(1, ve)).ToString("0.0", num), ve > VECES * 0.7 && Math.Abs(suma / ve - 12) < 1.5);
        }

        static void Comparar()
        {
            List<Jugada> l = new List<Jugada>();
            Varias(l, "ligero", "con", 60, 61, 62, 60, 61, 62); Varias(l, "pesado", "con", 50);
            Varias(l, "ligero", "sin", 61); Varias(l, "pesado", "sin", 49, 50, 51, 50, 50);
            Ver("jugar mas en el mapa ligero no parece un logro del programa", Antes(l) && Balance.Prueba(l).EndsWith("sin diferencia clara."));

            l.Clear();
            Varias(l, "uno", "con", 60, 61, 62); Varias(l, "otro", "sin", 50, 51, 52);
            string p = Balance.Prueba(l);
            Ver("con mapas que no coinciden no compara, y dice que falta", Anuncia(p) == 0 && Dice(p, "en los mismos mapas", "0 de 3 partidas con él y 0 de 3 sin él"));

            l.Clear();
            Varias(l, "uno", "con", 60, 61, 62); Varias(l, "otro", "con", 100, 100); Varias(l, "uno", "sin", 50, 51, 52);
            Comparacion c = Balance.Comparar(l);
            p = Balance.Prueba(l);
            Ver("un mapa que solo se jugo de una manera no entra en la cuenta", c.NumCon == 3 && c.NumSin == 3 && Math.Abs(c.Con - 61) < 0.01 && Math.Abs(c.Sin - 51) < 0.01 && Dice(p, "61 FPS (3 partidas)", "51 (3 partidas)", "+10 FPS."));

            l.Clear();
            Varias(l, "uno", "con", 70, 72); Varias(l, "otro", "con", 50, 52); Varias(l, "uno", "sin", 60, 62); Varias(l, "otro", "sin", 40, 42);
            c = Balance.Comparar(l);
            Ver("con dos mapas suma la diferencia de cada uno, y lo que varian entre ellos no la tapa", Math.Abs(c.Con - c.Sin - 10) < 0.01 && c.Error < 1.5 && Anuncia(Balance.Prueba(l)) == 10);

            l.Clear();
            Varias(l, "", "con", 60, 62, 64); Varias(l, "", "sin", 58, 59, 60);
            Ver("lo que con dos errores valia, con tres partidas ya no basta", Antes(l) && Balance.Prueba(l).EndsWith("sin diferencia clara."));

            l.Clear();
            foreach (string causa in new string[] { Historia.RELLENO, Historia.RELLENO, Historia.RELLENO, "el disco", "el disco" }) { Jugada j = Una("", 60, "con"); j.Causa = causa; l.Add(j); }
            p = Balance.Semana(l, DateTime.Now);
            Ver("la frase de relleno no sale como la causa de la semana", Dice(p, "5 partidas", "Lo que más frenó el juego: el disco.") && !p.Contains(Historia.RELLENO));
            l.RemoveRange(1, 4);
            Ver("una sola partida se dice en singular", Balance.Semana(l, DateTime.Now) == "Esta semana, 60 FPS de media en 1 partida.");
        }

        // ------------------------------------------------------------------------------------------- registros de LoL
        /// <summary>El registro que deja LoL de una partida normal de 25 minutos. Los nombres de los jugadores salen en el de verdad, y en este.</summary>
        static void Registro(string lol, DateTime cuando, double fps, string mapa)
        {
            string d = Path.Combine(lol, @"Logs\GameLogs\" + cuando.ToString("yyyy-MM-ddTHH-mm-ss", num)), g = Path.Combine(d, "x_r3dlog.txt");
            Directory.CreateDirectory(d);
            string t = "000001.000| ALWAYS|   R3D| InitDevice(XRes = 1280, YRes = 720)\r\n000002.000| ALWAYS| Loading Started\r\n000008.000| ALWAYS| Loading Ended\r\n"
                + (mapa == "" ? "" : "000006.403| ALWAYS| GameStartInfo GPP match Id = 1, mapskin = " + mapa + "\r\n");
            for (int k = 0; k < 10; k++) t += "000006.512| ALWAYS|  ROST| CONNECTION READY | Team" + (k < 5 ? "Order " : "Chaos ") + k % 5 + ") 'JugadorInventado' - Champion(Lux)\r\n";
            File.WriteAllText(g, t + "001500.000| ALWAYS|   FPS| Average FPS:           " + fps.ToString("0.00", num) + "\r\n");
            File.SetCreationTime(g, cuando);
        }

        static void Mapas(string lol)
        {
            Console.WriteLine("         -- los registros de LoL");
            Registro(lol, DateTime.Now.AddHours(-3), 60, "Bilgewater"); Registro(lol, DateTime.Now.AddHours(-1), 58, "");
            List<Partida> l = Lol.Historial(5);
            List<Jugada> j = Balance.Jugadas();
            Ver("lee en que mapa se jugo, y si no lo pone, no se lo inventa", l.Count == 2 && l[0].Mapa == "" && l[1].Mapa == "Bilgewater" && j.Count == 2 && j[1].Mapa == "Bilgewater");
        }

        // ------------------------------------------------------------------------------------------- apagados y Vanguard
        static KeyValuePair<DateTime, string> Suceso(DateTime t, string datos)
        {
            return new KeyValuePair<DateTime, string>(t, "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Computer>EQUIPO-INVENTADO</Computer></System><EventData>" + datos + "</EventData></Event>");
        }
        /// <summary>Un arranque sin apagado bueno, como lo apunta Windows.</summary>
        static KeyValuePair<DateTime, string> Corte(int minutos, int estado, bool espera, int azul)
        {
            return Suceso(new DateTime(2026, 1, 10, 12, 0, 0).AddMinutes(-minutos), "<Data Name='BugcheckCode'>" + azul + "</Data><Data Name='BugcheckParameter1'>0x0</Data><Data Name='SleepInProgress'>" + estado
                + "</Data><Data Name='PowerButtonTimestamp'>0</Data><Data Name='ConnectedStandbyInProgress'>" + (espera ? "true" : "false") + "</Data>");
        }
        static Diagnostico Cortado(params KeyValuePair<DateTime, string>[] l)
        {
            Diagnostico d = new Diagnostico(null);
            d.Apagados(new List<KeyValuePair<DateTime, string>>(l));
            return d;
        }

        static void Apagados()
        {
            Console.WriteLine("         -- apagados a medias");
            List<KeyValuePair<DateTime, string>> siete = new List<KeyValuePair<DateTime, string>>();
            for (int i = 0; i < 7; i++) siete.Add(Corte(i * 60, 6, false, 0));
            Diagnostico d = Cortado(siete.ToArray());
            Hallazgo h = Con(d, "no terminó de apagarse bien 7 veces en 2 semanas");
            Ver("lo que falla al apagar no se cuenta como dormido ni como encendido", d.Lista.Count == 1 && h != null && h.Nivel == Nivel.Grave);
            string t = h == null ? "" : h.Texto;
            Ver("y dice como quitar el inicio rapido, que hacer mientras, y la BIOS y el chipset por si vuelve", Dice(t, "Activar inicio rápido", "botones de inicio/apagado", "Reiniciar", "Mayús", "la BIOS", "chipset"));
            Ver("no manda apagar sin mas ni quitar la suspension", !Regex.IsMatch(t, "Apagar(?!: así Windows se cierra del todo)") && !t.Contains("Nunca"));

            bool todos = true;
            foreach (int estado in new int[] { 2, 3, 4, 5 }) todos &= Con(Cortado(Corte(0, estado, false, 0)), "mientras dormía 1 vez en 2 semanas") != null;
            Ver("dormido o hibernando sigue siendo «mientras dormía»", todos);
            d = Cortado(Corte(0, 0, true, 0));
            Ver("y un portatil que duerme con la red en marcha, tambien", d.Lista.Count == 1 && Con(d, "mientras dormía") != null);
            Ver("encendido, una vez no se dice y dos si", Cortado(Corte(0, 0, false, 0)).Lista.Count == 0 && Cortado(Corte(0, 1, false, 0)).Lista.Count == 0 && Con(Cortado(Corte(0, 0, false, 0), Corte(9, 0, false, 0)), "encendido 2 veces en 2 semanas") != null);

            siete.Clear();
            for (int i = 0; i < 3; i++) siete.Add(Corte(i * 60, 6, false, 0));
            siete.Add(Corte(500, 4, false, 0)); siete.Add(Corte(501, 0, false, 0x9f)); siete.Add(Corte(502, 0, false, 0)); siete.Add(Corte(502, 0, false, 0));
            int[] n = Diagnostico.Cortes(siete);
            Ver("cada uno va a un solo sitio, y dos en el mismo minuto son el mismo", n[0] == 3 && n[1] == 1 && n[2] == 2 && n[3] == 1);
            d = Cortado(siete.ToArray());
            Ver("con pantallazo azul se dice eso y no lo de encendido", d.Lista.Count == 3 && Con(d, "pantallazo azul 1 vez") != null && Con(d, "de golpe encendido") == null);
        }

        static void Vanguard()
        {
            Console.WriteLine("         -- Vanguard");
            DateTime juega = new DateTime(2026, 1, 10, 13, 45, 0);
            Func<DateTime, int[], Diagnostico> con = delegate(DateTime partida, int[] minutos)
            {
                List<KeyValuePair<DateTime, string>> l = new List<KeyValuePair<DateTime, string>>();
                foreach (int m in minutos) l.Add(Suceso(juega.AddMinutes(m), "<Data Name='param1'>30000</Data><Data Name='param2'>vgc</Data>"));
                Diagnostico d = new Diagnostico(null);
                d.Vanguard(l, partida);
                return d;
            };
            Ver("un fallo de antes de la ultima partida no cuenta: despues se jugo", con(juega, new int[] { -66 }).Lista.Count == 0);
            Ver("uno durante la partida o despues, si", Con(con(juega, new int[] { 5 }), "Vanguard falló 1 vez en 2 días") != null && Con(con(juega, new int[] { 5, 5, 90 }), "Vanguard falló 2 veces en 2 días") != null);
            Ver("con los dos, solo cuentan los de despues, y lo dice", Con(con(juega, new int[] { -66, 90 }), "Vanguard falló 1 vez desde la última partida de League of Legends") != null);
            Ver("sin ninguna partida guardada cuentan todos", Con(con(DateTime.MinValue, new int[] { -66, 90 }), "Vanguard falló 2 veces en 2 días") != null);
        }

        // ------------------------------------------------------------------------------------------- historial
        static List<Partida> Partidas(int cuantas, double fps, double carga)
        {
            List<Partida> l = new List<Partida>();
            for (int i = 0; i < cuantas; i++) { Partida p = new Partida(); p.Fecha = DateTime.Now.AddDays(-i); p.Fps = fps; p.Carga = carga; p.Arranque = 8; p.Grafica = "Intel(R) UHD Graphics 620"; l.Add(p); }
            return l;
        }
        static Diagnostico Mirado(List<Partida> h, string freno) { Diagnostico d = new Diagnostico(null); d.Historial(h, freno); return d; }

        static void Causa(string lol, string f)
        {
            Console.WriteLine("         -- que freno la ultima partida");
            DateTime ultima = DateTime.Now.AddMinutes(-40);
            Registro(lol, ultima, 50, "");
            string serie = string.Join(" ", new List<string>(new string[90]).ConvertAll(delegate(string x) { return "50"; }).ToArray());
            Func<DateTime, string, string> linea = delegate(DateTime t, string causa) { return t.ToString("yyyy-MM-dd HH:mm", num) + "\tlol\t50.0\t30\t4\t" + causa + "\t" + serie + "\tcon\r\n"; };
            Func<Diagnostico> mirar = delegate { Diagnostico d = new Diagnostico(null); d.Historial(Lol.Historial(20)); return d; };
            Datos.Poner("ultima_causa", "el portátil está con batería");

            File.WriteAllText(f, linea(ultima.AddMinutes(-1), "la tarjeta gráfica está al límite"));
            Ver("la causa es la que se apunto de esa partida, y la frase se entiende", Con(mirar(), "Lo que más frenó LoL en la última partida: la tarjeta gráfica está al límite") != null);
            File.WriteAllText(f, linea(ultima.AddDays(-1), "el disco"));
            Ver("si el programa no vio la ultima, no se le pone la de otra", Con(mirar(), "Lo que más frenó") == null);
            File.WriteAllText(f, linea(ultima.AddMinutes(-1), Historia.RELLENO));
            Ver("si no se supo la causa, no se dice ninguna", Con(mirar(), "Lo que más frenó") == null && !Todo(mirar()).Contains(Historia.RELLENO));
            List<string[]> mias = Historia.Partidas();
            DateTime t0 = Historia.Fecha(mias[0][0]);
            Ver("el margen es el de la comparacion: de un minuto antes a tres despues", Historia.De(mias, t0.AddSeconds(-50)) != null && Historia.De(mias, t0.AddMinutes(2.9)) != null && Historia.De(mias, t0.AddMinutes(-1.1)) == null && Historia.De(mias, t0.AddMinutes(3.1)) == null);
        }

        static void Historial()
        {
            Console.WriteLine("         -- las ultimas partidas");
            string t = Todo(Mirado(Partidas(20, 58, 6), ""));
            Ver("no llama pantalla de carga a lo que tarda este PC", Dice(t, "Media de tus últimas 20 partidas: 58 FPS.", "Tu PC tarda 6 s en cargar la partida; el resto de la espera es por los demás jugadores."));
            Ver("con una sola partida lo dice en singular", Todo(Mirado(Partidas(1, 58, 6), "")).Contains("Media de tu última partida: 58 FPS."));
            Ver("si no se sabe lo que tarda, no se dice", !Todo(Mirado(Partidas(3, 58, 0), "")).Contains("Tu PC tarda"));
            Ver("el aviso de carga lenta salta cuando saltaba", Con(Mirado(Partidas(3, 58, 37), ""), "tarda mucho en cargar") == null && Con(Mirado(Partidas(3, 58, 38), ""), "tarda mucho en cargar (46 s)") != null);
            Ver("con 60 FPS o mas no se busca culpable", Con(Mirado(Partidas(3, 60, 6), "el disco"), "Lo que más frenó") == null && Con(Mirado(Partidas(3, 59, 6), "el disco"), "Lo que más frenó") != null);
            Ver("sin partidas lo dice, y sin hablar en primera persona", Todo(Mirado(new List<Partida>(), "")).Contains("así se conocerán los FPS reales"));
        }

        // ------------------------------------------------------------------------------------------- grafica
        static Diagnostico.Video Tarjeta(string nombre, double ancho, DateTime fecha)
        {
            Diagnostico.Video v = new Diagnostico.Video();
            v.Nombre = nombre; v.Ancho = ancho; v.Alto = ancho * 9 / 16; v.Fecha = fecha; v.Id = @"PCI\VEN_0000&DEV_0000"; v.Version = "1.0"; v.Hz = "60";
            return v;
        }
        static List<Diagnostico.Video> Tarjetas(params Diagnostico.Video[] l) { return new List<Diagnostico.Video>(l); }

        static void Grafica()
        {
            Console.WriteLine("         -- la tarjeta grafica");
            const string UHD = "Intel(R) UHD Graphics 620", BASICO = "Adaptador de pantalla básico de Microsoft";
            DateTime nuevo = DateTime.Now.AddDays(-90), viejo = DateTime.Now.AddDays(-600), de2006 = new DateTime(2006, 6, 21);
            List<Diagnostico.Video> solo = Tarjetas(Tarjeta(UHD, 1920, nuevo));
            Func<string, bool, Hallazgo> mirar = delegate(string freno, bool deMesa)
            {
                Diagnostico x = Mirado(Partidas(3, 48, 6), freno);
                x.Grafica(solo, UHD, deMesa);
                return Con(x, "usa la gráfica integrada");
            };
            Datos.Poner("gráficos", 0);
            Hallazgo h = mirar("", false);
            Ver("con los graficos sin bajar, aconseja bajarlos", h.Detalle.Contains("lo que más FPS da es bajar los gráficos") && h.Boton == "Gráficos en modo rápido" && h.Solo);
            Datos.Poner("gráficos de la persona", true);
            h = mirar("", false);
            Ver("si la persona los devolvio a como estaban, lo dice con su boton y no los toca solo", h.Boton == "Gráficos en modo rápido" && !h.Solo);
            Datos.Poner("gráficos de la persona", false);
            foreach (int nivel in new int[] { 1, 2 })
            {
                Datos.Poner("gráficos", nivel);
                h = mirar("", true);
                Ver("ya bajados (nivel " + nivel + "), dice que lo que limita es el procesador y no manda bajarlos", Dice(h.Detalle, "ya están bajados", "lo que limita ahora es el procesador") && !Regex.IsMatch(h.Detalle, "es bajar|tarjeta") && h.Boton == null && !h.Solo);
                h = mirar("la tarjeta gráfica está al límite", true);
                Ver("si se midio que era la grafica, no le echa la culpa al procesador", Dice(h.Detalle, "ya están bajados", "la gráfica estuvo al límite", "se le puede poner una tarjeta gráfica") && !h.Detalle.Contains("procesador"));
            }
            Datos.Poner("gráficos", 0);

            Diagnostico d = new Diagnostico(null);
            d.Grafica(Tarjetas(Tarjeta(BASICO, 1024, de2006)), "", false);
            Ver("sin controlador dice que falta, no que es viejo", d.Lista.Count == 1 && Con(d, "Falta el controlador") != null && !Todo(d).Contains("página oficial"));
            d = new Diagnostico(null);
            d.Grafica(Tarjetas(Tarjeta("NVIDIA GeForce GTX 1650", 0, nuevo), Tarjeta(BASICO, 1920, de2006)), "", true);
            Ver("y sigue viendo que el cable esta en la placa", d.Lista.Count == 2 && Con(d, "El cable de la pantalla") != null);
            bool cuadra = true;
            foreach (string[] c in new string[][] { new string[] { "NVIDIA GeForce GTX 1650", "NVIDIA" }, new string[] { "AMD Radeon RX 580", "AMD" }, new string[] { "Radeon RX 580 Series", "AMD" }, new string[] { UHD, "Intel" } })
            {
                d = new Diagnostico(null);
                d.Grafica(Tarjetas(Tarjeta(c[0], 1920, viejo)), "", false);
                h = Con(d, "Controlador de video viejo");
                cuadra &= h != null && h.Pasos[0].EndsWith("la página oficial de " + c[1] + ".");
            }
            Ver("uno viejo de verdad se dice, con la pagina de su marca", cuadra);
            d = new Diagnostico(null);
            d.Grafica(Tarjetas(Tarjeta("NVIDIA GeForce GTX 1650", 1920, nuevo), Tarjeta(UHD, 0, nuevo)), UHD, false);
            string t = Todo(d);
            Ver("cuando LoL usa la que no es, sin faltas ni expresiones de la calle", Dice(t, "la gráfica menos potente", "Con el botón", "esté en la tarjeta") && !Regex.IsMatch(t, "floja|boton|este en la"));
        }

        // ------------------------------------------------------------------------------------------- internet
        /// <summary>Quince intentos de lo mismo, de los que se pierden los primeros.</summary>
        static List<double> Ecos(double ms, int perdidos) { List<double> l = new List<double>(); for (int i = 0; i < 15; i++) l.Add(i < perdidos ? -1 : ms); return l; }
        static Diagnostico Red2(int alRouter, int fuera, bool mudo) { Diagnostico d = new Diagnostico(null); d.Internet(Red.Cuentas(Ecos(2, alRouter), Ecos(8, fuera)), 52, mudo); return d; }

        /// <summary>A pantalla completa, cada cambio de ventana para el juego: se dice solo si se hizo a menudo y LoL esta asi.</summary>
        static void Salidas(string lol)
        {
            Console.WriteLine("         -- salir del juego a otra ventana");
            string cfg = Path.Combine(lol, @"Config\game.cfg"), era = File.Exists(cfg) ? File.ReadAllText(cfg) : null;
            Func<string, string, Hallazgo> mirar = delegate(string veces, string modo) { File.WriteAllText(cfg, "[General]\r\nWindowMode=" + modo + "\r\n"); Datos.Poner("ultima_salidas", veces); Diagnostico d = new Diagnostico(null); d.OpcionesLol(); return Con(d, "se salió del juego"); };
            Hallazgo h = mirar("4", "0");
            Ver("a pantalla completa y con varias, se explica de donde salen los tirones y como evitarlos", h != null && h.Titulo.Contains("4 veces") && h.Nivel == Nivel.Aviso && h.Detalle.Contains("no son por falta de FPS") && h.Boton == null && h.Pasos != null && h.Pasos.Length == 3);
            Ver("con una sola, o sin bordes, no se dice", mirar("1", "0") == null && mirar("4", "2") == null && mirar("4", "1") == null);
            Ver("ni si el programa no vio ninguna partida", mirar("", "0") == null);
            if (era == null) File.Delete(cfg); else File.WriteAllText(cfg, era);
        }

        static void Internet()
        {
            Console.WriteLine("         -- internet");
            List<double> c = Ecos(3, 0), f = Ecos(9, 2);
            c[4] = 40; f[7] = 90;
            Ver("los tiempos salen como antes, y detras los perdidos", string.Join(" ", Array.ConvertAll(Red.Cuentas(c, f), delegate(double x) { return x.ToString(num); })) == "3 40 9 90 2 0 15"
                && string.Join(" ", Array.ConvertAll(Red.Cuentas(Ecos(0, 15), Ecos(0, 15)), delegate(double x) { return x.ToString(num); })) == "-1 -1 -1 -1 15 15 15");
            Ver("con dos de cada tres perdidos avisa, aunque los que llegan vayan rapido", Con(Red2(0, 10, false), "Se pierden 10 de cada 15 paquetes") != null && Con(Red2(0, 10, false), "responde bien") == null);
            Ver("a partir de tres, no de dos", Con(Red2(0, 3, false), "Se pierden 3 de cada 15") != null && Con(Red2(0, 2, false), "Internet responde bien") != null);
            Ver("dice donde se pierden solo si se sabe", Todo(Red2(0, 5, false)).Contains("Hasta tu router no se pierde ninguno") && Todo(Red2(6, 5, false)).Contains("Ya se pierden entre este equipo y tu router")
                && !Regex.IsMatch(Todo(Red2(15, 5, false)), "Ya se pierden|Hasta tu router") && !Regex.IsMatch(Todo(Red2(1, 5, false)), "Ya se pierden|Hasta tu router"));
            Ver("un router que no contesta nunca no es un aviso ni esta a 0 ms", Red2(15, 0, false).Lista.Count == 1 && Con(Red2(15, 0, false), "Internet responde bien").Detalle == "8 ms hasta fuera.");
            Ver("uno que contesta sale con sus milisegundos", Con(Red2(0, 0, false), "Internet responde bien").Detalle == "8 ms hasta fuera y 2 ms hasta tu router.");
            Ver("si no contesta nadie, avisa; y si la red solo bloquea la prueba, calla", Con(Red2(15, 15, false), "Internet no responde") != null && Red2(15, 15, true).Lista.Count == 0);
        }

        // ------------------------------------------------------------------------------------------- otros juegos
        static void OtroJuego(string lol, string f)
        {
            Console.WriteLine("         -- con otro juego elegido");
            Datos.Poner("juego", @"C:\no existe\Juego De Prueba");
            Ver("si no esta, dice cual es", Con(Mirado(new List<Partida>(), ""), "No aparece Juego De Prueba en este equipo") != null);
            Diagnostico d = new Diagnostico(null);
            d.Mecanico(0, "D:"); d.Mecanico(35, null); d.Mecanico(-1, null);
            string t = Todo(d);
            Ver("sus pasos para cambiar de disco no nombran LoL ni a Riot", Dice(t, "Cierra Juego De Prueba del todo", "Archivos instalados > Mover", "eligiendo D:") && !Regex.IsMatch(t, "LoL|League|Riot"));
            Ver("sin velocidad medida no dice que lee a 0", !Regex.IsMatch(t, "Lee a (0|-1) MB") && t.Contains("Lee a 35 MB/s; un SSD"));
            Datos.Poner("juego", Juegos.VALORANT);
            d = new Diagnostico(null);
            d.Mecanico(35, "D:"); d.Mecanico(35, null);
            t = Todo(d);
            Ver("los de Riot se mueven desde su cliente, con su nombre", Dice(t, "En VALORANT pulsa", "mueve VALORANT a ese disco", @"D:\Riot Games") && !Regex.IsMatch(t, "LoL|League|Steam"));

            File.WriteAllText(f, "");
            for (int i = 0; i < 4; i++) File.AppendAllText(f, DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd HH:mm", num) + "\tvalorant\t90.0\t60\t2\tel disco\t" + string.Join(" ", new List<string>(new string[90]).ConvertAll(delegate(string x) { return "90"; }).ToArray()) + "\tcon\r\n");
            d = new Diagnostico(null);
            d.Historial(new List<Partida>());
            Hallazgo h = Con(d, "Los FPS de VALORANT no se pueden medir");
            Ver("si no se mide, lo dice sin pedir mas partidas y sin que sea un problema", d.Lista.Count == 1 && h != null && h.Nivel == Nivel.Bien && h.Detalle.Contains("por respeto a su antitrampas") && !h.Detalle.Contains("Juega una partida"));
            Ver("ni compara, ni resume la semana, ni deja partidas sin tocar", Balance.Prueba() == "" && Balance.Semana() == "" && !Balance.TocaControl() && Balance.TocaControl(Balance.Jugadas()));
            Ver("en los que no son de Riot, lo que falta es el permiso", Diagnostico.PorQueNoSeMide(false).Contains("permiso de administrador") && !Diagnostico.PorQueNoSeMide(false).Contains("Riot"));
            string suya = Path.Combine(Raiz, "Uno Cualquiera");
            Directory.CreateDirectory(suya);
            Datos.Poner("juego", suya);
            d = Mirado(new List<Partida>(), "");
            Ver("y se dice solo cuando no se tiene (administrador: " + Datos.EsAdmin + ")", d.Lista.Count == 1 && (Datos.EsAdmin ? Con(d, "Todavía no hay partidas") != null : Con(d, "Los FPS de Uno Cualquiera no se pueden medir").Detalle.Contains("permiso de administrador")));
            Datos.Poner("juego", Juegos.LOL);
        }

        // ------------------------------------------------------------------------------------------- lo que se arregla solo
        /// <summary>Los apuntes de los tres cambios que se hacen solos.</summary>
        static List<string[]> Apuntes()
        {
            return Cambios.Lista(false).FindAll(delegate(string[] c) { return c[1] == "potatoModeEnabled" || c[1] == Diagnostico.CAPTURA + "|" + Diagnostico.GRABA || c[1] == Diagnostico.BARRA + "|" + Diagnostico.MODO; });
        }
        static void UnaVez(string lol)
        {
            Console.WriteLine("         -- lo que se arregla solo, solo la primera vez");
            List<string[]> eran = Apuntes();                        // los que hubiera de verdad se apartan y luego se devuelven
            Cambios.Quitar(false, eran);
            try { LaPrimera(lol); }
            finally
            {
                Cambios.Quitar(false, Apuntes());
                foreach (string[] c in eran) Cambios.Apuntar(false, c[0], c[1], c[2]);
            }
        }
        static void LaPrimera(string lol)
        {
            string y = Path.Combine(lol, @"Config\LCULocalPreferences.yaml");
            Action<bool> cliente = delegate(bool ligero) { File.WriteAllText(y, "lol-user-experience:\n    closeLeagueClientDuringGame: true\n    potatoModeEnabled: " + (ligero ? "true" : "false") + "\n"); };
            Func<Hallazgo> mirar = delegate { Diagnostico d = new Diagnostico(null); d.OpcionesLol(); return Con(d, "modo de bajos recursos"); };
            cliente(false);
            Hallazgo h = mirar();
            Ver("el modo de bajos recursos se activa solo la primera vez", h != null && h.Solo && h.Boton != null);
            Ver("y se apunta", Config.AplicarCliente(y, "potatoModeEnabled", true, true).StartsWith("Listo") && mirar() == null);
            cliente(false);                                         // la persona lo quita en el cliente
            h = mirar();
            Ver("si la persona lo quita, se dice con su boton y no se toca", h != null && !h.Solo && h.Boton != null && h.Arreglo != null && h.Detalle.Contains("volvió a quedar así"));

            Func<Diagnostico> barra = delegate { Diagnostico d = new Diagnostico(null); d.BarraDeJuegos(1, 0); return d; };
            Diagnostico a = barra();
            Ver("la grabacion y el modo de juego, igual", a.Lista.Count == 2 && a.Lista.TrueForAll(delegate(Hallazgo x) { return x.Solo; }));
            Cambios.Apuntar(false, "registro:" + Instalacion.Usuario, Diagnostico.CAPTURA + "|" + Diagnostico.GRABA, "n:1");       // como lo apunta Cambios.Registro
            a = barra();
            Ver("cada uno por su lado", !Con(a, "graba tus partidas").Solo && Con(a, "modo de juego").Solo);
            Cambios.Apuntar(false, "registro:" + Instalacion.Usuario, Diagnostico.BARRA + "|" + Diagnostico.MODO, "n:0");
            a = barra();
            Ver("y con los dos ya cambiados una vez, ninguno se toca solo", a.Lista.Count == 2 && a.Lista.TrueForAll(delegate(Hallazgo x) { return !x.Solo && x.Boton != null; }));
            Ver("si estan bien, no se dice nada", Barra(0, 1).Lista.Count == 0);
        }
        static Diagnostico Barra(int graba, int modo) { Diagnostico d = new Diagnostico(null); d.BarraDeJuegos(graba, modo); return d; }

        // ------------------------------------------------------------------------------------------- energia
        static void Energia()
        {
            Console.WriteLine("         -- energia");
            Func<string> mirar = delegate { Diagnostico d = new Diagnostico(null); d.Enchufe(); d.Rinde(70, false); return Todo(d); };
            Datos.Poner("juego", Juegos.LOL); Datos.Poner("energía", true);
            Ver("con LoL, dice que ya la sube el programa", Dice(mirar(), "Con LoL abierto el programa ya lo sube", "esto el programa ya lo pone durante la partida"));
            Datos.Poner("energía", false);
            Ver("apagado en Ajustes, no", !Regex.IsMatch(mirar(), "el programa ya lo") && mirar().Contains("Con el botón queda así"));
            Datos.Poner("energía", true); Datos.Poner("juego", Juegos.VALORANT);
            Ver("con otro juego, tampoco: ahi no la sube", !Regex.IsMatch(mirar(), "el programa ya lo") && mirar().Contains("Con el botón queda así"));
            Datos.Poner("juego", Juegos.LOL);
        }

        // ------------------------------------------------------------------------------------------- textos
        /// <summary>Todo lo que se puede decir con esa cantidad de cada cosa.</summary>
        static Diagnostico Lleno(int n)
        {
            Diagnostico d = Mirado(Partidas(n, 40, 50), "el disco");
            List<string> l = new List<string>();
            for (int i = 0; i < n; i++) l.Add("Programa " + (char)('A' + i));
            d.Memoria(4, 2, n, 4); d.Memoria(16, 8, Math.Max(2, n), 16);
            d.Mecanico(35, "D:"); d.Mecanico(0, null);
            d.Rinde(70, false); d.Enchufe();
            d.Eventos(n, n, n, Math.Max(4, n), n);
            d.Arranque(l, l);
            d.Controladores(l, l);
            List<KeyValuePair<DateTime, string>> cortes = new List<KeyValuePair<DateTime, string>>(), fallos = new List<KeyValuePair<DateTime, string>>();
            for (int i = 0; i < n; i++) { cortes.Add(Corte(i * 10, 6, false, 0)); cortes.Add(Corte(i * 10 + 1, 3, false, 0)); cortes.Add(Corte(i * 10 + 2, 0, false, 1)); fallos.Add(Suceso(DateTime.Now.AddMinutes(-i), "")); }
            d.Apagados(cortes); d.Vanguard(fallos, DateTime.MinValue);
            d.Internet(Red.Cuentas(Ecos(2, 0), Ecos(8, 5)), 6, false);
            Muestra m = new Muestra();
            m.Ping = 60; m.Perdidos = n;
            d.Conexion(new List<Muestra> { m });
            d.OpcionesLol(); d.BarraDeJuegos(1, 0);
            return d;
        }

        static void Textos()
        {
            Console.WriteLine("         -- los textos");
            string uno = Todo(Lleno(1)), dos = Todo(Lleno(2));
            Match m = Regex.Match(uno, @"(?<![\d.,])1 (?!ms\b)\p{Ll}+s\b.*"), w = Regex.Match(dos, @"(?<![\d.,])2 (vez|partida|programa|error|paquete|módulo|dispositivo)\b.*");
            Ver("lo que es uno se dice en singular" + (m.Success ? ": " + m.Value : ""), !m.Success && Dice(uno, "1 módulo.", "1 programa se abre solo al encender", "Que no arranque solo", "se colgó 1 vez", "1 error grave de hardware", "sin memoria 1 vez", "frenó el procesador 1 vez", "1 paquete perdido", "pantallazo azul 1 vez"));
            Ver("y lo que son dos, en plural" + (w.Success ? ": " + w.Value : ""), !w.Success && Dice(dos, "2 módulos", "2 programas se abren solos al encender", "Que no arranquen solos", "se colgó 2 veces", "2 errores graves de hardware", "2 paquetes perdidos"));
            Ver("la memoria virtual, con los nombres que usa Windows", Dice(uno, "Rendimiento > Configuración > Opciones avanzadas > Memoria virtual"));
            Ver("no promete cerrar lo que solo se frena", Dice(uno, "el programa cierra o frena lo que quede marcado", "El programa cierra o frena lo que sobra"));
            Ver("sin las faltas que habia", Dice(uno, "quítalo", "Copia tus archivos y pide que alguien lo revise") && !Regex.IsMatch(uno, "quitalo|revíselo|Copia tus cosas|Avanzadas"));
            Ver("de la BIOS no dice que el PC se apague mientras duerme", Dice(uno, "gestiona el apagado y la suspensión") && !uno.Contains("mientras duerme"));
            m = Regex.Match(uno + dos, @"\b(sabré|haré|cerraré|voy a|vamos a|he (visto|encontrado|medido)|puedo|creo que|inteligencia artificial|IA|Claude|ChatGPT)\b.*", RegexOptions.None);
            Ver("sin primera persona ni quien lo ha escrito" + (m.Success ? ": " + m.Value : ""), !m.Success);
        }

        static void Codigo(string lol)
        {
            Registro(lol, DateTime.Now.AddMinutes(-10), 50, "MapaInventado");
            Diagnostico d = Lleno(2);
            d.Historial(Lol.Historial(20));
            d.Grafica(Tarjetas(Tarjeta("Intel(R) UHD Graphics 620", 1920, DateTime.Now)), "", false);
            string t = d.Codigo(new List<KeyValuePair<string, long>>());
            bool limpio = !Regex.IsMatch(t, "JugadorInventado|EQUIPO-INVENTADO|MapaInventado");
            foreach (string privado in new string[] { Environment.UserName, Environment.MachineName }) if (privado.Length > 2) limpio &= !Regex.IsMatch(t, @"(?<!\w)" + Regex.Escape(privado) + @"(?!\w)", RegexOptions.IgnoreCase);
            Ver("el codigo que se copia no lleva nombres de usuario, de equipo ni de jugador", limpio && Dice(t, "Se pierden 5 de cada 15", "no terminó de apagarse bien 2 veces", "perdidos 5 de 15"));
        }
    }
}
