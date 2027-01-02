using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

// Ajustes do video. O video.mp4 nunca muda: a tela mostra com a placa de video (Tinte) e o Salvar refaz as imagens com a mesma conta (Revelar)
public class Imagem
{
    public const int ZOOM = 0, LADOS = 1, ALTURA = 2, LUZ = 3, CONTRASTE = 4, COR = 5, ATRASO = 6, QTD = 7;
    public static readonly int[] Padrao = { 100, 0, 0, 0, 0, 0, 0 }, Min = { 100, -100, -100, -100, -100, -100, -1000 }, Max = { 300, 100, 100, 100, 100, 100, 1000 };
    public static readonly string[] Nomes = { "Zoom", "Lados", "Altura", "Luz", "Contraste", "Cor", "Atraso da imagem" };
    public static readonly string[] Explica =
    {
        "Aproxima a imagem. Depois, arraste o próprio vídeo com o mouse para escolher o que aparece.",
        "Move o enquadramento para a esquerda ou para a direita. Só tem efeito com zoom ou em outro formato.",
        "Move o enquadramento para cima ou para baixo. Só tem efeito com zoom ou em outro formato.",
        "Clareia ou escurece a imagem sem estourar o branco. Ajuda em quarto escuro.",
        "Aumenta a diferença entre claro e escuro. Abaixe para uma imagem mais suave.",
        "Deixa as cores mais vivas. No mínimo, o vídeo fica em preto e branco.",
        "A imagem está atrasada em relação ao som? Abaixe o botão. Está adiantada? Suba. Câmera de celular costuma atrasar um pouco."
    };
    public static readonly string[] Formatos = { "Original", "Em pé (celular)", "Quadrado" };

    public readonly int[] V = (int[])Padrao.Clone(); public bool Espelho; public int Formato;
    public bool Tem { get { return Muda || V[ATRASO] != 0; } }
    public bool MudaCor { get { return V[LUZ] != 0 || V[CONTRASTE] != 0 || V[COR] != 0; } }
    public bool Muda { get { return V[ZOOM] != 100 || Espelho || Formato != 0 || MudaCor; } } // precisa refazer as imagens?
    public Imagem Copia() { return Ler(ToString()); }
    public override string ToString() { return string.Join(" ", V) + " " + (Espelho ? 1 : 0) + " " + Formato; }
    public static Imagem Ler(string t)
    {
        var i = new Imagem(); int[] p; try { p = t.Trim().Split(' ').Select(int.Parse).ToArray(); } catch (Exception) { return i; } if (p.Length < QTD + 2) return i;
        for (int k = 0; k < QTD; k++) i.V[k] = Math.Max(Min[k], Math.Min(Max[k], p[k])); i.Espelho = p[QTD] == 1; i.Formato = Math.Max(0, Math.Min(2, p[QTD + 1])); return i;
    }
    const string ARQ = "imagem.txt";
    public static Imagem Abrir(string pasta) { try { return Ler(File.ReadAllText(Path.Combine(pasta, ARQ))); } catch (Exception) { return new Imagem(); } }
    public void Guardar(string pasta) { string a = Path.Combine(pasta, ARQ); try { if (Tem || File.Exists(a)) File.WriteAllText(a, ToString()); } catch (Exception) { } }

    // Largura dividida pela altura do resultado, para uma imagem l x a
    public double Proporcao(double l, double a) { return Formato == 1 ? 9 / 16.0 : Formato == 2 ? 1 : l / a; }
    // Pedaco da imagem original que aparece
    public Rect Recorte(double l, double a)
    {
        double p = Proporcao(l, a), w = Math.Min(l, a * p), h = w / p, z = V[ZOOM] / 100.0; w /= z; h /= z;
        return new Rect((l - w) / 2 * (1 + V[LADOS] / 100.0), (a - h) / 2 * (1 - V[ALTURA] / 100.0), w, h);
    }
    public void Tamanho(int l, int a, out int l2, out int a2) { if (Formato == 1) { l2 = Math.Min(l, a) & ~1; a2 = (int)(l2 * 16 / 9.0 + 0.5) & ~1; } else if (Formato == 2) l2 = a2 = Math.Min(l, a) & ~1; else { l2 = l; a2 = a; } }

