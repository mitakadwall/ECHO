using System;
using System.IO;
using Eco.Audio;

namespace Eco.Editor.Audio
{
    /// <summary>
    /// Deterministic 44.1 kHz 16-bit PCM WAV synthesizer used by EcoAudioSceneSetup
    /// to generate the 45 user-selected audio assets directly inside Assets/Audio/.
    /// </summary>
    public static class EcoAudioDspSynth
    {
        public const int SampleRate = 44100;
        private const double TwoPi = Math.PI * 2.0;

        public static void GenerateChosenWav(EcoSoundId id, int variant, string outputPath)
        {
            var rng = new Random(HashKey(id.ToString(), variant));
            float[] buf = Synthesize(id, variant, rng);
            NormalizePeak(buf, 0.85f);
            WriteWav(outputPath, buf);
        }

        private static int HashKey(string s, int v)
        {
            unchecked
            {
                int h = (int)2166136261 ^ v;
                for (int i = 0; i < s.Length; i++)
                {
                    h ^= s[i];
                    h *= 16777619;
                }
                return h;
            }
        }

        private static float[] Alloc(double seconds) => new float[(int)(SampleRate * seconds)];
        private static float Sine(double ph) => (float)Math.Sin(ph * TwoPi);
        private static float Tri(double ph) { double p = ph - Math.Floor(ph); return (float)(4.0 * Math.Abs(p - 0.5) - 1.0); }
        private static float Saw(double ph) { double p = ph - Math.Floor(ph); return (float)(2.0 * p - 1.0); }
        private static float Sqr(double ph) { double p = ph - Math.Floor(ph); return p < 0.5 ? 1f : -1f; }
        private static float White(Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
        private static double MidiHz(double m) => 440.0 * Math.Pow(2.0, (m - 69.0) / 12.0);
        private static float SoftClip(float x, float d = 1f) => (float)Math.Tanh(x * d);

        private static float EnvAD(double t, double att, double dec)
        {
            if (t < 0) return 0f;
            if (t < att) return att > 1e-6 ? (float)(t / att) : 1f;
            return (float)Math.Exp(-(t - att) / Math.Max(1e-5, dec));
        }

        private static float EnvTrap(double t, double dur, double fi, double fo)
        {
            if (t < 0 || t > dur) return 0f;
            float a = fi > 1e-6 && t < fi ? (float)(t / fi) : 1f;
            float b = fo > 1e-6 && t > dur - fo ? (float)((dur - t) / fo) : 1f;
            return Math.Clamp(Math.Min(a, b), 0f, 1f);
        }

        private static void Biquad(float[] buf, double b0, double b1, double b2, double a1, double a2)
        {
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < buf.Length; i++)
            {
                double x0 = buf[i];
                double y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x0; y2 = y1; y1 = y0;
                buf[i] = (float)y0;
            }
        }

        private static void LowPass(float[] buf, float hz, float q = 0.707f)
        {
            double w0 = TwoPi * Math.Clamp(hz, 20f, SampleRate * 0.45f) / SampleRate;
            double c = Math.Cos(w0), al = Math.Sin(w0) / (2.0 * Math.Max(0.1, q));
            double b0 = (1 - c) * 0.5, b1 = 1 - c, b2 = b0, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
            Biquad(buf, b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);
        }

        private static void HighPass(float[] buf, float hz, float q = 0.707f)
        {
            double w0 = TwoPi * Math.Clamp(hz, 20f, SampleRate * 0.45f) / SampleRate;
            double c = Math.Cos(w0), al = Math.Sin(w0) / (2.0 * Math.Max(0.1, q));
            double b0 = (1 + c) * 0.5, b1 = -(1 + c), b2 = b0, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
            Biquad(buf, b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);
        }

        private static void BandPass(float[] buf, float hz, float q = 1.5f)
        {
            double w0 = TwoPi * Math.Clamp(hz, 20f, SampleRate * 0.45f) / SampleRate;
            double c = Math.Cos(w0), al = Math.Sin(w0) / (2.0 * Math.Max(0.1, q));
            double b0 = al, b1 = 0, b2 = -al, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
            Biquad(buf, b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);
        }

        private static void Reverb(float[] buf, float mix = 0.25f, float fb = 0.65f)
        {
            int[] delays = { 1116, 1188, 1277, 1356 };
            float[] wet = new float[buf.Length];
            foreach (int d in delays)
            {
                float[] line = new float[d];
                int idx = 0; float lp = 0f;
                for (int i = 0; i < buf.Length; i++)
                {
                    float del = line[idx];
                    lp = lp * 0.35f + del * 0.65f;
                    line[idx] = buf[i] + lp * fb;
                    wet[i] += del * 0.25f;
                    if (++idx >= d) idx = 0;
                }
            }
            for (int i = 0; i < buf.Length; i++) buf[i] = buf[i] * (1f - mix) + wet[i] * mix;
        }

