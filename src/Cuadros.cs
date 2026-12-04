using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace VigilanteLoL
{
    /// <summary>
    /// FPS de cualquier juego de DirectX sin tocar su proceso: Windows avisa cada vez que un programa
    /// entrega una imagen, y aqui solo se cuentan. Es lo que usan la barra de juegos y PresentMon.
    /// Hace falta ser administrador. Con LoL no se usa: sus FPS los escribe el propio juego.
    /// </summary>
    class Cuadros : IDisposable
    {
        const string SESION = "PanasCrewGameBoost-FPS";
        static Guid dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), d3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        const int PROPIEDADES = 120, ARCHIVO = 448;             // tamano de EVENT_TRACE_PROPERTIES y de EVENT_TRACE_LOGFILEW en 64 bits

        delegate void Aviso(IntPtr suceso);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern uint StartTrace(out ulong sesion, string nombre, IntPtr propiedades);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern uint ControlTrace(ulong sesion, string nombre, IntPtr propiedades, uint orden);
        [DllImport("advapi32.dll")]
        static extern uint EnableTraceEx2(ulong sesion, ref Guid proveedor, uint orden, byte nivel, ulong alguna, ulong todas, uint espera, IntPtr extra);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern ulong OpenTrace(IntPtr archivo);
        [DllImport("advapi32.dll")]
        static extern uint ProcessTrace(ulong[] lectores, uint cuantos, IntPtr desde, IntPtr hasta);
        [DllImport("advapi32.dll")]
        static extern uint CloseTrace(ulong lector);

        readonly int pid;
        readonly Aviso aviso;                                   // se guarda para que no lo recoja el recolector de memoria
        readonly object candado = new object();
        readonly DateTime inicio = DateTime.UtcNow;
        ulong sesion, lector;
        long ultimo, peor, primero;
        int cuenta;
        public bool Activo { get; private set; }

        public Cuadros(int pid)
        {
            this.pid = pid;
            aviso = Llega;
            Parar();                                            // por si quedo una de un cierre brusco
            IntPtr p = Propiedades();
            try
            {
                if (StartTrace(out sesion, SESION, p) != 0) return;
                EnableTraceEx2(sesion, ref dxgi, 1, 5, 2, 0, 0, IntPtr.Zero);
                EnableTraceEx2(sesion, ref d3d9, 1, 5, 2, 0, 0, IntPtr.Zero);
            }
            finally { Marshal.FreeHGlobal(p); }
            Thread h = new Thread(Leer);
            h.IsBackground = true; h.Name = "fps"; h.Start();
            Activo = true;
        }

        static IntPtr Cero(int n)
        {
            IntPtr b = Marshal.AllocHGlobal(n);
            for (int i = 0; i < n; i++) Marshal.WriteByte(b, i, 0);
            return b;
        }

        static IntPtr Propiedades()
        {
            int n = PROPIEDADES + 2 * (SESION.Length + 1) + 8;
            IntPtr p = Cero(n);
            Marshal.WriteInt32(p, 0, n);
            Marshal.WriteInt32(p, 40, 1);                       // reloj de precision
            Marshal.WriteInt32(p, 44, 0x20000);                 // sesion de sucesos
            Marshal.WriteInt32(p, 48, 64);                      // KB por bloque
            Marshal.WriteInt32(p, 64, 0x100);                   // en directo, sin archivo
            Marshal.WriteInt32(p, 68, 1);                       // entrega cada segundo
            Marshal.WriteInt32(p, 116, PROPIEDADES);            // donde va el nombre
            return p;
        }

        void Leer()
        {
            IntPtr a = Cero(ARCHIVO), n = Marshal.StringToHGlobalUni(SESION);
            try
            {
                Marshal.WriteIntPtr(a, 8, n);
                Marshal.WriteInt32(a, 28, 0x10000100);          // en directo y con el formato nuevo
                Marshal.WriteIntPtr(a, 424, Marshal.GetFunctionPointerForDelegate(aviso));
                lector = OpenTrace(a);
                if (lector == ulong.MaxValue) return;
                ProcessTrace(new ulong[] { lector }, 1, IntPtr.Zero, IntPtr.Zero);     // no vuelve hasta que se cierre
            }
            finally { Marshal.FreeHGlobal(n); Marshal.FreeHGlobal(a); }
        }

        void Llega(IntPtr e)
        {
            if (Marshal.ReadInt32(e, 12) != pid) return;
            int id = Marshal.ReadInt16(e, 40);                  // 42 = DirectX 10 a 12, 1 = DirectX 9
            if (id != (Marshal.ReadInt32(e, 24) == unchecked((int)0xCA11C036) ? 42 : 1)) return;
            long t = Marshal.ReadInt64(e, 16);                  // en decimas de microsegundo
            lock (candado)
            {
                if (cuenta > 0 && t - ultimo > 80000000) { cuenta = 0; peor = 0; }      // 8 s sin imagen: estaba minimizado
                if (cuenta == 0) primero = t;
                else peor = Math.Max(peor, t - ultimo);
                ultimo = t; cuenta++;
            }
        }

        /// <summary>Una muestra por cada 10 segundos, igual que las que escribe LoL.</summary>
        public List<Muestra> Nuevas()
        {
            List<Muestra> l = new List<Muestra>();
            lock (candado)
            {
                if (cuenta < 2 || ultimo - primero < 100000000) return l;
                Muestra m = new Muestra();
                m.Fps = (cuenta - 1) / ((ultimo - primero) / 1e7);
                m.Pausa = peor / 1e4;
                m.Tiempo = (DateTime.UtcNow - inicio).TotalSeconds;
                cuenta = 1; primero = ultimo; peor = 0;
                l.Add(m);
            }
            return l;
        }

        static void Parar()
        {
            IntPtr p = Propiedades();
            ControlTrace(0, SESION, p, 1);
            Marshal.FreeHGlobal(p);
        }

        public void Dispose()
        {
            if (!Activo) return;
            Activo = false;
            Parar();
            if (lector != 0 && lector != ulong.MaxValue) CloseTrace(lector);
        }
    }
}