    // A conta das cores, igual na tela e no arquivo. Claridade: curva e contraste; cor: so multiplica
    public double Curva { get { return Math.Pow(2, -1.6 * V[LUZ] / 100.0); } }
    public double Forca { get { double c = V[CONTRASTE] / 100.0; return 1 + (c > 0 ? 1.6 : 0.8) * c; } }
    public double Vivas { get { double c = V[COR] / 100.0; return (c > 0 ? 1 + 2 * c : 1 + c) * (1 + (Forca - 1) * 0.5); } }
}

// A mesma conta na placa de video, para mexer com o video tocando
public class Tinte : ShaderEffect
{
    const string CONTA = "sampler2D s:register(s0); float4 k:register(c0); float4 main(float2 uv:TEXCOORD):COLOR { float4 c=tex2D(s,uv); float y=dot(c.rgb,float3(0.2126,0.7152,0.0722)); float n=saturate((pow(max(y,0.0001),k.x)-0.5)*k.y+0.5); c.rgb=saturate((c.rgb-y)*k.z+n); return c; }";
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] fonte, IntPtr tam, string nome, IntPtr def, IntPtr inc, [MarshalAs(UnmanagedType.LPStr)] string entrada, [MarshalAs(UnmanagedType.LPStr)] string alvo, uint f1, uint f2, out IBolha codigo, out IBolha erro);
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IBolha { [PreserveSig] IntPtr Onde(); [PreserveSig] IntPtr Tamanho(); }
    static PixelShader pronto;
    static readonly DependencyProperty Entrada = RegisterPixelShaderSamplerProperty("Entrada", typeof(Tinte), 0), K = DependencyProperty.Register("K", typeof(Point4D), typeof(Tinte), new UIPropertyMetadata(new Point4D(1, 1, 1, 1), PixelShaderConstantCallback(0)));
    Tinte() { PixelShader = pronto; UpdateShaderValue(Entrada); UpdateShaderValue(K); }
    public static Tinte Novo()
    {
        if (pronto == null)
        {
            var b = Encoding.ASCII.GetBytes(CONTA); IBolha c, e; if (D3DCompile(b, (IntPtr)b.Length, null, IntPtr.Zero, IntPtr.Zero, "main", "ps_2_0", 0, 0, out c, out e) < 0) throw new Exception("cores");
            var r = new byte[(int)c.Tamanho()]; Marshal.Copy(c.Onde(), r, 0, r.Length); var p = new PixelShader(); p.SetStreamSource(new MemoryStream(r)); p.Freeze(); pronto = p;
        }
        return new Tinte();
    }
    public void Por(Imagem i) { SetValue(K, new Point4D(i.Curva, i.Forca, i.Vivas, 1)); } // Color cortaria o que passa de 1
}

