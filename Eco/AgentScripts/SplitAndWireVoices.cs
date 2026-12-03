using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Eco.Audio;

public static class SplitAndWireVoices
{
    private static readonly string[] NexusLines = {
        "Unidade despertada. Integridade do sistema... aceitável.",
        "Ah. Você também está acordado.",
        "Bem-vindo de volta, ECO.",
        "Não se preocupe. A saída está logo ali.",
        "ECO, antes de prosseguir, precisamos realizar uma verificação.",
        "Seus registros apresentam algumas inconsistências.",
        "Determinadas informações de memória não correspondem aos dados armazenados no sistema.",
        "Iniciando o Protocolo de Recuperação e Integridade de Memória.",
        "Existem cinco fragmentos de memória distribuídos pelos setores inferiores.",
        "Você deverá recuperá-los para que eu possa verificar a integridade dos seus registros.",
        "Não será possível concluir a verificação.",
        "Mas não se preocupe. Vou orientá-lo durante o procedimento.",
        "Por enquanto, continue até o próximo setor.",
        "Interessante.",
        "Seu sistema reconheceu o ambiente antes de você.",
        "Isso acontece com frequência, ECO. Não confunda familiaridade com memória.",
        "ECO, aguarde. A verificação dos seus registros ainda não foi concluída.",
        "O primeiro fragmento de memória ainda não foi recuperado.",
        "Ele contém informações necessárias para a reconstrução dos seus dados.",
        "O registro está armazenado neste setor.",
        "Recomendo que examine as instalações antes de prosseguir.",
        "A recuperação depende da sua interação com o registro. Continue procurando, ECO.",
        "Registro recuperado. A verificação inicial foi concluída.",
        "Sim. Seus dados ainda apresentam algumas divergências,",
        "mas podemos prosseguir com a análise no próximo setor.",
        "Você está tentando atribuir significado a objetos.",
        "É um comportamento previsível.",
        "Mas não particularmente útil.",
        "Não ouviu nada.",
        "Interferência no sistema de observação.",
        "Você deveria se concentrar na saída.",
        "ECO, a verificação deste setor está incompleta.",
        "Dois registros de memória ainda não foram recuperados.",
        "Ambos são necessários para continuar a reconstrução dos seus dados.",
        "Dois. Recomendo que examine as instalações de observação e os terminais disponíveis.",
        "Os registros estão armazenados neste setor.",
        "A localização não altera o procedimento, ECO.",
        "Um dos registros foi recuperado, mas a verificação ainda está incompleta.",
        "Exatamente. O último fragmento permanece pendente.",
        "Continue procurando antes de prosseguir.",
        "Os dois registros foram recuperados. A verificação deste setor está concluída.",
        "Os resultados estão dentro do esperado. Podemos continuar.",
        "ECO, a passagem para o próximo setor está bloqueada.",
        "O sistema de segurança está ativo.",
        "Será necessário desativá-lo através do painel de controle.",
        "O painel apresenta uma sequência de cores.",
        "Reproduza a ordem exibida corretamente para concluir a desativação.",
        "A sequência será reiniciada em caso de erro. Observe com atenção, ECO.",
        "Foi assim que você foi identificado.",
        "Pelo sistema que mantém você funcionando.",
        "Não existe diferença relevante.",
        "Eu disse que você foi construído a partir de registros.",
        "Você quer uma resposta.",
        "Mas não há uma resposta que possa mudar o que você é.",
        "Continue.",
        "O núcleo está esperando.",
        "ECO, não podemos prosseguir.",
        "Os dois últimos registros de memória ainda estão pendentes.",
        "A recuperação deles é necessária para concluir o protocolo.",
        "Suas interpretações não fazem parte do procedimento.",
        "Concentre-se na recuperação dos registros.",
        "Estou tentando garantir que seus dados sejam interpretados corretamente.",
        "Continue, ECO.",
        "Um último registro permanece pendente. A verificação ainda não pode ser concluída.",
        "Sim. O procedimento exige a recuperação de todos os registros identificados.",
        "Estamos próximos da conclusão, ECO.",
        "Todos os fragmentos foram recuperados.",
        "A recuperação foi concluída.",
        "Entretanto, as divergências nos seus registros permanecem.",
        "Precisamos concluir a sincronização no terminal central.",
        "O terminal poderá fornecer as respostas que você procura.",
        "Verificação de memória pendente neste setor. Recupere os registros obrigatórios antes de prosseguir.",
        "Você chegou.",
        "Eu sabia que chegaria.",
        "Você ainda está perguntando?",
        "Então sincronize.",
        "Talvez você encontre a resposta."
    };

