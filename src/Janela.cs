using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("Karaokê")]
[assembly: System.Reflection.AssemblyProduct("Karaokê")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]
// Autotune: descobre a nota cantada a cada 10 ms e puxa so a voz para a nota certa do tom, mantendo o timbre (PSOLA)
public class Afinador
{
    const int PASSO = 480; readonly short[] v; public readonly float[] Nota; // nota MIDI; 0 = sem altura definida (respiro, S, silencio)
    readonly int[] marca; readonly bool[] cantada;
    public static readonly string[] Notas = { "Dó", "Dó#", "Ré", "Ré#", "Mi", "Fá", "Fá#", "Sol", "Sol#", "Lá", "Lá#", "Si" };
    public static string NomeTom(int t) { return t == 24 ? "todas as notas" : Notas[t % 12] + (t < 12 ? " maior" : " menor"); }

    public Afinador(short[] voz)
    {
        v = voz; int n4 = v.Length / 4, n = v.Length / PASSO; var x = new float[n4];
        for (int i = 0; i < n4; i++) x[i] = (v[i * 4] + v[i * 4 + 1] + v[i * 4 + 2] + v[i * 4 + 3]) / 131072f;
        var f = new float[n]; var forca = new float[n]; float maior = 0;
        for (int k = 0; k < n; k++) { double q = 0; int c = k * 120; for (int j = Math.Max(0, c - 150); j < Math.Min(n4, c + 150); j++) q += x[j] * x[j]; forca[k] = (float)Math.Sqrt(q / 300); maior = Math.Max(maior, forca[k]); }
        double minimo = Math.Max(0.0008, maior * 0.02);
        System.Threading.Tasks.Parallel.For(0, n, k => { if (forca[k] > minimo) f[k] = Altura(x, k * 120); });
        // tira saltos isolados de oitava
        var g = new float[n]; var j5 = new float[5];
        for (int k = 0; k < n; k++)
        {
            if (f[k] == 0) continue; int c = 0; for (int d = -2; d <= 2; d++) if (k + d >= 0 && k + d < n && f[k + d] > 0) j5[c++] = f[k + d];
            if (c < 3) continue; Array.Sort(j5, 0, c); float m = j5[c / 2]; g[k] = Math.Abs(12 * Math.Log(f[k] / m, 2)) > 1.5 ? m : f[k];
        }
        Nota = new float[n]; for (int k = 0; k < n; k++) if (g[k] > 0) Nota[k] = (float)(69 + 12 * Math.Log(g[k] / 440.0, 2));

        // uma marca por ciclo da voz, sempre no mesmo ponto da onda
        var ms = new List<int>(); var cs = new List<bool>(); int p = 0; bool antes = false;
        while (p < v.Length)
        {
            int k = Math.Min(n - 1, (p + PASSO / 2) / PASSO); float h = n > 0 ? g[k] : 0; ms.Add(p); cs.Add(h > 0);
            if (h <= 0) { p += 240; antes = false; continue; }
            double T = 48000.0 / h; int alvo = p + (int)Math.Round(T), folga = Math.Max(2, (int)(T * 0.14)), meio = (int)(T / 2), melhor = alvo; double nota = double.MinValue;
            if (!antes) { antes = true; int pico = p; for (int q = p; q < Math.Min(v.Length, p + (int)T); q++) if (v[q] > v[pico]) pico = q; if (pico > p + 24) { p = pico; continue; } }
            if (alvo + folga + meio < v.Length && p - meio >= 0)
                for (int q = alvo - folga; q <= alvo + folga; q++) { double s = 0, e = 1; for (int j = -meio; j <= meio; j += 3) { s += (double)v[p + j] * v[q + j]; e += (double)v[q + j] * v[q + j]; } s /= Math.Sqrt(e); if (s > nota) { nota = s; melhor = q; } }
            p = melhor;
        }
        marca = ms.ToArray(); cantada = cs.ToArray();
    }

    static float Altura(float[] x, int c) // YIN a 12 kHz
    {
        const int W = 300, A = 12, B = 172; int ini = c - (W + B) / 2; if (ini < 0 || ini + W + B >= x.Length) return 0;
        var d = new double[B + 1]; double soma = 0; d[0] = 1;
        for (int t = 1; t <= B; t++) { double s = 0; for (int j = ini; j < ini + W; j++) { double q = x[j] - x[j + t]; s += q * q; } soma += s; d[t] = soma > 0 ? s * t / soma : 1; }
        int m = -1; for (int t = A; t < B; t++) if (d[t] < 0.18) { while (t + 1 < B && d[t + 1] < d[t]) t++; m = t; break; }
        if (m <= A) return 0; double a = d[m - 1], b = d[m], e = d[m + 1], z = a - 2 * b + e, tt = m + (z > 0 ? 0.5 * (a - e) / z : 0);
        return (float)(12000 / tt);
    }

    static readonly bool[] MAIOR = { true, false, true, false, true, true, false, true, false, true, false, true };
    static bool Cabe(int nota, int tom) { if (tom == 24) return true; int g = ((nota - (tom < 12 ? tom : tom - 12 + 3)) % 12 + 12) % 12; return MAIOR[g]; } // menor = maior relativa

    // forca 0 a 1: baixo corrige devagar e deixa o vibrato; 1 crava a nota (efeito robo)
    public short[] Afinar(double forca, int tom)
    {
        if (forca <= 0 || marca.Length < 3) return v;
        int n = Nota.Length; var corr = new float[n]; double ms = 150 * (1 - forca) * (1 - forca), pega = ms < 1 ? 1 : 1 - Math.Exp(-10 / ms), fundo = 1 - (1 - forca) * (1 - forca), c = 0; int alvo = -1; bool cantando = false;
        for (int k = 0; k < n; k++)
        {
            if (Nota[k] == 0) { cantando = false; c *= 0.8; corr[k] = (float)c; continue; }
            double s = 0; int q = 0; for (int d = -3; d <= 3; d++) if (k + d >= 0 && k + d < n && Nota[k + d] > 0 && Math.Abs(Nota[k + d] - Nota[k]) < 1.5) { s += Nota[k + d]; q++; }
            double media = s / q; int perto = -1; double dist = 99;
            for (int m = (int)media - 3; m <= (int)media + 4; m++) if (Cabe(m, tom) && Math.Abs(m - media) < dist) { dist = Math.Abs(m - media); perto = m; }
            if (!cantando || alvo < 0 || !Cabe(alvo, tom) || Math.Abs(alvo - media) > dist + 0.3) alvo = perto; // so troca de nota quando passa mesmo do meio
            cantando = true; c += ((alvo - Nota[k]) * fundo - c) * pega; corr[k] = (float)c;
        }

        var o = new float[v.Length]; var peso = new float[v.Length]; double t = marca[0]; int a = 0;
        while (true)
        {
            while (a + 1 < marca.Length && Math.Abs(marca[a + 1] - t) <= Math.Abs(marca[a] - t)) a++;
            if (!cantada[a]) t = marca[a]; // nas partes sem nota, volta exatamente ao lugar original
            int p = marca[a], esq = a > 0 ? p - marca[a - 1] : 240, dir = a + 1 < marca.Length ? marca[a + 1] - p : 240, onde = (int)Math.Round(t);
            for (int j = -esq + 1; j < dir; j++)
            {
                int i = onde + j, de = p + j; if (i < 0 || i >= o.Length || de < 0 || de >= v.Length) continue;
                float w = 0.5f + 0.5f * (float)Math.Cos(Math.PI * j / (j < 0 ? esq : dir)); o[i] += w * v[de]; peso[i] += w;
            }
            if (a + 1 >= marca.Length) break;
            if (!cantada[a]) { a++; t = marca[a]; continue; }
            double r = Math.Pow(2, corr[Math.Min(n - 1, p / PASSO)] / 12); t += dir / r;
        }
        var y = new short[v.Length];
        for (int i = 0; i < y.Length; i++) { double q = o[i] / Math.Max(0.35f, peso[i]); y[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(q))); }
        return y;
    }

    // Tom da musica pelas notas que mais soam nela (perfis de Krumhansl); sem musica, usa a voz
    public static int DescobrirTom(short[] m, float[] notas)
    {
        var croma = new double[12]; const int N = 4096; int n = m.Length / 8; var re = new double[N]; var im = new double[N]; int salto = Math.Max(N, n / 600);
        for (int ini = 0; ini + N < n; ini += salto)
        {
            for (int i = 0; i < N; i++) { double s = 0; for (int k = 0; k < 8; k++) s += m[(ini + i) * 8 + k]; re[i] = s / 262144 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)); im[i] = 0; }
            Fft(re, im);
            for (int b = 28; b < 680; b++) { double e = Math.Sqrt(re[b] * re[b] + im[b] * im[b]); if (e < 0.05) continue; double q = 69 + 12 * Math.Log(b * 12000.0 / N / 440, 2); int nota = (int)Math.Round(q); croma[(nota % 12 + 12) % 12] += Math.Sqrt(e) * (1 - Math.Abs(q - nota)); }
        }
        double total = 0; foreach (double d in croma) total += d;
        var canto = new double[12]; int cantadas = 0; foreach (float q in notas) if (q > 0) { canto[((int)Math.Round(q)) % 12]++; cantadas++; }
        double pesoM = total < 1 ? 0 : 1, pesoV = cantadas < 300 ? 0 : 1; if (pesoM + pesoV == 0) pesoV = 1; // menos de 3 s cantados nao diz muita coisa
        double[] ma = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 }, me = { 6.33, 2.68, 3.52, 5.38, 2.6, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 };
        int melhor = 0; double maior = -9; for (int t = 0; t < 24; t++) { double c = pesoM * Parecido(croma, t < 12 ? ma : me, t % 12) + pesoV * (0.3 * Parecido(canto, t < 12 ? ma : me, t % 12) + 2 * Dentro(canto, t)); /* conta mais a escala conter as notas cantadas */ if (c > maior) { maior = c; melhor = t; } }
        return melhor;
    }
    static double Dentro(double[] c, int tom) { double s = 0, d = 1e-9; for (int i = 0; i < 12; i++) { d += c[i]; if (Cabe(i, tom)) s += c[i]; } return s / d; }
    static double Parecido(double[] c, double[] p, int raiz)
    {
        double mc = 0, mp = 0, s = 0, a = 1e-9, b = 1e-9; for (int i = 0; i < 12; i++) { mc += c[i] / 12; mp += p[i] / 12; }
        for (int i = 0; i < 12; i++) { double x = c[(i + raiz) % 12] - mc, y = p[i] - mp; s += x * y; a += x * x; b += y * y; } return s / Math.Sqrt(a * b);
    }
    static void Fft(double[] re, double[] im)
    {
        int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
        for (int l = 2; l <= n; l <<= 1) { double wr = Math.Cos(-2 * Math.PI / l), wi = Math.Sin(-2 * Math.PI / l); for (int i = 0; i < n; i += l) { double cr = 1, ci = 0; for (int k = 0; k < l / 2; k++) { int a = i + k, b = a + l / 2; double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr; re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi; double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t; } } }
    }
}

// Efeitos de estudio na voz, amostra por amostra. Tudo em zero (e o eco no meio) = som original
public class Estudio
{
    public const int COMP = 0, RUIDO = 1, SIBILO = 2, BRILHO = 3, CALOR = 4, DOBRA = 5, ECO = 6, ESPACO = 7, QTD = 8;
    public static readonly string[] Nomes = { "Compressor", "Limpar ruído", "Suavizar o S", "Brilho", "Calor", "Voz dobrada", "Tamanho do eco", "Abrir espaço" };
    public static readonly int[] Padrao = { 0, 0, 0, 0, 0, 0, 50, 0 }, Sugestao = { 45, 30, 35, 30, 15, 10, 45, 25 };
    public static readonly string[] Explica = {
        "Aproxima os trechos baixos dos altos, e a voz fica firme do começo ao fim. É o efeito mais usado em estúdio. Exagerado, deixa a voz sem emoção.",
        "Descobre o chiado desta gravação e tira só ele, até por baixo da voz. Nas pausas, fica quase em silêncio. Se a voz ficar abafada, diminua.",
        "Segura o chiado forte do S, do X e do CH, que incomoda no fone.",
        "Realça os agudos. A voz fica mais clara e parece mais perto. Se o S começar a incomodar, aumente Suavizar o S.",
        "Engrossa um pouco a voz, como os equipamentos antigos de estúdio. No máximo, ela fica levemente rasgada.",
        "Junta cópias da sua voz um tiquinho fora do tempo, uma de cada lado, como se você tivesse gravado mais de uma vez.",
        "De um quarto pequeno a uma igreja. Só faz diferença se o Eco, nos ajustes básicos, estiver acima de zero.",
        "Abaixa a música um pouco enquanto você canta e devolve quando você para, para a voz não brigar com ela." };

    // De 0 a 50% e um ajuste comum; dali em diante cresce rapido, e 100% e exagerado de proposito: quem limita e a pessoa. 1,0 = o maximo da primeira versao
    static readonly double[] Folga = { 1.5, 0, 1, 2, 3, 1.5, 0, 2 };
    public static double Forca(int qual, double a) { return a + Folga[qual] * a * a * a; }
    public static double Molhado(double a) { return 0.9 * (a + a * a * a); } // volume do eco
    static double Sala(double a) { double d = a - 0.5; return 0.82 + (d > 0 ? 0.2 * d + 0.44 * d * d * d : 0.3 * d + 2 * d * d * d); } // quanto o eco se repete
    // Ajuste guardado na escala antiga -> o valor novo que da o mesmo som
    static int Achar(double alvo, Func<double, double> f, int antigo) { double a = 0, b = 1; for (int k = 0; k < 30; k++) { double m = (a + b) / 2; if (f(m) < alvo) a = m; else b = m; } int n = (int)Math.Round(a * 100); return Math.Abs(n - antigo) <= 2 ? antigo : n; }
    public static int Converter(int qual, int antigo) { double a = antigo / 100.0; return qual == ECO ? Achar(0.82 + (a - 0.5) * (a > 0.5 ? 0.2 : 0.3), Sala, antigo) : Achar(a, delegate(double x) { return Forca(qual, x); }, antigo); }
    public static int ConverterEco(int antigo) { return Achar(0.9 * antigo / 100.0, Molhado, antigo); }

    const double T = 48000;
    readonly double[] v = new double[QTD], alvos = new double[QTD]; int[] lido; bool pronto, parados; // valores suavizados, de 0 a 1
    double passaS, envS, ganhoS = 1, baixoS, envC, redC, baixoB, envE, ganhoE = 1;
    readonly float[] anel = new float[4096];
    public float Esq, Dir; public double Musica, Eco; // resultado de cada amostra

    static double Coef(double ms) { return 1 - Math.Exp(-1000.0 / (ms * T)); }
    static readonly double S20 = Coef(20), A1 = Coef(1), A3 = Coef(3), A8 = Coef(8), A40 = Coef(40), R60 = Coef(60), R120 = Coef(120), R400 = Coef(400);
    static readonly double F3 = 1 - Math.Exp(-2 * Math.PI * 2800 / T), F5 = 1 - Math.Exp(-2 * Math.PI * 5000 / T), F4 = 1 - Math.Exp(-2 * Math.PI * 4000 / T);
    static double Db(double x) { return 20 * Math.Log10(Math.Max(1e-7, x)); }
    static double Lin(double db) { return Math.Pow(10, db / 20); }

    public void Limpar()
    {
        passaS = envS = baixoS = envC = redC = baixoB = envE = 0; ganhoS = ganhoE = 1; Array.Clear(anel, 0, anel.Length);
    }

    static double Reducao(double db, double limiar, double razao) // joelho suave de 8 dB
    {
        double d = db - limiar, k = 1 - 1 / razao; if (d <= -4) return 0; if (d >= 4) return d * k; return k * (d + 4) * (d + 4) / 16;
    }

    // s: voz ja no volume normal (media perto de -17 dB)
    public float Passar(float entrada, int i, int[] alvo)
    {
        if (alvo != lido) { lido = alvo; parados = false; for (int k = 0; k < QTD; k++) alvos[k] = k == ECO ? alvo[k] / 100.0 : Forca(k, alvo[k] / 100.0); } // quem muda os ajustes troca a lista inteira
        if (!parados) parados = true; else goto som;
        for (int k = 0; k < QTD; k++) { double a = alvos[k]; if (!pronto) v[k] = a; else { v[k] += (a - v[k]) * S20 * 0.3; if (Math.Abs(a - v[k]) < 1e-4) v[k] = a; else parados = false; } }
        som: pronto = true; double s = entrada, q;

        // Suavizar o S: so os agudos, so quando passam do ponto
        baixoS += (s - baixoS) * F3 + 1e-20; double alto = s - baixoS; passaS += (alto - passaS) * F5; double agudo = alto - passaS;
        q = Math.Abs(agudo); envS += (q - envS) * (q > envS ? A1 : R60);
        double alvoS = 1; if (v[SIBILO] > 0) alvoS = Lin(-Math.Min(16 * v[SIBILO], Math.Max(0, Db(envS) + 36) * v[SIBILO] * 1.2));
        ganhoS += (alvoS - ganhoS) * (alvoS < ganhoS ? A1 : R60); s = baixoS + alto * ganhoS;

        // Compressor: ate 4 para 1, devolvendo o volume perdido
        bool forte = v[COMP] > 1; q = s * s; envC += (q - envC) * (forte && q > envC ? A1 : A8); // forte, precisa reagir antes de o volume devolvido estalar
        double limiar = -18 - 10 * v[COMP], razao = 1 + 3 * v[COMP], alvoC = v[COMP] > 0 ? Reducao(10 * Math.Log10(Math.Max(1e-14, envC)), limiar, razao) : 0;
        redC += (alvoC - redC) * (alvoC > redC ? forte ? 1 : A8 : R120);
        if (v[COMP] > 0) s *= Lin(Reducao(-17, limiar, razao) * 0.85 - redC);

        // Calor: saturacao leve, sem mudar o volume medio
        if (v[CALOR] > 0) { double f = 1 + 4 * v[CALOR], n = 0.2 * f / Math.Tanh(0.2 * f); s += Math.Min(1, v[CALOR] * 0.8) * (Math.Tanh(f * s) / f * n - s); }

        // Brilho: agudos ate 8 dB acima
        baixoB += (s - baixoB) * F4 + 1e-20; if (v[BRILHO] > 0) s += (s - baixoB) * (Lin(8 * v[BRILHO]) - 1);

        // Voz dobrada: duas copias com atraso que balanca, uma de cada lado
        anel[i & 4095] = (float)s; double e = s, d = s;
        if (v[DOBRA] > 0)
        {
            double t = i / T; e += 0.55 * v[DOBRA] * Ler(i - (17 + 2.2 * Math.Sin(2 * Math.PI * 0.63 * t)) * 48); d += 0.55 * v[DOBRA] * Ler(i - (26 + 2.6 * Math.Sin(2 * Math.PI * 0.47 * t + 1.3)) * 48);
        }
        Esq = (float)e; Dir = (float)d;

        // Abrir espaco: a musica desce enquanto ha voz
        q = Math.Abs(s); envE += (q - envE) * (q > envE ? A3 : R120);
        double alvoE = v[ESPACO] > 0 ? Lin(-7 * v[ESPACO] * Math.Max(0, Math.Min(1, (Db(envE) + 38) / 14))) : 1;
        ganhoE += (alvoE - ganhoE) * (alvoE < ganhoE ? A40 : R400); Musica = ganhoE;
        Eco = Sala(v[ECO]);
        return (float)s;
    }
    double Ler(double p) { int a = (int)Math.Floor(p); double f = p - a; return anel[a & 4095] * (1 - f) + anel[(a + 1) & 4095] * f; }
}