// Le o video gravado imagem por imagem (Media Foundation, que ja vem no Windows)
class Leitor : IDisposable
{
    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFonte
    {
        void _1(); void Escolher(uint q, [MarshalAs(UnmanagedType.Bool)] bool sim); void _3(); void Tipo(uint q, out IAtributos t); void PorTipo(uint q, IntPtr r, IAtributos t); void Ir(ref Guid f, IntPtr v);
        void Ler(uint q, uint c, out uint qual, out uint flags, out long hora, out IAmostra a);
    }
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAtributos
    {
        void _1(); void _2(); void _3(); void _4(); void U32(ref Guid k, out uint v); void U64(ref Guid k, out ulong v); void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); [PreserveSig] int Bolha(ref Guid k, byte[] b, int n, IntPtr r); void _14(); void _15(); void _16(); void _17(); void _18(); void PorU32(ref Guid k, uint v); void _20(); void _21(); void PorGuid(ref Guid k, ref Guid v);
    }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAmostra
    {
        void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19(); void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29(); void _30();
        void f1(); void f2(); void f3(); void f4(); void f5(); void f6(); void f7(); void f8(); void Juntar(out IMemoria m);
    }
    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMemoria { void Prender(out IntPtr p, out int max, out int n); void Soltar(); }
    [DllImport("mfplat.dll")] static extern int MFStartup(int v, int f); [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IAtributos t);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr a, out IFonte f);
    static void Ok(int r) { if (r < 0) Marshal.ThrowExceptionForHR(r); }

    const uint VIDEO = 0xFFFFFFFC; IFonte f; public int L, A; int passo, linhas, ox, oy; byte[] bruto = new byte[0];
    public Leitor(string arq)
    {
        Ok(MFStartup(0x20070, 1)); Ok(MFCreateSourceReaderFromURL(arq, IntPtr.Zero, out f)); IAtributos t; Ok(MFCreateMediaType(out t));
        Guid maior = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), vid = new Guid("73646976-0000-0010-8000-00AA00389B71"), nv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");
        t.PorGuid(ref maior, ref vid); t.PorGuid(ref sub, ref nv12); f.PorTipo(VIDEO, IntPtr.Zero, t); Medidas();
    }
    void Medidas()
    {
        IAtributos t; f.Tipo(VIDEO, out t); Guid tam = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), vis = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4"), pas = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        ulong q; t.U64(ref tam, out q); L = passo = (int)(q >> 32); A = linhas = (int)(q & 0xFFFFFFFF); ox = oy = 0; try { uint p; t.U32(ref pas, out p); if ((int)p > 0) passo = (int)p; } catch (Exception) { }
        var b = new byte[16]; if (t.Bolha(ref vis, b, 16, IntPtr.Zero) >= 0) { ox = BitConverter.ToInt16(b, 2) & ~1; oy = BitConverter.ToInt16(b, 6) & ~1; int l = BitConverter.ToInt32(b, 8), a = BitConverter.ToInt32(b, 12); if (l > 0 && a > 0) { L = l & ~1; A = a & ~1; } }
    }
    // NV12 sem sobras, L x A. Falso = acabou
    public bool Proxima(ref byte[] nv, out double hora)
    {
        while (true)
        {
            uint q, fl; long h; IAmostra a; f.Ler(VIDEO, 0, out q, out fl, out h, out a); hora = h / 1e7; if ((fl & 0x20) != 0) Medidas(); if ((fl & 1) != 0) throw new Exception("video com defeito");
            if (a == null) { if ((fl & 2) != 0) return false; continue; }
            IMemoria m; a.Juntar(out m); IntPtr p; int max, n; m.Prender(out p, out max, out n); if (bruto.Length < n) bruto = new byte[n]; Marshal.Copy(p, bruto, 0, n); m.Soltar(); Marshal.ReleaseComObject(m); Marshal.ReleaseComObject(a);
            if (passo * linhas * 3 / 2 > n) linhas = n * 2 / 3 / passo; if (nv.Length != L * A * 3 / 2) nv = new byte[L * A * 3 / 2];
            for (int y = 0; y < A; y++) Buffer.BlockCopy(bruto, (y + oy) * passo + ox, nv, y * L, L); for (int y = 0; y < A / 2; y++) Buffer.BlockCopy(bruto, (linhas + y + oy / 2) * passo + ox, nv, (A + y) * L, L);
            return true;
        }
    }
    public void Dispose() { if (f != null) Marshal.ReleaseComObject(f); f = null; }
}

// Refaz o video com os ajustes da imagem
public static class Revelar
{
    public static void Fazer(string de, string para, Imagem i, double dura, Action<double> anda)
    {
        using (var l = new Leitor(de))
        {
            var filme = new Filme(para, 0, 24); byte[] x = new byte[0], y = null; double t; Conta c = null; int larg = 0, alt = 0, n = 0; double ultimo = 0;
            try
            {
                while (l.Proxima(ref x, out t))
                {
                    if (c == null || larg != l.L || alt != l.A) { if (c != null) throw new Exception("o video mudou de tamanho"); larg = l.L; alt = l.A; c = new Conta(i, larg, alt); y = new byte[c.L * c.A * 3 / 2]; }
                    c.Passar(x, y); Quadro q; while ((q = Quadro.Pegar(c.L, c.A)) == null) Thread.Sleep(3); Marshal.Copy(y, 0, q.Endereco, y.Length);
                    try { filme.Esperando(q, t); } finally { q.Largar(); } ultimo = t; if (anda != null && ++n % 15 == 0) anda(Math.Min(100, t / Math.Max(0.1, dura) * 100));
                }
            }
            catch (Exception) { filme.Terminar(ultimo); throw; }
            if (!filme.Terminar(Math.Max(ultimo + 0.034, dura - 0.034))) throw new Exception(filme.Erro);
        }
    }

