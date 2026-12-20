using System.Numerics;
using Hexa.NET.ImGui;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

// Semantic adapter only: the authoritative palette, metrics and fonts are CyUI Core.
internal static unsafe class ImGuiTheme
{
    private static readonly Dictionary<nint, (string Key, Vector4[] Labels)> Applied = [];
    private static string _theme = "mid-grey", _locale = "en";
    private static bool _compact = true;
    public static Vector4 Accent => CyUiNative.Colour(CyUiRole.Accent);
    public static Vector4 AccentLabel => Label(CyUiRole.Accent);
    public static Vector4 Muted => Label(CyUiRole.Dim);
    public static Vector4 Selection => CyUiNative.Colour(CyUiRole.Selection);
    // CyUI supplies a translucent overlay. Composite it once onto an opaque surface
    // for custom controls, even when ImGui already painted a selected background.
    public static Vector4 Selected
    {
        get
        {
            var overlay = Selection;
            return Vector4.Lerp(Panel, overlay, overlay.W) with { W = 1 };
        }
    }
    public static Vector4 Panel => CyUiNative.Colour(CyUiRole.Panel);
    public static Vector4 Input => CyUiNative.Colour(CyUiRole.Field);
    public static Vector4 Success => Label(CyUiRole.Success);
    public static Vector4 Error => Label(CyUiRole.Error);
    public static Vector4 OfficialRow => Vector4.Lerp(Panel, Success, .18f);
    public static Vector4 Warning => Label(CyUiRole.Warning);

    // Keep the original hue for fills. For small labels, move towards the theme's
    // text colour only as far as necessary on both panel and card backgrounds.
    private static Vector4 Label(CyUiRole role) => Applied.TryGetValue((nint)Gui.GetCurrentContext().Handle, out var theme)
        ? theme.Labels[(int)role] : CyUiNative.Colour(role);
    private static Vector4[] BuildLabels()
    {
        static float Luminance(Vector4 color)
        {
            static float Linear(float v) => v <= .04045f ? v / 12.92f : MathF.Pow((v + .055f) / 1.055f, 2.4f);
            return .2126f * Linear(color.X) + .7152f * Linear(color.Y) + .0722f * Linear(color.Z);
        }
        static float Contrast(float a, float b) => (Math.Max(a, b) + .05f) / (Math.Min(a, b) + .05f);

        var text = CyUiNative.Colour(CyUiRole.Text);
        var panel = Luminance(Panel);
        var raised = Luminance(CyUiNative.Colour(CyUiRole.Raised));
        var labels = new Vector4[(int)CyUiRole.Info + 1];
        foreach (var role in Enum.GetValues<CyUiRole>())
        {
            var original = CyUiNative.Colour(role);
            for (var step = 0; step <= 10; step++)
            {
                var label = Vector4.Lerp(original, text, step / 10f);
                var value = Luminance(label);
                labels[(int)role] = label;
                if (Contrast(value, panel) >= 4.5f && Contrast(value, raised) >= 4.5f) break;
            }
        }
        return labels;
    }

    internal static Vector4 ProgressColor(OperationProgressTone tone) => CyUiNative.Colour(tone switch
    { OperationProgressTone.Completed => CyUiRole.Success, OperationProgressTone.Failed => CyUiRole.Error,
      OperationProgressTone.Canceled => CyUiRole.Warning, _ => CyUiRole.Info });
    internal static CyUiVariant ActionVariant(string? command, bool primary, bool danger = false) => ActionColorPolicy.Resolve(command, primary, danger) switch
    { ActionTone.Start => CyUiVariant.Success, ActionTone.Danger => CyUiVariant.Danger, ActionTone.Primary => CyUiVariant.Primary, _ => CyUiVariant.Secondary };
    // Compatibility for semantic color hints in existing XML/binding data. These never
    // define a palette: convert old UI hints to a role in the selected CyUI theme.
    internal static Vector4 Rgb(uint hint) => Label(hint switch
    {
        0xF28A2E or 0xF5A623 or 0xE0A04D or 0xEBC488 or 0xF0A43A or 0xD9A55C or 0xFFA500 => CyUiRole.Warning,
        0x815022 or 0x976031 or 0xAA6A30 => CyUiRole.Accent,
        0x5CD26E or 0x52D1A2 or 0x69C9B5 or 0x65CCA9 or 0x90EE90 or 0x32CD32 => CyUiRole.Success,
        0xF06474 or 0x872D40 or 0x882F43 or 0xE58C83 or 0xE8747C or 0xCD5C5C => CyUiRole.Error,
        0x246E45 => CyUiRole.Success,
        0x77BAFF or 0x56A8EC or 0x6684A4 or 0x315E82 or 0x70A8FA or 0x79C7C3 => CyUiRole.Info,
        0xFFFFFF or 0xEAEFF5 or 0xE4E4E4 or 0xF5F5F5 => CyUiRole.Text,
        0xB4B4B4 or 0xBDC8D6 or 0xD5D5D5 => CyUiRole.Dim,
        0x565656 or 0x9A9A9A => CyUiRole.StrongLine,
        0x414141 or 0x4B4B4B => CyUiRole.Raised,
        0x2E2E2E or 0x181B20 or 0x080808 => CyUiRole.Field,
        _ => CyUiRole.Dim,
    });
    internal static Vector4 Rgb(int hint) => Rgb((uint)hint);
    internal static string ThemeKey(string theme) => theme switch
    { "Gris" => "mid-grey", "Sombre" => "navy", "Contraste" => "amber-night", _ => theme };
    internal static void Apply() => Apply(_theme, _compact, _locale);
    internal static void Apply(string theme, bool compact, string locale)
    {
        _theme = theme; _compact = compact; _locale = locale;
        var context = (nint)Gui.GetCurrentContext().Handle;
        var key = ThemeKey(theme) + ":" + compact + ":" + UiCardGrid.InterfaceScale + ":" + locale;
        if (Applied.GetValueOrDefault(context).Key == key) return;
        CyUiNative.Apply(ThemeKey(theme), compact, UiCardGrid.InterfaceScale, locale);
        Applied[context] = (key, BuildLabels());
        // Secondary labels and section headings use TextDisabled. Disabled controls
        // still receive ImGui's independent DisabledAlpha.
        Gui.GetStyle().Colors[(int)ImGuiCol.TextDisabled] = Muted;
    }
    internal static void Release() => Applied.Remove((nint)Gui.GetCurrentContext().Handle);
}
