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
        private const int SampleRate = 44100;
        public static bool IsMuted { get; set; }

        private struct ChimeNote
        {
            public double FreqHz;
            public int StartMs;
            public int DecayMs;
            public double DecayRate;
            public double Amplitude;

            public ChimeNote(double freqHz, int startMs, int decayMs, double decayRate, double amplitude)
            {
                FreqHz = freqHz;
                StartMs = startMs;
                DecayMs = decayMs;
                DecayRate = decayRate;
                Amplitude = amplitude;
            }
        }

        private static readonly byte[] InfoWav = BuildChimeWav(new ChimeNote[]
        {
            // Ultra-soft muted glass droplet (D5)
            new ChimeNote(587.33, 0, 170, 22.0, 0.075)
        });

        private static readonly byte[] SuccessWav = BuildChimeWav(new ChimeNote[]
        {
            // Gentle ascending warm major triad (C5 -> E5 -> G5)
            new ChimeNote(523.25, 0, 260, 14.5, 0.085),
            new ChimeNote(659.25, 65, 280, 13.5, 0.085),
            new ChimeNote(783.99, 130, 380, 10.5, 0.095)
        });

        private static readonly byte[] WarningWav = BuildChimeWav(new ChimeNote[]
        {
            // Soft muted descending interval (E4 -> C4)
            new ChimeNote(329.63, 0, 200, 17.0, 0.085),
            new ChimeNote(261.63, 95, 240, 15.0, 0.080)
        });

        private static readonly byte[] ErrorWav = BuildChimeWav(new ChimeNote[]
        {
            // Gentle low muted marimba double-note (G3 -> E3)
            new ChimeNote(196.00, 0, 220, 15.0, 0.090),
            new ChimeNote(164.81, 105, 260, 13.5, 0.085)
        });

        public static void Play(AppSoundKind kind)
        {
            if (IsMuted) return;

            Task.Run(() =>
            {
                try
                {
                    byte[] wav;
                    switch (kind)
                    {
                        case AppSoundKind.Success:
                            wav = SuccessWav;
                            break;
                        case AppSoundKind.Warning:
                            wav = WarningWav;
                            break;
                        case AppSoundKind.Error:
                            wav = ErrorWav;
                            break;
                        default:
                            wav = InfoWav;
                            break;
                    }

                    if (wav != null)
                    {
                        using (var ms = new MemoryStream(wav, false))
                        using (var player = new SoundPlayer(ms))
                        {
                            player.PlaySync();
                        }
                    }
                }
                catch { }
            });
        }

        private static byte[] BuildChimeWav(ChimeNote[] notes)
        {
            int totalMs = 0;
            for (int i = 0; i < notes.Length; i++)
            {
                int endMs = notes[i].StartMs + notes[i].DecayMs;
                if (endMs > totalMs) totalMs = endMs;
            }
            totalMs += 20;

            int totalSamples = (int)(SampleRate * (totalMs / 1000.0));
            double[] mix = new double[totalSamples];

            for (int n = 0; n < notes.Length; n++)
            {
                MixPercussiveNote(mix, notes[n]);
            }

            short[] pcm = new short[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                double clamped = Math.Max(-0.98, Math.Min(0.98, mix[i]));
                pcm[i] = (short)(clamped * short.MaxValue);
            }

            return WrapPcmAsWav(pcm, SampleRate);
        }

        private static void MixPercussiveNote(double[] mix, ChimeNote note)
        {
            int startSample = (int)(SampleRate * (note.StartMs / 1000.0));
            int lenSamples = (int)(SampleRate * (note.DecayMs / 1000.0));
            int attackSamples = Math.Max(1, (int)(SampleRate * 0.008)); // 8ms smooth raised-cosine attack

            for (int i = 0; i < lenSamples; i++)
            {
                int idx = startSample + i;
                if (idx >= mix.Length) break;

                double t = (double)i / SampleRate;
                double attack = i < attackSamples
                    ? 0.5 * (1.0 - Math.Cos(Math.PI * i / attackSamples))
                    : 1.0;

                double decayFund = Math.Exp(-note.DecayRate * t);
                double decayHarm = Math.Exp(-(note.DecayRate * 2.2) * t);

                // Warm fundamental + faster-decaying soft octave harmonic
                double wave = Math.Sin(2.0 * Math.PI * note.FreqHz * t) * decayFund * 0.88
                            + Math.Sin(4.0 * Math.PI * note.FreqHz * t) * decayHarm * 0.12;

                mix[idx] += wave * attack * note.Amplitude;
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