    // Recorta, amplia, espelha e muda as cores de uma imagem NV12
    public class Conta
    {
        public readonly int L, A; readonly int l, a; readonly byte[] luz = new byte[256], cor = new byte[256]; readonly int[][] xi = new int[2][], xf = new int[2][], yi = new int[2][], yf = new int[2][]; readonly bool reto;
        public Conta(Imagem i, int larg, int alt)
        {
            l = larg; a = alt; i.Tamanho(l, a, out L, out A); var r = i.Recorte(l, a); reto = i.V[Imagem.ZOOM] == 100 && !i.Espelho && i.Formato == 0;
            for (int k = 0; k < 256; k++)
            {
                double y = Math.Max(0, Math.Min(1, (k - 16) / 219.0)), n = (Math.Pow(Math.Max(y, 0.0001), i.Curva) - 0.5) * i.Forca + 0.5; luz[k] = i.MudaCor ? (byte)Math.Round(16 + 219 * Math.Max(0, Math.Min(1, n))) : (byte)k;
                cor[k] = (byte)Math.Max(16, Math.Min(240, Math.Round(128 + (k - 128) * i.Vivas))); if (!i.MudaCor) cor[k] = (byte)k;
            }
            for (int p = 0; p < 2; p++) { int d = p + 1; Eixo(L / d, r.X / d, r.Width / d, l / d, i.Espelho, out xi[p], out xf[p]); Eixo(A / d, r.Y / d, r.Height / d, a / d, false, out yi[p], out yf[p]); }
        }
        static void Eixo(int n, double de, double tam, int lim, bool vira, out int[] onde, out int[] fr)
        {
            onde = new int[n]; fr = new int[n]; for (int k = 0; k < n; k++) { double s = de + ((vira ? n - 1 - k : k) + 0.5) * tam / n - 0.5; s = Math.Max(0, Math.Min(lim - 1.001, s)); onde[k] = (int)s; fr[k] = (int)((s - (int)s) * 256); }
        }
        static readonly ParallelOptions meio = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
        public void Passar(byte[] x, byte[] y)
        {
            if (reto) { Parallel.For(0, A * 3 / 2, meio, r => { var t = r < A ? luz : cor; for (int k = r * L, f = k + L; k < f; k++) y[k] = t[x[k]]; }); return; }
            Parallel.For(0, A, meio, r =>
            {
                int b = yi[0][r] * l, v = yf[0][r], o = r * L; var X = xi[0]; var F = xf[0];
                for (int k = 0; k < L; k++) { int q = b + X[k], f = F[k], c1 = x[q] * (256 - f) + x[q + 1] * f, c2 = x[q + l] * (256 - f) + x[q + l + 1] * f; y[o + k] = luz[c1 * (256 - v) + c2 * v + 32768 >> 16]; }
            });
            Parallel.For(0, A / 2, meio, r =>
            {
                int b = (a + yi[1][r]) * l, v = yf[1][r], o = (A + r) * L; var X = xi[1]; var F = xf[1];
                for (int k = 0; k < L / 2; k++) for (int z = 0; z < 2; z++) { int q = b + X[k] * 2 + z, f = F[k], c1 = x[q] * (256 - f) + x[q + 2] * f, c2 = x[q + l] * (256 - f) + x[q + l + 2] * f; y[o + k * 2 + z] = cor[c1 * (256 - v) + c2 * v + 32768 >> 16]; }
            });
        }
    }
}
