using System.Numerics;
using FftFlat;
using Microsoft.ML.OnnxRuntime;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SingTune.Core;

public sealed record Signal(double Duration, float[] Hz, float[] Confidence, float[] Level, float[] Share)
{
    public const double Hop = .016;
    public const double PulseHop = 1024d/44100;
    // Accompaniment onset strength only. Used for local beat alignment, never a syllable count.
    public float[]? Pulse {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public float[]? VocalSamples {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public VoiceEvidence? Evidence {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public Signal? MaleTrack {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public Signal? FemaleTrack {get;init;}
}
public sealed record Status(double Fraction, string Message);

// Exact 7680-point (15 x 512, gcd = 1) Prime-Factor FFT using FftFlat's 512-point FFT.
internal sealed class Fft7680
{
    public const int Length = 7680;
    const int N1 = 15, N2 = 512, Inv1 = 8, Inv2 = 239;
    static readonly int[] InMap = MakeInMap();
    static readonly int[] OutMap = MakeOutMap();
    static readonly double[] FwdRe = MakeTable(false, true), FwdIm = MakeTable(false, false);
    static readonly double[] InvRe = MakeTable(true, true), InvIm = MakeTable(true, false);
    static int[] MakeInMap()
    {
        var map = new int[Length];
        for (int n1 = 0; n1 < N1; n1++)
            for (int n2 = 0; n2 < N2; n2++)
                map[n1 * N2 + n2] = (N2 * n1 + N1 * n2) % Length;
        return map;
    }
    static int[] MakeOutMap()
    {
        var map = new int[Length];
        for (int k1 = 0; k1 < N1; k1++)
            for (int k2 = 0; k2 < N2; k2++)
                map[k1 * N2 + k2] = (N2 * Inv1 * k1 + N1 * Inv2 * k2) % Length;
        return map;
    }
    static double[] MakeTable(bool inverse, bool real)
    {
        var t = new double[N1 * N1];
        double sign = inverse ? 1 : -1;
        double scale = inverse ? 1d / N1 : 1d;
        for (int k = 0; k < N1; k++)
            for (int n = 0; n < N1; n++)
            {
                double angle = sign * 2 * Math.PI * k * n / N1;
                t[k * N1 + n] = (real ? Math.Cos(angle) : Math.Sin(angle)) * scale;
            }
        return t;
    }

    readonly FastFourierTransform fft512 = new(N2);
    readonly Complex[] work = new Complex[Length];

    public void Forward(Complex[] data) => Transform(data, false);
    public void Inverse(Complex[] data) => Transform(data, true);

    void Transform(Complex[] data, bool inverse)
    {
        for (int i = 0; i < Length; i++) work[i] = data[InMap[i]];
        for (int n1 = 0; n1 < N1; n1++)
        {
            var slice = work.AsSpan(n1 * N2, N2);
            if (inverse) fft512.Inverse(slice); else fft512.Forward(slice);
        }
        double[] wr = inverse ? InvRe : FwdRe, wi = inverse ? InvIm : FwdIm;
        for (int k2 = 0; k2 < N2; k2++)
        {
            for (int k1 = 0; k1 < N1; k1++)
            {
                double sr = 0, si = 0;
                int row = k1 * N1;
                for (int n1 = 0; n1 < N1; n1++)
                {
                    var v = work[n1 * N2 + k2];
                    double cr = wr[row + n1], ci = wi[row + n1];
                    sr += v.Real * cr - v.Imaginary * ci;
                    si += v.Real * ci + v.Imaginary * cr;
                }
                data[OutMap[k1 * N2 + k2]] = new Complex(sr, si);
            }
        }
    }
}

/// <summary>One instance per queue. No separated audio is written to the library.</summary>
public sealed class AudioEngine : IDisposable
{
    // MDX-Net Kim_Vocal_2.onnx (n_fft=7680, hop=1024, dim_f=3072, dim_t=256, compensate=1.009)
    const int Rate = 44100, N = Fft7680.Length, Trim = N / 2, Hop = 1024, DimF = 3072, DimT = 256;
    const int ChunkSize = Hop * (DimT - 1), GenSize = ChunkSize - 2 * Trim, Step = ChunkSize * 3 / 4;
    const int PulseN = 4096, PulseBins = 320;
    const float Compensate = 1.009f;
    static readonly double[] Window = Enumerable.Range(0, N).Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / N)).ToArray();
    static readonly double[] WinEnv = MakeWinEnv();
    static readonly double[] PulseWindow = Enumerable.Range(0, PulseN).Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / PulseN)).ToArray();
    static readonly long[] Shape = [1, 4, DimF, DimT];
    static double[] MakeWinEnv()
    {
        var env = new double[ChunkSize + N];
        for (int t = 0; t < DimT; t++)
            for (int k = 0; k < N; k++)
                env[t * Hop + k] += Window[k] * Window[k];
        return env;
    }