// Junta voz.wav e musica.wav num arquivo so, com volumes, eco e sincronia
public class Mistura
{
    // Podem mudar enquanto toca. Voz e Musica: 1 = equilibrio automatico. Eco: 0 a 1. Atraso: ms, positivo = voz mais tarde
    public volatile float Voz = 1, Musica = 1, Eco; public volatile int Atraso; public volatile int[] Efeitos = Estudio.Padrao; readonly Estudio estudio = new Estudio();
    public int Total { get { return m.Length == 0 ? 0 : cortes.Dur + CAUDA; } } public const int CAUDA = 57600; // 1,2 s para o eco terminar
    public volatile int Posicao;
    // Pedacos tirados: so troque com o som parado
    volatile Cortes cortes; public Cortes Cortes { get { return cortes; } set { cortes = value; } }
    readonly float[] finosV, finosM; const int FINO = 240; public float[] PicosVoz { get { return cortes.Barras(finosV, FINO); } } public float[] PicosMusica { get { return cortes.Barras(finosM, FINO); } }
    public const int BLOCO = 2400; // um pico a cada 50 ms, para desenhar a onda
    volatile int pulo = -1; bool entrando;

    // Muda o ponto da musica. Tocando, abaixa e sobe o som num instante para nao estalar
    public void Pular(int q, bool tocando)
    {
        q = Math.Max(0, Math.Min(Total, q));
        if (tocando) { pulo = q; return; }
        Limpar(); pulo = -1; Posicao = q; entrando = true;
    }

    void Limpar()
    {
        for (int c = 0; c < 2; c++)
        {
            foreach (var a in pentes[c]) Array.Clear(a, 0, a.Length);
            foreach (var a in passa[c]) Array.Clear(a, 0, a.Length);
            Array.Clear(filtro[c], 0, 4);
        }
        estudio.Limpar();
    }

    static float[] Picos(short[] x, int canais, double g)
    {
        var r = new float[(x.Length / canais + FINO - 1) / FINO];
        for (int i = 0; i < x.Length; i++) { float a = Math.Abs((int)x[i]) / 32768f; int k = i / canais / FINO; if (k < r.Length && a > r[k]) r[k] = a; }
        for (int i = 0; i < r.Length; i++) r[i] = (float)Math.Min(1.5, r[i] * g);
        return r;
    }

    readonly short[] v, m; readonly double gv, gm;
    double vozAgora = -1, musicaAgora, ecoAgora;
    int desloca, deslocaNovo, troca; const int TROCA = 960; // 20 ms de passagem suave ao mudar a sincronia
    static readonly int[][] TAM = { new[] { 1687, 1601, 2053, 2251 }, new[] { 1712, 1626, 2078, 2276 } }, PASSA = { new[] { 241, 605 }, new[] { 266, 630 } };
    readonly float[][][] pentes = new float[2][][], passa = new float[2][][]; readonly float[][] filtro = { new float[4], new float[4] };

    public Mistura(string pasta, Cortes c = null)
    {
        v = Ler(Path.Combine(pasta, "voz.wav")); m = Ler(Path.Combine(pasta, "musica.wav"));
        gv = Ganho(Media(v, 0.004), 0.14, 20); gm = Ganho(Media(m, 0.002), 0.09, 4);
        finosV = Picos(v, 1, gv); finosM = Picos(m, 2, gm); cortes = c ?? new Cortes(m.Length / 2); CriarEco();
    }
    void CriarEco()
    {
        for (int c = 0; c < 2; c++)
        {
            pentes[c] = new float[4][]; for (int p = 0; p < 4; p++) pentes[c][p] = new float[TAM[c][p]];
            passa[c] = new float[2][]; for (int p = 0; p < 2; p++) passa[c][p] = new float[PASSA[c][p]];
        }
    }

    // Autotune: calculado de uma vez, fora do som, e trocado com uma passagem suave de 20 ms
    volatile short[] afinada; short[] atual; int passagem; Afinador afinador; readonly object travaAfinar = new object(); public volatile int Tom = -1;
    public int DescobrirTom() { lock (travaAfinar) { if (Tom < 0) { if (afinador == null) afinador = new Afinador(v); Tom = Afinador.DescobrirTom(m, afinador.Nota); } return Tom; } }
    // Autotune e limpeza, nesta ordem: o chiado e aprendido na voz original. Guarda a voz afinada para mexer so na limpeza sem refazer tudo
    Limpador limpador; short[] soAfinada; int forcaFeita = -1, tomFeito = -2;
    public void Preparar(int forca, int tom, int ruido)
    {
        if (forca > 0 && tom < 0) tom = DescobrirTom();
        lock (travaAfinar)
        {
            if (forca <= 0) { soAfinada = v; forcaFeita = 0; }
            else if (forca != forcaFeita || tom != tomFeito) { if (afinador == null) afinador = new Afinador(v); soAfinada = afinador.Afinar(forca / 100.0, tom); forcaFeita = forca; tomFeito = tom; }
            if (ruido > 0 && limpador == null) limpador = new Limpador(v);
            afinada = ruido > 0 ? limpador.Limpar(soAfinada, ruido / 100.0) : soAfinada;
        }
    }

    float Amostra(int j)
    {
        if (j < 0 || j >= v.Length) return 0f;
        return passagem > 0 ? (atual[j] * passagem + proxima[j] * (TROCA - passagem)) / (32768f * TROCA) : atual[j] / 32768f;
    }
    short[] proxima;

    // Na emenda, 10 ms de passagem suave: o pedaco anterior continua um instante enquanto o novo entra
    const int EMENDA = 480, NADA = -1000000; int peca;
    float Amostra(int j, int antes, float f, int d) { return f >= 1 ? Amostra(j - d) : Amostra(j - d) * f + Amostra(antes - d) * (1 - f); }
    double Fundo(int j, int c) { return j >= 0 && j * 2 < m.Length ? m[j * 2 + c] / 32768.0 : 0; }
    static void Onde(Cortes x, int i, ref int k, out int j, out int antes, out float f)
    {
        if (k >= x.De.Length || i < x.Ini[k]) k = 0; while (k + 1 < x.De.Length && i >= x.Ini[k + 1]) k++;
        int q = i - x.Ini[k]; j = x.De[k] + q; antes = NADA; f = 1;
        if (x.FimCortado && i >= x.Dur) { q = i - x.Dur; antes = j; j = NADA; f = q < EMENDA ? q / (float)EMENDA : 1; }
        else if (q < EMENDA && (k > 0 || x.De[k] > 0)) { f = q / (float)EMENDA; if (k > 0) antes = x.Ate[k - 1] + q; }
    }

    // Refaz os picos da onda com os efeitos, passando a gravacao inteira pelo mesmo caminho do Tocar, em pedacos ao mesmo tempo. Volumes em 100%: a onda ja estica sozinha
    float[] medeV, medeM; int medeDe;
    Mistura(Mistura o, Cortes c) { cortes = c; v = o.v; m = o.m; gv = o.gv; gm = o.gm; afinada = o.afinada; Eco = o.Eco; Atraso = o.Atraso; Efeitos = o.Efeitos; CriarEco(); }
    public void Medir(out float[] voz, out float[] musica)
    {
        var cs = cortes; int fim = cs.Dur; var a = new float[(fim + BLOCO - 1) / BLOCO]; var b = new float[a.Length]; int partes = Math.Max(1, Math.Min(Environment.ProcessorCount - 2, fim / 480000)), blocos = (fim + BLOCO - 1) / BLOCO;
        System.Threading.Tasks.Parallel.For(0, partes, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = partes }, p =>
        {
            int de = (int)((long)blocos * p / partes) * BLOCO, ate = Math.Min(fim, (int)((long)blocos * (p + 1) / partes) * BLOCO); var x = new Mistura(this, cs) { medeV = a, medeM = b, medeDe = de };
            x.Pular(Math.Max(0, de - 72000), false); var s = new short[9600]; while (x.Posicao < ate && x.Gerar(s, Math.Min(4800, ate - x.Posicao)) > 0) { } // 1,5 s antes, para eco e compressor ja estarem andando
        });
        voz = a; musica = b;
    }

    // Enche "saida" (estereo) e devolve quantos quadros fez; 0 = acabou
    public int Gerar(short[] saida, int quadros)
    {
        double av = Voz * gv, am = Musica * gm, ae = Estudio.Molhado(Eco);
        if (vozAgora < 0) { vozAgora = av; musicaAgora = am; ecoAgora = ae; desloca = deslocaNovo = Atraso * 48; }
        int n = Math.Min(quadros, Total - Posicao), ini = Posicao, destino = pulo; var efeitos = Efeitos; var cs = cortes;
        if (atual == null) atual = afinada ?? v; else if (passagem == 0 && afinada != null && afinada != atual) { proxima = afinada; passagem = TROCA; }
        if (destino >= 0 && n <= 0) { Limpar(); pulo = -1; Posicao = ini = destino; n = Math.Min(quadros, Total - ini); destino = -1; entrando = true; }
        for (int q = 0; q < n; q++)
        {
            int i = ini + q;
            vozAgora += (av - vozAgora) * 0.002; musicaAgora += (am - musicaAgora) * 0.002; ecoAgora += (ae - ecoAgora) * 0.002;
            if (troca == 0 && Atraso * 48 != desloca) { deslocaNovo = Atraso * 48; troca = TROCA; }
            int j, antes; float fj; Onde(cs, i, ref peca, out j, out antes, out fj); float s = Amostra(j, antes, fj, desloca);
            if (troca > 0)
            {
                float f = troca / (float)TROCA;
                s = s * f + Amostra(j, antes, fj, deslocaNovo) * (1 - f);
                if (--troca == 0) desloca = deslocaNovo;
            }
            if (passagem > 0 && --passagem == 0) atual = proxima;
            estudio.Passar((float)(s * gv), i, efeitos); float volume = (float)(vozAgora / gv), esq = estudio.Esq * volume, dir = estudio.Dir * volume, realim = (float)estudio.Eco; s = (esq + dir) * 0.5f;
            for (int c = 0; c < 2; c++)
            {
                float r = 0;
                for (int p = 0; p < 4; p++)
                {
                    float[] a = pentes[c][p]; int k = i % a.Length; float y = a[k];
                    filtro[c][p] = y * 0.7f + filtro[c][p] * 0.3f + 1e-20f;
                    a[k] = s + filtro[c][p] * realim; r += y * 0.25f;
                }
                for (int p = 0; p < 2; p++)
                {
                    float[] a = passa[c][p]; int k = i % a.Length; float y = a[k], e = r + y * 0.5f;
                    a[k] = e; r = y - e * 0.5f;
                }
                float mus = (float)((fj >= 1 ? Fundo(j, c) : Fundo(j, c) * fj + Fundo(antes, c) * (1 - fj)) * musicaAgora * estudio.Musica), canto = (float)((c == 0 ? esq : dir) + r * ecoAgora), x = mus + canto, b;
                if (medeV != null)
                {
                    if (i >= medeDe) { int k = i / BLOCO; b = Math.Min(1.5f, Math.Abs(canto)); if (k < medeV.Length && b > medeV[k]) medeV[k] = b; b = Math.Min(1.5f, Math.Abs(mus)); if (k < medeM.Length && b > medeM[k]) medeM[k] = b; }
                    continue;
                }
                if (Total - i < CAUDA) x *= (Total - i) / (float)CAUDA;
                if (destino >= 0) x *= 1f - q / (float)n; else if (entrando && q < 480) x *= q / 480f;
                b = Math.Abs(x);
                if (b > 0.7f) b = 0.7f + 0.28f * (float)Math.Tanh((b - 0.7f) / 0.28f); // comprime suave em vez de estourar
                saida[q * 2 + c] = (short)((x < 0 ? -b : b) * 32767);
            }
        }
        entrando = false;
        if (destino >= 0) { Limpar(); if (pulo == destino) pulo = -1; Posicao = destino; entrando = true; }
        else Posicao = ini + n;
        return n;
    }

    static short[] Ler(string arq)
    {
        using (var f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            var x = new short[Math.Max(0, (f.Length - 44) / 2)]; var b = new byte[1 << 18]; int n, ja = 0; f.Position = 44;
            while (ja < x.Length * 2 && (n = f.Read(b, 0, Math.Min(b.Length, x.Length * 2 - ja))) > 0) { Buffer.BlockCopy(b, 0, x, ja, n); ja += n; }
            return x;
        }
    }

    static double Ganho(double media, double alvo, double maximo)
    {
        if (media <= 0) return 1;
        double confianca = Math.Max(0, Math.Min(1, 20 * Math.Log10(media / 0.001) / 12)); // abaixo de -60 dB e so ruido
        return Math.Pow(Math.Min(maximo, alvo / media), confianca);
    }

    // Volume medio so dos trechos com som, para as pausas nao contarem
    static double Media(short[] x, double minimo)
    {
        double soma = 0, maior = 0; int n = 0;
        for (int i = 0; i + 4800 <= x.Length; i += 4800) { double q = 0; for (int k = 0; k < 4800; k++) q += (double)x[i + k] * x[i + k]; maior = Math.Max(maior, Math.Sqrt(q / 4800) / 32768); }
        minimo = Math.Min(minimo, maior * 0.1);
        for (int i = 0; i + 4800 <= x.Length; i += 4800)
        {
            double q = 0;
            for (int k = 0; k < 4800; k++) { double v = x[i + k] / 32768.0; q += v * v; }
            q /= 4800;
            if (q > minimo * minimo) { soma += q; n++; }
        }
        return n == 0 ? 0 : Math.Sqrt(soma / n);
    }

    // Usa o conversor que ja vem no Windows
    public static void ParaMp3(string wav, string mp3)
    {
        var de = Esperar(Windows.Storage.StorageFile.GetFileFromPathAsync(wav));
        var pasta = Esperar(Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(mp3)));
        var para = Esperar(pasta.CreateFileAsync(Path.GetFileName(mp3), Windows.Storage.CreationCollisionOption.ReplaceExisting));
        var perfil = Windows.Media.MediaProperties.MediaEncodingProfile.CreateMp3(Windows.Media.MediaProperties.AudioEncodingQuality.High);
        var pronto = Esperar(new Windows.Media.Transcoding.MediaTranscoder().PrepareFileTranscodeAsync(de, para, perfil));
        if (!pronto.CanTranscode) throw new Exception("o Windows não converteu para MP3 (" + pronto.FailureReason + ")");
        var op = pronto.TranscodeAsync();
        while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(20);
        if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("conversão cancelada");
    }

    static T Esperar<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(5);
        if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new Exception("cancelado");
        return op.GetResults();
    }

    static Mistura Montar(string pasta, double voz, double musica, double eco, int atraso, int[] efeitos, int afina, int tom, Cortes cortes)
    {
        var x = new Mistura(pasta, cortes) { Voz = (float)voz, Musica = (float)musica, Eco = (float)eco, Atraso = atraso, Efeitos = efeitos ?? Estudio.Padrao }; x.Preparar(afina, tom, x.Efeitos[Estudio.RUIDO]); return x;
    }

    // O mesmo som do Tocar, inteiro na memoria, para cantar por cima
    public static short[] Inteira(string pasta, double voz, double musica, double eco, int atraso, int[] efeitos, int afina, int tom, Cortes cortes = null)
    {
        var x = Montar(pasta, voz, musica, eco, atraso, efeitos, afina, tom, cortes); var r = new short[x.Total * 2]; var s = new short[9600]; int n, ja = 0;
        while ((n = x.Gerar(s, 4800)) > 0) { Array.Copy(s, 0, r, ja, n * 2); ja += n * 2; }
        return r;
    }

    // O mesmo som do Tocar, gravado num arquivo
    public static void Fazer(string pasta, string saida, double voz, double musica, double eco, int atraso, int[] efeitos = null, int afina = 0, int tom = -1, Cortes cortes = null)
    {
        var x = Montar(pasta, voz, musica, eco, atraso, efeitos, afina, tom, cortes);
        using (var w = new BinaryWriter(new FileStream(saida, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16)))
        {
            uint dados = (uint)(x.Total * 4);
            w.Write(0x46464952); w.Write(dados + 36); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(48000); w.Write(192000); w.Write((short)4); w.Write((short)16); w.Write(0x61746164); w.Write(dados);
            var s = new short[9600]; var b = new byte[19200]; int n;
            while ((n = x.Gerar(s, 4800)) > 0) { Buffer.BlockCopy(s, 0, b, 0, n * 4); w.Write(b, 0, n * 4); }
        }
    }
}

