using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace VigilanteLoL
{
    /// <summary>
    /// La sala de voz. Es una ventana de Edge, que ya viene con Windows, sin barra ni pestañas y con su propia carpeta: no
    /// comparte nada con el navegador de la persona. Se abre sin los permisos altos del programa.
    /// </summary>
    static class Sala
    {
        /// <summary>Donde esta publicada. Vacia: todavia no hay, y el apartado no se ensena.</summary>
        const string PUBLICADA = "";
        public static readonly string Direccion = !Datos.EsAdmin && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PANAS_SALA")) ? Environment.GetEnvironmentVariable("PANAS_SALA") : PUBLICADA;
        public static bool Hay { get { return Direccion != ""; } }

        const string TITULO = "Sala de Panas crew";                          // el mismo que pone la pagina
        public static readonly string Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Datos.NOMBRE + @"\sala");

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int como);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

        /// <summary>Su ventana, o cero. Tiene que ser de Edge y verse (minimizada cuenta): el titulo solo no basta.</summary>
        static IntPtr Ventana()
        {
            for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "Chrome_WidgetWin_1", TITULO)) != IntPtr.Zero; ) if (IsWindowVisible(h)) return h;
            return IntPtr.Zero;
        }

        static int hora = -99999;
        static volatile bool abierta;
        /// <summary>Hay una sala abierta: su ventana es de Edge, asi que Edge no se cierra ni se frena, aunque solo se escuche.</summary>
        public static bool Abierta
        {
            get
            {
                if (!Hay) return false;
                if (unchecked((uint)(Environment.TickCount - hora)) > 2000) { hora = Environment.TickCount; abierta = Ventana() != IntPtr.Zero; }
                return abierta;
            }
        }

        static string Edge
        {
            get
            {
                foreach (RegistryKey raiz in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
                    using (RegistryKey k = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"))
                    {
                        string f = k == null ? null : k.GetValue("") as string;
                        if (f != null && File.Exists(f)) return f;
                    }
                return null;
            }
        }

        static readonly string[] palabras = ("barco bosque cobre dado disco duende faro fuego gato globo grillo hielo hongo isla jade lago lanza leon lobo luna mago mapa mono nube oro oso pala panda pato perla piedra pino pirata plata pluma "
            + "puma queso radio rana rayo reloj rey roca sable sapo selva sol sombra tambor tigre torre trueno tucan vapor viento volcan zorro abeja ancla arena arpa bala burro cable").Split(' ');

        /// <summary>Una clave que se puede decir en voz alta y que nadie va a acertar.</summary>
        public static string Inventar()
        {
            byte[] b = new byte[8];
            using (RNGCryptoServiceProvider azar = new RNGCryptoServiceProvider()) azar.GetBytes(b);
            string s = "";
            for (int i = 0; i < 3; i++) s += palabras[b[i] % palabras.Length] + "-";
            return s + (BitConverter.ToUInt32(b, 4) % 9000 + 1000);
        }

        /// <summary>El nombre y la clave van detras de #, que el navegador no envia a ninguna parte.</summary>
        public static string Enlace(string nombre, string clave)
        {
            return Direccion + "#d=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(nombre + "\n" + clave)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>Abre la ventana de la sala, o trae la que ya hay. Devuelve por que no, o null.</summary>
        public static string Abrir(string nombre, string clave)
        {
            IntPtr h = Ventana();
            if (h != IntPtr.Zero) { if (IsIconic(h)) ShowWindow(h, 9); SetForegroundWindow(h); return null; }
            string edge = Edge;
            if (edge == null) return "La sala necesita Microsoft Edge y no aparece en este equipo.";
            // Por un acceso directo y a traves del Explorador: asi Edge corre como el usuario, sin permisos de administrador.
            string lnk = Path.Combine(Datos.Carpeta, "sala.lnk");
            Instalacion.Acceso(lnk, edge, "--app=\"" + Enlace(nombre, clave) + "\" --user-data-dir=\"" + Carpeta + "\" --window-size=480,760 --no-first-run --no-default-browser-check");
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + lnk + "\"").Dispose();
            hora = -99999;
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(8000); try { File.Delete(lnk); } catch (Exception) { } });       // lleva la clave: no se deja ahi
            return null;
        }
    }
}