    readonly InferenceSession pitch;
    InferenceSession voice = null!;
    readonly RunOptions run = new();
    public string Device { get; private set; } = "CPU";

    internal static byte[] Data(string name)
    {
        using var s = typeof(AudioEngine).Assembly.GetManifestResourceStream(name + ".onnx")!;
        var b = GC.AllocateUninitializedArray<byte>((int)s.Length);
        s.ReadExactly(b);
        return b;
    }

    public AudioEngine(bool preferGpu = true)
    {
        using var opts = new SessionOptions { IntraOpNumThreads = 2 };
        opts.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        pitch = new InferenceSession(Data("swift"), opts);
        if (preferGpu && Environment.GetEnvironmentVariable("SINGTUNE_CPU") != "1")
        {
            try { OpenModels(true); return; }
            catch (Exception) { voice?.Dispose(); }
        }
        OpenModels(false);
    }

    void OpenModels(bool gpu)
    {
        using var opts = new SessionOptions
        {
            IntraOpNumThreads = gpu ? 1 : Math.Clamp(Environment.ProcessorCount / 2, 1, 6),
            EnableMemoryPattern = !gpu,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
        };
        opts.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        if (gpu)
        {
            int index = int.TryParse(Environment.GetEnvironmentVariable("SINGTUNE_GPU"), out var i) ? i : 0;
            opts.AppendExecutionProvider_DML(index);
        }
        voice = new InferenceSession(Data("vocals"), opts);
        Device = gpu ? "DirectML" : "CPU";
    }

    void RunVocals(float[] input, float[] output)
    {
        using var x = OrtValue.CreateTensorValueFromMemory(input, Shape);
        using var y = OrtValue.CreateTensorValueFromMemory(output, Shape);
        voice.Run(run, ["input"], [x], ["output"], [y]);
    }

