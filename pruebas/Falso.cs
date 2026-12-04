using System; using System.Windows.Forms; using System.Threading; using System.Diagnostics;
static class Falso {
  [STAThread] static void Main(string[] a) {
    string m = a.Length > 0 ? a[0] : "fondo";
    if (m == "fondo") Thread.Sleep(600000);
    else if (m == "gasta") { Stopwatch s = Stopwatch.StartNew(); while (s.Elapsed.TotalSeconds < 600) { } }
    else { Form f = new Form(); f.Text = "Ventana de prueba"; f.ShowInTaskbar = true; f.StartPosition = FormStartPosition.Manual; f.Left = -1; f.Top = 0; f.Width = 200; f.Height = 100; f.ShowInTaskbar=false;
      if (m == "terca") f.FormClosing += delegate(object o, FormClosingEventArgs e) { e.Cancel = true; };
      Application.Run(f); } } }
