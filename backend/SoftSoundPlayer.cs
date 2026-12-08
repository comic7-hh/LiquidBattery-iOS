using System.IO;
using System.Media;

namespace LiquidBattery;

/// <summary>
/// Zero-dependency synthesizer generating soft, Apple iOS / MagSafe-inspired harmonic chimes
/// directly into memory WAV streams (no bulky audio assets required).
/// </summary>
public static class SoftSoundPlayer
{
    public static void PlayChargeStart()
    {
        // Warm ascending MagSafe-style major-third chime (E5 -> G#5)
        PlayNotesAsync(new[]
        {
            (Freq: 659.25, StartSec: 0.00, DurSec: 0.24, Amp: 0.16),
            (Freq: 830.61, StartSec: 0.09, DurSec: 0.36, Amp: 0.18),
        });
    }

    public static void PlayChargeFull()
    {
        // Bright, gentle crystalline triad arpeggio (C5 -> E5 -> G5 -> C6)
        PlayNotesAsync(new[]
        {
            (Freq: 523.25, StartSec: 0.00, DurSec: 0.22, Amp: 0.13),
            (Freq: 659.25, StartSec: 0.08, DurSec: 0.24, Amp: 0.14),
            (Freq: 783.99, StartSec: 0.16, DurSec: 0.28, Amp: 0.14),
            (Freq: 1046.50, StartSec: 0.24, DurSec: 0.42, Amp: 0.15),
        });
    }

    public static void PlayLowBattery()
    {
        // Calm, non-startling descending soft double tone (G4 -> D4)
        PlayNotesAsync(new[]
        {
            (Freq: 392.00, StartSec: 0.00, DurSec: 0.24, Amp: 0.17),
            (Freq: 293.66, StartSec: 0.20, DurSec: 0.36, Amp: 0.16),
        });
    }

    private static void PlayNotesAsync((double Freq, double StartSec, double DurSec, double Amp)[] notes)
    {
        _ = Task.Run(() =>
        {
            try
            {
                byte[] wav = SynthesizeWav(notes);
                using var ms = new MemoryStream(wav);
                using var player = new SoundPlayer(ms);
                player.PlaySync();
            }
            catch
            {
                // Ignore if audio device is unavailable
            }
        });
    }

    private static byte[] SynthesizeWav((double Freq, double StartSec, double DurSec, double Amp)[] notes)
    {
        const int sampleRate = 44100;
        double totalSec = notes.Max(n => n.StartSec + n.DurSec) + 0.05;
        int totalSamples = (int)(totalSec * sampleRate);
        var mix = new double[totalSamples];

        foreach (var n in notes)
        {
            int startIdx = (int)(n.StartSec * sampleRate);
            int len = (int)(n.DurSec * sampleRate);
            for (int i = 0; i < len && startIdx + i < totalSamples; i++)
            {
                double t = i / (double)sampleRate;
                // Smooth 8ms attack + natural exponential marimba/bell decay
                double env = Math.Min(1.0, t / 0.008) * Math.Exp(-t * 6.5);
                // Fundamental + gentle 2nd & 3rd overtones for warm glass/marimba tone
                double wave =
                    Math.Sin(2.0 * Math.PI * n.Freq * t) * 0.78 +
                    Math.Sin(2.0 * Math.PI * n.Freq * 2.0 * t) * 0.17 * Math.Exp(-t * 9.0) +
                    Math.Sin(2.0 * Math.PI * n.Freq * 3.0 * t) * 0.05 * Math.Exp(-t * 14.0);
                mix[startIdx + i] += wave * env * n.Amp;
            }
        }

        using var ms = new MemoryStream(44 + totalSamples * 2);
        using var bw = new BinaryWriter(ms);

        // Standard 16-bit mono PCM WAV header
        bw.Write("RIFF".ToCharArray());
        bw.Write(36 + totalSamples * 2);
        bw.Write("WAVE".ToCharArray());
        bw.Write("fmt ".ToCharArray());
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data".ToCharArray());
        bw.Write(totalSamples * 2);

        for (int i = 0; i < totalSamples; i++)
        {
            double clamped = Math.Clamp(mix[i], -0.95, 0.95);
            bw.Write((short)(clamped * 32767));
        }

        return ms.ToArray();
    }
}
