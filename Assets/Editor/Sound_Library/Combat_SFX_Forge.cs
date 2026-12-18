using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// "Lò rèn" âm combat (dark fantasy): trộn mẫu thật của Kenney (thân cú va) với lớp tổng hợp bằng code
/// (sub boom, whoosh, vòng kim loại, tiếng xương vỡ, zap phép, bão hoà, reverb tối) thành bộ âm combat mới.
/// Menu RAC/Audio/Forge Combat SFX: ghi WAV vào Audio/Library/Forged rồi dựng lại Sound Library.
/// Đổi Seed để ra một bộ biến thể khác; chỉnh công thức trong từng hàm Recipe.
/// </summary>
public static class Combat_SFX_Forge
{
    private const int SR = 44100;
    private const string OutDir = "Assets/Raid And Craft/Audio/Library/Forged";
    private const string SrcDir = "Assets/Raid And Craft/Audio/Library/Kenney_Impact/Original/";
    private const int Variants = 8;
    private const int Seed = 1709;

    private static readonly Dictionary<string, float[]> sampleCache = new Dictionary<string, float[]>();

    private delegate float[] Recipe(System.Random r);

    [MenuItem("RAC/Audio/Forge Combat SFX")]
    public static void Forge()
    {
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Raid And Craft/Audio/Library", "Forged");
        sampleCache.Clear();

        var recipes = new (string name, Recipe make, float peak)[]
        {
            ("Swing", Swing, 0.6f),
            ("Slash", Slash, 0.85f),
            ("Crit", Crit, 0.95f),
            ("Kill", Kill, 0.95f),
            ("Parry", Parry, 0.85f),
            ("Hurt", Hurt, 0.85f),
            ("Spell", Spell, 0.85f),
        };

        int count = 0;
        for (int k = 0; k < recipes.Length; k++)
        {
            for (int v = 0; v < Variants; v++)
            {
                var r = new System.Random(Seed * 1000 + k * 100 + v);
                float[] buf = recipes[k].make(r);
                Finish(buf, recipes[k].peak);
                WriteWav($"{OutDir}/Forge_{recipes[k].name}_{v + 1:00}.wav", buf);
                count++;
            }
        }

        AssetDatabase.Refresh();
        Debug.Log($"[Combat_SFX_Forge] Đã rèn {count} âm vào {OutDir}");
        Sound_Library_Builder.Build();
    }

    // ==================================================================
    // CÔNG THỨC
    // ==================================================================

    // Whoosh vung vũ khí: nhiễu lọc dải, tâm dải quét lên rồi xuống, to nhất ở ~40%.
    private static float[] Swing(System.Random r)
    {
        float len = Range(r, 0.26f, 0.36f);
        float[] buf = new float[N(len)];
        AddWhoosh(buf, 0, len, Range(r, 280f, 450f), Range(r, 1500f, 2600f), Range(r, 0.18f, 0.32f), 1f, r);
        // lớp trầm hơn một quãng cho "nặng tay"
        AddWhoosh(buf, 0, len, Range(r, 150f, 220f), Range(r, 600f, 900f), 0.4f, 0.45f, r);
        return buf;
    }

    // Chém trúng: whoosh ngắn -> cú đấm + tiếng nứt cao + sub thump.
    private static float[] Slash(System.Random r)
    {
        float[] buf = new float[N(0.55f)];
        float hit = Range(r, 0.07f, 0.1f);
        AddWhoosh(buf, 0, hit + 0.02f, 400f, Range(r, 1800f, 2800f), 0.25f, 0.35f, r);
        Mix(buf, Pitch(Sample(Pick(r, "impactPunch_medium_000", "impactPunch_medium_001", "impactPunch_medium_003", "impactPunch_medium_004")), Range(r, -2f, 1f)), hit, 0.9f);
        AddCrack(buf, hit, Range(r, 0.012f, 0.02f), 2500f, 0.5f, r);
        AddSub(buf, hit, 120f, 50f, 0.04f, 0.06f, 0.6f);
        Saturate(buf, 1.6f);
        Reverb(buf, 0.08f);
        return buf;
    }

