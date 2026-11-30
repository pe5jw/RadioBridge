using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace RadioBridge;

/// <summary>
/// Kleurthema's. Amber, Cyan en Groen zijn dezelfde als in BoltSDR / BoltCatControl;
/// Klassiek is de oorspronkelijke RadioBridge-look; Nacht is gedempt rood voor in het donker.
/// De kleuren staan als brushes in Application.Resources, zodat de UI meteen meewisselt.
/// </summary>
public sealed record ColorTheme(
    string Name,
    string BgDeep, string BgPanel, string BgControl, string BgInput,
    string Accent, string AccentDim,
    string Text, string TextDim, string Border,
    // Status "goed" + knoppen Verbinden/Verbreken (Nacht: geen fel groen)
    string Good = "#6fbf6f", string GoodBg = "#1a3a1a",
    string GoButton = "#1a6b1a", string StopButton = "#8b1a1a")
{
    public static class Keys
    {
        public const string BgDeep = "RB.BgDeep", BgPanel = "RB.BgPanel",
            BgControl = "RB.BgControl", BgInput = "RB.BgInput",
            Accent = "RB.Accent", AccentDim = "RB.AccentDim",
            Text = "RB.Text", TextDim = "RB.TextDim", Border = "RB.Border",
            Good = "RB.Good", GoodBg = "RB.GoodBg", GoButton = "RB.GoButton", StopButton = "RB.StopButton";
    }

    public void Apply(Application app)
    {
        void Set(string key, string hex) => app.Resources[key] = new SolidColorBrush(Color.Parse(hex));
        void SetColor(string key, string hex) => app.Resources[key] = Color.Parse(hex);

        Set(Keys.BgDeep, BgDeep);       Set(Keys.BgPanel, BgPanel);
        Set(Keys.BgControl, BgControl); Set(Keys.BgInput, BgInput);
        Set(Keys.Accent, Accent);       Set(Keys.AccentDim, AccentDim);
        Set(Keys.Text, Text);           Set(Keys.TextDim, TextDim);
        Set(Keys.Border, Border);
        Set(Keys.Good, Good);           Set(Keys.GoodBg, GoodBg);
        Set(Keys.GoButton, GoButton);   Set(Keys.StopButton, StopButton);

        // Fluent controls in dezelfde kleuren
        Set("ButtonBackground", BgControl);
        Set("ButtonBackgroundPointerOver", BgInput);
        Set("ButtonBackgroundPressed", BgInput);
        Set("ButtonForeground", Text);
        Set("ButtonForegroundPointerOver", Text);
        Set("ButtonForegroundPressed", Text);
        Set("ButtonBorderBrush", Border);
        Set("ButtonBorderBrushPointerOver", AccentDim);
        Set("ButtonBorderBrushPressed", Accent);
        Set("ComboBoxBackground", BgControl);
        Set("ComboBoxBackgroundPointerOver", BgInput);
        Set("ComboBoxBorderBrush", Border);
        Set("ComboBoxForeground", Text);
        Set("ComboBoxDropDownBackground", BgPanel);
        Set("TextControlBackground", BgInput);
        Set("TextControlBackgroundPointerOver", BgInput);
        Set("TextControlBackgroundFocused", BgInput);
        Set("TextControlBorderBrush", Border);
        Set("TextControlForeground", Text);
        Set("TextControlForegroundFocused", Text);

        // Accent voor vinkjes, sliders, focus en selectie (i.p.v. Windows-blauw)
        SetColor("SystemAccentColor", Accent);
        SetColor("SystemAccentColorLight1", Accent);
        SetColor("SystemAccentColorLight2", Accent);
        SetColor("SystemAccentColorLight3", Accent);
        SetColor("SystemAccentColorDark1", AccentDim);
        SetColor("SystemAccentColorDark2", AccentDim);
        SetColor("SystemAccentColorDark3", AccentDim);
    }
}

public static class Themes
{
    public static readonly ColorTheme Amber = new("Amber",
        BgDeep: "#0a0c10", BgPanel: "#13171e", BgControl: "#1c2028", BgInput: "#22272f",
        Accent: "#f5c400", AccentDim: "#7a6200",
        Text: "#e8ecf4", TextDim: "#8a95a8", Border: "#323848");

    public static readonly ColorTheme Cyan = new("Cyan",
        BgDeep: "#080c10", BgPanel: "#0f1520", BgControl: "#131c28", BgInput: "#182030",
        Accent: "#00e5ff", AccentDim: "#006070",
        Text: "#ddf0ff", TextDim: "#6090a8", Border: "#1e3040");

    public static readonly ColorTheme Green = new("Groen",
        BgDeep: "#030a03", BgPanel: "#081008", BgControl: "#0c180c", BgInput: "#101e10",
        Accent: "#00ff44", AccentDim: "#006622",
        Text: "#c0f0c0", TextDim: "#508050", Border: "#1a3020");

    public static readonly ColorTheme Classic = new("Klassiek",
        BgDeep: "#1e1e1e", BgPanel: "#1e1e1e", BgControl: "#2d2d2d", BgInput: "#262626",
        Accent: "#3b8eea", AccentDim: "#1f4f85",
        Text: "#dcdcdc", TextDim: "#9a9a9a", Border: "#444444");

    public static readonly ColorTheme Night = new("Nacht (rood)",
        BgDeep: "#0a0000", BgPanel: "#120202", BgControl: "#1c0505", BgInput: "#200606",
        Accent: "#d02020", AccentDim: "#601010",
        Text: "#e07070", TextDim: "#904040", Border: "#3a1010",
        Good: "#e07070", GoodBg: "#240606", GoButton: "#4a1212", StopButton: "#7a1010");

    public static readonly IReadOnlyList<ColorTheme> All = [Amber, Cyan, Green, Classic, Night];

    /// <summary>Brush uit het actieve thema.</summary>
    public static IBrush Brush(string key) =>
        Application.Current?.Resources.TryGetResource(key, null, out var v) == true && v is IBrush b ? b : Brushes.Gray;

    public static ColorTheme Find(string? name) => All.FirstOrDefault(t => t.Name == name) ?? Amber;
}

public static class ThemeExtensions
{
    /// <summary>Koppel een eigenschap aan een themakleur; wisselt live mee met het thema.</summary>
    public static T Themed<T>(this T control, AvaloniaProperty property, string key) where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }
}