    static float[] ComputePulse(List<float> rawL, List<float> rawR, float[] vocL, float[] vocR, CancellationToken token)
    {
        int nSamples = rawL.Count;
        int nFrames = Math.Max(0, (nSamples - PulseN) / Hop + 1);
        if (nFrames == 0) return [];
        var mags = new float[nFrames * PulseBins];
        var opts = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(6, Environment.ProcessorCount), CancellationToken = token };
        Parallel.For(0, nFrames, opts, () => (fft: new RealFourierTransform(PulseN), buf: new double[PulseN + 2]),
            (t, _, st) =>
            {
                int pos = t * Hop;
                int dst = t * PulseBins;
                for (int ch = 0; ch < 2; ch++)
                {
                    var raw = ch == 0 ? rawL : rawR;
                    var voc = ch == 0 ? vocL : vocR;
                    for (int j = 0; j < PulseN; j++)
                        st.buf[j] = (raw[pos + j] - voc[pos + j] * Compensate) * PulseWindow[j];
                    var spec = st.fft.Forward(st.buf);
                    for (int bin = 3; bin < PulseBins; bin++)
                    {
                        var c = spec[bin];
                        mags[dst + bin] += (float)Math.Sqrt(c.Real * c.Real + c.Imaginary * c.Imaginary);
                    }
                }
                return st;
            }, _ => { });
        var pulse = new float[nFrames];
        var previousBed = new double[PulseBins];
        for (int t = 0; t < nFrames; t++)
        {
            double hit = 0;
            int src = t * PulseBins;
            for (int bin = 3; bin < PulseBins; bin++)
            {
                double now = Math.Log(1 + mags[src + bin]);
                hit += Math.Max(0, now - previousBed[bin]) * (bin < 22 ? 2 : 1);
                previousBed[bin] = now;
            }
            pulse[t] = (float)hit;
        }
        return pulse;
    }

    public Signal Extract(string path, Action<Status>? progress = null, CancellationToken token = default, Action<float[]>? audit = null)
    {
        token.ThrowIfCancellationRequested();
        progress?.Invoke(new(0, "读取音频"));
        using var reader = new MediaFoundationReader(path);
        ISampleProvider samples = reader.ToSampleProvider();
        if (samples.WaveFormat.SampleRate != Rate)
            samples = new WdlResamplingSampleProvider(samples, Rate);
        int channels = samples.WaveFormat.Channels;
        if (channels is not (1 or 2)) throw new InvalidDataException("请选择单声道或立体声音频");
        int cap = (int)Math.Clamp(reader.TotalTime.TotalSeconds * Rate + N, Rate, Rate * 600);
        var rawL = new List<float>(cap);
        var rawR = new List<float>(cap);
        var original = new List<float>(cap);
        var readBuf = new float[65536 * channels];
        int got;
        float peak = 0;
        while ((got = samples.Read(readBuf, 0, readBuf.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            int frames = got / channels;
            for (int i = 0; i < frames; i++)
            {
                float l = readBuf[i * channels];
                float r = channels == 2 ? readBuf[i * channels + 1] : l;
                rawL.Add(l);
                rawR.Add(r);
                original.Add((l + r) * .5f);
                float a = Math.Max(Math.Abs(l), Math.Abs(r));
                if (a > peak) peak = a;
            }
        }
        int nSamples = rawL.Count;
        if (nSamples < Rate / 2) throw new InvalidDataException("音频过短或无法解码");
        token.ThrowIfCancellationRequested();

        var vocL = new float[nSamples];
        var vocR = new float[nSamples];
        if (peak >= 1e-6f)
        {
            float invPeak = 1f / peak;
            int pad = GenSize + Trim - (nSamples % GenSize);
            int totalLen = Trim + nSamples + pad;
            var mixL = new float[totalLen];
            var mixR = new float[totalLen];
            for (int i = 0; i < nSamples; i++)
            {
                mixL[Trim + i] = rawL[i] * invPeak;
                mixR[Trim + i] = rawR[i] * invPeak;
            }
            var outL = new float[totalLen];
            var outR = new float[totalLen];
            var div = new float[totalLen];

            var padL = new double[ChunkSize + N];
            var padR = new double[ChunkSize + N];
            var specIn = new float[4 * DimF * DimT];
            var specOut = new float[4 * DimF * DimT];
            var olaL = new double[ChunkSize + N];
            var olaR = new double[ChunkSize + N];
            int workers = Math.Min(6, Environment.ProcessorCount);
            var pool = Enumerable.Range(0, workers).Select(_ =>
                (fft: new Fft7680(), buf: new Complex[N], l: new double[ChunkSize + N], r: new double[ChunkSize + N])).ToArray();
            var fftOptions = new ParallelOptions { MaxDegreeOfParallelism = workers, CancellationToken = token };

            for (int start = 0; start < totalLen; start += Step)
            {
                token.ThrowIfCancellationRequested();
                int end = Math.Min(start + ChunkSize, totalLen);
                int actual = end - start;
                Array.Clear(padL);
                Array.Clear(padR);
                for (int i = 0; i < actual; i++)
                {
                    padL[Trim + i] = mixL[start + i];
                    padR[Trim + i] = mixR[start + i];
                }
                // PyTorch torch.stft(..., center=True, pad_mode='reflect')
                for (int k = 0; k < Trim; k++)
                {
                    padL[Trim - 1 - k] = padL[Trim + 1 + k];
                    padR[Trim - 1 - k] = padR[Trim + 1 + k];
                    padL[Trim + ChunkSize + k] = padL[Trim + ChunkSize - 2 - k];
                    padR[Trim + ChunkSize + k] = padR[Trim + ChunkSize - 2 - k];
                }

                Parallel.For(0, workers, fftOptions, w =>
                {
                    var st = pool[w];
                    int t0 = w * DimT / workers, t1 = (w + 1) * DimT / workers;
                    for (int t = t0; t < t1; t++)
                    {
                        int basePos = t * Hop;
                        for (int n = 0; n < N; n++)
                        {
                            double win = Window[n];
                            st.buf[n] = new Complex(padL[basePos + n] * win, padR[basePos + n] * win);
                        }
                        st.fft.Forward(st.buf);
                        for (int k = 0; k < 3; k++)
                        {
                            specIn[(0 * DimF + k) * DimT + t] = 0;
                            specIn[(1 * DimF + k) * DimT + t] = 0;
                            specIn[(2 * DimF + k) * DimT + t] = 0;
                            specIn[(3 * DimF + k) * DimT + t] = 0;
                        }
                        for (int k = 3; k < DimF; k++)
                        {
                            var a = st.buf[k];
                            var b = st.buf[N - k];
                            specIn[(0 * DimF + k) * DimT + t] = (float)(.5 * (a.Real + b.Real));
                            specIn[(1 * DimF + k) * DimT + t] = (float)(.5 * (a.Imaginary - b.Imaginary));
                            specIn[(2 * DimF + k) * DimT + t] = (float)(.5 * (a.Imaginary + b.Imaginary));
                            specIn[(3 * DimF + k) * DimT + t] = (float)(.5 * (b.Real - a.Real));
                        }
                    }
                });

                try { RunVocals(specIn, specOut); }
                catch (Exception) when (Device != "CPU")
                {
                    voice.Dispose();
                    OpenModels(false);
                    RunVocals(specIn, specOut);
                }

                Parallel.For(0, workers, fftOptions, w =>
                {
                    var st = pool[w];
                    Array.Clear(st.l);
                    Array.Clear(st.r);
                    int t0 = w * DimT / workers, t1 = (w + 1) * DimT / workers;
                    for (int t = t0; t < t1; t++)
                    {
                        Array.Clear(st.buf);
                        double l0 = specOut[(0 * DimF + 0) * DimT + t];
                        double r0 = specOut[(2 * DimF + 0) * DimT + t];
                        st.buf[0] = new Complex(l0, r0);
                        for (int k = 1; k < DimF; k++)
                        {
                            double lr = specOut[(0 * DimF + k) * DimT + t];
                            double li = specOut[(1 * DimF + k) * DimT + t];
                            double rr = specOut[(2 * DimF + k) * DimT + t];
                            double ri = specOut[(3 * DimF + k) * DimT + t];
                            st.buf[k] = new Complex(lr - ri, li + rr);
                            st.buf[N - k] = new Complex(lr + ri, rr - li);
                        }
                        st.fft.Inverse(st.buf);
                        int basePos = t * Hop;
                        for (int n = 0; n < N; n++)
                        {
                            double win = Window[n];
                            st.l[basePos + n] += st.buf[n].Real * win;
                            st.r[basePos + n] += st.buf[n].Imaginary * win;
                        }
                    }
                });
                Array.Clear(olaL);
                Array.Clear(olaR);
                for (int w = 0; w < workers; w++)
                {
                    var st = pool[w];
                    for (int i = 0; i < olaL.Length; i++)
                    {
                        olaL[i] += st.l[i];
                        olaR[i] += st.r[i];
                    }
                }

                double denom = actual > 1 ? actual - 1 : 1;
                for (int p = 0; p < actual; p++)
                {
                    double env = WinEnv[Trim + p];
                    double hw = actual > 1 ? .5 - .5 * Math.Cos(2 * Math.PI * p / denom) : 1;
                    outL[start + p] += (float)(olaL[Trim + p] / env * hw);
                    outR[start + p] += (float)(olaR[Trim + p] / env * hw);
                    div[start + p] += (float)hw;
                }
                progress?.Invoke(new(Math.Min(.69, .69 * end / totalLen), "分离主唱 · " + Device));
            }

            for (int i = 0; i < nSamples; i++)
            {
                float d = Math.Max(1e-8f, div[Trim + i]);
                vocL[i] = outL[Trim + i] / d * peak;
                vocR[i] = outR[Trim + i] / d * peak;
            }
        }

        var result = new List<float>(nSamples);
        var side = channels == 2 ? new List<float>(nSamples) : null;
        for (int i = 0; i < nSamples; i++)
        {
            result.Add((vocL[i] + vocR[i]) * .5f);
            side?.Add((vocL[i] - vocR[i]) * .5f);
        }
        var pulse = ComputePulse(rawL, rawR, vocL, vocR, token);

        token.ThrowIfCancellationRequested();
        float[] mono = Resample(result), mix = Resample(original);
        audit?.Invoke(mono);
        var track = Track(mono, mix, progress, token) with { Pulse = pulse };
        track = WithEvidence(track, progress, token);
        var map = new VoiceMap(track, Analyzer.Reference(track));
        if (map.Duet && side != null)
        {
            progress?.Invoke(new(.97, "疑似对唱 · 正在加载重唱分离模型"));
            using var duet = new DuetModel(Device != "CPU");
            var (male, female) = duet.Separate(result, side, map, progress, token);
            var maleTrack = Track(Resample(male), mix, null, token);
            var femaleTrack = Track(Resample(female), mix, null, token);
            maleTrack = maleTrack with { Evidence = new([], voices!.Turns(maleTrack, null, token, .05f)) };
            femaleTrack = femaleTrack with { Evidence = new([], voices!.Turns(femaleTrack, null, token, .05f)) };
            track = track with { MaleTrack = maleTrack, FemaleTrack = femaleTrack };
        }
        return track;
    }

    VoiceModels? voices;
    public Signal WithEvidence(Signal data, Action<Status>? progress = null, CancellationToken token = default)
    {
        if (data.VocalSamples == null) throw new ArgumentException("缺少人声音频");
        progress?.Invoke(new(.79, "核对声部与伴奏"));
        token.ThrowIfCancellationRequested();
        voices ??= new VoiceModels();
        return data with { Evidence = voices.Run(data, progress, token) };
    }
    static float[] Resample(List<float> input)
    {
        var src = new SampleTo16K(input);
        var resampler = new WdlResamplingSampleProvider(src, 16000);
        var target = new float[(int)((long)input.Count * 16000 / Rate)];
        int n = 0;
        while (n < target.Length)
        {
            int m = resampler.Read(target, n, Math.Min(target.Length - n, 32768));
            if (m == 0) break;
            n += m;
        }
        return target;
    }
    sealed class SampleTo16K(List<float> audio) : ISampleProvider
    {
        int start;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1);
        public int Read(float[] buffer, int offset, int count)
        {
            int n = Math.Min(audio.Count - start, count); audio.CopyTo(start, buffer, offset, n); start += n; return n;
        }
    }

    public Signal Track(float[] mono, float[] mix, Action<Status>? progress = null, CancellationToken token = default)
    {
        const int hop = 256;
        int n = mono.Length / hop;
        float[] freq = new float[n], conf = new float[n], level = new float[n], share = new float[n];
        using var low = OrtValue.CreateTensorValueFromMemory(new float[] { 58 }, Array.Empty<long>());
        using var high = OrtValue.CreateTensorValueFromMemory(new float[] { 1300 }, Array.Empty<long>());
        for (int start = 0; start < n; start += 1024)
        {
            token.ThrowIfCancellationRequested();
            int left = Math.Max(0, start - 12), right = Math.Min(n, start + 1024 + 12);
            using var audio = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, mono.AsMemory(left * hop, (right - left) * hop), [1, (right - left) * hop]);
            using var outs = pitch.Run(run, ["audio", "fmin", "fmax"], [audio, low, high], ["pitch", "confidence"]);
            var hz = outs[0].GetTensorDataAsSpan<double>();
            var prob = outs[1].GetTensorDataAsSpan<float>();
            for (int i = start; i < Math.Min(start + 1024, n); i++)
            {
                freq[i] = (float)hz[i - left]; conf[i] = prob[i - left];
                double e = 0, total = 0;
                for (int k = i * hop; k < (i + 1) * hop; k++) { e += mono[k] * mono[k]; total += mix[k] * mix[k]; }
                level[i] = (float)Math.Sqrt(e / hop); share[i] = (float)Math.Sqrt(e / (total + 1e-9));
                if (!float.IsFinite(freq[i]) || !float.IsFinite(conf[i])) freq[i] = conf[i] = 0;
            }
            progress?.Invoke(new(.69 + .09 * (Math.Min(start + 1024, n) / (double)n), "跟踪人声音高"));
        }
        return new(mono.Length / 16000d, freq, conf, level, share) { VocalSamples = mono };
    }
    public void Dispose() { run.Dispose(); pitch.Dispose(); voice.Dispose(); voices?.Dispose(); }
}
