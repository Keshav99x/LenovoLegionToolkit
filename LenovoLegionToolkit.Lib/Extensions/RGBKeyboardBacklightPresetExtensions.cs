namespace LenovoLegionToolkit.Lib.Extensions;

public static class RGBKeyboardBacklightPresetExtensions
{
    public static RGBKeyboardBacklightPreset Next(this RGBKeyboardBacklightPreset preset) => preset switch
    {
        RGBKeyboardBacklightPreset.Off => RGBKeyboardBacklightPreset.One,
        RGBKeyboardBacklightPreset.One => RGBKeyboardBacklightPreset.Two,
        RGBKeyboardBacklightPreset.Two => RGBKeyboardBacklightPreset.Three,
        RGBKeyboardBacklightPreset.Three => RGBKeyboardBacklightPreset.Four,
        RGBKeyboardBacklightPreset.Four => RGBKeyboardBacklightPreset.Five,
        RGBKeyboardBacklightPreset.Five => RGBKeyboardBacklightPreset.Six,
        _ => RGBKeyboardBacklightPreset.Off,
    };
}
