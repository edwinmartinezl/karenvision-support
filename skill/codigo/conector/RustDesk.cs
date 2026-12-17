// Descarga e instala RustDesk cuando el equipo no lo tiene. Compatible con C# 5.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading;

public partial class Instalador
{
    // Descarga la ultima version oficial y solo la acepta si la firma digital es valida.
    public static string DescargarRustDesk(string carpeta)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        using (var web = new WebClient())
        {
            web.Headers.Add("User-Agent", "SoporteIT");
            string datos = web.DownloadString("https://api.github.com/repos/rustdesk/rustdesk/releases/latest");
            string url = Regex.Match(datos, @"https://github\.com/rustdesk/rustdesk/releases/download/[^""]+/rustdesk-[\d.]+-x86_64\.exe").Value;
            if (url == "") throw new Exception("No se encontró el instalador de RustDesk");
            string archivo = Path.Combine(carpeta, "rustdesk-" + Guid.NewGuid().ToString("N") + ".exe");
            web.Headers.Add("User-Agent", "SoporteIT");
            web.DownloadFile(url, archivo);
            if (!FirmaDeRustDesk(archivo)) { File.Delete(archivo); throw new Exception("La firma digital de la descarga no es válida"); }
            return archivo;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    class ArchivoFirmado
    {
        public int Tamano = Marshal.SizeOf(typeof(ArchivoFirmado));
        public string Ruta;
        public IntPtr Handle, Sujeto;
    }

    [StructLayout(LayoutKind.Sequential)]
    class DatosConfianza
    {
        public int Tamano = Marshal.SizeOf(typeof(DatosConfianza));
        public IntPtr Politica, Sip;
        public int Interfaz = 2;      // sin ventanas
        public int Revocacion = 0;
        public int Tipo = 1;          // un archivo
        public IntPtr Archivo;
        public int Estado;
        public IntPtr EstadoDatos, Url;
        public int Banderas, Contexto;
        public IntPtr Ajustes;
    }

    [DllImport("wintrust.dll")]
    static extern int WinVerifyTrust(IntPtr ventana, ref Guid accion, DatosConfianza datos);

    public static bool FirmaDeRustDesk(string ruta)
    {
        var info = new ArchivoFirmado { Ruta = ruta };
        IntPtr puntero = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(ArchivoFirmado)));
        try
        {
            Marshal.StructureToPtr(info, puntero, false);
            var accion = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            if (WinVerifyTrust(new IntPtr(-1), ref accion, new DatosConfianza { Archivo = puntero }) != 0) return false;
            // Misma empresa en todas las versiones, aunque cambie mayusculas: se exige su numero de registro.
            string sujeto = X509Certificate.CreateFromSignedFile(ruta).Subject;
            return sujeto.IndexOf("O=Purslane", StringComparison.OrdinalIgnoreCase) >= 0 && sujeto.Contains("SERIALNUMBER=53481265A");
        }
        catch { return false; }
        finally { Marshal.DestroyStructure(puntero, typeof(ArchivoFirmado)); Marshal.FreeHGlobal(puntero); }
    }

    // Instala en silencio y devuelve el ID del equipo.
    string InstalarRustDesk()
    {
        Paso("Descargando (puede tardar unos minutos)");
        string instalador = DescargarRustDesk(Path.GetTempPath());
        Paso("Instalando en silencio");
        Process.Start(new ProcessStartInfo(instalador, "--silent-install") { UseShellExecute = false });
        for (int i = 0; i < 90 && !File.Exists(RustDesk); i++) Thread.Sleep(2000);
        if (!File.Exists(RustDesk)) throw new Exception("RustDesk no terminó de instalarse");
        for (int i = 0; i < 15; i++)
        {
            Thread.Sleep(4000);
            string id = LeerId();
            if (id != "") return id;
        }
        throw new Exception("RustDesk se instaló, pero aún no tiene ID. Ábrelo y vuelve a pulsar el botón.");
    }
}
