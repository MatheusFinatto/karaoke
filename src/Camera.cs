using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.Core;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Memoria = Windows.Storage.Streams.Buffer;

[ComImport, Guid("905a0fef-bc53-11df-8c49-001e4fc686da"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IBytes { IntPtr Endereco(); }

// Uma imagem da camera (NV12), fora da memoria do .NET para nao atrapalhar o som. Volta para a pilha quando ninguem mais usa
class Quadro
{
    static readonly Stack<Quadro> livres = new Stack<Quadro>(); static int vivos;
    public Memoria Mem; public int L, A; public double Hora; int usos;
    public static Quadro Pegar(int l, int a)
    {
        uint n = (uint)(l * a * 3 / 2);
        lock (livres)
        {
            while (livres.Count > 0) { var q = livres.Pop(); if (q.L == l && q.A == a) { q.usos = 1; return q; } Marshal.ReleaseComObject(q.Mem); vivos--; }
            if (vivos >= 90) return null; // o video nao esta dando conta: pula esta imagem
            vivos++; return new Quadro { Mem = new Memoria(n) { Length = n }, L = l, A = a, usos = 1 };
        }
    }
    public Quadro Mais() { Interlocked.Increment(ref usos); return this; }
    public void Largar() { if (Interlocked.Decrement(ref usos) == 0) lock (livres) livres.Push(this); }
    public IntPtr Endereco { get { return ((IBytes)(object)Mem).Endereco(); } }
}

// Grava as imagens em mp4, sem som, com o tempo zero igual ao da voz e da musica
class Filme
{
    class Parte { public Quadro Q; public double T; }
    readonly Queue<Parte> fila = new Queue<Parte>(); readonly object trava = new object(); readonly double t0; readonly string arq;
    MediaStreamSourceSampleRequest pedido; MediaStreamSourceSampleRequestDeferral espera; bool fim; double ultimoT = -1; Quadro ultimo; Thread fio; MediaStreamSource fonte;
    public volatile string Erro; public volatile bool Parado; public int Feitos, Pulados;
    readonly double megabits; public Filme(string arquivo, double zero, double mb = 10) { arq = arquivo; t0 = zero; megabits = mb; }

    // Sem pressa: espera abrir vaga em vez de pular imagem
    public void Esperando(Quadro q, double t)
    {
        while (true)
        {
            lock (trava) { if (Erro != null) throw new Exception(Erro); if (fila.Count < 20) { if (fonte == null) { Abrir(q.L, q.A); t = 0; } Juntar(q, t); break; } }
            Thread.Sleep(2);
        }
        Servir();
    }

    public void Por(Quadro q)
    {
        lock (trava)
        {
            if (fim || Parado) return;
            double t = q.Hora - t0;
            if (fonte == null) // a primeira imagem diz o tamanho e vale desde o comeco
            {
                Abrir(q.L, q.A); Juntar(q, 0); if (t > 0.04) Juntar(q, t); return;
            }
            if (q.L != ultimo.L || q.A != ultimo.A || t - ultimoT < 0.025) return; // no maximo uns 30 por segundo
            if (fila.Count > 60) { Pulados++; return; }
            Juntar(q, t);
        }
        Servir();
    }

    void Juntar(Quadro q, double t) { fila.Enqueue(new Parte { Q = q.Mais(), T = t }); q.Mais(); if (ultimo != null) ultimo.Largar(); ultimo = q; ultimoT = t; }

    void Servir()
    {
        lock (trava)
        {
            if (pedido == null || fila.Count == 0 && !fim) return;
            pedido.Sample = Proxima(); var e = espera; pedido = null; espera = null; e.Complete();
        }
    }

    MediaStreamSample Proxima()
    {
        if (fila.Count == 0) return null;
        var p = fila.Dequeue(); var s = MediaStreamSample.CreateFromBuffer(p.Q.Mem, TimeSpan.FromSeconds(p.T)); s.Duration = TimeSpan.FromSeconds(1 / 30.0); s.KeyFrame = true;
        s.Processed += delegate { p.Q.Largar(); }; Feitos++; return s;
    }

    void Abrir(int l, int a)
    {
        var v = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, (uint)l, (uint)a); v.FrameRate.Numerator = 30; v.FrameRate.Denominator = 1;
        fonte = new MediaStreamSource(new VideoStreamDescriptor(v)) { BufferTime = TimeSpan.Zero };
        fonte.SampleRequested += delegate(MediaStreamSource o, MediaStreamSourceSampleRequestedEventArgs e)
        {
            lock (trava) { if (fila.Count > 0 || fim) e.Request.Sample = Proxima(); else { pedido = e.Request; espera = e.Request.GetDeferral(); } }
        };
        fio = new Thread(delegate()
        {
            try
            {
                File.WriteAllBytes(arq, new byte[0]); var f = WinRt.Esperar(StorageFile.GetFileFromPathAsync(arq));
                using (var saida = WinRt.Esperar(f.OpenAsync(FileAccessMode.ReadWrite)))
                {
                    var tr = new MediaTranscoder { HardwareAccelerationEnabled = true };
                    var pronto = WinRt.Esperar(tr.PrepareMediaStreamSourceTranscodeAsync(fonte, saida, WinRt.Perfil(l, a, megabits, false)));
                    if (!pronto.CanTranscode) throw new Exception("video: " + pronto.FailureReason);
                    WinRt.Esperar(pronto.TranscodeAsync(), null);
                }
            }
            catch (Exception e) { Erro = e.Message + " 0x" + e.HResult.ToString("X8"); lock (trava) { fim = true; while (fila.Count > 0) fila.Dequeue().Q.Largar(); } }
        });
        fio.IsBackground = true; fio.Priority = ThreadPriority.BelowNormal; fio.Start();
    }

    // Segura a ultima imagem ate o fim do som, mesmo se a camera caiu no meio
    public bool Terminar(double segundos)
    {
        lock (trava)
        {
            if (fonte == null) { fim = true; Erro = Erro ?? "nenhuma imagem"; return false; }
            if (!fim) for (double t = ultimoT + 0.5; ; t += 0.5) { Juntar(ultimo, Math.Min(t, Math.Max(ultimoT + 0.034, segundos))); if (t >= segundos) break; }
            fim = true;
        }
        Servir(); bool ok = fio.Join(60000) && Erro == null;
        lock (trava) { if (ultimo != null) ultimo.Largar(); ultimo = null; }
        return ok;
    }
}

static class WinRt
{
    public static void Esperar(IAsyncAction op) { while (op.Status == AsyncStatus.Started) Thread.Sleep(5); if (op.Status != AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("cancelado"); }
    public static T Esperar<T>(IAsyncOperation<T> op) { while (op.Status == AsyncStatus.Started) Thread.Sleep(5); if (op.Status != AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("cancelado"); return op.GetResults(); }
    public static void Esperar(IAsyncActionWithProgress<double> op, Action<double> anda)
    {
        if (anda != null) op.Progress = delegate(IAsyncActionWithProgress<double> o, double p) { anda(p); };
        while (op.Status == AsyncStatus.Started) Thread.Sleep(10); if (op.Status != AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("cancelado");
    }
    public static MediaEncodingProfile Perfil(int l, int a, double megabits, bool som)
    {
        var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p); double f = Math.Max(0.4, Math.Min(2, Math.Pow(l * a / 921600.0, 0.6)));
        p.Video.Width = (uint)l; p.Video.Height = (uint)a; p.Video.FrameRate.Numerator = 30; p.Video.FrameRate.Denominator = 1; p.Video.PixelAspectRatio.Numerator = p.Video.PixelAspectRatio.Denominator = 1; p.Video.Bitrate = (uint)(megabits * f * 1e6);
        if (som) p.Audio = AudioEncodingProperties.CreateAac(48000, 2, 192000); else p.Audio = null;
        return p;
    }
}

// A webcam: uma so, ligada pela chave da tela. Nada abre a camera sem a pessoa pedir
public static class Camera
{
    public static volatile int Estado; // 0 desligada, 1 abrindo, 2 mostrando imagem
    public static volatile string Falha;
    static volatile bool quer; static readonly object operacao = new object(), pintura = new object();
    static MediaCapture captura; static MediaFrameReader leitor; static Thread falsa; static volatile Filme filme; static Quadro ultimo; static ManualResetEvent primeira = new ManualResetEvent(false);
    public static bool Ligada { get { return quer; } }

    public static void Ligar() { if (quer) return; quer = true; Falha = null; Estado = 1; ThreadPool.QueueUserWorkItem(delegate { Cuidar(); }); }
    public static void Desligar() { if (!quer) return; quer = false; Estado = 0; ThreadPool.QueueUserWorkItem(delegate { Cuidar(); }); }

    static void Cuidar()
    {
        lock (operacao)
        {
            bool aberta = captura != null || falsa != null;
            if (quer && !aberta)
            {
                try { primeira.Reset(); if (EscutarMic.Teste && Environment.GetEnvironmentVariable("KARAOKE_CAMERA") != "real") AbrirFalsa(); else Abrir(); if (!primeira.WaitOne(8000)) throw new TimeoutException(); if (quer) Estado = 2; }
                catch (Exception e) { Fechar(); quer = false; Estado = 0; Falha = Explicar(e); }
            }
            else if (!quer && aberta) Fechar();
        }
    }

    static string Explicar(Exception e)
    {
        if (e is UnauthorizedAccessException) return "O Windows não deixou usar a câmera. Libere em Configurações, Privacidade, Câmera.";
        if (e is FileNotFoundException) return "Não achei nenhuma câmera. Conecte uma e ligue de novo.";
        return "A câmera não respondeu. Veja se outro programa está usando e ligue de novo.";
    }

    static void Abrir()
    {
        var aparelhos = WinRt.Esperar(MediaFrameSourceGroup.FindAllAsync()); MediaFrameSourceGroup grupo = null; string id = null;
        foreach (var g in aparelhos)
        {
            foreach (var s in g.SourceInfos) if (s.SourceKind == MediaFrameSourceKind.Color && (id == null || s.MediaStreamType == MediaStreamType.VideoRecord)) { id = s.Id; grupo = g; if (s.MediaStreamType == MediaStreamType.VideoRecord) break; }
            if (grupo != null) break;
        }
        if (grupo == null) throw new FileNotFoundException();
        bool dona = true; // dona da camera, pode escolher o formato; se outro programa ja usa, aceita o dele
        try { captura = Nova(grupo, MediaCaptureSharingMode.ExclusiveControl); } catch (UnauthorizedAccessException) { throw; } catch (Exception) { dona = false; captura = Nova(grupo, MediaCaptureSharingMode.SharedReadOnly); }
        captura.Failed += delegate { Caiu(); };
        var fonte = captura.FrameSources[id];
        if (dona)
        {
            MediaFrameFormat melhor = null; double nota = double.MinValue;
            foreach (var f in fonte.SupportedFormats)
            {
                double fps = f.FrameRate.Denominator == 0 ? 0 : (double)f.FrameRate.Numerator / f.FrameRate.Denominator, area = (double)f.VideoFormat.Width * f.VideoFormat.Height;
                double n = -Math.Abs(Math.Log(Math.Max(1, area) / 921600)) - (fps < 24 ? 3 : fps > 31 ? 0.2 : 0); if (n > nota) { nota = n; melhor = f; } // perto de 1280x720, 30 por segundo
            }
            if (melhor != null) try { WinRt.Esperar(fonte.SetFormatAsync(melhor)); } catch (Exception) { }
        }
        leitor = WinRt.Esperar(captura.CreateFrameReaderAsync(fonte, MediaEncodingSubtypes.Nv12));
        leitor.FrameArrived += Chegou;
        var r = WinRt.Esperar(leitor.StartAsync()); if (r != MediaFrameReaderStartStatus.Success) throw new Exception("camera: " + r);
    }

    static MediaCapture Nova(MediaFrameSourceGroup g, MediaCaptureSharingMode modo)
    {
        var c = new MediaCapture();
        try { WinRt.Esperar(c.InitializeAsync(new MediaCaptureInitializationSettings { SourceGroup = g, SharingMode = modo, MemoryPreference = MediaCaptureMemoryPreference.Cpu, StreamingCaptureMode = StreamingCaptureMode.Video })); return c; }
        catch (Exception) { c.Dispose(); throw; }
    }

    static void Chegou(MediaFrameReader l, MediaFrameArrivedEventArgs e)
    {
        try
        {
            using (var f = l.TryAcquireLatestFrame())
            {
                if (f == null || f.VideoMediaFrame == null) return;
                using (var b = f.VideoMediaFrame.SoftwareBitmap)
                {
                    if (b == null) return;
                    var q = Quadro.Pegar(b.PixelWidth & ~1, b.PixelHeight & ~1); if (q == null) return;
                    b.CopyToBuffer(q.Mem); double agora = Gravador.Agora(), t = f.SystemRelativeTime.HasValue ? f.SystemRelativeTime.Value.TotalSeconds : agora;
                    q.Hora = Math.Abs(t - agora) < 1 ? t : agora; Receber(q);
                }
            }
        }
        catch (Exception) { } // camera fechando
    }

    static void Receber(Quadro q)
    {
        var f = filme; if (f != null) f.Por(q);
        lock (pintura) { if (ultimo != null) ultimo.Largar(); ultimo = q; }
        primeira.Set();
    }

    static void Caiu() { if (!quer) return; quer = false; Estado = 0; Falha = "A câmera parou. O som não foi afetado."; ThreadPool.QueueUserWorkItem(delegate { Cuidar(); }); }

    static void Fechar()
    {
        var l = leitor; var c = captura; leitor = null; captura = null; falsa = null;
        if (l != null) { try { l.FrameArrived -= Chegou; WinRt.Esperar(l.StopAsync()); l.Dispose(); } catch (Exception) { } }
        if (c != null) try { c.Dispose(); } catch (Exception) { }
        lock (pintura) { if (ultimo != null) ultimo.Largar(); ultimo = null; }
    }

    // Camera de mentira para os testes: clara nos segundos pares do relogio do PC, escura nos impares
    static void AbrirFalsa()
    {
        string modo = Environment.GetEnvironmentVariable("KARAOKE_CAMERA"); if (string.IsNullOrEmpty(modo)) throw new FileNotFoundException();
        double cai = EscutarMic.Numero("KARAOKE_FALHA_CAMERA"); Thread eu = null;
        eu = falsa = new Thread(delegate()
        {
            const int L = 1280, A = 720; var linha = new byte[L * A * 3 / 2]; double ini = Gravador.Agora();
            while (falsa == eu)
            {
                var q = Quadro.Pegar(L, A); q.Hora = Gravador.Agora(); bool clara = (long)Math.Floor(q.Hora) % 2 == 0;
                for (int i = 0; i < L * A; i++) linha[i] = (byte)(clara ? 220 : 40); for (int i = L * A; i < linha.Length; i++) linha[i] = 128;
                int x = (int)(q.Hora * 300) % (L - 40); for (int y = 300; y < 420; y++) for (int k = 0; k < 40; k++) linha[y * L + x + k] = 128;
                Marshal.Copy(linha, 0, q.Endereco, linha.Length); Receber(q); Thread.Sleep(25);
                if (cai > 0 && Gravador.Agora() - ini > cai) { Caiu(); return; }
            }
        });
        eu.IsBackground = true; eu.Start();
    }

    // Copia a imagem mais nova, encolhida e espelhada, para a previa. Devolve a hora dela (0 = nenhuma)
    static byte[] nv = new byte[0];
    public static double Previa(int[] saida, int l, int a, double jaVista)
    {
        Quadro q; lock (pintura) { if (ultimo == null || ultimo.Hora == jaVista) return jaVista; q = ultimo.Mais(); }
        try
        {
            int n = q.L * q.A * 3 / 2; if (nv.Length != n) nv = new byte[n]; Marshal.Copy(q.Endereco, nv, 0, n);
            double e = Math.Max((double)q.L / l, (double)q.A / a), ox = (l - q.L / e) / 2, oy = (a - q.A / e) / 2; // inteira, com faixas se for de pe
            for (int y = 0; y < a; y++)
            {
                int sy = (int)((y - oy) * e); for (int x = 0; x < l; x++)
                {
                    int sx = q.L - 1 - (int)((x - ox) * e); if (sy < 0 || sy >= q.A || sx < 0 || sx >= q.L) { saida[y * l + x] = unchecked((int)0xFF1B1B1B); continue; }
                    int c = (nv[sy * q.L + sx] - 16) * 298, uv = q.L * q.A + sy / 2 * q.L + (sx & ~1), u = nv[uv] - 128, v = nv[uv + 1] - 128;
                    saida[y * l + x] = unchecked((int)0xFF000000) | Cor(c + 459 * v) << 16 | Cor(c - 55 * u - 136 * v) << 8 | Cor(c + 541 * u);
                }
            }
            return q.Hora;
        }
        finally { q.Largar(); }
    }
    static int Cor(int v) { v = v + 128 >> 8; return v < 0 ? 0 : v > 255 ? 255 : v; }

    // Espera a camera terminar de abrir, para a gravacao nao comecar sem imagem
    public static bool Pronta() { for (int i = 0; i < 180 && quer && Estado == 1; i++) Thread.Sleep(50); return Estado == 2; }

    const string FAZENDO = "video-gravando.mp4"; public const string PRONTO = "video.mp4"; static string pastaFilme;
    public static void Filmar(string pasta, double zero)
    {
        pastaFilme = pasta; var f = new Filme(Path.Combine(pasta, FAZENDO), zero);
        lock (pintura) if (ultimo != null) f.Por(ultimo);
        filme = f;
    }
    public static void Segurar() { var f = filme; if (f != null) f.Parado = true; } // o som acabou: nao entra mais imagem
    // Fecha o video do tamanho do som. Falso se havia um video e ele nao deu certo
    public static bool PararFilme(double segundos)
    {
        var f = filme; if (f == null) return true; filme = null; string de = Path.Combine(pastaFilme, FAZENDO);
        bool ok = f.Terminar(segundos);
        if (ok) try { File.Move(de, Path.Combine(pastaFilme, PRONTO)); } catch (Exception) { ok = false; }
        Resumo = "video " + f.Feitos + " imagens, " + f.Pulados + " puladas, erro: " + (f.Erro ?? "nenhum");
        return ok;
    }
    public static string Resumo;

    // Junta o video com o som ja ajustado. Atraso em ms, igual ao da voz: positivo = mais tarde
    public static void Juntar(string video, string wav, string saida, int atraso, Action<double> anda) { Juntar(video, wav, saida, atraso, anda, null); }
    public static void Juntar(string video, string wav, string saida, int atraso, Action<double> anda, Cortes cortes)
    {
        var clipe = WinRt.Esperar(MediaClip.CreateFromFileAsync(WinRt.Esperar(StorageFile.GetFileFromPathAsync(video))));
        var som = WinRt.Esperar(BackgroundAudioTrack.CreateFromFileAsync(WinRt.Esperar(StorageFile.GetFileFromPathAsync(wav))));
        var tudo = new MediaComposition(); double dura = clipe.OriginalDuration.TotalSeconds, semImagem = 0; int n = cortes == null ? 1 : cortes.De.Length; bool fim = cortes != null && cortes.FimCortado;
        double tudoMs = 0;
        for (int k = 0; k < n; k++)
        {
            double a = (cortes == null ? 0 : cortes.De[k] / 48000.0) - atraso / 1000.0, b = k == n - 1 && !fim ? dura : Math.Min(dura, cortes.Ate[k] / 48000.0 - atraso / 1000.0);
            if (a < 0) { double q = Math.Min(0, b) - a; semImagem += q; a += q; } // a imagem ainda nao comecou: o som comeca junto com ela
            if (b - a < 0.02) continue;
            var c = clipe.Clone(); c.TrimTimeFromStart = TimeSpan.FromSeconds(a); c.TrimTimeFromEnd = TimeSpan.FromSeconds(Math.Max(0, dura - b)); tudo.Clips.Add(c); tudoMs += b - a;
        }
        var preto = new Windows.UI.Color { A = 255 }; if (tudo.Clips.Count == 0) throw new Exception("sem imagem nesse trecho");
        if (semImagem > 0.45) { tudo.Clips.Insert(0, MediaClip.CreateFromColor(preto, TimeSpan.FromSeconds(semImagem))); tudoMs += semImagem; semImagem = 0; } // imagem bem mais tarde: nao perde o comeco da musica
        double falta = som.OriginalDuration.TotalSeconds - semImagem - tudoMs; if (falta > 0.25 || fim) tudo.Clips.Add(MediaClip.CreateFromColor(preto, TimeSpan.FromSeconds(Math.Max(0.1, falta)))); // tela preta enquanto o eco termina, sem mostrar o que foi cortado
        som.TrimTimeFromStart = TimeSpan.FromSeconds(semImagem); tudo.BackgroundAudioTracks.Add(som);
        var v = clipe.GetVideoEncodingProperties(); File.WriteAllBytes(saida, new byte[0]);
        var op = tudo.RenderToFileAsync(WinRt.Esperar(StorageFile.GetFileFromPathAsync(saida)), MediaTrimmingPreference.Precise, WinRt.Perfil((int)v.Width, (int)v.Height, 8, true));
        op.Progress = delegate(IAsyncOperationWithProgress<TranscodeFailureReason, double> o, double p) { if (anda != null) anda(p); };
        while (op.Status == AsyncStatus.Started) Thread.Sleep(20);
        if (op.Status != AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("cancelado");
        if (op.GetResults() != TranscodeFailureReason.None) throw new Exception("video: " + op.GetResults());
    }
}
