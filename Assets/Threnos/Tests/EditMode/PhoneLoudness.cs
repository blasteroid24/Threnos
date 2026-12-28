using System;
using System.IO;
using System.Linq;

namespace Threnos.Tests
{
    /// <summary>
    /// How loud sounds that are played together are on the small speaker of a phone, which plays little below 250 Hz: the
    /// loudest tenth of a second, in LUFS. The same measure as in tools/make_blows.py, with a slightly longer stretch.
    /// </summary>
    internal sealed class PhoneLoudness
    {
        private const string Folder = "Assets/Threnos/Audio/";
        private const int Rate = 44100;
        private const int Stretch = Rate / 10;
        private const double LowestPitch = 250;

        /// <summary>Unity plays a file with one channel this much quieter on each side.</summary>
        private static readonly double OneChannel = Math.Sqrt(0.5);

        public double Loudness { get; private set; }

        /// <summary>The highest sample, in decibels. Above 0 it is cut off, and may crackle.</summary>
        public double Peak { get; private set; }

        public static PhoneLoudness Of(params (string name, float volume)[] sounds)
        {
            var files = sounds.Select(sound => (samples: Read(Folder + sound.name + ".wav"), sound.volume)).ToArray();
            var length = files.Max(file => file.samples[0].Length);
            var power = new double[length];
            var peak = 0.0;
            for (var side = 0; side < 2; side++)
            {
                var mixed = new double[length];
                foreach (var (samples, volume) in files)
                    for (var i = 0; i < samples[side].Length; i++) mixed[i] += samples[side][i] * volume;
                peak = Math.Max(peak, mixed.Max(Math.Abs));
                Hear(mixed);
                for (var i = 0; i < length; i++) power[i] += mixed[i] * mixed[i];
            }

            var (sum, most) = (0.0, 0.0);
            for (var i = 0; i < length; i++)
            {
                sum += power[i] - (i >= Stretch ? power[i - Stretch] : 0);
                most = Math.Max(most, sum);
            }

            return new PhoneLoudness { Loudness = -0.691 + 10 * Math.Log10(most / Stretch), Peak = 20 * Math.Log10(peak) };
        }

        /// <summary>The speaker, and then the ear, which hears high sounds better (ITU-R BS.1770).</summary>
        private static void Hear(double[] sound)
        {
            // Two of these after each other cut off as steeply as the speaker does.
            foreach (var quality in new[] { 0.5411961, 1.3065630 }) LoseTheBass(sound, quality);

            var k = Math.Tan(Math.PI * 1681.974 / Rate);
            const double q = 0.7071752;
            var high = Math.Pow(10, 3.99984 / 20);
            var middle = Math.Pow(high, 0.4996667741545416);
            var a0 = 1 + k / q + k * k;
            Bend(
                sound, (high + middle * k / q + k * k) / a0, 2 * (k * k - high) / a0, (high - middle * k / q + k * k) / a0,
                2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
        }

        private static void LoseTheBass(double[] sound, double quality)
        {
            var k = Math.Tan(Math.PI * LowestPitch / Rate);
            var a0 = 1 + k / quality + k * k;
            Bend(sound, 1 / a0, -2 / a0, 1 / a0, 2 * (k * k - 1) / a0, (1 - k / quality + k * k) / a0);
        }

        private static void Bend(double[] sound, double b0, double b1, double b2, double a1, double a2)
        {
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (var i = 0; i < sound.Length; i++)
            {
                var x = sound[i];
                var y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                (x2, x1, y2, y1) = (x1, x, y1, y);
                sound[i] = y;
            }
        }

        /// <summary>From the file itself, because what Unity makes of it differs from device to device.</summary>
        private static double[][] Read(string path)
        {
            using var file = new BinaryReader(File.OpenRead(path));
            file.BaseStream.Position = 12;
            var channels = 0;
            while (true)
            {
                var chunk = new string(file.ReadChars(4));
                var size = file.ReadInt32();
                if (chunk == "fmt ")
                {
                    file.ReadInt16();
                    channels = file.ReadInt16();
                    var rate = file.ReadInt32();
                    file.BaseStream.Position += 6;
                    var bits = file.ReadInt16();
                    if (rate != Rate || bits != 16) throw new InvalidDataException($"{path} has {rate} Hz and {bits} bits.");
                    file.BaseStream.Position += size - 16;
                }
                else if (chunk == "data")
                {
                    var sides = new[] { new double[size / 2 / channels], new double[size / 2 / channels] };
                    for (var i = 0; i < sides[0].Length; i++)
                    {
                        sides[0][i] = file.ReadInt16() / 32768.0 * (channels == 1 ? OneChannel : 1);
                        sides[1][i] = channels == 1 ? sides[0][i] : file.ReadInt16() / 32768.0;
                    }

                    return sides;
                }
                else
                {
                    file.BaseStream.Position += size + size % 2;
                }
            }
        }
    }
}