    // Chí mạng: hút lên -> cú nặng + vỡ + sub boom + vòng kim loại + đuôi reverb tối.
    private static float[] Crit(System.Random r)
    {
        float[] buf = new float[N(1.05f)];
        float hit = Range(r, 0.12f, 0.16f);
        AddSwell(buf, hit, 0.14f, 900f, 0.4f, r);
        Mix(buf, Pitch(Sample(Pick(r, "impactPunch_heavy_000", "impactPunch_heavy_001", "impactPunch_heavy_002", "impactPunch_heavy_003", "impactPunch_heavy_004")), Range(r, -4f, -2f)), hit, 1f);
        float[] crunch = Pitch(Sample(Pick(r, "impactMining_000", "impactMining_002", "impactMining_004")), -2f);
        HighPass(crunch, 300f);
        Mix(buf, crunch, hit, 0.4f);
        AddSub(buf, hit, 90f, 32f, 0.08f, 0.18f, 0.9f);
        AddMetal(buf, hit, Range(r, 1600f, 2600f), new[] { 1f, 2.76f, 5.4f }, 0.25f, 0.12f, r);
        AddCrack(buf, hit, 0.01f, 3000f, 0.6f, r);
        Saturate(buf, 2.2f);
        Reverb(buf, 0.22f);
        return buf;
    }

    // Kết liễu: cú nặng + xương vỡ lách tách + vỡ vụn + boom sâu + ầm ầm kéo dài.
    private static float[] Kill(System.Random r)
    {
        float[] buf = new float[N(1.5f)];
        float hit = 0.02f;
        Mix(buf, Pitch(Sample(Pick(r, "impactPunch_heavy_000", "impactPunch_heavy_002", "impactPunch_heavy_004")), Range(r, -6f, -4f)), hit, 0.9f);
        AddCrackle(buf, hit + 0.01f, Range(r, 0.2f, 0.3f), r.Next(60, 90), r);
        float[] crunch = Pitch(Sample(Pick(r, "impactMining_000", "impactMining_002", "impactMining_004")), Range(r, -5f, -3f));
        Mix(buf, crunch, hit, 0.5f);
        AddSub(buf, hit, 70f, 28f, 0.12f, 0.3f, 1f);
        AddRumble(buf, hit + 0.05f, 1.2f, 300f, 0.5f, 0.15f, r);
        Saturate(buf, 1.8f);
        Reverb(buf, 0.3f);
        return buf;
    }

    // Đỡ đòn: tiếng keng kim loại + vòng rung dài (dải riêng không hoà âm) + click.
    private static float[] Parry(System.Random r)
    {
        float[] buf = new float[N(0.95f)];
        float hit = 0.01f;
        Mix(buf, Pitch(Sample(Pick(r, "impactMetal_heavy_000", "impactMetal_heavy_002", "impactMetal_heavy_003", "impactMetal_heavy_004")), Range(r, -2f, 1f)), hit, 0.8f);
        AddMetal(buf, hit, Range(r, 380f, 750f), new[] { 1f, 2.32f, 4.25f, 6.63f }, Range(r, 0.35f, 0.5f), 0.35f, r);
        AddCrack(buf, hit, 0.006f, 4000f, 0.5f, r);
        AddSub(buf, hit, 140f, 70f, 0.03f, 0.05f, 0.3f);
        Saturate(buf, 1.3f);
        Reverb(buf, 0.18f);
        return buf;
    }

