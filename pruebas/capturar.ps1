param([string]$Salida, [string]$Pagina = '', [int]$Espera = 4, [string]$Titulo = 'Panas crew game boost')
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public class Cap { public delegate bool F(IntPtr h, IntPtr l);
[DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, F f, IntPtr l);
[DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
[DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
[DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
public struct R { public int a,b,c,d; }
public static IntPtr Hijo(IntPtr p, string t) { IntPtr r=IntPtr.Zero; EnumChildWindows(p, delegate(IntPtr h, IntPtr l){ StringBuilder s=new StringBuilder(200); GetWindowText(h,s,200); if(s.ToString()==t){ r=h; return false;} return true;}, IntPtr.Zero); return r; } }
"@
[void][Cap]::SetProcessDPIAware(); $h = [Cap]::FindWindow([NullString]::Value, $Titulo); if ($h -eq [IntPtr]::Zero) { 'sin ventana'; exit 1 }
if ($Pagina) { [void][Cap]::PostMessage([Cap]::Hijo($h, $Pagina), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep $Espera }
$r = New-Object Cap+R; [void][Cap]::GetWindowRect($h, [ref]$r)
$b = New-Object Drawing.Bitmap ($r.c - $r.a), ($r.d - $r.b); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][Cap]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc)
$b.Save($Salida); "$Salida $($b.Width)x$($b.Height)"


