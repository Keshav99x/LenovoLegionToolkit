using System.Windows;

namespace LenovoLegionToolkit.WPF.Utils;

public static class Motion
{
    /// <summary>False when "Animation effects" is off in Windows accessibility settings.</summary>
    public static bool IsEnabled => SystemParameters.ClientAreaAnimation;
}