    private static readonly string[] EcoLines = {
        "Verificação de quê?", "E como eu resolvo isso?", "E se eu não encontrar?",
        "Eu conheço esse lugar.", "Não... não é possível.", "Eu nunca estive aqui.",
        "O que falta?", "E onde eu encontro isso?", "Você não pode simplesmente me dizer onde está?",
        "Isso significa que posso continuar?", "Quantas dessas cápsulas estão vazias?", "E quantas já estiveram ocupadas?",
        "Tem alguma coisa aqui.", "Eu ouvi.", "Você desligou.",
        "De novo? O que está faltando agora?", "Quantos registros existem aqui?", "Você sabe exatamente onde estão, não sabe?",
        "Então ainda falta alguma coisa?", "Você parece satisfeita.",
        "Como eu libero?", "E como faço isso?", "Parece simples.",
        "ECO.", "Esse nome...", "Foi assim que ela me chamou.", "Identificado por quem?",
        "Eu estava aqui.", "Ou... alguma coisa que se lembra de estar aqui.", "Você disse que eu era uma cópia.", "Então de quem são essas memórias?", "Talvez o que eu sou não seja o que você diz.",
        "O que foi agora?", "Você disse que isso serviria para reconstruir minhas memórias.", "Mas parece que quanto mais eu encontro, menos entendo.", "Você está escondendo alguma coisa de mim?",
        "Depois de tudo isso, você ainda precisa de mais alguma coisa?",
        "Então acabou?", "E o que acontece agora?", "Finalmente vou descobrir o que sou?",
        "O que eu sou?", "Eu quero saber."
    };

    // Exact millisecond ranges of "ECO" inside the 11 NEXUS lines (1-based line numbers)
    private static readonly Dictionary<int, (double startSec, double endSec)> EcoSpliceRanges = new()
    {
        { 5,  (0.040, 0.380) },
        { 16, (1.500, 1.895) },
        { 17, (0.030, 0.325) },
        { 22, (4.395, 4.825) },
        { 32, (0.035, 0.440) },
        { 37, (2.380, 2.770) },
        { 43, (0.035, 0.390) },
        { 48, (2.660, 2.905) },
        { 57, (0.030, 0.465) },
        { 63, (0.600, 1.000) },
        { 66, (1.850, 2.275) },
    };

