// Modo "Centro de soporte" y guia. El proyecto completo viaja dentro del programa. Compatible con C# 5.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public partial class Instalador
{
    const string UrlPanel = "http://127.0.0.1:8770";

    static byte[] Recurso(string nombre)
    {
        using (var origen = Assembly.GetExecutingAssembly().GetManifestResourceStream(nombre))
        using (var copia = new MemoryStream())
        {
            origen.CopyTo(copia);
            return copia.ToArray();
        }
    }

    // La guia lleva dentro el skill y el proyecto para descargarlos sin internet.
    public static void GenerarGuia(string destino)
    {
        byte[] proyecto = Recurso("proyecto.zip");
        string skill = "";
        using (var zip = new ZipArchive(new MemoryStream(proyecto)))
            using (var origen = zip.GetEntry("SKILL.md").Open())
            using (var copia = new MemoryStream()) { origen.CopyTo(copia); skill = Convert.ToBase64String(copia.ToArray()); }
        File.WriteAllText(destino, Encoding.UTF8.GetString(Recurso("guia.html")).TrimStart('﻿')
            .Replace("__SKILL__", skill).Replace("__ZIP__", Convert.ToBase64String(proyecto)), new UTF8Encoding(false));
    }

    // explorer.exe abre sin los permisos de administrador del instalador.
    static void AbrirSinElevar(string ruta) { Process.Start("explorer.exe", "\"" + ruta + "\""); }

    void AbrirGuia()
    {
        try
        {
            string archivo = Path.Combine(Path.GetTempPath(), "KarenVisionSupport-guia.html");
            GenerarGuia(archivo);
            AbrirSinElevar(archivo);
        }
        catch (Exception ex) { MessageBox.Show("No se pudo abrir la guía: " + ex.Message, Nombre); }
    }

    // Escribe el codigo del proyecto en la carpeta. No toca claves ni bitacoras existentes.
    public static void ExtraerProyecto(string destino)
    {
        using (var zip = new ZipArchive(new MemoryStream(Recurso("proyecto.zip"))))
            foreach (var entrada in zip.Entries)
            {
                string nombre = entrada.FullName.Replace('/', '\\');
                if (nombre.EndsWith("\\")) continue;
                string relativo = nombre == "SKILL.md" ? @".claude\skills\soporte-remoto\SKILL.md"
                    : nombre.StartsWith("codigo\\") ? nombre.Substring(7) : nombre;
                string archivo = Path.Combine(destino, relativo);
                Directory.CreateDirectory(Path.GetDirectoryName(archivo));
                using (var origen = entrada.Open())
                using (var salida = File.Create(archivo)) origen.CopyTo(salida);
            }
    }

    static string BuscarNode()
    {
        string fijo = Path.Combine(Archivos, @"nodejs\node.exe");
        if (File.Exists(fijo)) return fijo;
        foreach (string carpeta in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            try { if (carpeta != "" && File.Exists(Path.Combine(carpeta, "node.exe"))) return Path.Combine(carpeta, "node.exe"); }
            catch (ArgumentException) { }
        return "";
    }

    void InstalarCentro()
    {
        try
        {
            Etapa(0);
            Paso("Comprobando Windows");
            Etapa(1);
            string node = BuscarNode();
            if (node == "")
            {
                Paso("Instalando Node.js (puede tardar unos minutos)");
                Correr("winget.exe", "install -e --id OpenJS.NodeJS.LTS --silent --accept-package-agreements --accept-source-agreements", 600);
                node = BuscarNode();
                if (node == "") throw new Exception("No se pudo instalar Node.js. Instálalo desde nodejs.org y pulsa Reintentar.");
            }
            Etapa(2);
            if (!File.Exists(RustDesk)) InstalarRustDesk();
            Etapa(3);
            string destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KarenVisionSupport");
            Paso("Copiando el proyecto");
            ExtraerProyecto(destino);
            // Arranca el panel oculto, ahora y en cada inicio de sesion.
            string servidor = Path.Combine(destino, @"panel\servidor.js");
            string arranque = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KarenVisionSupport.vbs");
            File.WriteAllText(arranque, "CreateObject(\"WScript.Shell\").Run \"\"\"" + node + "\"\" \"\"" + servidor + "\"\"\", 0, False\r\n", Encoding.Unicode);
            File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KarenVision Support.url"),
                "[InternetShortcut]\r\nURL=" + UrlPanel + "\r\n", Encoding.ASCII);
            Etapa(4);
            Paso("Iniciando el panel");
            AbrirSinElevar(arranque);
            Thread.Sleep(4000);
            using (var web = new System.Net.WebClient())
            {
                web.Proxy = null;
                web.DownloadString(UrlPanel);
            }
            AbrirSinElevar(UrlPanel);
            MostrarCentroListo(destino);
        }
        catch (Exception ex) { MostrarError(ex.Message); }
    }
}
