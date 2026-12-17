// Ventana del instalador: solo diseno. Compatible con C# 5.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle(Instalador.Nombre)]
[assembly: AssemblyProduct(Instalador.Nombre)]
[assembly: AssemblyVersion(Instalador.Version + ".0")]
[assembly: AssemblyFileVersion(Instalador.Version + ".0")]

public enum Estado { Pendiente, Activo, Hecho, Error }

public partial class Instalador : Form
{
    public const string Nombre = "KarenVision Support";
    public const string Version = "1.0.0";

    // Colores de karenvision.com (tema oscuro).
    static readonly Color Fondo = Color.FromArgb(20, 26, 39), Tarjeta = Color.FromArgb(29, 37, 52), Borde = Color.FromArgb(47, 59, 85),
        Claro = Color.FromArgb(238, 241, 247), Suave = Color.FromArgb(163, 173, 194), Acento = Color.FromArgb(176, 77, 240),
        Lila = Color.FromArgb(200, 135, 245), Verde = Color.FromArgb(47, 191, 138), Rojo = Color.FromArgb(255, 93, 115),
        HeroA = Color.FromArgb(29, 37, 52), HeroB = Color.FromArgb(42, 58, 85);

    string[] Titulos = { "Comprobar el equipo", "Preparar RustDesk", "Instalar el conector", "Probar la conexión", "Generar el código" };
    bool modoServidor, centroListo;
    Boton modoCliente, modoCentro;
    readonly Estado[] estados = new Estado[5];
    readonly string[] detalles = new string[5];
    int actual;

    Lienzo pasos;
    TextBox campoId, codigo;
    Label aviso;
    Boton instalar, copiar;
    LinkLabel quitar;

    // Panel sin parpadeo que se dibuja a mano.
    class Lienzo : Panel
    {
        public Lienzo() { DoubleBuffered = true; }
    }