    // Player bị trúng: thân va đục (lọc thấp như nghe từ bên trong) + sub.
    private static float[] Hurt(System.Random r)
    {
        float[] buf = new float[N(0.6f)];
        float[] body = Pitch(Sample(Pick(r, "impactSoft_heavy_000", "impactSoft_heavy_001", "impactSoft_heavy_002", "impactSoft_heavy_003", "impactSoft_heavy_004")), Range(r, -2f, 0f));
        LowPass(body, 1800f);
        Mix(buf, body, 0.005f, 1f);
        AddSub(buf, 0.005f, 80f, 45f, 0.05f, 0.12f, 0.7f);
        AddRumble(buf, 0.005f, 0.15f, 400f, 0.04f, 0.3f, r);
        Saturate(buf, 1.4f);
        Reverb(buf, 0.06f);
        return buf;
    }

    // Đạn phép trúng: zap FM quét xuống + xèo xèo + lấp lánh + thump nhẹ.
    private static float[] Spell(System.Random r)
    {
        float[] buf = new float[N(0.85f)];
        float f0 = Range(r, 1100f, 1600f), f1 = Range(r, 150f, 230f), tau = Range(r, 0.05f, 0.09f);
        float modRatio = Range(r, 1.5f, 3f), idx0 = Range(r, 2f, 5f);
        double ph = 0, phm = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            float t = i / (float)SR;
            float f = f1 + (f0 - f1) * Mathf.Exp(-t / tau);
            float index = idx0 * Mathf.Exp(-t / 0.12f);
            phm += 2 * Math.PI * f * modRatio / SR;
            ph += 2 * Math.PI * f / SR + index * Math.Sin(phm) * 0.02;
            buf[i] += (float)Math.Sin(ph) * Mathf.Exp(-t / 0.15f) * 0.5f;
        }
        // xèo: nhiễu dải cao, điều biên ngẫu nhiên
        float[] siz = Noise(N(0.5f), r);
        BandPass(siz, 4500f, 0.4f);
        float am = 0f;
        for (int i = 0; i < siz.Length; i++)
        {
            if (i % 600 == 0) am = (float)r.NextDouble();
            siz[i] *= am * Mathf.Exp(-i / (float)SR / 0.2f);
        }
        Mix(buf, siz, 0f, 0.25f);
        AddMetal(buf, 0.01f, Range(r, 2200f, 3800f), new[] { 1f, 1.5f, 2.3f }, 0.4f, 0.1f, r);
        AddSub(buf, 0f, 100f, 50f, 0.04f, 0.1f, 0.5f);
        Saturate(buf, 1.3f);
        Reverb(buf, 0.3f);
        return buf;
    }

    // ==================================================================
    // LỚP TỔNG HỢP
    // ==================================================================

    private static void AddWhoosh(float[] buf, float start, float len, float fLow, float fHigh, float damping, float gain, System.Random r)
    {
        int s0 = N(start), n = N(len);
        float low = 0, band = 0;
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
        {
            float u = i / (float)n;
            float bell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f)), 1.5f);
            float fc = Mathf.Lerp(fLow, fHigh, bell);
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(fc, SR * 0.2f) / SR);
            float x = (float)(r.NextDouble() * 2 - 1);
            low += f * band;
            float high = x - low - damping * band;
            band += f * high;
            buf[s0 + i] += band * bell * gain;
        }
    }

    // Tiếng hút lên trước cú đánh (như băng tua ngược).
    private static void AddSwell(float[] buf, float end, float len, float lp, float gain, System.Random r)
    {
        float[] n = Noise(N(len), r);
        LowPass(n, lp);
        for (int i = 0; i < n.Length; i++) { float u = i / (float)n.Length; n[i] *= u * u * u; }
        Mix(buf, n, end - len, gain);
    }

    private static void AddSub(float[] buf, float start, float f0, float f1, float pitchTau, float ampTau, float gain)
    {
        int s0 = N(start);
        double ph = 0;
        for (int i = s0; i < buf.Length; i++)
        {
            float t = (i - s0) / (float)SR;
            float amp = Mathf.Exp(-t / ampTau) * Mathf.Min(1f, t / 0.002f);
            if (amp < 0.0005f && t > ampTau) break;
            float f = f1 + (f0 - f1) * Mathf.Exp(-t / pitchTau);
            ph += 2 * Math.PI * f / SR;
            buf[i] += (float)Math.Sin(ph) * amp * gain;
        }
    }

    private static void AddCrack(float[] buf, float start, float len, float hp, float gain, System.Random r)
    {
        float[] n = Noise(N(len), r);
        HighPass(n, hp);
        for (int i = 0; i < n.Length; i++) n[i] *= Mathf.Exp(-i / (float)SR / (len * 0.3f));
        Mix(buf, n, start, gain);
    }

    // Kim loại: các họa âm không hoà (tỉ lệ dao động thanh kim loại), lệch nhẹ ngẫu nhiên.
    private static void AddMetal(float[] buf, float start, float baseHz, float[] ratios, float decay, float gain, System.Random r)
    {
        int s0 = N(start);
        for (int k = 0; k < ratios.Length; k++)
        {
            float f = baseHz * ratios[k] * Range(r, 0.985f, 1.015f);
            if (f > SR * 0.45f) continue;
            float tau = decay / (1f + k * 0.6f);
            float g = gain / (1f + k * 0.8f);
            double ph = r.NextDouble() * 6.28;
            for (int i = s0; i < buf.Length; i++)
            {
                float t = (i - s0) / (float)SR;
                float amp = Mathf.Exp(-t / tau);
                if (amp < 0.0005f) break;
                ph += 2 * Math.PI * f / SR;
                buf[i] += (float)Math.Sin(ph) * amp * g * Mathf.Min(1f, t / 0.001f);
            }
        }
    }

    // Xương vỡ: nhiều tiếng tách ngắn, dày ở đầu rồi thưa dần.
    private static void AddCrackle(float[] buf, float start, float len, int count, System.Random r)
    {
        for (int c = 0; c < count; c++)
        {
            float u = (float)Math.Pow(r.NextDouble(), 2.2);
            float t = start + u * len;
            float[] click = Noise(N(Range(r, 0.001f, 0.003f)), r);
            HighPass(click, Range(r, 1200f, 3000f));
            for (int i = 0; i < click.Length; i++) click[i] *= 1f - i / (float)click.Length;
            Mix(buf, click, t, Range(r, 0.2f, 0.6f) * (1f - u * 0.7f));
        }
    }

    private static void AddRumble(float[] buf, float start, float len, float lp, float tau, float gain, System.Random r)
    {
        float[] n = Noise(N(len), r);
        LowPass(n, lp);
        LowPass(n, lp);
        for (int i = 0; i < n.Length; i++) n[i] *= Mathf.Exp(-i / (float)SR / tau);
        Mix(buf, n, start, gain * 3f);
    }

    // ==================================================================
    // XỬ LÝ
    // ==================================================================

    private static float[] Noise(int n, System.Random r)
    {
        var a = new float[n];
        for (int i = 0; i < n; i++) a[i] = (float)(r.NextDouble() * 2 - 1);
        return a;
    }

    private static void LowPass(float[] a, float fc)
    {
        float k = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR), y = 0f;
        for (int i = 0; i < a.Length; i++) { y += k * (a[i] - y); a[i] = y; }
    }

    private static void HighPass(float[] a, float fc)
    {
        float k = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR), y = 0f;
        for (int i = 0; i < a.Length; i++) { y += k * (a[i] - y); a[i] -= y; }
    }

    private static void BandPass(float[] a, float fc, float damping)
    {
        float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(fc, SR * 0.2f) / SR), low = 0, band = 0;
        for (int i = 0; i < a.Length; i++)
        {
            low += f * band;
            float high = a[i] - low - damping * band;
            band += f * high;
            a[i] = band;
        }
    }

    private static void Saturate(float[] a, float drive)
    {
        float norm = 1f / (float)Math.Tanh(drive);
        for (int i = 0; i < a.Length; i++) a[i] = (float)Math.Tanh(a[i] * drive) * norm;
    }

    // Reverb Schroeder nhỏ, tối (lọc thấp trong vòng hồi tiếp).
    private static void Reverb(float[] a, float wet)
    {
        if (wet <= 0f) return;
        int[] combs = { 1116, 1188, 1277, 1356 };
        int[] alls = { 556, 441 };
        var outBuf = new float[a.Length];
        foreach (int d in combs)
        {
            var line = new float[d];
            int idx = 0;
            float lp = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float y = line[idx];
                lp += 0.4f * (y - lp);
                line[idx] = a[i] + lp * 0.8f;
                idx = (idx + 1) % d;
                outBuf[i] += y * 0.25f;
            }
        }
        foreach (int d in alls)
        {
            var line = new float[d];
            int idx = 0;
            for (int i = 0; i < outBuf.Length; i++)
            {
                float bufOut = line[idx];
                float x = outBuf[i];
                line[idx] = x + bufOut * 0.5f;
                outBuf[i] = bufOut - x * 0.5f;
                idx = (idx + 1) % d;
            }
        }
        for (int i = 0; i < a.Length; i++) a[i] = a[i] * (1f - wet * 0.5f) + outBuf[i] * wet;
    }

    // Bỏ DC, chuẩn hoá đỉnh, tắt dần cuối.
    private static void Finish(float[] a, float peak)
    {
        HighPass(a, 25f);
        float max = 0f;
        foreach (float v in a) max = Mathf.Max(max, Mathf.Abs(v));
        if (max > 0f) for (int i = 0; i < a.Length; i++) a[i] *= peak / max;
        int fade = Mathf.Min(a.Length, N(0.02f));
        for (int i = 0; i < fade; i++) a[a.Length - 1 - i] *= i / (float)fade;
    }

    // ==================================================================
    // MẪU KENNEY
    // ==================================================================

    private static float[] Sample(string name)
    {
        if (sampleCache.TryGetValue(name, out float[] cached)) return cached;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SrcDir + name + ".ogg");
        if (clip == null) throw new Exception("[Combat_SFX_Forge] Thiếu mẫu " + name);
        clip.LoadAudioData();
        int ch = clip.channels;
        var data = new float[clip.samples * ch];
        clip.GetData(data, 0);
        var mono = new float[clip.samples];
        for (int i = 0; i < mono.Length; i++) { float v = 0; for (int c = 0; c < ch; c++) v += data[i * ch + c]; mono[i] = v / ch; }
        // Kenney dùng 44.1 kHz; nếu khác thì resample về SR
        if (clip.frequency != SR) mono = Resample(mono, clip.frequency / (float)SR);
        sampleCache[name] = mono;
        return mono;
    }

    private static float[] Pitch(float[] src, float semitones) => Resample(src, Mathf.Pow(2f, semitones / 12f));

    private static float[] Resample(float[] src, float ratio)
    {
        int n = Mathf.Max(1, Mathf.FloorToInt(src.Length / ratio));
        var dst = new float[n];
        for (int i = 0; i < n; i++)
        {
            float pos = i * ratio;
            int a = Mathf.Min((int)pos, src.Length - 1), b = Mathf.Min(a + 1, src.Length - 1);
            dst[i] = Mathf.Lerp(src[a], src[b], pos - a);
        }
        return dst;
    }

    private static void Mix(float[] dst, float[] src, float start, float gain)
    {
        int s0 = Mathf.Max(0, N(start));
        for (int i = 0; i < src.Length && s0 + i < dst.Length; i++) dst[s0 + i] += src[i] * gain;
    }

    private static int N(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * SR));
    private static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    private static string Pick(System.Random r, params string[] names) => names[r.Next(names.Length)];

    private static void WriteWav(string assetPath, float[] samples)
    {
        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        using (var w = new BinaryWriter(File.Create(full)))
        {
            int bytes = samples.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float s in samples) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(s, -1f, 1f) * 32767f));
        }
    }
}