// Toca a mistura em pedacos de 20 ms, entao as mudancas valem quase na hora
public class Toque
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Cab { public IntPtr dados; public int tamanho, gravado; public IntPtr usuario; public int flags, voltas; public IntPtr prox, res; }
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int d, byte[] formato, IntPtr aviso, IntPtr i, int flags);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr c, int t);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr c, int t);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr c, int t);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

    const int BLOCOS = 6, QUADROS = 960;
    readonly Mistura som; volatile bool parar; Thread fio;
    public volatile bool Acabou; public volatile string Erro;
    public Toque(Mistura m) { som = m; }
    public void Comecar() { fio = new Thread(Rodar); fio.IsBackground = true; fio.Priority = ThreadPriority.AboveNormal; fio.Start(); }
    public const int NA_FILA = BLOCOS * QUADROS; // ja misturado, mas ainda nao ouvido
    public void Parar()
    {
        bool acabou = Acabou; parar = true; if (fio != null) fio.Join(2000);
        som.Pular(acabou ? 0 : som.Posicao - NA_FILA, false); // continua de onde parou
    }

    void Rodar()
    {
        IntPtr h = IntPtr.Zero; var cabs = new IntPtr[BLOCOS]; var mem = new IntPtr[BLOCOS];
        int t = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Cab));
        var aviso = new AutoResetEvent(false);
        try
        {
            var f = new byte[18]; new byte[] { 1, 0, 2, 0, 0x80, 0xBB, 0, 0, 0, 0xEE, 2, 0, 4, 0, 16, 0 }.CopyTo(f, 0); // 48 kHz estereo 16 bits
            int e = waveOutOpen(out h, -1, f, aviso.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
            if (e != 0) { h = IntPtr.Zero; throw new Exception("a saída de áudio não abriu (" + e + ")"); }
            for (int i = 0; i < BLOCOS; i++)
            {
                mem[i] = System.Runtime.InteropServices.Marshal.AllocHGlobal(QUADROS * 4); cabs[i] = System.Runtime.InteropServices.Marshal.AllocHGlobal(t);
                System.Runtime.InteropServices.Marshal.StructureToPtr(new Cab { dados = mem[i], tamanho = QUADROS * 4 }, cabs[i], false);
                waveOutPrepareHeader(h, cabs[i], t);
            }
            var s = new short[QUADROS * 2]; int ondeFlags = (int)System.Runtime.InteropServices.Marshal.OffsetOf(typeof(Cab), "flags"); bool fim = false;
            while (!parar)
            {
                int tocando = 0;
                for (int i = 0; i < BLOCOS; i++)
                {
                    if ((System.Runtime.InteropServices.Marshal.ReadInt32(cabs[i], ondeFlags) & 16) != 0) { tocando++; continue; } // ainda na fila
                    if (fim) continue;
                    int n = som.Gerar(s, QUADROS);
                    if (n == 0) { fim = true; continue; }
                    Array.Clear(s, n * 2, (QUADROS - n) * 2);
                    System.Runtime.InteropServices.Marshal.Copy(s, 0, mem[i], s.Length);
                    e = waveOutWrite(h, cabs[i], t);
                    if (e != 0) throw new Exception("a saída de áudio parou (" + e + ")");
                    tocando++;
                }
                if (fim && tocando == 0) break;
                aviso.WaitOne(100);
            }
        }
        catch (Exception ex) { Erro = ex.Message; }
        if (h != IntPtr.Zero)
        {
            waveOutReset(h);
            for (int i = 0; i < BLOCOS; i++) if (cabs[i] != IntPtr.Zero) waveOutUnprepareHeader(h, cabs[i], t);
            waveOutClose(h);
        }
        for (int i = 0; i < BLOCOS; i++) { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem[i]); System.Runtime.InteropServices.Marshal.FreeHGlobal(cabs[i]); }
        aviso.Dispose();
        Acabou = true;
    }
}
static class Pincel
{
    public static SolidColorBrush De(byte r, byte g, byte b) { var p = new SolidColorBrush(Color.FromRgb(r, g, b)); p.Freeze(); return p; }
    public static readonly SolidColorBrush Texto = De(255, 255, 255), Fraco = De(171, 171, 171), Fundo = De(39, 39, 39), Linha = De(68, 68, 68), Aviso = De(255, 153, 164);
    public static readonly SolidColorBrush Voz = De(238, 90, 112), Musica = De(196, 196, 196), VozApagada = De(112, 62, 71), MusicaApagada = De(80, 80, 80);
    public static readonly SolidColorBrush Marca = new SolidColorBrush(Color.FromArgb(44, 255, 255, 255)), Beirada = Voz;
    public static readonly SolidColorBrush Mira = Fina(); static SolidColorBrush Fina() { var p = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)); p.Freeze(); return p; }
    public static readonly Typeface Miudo = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    public static FormattedText Escrever(Visual v, string t, Typeface f, double tam, Brush cor) { return new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, tam, cor, VisualTreeHelper.GetDpi(v).PixelsPerDip); }
}

// Musica para cima, voz para baixo. Clique ou arraste para mudar o ponto; ao vivo durante a gravacao
class Onda : FrameworkElement
{
    public event Action<int> Buscou; public bool Vivo; public string Aviso = "";
    float[] voz, musica; int total, pos; double escala = 1, volVoz = 1, volMusica = 1, mouse = -1; bool arrasta;
    readonly List<float> vivoV = new List<float>(), vivoM = new List<float>();
    bool pronta; Size feita;
    // As barras ficam prontas como imagem na placa de video. Mouse e musica so movem as camadas de cima, sem redesenhar nada
    class Camada : DrawingVisual { protected override HitTestResult HitTestCore(PointHitTestParameters p) { return null; } }
    // As barras sao desenhadas sempre em 100%; o volume so estica ou encolhe cada metade
    readonly ContainerVisual barras = new ContainerVisual(), ladoV = new ContainerVisual(), ladoM = new ContainerVisual(), frenteV = new ContainerVisual(), frenteM = new ContainerVisual();
    readonly ScaleTransform altV = new ScaleTransform(1, 1), altM = new ScaleTransform(1, 1); readonly RectangleGeometry area = new RectangleGeometry();
    readonly Camada apagV = new Camada(), apagM = new Camada(), acesV = new Camada(), acesM = new Camada(), regua = new Camada(), escolha = new Camada(), linha = new Camada(), rotulo = new Camada(), marca = new Camada(); readonly Visual[] camadas;
    readonly ScaleTransform cresce = new ScaleTransform(1, 1); readonly TranslateTransform tLinha = new TranslateTransform(), tRotulo = new TranslateTransform(), tMarca = new TranslateTransform();
    readonly RectangleGeometry corte = new RectangleGeometry(); string rotuloTexto; double rotuloLargo, nitidez = 1;
    protected override int VisualChildrenCount { get { return camadas == null ? 0 : camadas.Length; } }
    protected override Visual GetVisualChild(int i) { return camadas[i]; }
    const double LADO = 2, PASSO = 4, BARRA = 2, TOPO = 40; int Vivas(int n) { return Math.Min(vivoV.Count, n * 3 / 4); }

    public Onda()
    {
        Focusable = true; Cursor = Cursors.Hand; FocusVisualStyle = null;
        frenteV.Clip = frenteM.Clip = corte; frenteV.Children.Add(acesV); frenteM.Children.Add(acesM); ladoV.Transform = altV; ladoM.Transform = altM;
        ladoV.Children.Add(apagV); ladoV.Children.Add(frenteV); ladoM.Children.Add(apagM); ladoM.Children.Add(frenteM); barras.Transform = cresce; barras.Clip = area; barras.Children.Add(ladoM); barras.Children.Add(ladoV);
        linha.Transform = tLinha; rotulo.Transform = tRotulo; marca.Transform = tMarca; linha.Opacity = rotulo.Opacity = 0;
        camadas = new Visual[] { barras, escolha, regua, linha, rotulo, marca }; foreach (var c in camadas) AddVisualChild(c);
        LayoutUpdated += delegate { Nitidez(); }; foreach (var c in new[] { apagV, apagM, acesV, acesM }) RenderOptions.SetBitmapScalingMode(c, BitmapScalingMode.Linear);
    }

    // A imagem das barras precisa ter os pixels exatos da tela, inclusive quando a janela cresce na TV
    void Nitidez()
    {
        var j = PresentationSource.FromVisual(this); if (j == null || j.RootVisual == null) return;
        Point a, b; try { var t = TransformToAncestor(j.RootVisual); a = t.Transform(new Point(0, 0)); b = t.Transform(new Point(100, 0)); } catch (InvalidOperationException) { return; }
        double e = VisualTreeHelper.GetDpi(this).DpiScaleX, q = (b.X - a.X) / 100 * e; if (q < 0.2) return;
        var o = new Vector((Math.Round(a.X * e) - a.X * e) / q, (Math.Round(a.Y * e) - a.Y * e) / q); if ((o - barras.Offset).Length > 0.001) barras.Offset = o; // pixel da imagem em cima de pixel da tela
        if (Math.Abs(q - nitidez) < 0.001) return; nitidez = q; InvalidateVisual();
    }

    void Mover()
    {
        double w = ActualWidth, h = ActualHeight; int n = Math.Max(1, (int)((w - 2 * LADO) / PASSO));
        double x = Vivo ? LADO + Vivas(n) * PASSO : LADO + (w - 2 * LADO) * (total > 0 ? (double)pos / total : 0);
        tMarca.X = x; corte.Rect = new Rect(0, -h, Vivo ? w : Math.Max(0, x), 3 * h);
    }

