using System;
using System.IO;
using System.Media;
using System.Threading.Tasks;

namespace LuckyStrikeCleanUp
{
    public enum AppSoundKind
    {
        Info,
        Success,
        Warning,
        Error
    }

    public static class AppSound
    {
        public static void Play(AppSoundKind kind)
        {
            Task.Run(() =>
            {
                try
                {
                    byte[] wav = null;
                    switch (kind)
                    {
                        case AppSoundKind.Success:
                            wav = BuildTwoToneWav(523.25, 85, 659.25, 135, 0.14);
                            break;
                        case AppSoundKind.Warning:
                            wav = BuildTwoToneWav(415.30, 80, 349.23, 110, 0.13);
                            break;
                        case AppSoundKind.Error:
                            wav = BuildTwoToneWav(329.63, 95, 261.63, 130, 0.13);
                            break;
                        default:
                            wav = BuildSingleToneWav(587.33, 85, 0.11);
                            break;
                    }

                    if (wav != null)
                    {
                        using (var ms = new MemoryStream(wav))
                        using (var player = new SoundPlayer(ms))
                        {
                            player.PlaySync();
                        }
                    }
                }
                catch { }
            });
        }

        private static byte[] BuildSingleToneWav(double freqHz, int durationMs, double volume)
        {
            const int sampleRate = 22050;
            int samples = (int)(sampleRate * (durationMs / 1000.0));
            short[] pcm = new short[samples];
            FillSineEnvelope(pcm, 0, samples, freqHz, sampleRate, volume);
            return WrapPcmAsWav(pcm, sampleRate);
        }

        private static byte[] BuildTwoToneWav(double freq1, int ms1, double freq2, int ms2, double volume)
        {
            const int sampleRate = 22050;
            int gap = (int)(sampleRate * 0.025);
            int s1 = (int)(sampleRate * (ms1 / 1000.0));
            int s2 = (int)(sampleRate * (ms2 / 1000.0));
            short[] pcm = new short[s1 + gap + s2];
            FillSineEnvelope(pcm, 0, s1, freq1, sampleRate, volume);
            FillSineEnvelope(pcm, s1 + gap, s2, freq2, sampleRate, volume);
            return WrapPcmAsWav(pcm, sampleRate);
        }

        private static void FillSineEnvelope(short[] buffer, int offset, int count, double freqHz, int sampleRate, double volume)
        {
            int fade = Math.Max(1, Math.Min(count / 4, (int)(sampleRate * 0.015)));
            for (int i = 0; i < count; i++)
            {
                double env = 1.0;
                if (i < fade) env = (double)i / fade;
                else if (i > count - fade) env = (double)(count - i) / fade;

                double t = (double)i / sampleRate;
                // Gentle fundamental + subtle soft harmonic for modern UI chime feel
                double wave = Math.Sin(2.0 * Math.PI * freqHz * t) * 0.85 + Math.Sin(4.0 * Math.PI * freqHz * t) * 0.15;
                double sample = wave * env * volume * short.MaxValue;
                buffer[offset + i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sample));
            }
        }

        private static byte[] WrapPcmAsWav(short[] pcm, int sampleRate)
        {
            int dataBytes = pcm.Length * 2;
            using (var ms = new MemoryStream(44 + dataBytes))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });
                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < pcm.Length; i++)
                    bw.Write(pcm[i]);
                return ms.ToArray();
            }
        }
    }
}
