using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace VigilanteLoL
{
    /// <summary>El permiso de administrador se pide a la vista, cuando hace falta, y no al abrir el archivo.</summary>
    static class Permisos
    {
        [DllImport("advapi32.dll")]
        static extern bool GetTokenInformation(IntPtr token, int clase, out int dato, int largo, out int hecho);

        public static readonly bool Admin, PuedeSubir;

        static Permisos()
        {
            using (WindowsIdentity yo = WindowsIdentity.GetCurrent())
            {
                int tipo, n;
                Admin = new WindowsPrincipal(yo).IsInRole(WindowsBuiltInRole.Administrator);
                // 3 = cuenta de administrador que ahora corre sin permisos: con un «Sí» basta. En las demas
                // Windows pediria la clave de otra persona y el programa correria con la cuenta de ella.
                PuedeSubir = !Admin && GetTokenInformation(yo.Token, 18, out tipo, 4, out n) && tipo == 3;
            }
        }

        /// <summary>Se vuelve a abrir con permiso. false si el usuario dijo que no.</summary>
        public static bool Subir(string[] args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, args.Length == 0 ? "" : "\"" + string.Join("\" \"", args) + "\"");
            i.Verb = "runas"; i.UseShellExecute = true;
            try { Process.Start(i); return true; }
            catch (Win32Exception) { return false; }
        }
    }
}