    void Apontar()
    {
        double w = ActualWidth; bool ve = Pode && mouse >= LADO && mouse <= w - LADO; linha.Opacity = rotulo.Opacity = ve ? 1 : 0; if (!ve) return;
        string q = Tempo(De(mouse));
        if (q != rotuloTexto)
        {
            rotuloTexto = q; var t = Pincel.Escrever(this, q, Pincel.Miudo, 12, Pincel.Texto); rotuloLargo = t.Width;
            using (var d = rotulo.RenderOpen()) { d.DrawRectangle(Pincel.Fundo, null, new Rect(-8, 0, t.Width + 16, 18)); d.DrawText(t, new Point(0, 0)); }
        }
        tLinha.X = Math.Round(mouse * nitidez) / nitidez; tRotulo.X = Math.Round(Math.Min(w - LADO - rotuloLargo, Math.Max(LADO, mouse - rotuloLargo / 2)) * nitidez) / nitidez;
    }
    protected override AutomationPeer OnCreateAutomationPeer() { return new Par(this); }
    class Par : FrameworkElementAutomationPeer, IRangeValueProvider, IValueProvider
    {
        Onda O { get { return (Onda)Owner; } }
        public Par(Onda o) : base(o) { }
        protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Slider; }
        protected override string GetNameCore() { return O.Vivo ? "Som ao vivo" : "Posição na gravação, em segundos"; }
        // Pedaco marcado, em segundos: "2.5-4"
        string IValueProvider.Value { get { return O.Marcado ? string.Format(CultureInfo.InvariantCulture, "{0:0.00}-{1:0.00}", O.MarcaDe / 48000.0, O.MarcaAte / 48000.0) : ""; } }
        public void SetValue(string t) { var p = t.Split('-'); O.Marcar((int)(double.Parse(p[0], CultureInfo.InvariantCulture) * 48000), (int)(double.Parse(p[1], CultureInfo.InvariantCulture) * 48000)); }
        public override object GetPattern(PatternInterface p) { if (p == PatternInterface.Value) return O.Corta && O.Pode ? this : null; return p == PatternInterface.RangeValue && O.Pode ? this : base.GetPattern(p); }
        public bool IsReadOnly { get { return false; } }
        public double LargeChange { get { return 5; } } public double SmallChange { get { return 5; } }
        public double Maximum { get { return O.total / 48000.0; } } public double Minimum { get { return 0; } } public double Value { get { return O.pos / 48000.0; } }
        public void SetValue(double v) { if (O.Buscou != null) O.Buscou((int)(v * 48000)); }
    }

    bool Pode { get { return !Vivo && voz != null && total > 0; } }
    public int Pos { get { return pos; } set { if (arrasta || pos == value) return; pos = value; Mover(); } }
    // Modo de cortar: arrastar marca um pedaco, as beiradas dele ajustam e um clique simples so muda o ponto
    bool corta; public bool Corta { get { return corta; } set { corta = value; marcaDe = marcaAte = pega = 0; Cursor = Cursors.Hand; PintarMarca(); } }
    int marcaDe, marcaAte, pega, ancora, beirada = 2; double mouseDe; public event Action Marcou;
    public int MarcaDe { get { return marcaDe; } } public int MarcaAte { get { return marcaAte; } } public bool Marcado { get { return marcaAte > marcaDe; } }
    int Fim { get { return Math.Max(0, total - Mistura.CAUDA); } }
    public void Marcar(int a, int b) { a = Math.Max(0, Math.Min(Fim, a)); b = Math.Max(0, Math.Min(Fim, b)); marcaDe = Math.Min(a, b); marcaAte = Math.Max(a, b); PintarMarca(); if (Marcou != null) Marcou(); }
    double Lugar(int q) { return LADO + (ActualWidth - 2 * LADO) * (total > 0 ? (double)q / total : 0); }
    int Beirada(double x) { if (!Marcado) return 0; double a = Math.Abs(x - Lugar(marcaDe)), b = Math.Abs(x - Lugar(marcaAte)); return Math.Min(a, b) > 9 ? 0 : a < b ? 1 : 2; }
    void Puxar(int q)
    {
        int fixo = pega == 1 ? marcaAte : pega == 2 ? marcaDe : ancora; beirada = q < fixo ? 1 : 2; if (pega != 3) pega = beirada; Marcar(fixo, q);
    }
    void PintarMarca()
    {
        using (var d = escolha.RenderOpen())
        {
            if (!corta || !Marcado || !Pode) return; double a = Lugar(marcaDe), b = Lugar(marcaAte), topo = TOPO, baixo = ActualHeight - 4, meio = (topo + baixo) / 2;
            d.DrawRectangle(Pincel.Marca, null, new Rect(a, topo, b - a, Math.Max(0, baixo - topo)));
            foreach (double x in new[] { a, b }) { d.DrawRectangle(Pincel.Beirada, null, new Rect(x - 1, topo, 2, Math.Max(0, baixo - topo))); d.DrawRoundedRectangle(Pincel.Beirada, null, new Rect(x - 4, meio - 16, 8, 32), 4, 4); }
        }
    }
    public void Limpar(string aviso) { passo = 0; Corta = false; voz = musica = null; total = pos = 0; arrasta = false; pronta = false; Aviso = aviso; InvalidateVisual(); }
    public void Mostrar(float[] v, float[] m, int t)
    {
        double maior = Math.Max(Maior(v, 0, v.Length), Maior(m, 0, m.Length));
        escala = 0.85 / Math.Max(0.05, maior); voz = v; musica = m; total = t; pronta = false;
        if (SystemParameters.ClientAreaAnimation) cresce.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.05, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase() });
        InvalidateVisual();
    }
    // Depois de um corte: o desenho novo entra na hora, na mesma altura
    public float[] BarrasVoz { get { return voz; } } public float[] BarrasMusica { get { return musica; } }
    public void Recortar(float[] v, float[] m, int t) { passo = 0; voz = v; musica = m; total = t; pos = Math.Min(pos, t); marcaDe = marcaAte = 0; pronta = false; InvalidateVisual(); }
    // As barras deslizam ate o desenho novo em poucos passos. Se pintar ficar lento, vai direto
    float[] deV, deM, paraV, paraM; int passo;
    public void Trocar(float[] v, float[] m) { if (voz == null || v.Length != voz.Length || m.Length != musica.Length) return; deV = voz; deM = musica; paraV = v; paraM = m; passo = 1; }
    public void Andar()
    {
        if (passo == 0) return; const int PASSOS = 5; if (ultimaPintura > 12) passo = PASSOS;
        if (passo >= PASSOS) { voz = paraV; musica = paraM; passo = 0; deV = deM = paraV = paraM = null; }
        else { float f = passo / (float)PASSOS; f = f * (2 - f); voz = Meio(deV, paraV, f); musica = Meio(deM, paraM, f); passo++; }
        pronta = false; InvalidateVisual();
    }
    static float[] Meio(float[] a, float[] b, float f) { var r = new float[a.Length]; for (int i = 0; i < r.Length; i++) r[i] = a[i] + (b[i] - a[i]) * f; return r; }
    double ultimaPintura; readonly System.Diagnostics.Stopwatch cronometro = new System.Diagnostics.Stopwatch();
    public void Volumes(double v, double m) { if (v == volVoz && m == volMusica) return; volVoz = v; volMusica = m; Esticar(); }
    void Esticar() { altV.ScaleY = Vivo ? 1 : Math.Max(0.01, Math.Pow(volVoz, 0.75)); altM.ScaleY = Vivo ? 1 : Math.Max(0.01, Math.Pow(volMusica, 0.75)); }
    public void Comecar() { vivoV.Clear(); vivoM.Clear(); Vivo = true; pronta = false; InvalidateVisual(); }
    public void Somar(int v, int m) { vivoV.Add(v / 32768f); vivoM.Add(m / 32768f); if (vivoV.Count > 4000) { vivoV.RemoveRange(0, 2000); vivoM.RemoveRange(0, 2000); } InvalidateVisual(); }

    int De(double x) { return (int)Math.Max(0, Math.Min(total, (x - LADO) / (ActualWidth - 2 * LADO) * total)); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); if (!Pode) return; if (corta) { mouseDe = e.GetPosition(this).X; pega = Beirada(mouseDe); if (pega == 0) { pega = 3; ancora = -1; } CaptureMouse(); e.Handled = true; return; } arrasta = CaptureMouse(); pos = De(e.GetPosition(this).X); e.Handled = true; InvalidateVisual(); }
    protected override void OnMouseMove(MouseEventArgs e) {
        mouse = e.GetPosition(this).X;
        if (corta)
        {
            if (pega == 3 && ancora < 0 && Math.Abs(mouse - mouseDe) >= 4) ancora = De(mouseDe);
            if (pega != 0 && (pega != 3 || ancora >= 0)) Puxar(De(mouse));
            var c = pega == 1 || pega == 2 || pega == 0 && Beirada(mouse) != 0 ? Cursors.SizeWE : Cursors.Hand; if (Cursor != c) Cursor = c;
        }
        if (arrasta) { pos = De(mouse); Mover(); } Apontar();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) {
        if (pega != 0) // o ponto de tocar vai para a beirada mexida: o play mostra onde o corte cai
        {
            int q = pega == 3 && ancora < 0 ? De(mouseDe) : pega == 2 ? marcaAte : marcaDe; pega = 0; ReleaseMouseCapture(); if (Buscou != null) Buscou(q); return;
        }
        if (!arrasta) return; arrasta = false; ReleaseMouseCapture(); if (Buscou != null) Buscou(pos);
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { arrasta = false; pega = 0; }
    protected override void OnMouseLeave(MouseEventArgs e) { mouse = -1; Apontar(); }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!Pode || Buscou == null) return;
        if (corta && (e.Key == Key.Left || e.Key == Key.Right)) // setas: ajuste fino da ultima beirada; com Shift, marca a partir do ponto
        {
            int lado = e.Key == Key.Left ? -1 : 1; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (Marcado || shift) { int fixo = !Marcado ? pos : beirada == 1 ? marcaAte : marcaDe, q = (!Marcado ? pos : beirada == 1 ? marcaDe : marcaAte) + lado * (shift ? 48000 : 4800); q = Math.Max(0, Math.Min(Fim, q)); beirada = q < fixo ? 1 : 2; Marcar(fixo, q); Buscou(q); e.Handled = true; return; }
        }
        if (e.Key == Key.Left) Buscou(pos - 240000); else if (e.Key == Key.Right) Buscou(pos + 240000); else if (e.Key == Key.Home) Buscou(0); else return;
        e.Handled = true;
    }

    public static string Fino(long quadros) { long t = (quadros + 2400) / 4800; return t / 600 + ":" + (t / 10 % 60).ToString("00") + "," + t % 10; }
    public static string Tempo(long quadros) { long t = Math.Max(0, quadros) / 48000; return t / 60 + ":" + (t % 60).ToString("00"); }
    static float Maior(float[] a, double de, double ate) { float r = 0; int f = Math.Min(a.Length, Math.Max((int)de + 1, (int)Math.Ceiling(ate))); for (int i = Math.Max(0, (int)de); i < f; i++) if (a[i] > r) r = a[i]; return r; }

    // As barras sao pixels pintados direto numa imagem do tamanho exato da tela. Nada de formas vetoriais: calcular centenas delas travava a janela
    class Tinta
    {
        WriteableBitmap img; public ImageSource Img { get { return img; } } int[] buf; public int L, A; // com folga, para redimensionar sem criar outra imagem a cada passo
        public ImageSource Pintar(int[] alturas, int n, int larg, int alt, double z, Color cor, bool cima)
        {
            int l = (larg + 255) / 256 * 256, a = (alt + 255) / 256 * 256;
            if (img == null || L != l || A != a) { L = l; A = a; buf = new int[l * a]; img = new WriteableBitmap(l, a, 96, 96, PixelFormats.Pbgra32, null); } else Array.Clear(buf, 0, buf.Length);
            int b = Math.Max(1, (int)Math.Round(BARRA * z)), pontas = (b + 1) / 2; double r = b / 2.0; int cheia = Tom(cor, 1); var ponta = new int[pontas * b];
            for (int t = 0; t < pontas; t++) for (int c = 0; c < b; c++) { int dentro = 0; for (int q = 0; q < 64; q++) { double dx = c + (q % 8 + 0.5) / 8 - r, dy = t + (q / 8 + 0.5) / 8 - r; if (dy >= 0 || dx * dx + dy * dy <= r * r) dentro++; } ponta[t * b + c] = Tom(cor, dentro / 64.0); }
            for (int i = 0; i < n; i++)
            {
                int x = (int)Math.Round((LADO + i * PASSO) * z), h = Math.Min(alt, alturas[i]); if (x + b > larg) break;
                for (int k = 0; k < h; k++) { int p = (cima ? a - 1 - k : k) * l + x, t = h - 1 - k; for (int c = 0; c < b; c++) buf[p + c] = t < pontas ? ponta[t * b + c] : cheia; }
            }
            img.WritePixels(new Int32Rect(0, 0, l, a), buf, l * 4, 0); return img;
        }
        static int Tom(Color c, double f) { return (int)Math.Round(255 * f) << 24 | (int)Math.Round(c.R * f) << 16 | (int)Math.Round(c.G * f) << 8 | (int)Math.Round(c.B * f); }
    }
    readonly Tinta tApagV = new Tinta(), tApagM = new Tinta(), tAcesV = new Tinta(), tAcesM = new Tinta();

    static void Por(Camada onde, Tinta t, Brush cor, int[] h, int n, int l, int a, double z, double b, bool cima)
    {
        var img = t.Pintar(h, n, l, a, z, ((SolidColorBrush)cor).Color, cima);
        using (var d = onde.RenderOpen()) d.DrawImage(img, new Rect(0, cima ? b - t.A / z : b, t.L / z, t.A / z));
    }
    void Pintar(double meio, double meia)
    {
        double z = nitidez; int n = Math.Max(1, (int)((ActualWidth - 2 * LADO) / PASSO)), l = Math.Max(1, (int)Math.Round(ActualWidth * z)), a = Math.Max(1, (int)Math.Round(meia * z)); if (Vivo) n = Vivas(n);
        var hv = new int[n]; var hm = new int[n];
        for (int i = 0; i < n; i++)
        {
            double av, am;
            if (Vivo) { int q = vivoV.Count - n + i; av = Math.Pow(vivoV[q], 0.45) * 0.9; am = Math.Pow(vivoM[q], 0.45) * 0.9; }
            else { double b = (double)total / Mistura.BLOCO / n, de = i * b, ate = de + b; av = Math.Pow(Maior(voz, de, ate) * escala, 0.75); am = Math.Pow(Maior(musica, de, ate) * escala, 0.75); }
            hv[i] = (int)Math.Round(Math.Max(2, Math.Min(1, av) * meia) * z); hm[i] = (int)Math.Round(Math.Max(2, Math.Min(1, am) * meia) * z);
        }
        double cima = Math.Round((meio - 1.5) * z) / z, baixo = Math.Round((meio + 1.5) * z) / z;
        if (Vivo) // muda 30 vezes por segundo: retangulos simples, que nunca esperam a placa de video como a imagem espera
        {
            double b = Math.Max(1, Math.Round(BARRA * z)) / z; apagM.RenderOpen().Close(); apagV.RenderOpen().Close();
            using (var m = acesM.RenderOpen()) using (var v = acesV.RenderOpen()) for (int i = 0; i < n; i++) { double x = Math.Round((LADO + i * PASSO) * z) / z; m.DrawRectangle(Pincel.Musica, null, new Rect(x, cima - hm[i] / z, b, hm[i] / z)); v.DrawRectangle(Pincel.Voz, null, new Rect(x, baixo, b, hv[i] / z)); }
            pronta = false; return;
        }
        Por(acesM, tAcesM, Pincel.Musica, hm, n, l, a, z, cima, true); Por(acesV, tAcesV, Pincel.Voz, hv, n, l, a, z, baixo, false);
        { Por(apagM, tApagM, Pincel.MusicaApagada, hm, n, l, a, z, cima, true); Por(apagV, tApagV, Pincel.VozApagada, hv, n, l, a, z, baixo, false); }
        pronta = true; feita = RenderSize; feitaZ = z; feitaMeia = meia;
    }
    // Janela mudando de tamanho sem parar: so estica o que ja esta pintado; 120 ms depois do ultimo passo, pinta de novo
    double feitaZ = 1, feitaMeia = 1; DateTime mexeu = DateTime.MinValue; DispatcherTimer assenta;
    void Acompanhar(double meio, double meia)
    {
        bool seguido = (DateTime.Now - mexeu).TotalMilliseconds < 150; mexeu = DateTime.Now; if (!seguido) { Pintar(meio, meia); return; }
        double x = ActualWidth / feita.Width / feitaZ, y = meia / feitaMeia / feitaZ;
        foreach (var c in new[] { Tuple.Create(acesM, tAcesM), Tuple.Create(apagM, tApagM) }) using (var d = c.Item1.RenderOpen()) d.DrawImage(c.Item2.Img, new Rect(0, meio - 1.5 - c.Item2.A * y, c.Item2.L * x, c.Item2.A * y));
        foreach (var c in new[] { Tuple.Create(acesV, tAcesV), Tuple.Create(apagV, tApagV) }) using (var d = c.Item1.RenderOpen()) d.DrawImage(c.Item2.Img, new Rect(0, meio + 1.5, c.Item2.L * x, c.Item2.A * y));
        if (assenta == null) { assenta = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; assenta.Tick += delegate { assenta.Stop(); pronta = false; InvalidateVisual(); }; }
        assenta.Stop(); assenta.Start();
    }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 60 || h < 60) return;
        d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // para o clique valer em toda a area
        if (IsKeyboardFocused && Pode && InputManager.Current.MostRecentInputDevice is KeyboardDevice) d.DrawRoundedRectangle(null, new Pen(Pincel.Texto, 2), new Rect(-8, -6, w + 16, h + 10), 7, 7);
        bool mostra = Vivo || Pode; barras.Opacity = marca.Opacity = mostra ? 1 : 0; regua.Opacity = Pode ? 1 : 0;
        if (!mostra) { linha.Opacity = rotulo.Opacity = 0; var t = Pincel.Escrever(this, Aviso, Pincel.Miudo, 14, Pincel.Fraco); d.DrawText(t, new Point((w - t.Width) / 2, (h - t.Height) / 2)); return; }
        double topo = TOPO, baixo = h - 4, meio = (topo + baixo) / 2, meia = (baixo - topo) / 2;
        d.DrawRectangle(Pincel.Linha, null, new Rect(LADO, meio - 0.5, w - 2 * LADO, 1));
        if (!Vivo && pronta && (feita != RenderSize || feitaZ != nitidez)) Acompanhar(meio, meia);
        else if (Vivo || !pronta)
        {
            cronometro.Restart(); Pintar(meio, meia); ultimaPintura = cronometro.Elapsed.TotalMilliseconds;
        }
        altM.CenterY = meio - 1.5; altV.CenterY = meio + 1.5; area.Rect = new Rect(0, topo, w, baixo - topo); Esticar();
        cresce.CenterY = meio;
        if (!Vivo) using (var r = regua.RenderOpen())
        {
            // regua de tempo, em intervalos redondos
            int seg = total / 48000, passo = 600; foreach (int q in new[] { 1, 2, 5, 10, 15, 30, 60, 120, 300 }) if (seg / (double)q * 100 <= w) { passo = q; break; }
            var ultimo = Pincel.Escrever(this, Tempo(total - 57600), Pincel.Miudo, 12, Pincel.Fraco); r.DrawText(ultimo, new Point(w - LADO - ultimo.Width, 0));
            for (int q = 0; q < seg; q += passo)
            {
                var t = Pincel.Escrever(this, Tempo(q * 48000L), Pincel.Miudo, 12, Pincel.Fraco); double x = LADO + (w - 2 * LADO) * q * 48000.0 / total;
                if (x + t.Width / 2 < w - LADO - ultimo.Width - 14 && Tempo(q * 48000L) != Tempo(total - 57600)) r.DrawText(t, new Point(q == 0 ? LADO : x - t.Width / 2, 0));
            }
        }
        using (var l = linha.RenderOpen()) l.DrawRectangle(Pincel.Mira, null, new Rect(0, topo, 1, baixo - topo));
        using (var m = marca.RenderOpen()) { m.DrawRoundedRectangle(Pincel.Texto, null, new Rect(-1.5, topo - 8, 3, baixo - topo + 10), 1.5, 1.5); m.DrawRoundedRectangle(Pincel.Texto, null, new Rect(-5.5, topo - 17, 11, 14), 3, 3); }
        PintarMarca(); rotuloTexto = null; Mover(); Apontar();
    }
}
// Botoes da mesa: dois cliques voltam ao padrao. A rodinha rola o painel; so ajusta o botao se ele foi clicado antes ou se nao ha o que rolar
static class Mesa
{
    static ScrollViewer painel; static DateTime rolou = DateTime.MinValue;
    public static void Rolagem(ScrollViewer r) { painel = r; r.ScrollChanged += delegate(object o, ScrollChangedEventArgs e) { if (e.VerticalChange != 0) rolou = DateTime.Now; }; }

    public static void Ligar(Slider s, double padrao)
    {
        s.PreviewMouseWheel += delegate(object o, MouseWheelEventArgs e)
        {
            if ((DateTime.Now - rolou).TotalMilliseconds < 400 || !s.IsKeyboardFocusWithin && painel.ScrollableHeight > 0) return;
            Por(s, s.Value + (e.Delta > 0 ? 1 : -1) * s.TickFrequency); e.Handled = true;
        };
        s.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(delegate(object o, MouseButtonEventArgs e)
        {
            s.Focus(); if (e.ClickCount == 2) { Por(s, padrao); e.Handled = true; }
        }), true);
    }

    static void Por(Slider s, double v) { s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, Math.Round(v / s.TickFrequency) * s.TickFrequency)); }
}
public class Item : INotifyPropertyChanged
{
    // Cada MP3 lembra os ajustes com que foi feito; o ultimo da lista e o mais recente
    public class Versao { public string Arq, Com; }
    public readonly List<Versao> Mp3s = new List<Versao>();
    Versao Igual { get { if (Mp3s.Count == 1 && Mp3s[0].Com == null) return Mp3s[0]; string a = Ajustes; for (int k = Mp3s.Count - 1; k >= 0; k--) if (Mp3s[k].Com == a) return Mp3s[k]; return null; } }
    public string Mp3 { get { var v = Igual; return v != null ? v.Arq : Mp3s.Count > 0 ? Mp3s[Mp3s.Count - 1].Arq : null; } }
    public void Fez(string arq, string com) { Mp3s.RemoveAll(delegate(Versao v) { return v.Arq.Equals(arq, StringComparison.OrdinalIgnoreCase); }); Mp3s.Add(new Versao { Arq = arq, Com = com }); }
    public void Conferir() { Mp3s.RemoveAll(delegate(Versao v) { return !File.Exists(v.Arq); }); } // apagado por fora
    public string Base { get { return SemNome ? "Karaoke " + Data.ToString("yyyy-MM-dd HH'h'mm") : Path.GetFileName(Pasta); } }
    public string Livre() { for (int k = 1; ; k++) { string q = Path.Combine(Pasta, Base + (k == 1 ? "" : " (" + k + ")") + ".mp3"); if (!File.Exists(q)) return q; } }
    public string LivreVideo() { for (int k = 1; ; k++) { string q = Path.Combine(Pasta, Base + (k == 1 ? "" : " (" + k + ")") + ".mp4"); if (!File.Exists(q)) return q; } }
    public string Video { get { return Path.Combine(Pasta, Camera.PRONTO); } } public bool TemVideo { get { return File.Exists(Video); } }
    public Imagem Imagem = new Imagem(); public string Pasta; public bool SemNome; public DateTime Data; public long Quadros;
    public int Voz = 100, Musica = 100, Eco = 25, Atraso; public int Afina, Tom = -1; public int[] Efeitos = (int[])Estudio.Padrao.Clone();
    Cortes cortes; public Cortes Cortes { get { return cortes; } set { cortes = value; Quadros = value.Dur; Avisar("Duracao"); } }
    string nome = "", info = "";
    public string Nome { get { return nome; } set { nome = value; Avisar("Nome"); Avisar("NomeExcluir"); Avisar("Detalhe"); } }
    public string Info { get { return info; } set { if (info == value) return; info = value; Avisar("Info"); } }
    public string Detalhe { get { return SemNome ? "Ainda sem nome" : Data.ToString("dd/MM 'às' HH:mm", CultureInfo.InvariantCulture); } } public string Duracao { get { return Onda.Tempo(Quadros); } }
    public string NomeExcluir { get { return "Excluir " + nome; } }
    public event PropertyChangedEventHandler PropertyChanged;
    void Avisar(string p) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(p)); }
    public override string ToString() { return nome; }

    public string Ajustes { get { string r = Voz + " " + Musica + " " + Eco + " " + Atraso; bool tem = Afina != 0 || Tom != -1; for (int k = 0; k < Estudio.QTD; k++) tem |= Efeitos[k] != Estudio.Padrao[k]; return (tem ? r + " " + string.Join(" ", Efeitos) + " " + Afina + " " + Tom : r) + cortes + " v2"; } } // v2 = escala nova dos efeitos
    static string Atualizar(string a) // linha da escala antiga -> a mesma coisa na nova
    {
        if (string.IsNullOrEmpty(a) || a.EndsWith(" v2")) return a; var p = a.Split(' ');
        try { if (p.Length < 4) return a; p[2] = Estudio.ConverterEco(int.Parse(p[2])).ToString(); if (p.Length >= 4 + Estudio.QTD) for (int k = 0; k < Estudio.QTD; k++) p[4 + k] = Estudio.Converter(k, int.Parse(p[4 + k])).ToString(); } catch (FormatException) { return a; }
        if (p.Length == 4 + Estudio.QTD) return string.Join(" ", p) + " 0 -1 v2"; return string.Join(" ", p) + " v2";
    }
    public bool Mp3Velho { get { return Mp3s.Count > 0 && Igual == null; } }
    static string Quando(DateTime d) { return d.ToString("d 'de' MMM, HH:mm", new CultureInfo("pt-BR")).Replace(".", ""); }
    public void Resumir() { Info = Onda.Tempo(Quadros) + (SemNome ? "" : "  ·  " + Quando(Data)) + (Mp3 == null ? "" : Mp3Velho ? "  ·  MP3 antigo" : "  ·  MP3 salvo"); }

    public static Item Ler(string pasta)
    {
        string m = Path.Combine(pasta, "musica.wav"), n = Path.GetFileName(pasta);
        if (!File.Exists(m) || !File.Exists(Path.Combine(pasta, "voz.wav"))) return null;
        var i = new Item { Pasta = pasta, Quadros = Math.Max(0, new FileInfo(m).Length - 44) / 4 }; DateTime q;
        i.SemNome = DateTime.TryParseExact(n, "yyyy-MM-dd HH-mm-ss", null, DateTimeStyles.None, out q);
        i.Data = i.SemNome ? q : File.GetCreationTime(m); i.Nome = i.SemNome ? Quando(q) : n;
        foreach (string q3 in Directory.GetFiles(pasta, "*.mp3")) i.Mp3s.Add(new Versao { Arq = q3 });
        int inteiro = (int)i.Quadros; i.Cortes = new Cortes(inteiro);
        try
        {
            string[] a = File.ReadAllLines(Path.Combine(pasta, "ajustes.txt")), v = Atualizar(a[0]).Replace(" v2", "").Split(' ');
            if (v[v.Length - 1].StartsWith("c:")) { try { i.Cortes = Cortes.Ler(v[v.Length - 1], inteiro); } catch (Exception) { } Array.Resize(ref v, v.Length - 1); }
            i.Voz = int.Parse(v[0]); i.Musica = int.Parse(v[1]); i.Eco = int.Parse(v[2]); i.Atraso = int.Parse(v[3]); if (v.Length >= 4 + Estudio.QTD) for (int k = 0; k < Estudio.QTD; k++) i.Efeitos[k] = Math.Max(0, Math.Min(100, int.Parse(v[4 + k]))); if (v.Length >= 6 + Estudio.QTD) { i.Afina = Math.Max(0, Math.Min(100, int.Parse(v[4 + Estudio.QTD]))); i.Tom = Math.Max(-1, Math.Min(24, int.Parse(v[5 + Estudio.QTD]))); }
            if (a.Length > 1 && a[1] != "" && i.Mp3s.Count == 1) i.Mp3s[0].Com = Atualizar(a[1]);
            for (int k = 2; k < a.Length; k++) { var c = a[k].Split('\t'); if (c.Length != 2) continue; string arq = Path.Combine(pasta, c[0]); if (File.Exists(arq)) i.Fez(arq, c[1] == "" ? null : Atualizar(c[1])); }
        }
        catch (Exception) { } // ainda sem ajustes guardados
        i.Imagem = Imagem.Abrir(pasta); i.Resumir(); return i;
    }
    public void Guardar() { try { string t = Ajustes + "\r\n" + (Mp3s.Count > 0 ? Mp3s[Mp3s.Count - 1].Com : "") + "\r\n"; if (Mp3s.Count > 1) foreach (var v in Mp3s) t += Path.GetFileName(v.Arq) + "\t" + v.Com + "\r\n"; File.WriteAllText(Path.Combine(Pasta, "ajustes.txt"), t); } catch (Exception) { } Imagem.Guardar(Pasta); }
}

