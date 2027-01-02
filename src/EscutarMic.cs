using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Toca o proprio microfone com pouco atraso (para cantar) e grava voz.wav e musica.wav em Musicas\Karaoke
// Le o microfone padrao e manda direto para a saida padrao, no menor periodo que o Windows permitir.
// O microfone e compartilhado: ligacoes, Discord e jogos continuam ouvindo. So o "Menor delay", que comeca sempre desligado, tranca o microfone.

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int OpenPropertyStore();
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints();
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDeviceEnumerator { }

[StructLayout(LayoutKind.Sequential)]
struct PropsCliente { public int tamanho; public int offload; public int categoria; public int opcoes; }

[ComImport, Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient3
{
    [PreserveSig] int Initialize(int modo, int flags, long duracao, long periodo, IntPtr formato, IntPtr sessao);
    [PreserveSig] int GetBufferSize(out uint quadros);
    [PreserveSig] int GetStreamLatency(out long latencia);
    [PreserveSig] int GetCurrentPadding(out uint quadros);
    [PreserveSig] int IsFormatSupported(int modo, IntPtr formato, IntPtr proximo);
    [PreserveSig] int GetMixFormat(out IntPtr formato);
    [PreserveSig] int GetDevicePeriod(out long padrao, out long minimo);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr evento);
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int IsOffloadCapable(int categoria, out int capaz);
    [PreserveSig] int SetClientProperties(ref PropsCliente p);
    [PreserveSig] int GetBufferSizeLimits(IntPtr formato, int evento, out long min, out long max);
    [PreserveSig] int GetSharedModeEnginePeriod(IntPtr formato, out uint padrao, out uint fundamental, out uint min, out uint max);
    [PreserveSig] int GetCurrentSharedModeEnginePeriod(out IntPtr formato, out uint periodo);
    [PreserveSig] int InitializeSharedAudioStream(int flags, uint periodo, IntPtr formato, IntPtr sessao);
}

