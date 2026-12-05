using System.IO;
using System.Media;

namespace TopRacerLauncher;

/// <summary>
/// Приятный звук входящего звонка: короткая двухнотная трель, играет по кругу,
/// пока не откроют или не отклонят вызов. Синтезируется на месте — без внешних файлов.
/// </summary>
public static class Ringtone
{
    private static SoundPlayer? _player;
    private static string? _path;

    /// <summary>Включает трель (по кругу).</summary>
    public static void Play()
    {
        try
        {
            if (_player == null)
            {
                _path = BuildWav();
                _player = new SoundPlayer(_path);
                _player.Load();
            }

            _player.PlayLooping();
        }
        catch { /* звук не критичен */ }
    }

    /// <summary>Останавливает трель.</summary>
    public static void Stop()
    {
        try { _player?.Stop(); } catch { }
    }

    /// <summary>Собирает WAV: два мягких тона с затуханием, пауза, повтор.</summary>
    private static string BuildWav()
    {
        const int rate = 22050;
        const double tone = 0.42;       // длительность одного тона
        const double gap = 0.18;        // пауза между тонами
        const double tail = 0.55;       // тишина перед повтором

        var parts = new (double freq, double length)[]
        {
            (880.0, tone),   // A5
            (0.0, gap),
            (1174.7, tone),  // D6
            (0.0, tail),
        };

        int totalSamples = (int)parts.Sum(p => p.length * rate);
        var data = new short[totalSamples];

        int offset = 0;
        foreach (var (freq, length) in parts)
        {
            int count = (int)(length * rate);

            for (int i = 0; i < count && offset + i < data.Length; i++)
            {
                if (freq <= 0) continue;

                double t = (double)i / rate;
                double progress = (double)i / count;

                // Мягкая атака и плавное затухание, чтобы не «резало» ухо.
                double envelope = Math.Min(1.0, progress * 12) * Math.Pow(1 - progress, 2.2);
                double value = Math.Sin(2 * Math.PI * freq * t) * envelope * 0.34;

                data[offset + i] = (short)(value * short.MaxValue);
            }

            offset += count;
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        int bytes = data.Length * 2;

        writer.Write("RIFF".ToCharArray());
        writer.Write(36 + bytes);
        writer.Write("WAVE".ToCharArray());
        writer.Write("fmt ".ToCharArray());
        writer.Write(16);            // размер fmt
        writer.Write((short)1);      // PCM
        writer.Write((short)1);      // моно
        writer.Write(rate);
        writer.Write(rate * 2);      // байт в секунду
        writer.Write((short)2);      // выравнивание
        writer.Write((short)16);     // бит на сэмпл
        writer.Write("data".ToCharArray());
        writer.Write(bytes);

        foreach (var sample in data) writer.Write(sample);

        var path = Path.Combine(Path.GetTempPath(), "tr-ringtone.wav");
        File.WriteAllBytes(path, stream.ToArray());
        return path;
    }
}