public class Janela : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int atributo, ref int valor, int tamanho);
    [StructLayout(LayoutKind.Sequential)] struct Ponto { public int x, y; } [DllImport("user32.dll")] static extern bool GetCursorPos(out Ponto p); [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi);
    static readonly string PLAY = ((char)0xF5B0).ToString(), PAUSA = ((char)0xF8AE).ToString();
    readonly FrameworkElement raiz; readonly ScaleTransform tamanho = new ScaleTransform(1, 1);
    readonly System.Windows.Shell.WindowChrome moldura = new System.Windows.Shell.WindowChrome { CaptionHeight = 40, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false }; readonly TextBlock nome; readonly Button maximizar; bool maxLuz;
    readonly Onda onda = new Onda(), viva = new Onda { Focusable = false, Cursor = null };
    readonly ObservableCollection<Item> itens = new ObservableCollection<Item>();
    readonly DispatcherTimer relogio = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly string temporario = Path.Combine(Path.GetTempPath(), "karaoke-previa-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".wav");
    readonly ListBox lista; readonly Button gravar, parar, tocar, salvar; readonly Slider volume, palcoVolume, mVoz, mMusica, mEco, mAtraso; readonly Slider[] mE = new Slider[Estudio.QTD]; bool avancado; readonly Slider mAfina; DateTime afinarEm = DateTime.MaxValue; bool afinando; readonly CheckBox ouvir, palcoOuvir, menorDelay; readonly TextBlock delayTexto; DateTime delayEm = DateTime.MinValue; readonly TextBox editor;
    readonly TextBlock agora, palcoTempo, palcoAvisoTexto, palcoEstado, erroTexto; readonly FrameworkElement casa, palco, painel, erro, recado; readonly Border palcoAviso;
    int faseAntes; bool tocando, tocarAoAbrir, carregando, ocupado; Toque toque; Mistura som; string falhaVista;
    int buscado; DateTime buscadoAte, recadoAte, sujoDesde = DateTime.MaxValue; Action recadoAcao;
    Item pendente; int pendenteEm; DateTime musicaEm, vozEm, estourouEm, micEm;

    T Achar<T>(string n) where T : class { var o = raiz.FindName(n) as T; if (o == null) throw new Exception("falta na tela: " + n); return o; }
    Item Atual { get { return lista.SelectedItem as Item; } }

    public Janela()
    {
        using (var x = typeof(Janela).Assembly.GetManifestResourceStream("tela.xaml")) raiz = (FrameworkElement)System.Windows.Markup.XamlReader.Load(x);
        using (var i = typeof(Janela).Assembly.GetManifestResourceStream("karaoke.ico")) { var f = BitmapFrame.Create(i, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); f.Freeze(); Icon = f; }
        Title = "Karaokê"; Background = new SolidColorBrush(Color.FromRgb(32, 32, 32)); Content = raiz; raiz.LayoutTransform = tamanho; System.Windows.Shell.WindowChrome.SetWindowChrome(this, moldura); System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(Achar<FrameworkElement>("botoesJanela"), true);
        MinWidth = 1040; MinHeight = 560; var area = SystemParameters.WorkArea;
        Width = Math.Min(1160, area.Width - 20); Height = Math.Min(780, area.Height - 20); WindowStartupLocation = WindowStartupLocation.CenterScreen;

        lista = Achar<ListBox>("lista"); gravar = Achar<Button>("gravar"); parar = Achar<Button>("parar"); tocar = Achar<Button>("tocar"); salvar = Achar<Button>("salvar"); nome = Achar<TextBlock>("nome"); maximizar = Achar<Button>("maximizar");
        volume = Achar<Slider>("volume"); palcoVolume = Achar<Slider>("palcoVolume"); mVoz = Achar<Slider>("mVoz"); mMusica = Achar<Slider>("mMusica"); mEco = Achar<Slider>("mEco"); mAtraso = Achar<Slider>("mAtraso");
        ouvir = Achar<CheckBox>("ouvir"); palcoOuvir = Achar<CheckBox>("palcoOuvir"); editor = Achar<TextBox>("editor"); agora = Achar<TextBlock>("agora");
        palcoTempo = Achar<TextBlock>("palcoTempo"); palcoAvisoTexto = Achar<TextBlock>("palcoAvisoTexto"); palcoEstado = Achar<TextBlock>("palcoEstado"); palcoAviso = Achar<Border>("palcoAviso"); erroTexto = Achar<TextBlock>("erroTexto");
        casa = Achar<FrameworkElement>("casa"); palco = Achar<FrameworkElement>("palco"); painel = Achar<FrameworkElement>("painel"); erro = Achar<FrameworkElement>("erro"); recado = Achar<FrameworkElement>("recado");
        Achar<Border>("lugarOnda").Child = onda; Achar<Border>("lugarOndaViva").Child = viva;
        viva.Vivo = true;

        Achar<Button>("minimizar").Click += delegate { WindowState = WindowState.Minimized; }; Achar<Button>("fechar").Click += delegate { Close(); }; maximizar.Click += delegate { AlternarTamanho(); }; StateChanged += delegate { Encaixar(); };
        Achar<Button>("ajustar").Click += delegate { Painel(!painel.IsVisible); }; Achar<Button>("painelFechar").Click += delegate { Painel(false); }; nome.MouseLeftButtonUp += delegate { Renomear(); };
        gravar.Click += delegate { Pausar(); EscutarMic.falha = null; EscutarMic.Pedir(2); };
        Achar<Button>("porCima").Click += delegate { CantarPorCima(); };
        Achar<Button>("cortar").Click += delegate { ModoCorte(!onda.Corta); }; Achar<Button>("corteFechar").Click += delegate { ModoCorte(false); }; onda.Marcou += VerCorte;
        Achar<Button>("corteTirar").Click += delegate { Cortar(false); }; Achar<Button>("corteManter").Click += delegate { Cortar(true); }; Achar<Button>("corteVoltar").Click += delegate { SemCortes(); };
        camera = Achar<CheckBox>("camera"); video = Achar<MediaElement>("video"); previa = Achar<Border>("previa"); Achar<Image>("previaImagem").Source = previaImg;
        RoutedEventHandler filmou = delegate { if (camera.IsChecked == Camera.Ligada) return; EscutarMic.falha = null; if (camera.IsChecked == true) Camera.Ligar(); else Camera.Desligar(); }; camera.Checked += filmou; camera.Unchecked += filmou;
        video.MediaFailed += delegate { Ver(video, false); Ver(Achar<TextBlock>("videoTexto"), true); }; Achar<Button>("salvarVideo").Click += delegate { SalvarVideo(); };
        parar.Click += delegate { if (EscutarMic.fase == 2) EscutarMic.Pedir(2); };
        RoutedEventHandler trocou = delegate { if (ouvir.IsChecked != EscutarMic.Ligado) { EscutarMic.falha = null; EscutarMic.Pedir(1); } }; ouvir.Checked += trocou; ouvir.Unchecked += trocou;
        RoutedEventHandler calou = delegate { if (palcoOuvir.IsChecked != (EscutarMic.Ligado && !EscutarMic.mudo)) EscutarMic.Pedir(1); }; palcoOuvir.Checked += calou; palcoOuvir.Unchecked += calou;
        volume.ValueChanged += delegate { MudarVolume(volume.Value); }; palcoVolume.ValueChanged += delegate { MudarVolume(palcoVolume.Value); };
        MudarVolume(EscutarMic.volumeOuvir * 100);
        menorDelay = Achar<CheckBox>("menorDelay"); delayTexto = Achar<TextBlock>("delayTexto"); menorDelay.IsChecked = EscutarMic.MenorDelay;
        RoutedEventHandler apressou = delegate { EscutarMic.MenorDelay = menorDelay.IsChecked == true; delayEm = DateTime.Now; }; menorDelay.Checked += apressou; menorDelay.Unchecked += apressou;
        Achar<Button>("erroFechar").Click += delegate { EscutarMic.falha = null; };

        lista.ItemsSource = itens;
        lista.SelectionChanged += delegate { Abrir(); };
        lista.MouseDoubleClick += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Left && !DentroDe<Button>(e.OriginalSource) && DentroDe<ListBoxItem>(e.OriginalSource) && !tocando) Tocar(); };
        lista.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(delegate(object o, RoutedEventArgs e) { var b = e.OriginalSource as Button; if (b != null) Excluir(b.DataContext as Item); }));
        lista.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Delete) { Excluir(Atual); e.Handled = true; } };
        var menu = new ContextMenu { Style = (Style)raiz.FindResource("Menu"), HasDropShadow = true };
        Menu(menu, "Cortar", delegate { ModoCorte(true); }); Menu(menu, "Cantar por cima", CantarPorCima); Menu(menu, "Renomear", Renomear); Menu(menu, "Salvar MP3", Salvar); Menu(menu, "Salvar vídeo", SalvarVideo); var menuVideo = (MenuItem)menu.Items[menu.Items.Count - 1]; Menu(menu, "Abrir pasta", AbrirPasta); Menu(menu, "Excluir", delegate { Excluir(Atual); });
        lista.ContextMenu = menu; lista.ContextMenuOpening += delegate(object o, ContextMenuEventArgs e) { if (Atual == null) e.Handled = true; else Ver(menuVideo, Atual.TemVideo); };
        var opcoes = new ContextMenu { Style = (Style)raiz.FindResource("Menu"), HasDropShadow = true }; Menu(opcoes, "Cortar", delegate { ModoCorte(true); }); Menu(opcoes, "Cantar por cima", CantarPorCima); Menu(opcoes, "Renomear", Renomear); Menu(opcoes, "Abrir pasta", AbrirPasta); Menu(opcoes, "Excluir", delegate { Excluir(Atual); });
        Achar<Button>("mais").Click += delegate { opcoes.PlacementTarget = Achar<Button>("mais"); opcoes.Placement = PlacementMode.Bottom; AbrirMenu(opcoes); };

        Achar<Button>("salvarMais").Click += delegate
        {
            var i = Atual; if (i == null || i.Mp3 == null) return; var m = new ContextMenu { Style = (Style)raiz.FindResource("Menu"), HasDropShadow = true };
            Menu(m, "Substituir “" + Path.GetFileNameWithoutExtension(i.Mp3) + "”", delegate { if (Atual == i) Salvar(true); }); Menu(m, "Mostrar os MP3 na pasta", MostrarMp3);
            m.PlacementTarget = Achar<Button>("salvarMais"); m.Placement = PlacementMode.Top; AbrirMenu(m);
        };
        onda.Buscou += Buscar; tocar.Click += delegate { Tocar(); };
        foreach (var r in new[] { mVoz, mMusica, mEco, mAtraso })
        {
            r.ValueChanged += delegate { MudouAjuste(); };
        }
        for (int k = 0; k < Estudio.QTD; k++) { mE[k] = Achar<Slider>("mE" + k); mE[k].ValueChanged += delegate { MudouAjuste(); }; mE[k].Loaded += PrepararRegua; Explicar("iE" + k, Estudio.Nomes[k], Estudio.Explica[k]); }
        mAfina = Achar<Slider>("mAfina"); mAfina.ValueChanged += delegate { MudouAjuste(); }; mAfina.Loaded += PrepararRegua;
        Explicar("iAfina", "Autotune", "Puxa sua voz para a nota certa. Até 40% corrige sem ninguém notar; de 80% para cima vira o efeito robô, tipo T-Pain. Só mexe na voz."); Explicar("iTom", "Tom", "As notas que o autotune pode usar. No automático, o app descobre ouvindo a música. Se a voz for para notas estranhas, escolha outro tom ou Todas as notas.");
        var tons = new ContextMenu { Style = (Style)raiz.FindResource("Menu"), MaxHeight = 420 }; Menu(tons, "Automático", delegate { MudarTom(-1); }); Menu(tons, "Todas as notas", delegate { MudarTom(24); }); for (int k = 0; k < 24; k++) { int q = k; Menu(tons, Afinador.NomeTom(k), delegate { MudarTom(q); }); }
        Achar<Button>("tom").Click += delegate { tons.PlacementTarget = Achar<Button>("tom"); tons.Placement = PlacementMode.Top; AbrirMenu(tons); };
        Explicar("iVoz", "Voz", "Volume da sua voz na mistura. Em 100%, o app equilibra a voz com a música sozinho."); Explicar("iMusica", "Música", "Volume da música na mistura.");
        Explicar("iEco", "Eco", "Põe sua voz numa sala em vez de num quarto abafado. O tamanho dessa sala fica no Avançado."); Explicar("iAtraso", "Atraso da voz", "Sua voz está atrasada em relação à música? Abaixe o botão. Está adiantada? Suba o botão.");
        Achar<Button>("modo").Click += delegate { avancado = !avancado; Modo(); };
        Achar<Button>("sugestao").Click += delegate { Efeitos(Estudio.Sugestao); };
        foreach (var r in new[] { mVoz, mMusica, mEco, mAtraso, volume, palcoVolume }) r.Loaded += PrepararRegua;
        Achar<Button>("parar").ToolTip = EscutarMic.DicaParar;
        Achar<Button>("restaurar").Click += delegate { if (abaVideo) RestaurarImagem(); else Restaurar(); };
        salvar.Click += delegate { Salvar(); };
        Achar<Button>("renomear").Click += delegate { if (editor.IsVisible) Nomear(); else Renomear(); };
        editor.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Nomear(); } else if (e.Key == Key.Escape) { e.Handled = true; FecharEditor(); } };
        editor.TextChanged += delegate { if (editor.IsVisible) InfoNormal(); };
        Achar<Button>("recadoBotao").Click += delegate { var a = recadoAcao; FecharRecado(); if (a != null) a(); };

        Mesa.Rolagem(Achar<ScrollViewer>("rolagem")); Mesa.Ligar(mVoz, 100); Mesa.Ligar(mMusica, 100); Mesa.Ligar(mEco, 25); Mesa.Ligar(mAtraso, 0); Mesa.Ligar(mAfina, 0); for (int k = 0; k < Estudio.QTD; k++) Mesa.Ligar(mE[k], Estudio.Padrao[k]);
        Digitar(mVoz, "nVoz"); Digitar(mMusica, "nMusica"); Digitar(mEco, "nEco"); Digitar(mAtraso, "nAtraso"); Digitar(mAfina, "nAfina"); for (int k = 0; k < Estudio.QTD; k++) Digitar(mE[k], "nE" + k);
        PrepararImagem(); Aba(false); PreviewKeyDown += Teclas;
        // Depois de clicar com o mouse, o espaco volta a ser tocar e pausar
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(delegate(object o, RoutedEventArgs e) { if (digitando != null && digitandoEm != e.OriginalSource) digitando(true); if (InputManager.Current.MostRecentInputDevice is MouseDevice && !editor.IsVisible && digitando == null) onda.Focus(); }), true);
        SizeChanged += delegate { Escalar(); }; SourceInitialized += delegate { Escurecer(); Encaixar(); };
        LembrarPosicao();
        if (EscutarMic.Teste) { ShowActivated = false; ShowInTaskbar = false; WindowState = WindowState.Normal; WindowStartupLocation = WindowStartupLocation.Manual; Left = -6000; Top = 60; }
        relogio.Tick += delegate { Atualizar(); };
        Listar(); Atualizar(); relogio.Start();
        ThreadPool.QueueUserWorkItem(delegate { EscutarMic.Recuperar(); Dispatcher.BeginInvoke((Action)delegate { int n = EscutarMic.recuperadas; if (n == 0) return; EscutarMic.recuperadas = 0; Listar(); Recado(n == 1 ? "Recuperei uma gravação interrompida." : "Recuperei " + n + " gravações interrompidas.", null, null); }); });
    }

    // O numero embaixo de cada ajuste vira uma caixa de texto: clique nele, ou digite com o botao em foco
    Action<bool> digitando; object digitandoEm;
    void Digitar(Slider s, string nome)
    {
        var n = Achar<TextBlock>(nome); var pai = (Panel)n.Parent; int lugar = pai.Children.IndexOf(n); pai.Children.RemoveAt(lugar); n.VerticalAlignment = VerticalAlignment.Center; string titulo = AutomationProperties.GetName(s);
        var b = new Button { Name = "digitar_" + nome, Style = (Style)raiz.FindResource("Quieto"), Content = n, Height = 24, Padding = new Thickness(9, 0, 9, 0), HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.IBeam, ToolTip = "Clique para digitar" }; AutomationProperties.SetName(b, "Digitar o valor: " + titulo);
        var t = new TextBox { Name = "valor_" + nome, Visibility = Visibility.Collapsed, Width = 58, Height = 24, MaxLength = 7, FontSize = 13, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Background = Pincel.De(30, 30, 30), Foreground = Pincel.Texto, CaretBrush = Pincel.Texto, SelectionBrush = Pincel.Voz, BorderBrush = Pincel.Voz, BorderThickness = new Thickness(0, 0, 0, 2), Padding = new Thickness(0) }; AutomationProperties.SetName(t, titulo);
        var g = new Grid(); g.Children.Add(b); g.Children.Add(t); pai.Children.Insert(lugar, g);
        Action<bool> fechar = null; fechar = delegate(bool vale)
        {
            if (digitando != fechar) return; digitando = null; digitandoEm = null; double v; string x = t.Text.Replace("%", "").Replace("ms", "").Replace('\u2212', '-').Replace(" ", "").Replace(',', '.');
            if (vale && double.TryParse(x, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) s.Value = Math.Max(s.Minimum, Math.Min(s.Maximum, Math.Round(v)));
            bool tinha = t.IsKeyboardFocused; t.Visibility = Visibility.Collapsed; b.Visibility = Visibility.Visible; if (tinha) s.Focus(); // dai as setas continuam de 1 em 1
        };
        Action<string> abrir = delegate(string x)
        {
            if (digitando != null) digitando(true); digitando = fechar; digitandoEm = b; t.Text = x ?? s.Value.ToString("0"); b.Visibility = Visibility.Hidden; t.Visibility = Visibility.Visible; g.UpdateLayout();
            if (!EscutarMic.Teste) t.Focus(); if (x == null) t.SelectAll(); else t.CaretIndex = x.Length;
        };
        b.Click += delegate { abrir(null); }; s.TextInput += delegate(object o, TextCompositionEventArgs e) { if (e.Text.Length == 1 && (char.IsDigit(e.Text[0]) || e.Text[0] == '-' && s.Minimum < 0)) { abrir(e.Text); e.Handled = true; } };
        t.LostKeyboardFocus += delegate { fechar(true); }; t.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Escape) { e.Handled = true; fechar(e.Key == Key.Enter); } };
    }

    static bool DentroDe<T>(object o) where T : DependencyObject { var d = o as DependencyObject; while (d != null) { if (d is T) return true; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); } return false; }
    // Abre so depois que o clique termina: no fim dele o foco vai para a onda, e isso fecharia o menu
    void AbrirMenu(ContextMenu m) { Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate { m.IsOpen = true; }); }
    static void Menu(ContextMenu m, string t, Action a) { var i = new MenuItem { Header = t }; i.Click += delegate { a(); }; m.Items.Add(i); }

    // Clicar na regua e continuar arrastando sem soltar
    static void PrepararRegua(object o, RoutedEventArgs e)
    {
        var s = (Slider)o; s.ApplyTemplate(); var t = s.Template.FindName("PART_Track", s) as Track; if (t == null) return;
        t.Thumb.MouseEnter += delegate(object b, MouseEventArgs m) { if (m.LeftButton == MouseButtonState.Pressed && m.MouseDevice.Captured == null) ((Thumb)b).RaiseEvent(new MouseButtonEventArgs(m.MouseDevice, m.Timestamp, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent }); };
        s.Loaded -= PrepararRegua;
    }

    void Teclas(object o, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox || palco.IsVisible) return;
        if (e.Key == Key.Space && !(Keyboard.FocusedElement is ButtonBase) && Atual != null) { Tocar(); e.Handled = true; }
        else if (e.Key == Key.Escape && onda.Corta) { ModoCorte(false); e.Handled = true; }
        else if (e.Key == Key.Delete && onda.Corta && !DentroDe<ListBox>(Keyboard.FocusedElement)) { Cortar(false); e.Handled = true; }
        else if (e.Key == Key.Escape && painel.IsVisible) { Painel(false); e.Handled = true; }
        else if (e.Key == Key.F2) { Renomear(); e.Handled = true; }
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { Salvar(); e.Handled = true; }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && pendente != null) { Desfazer(); e.Handled = true; }
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && voltas.Count > 0) { VoltarCorte(); e.Handled = true; }
    }

    // Em telas grandes (TV) tudo cresce junto, nao so a onda
    void Escalar()
    {
        double w = ActualWidth - raiz.Margin.Left - raiz.Margin.Right, h = ActualHeight - raiz.Margin.Top - raiz.Margin.Bottom, e = Math.Min(w / 1440, h / 860);
        e = Math.Max(1, Math.Min(2.2, e)); moldura.CaptionHeight = 40 * e; if (Math.Abs(e - tamanho.ScaleX) > 0.005) tamanho.ScaleX = tamanho.ScaleY = e;
    }

    // Maximizada, o Windows deixa a borda para fora da tela; esta folga traz tudo de volta
    void Encaixar()
    {
        bool m = WindowState == WindowState.Maximized; double q = VisualTreeHelper.GetDpi(this).PixelsPerDip; uint dpi = (uint)Math.Round(q * 96); int borda = GetSystemMetricsForDpi(92, dpi);
        raiz.Margin = m ? new Thickness((GetSystemMetricsForDpi(32, dpi) + borda) / q, (GetSystemMetricsForDpi(33, dpi) + borda) / q, (GetSystemMetricsForDpi(32, dpi) + borda) / q, (GetSystemMetricsForDpi(33, dpi) + borda) / q) : new Thickness(0);
        maximizar.Content = ((char)(m ? 0xE923 : 0xE922)).ToString(); AutomationProperties.SetName(maximizar, m ? "Restaurar" : "Maximizar"); Escalar();
    }
    protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); Encaixar(); }
    void AlternarTamanho() { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
    void MaxLuz(bool sim) { if (sim == maxLuz) return; maxLuz = sim; maximizar.Background = sim ? new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)) : Brushes.Transparent; }
    bool NoMax(int x, int y) { if (!maximizar.IsVisible) return false; var p = maximizar.PointFromScreen(new Point(x, y)); return p.X >= 0 && p.Y >= 0 && p.X < maximizar.ActualWidth && p.Y < maximizar.ActualHeight; }
    // Diz ao Windows onde esta o botao de maximizar, para as opcoes de encaixe aparecerem ao passar o mouse
    IntPtr Gancho(IntPtr h, int m, IntPtr w, IntPtr l, ref bool feito)
    {
        if (m == 0x84) { long v = l.ToInt64(); if (NoMax((short)(v & 0xFFFF), (short)((v >> 16) & 0xFFFF))) { feito = true; MaxLuz(true); return (IntPtr)9; } MaxLuz(false); }
        else if ((m == 0xA1 || m == 0xA2 || m == 0xA3) && w.ToInt64() == 9) { feito = true; if (m == 0xA2) AlternarTamanho(); }
        return IntPtr.Zero;
    }

    void Painel(bool sim) { if (sim) ModoCorte(false); recado.Margin = new Thickness(24, 0, sim ? 368 : 24, 20); Ver(painel, sim); Achar<Button>("ajustar").Background = sim ? Pincel.De(56, 56, 56) : Brushes.Transparent; if (sim) Surgir(painel); }
    void Restaurar()
    {
        var i = Atual; if (i == null) return; ConfirmarExclusao(); int[] b = { i.Voz, i.Musica, i.Eco, i.Atraso, i.Afina, i.Tom }, e = (int[])i.Efeitos.Clone();
        PorAjustes(new[] { 100, 100, 25, 0, 0, -1 }, Estudio.Padrao); Recado("Ajustes restaurados.", "Desfazer", delegate { if (Atual == i) PorAjustes(b, e); });
    }
    void PorAjustes(int[] b, int[] e) { mVoz.Value = b[0]; mMusica.Value = b[1]; mEco.Value = b[2]; mAtraso.Value = b[3]; mAfina.Value = b[4]; MudarTom(b[5]); Efeitos(e); }

    void Escurecer()
    {
        var h = new System.Windows.Interop.WindowInteropHelper(this).Handle; int sim = 1, cor = 32 | 32 << 8 | 32 << 16, redondo = 2; System.Windows.Interop.HwndSource.FromHwnd(h).AddHook(Gancho); DwmSetWindowAttribute(h, 33, ref redondo, 4);
        System.Windows.Interop.HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Color.FromRgb(32, 32, 32); // sem clarao branco ao abrir
        DwmSetWindowAttribute(h, 20, ref sim, 4); DwmSetWindowAttribute(h, 35, ref cor, 4);
    }

    static string ArquivoPosicao { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "janela.txt"); } }
    void LembrarPosicao()
    {
        try
        {
            string[] p = File.ReadAllText(ArquivoPosicao).Split(' '); if (p.Length < 6 || p[5].Trim() != "4") return; // guardado por uma tela antiga
            var c = CultureInfo.InvariantCulture; var r = new Rect(double.Parse(p[0], c), double.Parse(p[1], c), double.Parse(p[2], c), double.Parse(p[3], c));
            var t = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (t.Contains(new Point(r.X + 150, r.Y + 20))) { WindowStartupLocation = WindowStartupLocation.Manual; Left = r.X; Top = r.Y; Width = Math.Max(MinWidth, r.Width); Height = Math.Max(MinHeight, r.Height); }
            if (p[4] == "1") WindowState = WindowState.Maximized;
        }
        catch (Exception) { } // primeira vez: fica centralizada
    }
    void GuardarPosicao()
    {
        var r = RestoreBounds; if (r.IsEmpty) return;
        try { File.WriteAllText(ArquivoPosicao, string.Format(CultureInfo.InvariantCulture, "{0:F0} {1:F0} {2:F0} {3:F0} {4} 4", r.X, r.Y, r.Width, r.Height, WindowState == WindowState.Maximized ? 1 : 0)); } catch (Exception) { }
    }

    public void TrazerParaFrente() { if (EscutarMic.Teste) return; if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Topmost = true; Activate(); Topmost = false; }
    protected override void OnContentRendered(EventArgs e) { base.OnContentRendered(e); TrazerParaFrente(); }

    // Camera: a previa na esquerda e o video da gravacao em cima da onda
    CheckBox camera; MediaElement video; Border previa; const int PL = 472, PA = 266; readonly int[] previaBuf = new int[PL * PA]; readonly WriteableBitmap previaImg = new WriteableBitmap(PL, PA, 96, 96, PixelFormats.Bgr32, null);
    int videoPeca; double previaHora, videoEm; bool videoAnda; DateTime videoAcerto;
    void VerCamera(int f)
    {
        int e = Camera.Estado; bool liga = Camera.Ligada; if (camera.IsChecked != liga) camera.IsChecked = liga; camera.IsEnabled = f == 0; Ver(previa, liga); Ver(Achar<Image>("previaImagem"), e == 2);
        if (e != 2) { previaHora = 0; return; }
        double h = Camera.Previa(previaBuf, PL, PA, previaHora); if (h == previaHora) return; previaHora = h; previaImg.WritePixels(new Int32Rect(0, 0, PL, PA), previaBuf, PL * 4, 0);
    }
    void AbrirVideo(Item i)
    {
        bool tem = i != null && i.TemVideo; videoAnda = false; videoEm = -1; if (video.Source != null) { video.Close(); video.Source = null; }
        Achar<RowDefinition>("linhaVideo").Height = tem ? new GridLength(1.4, GridUnitType.Star) : new GridLength(0); Ver(Achar<Border>("lugarVideo"), tem); Ver(Achar<Button>("salvarVideo"), tem); Ver(video, tem); Ver(Achar<TextBlock>("videoTexto"), false);
        if (tem) { vL = 1280; vA = 720; video.Source = new Uri(i.Video); video.Pause(); MostrarImagem(); Enquadrar(); } else if (abaVideo) Aba(false);
        Ver(Achar<FrameworkElement>("abas"), tem); Ver(Achar<FrameworkElement>("painelTitulo"), !tem);
    }
    // Ajustes da imagem: a tela mostra na hora, com a placa de video; o arquivo so e refeito ao salvar
    bool abaVideo; double vL = 1280, vA = 720; readonly Slider[] mV = new Slider[Imagem.QTD]; CheckBox espelhar; FrameworkElement quadro; Tinte tinte; Point puxaDe; bool puxando;
    void PrepararImagem()
    {
        quadro = Achar<FrameworkElement>("quadro"); espelhar = Achar<CheckBox>("espelhar"); var lugar = Achar<Border>("lugarVideo"); lugar.SizeChanged += delegate { Enquadrar(); };
        video.MediaOpened += delegate { if (video.NaturalVideoWidth > 0) { vL = video.NaturalVideoWidth; vA = video.NaturalVideoHeight; Enquadrar(); } };
        for (int k = 0; k < Imagem.QTD; k++) { mV[k] = Achar<Slider>("mV" + k); mV[k].ValueChanged += delegate { MudouImagem(); }; mV[k].Loaded += PrepararRegua; Explicar("iV" + k, Imagem.Nomes[k], Imagem.Explica[k]); Digitar(mV[k], "nV" + k); Mesa.Ligar(mV[k], Imagem.Padrao[k]); }
        espelhar.Checked += delegate { MudouImagem(); }; espelhar.Unchecked += delegate { MudouImagem(); };
        var m = new ContextMenu { Style = (Style)raiz.FindResource("Menu") }; for (int k = 0; k < Imagem.Formatos.Length; k++) { int q = k; Menu(m, Imagem.Formatos[k], delegate { var i = Atual; if (i == null) return; i.Imagem.Formato = q; MostrarImagem(); MudouImagem(); }); }
        Achar<Button>("formato").Click += delegate { m.PlacementTarget = Achar<Button>("formato"); m.Placement = PlacementMode.Bottom; AbrirMenu(m); };
        Achar<Button>("abaSom").Click += delegate { Aba(false); }; Achar<Button>("abaVideo").Click += delegate { Aba(true); };
        // arrastar o video move o enquadramento; a rodinha aproxima. So com os ajustes de video abertos
        lugar.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (!Editando) return; puxaDe = e.GetPosition(lugar); puxando = lugar.CaptureMouse(); e.Handled = true; };
        lugar.MouseMove += delegate(object o, MouseEventArgs e)
        {
            var i = Atual; lugar.Cursor = Editando ? Cursors.SizeAll : null; lugar.ToolTip = Editando && !puxando ? "Arraste para enquadrar. A rodinha do mouse aproxima." : null; if (!puxando || i == null || quadro.ActualWidth < 1) return; var p = e.GetPosition(lugar); var r = i.Imagem.Recorte(vL, vA); double s = r.Width / quadro.ActualWidth, fx = (vL - r.Width) / 2, fy = (vA - r.Height) / 2;
            double dx = (p.X - puxaDe.X) * s * (i.Imagem.Espelho ? 1 : -1), dy = (p.Y - puxaDe.Y) * s; if (fx > 1 && Math.Abs(dx / fx * 100) >= 1) { mV[Imagem.LADOS].Value += Math.Round(dx / fx * 100); puxaDe.X = p.X; } if (fy > 1 && Math.Abs(dy / fy * 100) >= 1) { mV[Imagem.ALTURA].Value += Math.Round(dy / fy * 100); puxaDe.Y = p.Y; }
        };
        lugar.MouseLeftButtonUp += delegate { if (puxando) lugar.ReleaseMouseCapture(); }; lugar.LostMouseCapture += delegate { puxando = false; };
        lugar.MouseWheel += delegate(object o, MouseWheelEventArgs e) { if (!Editando) return; mV[Imagem.ZOOM].Value += e.Delta > 0 ? 5 : -5; e.Handled = true; };
    }
    bool Editando { get { return abaVideo && painel.IsVisible && video.IsVisible; } }
    void Aba(bool v)
    {
        abaVideo = v; Ver(Achar<FrameworkElement>("ajustesSom"), !v); Ver(Achar<FrameworkElement>("ajustesVideo"), v); Achar<FrameworkElement>("abaSomMarca").Opacity = v ? 0 : 1; Achar<FrameworkElement>("abaVideoMarca").Opacity = v ? 1 : 0;
        Achar<Button>("abaSom").Foreground = v ? Pincel.Fraco : Pincel.Texto; Achar<Button>("abaVideo").Foreground = v ? Pincel.Texto : Pincel.Fraco; AutomationProperties.SetItemStatus(Achar<Button>("abaVideo"), v ? "Aberto" : ""); AutomationProperties.SetItemStatus(Achar<Button>("abaSom"), v ? "" : "Aberto"); Achar<ScrollViewer>("rolagem").ScrollToTop();
    }
    void MostrarImagem()
    {
        var i = Atual; if (i == null) return; bool antes = carregando; carregando = true; for (int k = 0; k < Imagem.QTD; k++) mV[k].Value = i.Imagem.V[k]; espelhar.IsChecked = i.Imagem.Espelho; carregando = antes; NumerosImagem(i);
    }
    void NumerosImagem(Item i)
    {
        for (int k = 0; k < Imagem.QTD; k++) { int v = i.Imagem.V[k]; Achar<TextBlock>("nV" + k).Text = (k != Imagem.ZOOM && v > 0 ? "+" : v < 0 ? "−" : "") + Math.Abs(v) + (k == Imagem.ATRASO ? " ms" : "%"); }
        Achar<TextBlock>("formatoTexto").Text = Imagem.Formatos[i.Imagem.Formato]; var r = i.Imagem.Recorte(vL, vA); mV[Imagem.LADOS].IsEnabled = vL - r.Width > 1; mV[Imagem.ALTURA].IsEnabled = vA - r.Height > 1;
    }
    void MudouImagem()
    {
        var i = Atual; if (carregando || i == null) return; for (int k = 0; k < Imagem.QTD; k++) i.Imagem.V[k] = (int)Math.Round(mV[k].Value); i.Imagem.Espelho = espelhar.IsChecked == true;
        if (recado.IsVisible && pendente == null) FecharRecado(); NumerosImagem(i); Enquadrar(); sujo = i; sujoDesde = DateTime.Now;
    }
    void Enquadrar()
    {
        var i = Atual; var lugar = Achar<Border>("lugarVideo"); if (i == null || !i.TemVideo || lugar.ActualWidth < 10 || lugar.ActualHeight < 10) return; var m = i.Imagem; double p = m.Proporcao(vL, vA), w = Math.Min(lugar.ActualWidth, lugar.ActualHeight * p), h = w / p; var r = m.Recorte(vL, vA); double s = w / r.Width;
        quadro.Width = w; quadro.Height = h; video.Width = vL * s; video.Height = vA * s; Canvas.SetLeft(video, -r.X * s); Canvas.SetTop(video, -r.Y * s); quadro.RenderTransform = m.Espelho ? new ScaleTransform(-1, 1) : Transform.Identity;
        if (!m.MudaCor) { video.Effect = null; return; }
        try { if (tinte == null) tinte = Tinte.Novo(); tinte.Por(m); if (video.Effect != tinte) video.Effect = tinte; } catch (Exception) { } // sem a previa das cores, o arquivo salvo sai certo do mesmo jeito
    }
    void RestaurarImagem()
    {
        var i = Atual; if (i == null) return; ConfirmarExclusao(); var era = i.Imagem; i.Imagem = new Imagem(); MostrarImagem(); MudouImagem(); Recado("Ajustes do vídeo restaurados.", "Desfazer", delegate { if (Atual != i) return; i.Imagem = era; MostrarImagem(); MudouImagem(); });
    }

    // O som manda; o video corre atras dele e so e acertado quando se afasta
    void AcompanharVideo(DateTime ja)
    {
        var i = Atual; if (i == null || video.Source == null || !video.IsVisible) return; double alvo = Math.Max(0, i.Cortes.Original(onda.Pos) / 48000.0 - (i.Atraso + i.Imagem.V[Imagem.ATRASO]) / 1000.0); int peca = i.Cortes.Peca(onda.Pos);
        if (tocando)
        {
            double longe = Math.Abs(video.Position.TotalSeconds - alvo), passou = (ja - videoAcerto).TotalSeconds;
            if (videoAnda && peca != videoPeca) { videoPeca = peca; video.Position = TimeSpan.FromSeconds(alvo + 0.05); videoAcerto = ja; return; } // passou por uma emenda
            videoPeca = peca; if (!videoAnda) { video.Position = TimeSpan.FromSeconds(alvo); video.Play(); videoAnda = true; videoAcerto = ja; }
            else if (longe > 0.12 && passou > 2 || longe > 0.8 && passou > 0.5) { video.Position = TimeSpan.FromSeconds(alvo + 0.05); videoAcerto = ja; }
            return;
        }
        if (videoAnda) { video.Pause(); videoAnda = false; videoEm = -1; }
        if (Math.Abs(alvo - videoEm) > 0.02) { video.Position = TimeSpan.FromSeconds(alvo); videoEm = alvo; }
    }

    // O video final: a imagem da webcam com o som do jeito que esta ajustado
    void SalvarVideo()
    {
        var i = Atual; if (i == null || !i.TemVideo || ocupado || EscutarMic.fase != 0) return;
        var efeitos = (int[])i.Efeitos.Clone(); int afina = i.Afina, tom = i.Tom, vz = i.Voz, mu = i.Musica, ec = i.Eco, somAt = i.Atraso, at = i.Atraso + i.Imagem.V[Imagem.ATRASO]; var cortes = i.Cortes; var imagem = i.Imagem.Copia(); bool refaz = imagem.Muda; double dura = video.NaturalDuration.HasTimeSpan ? video.NaturalDuration.TimeSpan.TotalSeconds : i.Cortes.Original(i.Cortes.Dur) / 48000.0; string feito = Path.ChangeExtension(temporario, ".mp4"), meio = Path.Combine(i.Pasta, "video-salvando.mp4"), para = i.LivreVideo(), de = i.Video; var texto = Achar<TextBlock>("salvarVideoTexto");
        ocupado = true; Interlocked.Increment(ref EscutarMic.Salvando); texto.Text = "Salvando…"; int visto = 0;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string e = null;
            try
            {
                Mistura.Fazer(i.Pasta, temporario, vz / 100.0, mu / 100.0, ec / 100.0, somAt, efeitos, afina, tom, cortes);
                Action<double> anda = delegate(double p) { int q = (int)p; if (q <= visto || q > 99) return; visto = q; Dispatcher.BeginInvoke((Action)delegate { if (ocupado) texto.Text = "Salvando " + q + "%"; }); };
                if (refaz) Revelar.Fazer(de, feito, imagem, dura, delegate(double p) { anda(p * 0.7); });
                Camera.Juntar(refaz ? feito : de, temporario, meio, at, delegate(double p) { anda(refaz ? 70 + p * 0.3 : p); }, cortes);
                File.Move(meio, para);
            }
            catch (Exception x) { e = x.HResult == unchecked((int)0x80070070) ? "O disco está cheio. Libere espaço e salve de novo." : "Não deu para salvar o vídeo. Tente de novo."; try { File.Delete(meio); } catch (Exception) { } }
            try { File.Delete(temporario); File.Delete(feito); } catch (Exception) { }
            Interlocked.Decrement(ref EscutarMic.Salvando);
            Dispatcher.BeginInvoke((Action)delegate { ocupado = false; Botoes(); texto.Text = "Salvar vídeo"; if (e != null) { EscutarMic.falha = e; return; } Recado("Vídeo salvo.", "Mostrar", delegate { Explorador(para); }); });
        });
    }

    // Fechar a janela para a gravacao (salvando) e solta o microfone
    protected override void OnClosing(CancelEventArgs e)
    {
        GuardarPosicao(); relogio.Stop(); Pausar(); GuardarAjustes(); ConfirmarExclusao();
        if (EscutarMic.fase == 1 || EscutarMic.fase == 2) EscutarMic.Pedir(2);
        EscutarMic.Pedir(4); AbrirVideo(null); Camera.Desligar();
        try { File.Delete(temporario); } catch (Exception) { }
        base.OnClosing(e);
    }

    void MudarVolume(double v) { EscutarMic.volumeOuvir = (float)(v / 100); volume.Value = v; palcoVolume.Value = v; Achar<TextBlock>("volumeN").Text = v.ToString("0") + "%"; }
    static void Ver(FrameworkElement e, bool sim) { var v = sim ? Visibility.Visible : Visibility.Collapsed; if (e.Visibility != v) e.Visibility = v; }
    static void Surgir(FrameworkElement e) { if (SystemParameters.ClientAreaAnimation) e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))); }

    void Recado(string t, string botao, Action acao)
    {
        Achar<TextBlock>("recadoTexto").Text = t; var b = Achar<Button>("recadoBotao"); b.Content = botao; Ver(b, botao != null); recadoAcao = acao;
        recadoAte = DateTime.Now.AddSeconds(8); Ver(recado, true); Surgir(recado);
    }
    void FecharRecado() { recadoAte = DateTime.MinValue; recadoAcao = null; Ver(recado, false); }

    void Atualizar()
    {
        if (maxLuz) { Ponto c; if (!GetCursorPos(out c) || !NoMax(c.x, c.y)) MaxLuz(false); }
        int f = EscutarMic.fase; bool ligado = EscutarMic.Ligado; var ja = DateTime.Now;
        if (f != 0 && faseAntes == 0)
        {
            Pausar(); FecharEditor(); ModoCorte(false); viva.Comecar(); palcoTempo.Text = "0:00"; musicaEm = vozEm = micEm = ja; estourouEm = DateTime.MinValue;
            Gravando(true); Surgir(palco);
        }
        if (f == 0 && faseAntes != 0)
        {
            Gravando(false); Surgir(casa);
            string antes = itens.Count > 0 ? itens[0].Pasta : ""; Listar();
            if (itens.Count > 0 && itens[0].Pasta != antes) { lista.SelectedIndex = 0; lista.ScrollIntoView(itens[0]); if (EscutarMic.falha == null) Recado("Gravação salva. Aperte play para ouvir.", null, null); }
        }
        faseAntes = f; VerCamera(f);
        if (f != 0) { Palco(f, ja); return; }

        if (ouvir.IsChecked != ligado) ouvir.IsChecked = ligado; Ver(Achar<FrameworkElement>("ouvirMais"), ligado);
        if (ligado)
        {
            bool quer = EscutarMic.MenorDelay, abrindo = (ja - delayEm).TotalSeconds < 1.5 || !EscutarMic.MicVivo; // da tempo de o microfone reabrir
            string dt = !quer ? "Microfone livre para ligações e jogos." : EscutarMic.micTrancado || abrindo ? "Só o Karaokê usa o microfone. Ligações e jogos não ouvem você." : "Não deu para reservar o microfone. Desligue e ligue de novo.";
            if (delayTexto.Text != dt) { delayTexto.Text = dt; delayTexto.Foreground = quer ? Pincel.Aviso : Pincel.Fraco; }
        }
        if (Camera.Falha != null) { EscutarMic.falha = Camera.Falha; Camera.Falha = null; }
        string falha = EscutarMic.falha; if (falha != falhaVista) { falhaVista = falha; if (falha != null) erroTexto.Text = falha; Ver(erro, falha != null); }

        if (tocando) { if (toque.Erro != null) { EscutarMic.falha = "A saída de som não abriu. Confira o fone ou a TV e tente de novo."; Pausar(); } else if (toque.Acabou) Pausar(); }
        if (!afinando && ja > afinarEm) Reafinar();
        if (!medindo && ja > medirEm) Remedir(); onda.Andar();
        if (som != null)
        {
            onda.Pos = ja < buscadoAte ? buscado : tocando ? Math.Max(0, som.Posicao - Toque.NA_FILA) : som.Posicao;
            string t = Onda.Tempo(Math.Min(onda.Pos, Atual != null ? Atual.Quadros : onda.Pos)); if (agora.Text != t) agora.Text = t;
        }
        AcompanharVideo(ja); Achar<Button>("salvarVideo").IsEnabled = !ocupado && som != null;
        string ic = tocando ? PAUSA : PLAY; if ((string)tocar.Content != ic) { tocar.Content = ic; AutomationProperties.SetName(tocar, tocando ? "Pausar" : "Tocar"); }
        salvar.IsEnabled = !ocupado && Atual != null; Achar<Button>("porCima").IsEnabled = Achar<Button>("cortar").IsEnabled = som != null; Ver(Achar<Button>("cortar"), !editor.IsVisible && (!painel.IsVisible || Achar<Border>("lugarOnda").ActualWidth >= 740)); Ver(Achar<Button>("porCima"), !editor.IsVisible && (!painel.IsVisible || Achar<Border>("lugarOnda").ActualWidth >= 640)); // sem espaco, fica so no menu
        if (ja - sujoDesde > TimeSpan.FromSeconds(0.6) && sujoDesde != DateTime.MaxValue) GuardarAjustes();
        if ((recado.IsVisible || pendente != null) && ja > recadoAte && !recado.IsMouseOver) { FecharRecado(); ConfirmarExclusao(); }
    }

    void Palco(int f, DateTime ja)
    {
        parar.IsEnabled = f == 2; string e = f == 1 ? "Preparando…" : f == 3 ? "Salvando…" : "Gravando"; Ver(erro, false); falhaVista = null; if (palcoEstado.Text != e) palcoEstado.Text = e;
        int nv = EscutarMic.nivelVoz, nm = EscutarMic.nivelMusica; EscutarMic.nivelVoz = 0; EscutarMic.nivelMusica = 0;
        if (EscutarMic.Teste && EscutarMic.Numero("KARAOKE_NIVEL") > 0) { double q = ja.TimeOfDay.TotalSeconds; nv = (int)(9000 * (0.55 + 0.45 * Math.Sin(q * 2.1)) * (0.7 + 0.3 * Math.Sin(q * 17))); nm = (int)(7000 * (0.7 + 0.3 * Math.Sin(q * 11))); }
        bool ouve = EscutarMic.Ligado && !EscutarMic.mudo; if (palcoOuvir.IsChecked != ouve) palcoOuvir.IsChecked = ouve; palcoOuvir.IsEnabled = f == 2;
        Ver(Achar<FrameworkElement>("palcoMais"), ouve);
        if (f != 2) return;
        double s = (double)(System.Diagnostics.Stopwatch.GetTimestamp() - EscutarMic.inicioGravacao) / System.Diagnostics.Stopwatch.Frequency;
        string t = Onda.Tempo((long)(s * 48000)); if (palcoTempo.Text != t) palcoTempo.Text = t;
        viva.Somar(nv, nm);
        if (EscutarMic.MicVivo) micEm = ja; if (nm > 100) musicaEm = ja; if (nv > 130) vozEm = ja; if (nv > 32100) estourouEm = ja;
        string a = ""; bool grave = false;
        if (ja - micEm > TimeSpan.FromSeconds(0.9)) { a = "O microfone caiu. Reconecte o cabo USB: a música segue gravando e sua voz volta sozinha."; grave = true; }
        else if (Camera.Falha != null) { a = "A câmera parou. A música e sua voz seguem gravando."; grave = true; }
        else if (ja - estourouEm < TimeSpan.FromSeconds(3)) a = "Sua voz está estourando. Afaste-se um pouco do microfone.";
        else if (!EscutarMic.PorCima && ja - musicaEm > TimeSpan.FromSeconds(4)) a = "Pode soltar a música. Ainda não ouvi nada do PC.";
        else if (ja - vozEm > TimeSpan.FromSeconds(12)) a = "Não estou ouvindo sua voz. O microfone está ligado?";
        if (palcoAvisoTexto.Text != a) { palcoAvisoTexto.Text = a; palcoAviso.Background = a == "" ? Brushes.Transparent : grave ? Pincel.De(138, 34, 50) : Pincel.De(56, 56, 56); }
    }

    void Listar()
    {
        var novos = new List<Item>(); string raizK = EscutarMic.PastaKaraoke(), sel = Atual != null ? Atual.Pasta : null;
        if (Directory.Exists(raizK)) foreach (string d in Directory.GetDirectories(raizK)) { if (pendente != null && pendente.Pasta == d) continue; try { var i = Item.Ler(d); if (i != null) novos.Add(i); } catch (IOException) { } }
        novos.Sort(delegate(Item a, Item b) { return b.Data.CompareTo(a.Data); });
        for (int k = 0; k < novos.Count; k++) foreach (var velho in itens) if (velho.Pasta == novos[k].Pasta) { novos[k] = velho; break; } // nao recarrega o que ja estava aberto
        for (int k = itens.Count - 1; k >= 0; k--) if (!novos.Contains(itens[k])) itens.RemoveAt(k);
        for (int k = 0; k < novos.Count; k++) { int o = itens.IndexOf(novos[k]); if (o < 0) itens.Insert(k, novos[k]); else if (o != k) itens.Move(o, k); }
        if (Atual == null && itens.Count > 0) lista.SelectedIndex = 0;
        Vistas();
    }
    void Vistas() { bool tem = itens.Count > 0; Ver(Achar<FrameworkElement>("vazia"), !tem); Ver(Achar<FrameworkElement>("detalhe"), tem); Ver(Achar<FrameworkElement>("grupoTocar"), tem && !palco.IsVisible); Ver(Achar<FrameworkElement>("grupoSalvar"), tem && !palco.IsVisible); }
    void Gravando(bool sim)
    {
        Ver(casa, !sim); Ver(palco, sim); Ver(gravar, !sim); Ver(parar, sim); Ver(ouvir, !sim); Ver(palcoOuvir, sim); Ver(palcoTempo, sim); lista.IsEnabled = !sim; lista.Opacity = sim ? 0.35 : 1;
        Ver(Achar<FrameworkElement>("ouvirMais"), false); Ver(Achar<FrameworkElement>("palcoMais"), false); if (sim) Ver(recado, false); Vistas();
    }

    // Carrega a gravacao escolhida e desenha a onda
    void Abrir()
    {
        var i = Atual; if (digitando != null) digitando(false); Pausar(); GuardarAjustes(); FecharEditor(); ModoCorte(false); voltas.Clear(); AbrirVideo(i); som = null; tocarAoAbrir = false; buscadoAte = DateTime.MinValue; agora.Text = "0:00"; onda.Limpar("Abrindo…");
        if (i == null) return;
        carregando = true; mVoz.Value = i.Voz; mMusica.Value = i.Musica; mEco.Value = i.Eco; mAtraso.Value = i.Atraso; for (int k = 0; k < Estudio.QTD; k++) mE[k].Value = i.Efeitos[k]; mAfina.Value = i.Afina; carregando = false;
        Numeros(); VerTom(); Cabecalho(); onda.Volumes(i.Voz / 100.0, i.Musica / 100.0); Achar<TextBlock>("fim").Text = " / " + Onda.Tempo(i.Quadros);
        ThreadPool.QueueUserWorkItem(delegate
        {
            Mistura nova = null; bool ruim = false;
            try { nova = new Mistura(i.Pasta, i.Cortes); ruim = nova.Total == 0; if (!ruim && (i.Afina > 0 || i.Efeitos[Estudio.RUIDO] > 0)) nova.Preparar(i.Afina, i.Tom, i.Efeitos[Estudio.RUIDO]); } catch (Exception) { ruim = true; }
            Dispatcher.BeginInvoke((Action)delegate
            {
                if (Atual != i || som != null) return;
                if (ruim) { onda.Limpar("Esta gravação está vazia ou com defeito."); return; }
                som = nova; Aplicar(i, som); if (avancado && painel.IsVisible) VerTom(); onda.Mostrar(som.PicosVoz, som.PicosMusica, som.Total); medirEm = DateTime.Now.AddMilliseconds(420);
                if (tocarAoAbrir) { tocarAoAbrir = false; Tocar(); }
            });
            if (EscutarMic.fase == 0) GC.Collect(); // as gravacoes antigas ocupam muita memoria
        });
    }

    void Cabecalho()
    {
        var i = Atual; if (i == null) return;
        nome.Text = i.Nome; Achar<TextBlock>("renomearTexto").Text = "Dar um nome"; Ver(Achar<TextBlock>("renomearTexto"), i.SemNome); InfoNormal(); Botoes();
    }
    void InfoNormal() { var t = Achar<TextBlock>("info"); Ver(t, editor.IsVisible); t.Foreground = Pincel.Fraco; t.Text = "Enter para salvar, Esc para cancelar"; }
    void Botoes()
    {
        var i = Atual; if (i == null) return; i.Resumir(); if (!editor.IsVisible) InfoNormal();
        if (!ocupado) Achar<TextBlock>("salvarTexto").Text = "Salvar MP3"; AutomationProperties.SetItemStatus(salvar, ocupado ? "Salvando" : i.Mp3 == null ? "Sem MP3" : i.Mp3Velho ? "MP3 antigo" : "MP3 salvo"); Ver(Achar<Button>("salvarMais"), i.Mp3Velho);
    }

    static void Aplicar(Item i, Mistura m) { m.Voz = i.Voz / 100f; m.Musica = i.Musica / 100f; m.Eco = i.Eco / 100f; m.Atraso = i.Atraso; m.Efeitos = (int[])i.Efeitos.Clone(); }
    // O "i" ao lado de cada ajuste: passe o mouse, clique ou chegue pelo teclado
    void Explicar(string botao, string titulo, string texto)
    {
        var b = Achar<Button>(botao); var d = Achar<Border>("dica"); var c = Achar<Canvas>("camada"); AutomationProperties.SetName(b, "O que faz: " + titulo); AutomationProperties.SetHelpText(b, texto);
        Action mostrar = delegate
        {
            Achar<TextBlock>("dicaNome").Text = titulo; Achar<TextBlock>("dicaTexto").Text = texto; d.Measure(new Size(300, 1000)); double alto = 0; Ver(d, true); d.Measure(new Size(300, 1000)); alto = d.DesiredSize.Height;
            var p = b.TransformToVisual(c).Transform(new Point(12, 0)); Canvas.SetLeft(d, Math.Max(12, Math.Min(c.ActualWidth - 312, p.X - 40))); Canvas.SetTop(d, Math.Max(8, p.Y - alto - 8)); Surgir(d);
        };
        Action sumir = delegate { Ver(d, false); };
        b.MouseEnter += delegate { mostrar(); }; b.Click += delegate { mostrar(); }; b.MouseLeave += delegate { sumir(); }; b.LostKeyboardFocus += delegate { if (!b.IsMouseOver) sumir(); };
        b.GotKeyboardFocus += delegate { if (InputManager.Current.MostRecentInputDevice is KeyboardDevice) mostrar(); };
    }
    void Modo()
    {
        Ver(Achar<FrameworkElement>("avancado"), avancado); Ver(Achar<Button>("sugestao"), avancado); Ver(Achar<Border>("dica"), false); Achar<TextBlock>("modoSeta").Text = ((char)(avancado ? 0xE70E : 0xE70D)).ToString(); if (avancado) { VerTom(); Surgir(Achar<FrameworkElement>("avancado")); }
    }
    void VerTom()
    {
        var i = Atual; var x = som; if (i == null) return; var t = Achar<TextBlock>("tomTexto");
        if (i.Tom >= 0) { t.Text = Maiuscula(Afinador.NomeTom(i.Tom)); return; }
        t.Text = x == null || x.Tom < 0 ? "Automático" : "Automático: " + Afinador.NomeTom(x.Tom);
        if (x != null && x.Tom < 0) ThreadPool.QueueUserWorkItem(delegate { x.DescobrirTom(); Dispatcher.BeginInvoke((Action)delegate { if (som == x) VerTom(); }); });
    }
    static string Maiuscula(string t) { return char.ToUpper(t[0]) + t.Substring(1); }
    void MudarTom(int t) { var i = Atual; if (i == null || i.Tom == t) return; i.Tom = t; VerTom(); MudouAjuste(); }
    void Reafinar()
    {
        var i = Atual; var x = som; afinarEm = DateTime.MaxValue; if (i == null || x == null) return; int f = i.Afina, t = i.Tom, r = i.Efeitos[Estudio.RUIDO]; afinando = true;
        ThreadPool.QueueUserWorkItem(delegate { try { x.Preparar(f, t, r); } catch (Exception) { } afinando = false; medirEm = DateTime.MinValue; });
    }
    // As barras mostram o som ja com os efeitos
    DateTime medirEm = DateTime.MaxValue; bool medindo;
    void Remedir()
    {
        var x = som; medirEm = DateTime.MaxValue; if (x == null) return; medindo = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            float[] a = null, b = null; try { x.Medir(out a, out b); } catch (Exception) { }
            Dispatcher.BeginInvoke((Action)delegate { medindo = false; if (som == x && a != null) onda.Trocar(a, b); });
        });
    }
    void Efeitos(int[] v) { for (int k = 0; k < Estudio.QTD; k++) mE[k].Value = v[k]; }
    void Numeros()
    {
        Achar<TextBlock>("nAfina").Text = mAfina.Value.ToString("0") + "%"; for (int k = 0; k < Estudio.QTD; k++) Achar<TextBlock>("nE" + k).Text = mE[k].Value.ToString("0") + "%";
        Achar<TextBlock>("nVoz").Text = mVoz.Value.ToString("0") + "%"; Achar<TextBlock>("nMusica").Text = mMusica.Value.ToString("0") + "%"; Achar<TextBlock>("nEco").Text = mEco.Value.ToString("0") + "%";
        int a = (int)Math.Round(mAtraso.Value); Achar<TextBlock>("nAtraso").Text = (a > 0 ? "+" : a < 0 ? "−" : "") + Math.Abs(a) + " ms";
    }
    void MudouAjuste()
    {
        var i = Atual; if (carregando || i == null) return;
        int ruidoAntes = i.Efeitos[Estudio.RUIDO]; i.Voz = (int)Math.Round(mVoz.Value); i.Musica = (int)Math.Round(mMusica.Value); i.Eco = (int)Math.Round(mEco.Value); i.Atraso = (int)Math.Round(mAtraso.Value); for (int k = 0; k < Estudio.QTD; k++) i.Efeitos[k] = (int)Math.Round(mE[k].Value); int af = (int)Math.Round(mAfina.Value); if (af != i.Afina || i.Tom != tomFeito || i.Efeitos[Estudio.RUIDO] != ruidoAntes) { i.Afina = af; tomFeito = i.Tom; afinarEm = DateTime.Now.AddMilliseconds(120); }
        if (recado.IsVisible && pendente == null) FecharRecado();
        Numeros(); onda.Volumes(i.Voz / 100.0, i.Musica / 100.0); if (som != null) { Aplicar(i, som); if (medirEm == DateTime.MaxValue) medirEm = DateTime.Now.AddMilliseconds(60); } Botoes(); sujo = i; sujoDesde = DateTime.Now;
    }
    int tomFeito = -1; Item sujo; void GuardarAjustes() { sujoDesde = DateTime.MaxValue; if (sujo != null) { sujo.Guardar(); sujo = null; } }

    void Tocar()
    {
        if (tocando) { Pausar(); return; }
        if (Atual == null || EscutarMic.fase != 0) return;
        if (som == null) { tocarAoAbrir = true; return; }
        EscutarMic.falha = null; if (som.Posicao >= som.Total) som.Pular(0, false);
        toque = new Toque(som); toque.Comecar(); tocando = true;
    }
    void Pausar() { if (!tocando) return; toque.Parar(); tocando = false; toque = null; buscadoAte = DateTime.MinValue; }
    void Buscar(int q)
    {
        if (som == null) return; q = Math.Max(0, Math.Min(som.Total, q));
        som.Pular(q, tocando); buscado = q; buscadoAte = DateTime.Now.AddMilliseconds(tocando ? 180 : 0); onda.Pos = q;
    }

    // Toca esta gravacao no fone, do jeito que esta ajustada, e grava uma nova com ela no lugar da musica
    void CantarPorCima()
    {
        var i = Atual; if (i == null || som == null || EscutarMic.fase != 0) return;
        Pausar(); GuardarAjustes(); FecharEditor(); EscutarMic.falha = null;
        string pasta = i.Pasta; var efeitos = (int[])i.Efeitos.Clone(); int vz = i.Voz, mu = i.Musica, ec = i.Eco, at = i.Atraso, afina = i.Afina, tom = i.Tom; var cortes = i.Cortes;
        EscutarMic.CantarPorCima(delegate { return Mistura.Inteira(pasta, vz / 100.0, mu / 100.0, ec / 100.0, at, efeitos, afina, tom, cortes); });
    }

    // Cortar: marca um pedaco na onda e tira, ou fica so com ele. So anota o corte; os arquivos da gravacao nao mudam
    readonly Stack<Cortes> voltas = new Stack<Cortes>();
    void ModoCorte(bool sim)
    {
        if (sim && (som == null || EscutarMic.fase != 0) || sim == onda.Corta && sim == Achar<FrameworkElement>("corte").IsVisible) return;
        if (sim) { FecharEditor(); Painel(false); } onda.Corta = sim; Ver(Achar<FrameworkElement>("corte"), sim); Achar<Button>("cortar").Background = sim ? Pincel.De(56, 56, 56) : Brushes.Transparent; if (sim) { VerCorte(); Surgir(Achar<FrameworkElement>("corte")); if (!EscutarMic.Teste) onda.Focus(); }
    }
    void VerCorte()
    {
        var i = Atual; if (i == null || !onda.Corta) return; bool tem = onda.Marcado, tudo = tem && onda.MarcaAte - onda.MarcaDe > i.Cortes.Dur - 4800;
        string t = tem ? Onda.Fino(onda.MarcaDe) + " até " + Onda.Fino(onda.MarcaAte) : "Arraste na onda para marcar um pedaço"; var x = Achar<TextBlock>("corteTexto"); if (x.Text != t) x.Text = t;
        Achar<Button>("corteTirar").IsEnabled = Achar<Button>("corteManter").IsEnabled = tem && !tudo; Ver(Achar<Button>("corteVoltar"), i.Cortes.Tem);
    }
    void Cortar(bool manter)
    {
        var i = Atual; if (i == null || som == null || !onda.Corta || !onda.Marcado) return; int a = onda.MarcaDe, b = onda.MarcaAte; var era = i.Cortes; var novo = manter ? era.Manter(a, b) : era.Tirar(a, b);
        if (novo.Dur < 4800) { Recado(manter ? "Esse pedaço é curto demais." : "Não sobraria nada da gravação.", null, null); return; }
        ConfirmarExclusao(); voltas.Push(era); var resto = new Cortes(era.Dur); resto = manter ? resto.Manter(a, b) : resto.Tirar(a, b); // as barras ja na tela, sem o pedaco
        PorCortes(i, novo, resto.Barras(onda.BarrasVoz, Mistura.BLOCO), resto.Barras(onda.BarrasMusica, Mistura.BLOCO), manter ? 0 : Math.Max(0, a - 96000)); // 2 s antes da emenda: o play ja mostra como ficou
        Recado(manter ? "Ficou só o pedaço marcado." : "Pedaço cortado.", "Desfazer", VoltarCorte);
    }
    void VoltarCorte() { var i = Atual; if (i == null || som == null || voltas.Count == 0) return; FecharRecado(); PorCortes(i, voltas.Pop(), null, null, 0); }
    void SemCortes()
    {
        var i = Atual; if (i == null || som == null || !i.Cortes.Tem) return; ConfirmarExclusao(); voltas.Push(i.Cortes); PorCortes(i, i.Cortes.Inteiro(), null, null, 0); Recado("Gravação inteira de volta.", "Desfazer", VoltarCorte);
    }
    void PorCortes(Item i, Cortes c, float[] v, float[] m, int ir)
    {
        Pausar(); i.Cortes = c; som.Cortes = c; som.Pular(ir, false); buscadoAte = DateTime.MinValue; var pv = som.PicosVoz; var pm = som.PicosMusica;
        onda.Recortar(v != null && v.Length == pv.Length ? v : pv, m != null && m.Length == pm.Length ? m : pm, som.Total); onda.Pos = ir; videoEm = -1;
        Achar<TextBlock>("fim").Text = " / " + Onda.Tempo(i.Quadros); medirEm = DateTime.Now.AddMilliseconds(60); VerCorte(); Botoes(); i.Guardar();
    }

    void Salvar() { Salvar(false); }
    void Salvar(bool troca)
    {
        var i = Atual; if (i == null || ocupado || EscutarMic.fase != 0) return;
        i.Conferir(); if (i.Mp3 != null && !i.Mp3Velho) { Botoes(); Recado("Este MP3 já está salvo.", "Mostrar", MostrarMp3); return; }
        var efeitos = (int[])i.Efeitos.Clone(); int afina = i.Afina, tom = i.Tom; string com = i.Ajustes, para = troca && i.Mp3 != null ? i.Mp3 : i.Livre(); int vz = i.Voz, mu = i.Musica, ec = i.Eco, at = i.Atraso; var cortes = i.Cortes; Ver(Achar<Button>("salvarMais"), false);
        ocupado = true; Interlocked.Increment(ref EscutarMic.Salvando); Achar<TextBlock>("salvarTexto").Text = "Salvando…"; AutomationProperties.SetItemStatus(salvar, "Salvando");
        ThreadPool.QueueUserWorkItem(delegate
        {
            string e = null;
            try { Mistura.Fazer(i.Pasta, temporario, vz / 100.0, mu / 100.0, ec / 100.0, at, efeitos, afina, tom, cortes); Mistura.ParaMp3(temporario, para); }
            catch (Exception x) { e = x.HResult == unchecked((int)0x80070070) ? "O disco está cheio. Libere espaço e salve de novo." : "Não deu para salvar o MP3. Se ele estiver aberto em outro programa, feche e tente de novo."; }
            try { File.Delete(temporario); } catch (Exception) { }
            Interlocked.Decrement(ref EscutarMic.Salvando);
            Dispatcher.BeginInvoke((Action)delegate
            {
                ocupado = false; if (e != null) { EscutarMic.falha = e; Botoes(); return; }
                i.Fez(para, com); i.Guardar(); i.Resumir(); Botoes(); Recado(troca ? "MP3 substituído." : i.Mp3s.Count > 1 ? "Salvo como “" + Path.GetFileNameWithoutExtension(para) + "”." : "MP3 salvo.", "Mostrar", delegate { Explorador(para); });
            });
        });
    }
    static void Explorador(string arquivo) { if (EscutarMic.Teste) return; System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + arquivo + "\""); }
    void MostrarMp3() { var i = Atual; if (i == null || i.Mp3 == null) return; if (File.Exists(i.Mp3)) Explorador(i.Mp3); else { i.Conferir(); Botoes(); } }
    void AbrirPasta() { var i = Atual; if (i != null && !EscutarMic.Teste) System.Diagnostics.Process.Start("explorer.exe", "\"" + i.Pasta + "\""); }

    // Some da lista na hora, mas so vai para a Lixeira quando o "Desfazer" acaba
    void Excluir(Item i)
    {
        if (i == null || ocupado || EscutarMic.fase != 0) return;
        ConfirmarExclusao(); GuardarAjustes(); int n = itens.IndexOf(i); if (n < 0) return; bool era = Atual == i; if (era) Pausar();
        pendente = i; pendenteEm = n; if (era && itens.Count > 1) lista.SelectedIndex = n + 1 < itens.Count ? n + 1 : n - 1;
        itens.RemoveAt(n); Vistas(); Recado("“" + i.Nome + "” foi excluída.", "Desfazer", Desfazer);
    }
    void Desfazer() { var i = pendente; if (i == null) return; pendente = null; itens.Insert(Math.Min(pendenteEm, itens.Count), i); Vistas(); lista.SelectedItem = i; FecharRecado(); }
    void ConfirmarExclusao()
    {
        var i = pendente; if (i == null) return; pendente = null;
        try
        {
            if (EscutarMic.Teste) Directory.Delete(i.Pasta, true); // so gravacoes falsas
            else Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(i.Pasta, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (Exception) { EscutarMic.falha = "Não deu para excluir “" + i.Nome + "”. Feche outros programas que estejam usando a gravação e tente de novo."; if (Directory.Exists(i.Pasta)) Listar(); }
    }

    void Renomear()
    {
        var i = Atual; if (i == null || ocupado || EscutarMic.fase != 0) return;
        editor.Text = i.SemNome ? "" : i.Nome; Ver(nome, false); Ver(editor, true); InfoNormal(); Ver(Achar<TextBlock>("renomearTexto"), true); Achar<TextBlock>("renomearTexto").Text = "Salvar nome"; Achar<TextBlock>("renomearIcone").Text = ((char)0xE73E).ToString();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate { if (!EscutarMic.Teste) editor.Focus(); editor.SelectAll(); });
    }
    void FecharEditor() { if (!editor.IsVisible && editor.Visibility != Visibility.Visible) return; Ver(editor, false); Ver(nome, true); Achar<TextBlock>("renomearIcone").Text = ((char)0xE70F).ToString(); Cabecalho(); if (!EscutarMic.Teste) onda.Focus(); }
    static void MoverPasta(string de, string para) { for (int k = 0; ; k++) try { Directory.Move(de, para); return; } catch (IOException) { if (k == 20) throw; Thread.Sleep(50); } } // o Windows demora um instante para soltar o video
    void ErroNome(string t) { var x = Achar<TextBlock>("info"); x.Text = t; x.Foreground = Pincel.Aviso; }
    void Nomear()
    {
        var i = Atual; if (i == null) { FecharEditor(); return; }
        string n = editor.Text; foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, ' ');
        while (n.Contains("  ")) n = n.Replace("  ", " "); n = n.Trim().TrimEnd('.', ' ');
        if (n == "" || n == i.Nome) { FecharEditor(); return; }
        string para = Path.Combine(EscutarMic.PastaKaraoke(), n); bool soLetras = para.Equals(i.Pasta, StringComparison.OrdinalIgnoreCase);
        if (Directory.Exists(para) && !soLetras) { ErroNome("Já existe uma gravação com esse nome. Que tal “" + n + " 2”?"); return; }
        try
        {
            GuardarAjustes(); string baseAntes = i.Base; AbrirVideo(null); // o video aberto prenderia a pasta
            if (soLetras) { string meio = i.Pasta + " ~"; MoverPasta(i.Pasta, meio); Directory.Move(meio, para); } else MoverPasta(i.Pasta, para);
            i.Pasta = para; i.Nome = n; i.SemNome = false;
            foreach (var v in i.Mp3s) // o nome novo vale para todos; o numero da versao fica
            {
                string arq = Path.GetFileNameWithoutExtension(v.Arq), de = Path.Combine(para, Path.GetFileName(v.Arq)); v.Arq = de;
                var r = System.Text.RegularExpressions.Regex.Match(arq, @"^(.*?)( \(\d+\))?$"); bool nosso = i.Mp3s.Count == 1 || r.Groups[1].Value.Equals(baseAntes, StringComparison.OrdinalIgnoreCase) || arq.Equals(baseAntes, StringComparison.OrdinalIgnoreCase); if (!nosso) continue;
                string novo = Path.Combine(para, n + (arq.Equals(baseAntes, StringComparison.OrdinalIgnoreCase) ? "" : r.Groups[2].Value) + ".mp3"); try { if (!de.Equals(novo, StringComparison.OrdinalIgnoreCase)) { File.Move(de, novo); v.Arq = novo; } } catch (IOException) { }
            }
            foreach (string v4 in Directory.GetFiles(para, "*.mp4")) { string a4 = Path.GetFileNameWithoutExtension(v4); if (baseAntes != "" && a4.StartsWith(baseAntes, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(v4) != Camera.PRONTO) try { File.Move(v4, Path.Combine(para, n + a4.Substring(baseAntes.Length) + ".mp4")); } catch (IOException) { } }
            i.Guardar();
            i.Resumir(); FecharEditor(); AbrirVideo(i);
        }
        catch (Exception) { AbrirVideo(i); ErroNome("Esse nome não deu certo. Tente outro, ou feche programas que estejam usando a gravação."); }
    }
}
