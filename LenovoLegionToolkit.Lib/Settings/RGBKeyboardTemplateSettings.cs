using System.Collections.Generic;
using static LenovoLegionToolkit.Lib.Settings.RGBKeyboardTemplateSettings;

namespace LenovoLegionToolkit.Lib.Settings;

// Kept apart from rgb_keyboard.json so that saving presets never touches saved templates, and the other way around.
public class RGBKeyboardTemplateSettings() : AbstractSettings<RGBKeyboardTemplateSettingsStore>("rgb_keyboard_templates.json")
{
    public class RGBKeyboardTemplateSettingsStore
    {
        public List<RGBKeyboardTemplate> Templates { get; set; } = [];
    }
}
