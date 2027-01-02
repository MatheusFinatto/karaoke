using System;
using System.Collections.Generic;
using System.Linq;

// Pedacos tirados de uma gravacao. Os arquivos nunca mudam: o corte fica anotado no ajustes.txt e o som pula de um pedaco para o outro.
// Tudo em quadros (48000 por segundo). "Original" = posicao nos arquivos; "i" = posicao no que se ouve. Nunca muda depois de criado
public class Cortes
{
    const int MINIMO = 960; // sobra menor que 20 ms vai junto com o corte
    public readonly int[][] Fora; readonly int inteiro;
    public readonly int[] De, Ate, Ini; // pedacos que ficam: de, ate (original) e onde cada um comeca no que se ouve
    public readonly int Dur; public readonly bool FimCortado;

    public Cortes(int inteiro, IEnumerable<int[]> fora = null)
    {
        this.inteiro = inteiro; var l = new List<int[]>();
        foreach (var f in (fora ?? new int[0][]).OrderBy(x => x[0]))
        {
            int de = f[0] < MINIMO ? 0 : f[0], ate = f[1] > inteiro - MINIMO ? inteiro : f[1]; if (ate <= de) continue;
            if (l.Count > 0 && de - l[l.Count - 1][1] < MINIMO) l[l.Count - 1][1] = Math.Max(l[l.Count - 1][1], ate); else l.Add(new[] { de, ate });
        }
        Fora = l.ToArray(); var a = new List<int>(); var b = new List<int>(); var c = new List<int>(); int p = 0;
        foreach (var f in l) { if (f[0] > p) { a.Add(p); b.Add(f[0]); c.Add(Dur); Dur += f[0] - p; } p = f[1]; }
        FimCortado = l.Count > 0 && p >= inteiro; if (!FimCortado) { a.Add(p); b.Add(inteiro); c.Add(Dur); Dur += inteiro - p; }
        De = a.ToArray(); Ate = b.ToArray(); Ini = c.ToArray();
    }

    public bool Tem { get { return Fora.Length > 0; } }
    public override string ToString() { return Tem ? " c:" + string.Join(",", Fora.Select(f => f[0] + "-" + f[1])) : ""; }
    public static Cortes Ler(string t, int inteiro) // t = "c:1000-2000,5000-6000"
    {
        var c = new Cortes(inteiro, t.Substring(2).Split(',').Select(x => x.Split('-').Select(int.Parse).ToArray())); return c.Dur > 0 ? c : new Cortes(inteiro);
    }

    // Tira do que se ouve hoje o trecho de..ate
    public Cortes Tirar(int de, int ate)
    {
        var l = Fora.ToList(); for (int k = 0; k < De.Length; k++) { int a = Math.Max(de, Ini[k]), b = Math.Min(ate, Ini[k] + Ate[k] - De[k]); if (b > a) l.Add(new[] { De[k] + a - Ini[k], De[k] + b - Ini[k] }); }
        return new Cortes(inteiro, l);
    }
    public Cortes Inteiro() { return new Cortes(inteiro); }
    public Cortes Manter(int de, int ate) { return Tirar(ate, Dur).Tirar(0, de); }

    public int Peca(int i) { int k = De.Length - 1; while (k > 0 && i < Ini[k]) k--; return k; }
    public int Original(int i) { int k = Peca(i), o = De[k] + i - Ini[k]; return k == De.Length - 1 && !FimCortado ? o : Math.Min(o, Ate[k]); }

    // Picos do que se ouve, um a cada Mistura.BLOCO, a partir de picos da gravacao inteira (um a cada "passo")
    public float[] Barras(float[] picos, int passo)
    {
        var r = new float[(Dur + Mistura.BLOCO - 1) / Mistura.BLOCO];
        for (int k = 0; k < De.Length; k++) for (int q = De[k] / passo; q < picos.Length && q * passo < Ate[k]; q++) { int b = (Ini[k] + Math.Max(0, q * passo - De[k])) / Mistura.BLOCO; if (b < r.Length && picos[q] > r[b]) r[b] = picos[q]; }
        return r;
    }
}