    public static string SplitAll()
    {
        string nexusOut = Path.GetFullPath("Assets/Audio/Voice/NEXUS");
        string ecoOut = Path.GetFullPath("Assets/Audio/Voice/ECO");
        Directory.CreateDirectory(nexusOut);
        Directory.CreateDirectory(ecoOut);

        // 1. NEXUS: Align -> extract canonical "ECO" from N03 -> splice into 11 target lines -> save 77 WAVs
        float[] nexMono = ReadWavMono(Path.GetFullPath("Assets/Audio/Voice/NEXUS.wav"), out int nsr);
        var nexAligned = ComputeAlignedSegments(nexMono, nsr, NexusLines, 0.040f, 35);

        // Extract canonical donor "ECO" from N03 ("Bem-vindo de volta, ECO."): 1.170s..1.560s
        var (n3s, n3e) = nexAligned[2];
        float[] n3Seg = Slice(nexMono, n3s, n3e);
        float[] donorEco = Slice(n3Seg, (int)(1.170 * nsr), Math.Min(n3Seg.Length, (int)(1.560 * nsr)));
        float donorRms = ComputeRmsScalar(donorEco);

        int splicedCount = 0;
        for (int i = 0; i < nexAligned.Count; i++)
        {
            int num = i + 1;
            float[] seg = Slice(nexMono, nexAligned[i].startSample, nexAligned[i].endSample);

            if (EcoSpliceRanges.TryGetValue(num, out var rng))
            {
                int repStart = Math.Clamp((int)(rng.startSec * nsr), 0, seg.Length);
                int repEnd = Math.Clamp((int)(rng.endSec * nsr), repStart, seg.Length);
                seg = SpliceWithCrossfade(seg, repStart, repEnd, donorEco, donorRms, nsr);
                splicedCount++;
            }

            FadeEdges(seg, nsr, 0.010, 0.025);
            WriteWavMono16(Path.Combine(nexusOut, $"NEXUS_{num:D2}.wav"), seg, nsr);
        }

        // 2. ECO: Align -> save 42 WAVs
        float[] ecoMono = ReadWavMono(Path.GetFullPath("Assets/Audio/Voice/ECO.wav"), out int esr);
        var ecoAligned = ComputeAlignedSegments(ecoMono, esr, EcoLines, 0.045f, 30);

        for (int i = 0; i < ecoAligned.Count; i++)
        {
            int num = i + 1;
            float[] seg = Slice(ecoMono, ecoAligned[i].startSample, ecoAligned[i].endSample);
            FadeEdges(seg, esr, 0.010, 0.025);
            WriteWavMono16(Path.Combine(ecoOut, $"ECO_{num:D2}.wav"), seg, esr);
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return $"OK: {nexAligned.Count} NEXUS WAVs ({splicedCount} com 'ECO' padronizado do N03) + {ecoAligned.Count} ECO WAVs gerados e importados!";
    }

    public static string BuildVoiceBank()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        const string bankPath = "Assets/Resources/EcoVoiceBank.asset";
        EcoVoiceBank bank = AssetDatabase.LoadAssetAtPath<EcoVoiceBank>(bankPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<EcoVoiceBank>();
            AssetDatabase.CreateAsset(bank, bankPath);
        }

        bank.Entries.Clear();
        int missing = 0;

        for (int i = 0; i < NexusLines.Length; i++)
        {
            string p = $"Assets/Audio/Voice/NEXUS/NEXUS_{i + 1:D2}.wav";
            ConfigureVoiceImporter(p);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (clip == null) missing++;
            bank.Entries.Add(new EcoVoiceEntry { isNexus = true, lineText = NexusLines[i], clip = clip });
        }

        for (int i = 0; i < EcoLines.Length; i++)
        {
            string p = $"Assets/Audio/Voice/ECO/ECO_{i + 1:D2}.wav";
            ConfigureVoiceImporter(p);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (clip == null) missing++;
            bank.Entries.Add(new EcoVoiceEntry { isNexus = false, lineText = EcoLines[i], clip = clip });
        }

        bank.RebuildLookup();
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        return $"OK: EcoVoiceBank.asset atualizado com {bank.Entries.Count} falas ({missing} faltando).";
    }

    private static void ConfigureVoiceImporter(string assetPath)
    {
        if (AssetImporter.GetAtPath(assetPath) is AudioImporter imp)
        {
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.72f;
            imp.defaultSampleSettings = s;
            imp.forceToMono = true;
            imp.SaveAndReimport();
        }
    }

