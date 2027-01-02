using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("Instalador do Karaokê")]
[assembly: AssemblyProduct("Karaokê")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

// Instala so para o usuario atual, sem pedir administrador. O mesmo programa, copiado para a pasta do app, desinstala.
// --silencioso: sem janela. --desinstalar: remove. KARAOKE_TESTE=pasta: faz tudo dentro dela.
static class Instalador
{
    const string VERSAO = "2.0.0";
    static readonly string teste = Environment.GetEnvironmentVariable("KARAOKE_TESTE");
    static readonly bool emTeste = !string.IsNullOrEmpty(teste);
    static string Lugar(Environment.SpecialFolder p, string t) { string r = emTeste ? Path.Combine(teste, t) : Environment.GetFolderPath(p); if (emTeste) Directory.CreateDirectory(r); return r; }
    static string Pasta { get { return Path.Combine(Lugar(Environment.SpecialFolder.LocalApplicationData, "local"), "Programs", "Karaoke"); } }
    static string App { get { return Path.Combine(Pasta, "Karaoke.exe"); } }
    static string Remover { get { return Path.Combine(Pasta, "Desinstalar.exe"); } }
    static string NaMesa { get { return Path.Combine(Lugar(Environment.SpecialFolder.DesktopDirectory, "mesa"), "Karaokê.lnk"); } }
    static string NoMenu { get { return Path.Combine(Lugar(Environment.SpecialFolder.Programs, "menu"), "Karaokê.lnk"); } }
    static string Chave { get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Karaoke" + (emTeste ? "-teste" : ""); } }

    [STAThread]
    public static int Main(string[] args)
    {
        bool remove = Array.IndexOf(args, "--desinstalar") >= 0;
        if (Array.IndexOf(args, "--silencioso") >= 0)
        {
            try { if (remove) Desinstalar(); else Instalar(true); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
        Abrir(remove);
        return 0;
    }

    static Stream Recurso(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int t);

    static void Abrir(bool remove)
    {
        var j = (Window)XamlReader.Load(Recurso("instalador.xaml"));
        var titulo = (TextBlock)j.FindName("titulo"); var texto = (TextBlock)j.FindName("texto"); var mesa = (CheckBox)j.FindName("mesa");
        var agir = (Button)j.FindName("agir"); var sair = (Button)j.FindName("sair");
        var quadros = new IconBitmapDecoder(Recurso("karaoke.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        BitmapFrame maior = quadros[0]; foreach (var q in quadros) if (q.PixelWidth > maior.PixelWidth) maior = q;
        j.Icon = quadros[0]; ((Image)j.FindName("icone")).Source = maior;
        j.SourceInitialized += delegate { int sim = 1; DwmSetWindowAttribute(new WindowInteropHelper(j).Handle, 20, ref sim, 4); };

        bool tinha = File.Exists(App), pronto = false, ocupado = false;
        if (remove)
        {
            j.Title = "Desinstalar Karaokê"; titulo.Text = "Desinstalar o Karaokê?"; texto.Text = "Suas gravações continuam na pasta Músicas\\Karaoke.";
            agir.Content = "Desinstalar"; mesa.Visibility = Visibility.Collapsed;
        }
        else
        {
            titulo.Text = "Karaokê"; agir.Content = tinha ? "Atualizar" : "Instalar"; mesa.IsChecked = !tinha || File.Exists(NaMesa);
            texto.Text = tinha ? "O Karaokê já está neste PC. Atualizar troca só o programa; suas gravações continuam iguais." : "Cante por cima de qualquer música que esteja tocando no PC, ajuste o som e salve em MP3.";
        }
        sair.Click += delegate { j.Close(); };
        j.Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { e.Cancel = ocupado; };
        agir.Click += delegate
        {
            if (pronto) { if (!remove) Process.Start(new ProcessStartInfo(App) { WorkingDirectory = Pasta }); j.Close(); return; }
            bool atalho = mesa.IsChecked == true; ocupado = true; agir.IsEnabled = sair.IsEnabled = mesa.IsEnabled = false; agir.Opacity = 0.6; agir.Content = remove ? "Desinstalando…" : "Instalando…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string erro = null; try { if (remove) Desinstalar(); else Instalar(atalho); } catch (Exception e) { erro = e.Message; }
                j.Dispatcher.BeginInvoke((Action)delegate
                {
                    ocupado = false; agir.IsEnabled = sair.IsEnabled = mesa.IsEnabled = true; agir.Opacity = 1;
                    if (erro != null) { titulo.Text = remove ? "Não deu para desinstalar" : "Não deu para instalar"; texto.Text = erro; agir.Content = "Tentar de novo"; return; }
                    pronto = true; mesa.Visibility = Visibility.Collapsed;
                    if (remove) { titulo.Text = "Karaokê desinstalado"; texto.Text = "Suas gravações continuam na pasta Músicas\\Karaoke."; agir.Content = "Fechar"; sair.Visibility = Visibility.Collapsed; }
                    else { titulo.Text = tinha ? "Atualizado" : "Tudo pronto"; texto.Text = "Para abrir depois, procure por Karaokê no menu Iniciar."; agir.Content = "Abrir o Karaokê"; sair.Content = "Fechar"; }
                });
            });
        };
        new Application().Run(j);
    }

    delegate bool Cada(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Cada c, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    static void FecharJanelas(int pid) { EnumWindows(delegate(IntPtr h, IntPtr z) { int q; GetWindowThreadProcessId(h, out q); if (q == pid && IsWindowVisible(h)) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); return true; }, IntPtr.Zero); }

    // So mexe no Karaoke desta pasta. Pede para fechar, como no X da janela, e espera: uma gravacao em andamento e salva antes
    static void FecharApp()
    {
        for (int i = 0; i < 60; i++)
        {
            bool vivo = false;
            foreach (var p in Process.GetProcessesByName("Karaoke"))
                try { if (p.MainModule.FileName.Equals(App, StringComparison.OrdinalIgnoreCase)) { vivo = true; if (i % 10 == 0) FecharJanelas(p.Id); } } catch (Exception) { }
            if (!vivo) return;
            Thread.Sleep(250);
        }
        throw new IOException("O Karaokê ainda está aberto. Feche a janela dele e tente de novo.");
    }

    static void Instalar(bool naMesa)
    {
        FecharApp(); Directory.CreateDirectory(Pasta);
        string novo = App + ".novo";
        using (var de = Recurso("Karaoke.exe")) using (var para = File.Create(novo)) de.CopyTo(para);
        if (File.Exists(App)) File.Delete(App);
        File.Move(novo, App);
        string eu = Assembly.GetExecutingAssembly().Location;
        if (!eu.Equals(Remover, StringComparison.OrdinalIgnoreCase)) File.Copy(eu, Remover, true);
        Atalho(NoMenu); if (naMesa) Atalho(NaMesa); else File.Delete(NaMesa);
        using (var k = Registry.CurrentUser.CreateSubKey(Chave))
        {
            k.SetValue("DisplayName", "Karaokê"); k.SetValue("DisplayVersion", VERSAO); k.SetValue("Publisher", "MatheusFinatto"); k.SetValue("DisplayIcon", App); k.SetValue("InstallLocation", Pasta);
            k.SetValue("UninstallString", "\"" + Remover + "\" --desinstalar"); k.SetValue("QuietUninstallString", "\"" + Remover + "\" --desinstalar --silencioso");
            k.SetValue("EstimatedSize", (int)((new FileInfo(App).Length + new FileInfo(Remover).Length) / 1024)); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
    }

    static void Atalho(string lnk)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
        // o WScript.Shell troca letras acentuadas em alguns idiomas do Windows: cria sem acento e renomeia
        string simples = Path.Combine(Path.GetDirectoryName(lnk), "Karaoke-novo.lnk");
        object s = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { simples }); var ts = s.GetType();
        ts.InvokeMember("TargetPath", BindingFlags.SetProperty, null, s, new object[] { App });
        ts.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, s, new object[] { Pasta });
        ts.InvokeMember("Description", BindingFlags.SetProperty, null, s, new object[] { "Gravar sua voz cantando" });
        ts.InvokeMember("Save", BindingFlags.InvokeMethod, null, s, null);
        File.Delete(lnk); File.Move(simples, lnk);
    }

    static void Desinstalar()
    {
        FecharApp();
        File.Delete(NaMesa); File.Delete(NoMenu);
        foreach (string f in new[] { "Karaoke.exe", "ultimo.txt", "ultima-gravacao.txt", "janela.txt", "erro-janela.txt" }) File.Delete(Path.Combine(Pasta, f));
        Registry.CurrentUser.DeleteSubKeyTree(Chave, false);
        // este programa nao consegue se apagar enquanto roda: o cmd espera ele fechar. rmdir sem /s so remove a pasta se ela ficou vazia
        if (File.Exists(Remover))
            Process.Start(new ProcessStartInfo("cmd.exe", "/d /c \"(for /l %i in (1,1,600) do @if exist \"" + Remover + "\" (del /q \"" + Remover + "\" 2>nul & ping -n 2 127.0.0.1 >nul)) & rmdir \"" + Pasta + "\"\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }
}