    class Boton : Button
    {
        public bool Elegido = true;
        public Boton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent.Width == 252 ? Color.FromArgb(45, 34, 68) : Parent.Width == 792 && Top < 92 ? Color.FromArgb(38, 50, 74) : Parent.BackColor);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var camino = Redondo(r, 10))
            using (var b = new SolidBrush(Enabled && Elegido ? Acento : Borde))
                g.FillPath(b, camino);
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? (Elegido ? Color.White : Claro) : Suave, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    static GraphicsPath Redondo(Rectangle r, int radio)
    {
        var p = new GraphicsPath();
        int d = radio * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Caja(Graphics g, Rectangle r)
    {
        using (var camino = Redondo(r, 12))
        using (var relleno = new SolidBrush(Tarjeta))
        using (var linea = new Pen(Borde))
        {
            g.FillPath(relleno, camino);
            g.DrawPath(linea, camino);
        }
    }

    static Font Letra(float tam, bool negrita)
    {
        return new Font(negrita ? "Segoe UI Semibold" : "Segoe UI", tam);
    }

    static void Escribir(Graphics g, string t, float tam, bool negrita, Color color, int x, int y)
    {
        using (var f = Letra(tam, negrita)) TextRenderer.DrawText(g, t, f, new Point(x, y), color);
    }

    public Instalador()
    {
        Text = Nombre;
        ClientSize = new Size(792, 660);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Fondo;
        ForeColor = Claro;
        Font = Letra(10, false);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

        var cabecera = new Lienzo { Left = 0, Top = 0, Width = 792, Height = 92 };
        cabecera.Paint += DibujarCabecera;
        var equipo = new Lienzo { Left = 20, Top = 108, Width = 480, Height = 72, BackColor = Fondo };
        equipo.Paint += delegate (object o, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Caja(e.Graphics, new Rectangle(0, 0, 479, 71));
            Escribir(e.Graphics, "EQUIPO", 8, true, Suave, 16, 12);
            Escribir(e.Graphics, Environment.MachineName, 13, true, Claro, 14, 32);
            Escribir(e.Graphics, "ID DE RUSTDESK", 8, true, Suave, 276, 12);
        };
        campoId = new TextBox { Left = 280, Top = 36, Width = 180, BorderStyle = BorderStyle.None, BackColor = Tarjeta, ForeColor = Claro, Font = Letra(13, true) };
        equipo.Controls.Add(campoId);

        pasos = new Lienzo { Left = 20, Top = 192, Width = 480, Height = 252, BackColor = Fondo };
        pasos.Paint += DibujarPasos;

        aviso = new Label { Left = 24, Top = 458, Width = 472, Height = 112, ForeColor = Suave,
            Text = "Al continuar, soporte podrá controlar este equipo y se cambiará la contraseña de RustDesk. " +
                   "El programa aparece en “Aplicaciones instaladas” y puedes quitarlo cuando quieras." };
        codigo = new TextBox { Left = 20, Top = 454, Width = 480, Height = 62, Multiline = true, ReadOnly = true, Visible = false,
            BorderStyle = BorderStyle.FixedSingle, BackColor = Tarjeta, ForeColor = Claro, Font = new Font("Consolas", 9) };
        copiar = new Boton { Text = "Copiar código", Left = 20, Top = 526, Width = 480, Height = 42, Visible = false, Font = Letra(11, true) };
        copiar.Click += delegate
        {
            // El portapapeles puede estar ocupado (RustDesk lo sincroniza): reintentar sin fallar.
            try { Clipboard.SetDataObject(codigo.Text, true, 10, 200); copiar.Text = "✓ Copiado"; }
            catch (Exception) { codigo.Focus(); codigo.SelectAll(); copiar.Text = "Seleccionado: pulsa Ctrl+C"; }
        };
        instalar = new Boton { Text = "Conectar este equipo", Left = 20, Top = 578, Width = 480, Height = 46, Font = Letra(12, true) };
        instalar.Click += delegate
        {
            if (centroListo && modoServidor) AbrirSinElevar(UrlPanel); else Iniciar();
        };
        quitar = new LinkLabel { Text = "Desinstalar conector", Left = 20, Top = 634, Width = 480, Height = 20,
            TextAlign = ContentAlignment.MiddleCenter, LinkColor = Suave, ActiveLinkColor = Claro, LinkBehavior = LinkBehavior.HoverUnderline };
        quitar.LinkClicked += delegate { Desinstalar(); };

        modoCliente = new Boton { Text = "Cliente", Left = 512, Top = 18, Width = 96, Height = 32, Font = Letra(9.5f, true), Elegido = true };
        modoCentro = new Boton { Text = "Centro de soporte", Left = 616, Top = 18, Width = 156, Height = 32, Font = Letra(9.5f, true), Elegido = false };
        modoCliente.Click += delegate { CambiarModo(false); };
        modoCentro.Click += delegate { CambiarModo(true); };
        cabecera.Controls.Add(modoCliente);
        cabecera.Controls.Add(modoCentro);
        quitar.Width = 236;
        var guia = new LinkLabel { Text = "Cómo funciona", Left = 260, Top = 634, Width = 240, Height = 20,
            TextAlign = ContentAlignment.MiddleCenter, LinkColor = Lila, ActiveLinkColor = Claro, LinkBehavior = LinkBehavior.HoverUnderline };
        guia.LinkClicked += delegate { AbrirGuia(); };
        Controls.Add(guia);

        Controls.AddRange(new Control[] { cabecera, equipo, pasos, aviso, codigo, copiar, instalar, quitar, Publicidad() });
        ActiveControl = instalar;
        Shown += delegate { DetectarId(); AbrirGuia(); };
    }

    void DibujarCabecera(object o, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var b = new LinearGradientBrush(new Rectangle(0, 0, 792, 92), HeroA, HeroB, 20f)) g.FillRectangle(b, 0, 0, 792, 92);
        using (var p = new Pen(Borde)) g.DrawLine(p, 0, 91, 792, 91);
        // Logotipo de KarenVision: el ojo.
        using (var ojo = new GraphicsPath())
        using (var trazo = new Pen(Claro, 2.6f))
        using (var iris = new Pen(Lila, 2.6f))
        using (var pupila = new SolidBrush(Lila))
        {
            ojo.AddBezier(22, 46, 32, 26, 62, 26, 72, 46);
            ojo.AddBezier(72, 46, 62, 66, 32, 66, 22, 46);
            g.DrawPath(trazo, ojo);
            g.DrawEllipse(iris, 39, 38, 16, 16);
            g.FillEllipse(pupila, 44, 43, 6, 6);
        }
        using (var f = Letra(19, true))
        {
            var pegado = TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, "Karen", f, new Point(86, 18), Claro, pegado);
            int x = 86 + TextRenderer.MeasureText(g, "Karen", f, Size.Empty, pegado).Width;
            TextRenderer.DrawText(g, "Vision", f, new Point(x, 18), Lila, pegado);
            x += TextRenderer.MeasureText(g, "Vision", f, Size.Empty, pegado).Width;
            using (var fina = Letra(19, false)) TextRenderer.DrawText(g, " Support", fina, new Point(x, 18), Claro, pegado);
        }
        Escribir(g, "Conector de soporte remoto", 10, false, Suave, 83, 54);
        using (var f = Letra(9, false))
            TextRenderer.DrawText(g, "v" + Version, f, new Rectangle(672, 56, 100, 20), Suave, TextFormatFlags.Right);
    }

    public const string Web = "https://karenvision.com";
    static readonly string[,] Ventajas = {
        { "Grabación y evidencia", "Continua o por horario" },
        { "Detección inteligente", "Movimiento y objetos" },
        { "Auditoría y políticas", "Quién vio o hizo qué" },
        { "En tu infraestructura", "Tus grabaciones son tuyas" },
    };

    // Panel de presentacion de KarenVision.
    Control Publicidad()
    {
        var panel = new Lienzo { Left = 520, Top = 108, Width = 252, Height = 536, BackColor = Fondo };
        panel.Paint += delegate (object o, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var marco = new Rectangle(0, 0, 251, 535);
            using (var camino = Redondo(marco, 12))
            using (var b = new LinearGradientBrush(marco, HeroB, Color.FromArgb(44, 33, 66), 90f))
            using (var p = new Pen(Borde))
            {
                g.FillPath(b, camino);
                g.DrawPath(p, camino);
            }
            Escribir(g, "VIDEOVIGILANCIA", 8, true, Lila, 18, 22);
            using (var f = Letra(15, true))
                TextRenderer.DrawText(g, "Resguarda, analiza y supervisa tus cámaras con inteligencia", f,
                    new Rectangle(16, 46, 224, 140), Claro, TextFormatFlags.WordBreak);
            for (int i = 0; i < Ventajas.GetLength(0); i++)
            {
                int y = 206 + i * 56;
                using (var b = new SolidBrush(Acento)) g.FillEllipse(b, 20, y + 6, 8, 8);
                Escribir(g, Ventajas[i, 0], 10, true, Claro, 36, y);
                Escribir(g, Ventajas[i, 1], 8.5f, false, Suave, 36, y + 22);
            }
            Escribir(g, "Prueba 14 días con todo incluido", 8.5f, false, Suave, 18, 450);
        };
        var boton = new Boton { Text = "Probar KarenVision", Left = 18, Top = 478, Width = 216, Height = 40, Font = Letra(10, true) };
        // explorer.exe abre el navegador sin los permisos de administrador del instalador.
        boton.Click += delegate
        {
            try { System.Diagnostics.Process.Start("explorer.exe", Web); }
            catch (Exception) { MessageBox.Show("Visita " + Web, Nombre); }
        };
        panel.Controls.Add(boton);
        return panel;
    }

    void DibujarPasos(object o, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Caja(g, new Rectangle(0, 0, 479, 251));
        for (int i = 0; i < Titulos.Length; i++)
        {
            int y = 12 + i * 46;
            var circulo = new Rectangle(16, y + 6, 28, 28);
            var estado = estados[i];
            Color color = estado == Estado.Hecho ? Verde : estado == Estado.Error ? Rojo : estado == Estado.Activo ? Acento : Borde;
            if (estado == Estado.Hecho || estado == Estado.Error)
                using (var b = new SolidBrush(color)) g.FillEllipse(b, circulo);
            else
                using (var p = new Pen(color, estado == Estado.Activo ? 3 : 2)) g.DrawEllipse(p, circulo);

            if (estado == Estado.Hecho)
                using (var p = new Pen(Color.White, 2.5f)) g.DrawLines(p, new[] { new Point(23, y + 20), new Point(28, y + 25), new Point(37, y + 15) });
            else if (estado == Estado.Error)
                using (var p = new Pen(Color.White, 2.5f)) { g.DrawLine(p, 25, y + 15, 35, y + 25); g.DrawLine(p, 35, y + 15, 25, y + 25); }
            else
                using (var f = Letra(9, true))
                    TextRenderer.DrawText(g, (i + 1).ToString(), f, circulo, estado == Estado.Activo ? Claro : Suave,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            bool conDetalle = !string.IsNullOrEmpty(detalles[i]);
            Escribir(g, Titulos[i], 10.5f, estado == Estado.Activo, estado == Estado.Pendiente ? Suave : Claro, 56, conDetalle ? y + 2 : y + 10);
            if (conDetalle) Escribir(g, detalles[i], 8.5f, false, estado == Estado.Error ? Rojo : Suave, 57, y + 22);
        }
    }

    void EnPantalla(Action accion)
    {
        if (InvokeRequired) Invoke(accion); else accion();
    }

    // Marca las etapas anteriores como hechas y activa la indicada.
    void Etapa(int indice)
    {
        EnPantalla(delegate
        {
            for (int i = 0; i < indice; i++) estados[i] = Estado.Hecho;
            actual = indice;
            estados[indice] = Estado.Activo;
            pasos.Invalidate();
        });
    }

    void Paso(string mensaje)
    {
        EnPantalla(delegate { detalles[actual] = mensaje.Trim(); pasos.Invalidate(); });
    }

    void MostrarInicio()
    {
        for (int i = 0; i < estados.Length; i++) { estados[i] = Estado.Pendiente; detalles[i] = null; }
        actual = 0;
        aviso.ForeColor = Suave;
        codigo.Visible = copiar.Visible = false;
        aviso.Visible = true;
        pasos.Invalidate();
    }

    void MostrarListo(string c)
    {
        EnPantalla(delegate
        {
            for (int i = 0; i < estados.Length; i++) estados[i] = Estado.Hecho;
            detalles[4] = "Pásalo a tu agente, o a tu técnico si no tienes";
            aviso.Visible = false;
            codigo.Text = c;
            codigo.Visible = copiar.Visible = true;
            copiar.Text = "Copiar código";
            instalar.Text = "Listo";
            instalar.Enabled = false;
            pasos.Invalidate();
        });
    }

    void MostrarError(string mensaje)
    {
        EnPantalla(delegate
        {
            estados[actual] = Estado.Error;
            detalles[actual] = "No se pudo completar";
            aviso.ForeColor = Rojo;
            aviso.Text = mensaje;
            instalar.Text = "Reintentar";
            instalar.Enabled = true;
            pasos.Invalidate();
        });
    }

    const string AvisoCliente = "Al continuar, soporte podrá controlar este equipo y se cambiará la contraseña de RustDesk. " +
        "El programa aparece en “Aplicaciones instaladas” y puedes quitarlo cuando quieras.";
    const string AvisoCentro = "Instala en este PC el panel de soporte con sus agentes. Usa Node.js y RustDesk (se instalan si faltan) " +
        "y arranca al iniciar sesión.";

    void CambiarModo(bool centro)
    {
        if (!quitar.Enabled) return; // hay una instalacion en curso
        modoServidor = centro;
        centroListo = false;
        Titulos = centro
            ? new[] { "Comprobar el equipo", "Preparar Node.js", "Preparar RustDesk", "Instalar el panel", "Abrir el panel" }
            : new[] { "Comprobar el equipo", "Preparar RustDesk", "Instalar el conector", "Probar la conexión", "Generar el código" };
        MostrarInicio();
        aviso.Text = centro ? AvisoCentro : AvisoCliente;
        instalar.Text = centro ? "Instalar centro de soporte" : "Conectar este equipo";
        instalar.Enabled = true;
        quitar.Visible = !centro;
        modoCliente.Elegido = !centro;
        modoCentro.Elegido = centro;
        modoCliente.Invalidate();
        modoCentro.Invalidate();
    }

    void MostrarCentroListo(string carpeta)
    {
        EnPantalla(delegate
        {
            for (int i = 0; i < estados.Length; i++) estados[i] = Estado.Hecho;
            detalles[4] = UrlPanel;
            aviso.ForeColor = Verde;
            aviso.Text = "Centro de soporte listo. El proyecto quedó en " + carpeta;
            centroListo = true;
            instalar.Text = "Abrir panel";
            instalar.Enabled = true;
            quitar.Enabled = true;
            pasos.Invalidate();
        });
    }

    // Laboratorio de diseno: muestra un estado con datos de ejemplo, sin instalar nada.
    public void Simular(string vista)
    {
        campoId.Text = "123456789";
        if (vista == "centro") CambiarModo(true);
        if (vista == "instalando") { Etapa(2); detalles[1] = "RustDesk 1.5.5 instalado"; Paso("Creando la tarea de sistema"); instalar.Enabled = false; instalar.Text = "Instalando…"; }
        if (vista == "listo") { Etapa(4); MostrarListo("SOPORTE1:EJEMPLOeyJpZCI6IjEyMzQ1Njc4OSIsImVxdWlwbyI6IlBDLURFTU8iLCJzaXN0ZW1hIjoiV2luZG93cyAxMSJ9"); }
        if (vista == "error") { Etapa(3); MostrarError("El conector no responde en el puerto 8771. Comprueba que ningún otro programa lo esté usando y pulsa Reintentar."); }
    }
}