[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioRenderClient
{
    [PreserveSig] int GetBuffer(uint quadros, out IntPtr dados);
    [PreserveSig] int ReleaseBuffer(uint quadros, int flags);
}

[ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioCaptureClient
{
    [PreserveSig] int GetBuffer(out IntPtr dados, out uint quadros, out int flags, out ulong posicao, out ulong qpc);
    [PreserveSig] int ReleaseBuffer(uint quadros);
    [PreserveSig] int GetNextPacketSize(out uint quadros);
}

[ComImport, Guid("CD63314F-3FBA-4A1B-812C-EF96358728E7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClock
{
    [PreserveSig] int GetFrequency(out ulong f);
    [PreserveSig] int GetPosition(out ulong pos, out ulong qpc);
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
struct PROPERTYKEY { public Guid fmtid; public uint pid; }

[StructLayout(LayoutKind.Explicit, Size = 24)]
struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public short boolVal; [FieldOffset(8)] public long dados; }

// Interface interna do Windows, a mesma que o painel de som usa.
[ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig
{
    [PreserveSig] int GetMixFormat();
    [PreserveSig] int GetDeviceFormat();
    [PreserveSig] int ResetDeviceFormat();
    [PreserveSig] int SetDeviceFormat();
    [PreserveSig] int GetProcessingPeriod();
    [PreserveSig] int SetProcessingPeriod();
    [PreserveSig] int GetShareMode();
    [PreserveSig] int SetShareMode();
    [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PROPERTYKEY chave, out PROPVARIANT valor);
    [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PROPERTYKEY chave, ref PROPVARIANT valor);
}

[ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
class PolicyConfigClient { }

class Fluxo
{
    public string id = "";
    public IAudioClient3 cliente;
    public int canais, taxa;
    public uint periodo, buffer, padrao, minimo;
    public bool cru, exclusivo;
    readonly System.Collections.Generic.List<object> servicos = new System.Collections.Generic.List<object>();
    public AutoResetEvent evento = new AutoResetEvent(false);

    static void Ok(int hr, string onde) { if (hr != 0) throw new Exception(onde + " 0x" + hr.ToString("X8")); }

    public static string IdPadrao(int fluxo)
    {
        IMMDevice d; string id;
        var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        if (e.GetDefaultAudioEndpoint(fluxo, 0, out d) != 0) return "";
        d.GetId(out id);
        return id;
    }

    // fluxo: 0 = saida, 1 = microfone
    public static Fluxo Abrir(int fluxo)
    {
        try { return Abrir(fluxo, true, 0); } catch (Exception) { return Abrir(fluxo, false, 0); }
    }

    static Fluxo Abrir(int fluxo, bool cru, uint imposto)
    {
        var f = new Fluxo();
        IMMDevice d; object o;
        Ok(((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(fluxo, 0, out d), "dispositivo");
        d.GetId(out f.id);
        Guid iid = typeof(IAudioClient3).GUID;
        Ok(d.Activate(ref iid, 23, IntPtr.Zero, out o), "Activate");
        f.cliente = (IAudioClient3)o;
        if (cru) // pula os efeitos do Windows/driver, que somam atraso
        {
            var p = new PropsCliente { tamanho = 16, opcoes = 1 };
            Ok(f.cliente.SetClientProperties(ref p), "modo cru");
        }
        f.cru = cru;
        IntPtr fmt;
        Ok(f.cliente.GetMixFormat(out fmt), "formato");
        int tag = (ushort)Marshal.ReadInt16(fmt, 0), bits = Marshal.ReadInt16(fmt, 14);
        f.canais = Marshal.ReadInt16(fmt, 2);
        f.taxa = Marshal.ReadInt32(fmt, 4);
        if (bits != 32 || !(tag == 3 || (tag == 0xFFFE && Marshal.ReadInt32(fmt, 24) == 3))) throw new Exception("formato nao e float");
        uint fund, max;
        Ok(f.cliente.GetSharedModeEnginePeriod(fmt, out f.padrao, out fund, out f.minimo, out max), "periodo");
        f.periodo = imposto > 0 ? imposto : f.minimo;
        int hr = f.cliente.InitializeSharedAudioStream(0x40000, f.periodo, fmt, IntPtr.Zero);
        if (hr == unchecked((int)0x88890028) && imposto == 0) // outro programa ja fixou o tamanho do bloco: usa o mesmo
        {
            IntPtr fmt2; uint atual;
            Ok(f.cliente.GetCurrentSharedModeEnginePeriod(out fmt2, out atual), "periodo atual");
            Marshal.FreeCoTaskMem(fmt2); Marshal.FreeCoTaskMem(fmt); Marshal.FinalReleaseComObject(f.cliente);
            return Abrir(fluxo, cru, atual);
        }
        Ok(hr, "abrir " + (fluxo == 0 ? "saida" : "mic"));
        Marshal.FreeCoTaskMem(fmt);
        Ok(f.cliente.GetBufferSize(out f.buffer), "buffer");
        Ok(f.cliente.SetEventHandle(f.evento.SafeWaitHandle.DangerousGetHandle()), "evento");
        return f;
    }

    // Mic so para este programa: blocos de ~3 ms em vez de 10. Nenhum outro app ouve o mic enquanto isso.
    public static Fluxo AbrirMicExclusivo()
    {
        long periodo = 0;
        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            var f = new Fluxo { exclusivo = true, canais = 1, taxa = 48000 };
            IMMDevice d; object o;
            Ok(((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(1, 0, out d), "dispositivo");
            d.GetId(out f.id);
            Guid iid = typeof(IAudioClient3).GUID;
            Ok(d.Activate(ref iid, 23, IntPtr.Zero, out o), "Activate");
            f.cliente = (IAudioClient3)o;
            long padrao, minimo;
            Ok(f.cliente.GetDevicePeriod(out padrao, out minimo), "periodo");
            if (periodo == 0) periodo = minimo;
            IntPtr fmt = Marshal.AllocCoTaskMem(18); // PCM 16 bits, 1 canal, 48 kHz
            Marshal.WriteInt16(fmt, 0, 1); Marshal.WriteInt16(fmt, 2, 1); Marshal.WriteInt32(fmt, 4, f.taxa);
            Marshal.WriteInt32(fmt, 8, f.taxa * 2); Marshal.WriteInt16(fmt, 12, 2); Marshal.WriteInt16(fmt, 14, 16); Marshal.WriteInt16(fmt, 16, 0);
            int hr = f.cliente.Initialize(1, 0x40000, periodo, periodo, fmt, IntPtr.Zero);
            Marshal.FreeCoTaskMem(fmt);
            if (hr == unchecked((int)0x88890019) && tentativa == 0) // tamanho desalinhado: usa o que o driver sugerir
            {
                uint n; Ok(f.cliente.GetBufferSize(out n), "buffer");
                periodo = (long)(1e7 * n / f.taxa + 0.5);
                Marshal.FinalReleaseComObject(f.cliente);
                continue;
            }
            Ok(hr, "exclusivo");
            Ok(f.cliente.GetBufferSize(out f.buffer), "buffer");
            f.periodo = f.minimo = f.buffer; f.padrao = (uint)(padrao * f.taxa / 10000000);
            Ok(f.cliente.SetEventHandle(f.evento.SafeWaitHandle.DangerousGetHandle()), "evento");
            return f;
        }
        throw new Exception("exclusivo");
    }

    // Solta tudo na hora; senao o microfone continuaria preso para os outros apps
    public void Fechar()
    {
        cliente.Stop();
        foreach (object o in servicos) Marshal.FinalReleaseComObject(o);
        Marshal.FinalReleaseComObject(cliente);
        evento.Dispose();
    }

    public object Servico(Type t)
    {
        object o; Guid g = t.GUID;
        Ok(cliente.GetService(ref g, out o), t.Name);
        servicos.Add(o);
        return o;
    }
}

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    [PreserveSig] int Initialize(int modo, int flags, long duracao, long periodo, IntPtr formato, IntPtr sessao);
    [PreserveSig] int GetBufferSize(out uint quadros);
    [PreserveSig] int GetStreamLatency(out long latencia);
    [PreserveSig] int GetCurrentPadding(out uint quadros);
    [PreserveSig] int IsFormatSupported(int modo, IntPtr formato, IntPtr proximo);
    [PreserveSig] int GetMixFormat(out IntPtr formato);
    [PreserveSig] int GetDevicePeriod(out long padrao, out long minimo);
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    [PreserveSig] int Reset();
    [PreserveSig] int SetEventHandle(IntPtr evento);
    [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IOperacaoAtivar { [PreserveSig] int GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }

[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAoAtivar { [PreserveSig] int ActivateCompleted(IOperacaoAtivar op); }

[ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAgileObject { }

[ComVisible(true)]
public class AoAtivar : IAoAtivar, IAgileObject
{
    internal readonly ManualResetEvent pronto = new ManualResetEvent(false);
    int IAoAtivar.ActivateCompleted(IOperacaoAtivar op) { pronto.Set(); return 0; }
}

// Grava a voz (vinda do microfone que ja esta aberto) e o som do PC sem este programa, na mesma linha do tempo.
// Com um fundo (cantar por cima), a musica e o proprio fundo, no horario em que cada pedaco sai no fone; o som do PC fica de fora.
class Gravador
{
    [DllImport("mmdevapi.dll", ExactSpelling = true)]
    static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string caminho, ref Guid iid, IntPtr parametros, IAoAtivar aviso, out IOperacaoAtivar op);

    // Uma trilha 16 bits que vai direto para o disco e guarda os horarios para acertar a sincronia
    class Trilha
    {
        public FileStream arq; public int canais, taxa; public long quadros; public double t0;
        double fimAnterior, primeiroT = -1, ultimoT; long primeiroQ, ultimoQ; public int buracos, pico;
        byte[] bytes = new byte[0];

        public void Por(short[] a, int inicio, int n, double t)
        {
            if (primeiroT < 0)
            {
                int corta = t < t0 ? (int)Math.Min(n, Math.Round((t0 - t) * taxa)) : 0;
                inicio += corta * canais; n -= corta; t += (double)corta / taxa;
                if (n <= 0) return;
                Silencio((long)Math.Round(Math.Max(0, t - t0) * taxa));
                primeiroT = t; primeiroQ = quadros;
            }
            else if (t - fimAnterior > 0.020) { buracos++; Silencio((long)Math.Round((t - fimAnterior) * taxa)); }
            ultimoT = t; ultimoQ = quadros; fimAnterior = t + (double)n / taxa;
            int b = n * canais * 2;
            if (bytes.Length < b) bytes = new byte[b];
            Buffer.BlockCopy(a, inicio * 2, bytes, 0, b);
            for (int i = 0; i < n * canais; i++) { int v = Math.Abs((int)a[inicio + i]); if (v > pico) pico = v; if (canais == 2 && v > EscutarMic.nivelMusica) EscutarMic.nivelMusica = v; }
            arq.Write(bytes, 0, b);
            quadros += n;
        }

        void Silencio(long n)
        {
            var z = new byte[4800 * canais * 2];
            for (long r = n; r > 0; r -= 4800) arq.Write(z, 0, (int)Math.Min(r, 4800) * canais * 2);
            quadros += n;
        }

        // Quadros por segundo de verdade, medidos pelo relogio do PC
        public double TaxaReal()
        {
            double d = ultimoT - primeiroT;
            if (primeiroT < 0 || d < 20) return taxa;
            double r = (ultimoQ - primeiroQ) / d;
            return Math.Abs(r / taxa - 1) < 0.001 ? r : taxa;
        }
    }

    public static double Agora() { return (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency; }

    const int TAM = 1 << 20; // ~20 s de folga para o disco
    readonly short[] anel = new short[TAM];
    long escrito, lido;
    readonly object trava = new object();
    readonly System.Collections.Generic.Queue<double[]> pacotes = new System.Collections.Generic.Queue<double[]>(8192);
    volatile bool parar;
    volatile int taxaMic;
    Thread fio;
    public readonly ManualResetEvent iniciou = new ManualResetEvent(false);
    public string pasta, erro; public double zero, segundos; // zero: hora do PC em que voz e musica comecam

    // Chamado pela linha de audio: so copia para a memoria
    public void Voz(float[] a, int n, int canais, int taxa, ulong qpc)
    {
        if (parar || !iniciou.WaitOne(0)) return;
        lock (trava)
        {
            if (escrito - lido + n > TAM) return;
            taxaMic = taxa;
            for (int i = 0; i < n; i++) anel[(int)(escrito++ & (TAM - 1))] = (short)Math.Max(-32768, Math.Min(32767, a[i * canais] * 32768f));
            pacotes.Enqueue(new[] { n, qpc / 1e7 });
        }
    }

    // Cantar por cima: a linha de audio toca o fundo (48 kHz, estereo) e anota o que tocou e quando; o disco fica para o outro fio
    public short[] fundo; public volatile bool acabou; double ondeFundo;
    readonly System.Collections.Generic.Queue<double[]> tocados = new System.Collections.Generic.Queue<double[]>(8192);
    public void Fundo(float[] sai, int n, int canais, int taxa, double ouvido)
    {
        if (parar) return;
        long de = (long)ondeFundo, total = fundo.Length / 2; double passo = 48000.0 / taxa;
        for (int i = 0; i < n; i++, ondeFundo += passo)
        {
            long b = (long)ondeFundo; if (b + 1 >= total) continue;
            float t = (float)(ondeFundo - b), e = (fundo[b * 2] * (1 - t) + fundo[b * 2 + 2] * t) / 32768f, d = (fundo[b * 2 + 1] * (1 - t) + fundo[b * 2 + 3] * t) / 32768f;
            if (canais == 1) sai[i] = Math.Max(-1f, Math.Min(1f, sai[i] + (e + d) / 2));
            else { sai[i * canais] = Math.Max(-1f, Math.Min(1f, sai[i * canais] + e)); sai[i * canais + 1] = Math.Max(-1f, Math.Min(1f, sai[i * canais + 1] + d)); }
        }
        long ate = (long)ondeFundo;
        lock (trava) tocados.Enqueue(new[] { de, ate - de, ouvido });
        if (!acabou && ate > total + 14400) { acabou = true; EscutarMic.Pedir(6); } // tocou tudo: para sozinho
    }

    public void Comecar() { fio = new Thread(Rodar); fio.IsBackground = true; fio.Priority = ThreadPriority.AboveNormal; fio.Start(); }
    public bool Terminar() { parar = true; return fio.Join(60000) && erro == null; }

    static void Ok(int hr, string onde) { if (hr != 0) throw new Exception(onde + " 0x" + hr.ToString("X8")); }

    static IAudioClient AbrirSomDoPc()
    {
        IntPtr par = Marshal.AllocCoTaskMem(12), pv = Marshal.AllocCoTaskMem(24);
        Marshal.WriteInt32(par, 0, 1); // captura por processo
        Marshal.WriteInt32(par, 4, System.Diagnostics.Process.GetCurrentProcess().Id);
        Marshal.WriteInt32(par, 8, 1); // tudo MENOS este processo
        for (int i = 0; i < 24; i += 4) Marshal.WriteInt32(pv, i, 0);
        Marshal.WriteInt16(pv, 0, 65); Marshal.WriteInt32(pv, 8, 12); Marshal.WriteIntPtr(pv, 16, par);
        var aviso = new AoAtivar(); IOperacaoAtivar op; Guid iid = typeof(IAudioClient).GUID;
        Ok(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, pv, aviso, out op), "som do PC");
        if (!aviso.pronto.WaitOne(5000)) throw new Exception("som do PC nao respondeu");
        int hr; object o;
        Ok(op.GetActivateResult(out hr, out o), "som do PC"); Ok(hr, "som do PC");
        Marshal.FreeCoTaskMem(par); Marshal.FreeCoTaskMem(pv);
        return (IAudioClient)o;
    }

    void Rodar()
    {
        IAudioClient pc = null; IAudioCaptureClient cap = null;
        Trilha voz = null, mus = null;
        var evento = new AutoResetEvent(false);
        string cru = null;
        try
        {
            if (fundo == null)
            {
            pc = AbrirSomDoPc();
            IntPtr fmt = Marshal.AllocCoTaskMem(18); // 48 kHz, estereo, 16 bits
            Marshal.WriteInt16(fmt, 0, 1); Marshal.WriteInt16(fmt, 2, 2); Marshal.WriteInt32(fmt, 4, 48000); Marshal.WriteInt32(fmt, 8, 192000);
            Marshal.WriteInt16(fmt, 12, 4); Marshal.WriteInt16(fmt, 14, 16); Marshal.WriteInt16(fmt, 16, 0);
            Ok(pc.Initialize(0, unchecked((int)0x88060000), 2000000, 0, fmt, IntPtr.Zero), "abrir som do PC");
            Marshal.FreeCoTaskMem(fmt);
            Ok(pc.SetEventHandle(evento.SafeWaitHandle.DangerousGetHandle()), "evento");
            object o; Guid g = typeof(IAudioCaptureClient).GUID;
            Ok(pc.GetService(ref g, out o), "captura"); cap = (IAudioCaptureClient)o;
            }

            pasta = Path.Combine(EscutarMic.PastaKaraoke(), DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
            Directory.CreateDirectory(pasta);
            cru = Path.Combine(pasta, "voz.tmp");
            voz = new Trilha { canais = 1, taxa = 48000, arq = new FileStream(cru, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 16) };
            mus = new Trilha { canais = 2, taxa = 48000, arq = new FileStream(Path.Combine(pasta, "musica.wav"), FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 16) };
            Cabecalho(mus.arq, 2, 0);

            if (pc != null) Ok(pc.Start(), "iniciar som do PC");
            voz.t0 = mus.t0 = zero = Agora();
            iniciou.Set();
            var a = new short[48000 * 2]; var v = new short[TAM];
            double falhaEm = EscutarMic.Teste ? EscutarMic.Numero("KARAOKE_FALHA_DISCO") : 0, ultimoDisco = Agora();
            while (true)
            {
                bool ultima = parar;
                evento.WaitOne(20);
                if (falhaEm > 0 && Agora() - mus.t0 > falhaEm) throw new IOException("teste de disco", unchecked((int)0x80070070));
                if (Agora() - ultimoDisco > 1) { ultimoDisco = Agora(); voz.arq.Flush(); mus.arq.Flush(); } // se o app cair, perde no maximo 1 s
                uint prox; int hr = 0;
                while (cap != null && (hr = cap.GetNextPacketSize(out prox)) == 0 && prox > 0)
                {
                    IntPtr dados; uint n; int fl; ulong pos, qpc;
                    Ok(cap.GetBuffer(out dados, out n, out fl, out pos, out qpc), "som do PC");
                    if (a.Length < n * 2) a = new short[n * 2];
                    if ((fl & 2) != 0) Array.Clear(a, 0, (int)n * 2); else Marshal.Copy(dados, a, 0, (int)n * 2);
                    cap.ReleaseBuffer(n);
                    mus.Por(a, 0, (int)n, qpc > 0 ? qpc / 1e7 : Agora() - n / 48000.0);
                }
                Ok(hr, "som do PC");
                while (fundo != null)
                {
                    double[] p;
                    lock (trava) { if (tocados.Count == 0) break; p = tocados.Dequeue(); }
                    int n = (int)p[1]; long de = (long)p[0] * 2, tem = Math.Max(0, Math.Min(n * 2, fundo.Length - de));
                    if (a.Length < n * 2) a = new short[n * 2];
                    Array.Clear(a, 0, n * 2); if (tem > 0) Array.Copy(fundo, de, a, 0, tem);
                    mus.Por(a, 0, n, p[2]);
                }
                while (true)
                {
                    double[] p;
                    lock (trava)
                    {
                        if (pacotes.Count == 0) break;
                        p = pacotes.Dequeue();
                        for (int i = 0; i < (int)p[0]; i++) v[i] = anel[(int)(lido++ & (TAM - 1))];
                    }
                    voz.taxa = taxaMic;
                    voz.Por(v, 0, (int)p[0], p[1]);
                }
                if (ultima) break;
            }
        }
        catch (Exception ex) { erro = ex.Message + " 0x" + ex.HResult.ToString("X8"); EscutarMic.Pedir(5); }
        try
        {
            if (pc != null) pc.Stop();
            if (mus != null) { segundos = mus.quadros / 48000.0; Cabecalho(mus.arq, 2, mus.quadros); mus.arq.Dispose(); }
            double p = 1;
            if (voz != null)
            {
                p = voz.TaxaReal() / mus.TaxaReal(); // mic e placa de som tem relogios diferentes
                voz.arq.Dispose();
                GravarVoz(cru, Path.Combine(pasta, "voz.wav"), p);
                File.Delete(cru);
            }
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ultima-gravacao.txt"), string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}\r\nerro: {1}\r\nvoz {2:F2}s pico {3:F4} buracos {4}\r\nmusica {5:F2}s pico {6:F4} buracos {7}\r\ncorrecao de relogio {8:F1} ppm\r\n", pasta, erro ?? "nenhum",
                voz == null ? 0 : (double)voz.quadros / voz.taxa, voz == null ? 0 : voz.pico / 32768.0, voz == null ? 0 : voz.buracos,
                mus == null ? 0 : mus.quadros / 48000.0, mus == null ? 0 : mus.pico / 32768.0, mus == null ? 0 : mus.buracos, (p * 48000 / (voz == null ? 48000 : voz.taxa) - 1) * 1e6));
        }
        catch (Exception ex) { erro = erro ?? ex.Message; } // se algo falhar aqui, o voz.tmp fica na pasta
        if (cap != null) Marshal.FinalReleaseComObject(cap);
        if (pc != null) Marshal.FinalReleaseComObject(pc);
        evento.Dispose();
    }

    // Uma pasta com voz.tmp e uma gravacao que nao chegou a ser fechada (queda, desligamento, disco cheio)
    public static bool Recuperar(string pasta)
    {
        string cru = Path.Combine(pasta, "voz.tmp"), mus = Path.Combine(pasta, "musica.wav");
        if (!File.Exists(cru)) return false;
        long nv = new FileInfo(cru).Length / 2, nm = 0;
        if (File.Exists(mus)) nm = Math.Max(0, new FileInfo(mus).Length - 44) / 4;
        if (nv < 24000 && nm < 24000) return false; // menos de meio segundo
        using (var f = new FileStream(cru, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } // ainda em uso por outro? entao da erro e fica para depois
        if (nm == 0) nm = nv;
        using (var f = new FileStream(mus, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)) { f.SetLength(44 + nm * 4); Cabecalho(f, 2, nm); }
        double taxa = 48000, perto = double.MaxValue; // as duas trilhas comecam juntas, entao os tamanhos dizem a taxa do mic
        foreach (double t in new double[] { 48000, 44100, 32000, 16000 }) { double e = Math.Abs(48000.0 * nv / nm - t); if (e < perto) { perto = e; taxa = t; } }
        GravarVoz(cru, Path.Combine(pasta, "voz.wav"), taxa / 48000);
        File.Delete(cru);
        return true;
    }

    static void Cabecalho(FileStream f, short canais, long quadros)
    {
        f.Flush(); f.Position = 0;
        var w = new BinaryWriter(f); uint dados = (uint)Math.Min(quadros * canais * 2, 0xFFFFFF00L);
        w.Write(0x46464952); w.Write(dados + 36); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write(canais);
        w.Write(48000); w.Write(48000 * canais * 2); w.Write((short)(canais * 2)); w.Write((short)16); w.Write(0x61746164); w.Write(dados);
        w.Flush();
    }

    static void GravarVoz(string de, string para, double p)
    {
        byte[] b = File.ReadAllBytes(de);
        var x = new short[b.Length / 2]; Buffer.BlockCopy(b, 0, x, 0, x.Length * 2);
        long n = (long)(x.Length / p);
        using (var f = new FileStream(para, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 16))
        {
            Cabecalho(f, 1, n);
            var w = new BinaryWriter(f);
            for (long i = 0; i < n; i++)
            {
                double q = i * p; long k = (long)q; double t = q - k;
                double a0 = k > 0 ? x[k - 1] : 0, a1 = k < x.Length ? x[k] : 0, a2 = k + 1 < x.Length ? x[k + 1] : 0, a3 = k + 2 < x.Length ? x[k + 2] : 0;
                double r = a1 + 0.5 * t * (a2 - a0 + t * (2 * a0 - 5 * a1 + 4 * a2 - a3 + t * (3 * (a1 - a2) + a3 - a0)));
                w.Write((short)Math.Max(-32768, Math.Min(32767, Math.Round(r))));
            }
            w.Flush();
        }
    }
}

public static partial class EscutarMic
{
    // Estado que a janela mostra
    public static volatile int nivelVoz, nivelMusica; // picos desde a ultima leitura, 0 a 32768
    public static volatile float volumeOuvir = 1f;
    static volatile bool menorDelay; public static volatile bool micTrancado; // o que a pessoa pediu e o que de fato aconteceu
    public static bool MenorDelay { get { return menorDelay; } set { if (menorDelay == value) return; menorDelay = value; trocouDispositivo = true; } } // reabre o microfone no outro modo
    public static volatile int fase; // 0 parado, 1 preparando, 2 gravando, 3 salvando
    public static volatile string falha;
    public static long inicioGravacao;
    static uint fioPrincipal;
    static volatile Janela janela;
    public static volatile bool mudo; // ouvir a voz desligado no meio de uma gravacao
    public static volatile int recuperadas;
    static volatile string micGravacao, ultimoErro;
    public static bool Ligado { get { return ligado; } }
    public static bool MicVivo { get { return capturando; } }
    public static readonly bool Teste = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("KARAOKE_PASTA"));
    static readonly string NOME = Teste ? "TesteMic-" + Environment.GetEnvironmentVariable("KARAOKE_PASTA").GetHashCode() + "-" : "EscutarMic-";
    public static double Numero(string variavel) { double d; double.TryParse(Environment.GetEnvironmentVariable(variavel), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d); return d; }

    // Conserta gravacoes interrompidas; roda ao iniciar e ao abrir a janela
    static readonly object travaRecuperar = new object();
    public static void Recuperar()
    {
        lock (travaRecuperar)
        {
            if (fase != 0 || gravador != null || !Directory.Exists(PastaKaraoke())) return;
            foreach (string d in Directory.GetDirectories(PastaKaraoke()))
                try { if (Gravador.Recuperar(d)) recuperadas++; } catch (Exception) { } // tenta de novo na proxima vez
        }
    }

    // Do erro tecnico para algo que a pessoa consegue resolver
    static string Explicar(string e)
    {
        string t = (e ?? "").ToLowerInvariant();
        if (t.Contains("80070070") || t.Contains("80070027")) return "O disco está cheio. Libere espaço e grave de novo.";
        if (t.Contains("som do pc")) return "Não consegui captar o som do PC. Tente de novo.";
        if (t.Contains("saida")) return "A saída de som não abriu. Confira o fone ou a TV e tente de novo.";
        if (t.Contains("mic") || t.Contains("exclusivo") || t.Contains("dispositivo")) return "O microfone não respondeu. Reconecte o cabo USB e tente de novo.";
        return "O áudio falhou. Tente de novo.";
    }
    public static void Pedir(int id) { PostThreadMessage(fioPrincipal, 0x0312, (IntPtr)id, IntPtr.Zero); } // 1 = voz, 2 = gravar

    public static string PastaKaraoke()
    {
        string t = Environment.GetEnvironmentVariable("KARAOKE_PASTA"); // so para testes
        return string.IsNullOrEmpty(t) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Karaoke") : t;
    }

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processo);

    static bool residente = Teste && Environment.GetEnvironmentVariable("KARAOKE_SAIR") == null; public static int Salvando;
    static void Encerrar()
    {
        Thread.Sleep(300); // deixa os pedidos da janela (parar de gravar, soltar o microfone) chegarem
        while (fase != 0 || Thread.VolatileRead(ref Salvando) > 0) Thread.Sleep(100);
        if (janela == null) PostThreadMessage(fioPrincipal, 0x0012, IntPtr.Zero, IntPtr.Zero); // WM_QUIT
    }

    static void AbrirJanela()
    {
        var j = janela;
        if (j != null && !j.Dispatcher.HasShutdownStarted) { j.Dispatcher.BeginInvoke((Action)j.TrazerParaFrente); return; }
        var t = new Thread(delegate()
        {
            try
            {
                var nova = new Janela();
                janela = nova;
                nova.Closed += delegate { janela = null; nova.Dispatcher.InvokeShutdown(); if (!residente) new Thread(Encerrar).Start(); };
                nova.Show();
                System.Windows.Threading.Dispatcher.Run();
            }
            catch (Exception e)
            {
                janela = null;
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "erro-janela.txt"), DateTime.Now + "\r\n" + e); } catch (Exception) { }
                MessageBeep(0x10);
            }
        });
        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
    }

    static volatile Gravador gravador;
    static volatile int bipe; // frequencia de um aviso curto, tocado so no seu ouvido
    static volatile bool capturando;
    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x; public int y; }

    [DllImport("user32.dll")]
    static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")]
    static extern bool MessageBeep(uint tipo);
    [DllImport("avrt.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr AvSetMmThreadCharacteristicsW(string tarefa, ref int indice);

    static volatile bool ligado, parar, trocouDispositivo;

    static int EscutaDoWindows(bool? novo, out bool atual)
    {
        atual = false;
        string id = Fluxo.IdPadrao(1);
        if (id == "") return 2;
        var k = new PROPERTYKEY { fmtid = new Guid("24DBB0FC-9311-4B3D-9CF0-18FF155639D4"), pid = 1 };
        var pc = (IPolicyConfig)new PolicyConfigClient();
        PROPVARIANT v;
        int hr = pc.GetPropertyValue(id, 0, ref k, out v);
        if (hr != 0) return hr;
        atual = v.vt == 11 && v.boolVal != 0;
        if (novo.HasValue && novo.Value != atual)
        {
            v = new PROPVARIANT(); v.vt = 11; v.boolVal = (short)(novo.Value ? -1 : 0);
            hr = pc.SetPropertyValue(id, 0, ref k, ref v);
            if (hr == 0) atual = novo.Value;
        }
        return hr;
    }

    // segundos = 0: ate mandarem parar. Devolve um resumo; lanca excecao se o audio falhar.
    static string Rodar(double segundos, float ganho, double filas, bool exclusivo)
    {
        Fluxo mic = null, saida = null;
        try
        {
            saida = Fluxo.Abrir(0);
            if (exclusivo) try { mic = Fluxo.AbrirMicExclusivo(); } catch (Exception) { } // se nao der, usa o compartilhado
            if (mic == null) mic = Fluxo.Abrir(1);
            micTrancado = mic.exclusivo;
            if (filas <= 0) filas = saida.periodo * 1000.0 / saida.taxa < 5 ? 2 : 1; // blocos curtos precisam de uma folga
            var render = (IAudioRenderClient)saida.Servico(typeof(IAudioRenderClient));
            var relogio = (IAudioClock)saida.Servico(typeof(IAudioClock));
            var captura = (IAudioCaptureClient)mic.Servico(typeof(IAudioCaptureClient));
            ulong freq; relogio.GetFrequency(out freq);

            const int TAM = 1 << 16;
            var anel = new float[TAM];
            var ent = new float[mic.taxa * mic.canais];
            var ent16 = new short[mic.taxa];
            var sai = new float[saida.buffer * saida.canais];
            long escrito = 0, idxCap = 0, enviados = 0;
            double lido = 0, ajuste = 0, passo = (double)mic.taxa / saida.taxa;
            double margem = mic.taxa * 0.001, menorSobra = double.MaxValue;
            ulong qpcCap = 0;
            bool pronto = false;
            int bipeHz = 0, bipeResta = 0;
            uint fila = (uint)Math.Min(saida.buffer, Math.Round(saida.periodo * filas));

            int faltas = 0, descont = 0, tardes = 0, medidas = 0, janela = 0;
            double soma = 0, pior = 0, picoMic = 0, piorEspera = 0;

            int idx = 0;
            AvSetMmThreadCharacteristicsW("Pro Audio", ref idx);

            IntPtr dados;
            if (render.GetBuffer(fila, out dados) == 0) { render.ReleaseBuffer(fila, 2); enviados += fila; }
            int hr = mic.cliente.Start(); if (hr != 0) throw new Exception("iniciar mic 0x" + hr.ToString("X8"));
            hr = saida.cliente.Start(); if (hr != 0) throw new Exception("iniciar saida 0x" + hr.ToString("X8"));

            var eventos = new WaitHandle[] { saida.evento, mic.evento };
            var rel = System.Diagnostics.Stopwatch.StartNew();
            double ultimoMic = 0, ultimoRender = 0, msPeriodo = 1000.0 * saida.periodo / saida.taxa;

            while (!parar && !trocouDispositivo && (segundos <= 0 || rel.Elapsed.TotalSeconds < segundos))
            {
                int qual = WaitHandle.WaitAny(eventos, 2000);
                double agora = rel.Elapsed.TotalMilliseconds;
                if (qual == WaitHandle.WaitTimeout) throw new Exception("saida parou");

                uint pacote;
                while ((hr = captura.GetNextPacketSize(out pacote)) == 0 && pacote > 0)
                {
                    uint n; int fl; ulong pos, qpc;
                    hr = captura.GetBuffer(out dados, out n, out fl, out pos, out qpc);
                    if (hr != 0) break;
                    int c = mic.canais;
                    if ((fl & 2) != 0) Array.Clear(ent, 0, (int)n * c);
                    else if (mic.exclusivo) { Marshal.Copy(dados, ent16, 0, (int)n); for (int i = 0; i < n; i++) ent[i] = ent16[i] / 32768f; }
                    else Marshal.Copy(dados, ent, 0, (int)n * c);
                    captura.ReleaseBuffer(n);
                    if ((fl & 1) != 0) descont++;
                    idxCap = escrito; qpcCap = qpc;
                    for (int i = 0; i < n; i++)
                    {
                        float s = ent[i * c]; // canal 0
                        if (s > picoMic) picoMic = s; else if (-s > picoMic) picoMic = -s;
                        anel[(int)(escrito++ & (TAM - 1))] = s;
                    }
                    int pv = (int)(PicoDe(ent, (int)n, c) * 32768);
                    if (pv > nivelVoz) nivelVoz = pv;
                    var gr = gravador;
                    if (gr != null) gr.Voz(ent, (int)n, c, mic.taxa, qpc);
                    capturando = true;
                    ultimoMic = agora;
                }
                if (hr < 0) throw new Exception("mic 0x" + hr.ToString("X8"));
                if (agora - ultimoMic > 2000) throw new Exception("o microfone nao esta mandando som");
                if (qual != 0) continue;

                if (Teste && gravador != null && Numero("KARAOKE_FALHA_MIC") > 0) { double g0 = (System.Diagnostics.Stopwatch.GetTimestamp() - inicioGravacao) / (double)System.Diagnostics.Stopwatch.Frequency; if (fase == 2 && g0 > 2 && g0 < 2 + Numero("KARAOKE_FALHA_MIC")) throw new Exception("mic 0x88890004"); }
                double espera = agora - ultimoRender;
                if (ultimoRender > 0 && agora > 1000) { if (espera > piorEspera) piorEspera = espera; if (espera > msPeriodo * (filas + 0.5)) tardes++; }
                ultimoRender = agora;

                uint cheio;
                hr = saida.cliente.GetCurrentPadding(out cheio);
                if (hr != 0) throw new Exception("saida 0x" + hr.ToString("X8"));
                int q = (int)fila - (int)cheio;
                if (q <= 0) continue;

                double p = passo * (1 + ajuste), precisa = q * p + 3;
                if (!pronto && escrito - margem >= precisa + 1) { lido = escrito - precisa - margem; pronto = true; menorSobra = double.MaxValue; janela = 0; ajuste = 0; }
                else if (pronto && escrito - lido < precisa)
                {
                    pronto = false; // faltou som: aumenta um pouco a folga e recomeca
                    if (agora > 1000) faltas++;
                    margem = Math.Min(margem + mic.taxa * 0.001, mic.taxa * 0.010);
                }

                int cs = saida.canais;
                if (pronto)
                {
                    for (int i = 0; i < q; i++)
                    {
                        long b = (long)lido; float t = (float)(lido - b);
                        float a0 = b > 0 ? anel[(int)((b - 1) & (TAM - 1))] : 0f, a1 = anel[(int)(b & (TAM - 1))];
                        float a2 = anel[(int)((b + 1) & (TAM - 1))], a3 = anel[(int)((b + 2) & (TAM - 1))];
                        float s = a1 + 0.5f * t * (a2 - a0 + t * (2 * a0 - 5 * a1 + 4 * a2 - a3 + t * (3 * (a1 - a2) + a3 - a0)));
                        s *= mudo ? 0f : ganho * volumeOuvir;
                        if (s > 0.9f) s = 0.9f; else if (s < -0.9f) s = -0.9f;
                        for (int k = 0; k < cs; k++) sai[i * cs + k] = k < 2 ? s : 0f;
                        lido += p;
                    }
                }
                else Array.Clear(sai, 0, q * cs);

                if (bipe != 0) { bipeHz = bipe; bipe = 0; bipeResta = saida.taxa / 7; }
                for (int i = 0; i < q && bipeResta > 0; i++, bipeResta--)
                {
                    float s = 0.08f * Math.Min(1f, bipeResta / 500f) * (float)Math.Sin(2 * Math.PI * bipeHz * bipeResta / saida.taxa);
                    for (int k = 0; k < cs && k < 2; k++) sai[i * cs + k] += s;
                }

                var gf = gravador;
                if (gf != null && gf.fundo != null && gf.iniciou.WaitOne(0))
                {
                    ulong pf, qf; bool sabe = relogio.GetPosition(out pf, out qf) == 0 && pf > 0; // quando este bloco vai sair no fone
                    gf.Fundo(sai, q, cs, saida.taxa, sabe ? qf / 1e7 + (double)enviados / saida.taxa - (double)pf / freq : Gravador.Agora() + (double)cheio / saida.taxa);
                }

                hr = render.GetBuffer((uint)q, out dados);
                if (hr != 0) throw new Exception("saida 0x" + hr.ToString("X8"));
                Marshal.Copy(sai, 0, dados, q * cs);
                render.ReleaseBuffer((uint)q, 0);
                enviados += q;

                if (!pronto) continue;
                // Mic e saida tem relogios diferentes: corrige a velocidade em no maximo 0,2%
                menorSobra = Math.Min(menorSobra, escrito - lido);
                janela += q;
                if (janela > saida.taxa / 2)
                {
                    double sobra = (menorSobra - margem) / mic.taxa;
                    if (sobra > 0.008) pronto = false;
                    ajuste = Math.Max(-0.002, Math.Min(0.002, sobra / 4));
                    menorSobra = double.MaxValue; janela = 0;
                }
                if (agora > 1000)
                {
                    ulong pos, qpc;
                    if (relogio.GetPosition(out pos, out qpc) == 0 && qpcCap > 0)
                    {
                        double toca = qpc / 1e7 + (double)enviados / saida.taxa - (double)pos / freq;
                        double gravou = qpcCap / 1e7 + (lido - idxCap) / mic.taxa;
                        double ms = (toca - gravou) * 1000;
                        soma += ms; medidas++; if (ms > pior) pior = ms;
                    }
                }
            }
            long lat1, lat2; mic.cliente.GetStreamLatency(out lat1); saida.cliente.GetStreamLatency(out lat2);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "mic {0}Hz {1}c periodo {2:F2}ms (padrao {3:F2}) cru={4}\r\nsaida {5}Hz {6}c periodo {7:F2}ms (padrao {8:F2}) cru={9} fila={10:F2}ms\r\n" +
                "atraso medio {11:F1}ms, maior {12:F1}ms ({13} medidas) | latencia declarada mic {14:F1}ms saida {15:F1}ms\r\n" +
                "falhas: faltas={16} descontinuidades={17} atrasos={18} pior espera={19:F1}ms | folga {20:F1}ms ajuste {21:F3}% pico mic {22:F4} | {23:F0}s",
                mic.taxa, mic.canais, 1000.0 * mic.periodo / mic.taxa, 1000.0 * mic.padrao / mic.taxa, mic.cru,
                saida.taxa, saida.canais, msPeriodo, 1000.0 * saida.padrao / saida.taxa, saida.cru, 1000.0 * fila / saida.taxa,
                medidas > 0 ? soma / medidas : -1, pior, medidas, lat1 / 1e4, lat2 / 1e4,
                faltas, descont, tardes, piorEspera, 1000 * margem / mic.taxa, ajuste * 100, picoMic, rel.Elapsed.TotalSeconds);
        }
        finally
        {
            capturando = false;
            foreach (var f in new[] { mic, saida })
                if (f != null) f.Fechar();
            GC.Collect(); GC.WaitForPendingFinalizers();
        }
    }

    static float PicoDe(float[] a, int n, int c)
    {
        float p = 0;
        for (int i = 0; i < n; i++) { float v = Math.Abs(a[i * c]); if (v > p) p = v; }
        return p;
    }

    static void Anotar(string s)
    {
        try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ultimo.txt"), DateTime.Now.ToString("dd/MM HH:mm:ss ") + s + "\r\n"); } catch (Exception) { }
    }

    // Fica tocando ate desligarem; se a saida padrao mudar, reabre na nova.
    static void Tocar()
    {
        int erros = 0;
        while (!parar)
        {
            trocouDispositivo = false;
            string m = Fluxo.IdPadrao(1), s = Fluxo.IdPadrao(0);
            if (micGravacao != null && m != micGravacao) { Thread.Sleep(400); continue; } // gravando: espera o mesmo mic voltar, nao troca por outro
            using (var vigia = new Timer(delegate { try { if (Fluxo.IdPadrao(1) != m || Fluxo.IdPadrao(0) != s) trocouDispositivo = true; } catch (Exception) { } }, null, 1000, 1000))
            {
                try { Anotar("ligado"); string r = Rodar(0, 1f, FILAS, menorDelay); erros = 0; Anotar("desligado\r\n" + r); }
                catch (Exception e)
                {
                    Anotar("erro: " + e.Message);
                    ultimoErro = e.Message;
                    if (++erros >= 4 && micGravacao == null) { falha = Explicar(e.Message); ligado = false; MessageBeep(0x10); return; }
                    Thread.Sleep(700);
                }
            }
        }
    }

    const double FILAS = 0; // periodos de som na fila da saida; 0 = automatico

    [DllImport("user32.dll")]
    static extern bool PostThreadMessage(uint fio, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    // Atalho da area de trabalho: avisa o programa que ja esta em segundo plano (ou abre ele antes)
    static int PedirGravacao(string evento)
    {
        AllowSetForegroundWindow(-1);
        for (int i = 0; i < 50; i++)
        {
            EventWaitHandle ev;
            if (EventWaitHandle.TryOpenExisting(evento, out ev)) { ev.Set(); ev.Dispose(); return 0; }
            if (i == 0) System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location, "--fundo");
            Thread.Sleep(200);
        }
        MessageBeep(0x10);
        return 6;
    }

    static Thread som;
    static bool ligouParaGravar;

    public static string DicaParar; static partial void Extras(ref bool ok); // ganchos para um arquivo extra, se houver

    static void Ligar()
    {
        bool w;
        if (som != null) som.Join(3000);
        EscutaDoWindows(false, out w); // senao a voz sairia duas vezes
        parar = false; mudo = false; ultimoErro = null; ligado = true;
        som = new Thread(Tocar); som.IsBackground = true; som.Priority = ThreadPriority.Highest; som.Start();
    }

    static void Desligar()
    {
        parar = true;
        if (som != null) som.Join(3000);
        ligado = false;
    }

    // Um bipe agudo = gravando; um bipe grave = parou e salvou; som de erro do Windows = falhou
    static volatile Func<short[]> fundoPedido; public static volatile bool PorCima;
    public static void CantarPorCima(Func<short[]> fundo) { fundoPedido = fundo; Pedir(7); }

    static void ComecarGravacao(Func<short[]> preparar)
    {
        try { if (new DriveInfo(Path.GetPathRoot(PastaKaraoke())).AvailableFreeSpace < (Camera.Ligada ? 1000L : 200L) << 20) { falha = Explicar("0x80070070"); throw new IOException("disco"); } } catch (ArgumentException) { }
        PorCima = preparar != null; fase = 1; falha = null;
        if (Camera.Ligada && !Camera.Pronta()) { fase = 0; falha = Camera.Falha ?? "A câmera não respondeu. Desligue e ligue de novo."; Camera.Falha = null; throw new Exception("camera"); }
        short[] fundo = null;
        if (preparar != null)
            try { fundo = preparar(); if (fundo.Length == 0) throw new Exception("vazia"); }
            catch (Exception) { fase = 0; falha = "Não consegui abrir essa gravação para tocar. Tente de novo."; throw; }
        ligouParaGravar = !ligado;
        if (!ligado) Ligar();
        for (int i = 0; i < 60 && !capturando; i++) Thread.Sleep(50);
        if (!capturando) { if (ligouParaGravar) Desligar(); fase = 0; falha = Explicar(ultimoErro ?? "mic"); throw new Exception("microfone"); }
        micGravacao = Fluxo.IdPadrao(1);
        bipe = 880; Thread.Sleep(300);
        var g = new Gravador { fundo = fundo };
        g.Comecar();
        gravador = g;
        if (!g.iniciou.WaitOne(8000)) { gravador = null; g.Terminar(); micGravacao = null; if (ligouParaGravar) Desligar(); fase = 0; falha = Explicar(g.erro); throw new Exception("gravador"); }
        if (Camera.Estado == 2) Camera.Filmar(g.pasta, g.zero);
        inicioGravacao = System.Diagnostics.Stopwatch.GetTimestamp();
        fase = 2;
    }

    static void PararGravacao()
    {
        var g = gravador;
        fase = 3; Camera.Segurar();
        bool ok = g.Terminar(), filmou = Camera.PararFilme(g.segundos + 1.2); // 1,2 s a mais: o fim do eco
        gravador = null; micGravacao = null; mudo = false;
        if (!ok) falha = "A gravação parou antes da hora. " + Explicar(g.erro) + (g.pasta != null && File.Exists(Path.Combine(g.pasta, "voz.wav")) ? " O que você cantou até ali está salvo." : "");
        if (ok && !filmou) falha = "O vídeo não deu certo, mas o som está salvo.";
        if (ok) { bipe = 440; Thread.Sleep(300); } else MessageBeep(0x10);
        if (ligouParaGravar && ligado) Desligar();
        fase = 0;
    }

    // --fundo: fica em segundo plano. --gravar: comeca/para a gravacao. --janela: abre a janela. --estado: escuta do Windows. --medir [s] [ganho] [filas] [exclusivo]: testa e mostra o atraso.
    [MTAThread]
    public static int Main(string[] args)
    {
        string op = args.Length > 0 ? args[0] : "";
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        bool w;
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        if (op == "--estado") { int hr = EscutaDoWindows(null, out w); Console.WriteLine(hr == 0 ? (w ? "ligado" : "desligado") : "erro 0x" + hr.ToString("X8")); return hr; }
        if (op == "--medir")
        {
            try
            {
                Console.WriteLine(Rodar(args.Length > 1 ? double.Parse(args[1], ci) : 8, args.Length > 2 ? float.Parse(args[2], ci) : 0f, args.Length > 3 ? double.Parse(args[3], ci) : FILAS, args.Length > 4 && args[4] == "exclusivo"));
                return 0;
            }
            catch (Exception e) { Console.WriteLine("erro: " + e.Message); return 5; }
        }
        if (op == "--gravar") return PedirGravacao(NOME + "gravar");
        if (op == "--janela" || op == "") return PedirGravacao(NOME + "janela");
        if (op != "--fundo") return 1;

        bool primeiro;
        using (var unico = new Mutex(true, NOME + "fundo", out primeiro))
        {
            if (!primeiro) return 0;

            bool ok = true; Extras(ref ok); if (!ok) return 3;

            SetProcessDPIAware();
            uint fio = fioPrincipal = GetCurrentThreadId();
            var pedido = new EventWaitHandle(false, EventResetMode.AutoReset, NOME + "gravar");
            var escuta = new Thread(delegate() { while (pedido.WaitOne()) PostThreadMessage(fio, 0x0312, (IntPtr)3, IntPtr.Zero); });
            escuta.IsBackground = true; escuta.Start();
            var pedidoJanela = new EventWaitHandle(false, EventResetMode.AutoReset, NOME + "janela");
            var escuta2 = new Thread(delegate() { while (pedidoJanela.WaitOne()) AbrirJanela(); });
            escuta2.IsBackground = true; escuta2.Start();

            ThreadPool.QueueUserWorkItem(delegate { Recuperar(); });

            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message != 0x0312) continue; // WM_HOTKEY
                try
                {
                    int id = msg.wParam.ToInt32();
                    if (id == 4) { if (ligado && gravador == null) Desligar(); continue; }
                    if (id == 5) { if (gravador != null && gravador.erro != null) PararGravacao(); continue; }
                    if (id == 6) { if (gravador != null && gravador.acabou) PararGravacao(); continue; }
                    if (id == 7) { var f = fundoPedido; fundoPedido = null; if (gravador == null && f != null) ComecarGravacao(f); continue; }
                    if (id != 1)
                    {
                        if (gravador == null) { ComecarGravacao(null); continue; }
                        string pasta = gravador.pasta;
                        PararGravacao();
                        if (id == 3 && pasta != null) System.Diagnostics.Process.Start("explorer.exe", "\"" + pasta + "\"");
                    }
                    else if (gravador != null) mudo = !mudo; // gravando, so para de ouvir; a gravacao continua
                    else if (ligado) Desligar();
                    else Ligar();
                }
                catch (Exception) { MessageBeep(0x10); } // uma falha nao derruba o programa
            }
            GC.KeepAlive(unico);
        }
        return 0;
    }
}