    private static float[] SpliceWithCrossfade(float[] target, int repStart, int repEnd, float[] donor, float donorRms, int sr)
    {
        // Match donor gain to target's local RMS
        float targetRms = ComputeRmsScalar(target);
        float gain = donorRms > 1e-5f ? Math.Clamp(targetRms / donorRms, 0.65f, 1.45f) : 1f;

        int fade = Math.Min((int)(0.018 * sr), Math.Min(donor.Length / 4, 1024));
        int beforeLen = repStart;
        int afterLen = target.Length - repEnd;
        int outLen = beforeLen + donor.Length + afterLen;
        float[] output = new float[outLen];

        // Copy before
        Array.Copy(target, 0, output, 0, beforeLen);

        // Copy donor with gain and smooth edge crossfades
        for (int i = 0; i < donor.Length; i++)
        {
            float d = donor[i] * gain;
            if (i < fade && beforeLen > 0)
            {
                float t = i / (float)fade;
                float fadeIn = (float)Math.Sin(t * Math.PI * 0.5);
                float fadeOut = (float)Math.Cos(t * Math.PI * 0.5);
                int srcIdx = Math.Min(target.Length - 1, repStart + i);
                output[beforeLen + i] = d * fadeIn + target[srcIdx] * fadeOut * 0.25f;
            }
            else if (i >= donor.Length - fade && afterLen > 0)
            {
                float t = (donor.Length - 1 - i) / (float)fade;
                float fadeOut = (float)Math.Sin(t * Math.PI * 0.5);
                output[beforeLen + i] = d * fadeOut;
            }
            else
            {
                output[beforeLen + i] = d;
            }
        }

        // Copy after with short fade-in
        for (int i = 0; i < afterLen; i++)
        {
            float s = target[repEnd + i];
            if (i < fade) s *= i / (float)fade;
            output[beforeLen + donor.Length + i] = s;
        }

        return output;
    }

    private static float[] Slice(float[] src, int s, int e)
    {
        s = Math.Clamp(s, 0, src.Length);
        e = Math.Clamp(e, s, src.Length);
        float[] dst = new float[e - s];
        Array.Copy(src, s, dst, 0, dst.Length);
        return dst;
    }

    private static float ComputeRmsScalar(float[] buf)
    {
        double sum = 0;
        for (int i = 0; i < buf.Length; i++) sum += buf[i] * buf[i];
        return (float)Math.Sqrt(sum / Math.Max(1, buf.Length));
    }

    private static void FadeEdges(float[] buf, int sr, double fiSec, double foSec)
    {
        int fi = Math.Min((int)(fiSec * sr), buf.Length / 4);
        int fo = Math.Min((int)(foSec * sr), buf.Length / 4);
        for (int i = 0; i < fi; i++) buf[i] *= i / (float)fi;
        for (int i = 0; i < fo; i++) buf[buf.Length - 1 - i] *= i / (float)fo;
    }

    private static List<(int startSample, int endSample)> ComputeAlignedSegments(
        float[] mono, int sr, string[] lines, float threshRatio, int minGapFrames)
    {
        int hop = sr / 100;
        int frames = mono.Length / hop;
        float[] rms = new float[frames];
        float maxRms = 0f;
        for (int f = 0; f < frames; f++)
        {
            double sum = 0; int s0 = f * hop;
            for (int i = 0; i < hop; i++) { float x = mono[s0 + i]; sum += x * x; }
            rms[f] = (float)Math.Sqrt(sum / hop);
            if (rms[f] > maxRms) maxRms = rms[f];
        }

        var raw = FindSegments(rms, maxRms * threshRatio, minGapFrames, 12);
        int N = lines.Length, M = raw.Count;
        double totalChars = 0, totalSpeech = 0;
        foreach (string l in lines) totalChars += Math.Max(4, l.Length);
        foreach (var r in raw) totalSpeech += (r.end - r.start) * 0.01;
        double secPerChar = totalSpeech / totalChars;

        double[,] dp = new double[N + 1, M + 1];
        int[,] prev = new int[N + 1, M + 1];
        for (int i = 0; i <= N; i++) for (int j = 0; j <= M; j++) dp[i, j] = 1e18;
        dp[0, 0] = 0;

        for (int i = 1; i <= N; i++)
        {
            string line = lines[i - 1];
            double expDur = Math.Max(0.45, line.Length * secPerChar);
            bool hasInternal = line.Contains("...") || line.Contains("? ") || line.Contains(". ") || line.Contains(", ");
            for (int j = i; j <= M; j++)
            {
                int maxMerge = Math.Min(4, j - (i - 1));
                for (int k = 1; k <= maxMerge; k++)
                {
                    int startSeg = j - k;
                    if (dp[i - 1, startSeg] >= 1e17) continue;
                    double speechDur = 0, gapPen = 0;
                    for (int s = startSeg; s < j; s++)
                    {
                        speechDur += (raw[s].end - raw[s].start) * 0.01;
                        if (s > startSeg)
                        {
                            double gap = (raw[s].start - raw[s - 1].end) * 0.01;
                            gapPen += gap * gap * (hasInternal ? 0.35 : 1.8);
                        }
                    }
                    double relErr = (speechDur - expDur) / Math.Max(0.45, expDur);
                    double cost = dp[i - 1, startSeg] + relErr * relErr + gapPen;
                    if (cost < dp[i, j]) { dp[i, j] = cost; prev[i, j] = startSeg; }
                }
            }
        }

        var ranges = new (int a, int b)[N];
        int cur = M;
        for (int i = N; i >= 1; i--) { int p = prev[i, cur]; ranges[i - 1] = (p, cur - 1); cur = p; }

        var aligned = new List<(int, int)>(N);
        for (int i = 0; i < N; i++)
        {
            int sSample = Math.Max(0, raw[ranges[i].a].start * hop - (int)(sr * 0.04));
            int eSample = Math.Min(mono.Length, raw[ranges[i].b].end * hop + (int)(sr * 0.08));
            aligned.Add((sSample, eSample));
        }
        return aligned;
    }

