// Instalador grafico del conector de Soporte IT. Compatible con el compilador incluido en Windows (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

public partial class Instalador
{
    static readonly string Archivos = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string RustDesk = Path.Combine(Archivos, @"RustDesk\rustdesk.exe");
    static readonly string Destino = Path.Combine(Archivos, "SoporteIT");
    const string Tarea = "SoporteIT-Conector";
    const string Registro = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SoporteIT";

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new Instalador());
    }

    void DetectarId()
    {
        if (!File.Exists(RustDesk))
        {
            Paso("Aún no está instalado: se instalará solo");
            return;
        }
        new Thread(delegate ()
        {
            string id = LeerId();
            Invoke((Action)delegate
            {
                if (id != "") campoId.Text = id;
                else Paso("Escribe el ID como aparece en RustDesk");
            });
        }) { IsBackground = true }.Start();
    }

    // Ejecuta un programa con limite de tiempo, sin quedarse esperando si deja procesos hijos.
    static string Correr(string programa, string argumentos, int segundos)
    {
        var salida = new StringBuilder();
        var info = new ProcessStartInfo(programa, argumentos) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = new Process { StartInfo = info })
        {
            DataReceivedEventHandler leer = delegate (object o, DataReceivedEventArgs e) { if (e.Data != null) lock (salida) salida.AppendLine(e.Data); };
            p.OutputDataReceived += leer;
            p.ErrorDataReceived += leer;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (!p.WaitForExit(segundos * 1000)) { try { p.Kill(); } catch { } }
            Thread.Sleep(500);
        }
        lock (salida) return salida.ToString().Trim();
    }

    public static string LeerId()
    {
        if (!File.Exists(RustDesk)) return "";
        try
        {
            string s = Correr(RustDesk, "--get-id", 15);
            return System.Text.RegularExpressions.Regex.Match(s, @"^\d{6,12}\s*$", System.Text.RegularExpressions.RegexOptions.Multiline).Value.Trim();
        }
        catch { return ""; }
    }

    // Comprueba que en el puerto este NUESTRO conector (no otro programa).
    public static bool Saluda(int puerto)
    {
        try
        {
            using (var c = new TcpClient("127.0.0.1", puerto))
            {
                c.ReceiveTimeout = 4000;
                return (new StreamReader(c.GetStream()).ReadLine() ?? "").StartsWith("SOPORTE1 ");
            }
        }
        catch { return false; }
    }

    static string Secreto(int bytes)
    {
        var b = new byte[bytes];
        new RNGCryptoServiceProvider().GetBytes(b);
        return BitConverter.ToString(b).Replace("-", "").ToLower();
    }

    // schtasks.exe es nativo: no depende de PowerShell ni de WMI, que en algunos equipos se atascan.
    static string Tareas(string argumentos) { return Correr("schtasks.exe", argumentos, 30); }

    public static string DefinicionTarea(string conector)
    {
        return @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers><BootTrigger><Enabled>true</Enabled></BootTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <RestartOnFailure><Interval>PT1M</Interval><Count>10</Count></RestartOnFailure>
  </Settings>
  <Actions Context=""Author""><Exec>
    <Command>powershell.exe</Command>
    <Arguments>-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File &quot;" + System.Security.SecurityElement.Escape(conector) + @"&quot;</Arguments>
  </Exec></Actions>
</Task>";
    }

    static string Json(string s)
    {
        var b = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c < 32 || c > 126) b.AppendFormat("\\u{0:x4}", (int)c);
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }

    static string Sistema()
    {
        using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            return k == null ? "Windows" : Convert.ToString(k.GetValue("ProductName", "Windows"));
    }

    void Iniciar()
    {
        if (modoServidor)
        {
            CambiarModo(true);
            instalar.Enabled = quitar.Enabled = false;
            instalar.Text = "Instalando…";
            new Thread(delegate () { InstalarCentro(); EnPantalla(delegate { quitar.Enabled = true; }); }) { IsBackground = true }.Start();
            return;
        }
        string id = campoId.Text.Replace(" ", "");
        if (File.Exists(RustDesk) && !System.Text.RegularExpressions.Regex.IsMatch(id, @"^\d{6,12}$")) { MessageBox.Show("Escribe el ID de RustDesk de este equipo."); return; }
        if (MessageBox.Show("Se instalará el control remoto de Soporte IT y se cambiará la contraseña de RustDesk. ¿Continuar?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        MostrarInicio();
        instalar.Enabled = quitar.Enabled = false;
        instalar.Text = "Instalando…";
        new Thread(delegate () { Instalar(id); }) { IsBackground = true }.Start();
    }

    void Instalar(string id)
    {
        try
        {
            // Sin PowerShell el conector no puede funcionar: comprobarlo antes de instalar nada.
            Etapa(0);
            Paso("Comprobando PowerShell");
            if (!Correr("powershell.exe", "-NoProfile -Command \"'ok'\"", 40).Contains("ok"))
                throw new Exception("PowerShell no responde en este equipo. Hay que repararlo antes de instalar el conector.");
            Etapa(1);
            if (!File.Exists(RustDesk))
            {
                id = InstalarRustDesk();
                string leido = id;
                Invoke((Action)delegate { campoId.Text = leido; });
            }

            Etapa(2);
            Paso("Copiando archivos");
            Tareas("/end /tn " + Tarea);
            Directory.CreateDirectory(Destino);
            using (var origen = Assembly.GetExecutingAssembly().GetManifestResourceStream("conector.ps1"))
            using (var archivo = File.Create(Path.Combine(Destino, "conector.ps1"))) origen.CopyTo(archivo);
            string clave = Secreto(32), rutaClave = Path.Combine(Destino, "clave.txt");
            File.WriteAllText(rutaClave, clave, Encoding.ASCII);
            Paso("Protegiendo la clave");
            Correr("icacls.exe", "\"" + rutaClave + "\" /inheritance:r /grant *S-1-5-18:F *S-1-5-32-544:F", 30);
            File.WriteAllText(Path.Combine(Destino, "desinstalar.ps1"),
                "schtasks /end /tn " + Tarea + "\r\n" +
                "schtasks /delete /tn " + Tarea + " /f\r\n" +
                "Remove-Item 'HKLM:\\" + Registro + "'\r\n" +
                "Remove-Item \"$env:ProgramFiles\\SoporteIT\" -Recurse -Force\r\n", Encoding.ASCII);

            Paso("Creando la tarea de sistema");
            string xml = Path.Combine(Destino, "tarea.xml");
            File.WriteAllText(xml, DefinicionTarea(Path.Combine(Destino, "conector.ps1")), Encoding.Unicode);
            string creada = Tareas("/create /tn " + Tarea + " /xml \"" + xml + "\" /f");
            File.Delete(xml);
            if (Tareas("/query /tn " + Tarea).IndexOf(Tarea, StringComparison.OrdinalIgnoreCase) < 0)
                throw new Exception("No se pudo crear la tarea: " + (creada == "" ? "sin respuesta" : creada));
            Paso("Iniciando");
            Tareas("/run /tn " + Tarea);
            using (var r = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).CreateSubKey(Registro))
            {
                r.SetValue("DisplayName", Nombre + " - Conector (control remoto)");
                r.SetValue("UninstallString", "powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Destino, "desinstalar.ps1") + "\"");
            }

            Etapa(3);
            Paso("Esperando respuesta");
            bool listo = false;
            for (int i = 0; i < 15 && !listo; i++) { Thread.Sleep(2000); listo = Saluda(8771); }
            if (!listo) throw new Exception("El conector no responde en el puerto 8771. Si quedó abierta la ventana de prueba, ciérrala y repite.");

            Paso("Conector respondiendo");
            Etapa(4);
            Paso("Creando la contraseña de RustDesk");
            string password = Secreto(8);
            string resultado = Correr(RustDesk, "--password " + password, 30);
            if (!resultado.Contains("Done")) throw new Exception("RustDesk no confirmó la contraseña: " + (resultado == "" ? "sin respuesta" : resultado));

            string json = "{\"id\":" + Json(id) + ",\"equipo\":" + Json(Environment.MachineName) +
                ",\"usuario\":" + Json(Environment.UserDomainName + "\\" + Environment.UserName) + ",\"sistema\":" + Json(Sistema()) +
                ",\"password\":" + Json(password) + ",\"clave\":" + Json(clave) + "}";
            string c = "SOPORTE1:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            MostrarListo(c);
        }
        catch (Exception ex) { MostrarError(ex.Message); }
        EnPantalla(delegate { quitar.Enabled = true; });
    }

    void Desinstalar()
    {
        string script = Path.Combine(Destino, "desinstalar.ps1");
        if (!File.Exists(script)) { MessageBox.Show("El conector no está instalado."); return; }
        if (MessageBox.Show("¿Quitar el conector de este equipo?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Correr("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"", 60);
        MessageBox.Show("Conector desinstalado.", Text);
    }
}