        private static void ModalRing(float[] buf, double startSec, double durSec, double[] freqs, double[] decs, float amp, Random rng)
        {
            int start = Math.Clamp((int)(startSec * SampleRate), 0, buf.Length);
            int len = Math.Min(buf.Length - start, (int)(durSec * SampleRate));
            double[] phs = new double[freqs.Length];
            for (int m = 0; m < freqs.Length; m++) phs[m] = rng.NextDouble();
            for (int i = 0; i < len; i++)
            {
                double t = i / (double)SampleRate, s = 0;
                for (int m = 0; m < freqs.Length; m++)
                    s += Math.Sin((freqs[m] * t + phs[m]) * TwoPi) * Math.Exp(-t / decs[m]) / (1.0 + m * 0.35);
                buf[start + i] += (float)(s * amp / freqs.Length);
            }
        }

        private static void SeamlessLoop(float[] buf, double fadeSec = 0.12)
        {
            int fade = Math.Min((int)(fadeSec * SampleRate), buf.Length / 4);
            if (fade <= 1) return;
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                float gi = (float)Math.Sin(t * Math.PI * 0.5), go = (float)Math.Cos(t * Math.PI * 0.5);
                int ti = buf.Length - fade + i;
                buf[i] = buf[i] * gi + buf[ti] * go;
            }
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                int ti = buf.Length - fade + i;
                buf[ti] = buf[ti] * (1f - t) + buf[i] * t;
            }
        }

        private static void FadeEdges(float[] buf, double fiSec = 0.004, double foSec = 0.015)
        {
            int fi = Math.Min((int)(fiSec * SampleRate), buf.Length / 3);
            int fo = Math.Min((int)(foSec * SampleRate), buf.Length / 3);
            for (int i = 0; i < fi; i++) buf[i] *= i / (float)fi;
            for (int i = 0; i < fo; i++) buf[buf.Length - 1 - i] *= i / (float)fo;
        }

        private static void NormalizePeak(float[] buf, float target)
        {
            double mean = 0;
            for (int i = 0; i < buf.Length; i++) mean += buf[i];
            mean /= Math.Max(1, buf.Length);
            float peak = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                buf[i] -= (float)mean;
                float a = Math.Abs(buf[i]);
                if (a > peak) peak = a;
            }
            if (peak > 1e-6f)
            {
                float sc = target / peak;
                for (int i = 0; i < buf.Length; i++) buf[i] = Math.Clamp(buf[i] * sc, -0.96f, 0.96f);
            }
        }

        private static void WriteWav(string path, float[] mono)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);
            int dataBytes = mono.Length * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < mono.Length; i++)
                bw.Write((short)Math.Clamp(mono[i] * 32767f, -32767f, 32767f));
        }

        private static float[] Synthesize(EcoSoundId id, int v, Random rng)
        {
            float[] buf;
            double ph = 0;
            switch (id)
            {
                case EcoSoundId.PlayerFootstepConcrete:
                    buf = Alloc(0.24);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = Sine((v == 0 ? 115 : (v == 1 ? 150 : 78)) * t * Math.Exp(-t * 10)) * EnvAD(t, 0.002, 0.045) * 0.8f + White(rng) * EnvAD(t, 0.004, 0.055) * (v == 1 ? 0.45f : 0.72f); }
                    LowPass(buf, v == 0 ? 950f : (v == 1 ? 1600f : 550f), 1.1f);
                    if (v == 2) Reverb(buf, 0.2f, 0.5f);
                    FadeEdges(buf); return buf;

                case EcoSoundId.PlayerFootstepMetal:
                    buf = Alloc(0.32);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = (Sine(130 * t) * 0.6f + White(rng) * 0.5f) * EnvAD(t, 0.001, 0.03); }
                    ModalRing(buf, 0, 0.28, v == 0 ? new[] { 420.0, 890, 1480, 2310 } : (v == 1 ? new[] { 620.0, 1240, 1980, 3100 } : new[] { 260.0, 510, 890, 1340 }), new[] { 0.11, 0.08, 0.06, 0.04 }, 0.9f, rng);
                    Reverb(buf, 0.22f, 0.55f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerJumpDouble:
                    buf = Alloc(0.34);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (v == 0 ? 160 + 480 * Math.Pow(t / 0.34, 0.7) : (v == 1 ? 260 + 780 * Math.Pow(t / 0.34, 0.6) : 110 + 300 * Math.Pow(t / 0.34, 0.8))) / SampleRate; buf[i] = (v == 1 ? Sine(ph) : Sine(ph) * 0.6f + Tri(ph * 1.5) * 0.4f) * EnvAD(t, 0.01, 0.12) + White(rng) * EnvAD(t, 0.015, 0.09) * 0.45f; }
                    BandPass(buf, v == 1 ? 1100f : 700f, 0.8f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerLand:
                    buf = Alloc(0.32);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = SoftClip(Sine((v == 0 ? 95 : (v == 1 ? 125 : 62)) * t * Math.Exp(-t * 8)) * EnvAD(t, 0.002, 0.08) * 1.2f + White(rng) * EnvAD(t, 0.003, 0.065) * 0.6f, v == 2 ? 1.8f : 1.2f); }
                    if (v == 0) ModalRing(buf, 0.005, 0.22, new[] { 340.0, 720 }, new[] { 0.07, 0.04 }, 0.5f, rng);
                    LowPass(buf, v == 1 ? 1400f : 800f, 0.9f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerDash:
                    buf = Alloc(0.30);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (v == 0 ? 480 * Math.Exp(-t * 6) + 90 : (v == 1 ? 820 * Math.Exp(-t * 8) + 220 : 260 * Math.Exp(-t * 5) + 55)) / SampleRate; buf[i] = White(rng) * EnvAD(t, 0.015, 0.095) * 0.75f + (v == 1 ? Sine(ph) : Saw(ph) * 0.4f + Sine(ph) * 0.6f) * EnvAD(t, 0.008, 0.085) * 0.65f; }
                    BandPass(buf, v == 0 ? 1100f : (v == 1 ? 1800f : 650f), 0.7f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerWallrunLoop:
                    buf = Alloc(1.20);
                    for (int s = 0; s < 6; s++) { double st = s * 0.20; int start = (int)(st * SampleRate); for (int i = 0; i < (int)(0.14 * SampleRate) && start + i < buf.Length; i++) { double t = i / (double)SampleRate; buf[start + i] += (Sine((v == 2 ? 95 : 140) * t) * 0.5f + White(rng) * 0.6f) * EnvAD(t, 0.002, 0.035); } }
                    for (int i = 0; i < buf.Length; i++) buf[i] += White(rng) * 0.12f;
                    BandPass(buf, v == 1 ? 1500f : 900f, 0.8f); SeamlessLoop(buf, 0.08); return buf;

                case EcoSoundId.GrabhookFireLatch:
                    buf = Alloc(0.55);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; if (t < 0.22) { ph += (v == 1 ? 900 * Math.Exp(-t * 9) + 280 : 520 * Math.Exp(-t * 7) + 120) / SampleRate; buf[i] += (Saw(ph) * 0.4f + White(rng) * 0.7f) * EnvAD(t, 0.004, 0.07); } if (t >= 0.20) { double tl = t - 0.20; buf[i] += (Sine(180 * tl) * 0.7f + White(rng) * 0.6f) * EnvAD(tl, 0.001, 0.035); } }
                    ModalRing(buf, 0.20, 0.32, new[] { 780.0, 1520, 2640 }, new[] { 0.14, 0.09, 0.06 }, 1.1f, rng); FadeEdges(buf); return buf;

                case EcoSoundId.GrabhookPullLoop:
                    buf = Alloc(1.0);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (180 + 25 * Math.Sin(t * TwoPi * 6)) / SampleRate; float r = (float)Math.Pow(Math.Max(0, Math.Sin(t * TwoPi * 20)), 6) * 0.5f; buf[i] = SoftClip(Saw(ph) * 0.225f + r + White(rng) * 0.28f, 1.3f); }
                    BandPass(buf, 1000f, 0.9f); SeamlessLoop(buf, 0.08); return buf;

                case EcoSoundId.MeleeSwing:
                    buf = Alloc(0.32);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; double env = Math.Sin(Math.Clamp(t / 0.28, 0, 1) * Math.PI); ph += (320 * Math.Exp(-t * 4) + 110) / SampleRate; buf[i] = (White(rng) * 0.8f + Sine(ph) * 0.35f) * (float)Math.Pow(env, 1.4); }
                    BandPass(buf, 750f, 1.1f); FadeEdges(buf); return buf;

                case EcoSoundId.MeleeHitMetal:
                    buf = Alloc(0.45);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = SoftClip(Sine(95 * t * Math.Exp(-t * 14)) * EnvAD(t, 0.001, 0.05) + White(rng) * EnvAD(t, 0.001, 0.04) * 0.8f, 1.6f); }
                    ModalRing(buf, 0, 0.42, new[] { 310.0, 670, 1290, 2100 }, new[] { 0.20, 0.14, 0.09, 0.06 }, 1.25f, rng); Reverb(buf, 0.22f, 0.55f); FadeEdges(buf); return buf;

                case EcoSoundId.ImpactStrike:
                    buf = Alloc(0.65);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (220 * Math.Exp(-t * 7) + 38) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.002, 0.22) * 1.4f + White(rng) * EnvAD(t, 0.002, 0.14) * 0.9f, 2.4f); }
                    ModalRing(buf, 0, 0.58, new[] { 190.0, 460, 940 }, new[] { 0.25, 0.16, 0.10 }, 1.0f, rng); Reverb(buf, 0.30f, 0.68f); FadeEdges(buf); return buf;

                case EcoSoundId.ShieldRaiseBlock:
                    buf = Alloc(0.48);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = Sine(160 * t * Math.Exp(-t * 10)) * EnvAD(t, 0.001, 0.06) + White(rng) * EnvAD(t, 0.002, 0.07) * 0.7f; }
                    ModalRing(buf, 0, 0.44, new[] { 380.0, 790, 1490, 2350 }, new[] { 0.22, 0.15, 0.10, 0.07 }, 1.3f, rng); Reverb(buf, 0.25f, 0.6f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerDamageHit:
                    buf = Alloc(0.42);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (180 * Math.Exp(-t * 8) + 45) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.002, 0.12) * 1.3f + (Sqr(t * 190) * 0.35f + White(rng) * 0.75f) * EnvAD(t, 0.003, 0.10), 2.0f); }
                    LowPass(buf, 2600f, 1.0f); FadeEdges(buf); return buf;

                case EcoSoundId.PlayerLowHpDeath:
                    buf = Alloc(1.35);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; if (t < 0.45) { double lt = t % 0.22; buf[i] = Sine(340 * lt) * EnvAD(lt, 0.005, 0.06) * 0.7f; } else { double dt = t - 0.45; ph += (190 * Math.Exp(-dt * 2.8) + 28) / SampleRate; buf[i] = SoftClip((Sine(ph) * 0.7f + Saw(ph * 0.5) * 0.3f) * EnvTrap(dt, 0.88, 0.02, 0.35) + White(rng) * EnvAD(dt, 0.01, 0.28) * 0.35f, 1.5f); } }
                    Reverb(buf, 0.32f, 0.72f); FadeEdges(buf); return buf;

                case EcoSoundId.EnemyAlertAlarm:
                    buf = Alloc(0.75);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; float pulse = (t % 0.24) < 0.14 ? 1f : 0f; ph += ((t % 0.24 < 0.07) ? 680.0 : 920.0) / SampleRate; buf[i] = SoftClip((Sqr(ph) * 0.5f + Saw(ph) * 0.5f) * pulse * EnvTrap(t, 0.72, 0.01, 0.12), 1.4f); }
                    BandPass(buf, 1400f, 1.2f); Reverb(buf, 0.28f, 0.65f); FadeEdges(buf); return buf;

                case EcoSoundId.WatcherPulseShot:
                    buf = Alloc(0.32);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (1800 * Math.Exp(-t * 26) + 240) / SampleRate; buf[i] = SoftClip((Sine(ph) * 0.8f + Tri(ph * 2) * 0.2f) * EnvAD(t, 0.002, 0.085) + White(rng) * EnvAD(t, 0.001, 0.025) * 0.7f, 1.7f); }
                    Reverb(buf, 0.18f, 0.5f); FadeEdges(buf); return buf;

                case EcoSoundId.PulseProjectileImpact:
                    buf = Alloc(0.28);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (500 * Math.Exp(-t * 18) + 90) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.001, 0.055), 1.5f); }
                    ModalRing(buf, 0, 0.22, new[] { 920.0, 1840 }, new[] { 0.06, 0.04 }, 0.5f, rng); FadeEdges(buf); return buf;

                case EcoSoundId.StrikerBladeCharge:
                    buf = Alloc(0.85);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate, u = t / 0.85; ph += (180 + 740 * u * u) / SampleRate; buf[i] = SoftClip(((Saw(ph) * 0.55f + Sine(ph * 2) * 0.45f) * (float)Math.Pow(u, 0.8) + White(rng) * (float)u * 0.35f) * EnvTrap(t, 0.85, 0.04, 0.06), 1.6f); }
                    BandPass(buf, 1500f, 0.9f); FadeEdges(buf); return buf;

                case EcoSoundId.StrikerHeavySlash:
                    buf = Alloc(0.55);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (360 * Math.Exp(-t * 7) + 55) / SampleRate; buf[i] = SoftClip((White(rng) * 0.85f + Saw(ph) * 0.55f) * EnvAD(t, 0.015, 0.14), 1.8f); }
                    ModalRing(buf, 0.02, 0.42, new[] { 720.0, 1650, 2890 }, new[] { 0.16, 0.10, 0.06 }, 0.85f, rng); Reverb(buf, 0.25f, 0.58f); FadeEdges(buf); return buf;

                case EcoSoundId.EnemyStaggerDeath:
                    buf = Alloc(1.05);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (340 * Math.Exp(-t * 2.5) + 38) / SampleRate; float sp = (rng.NextDouble() < 0.04 ? White(rng) * 1.4f : White(rng) * 0.3f) * EnvAD(t, 0.005, 0.42); buf[i] = SoftClip((Saw(ph) * 0.5f + Sqr(ph * 0.5) * 0.4f) * EnvAD(t, 0.01, 0.55) + sp, 1.9f); }
                    ModalRing(buf, 0.35, 0.65, new[] { 220.0, 510, 890 }, new[] { 0.22, 0.14, 0.09 }, 0.9f, rng); Reverb(buf, 0.30f, 0.65f); FadeEdges(buf); return buf;

                case EcoSoundId.BossFootstepHeavy:
                    buf = Alloc(0.55);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (105 * Math.Exp(-t * 10) + 32) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.003, 0.16) * 1.5f + White(rng) * EnvAD(t, 0.002, 0.09) * 0.7f, 1.8f); }
                    ModalRing(buf, 0, 0.45, new[] { 190.0, 410, 820 }, new[] { 0.18, 0.12, 0.07 }, 0.85f, rng); LowPass(buf, 950f, 0.9f); Reverb(buf, 0.32f, 0.68f); FadeEdges(buf); return buf;

                case EcoSoundId.BossPistonSteamLoop:
                    buf = Alloc(1.80);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; double puff = 0.45 + 0.55 * Math.Pow(0.5 + 0.5 * Math.Sin(t * TwoPi * 1.6667), 2); buf[i] = White(rng) * (float)puff * 0.7f + Sine(58 * t) * 0.15f; }
                    BandPass(buf, 2200f, 0.7f); SeamlessLoop(buf, 0.12); return buf;

                case EcoSoundId.BossSlamPrepareHit:
                    buf = Alloc(1.25);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (150 * Math.Exp(-t * 5.5) + 28) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.003, 0.45) * 1.6f + White(rng) * EnvAD(t, 0.004, 0.36) * 0.95f + Sine(85 * t * Math.Exp(-t * 2.2)) * EnvAD(t, 0.03, 0.55) * 0.5f, 1.9f); }
                    ModalRing(buf, 0, 0.95, new[] { 140.0, 310, 640, 1180 }, new[] { 0.40, 0.28, 0.18, 0.11 }, 1.0f, rng); Reverb(buf, 0.38f, 0.76f); FadeEdges(buf); return buf;

                case EcoSoundId.BossChargeColumnCrash:
                    buf = Alloc(1.30);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (140 * Math.Exp(-t * 4) + 32) / SampleRate; buf[i] = SoftClip(Sine(ph) * EnvAD(t, 0.002, 0.38) * 1.4f + White(rng) * EnvAD(t, 0.005, 0.55) * (0.7f + 0.3f * (float)Math.Sin(t * 95)), 2.0f); }
                    for (int k = 0; k < 7; k++) ModalRing(buf, 0.08 + k * 0.13, 0.25, new[] { 180.0 + k * 55, 420.0 + k * 80 }, new[] { 0.09, 0.05 }, 0.55f, rng);
                    LowPass(buf, 1600f, 0.8f); Reverb(buf, 0.35f, 0.72f); FadeEdges(buf); return buf;

                case EcoSoundId.BossPhase2Overheat:
                    buf = Alloc(1.60);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate, u = t / 1.60; ph += (75 + 280 * u) / SampleRate; buf[i] = SoftClip((Saw(ph) * 0.6f + Sqr(ph * 0.5) * 0.4f) * EnvTrap(t, 1.55, 0.08, 0.35) + White(rng) * EnvAD(t, 0.02, 0.65) * 0.85f, 2.1f); }
                    BandPass(buf, 650f, 0.7f); Reverb(buf, 0.35f, 0.74f); FadeEdges(buf); return buf;

                case EcoSoundId.BossDeathShutdown:
                    buf = Alloc(2.00);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (210 * Math.Exp(-t * 1.45) + 22) / SampleRate; buf[i] = SoftClip((Saw(ph) * 0.55f + Sine(ph * 0.5) * 0.55f) * EnvTrap(t, 1.95, 0.02, 0.65) + White(rng) * EnvAD(t, 0.05, 0.75) * 0.45f, 1.7f); }
                    ModalRing(buf, 1.15, 0.80, new[] { 85.0, 190, 420 }, new[] { 0.35, 0.22, 0.12 }, 1.2f, rng); Reverb(buf, 0.40f, 0.78f); FadeEdges(buf); return buf;

                case EcoSoundId.PickupEquipment:
                    buf = Alloc(0.45);
                    ModalRing(buf, 0, 0.25, new[] { 290.0, 620, 1180 }, new[] { 0.11, 0.08, 0.05 }, 0.9f, rng);
                    ModalRing(buf, 0.11, 0.30, new[] { 362.5, 775 }, new[] { 0.14, 0.09 }, 1.0f, rng);
                    Reverb(buf, 0.18f, 0.5f); FadeEdges(buf); return buf;

                case EcoSoundId.EnergyCellAbsorb:
                    buf = Alloc(0.95);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate, u = t / 0.95; ph += (165 + 330 * u) / SampleRate; buf[i] = (Sine(ph) * 0.55f + Sine(ph * 1.5) * 0.3f + Tri(ph * 2) * 0.2f) * EnvTrap(t, 0.92, 0.04, 0.30); }
                    Reverb(buf, 0.35f, 0.72f); FadeEdges(buf); return buf;

                case EcoSoundId.FragileGrateBreak:
                    buf = Alloc(0.90);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = (Sine(110 * t * Math.Exp(-t * 8)) + White(rng) * 0.9f) * EnvAD(t, 0.002, 0.18); }
                    for (int k = 0; k < 5; k++) ModalRing(buf, k * 0.07, 0.45, new[] { 520 * 0.72 + k * 90, 1280 * 0.72 + k * 140, 2450 * 0.72 }, new[] { 0.22, 0.14, 0.08 }, 0.75f, rng);
                    Reverb(buf, 0.32f, 0.68f); FadeEdges(buf); return buf;

                case EcoSoundId.FragileGrateLocked:
                    buf = Alloc(0.45);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = SoftClip((Sine(120 * t) * 0.7f + White(rng) * 0.4f) * EnvAD(t, 0.002, 0.06) + (t > 0.08 ? Sqr(125 * t) * EnvTrap(t - 0.08, 0.28, 0.01, 0.08) * 0.4f : 0f), 1.4f); }
                    LowPass(buf, 950f, 1.0f); FadeEdges(buf); return buf;

                case EcoSoundId.PuzzleToneNotes:
                    // Single crisp Option A note (G4 = 392 Hz) pitched per color in gameplay!
                    buf = Alloc(0.42);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = (Sine(392.0 * t) * 0.6f + Tri(784.0 * t) * 0.3f) * EnvAD(t, 0.008, 0.15); }
                    Reverb(buf, 0.28f, 0.62f); FadeEdges(buf); return buf;

                case EcoSoundId.PuzzleLeverPull:
                    buf = Alloc(0.45);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = White(rng) * EnvTrap(t, 0.22, 0.02, 0.06) * 0.45f + (t > 0.18 ? (Sine(160 * (t - 0.18)) + White(rng) * 0.7f) * EnvAD(t - 0.18, 0.001, 0.035) : 0f); }
                    ModalRing(buf, 0.18, 0.25, new[] { 280.0, 610 }, new[] { 0.10, 0.06 }, 1.0f, rng); FadeEdges(buf); return buf;

                case EcoSoundId.PuzzleErrorSolved:
                    buf = Alloc(1.25);
                    double[] ch = { 220.0, 293.66, 440.0 };
                    for (int c = 0; c < ch.Length; c++) { int st = (int)(c * 0.11 * SampleRate); for (int i = 0; st + i < buf.Length; i++) { double t = i / (double)SampleRate; buf[st + i] += (Sine(ch[c] * t) * 0.75f + Tri(ch[c] * 2 * t) * 0.25f) * EnvAD(t, 0.012, 0.42) * 0.4f; } }
                    Reverb(buf, 0.38f, 0.75f); FadeEdges(buf); return buf;

                case EcoSoundId.TerminalSparksZap:
                    buf = Alloc(0.35);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; float b = (t < 0.08 || (t > 0.14 && t < 0.21)) ? 1f : 0f; buf[i] = SoftClip(((rng.NextDouble() < 0.25 ? White(rng) * 1.4f : White(rng) * 0.3f) + Sqr(650 * t) * 0.35f) * b * EnvAD(t, 0.001, 0.16), 1.8f); }
                    HighPass(buf, 900f, 0.8f); FadeEdges(buf); return buf;

                case EcoSoundId.TerminalOpenSync:
                    buf = Alloc(0.95);
                    double[] tf = { 261.63, 329.63, 392.0 };
                    for (int k = 0; k < tf.Length; k++) { int st = (int)(k * 0.14 * SampleRate); for (int i = 0; st + i < buf.Length; i++) { double t = i / (double)SampleRate; buf[st + i] += (Sine(tf[k] * t) * 0.7f + Sqr(tf[k] * 0.5 * t) * 0.08f) * EnvAD(t, 0.006, 0.26) * 0.45f; } }
                    Reverb(buf, 0.28f, 0.65f); FadeEdges(buf); return buf;

                case EcoSoundId.MemoryFragmentHum:
                    buf = Alloc(2.40);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; float lfo = (float)(0.7 + 0.3 * Math.Sin(t * TwoPi * 0.8333)); buf[i] = (Sine(196 * t) * 0.45f + Sine(294 * t) * 0.28f + Sine(392.78 * t) * 0.20f + Sine(588 * t) * 0.08f) * lfo; }
                    Reverb(buf, 0.45f, 0.78f); SeamlessLoop(buf, 0.18); return buf;

                case EcoSoundId.DoorHydraulicSlide:
                    buf = Alloc(1.35);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; float lc = (t >= 0.03 && t < 0.12) ? Sine(740 * (t - 0.03)) * EnvAD(t - 0.03, 0.002, 0.03) * 0.8f : 0f; ph += (95 + 40 * Math.Sin(t * 3)) / SampleRate; buf[i] = SoftClip(lc + (Saw(ph) * 0.35f + Sine(ph) * 0.45f + White(rng) * 0.55f) * EnvTrap(t - 0.12, 1.15, 0.10, 0.18) * 0.8f, 1.4f); }
                    LowPass(buf, 1100f, 0.9f); Reverb(buf, 0.28f, 0.64f); FadeEdges(buf); return buf;

                case EcoSoundId.CutsceneIntroBoot:
                    buf = Alloc(1.40);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate, u = t / 1.40; ph += (120 + 380 * Math.Pow(u, 1.5)) / SampleRate; buf[i] = SoftClip((Sine(ph) * 0.65f + Tri(ph * 2) * 0.25f) * EnvTrap(t, 1.35, 0.15, 0.30) + (t < 0.45 && rng.NextDouble() < 0.08 ? White(rng) * 0.8f : 0f), 1.3f); }
                    Reverb(buf, 0.36f, 0.72f); FadeEdges(buf); return buf;

                case EcoSoundId.EndgameSyncErrorBlackout:
                    buf = Alloc(2.20);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; if (t < 1.10) { double u = t / 1.10; ph += (140 + 480 * u * u) / SampleRate; buf[i] = SoftClip((Sine(ph) * 0.5f + Saw(ph * 1.01) * 0.4f) * (float)(0.4 + 0.6 * u), 1.5f); } else { double dt = t - 1.10; ph += (180 * Math.Exp(-dt * 3.8) + 24) / SampleRate; buf[i] = SoftClip((Sine(ph) * 1.1f + White(rng) * EnvAD(dt, 0.002, 0.12) * 0.9f) * EnvAD(dt, 0.002, 0.65), 2.0f); } }
                    Reverb(buf, 0.38f, 0.76f); FadeEdges(buf); return buf;

                case EcoSoundId.TutorialHazardRail:
                    buf = Alloc(1.40);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; ph += (110 + 18 * Math.Sin(t * TwoPi * 2.85)) / SampleRate; buf[i] = SoftClip(Saw(ph) * 0.4f + Sine(ph * 0.5) * 0.5f + White(rng) * 0.35f, 1.4f); }
                    LowPass(buf, 780f, 1.1f); SeamlessLoop(buf, 0.10); return buf;

                case EcoSoundId.UiHoverClickError:
                    // Single crisp Option C click (pitched down for hover, up for confirm!)
                    buf = Alloc(0.16);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; buf[i] = (Sine(620 * t) * 0.7f + Sine(930 * t) * 0.3f) * EnvAD(t, 0.002, 0.045); }
                    FadeEdges(buf); return buf;

                case EcoSoundId.AmbienceComplexLoop:
                    buf = Alloc(6.0);
                    for (int i = 0; i < buf.Length; i++) { double t = i / (double)SampleRate; float br = (float)(0.65 + 0.35 * Math.Sin(t * TwoPi / 3.0)); buf[i] = (Sine(41.20 * t) * 0.45f + Sine(82.61 * t) * 0.22f + Sine(61.80 * t) * 0.12f) * br + White(rng) * 0.22f * br; }
                    LowPass(buf, 320f, 0.9f); Reverb(buf, 0.45f, 0.80f); SeamlessLoop(buf, 0.40); return buf;

                case EcoSoundId.MusicMenuExploration:
                    buf = Alloc(8.0);
                    double[][] mc = { new[] { 45.0, 52, 57, 60 }, new[] { 41.0, 48, 53, 57 }, new[] { 43.0, 50, 55, 58 }, new[] { 40.0, 47, 52, 55 } };
                    for (int c = 0; c < 4; c++) { int st = (int)(c * 2.0 * SampleRate), len = (int)(2.0 * SampleRate); for (int i = 0; i < len && st + i < buf.Length; i++) { double t = i / (double)SampleRate, gt = (st + i) / (double)SampleRate; float env = EnvTrap(t, 2.0, 0.25, 0.35), pad = 0f; foreach (double m in mc[c]) { double hz = MidiHz(m); pad += (Sine(hz * gt) * 0.6f + Tri(hz * 1.003 * gt) * 0.3f) * 0.22f; } double arpHz = MidiHz(mc[c][(int)(t / 0.5) % mc[c].Length] + 12); buf[st + i] += pad * env + Sine(arpHz * gt) * EnvAD(t % 0.5, 0.01, 0.22) * 0.20f; } }
                    LowPass(buf, 1400f, 0.8f); Reverb(buf, 0.48f, 0.82f); SeamlessLoop(buf, 0.35); return buf;

                case EcoSoundId.MusicCombatBoss:
                    buf = Alloc(6.0);
                    double[] pat = { 33, 33, 36, 33, 38, 33, 36, 35, 33, 33, 39, 38 };
                    for (int step = 0; step < 24; step++) { int st = (int)(step * 0.25 * SampleRate), len = (int)(0.25 * SampleRate); double bh = MidiHz(pat[step % pat.Length]); bool kick = step % 2 == 0, snare = step % 4 == 2; for (int i = 0; i < len && st + i < buf.Length; i++) { double t = i / (double)SampleRate, gt = (st + i) / (double)SampleRate; float bass = SoftClip((Saw(bh * gt) * 0.6f + Sqr(bh * 0.5 * gt) * 0.4f) * EnvAD(t, 0.005, 0.16), 1.8f) * 0.42f; float k = kick ? Sine(115 * t * Math.Exp(-t * 16) + 38 * t) * EnvAD(t, 0.002, 0.09) * 0.85f : 0f; float sn = snare ? White(rng) * EnvAD(t, 0.002, 0.08) * 0.55f : 0f; buf[st + i] += bass + k + sn; } }
                    LowPass(buf, 1900f, 0.9f); Reverb(buf, 0.28f, 0.65f); SeamlessLoop(buf, 0.12); return buf;

                case EcoSoundId.MusicEndgameCredits:
                    buf = Alloc(8.0);
                    double[][] pg = { new[] { 52.0, 59, 64 }, new[] { 48.0, 55, 60 }, new[] { 45.0, 52, 57 }, new[] { 47.0, 54, 59 } };
                    double[] mel = { 76, 74, 72, 71, 69, 71, 72, 67 };
                    for (int c = 0; c < 4; c++) { int st = (int)(c * 2.0 * SampleRate), len = (int)(2.0 * SampleRate); for (int i = 0; i < len && st + i < buf.Length; i++) { double t = i / (double)SampleRate, gt = (st + i) / (double)SampleRate; float env = EnvTrap(t, 2.0, 0.25, 0.40), chSum = 0f; foreach (double m in pg[c]) { double hz = MidiHz(m); chSum += (Sine(hz * gt) * 0.7f + Sine(hz * 2.002 * gt) * 0.18f) * 0.25f; } double mhz = MidiHz(mel[(c * 2 + (t >= 1.0 ? 1 : 0)) % mel.Length] - 5); buf[st + i] += chSum * env + (Sine(mhz * gt) * 0.75f + Sine(mhz * 2 * gt) * 0.25f) * EnvAD(t % 1.0, 0.015, 0.55) * 0.35f; } }
                    Reverb(buf, 0.52f, 0.84f); SeamlessLoop(buf, 0.40); return buf;

                default:
                    return Alloc(0.1);
            }
        }
    }
}
