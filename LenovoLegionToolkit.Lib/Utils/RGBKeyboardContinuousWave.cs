using System;

namespace LenovoLegionToolkit.Lib.Utils;

/// <summary>
/// Frame math for the software driven Continuous Wave effect. The four zone colors of a preset form a
/// cyclic palette and each zone samples it one color step apart, so a color leaves one zone as it
/// enters the next one.
/// </summary>
public static class RGBKeyboardContinuousWave
{
    public const int ZoneCount = 4;

    public static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(50);

    public static RGBColor[] DefaultPalette => [new(0, 0, 255), new(128, 0, 255), new(255, 0, 128), new(0, 255, 255)];

    public static bool IsContinuousWave(this RGBKeyboardBacklightEffect effect) =>
        effect is RGBKeyboardBacklightEffect.ContinuousWaveRight or RGBKeyboardBacklightEffect.ContinuousWaveLeft;

    /// <summary>Time it takes for the whole palette to pass through a zone.</summary>
    public static TimeSpan GetCycleDuration(RGBKeyboardBacklightSpeed speed) => speed switch
    {
        RGBKeyboardBacklightSpeed.Slow => TimeSpan.FromSeconds(8),
        RGBKeyboardBacklightSpeed.Fast => TimeSpan.FromSeconds(5),
        RGBKeyboardBacklightSpeed.Fastest => TimeSpan.FromSeconds(3),
        _ => TimeSpan.FromSeconds(12)
    };

    /// <summary>Zone colors, left to right, after the effect has been running for <paramref name="elapsed"/>.</summary>
    public static RGBColor[] GetFrame(RGBKeyboardBacklightBacklightPresetDescription preset, TimeSpan elapsed)
    {
        RGBColor[] palette = [preset.Zone1, preset.Zone2, preset.Zone3, preset.Zone4];

        var cycle = GetCycleDuration(preset.Speed).Ticks;
        var phase = (double)(elapsed.Ticks % cycle) / cycle * palette.Length;

        // Moving right means every zone shows what its left neighbour showed one color step earlier.
        var direction = preset.Effect is RGBKeyboardBacklightEffect.ContinuousWaveLeft ? 1 : -1;

        var frame = new RGBColor[ZoneCount];
        for (var zone = 0; zone < ZoneCount; zone++)
            frame[zone] = Sample(palette, phase + direction * zone);

        return frame;
    }

    private static RGBColor Sample(RGBColor[] palette, double position)
    {
        var wrapped = (position % palette.Length + palette.Length) % palette.Length;
        var index = (int)wrapped;
        var amount = wrapped - index;

        var from = palette[index % palette.Length];
        var to = palette[(index + 1) % palette.Length];

        return new(Lerp(from.R, to.R, amount), Lerp(from.G, to.G, amount), Lerp(from.B, to.B, amount));
    }

    private static byte Lerp(byte from, byte to, double amount) => (byte)Math.Round(from + (to - from) * amount);
}
