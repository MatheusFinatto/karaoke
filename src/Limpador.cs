using System;
using System.Threading.Tasks;

// Limpar ruido: aprende o chiado da propria gravacao nos trechos mais quietos, frequencia por frequencia, e tira so ele, ate por baixo da voz.
// Calculado de uma vez, fora do som, entao sabe o que vem depois e nao corta o comeco das palavras
public class Limpador
{
    const int N = 2048, H = N / 2 + 1, PASSO = 512, AQUECE = 40; // 43 ms por janela, uma a cada 11 ms
    static readonly float[] janela = new float[N], co = new float[N / 2], se = new float[N / 2]; static readonly int[] troca = new int[N];
    static Limpador()
    {
        for (int i = 0; i < N; i++) { janela[i] = (float)Math.Sqrt(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)); int r = 0; for (int b = 0; b < 11; b++) if ((i & 1 << b) != 0) r |= 1 << 10 - b; troca[i] = r; }
        for (int i = 0; i < N / 2; i++) { co[i] = (float)Math.Cos(2 * Math.PI * i / N); se[i] = (float)-Math.Sin(2 * Math.PI * i / N); }
    }

    readonly float[] ruido = new float[H]; readonly float[] nivel; // potencia do chiado por frequencia; e quanto cada janela passa dele, em dB
    readonly int quadros; readonly bool serve;

    public Limpador(short[] v)
    {
        quadros = v.Length / PASSO + 1; nivel = new float[quadros]; var forca = new double[quadros];
        for (int k = 0; k < quadros; k++) { double q = 0; int de = Math.Max(0, k * PASSO - N / 2), ate = Math.Min(v.Length, k * PASSO + N / 2); for (int i = de; i < ate; i++) q += (double)v[i] * v[i]; forca[k] = ate > de ? q / (ate - de) : 0; }
        // janelas sem nada (microfone caido) nao contam como chiado
        int uteis = 0; foreach (double q in forca) if (q > 0.5) uteis++; if (uteis < 40) return; serve = true;
        int salto = Math.Max(1, uteis / 3000), n = 0; var quais = new int[uteis / salto + 1]; for (int k = 0, c = 0; k < quadros; k++) if (forca[k] > 0.5 && c++ % salto == 0) quais[n++] = k;
        var p = new float[n][]; Parallel.For(0, n, () => new float[2 * N], (j, e, m) => { p[j] = new float[H]; Espectro(v, quais[j], m); for (int b = 0; b < H; b++) p[j][b] = m[b] * m[b] + m[N + b] * m[N + b]; return m; }, m => { });
        // chiado = o que sobra, em cada frequencia, quando nada esta tocando nela. A media de 4 vizinhas deixa a conta estavel
        Parallel.For(0, H, b =>
        {
            var x = new float[n]; for (int j = 0; j < n; j++) { float s = 0; int c = 0; for (int d = -1; d <= 2; d++) if (b + d >= 0 && b + d < H) { s += p[j][b + d]; c++; } x[j] = s / c; }
            Array.Sort(x); ruido[b] = Math.Max(1e-3f, x[n / 10] * 1.9f);
        });
        // um som continuo (guitarra sem pausa) nao pode virar chiado: fica pelo menos 14 dB abaixo do som normal
        double total = 0, cheio = 0; for (int b = 4; b < H; b++) total += ruido[b]; var t = new double[n]; for (int j = 0; j < n; j++) { double s = 0; for (int b = 4; b < H; b++) s += p[j][b]; t[j] = s; } Array.Sort(t); cheio = t[n * 3 / 4];
        if (total > cheio * 0.04) { float f = (float)(cheio * 0.04 / total); for (int b = 0; b < H; b++) ruido[b] *= f; total *= f; }
        Parallel.For(0, quadros, () => new float[2 * N], (k, e, m) => { Espectro(v, k, m); double s = 0; for (int b = 4; b < H; b++) s += m[b] * m[b] + m[N + b] * m[N + b]; nivel[k] = (float)(10 * Math.Log10(Math.Max(1e-9, s / total))); return m; }, m => { });
    }

    // forca de 0 a 1. x e a voz (pode ja estar afinada), do mesmo tamanho da original
    public short[] Limpar(short[] x, double forca)
    {
        if (!serve || forca <= 0) return x;
        float piso = (float)Math.Pow(10, -36 * Math.Pow(forca, 0.6) / 20), pausa = (float)Math.Pow(10, -24 * forca / 20), mais = (float)(1 + 1.5 * forca);
        // nas pausas abaixa o resto tambem. Abre 50 ms antes do som e espera 250 ms para fechar
        var g = new float[quadros]; bool aberto = false; int ultimo = -1000;
        for (int k = 0; k < quadros; k++) { aberto = nivel[k] > (aberto ? 5 : 8); if (aberto) ultimo = k; g[k] = k - ultimo <= 23 ? 1 : 0; }
        for (int k = quadros - 1, prox = int.MaxValue; k >= 0; k--) { if (nivel[k] > 8) prox = k; if (prox != int.MaxValue && prox - k <= 5) g[k] = 1; }
        float a = 1; for (int k = 0; k < quadros; k++) { a += (g[k] - a) * (g[k] > a ? 0.6f : 0.12f); g[k] = (float)Math.Pow(pausa, 1 - a); }

        int partes = (quadros + 499) / 500; var feito = new float[partes][];
        Parallel.For(0, partes, parte =>
        {
            int de = parte * 500, ate = Math.Min(quadros, de + 500); var y = new float[(ate - de) * PASSO + N]; var m = new float[2 * N]; var antes = new float[H]; var ganho = new float[H];
            for (int k = Math.Max(0, de - AQUECE); k < ate; k++)
            {
                Espectro(x, k, m);
                for (int b = 0; b < H; b++)
                {
                    float r = (m[b] * m[b] + m[N + b] * m[N + b]) / (ruido[b] * mais), s = 0.96f * antes[b] + 0.04f * Math.Max(0, r - 1), w = s / (1 + s); // a memoria da janela anterior evita o som de "agua"
                    antes[b] = w * w * r; ganho[b] = w;
                }
                if (k < de) continue;
                for (int b = 0; b < H; b++)
                {
                    float w = Math.Max(piso, (ganho[Math.Max(0, b - 1)] + 2 * ganho[b] + ganho[Math.Min(H - 1, b + 1)]) / 4) * g[k]; m[b] *= w; m[N + b] *= w;
                    if (b > 0 && b < N / 2) { m[N - b] = m[b]; m[2 * N - b] = -m[N + b]; }
                }
                for (int i = N; i < 2 * N; i++) m[i] = -m[i]; Fft(m); int o = (k - de) * PASSO; for (int i = 0; i < N; i++) y[o + i] += m[i] * janela[i] / (2 * N);
            }
            feito[parte] = y;
        });
        var saida = new float[quadros * PASSO + N]; for (int q = 0; q < partes; q++) { int o = q * 500 * PASSO; for (int i = 0; i < feito[q].Length; i++) saida[o + i] += feito[q][i]; }
        var z = new short[x.Length]; for (int i = 0; i < z.Length; i++) z[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(saida[i + N / 2]))); return z;
    }

    // Janela k, centrada em k * PASSO. m guarda a parte real e, em seguida, a imaginaria
    static void Espectro(short[] x, int k, float[] m)
    {
        int de = k * PASSO - N / 2; for (int i = 0; i < N; i++) { int j = de + i; m[i] = j >= 0 && j < x.Length ? x[j] * janela[i] : 0; m[N + i] = 0; } Fft(m);
    }
    static void Fft(float[] m)
    {
        for (int i = 0; i < N; i++) { int j = troca[i]; if (i < j) { float t = m[i]; m[i] = m[j]; m[j] = t; t = m[N + i]; m[N + i] = m[N + j]; m[N + j] = t; } }
        for (int l = 1, s = N / 2; l < N; l <<= 1, s >>= 1) for (int k = 0; k < l; k++)
        {
            float c = co[k * s], d = se[k * s]; for (int i = k; i < N; i += 2 * l) { int j = i + l; float r = m[j] * c - m[N + j] * d, q = m[j] * d + m[N + j] * c; m[j] = m[i] - r; m[N + j] = m[N + i] - q; m[i] += r; m[N + i] += q; }
        }
    }
}
