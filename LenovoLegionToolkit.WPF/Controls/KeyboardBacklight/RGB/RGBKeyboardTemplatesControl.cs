using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using LenovoLegionToolkit.Lib;
using LenovoLegionToolkit.Lib.Extensions;
using LenovoLegionToolkit.Lib.Settings;
using LenovoLegionToolkit.WPF.Resources;
using LenovoLegionToolkit.WPF.Utils;
using Wpf.Ui.Common;
using Button = Wpf.Ui.Controls.Button;
using CardControl = LenovoLegionToolkit.WPF.Controls.Custom.CardControl;

namespace LenovoLegionToolkit.WPF.Controls.KeyboardBacklight.RGB;

/// <summary>Named snapshots of preset settings, which can be applied to any preset later.</summary>
public class RGBKeyboardTemplatesControl : UserControl
{
    private readonly RGBKeyboardTemplateSettings _settings = IoCContainer.Resolve<RGBKeyboardTemplateSettings>();

    private readonly Button _saveButton = new()
    {
        Content = Resource.RGBKeyboardTemplatesControl_Save,
        Icon = SymbolRegular.Add24,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly TextBlock _emptyTextBlock = new()
    {
        Text = Resource.RGBKeyboardTemplatesControl_Empty,
        TextWrapping = TextWrapping.Wrap,
        Margin = new(0, 0, 0, 8)
    };

    private readonly StackPanel _list = new();

    private bool _presetActive;

    /// <summary>Settings of the selected preset, or null when no preset is selected.</summary>
    public Func<Task<RGBKeyboardBacklightBacklightPresetDescription?>>? GetCurrentSettings { get; set; }

    /// <summary>Writes the settings to the selected preset and the keyboard.</summary>
    public Func<RGBKeyboardBacklightBacklightPresetDescription, Task>? ApplySettings { get; set; }

    private List<RGBKeyboardTemplate> Templates => _settings.Store.Templates;

    public RGBKeyboardTemplatesControl()
    {
        var title = new TextBlock
        {
            Text = Resource.RGBKeyboardTemplatesControl_Title,
            FontSize = 18,
            FontWeight = FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center
        };

        var header = new DockPanel { Margin = new(0, 0, 0, 12) };
        DockPanel.SetDock(_saveButton, Dock.Right);
        header.Children.Add(_saveButton);
        header.Children.Add(title);

        _emptyTextBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _saveButton.Click += SaveButton_Click;

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(_emptyTextBlock);
        content.Children.Add(_list);
        Content = content;

        Rebuild();
    }

    /// <summary>Saving and applying need a selected preset. Renaming and deleting do not.</summary>
    public void SetPresetActive(bool active)
    {
        _presetActive = active;
        Rebuild();
    }

    private void Rebuild()
    {
        _saveButton.IsEnabled = _presetActive;
        _emptyTextBlock.Visibility = Templates.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        _list.Children.Clear();
        foreach (var template in Templates)
            _list.Children.Add(CreateCard(template));
    }

    private CardControl CreateCard(RGBKeyboardTemplate template)
    {
        var settings = template.Settings;

        var actions = new StackPanel { Orientation = Orientation.Horizontal };

        RGBColor[] colors = [settings.Zone1, settings.Zone2, settings.Zone3, settings.Zone4];
        // Smooth and the firmware waves pick their own colors, so swatches would be misleading for them.
        if (settings.Effect is not (RGBKeyboardBacklightEffect.Smooth or RGBKeyboardBacklightEffect.WaveLTR or RGBKeyboardBacklightEffect.WaveRTL))
        {
            foreach (var color in colors)
                actions.Children.Add(new Border
                {
                    Width = 16,
                    Height = 16,
                    CornerRadius = new(4),
                    Margin = new(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B))
                });
        }

        var applyButton = CreateButton(Resource.Apply, template, ApplyAsync);
        applyButton.Margin = new(12, 0, 0, 0);
        applyButton.Appearance = ControlAppearance.Primary;
        applyButton.IsEnabled = _presetActive;
        actions.Children.Add(applyButton);
        actions.Children.Add(CreateButton(Resource.Rename, template, RenameAsync));
        actions.Children.Add(CreateButton(Resource.Delete, template, DeleteAsync));

        return new CardControl
        {
            Icon = SymbolRegular.Keyboard24,
            Margin = new(0, 0, 0, 8),
            Header = new CardHeaderControl
            {
                Title = template.Name,
                Subtitle = $"{settings.Effect.GetDisplayName()} · {settings.Brightness.GetDisplayName()}"
            },
            Content = actions
        };
    }

    private static Button CreateButton(string text, RGBKeyboardTemplate template, Func<RGBKeyboardTemplate, Task> action)
    {
        var button = new Button { Content = text, Margin = new(8, 0, 0, 0) };
        AutomationProperties.SetName(button, $"{text} {template.Name}");
        button.Click += async (_, _) => await action(template);
        return button;
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (GetCurrentSettings is null)
            return;

        // Read before asking for a name, so the template holds what was on screen at the click.
        var settings = await GetCurrentSettings();
        if (settings is null)
            return;

        var name = await MessageBoxHelper.ShowInputAsync(this,
            Resource.RGBKeyboardTemplatesControl_SaveTitle,
            Resource.RGBKeyboardTemplatesControl_NamePlaceholder,
            GetUnusedName());
        if (name is null)
            return;

        Templates.Add(new RGBKeyboardTemplate(name, settings.Value));
        SaveAndRebuild();
    }

    private async Task ApplyAsync(RGBKeyboardTemplate template)
    {
        if (ApplySettings is not null)
            await ApplySettings(template.Settings);
    }

    private async Task RenameAsync(RGBKeyboardTemplate template)
    {
        var name = await MessageBoxHelper.ShowInputAsync(this,
            Resource.RGBKeyboardTemplatesControl_RenameTitle,
            Resource.RGBKeyboardTemplatesControl_NamePlaceholder,
            template.Name);
        if (name is null)
            return;

        template.Name = name;
        SaveAndRebuild();
    }

    private async Task DeleteAsync(RGBKeyboardTemplate template)
    {
        var confirmed = await MessageBoxHelper.ShowAsync(this,
            Resource.RGBKeyboardTemplatesControl_DeleteTitle,
            string.Format(Resource.RGBKeyboardTemplatesControl_DeleteMessage, template.Name),
            Resource.Delete,
            Resource.Cancel);
        if (!confirmed)
            return;

        Templates.Remove(template);
        SaveAndRebuild();
    }

    private void SaveAndRebuild()
    {
        _settings.SynchronizeStore();
        Rebuild();
    }

    private string GetUnusedName() => Enumerable.Range(1, Templates.Count + 1)
        .Select(i => string.Format(Resource.RGBKeyboardTemplatesControl_DefaultName, i))
        .First(name => Templates.All(t => t.Name != name));
}