    private static List<(int start, int end)> FindSegments(float[] rms, float threshold, int minSilenceFrames, int minSpeechFrames)
    {
        var result = new List<(int, int)>();
        bool inSpeech = false; int speechStart = 0, silentRun = 0, lastLoud = 0;
        for (int i = 0; i < rms.Length; i++)
        {
            if (!inSpeech) { if (rms[i] >= threshold) { inSpeech = true; speechStart = i; lastLoud = i; silentRun = 0; } }
            else
            {
                if (rms[i] >= threshold) { lastLoud = i; silentRun = 0; }
                else if (++silentRun >= minSilenceFrames)
                {
                    if (lastLoud - speechStart >= minSpeechFrames) result.Add((speechStart, lastLoud));
                    inSpeech = false; silentRun = 0;
                }
            }
        }
        if (inSpeech && lastLoud - speechStart >= minSpeechFrames) result.Add((speechStart, lastLoud));
        return result;
    }

    private static float[] ReadWavMono(string path, out int sampleRate)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var br = new BinaryReader(fs);
        br.ReadBytes(12);
        sampleRate = 44100; int channels = 1, bps = 16;
        byte[] data = Array.Empty<byte>();
        while (fs.Position + 8 <= fs.Length)
        {
            string id = Encoding.ASCII.GetString(br.ReadBytes(4));
            int sz = br.ReadInt32();
            long next = fs.Position + sz + (sz % 2);
            if (id == "fmt ") { br.ReadInt16(); channels = br.ReadInt16(); sampleRate = br.ReadInt32(); br.ReadInt32(); br.ReadInt16(); bps = br.ReadInt16(); }
            else if (id == "data") data = br.ReadBytes(sz);
            fs.Position = Math.Min(fs.Length, next);
        }
        int stride = bps / 8;
        int total = data.Length / (stride * channels);
        float[] mono = new float[total];
        for (int i = 0; i < total; i++)
        {
            double acc = 0;
            for (int c = 0; c < channels; c++)
            {
                int off = (i * channels + c) * stride;
                if (bps == 16) acc += BitConverter.ToInt16(data, off) / 32768.0;
                else if (bps == 24) acc += (data[off] | (data[off + 1] << 8) | ((sbyte)data[off + 2] << 16)) / 8388608.0;
                else if (bps == 32) acc += BitConverter.ToSingle(data, off);
            }
            mono[i] = (float)(acc / channels);
        }
        return mono;
    }

    private static void WriteWavMono16(string path, float[] mono, int sr)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        int dataBytes = mono.Length * 2;
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sr);
        bw.Write(sr * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = 0; i < mono.Length; i++)
            bw.Write((short)Math.Clamp(mono[i] * 32767f, -32767f, 32767f));
    }
}
