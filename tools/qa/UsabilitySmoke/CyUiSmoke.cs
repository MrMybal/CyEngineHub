using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using CyEngineHub.Desktop.ImGui;
using CyEngineHub.Desktop.ViewModels;
using SkiaSharp;

static partial class Program
{
    static bool CyUiOnly;

    // Check the two lines separately on the actual composited background. An
    // opaque syntax-highlight colour in place of CyUI's selection fails here.
    static void CheckSectionContrast(Window window, SKBitmap bitmap, string id, string scenario)
    {
        static double Luminance(SKColor color)
        {
            static double Linear(double value) => value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
            return .2126 * Linear(color.Red / 255d) + .7152 * Linear(color.Green / 255d) + .0722 * Linear(color.Blue / 255d);
        }

        var rect = ImGuiDiagnostics.ElementBounds(window, "section-tab/settings/" + id);
        var scale = window.RenderScaling;
        var left = (int)((rect.X + 8) * scale);
        var right = (int)((rect.Z - 8) * scale);
        var top = (int)((rect.Y + 4) * scale);
        var mid = (int)((rect.Y + rect.W) * scale / 2);
        var bottom = (int)((rect.W - 4) * scale);
        var background = Luminance(bitmap.GetPixel(right, mid));
        double LineContrast(int start, int end)
        {
            var peak = 1d;
            for (int y = start; y < end; y++)
                for (int x = left; x < right; x++)
                {
                    var value = Luminance(bitmap.GetPixel(x, y));
                    peak = Math.Max(peak, (Math.Max(value, background) + .05) / (Math.Min(value, background) + .05));
                }
            return peak;
        }
        var title = LineContrast(top, mid);
        var subtitle = LineContrast(mid, bottom);
        Check(title >= 4.5 && subtitle >= 4.5, $"{scenario} {id} title {title:F2} and subtitle {subtitle:F2} reach 4.5:1");
    }

    static async Task TestCyUiMigration(Window window, MainWindowViewModel vm)
    {
        var runtime = typeof(ImGuiDiagnostics).Assembly.GetType("CyEngineHub.Desktop.ImGui.CyUiNative", throwOnError: true)!;
        object NativeValue(string name) => runtime.GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, null)!;
        string NativeString(string name) => Marshal.PtrToStringUTF8((nint)NativeValue(name))!;
        Check(NativeString("Version") == "1.3.0" && (int)NativeValue("VersionNum") == 10300 &&
            NativeString("Revision") == "1e9ed1f5fb6981fb54644184766c44a3cb93691e",
            "The application's loaded CyUI runtime is 1.3.0 (10300), revision 1e9ed1f5fb6981fb54644184766c44a3cb93691e");
        vm.ShowSettingsCommand.Execute(null);
        await ImGuiDiagnostics.FramesAsync(window, 4);
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/appearance");
        foreach (var theme in new[] { "mid-grey", "light-grey", "amber-night", "violet", "navy" })
            foreach (var compact in new[] { true, false })
            {
                vm.InterfaceTheme = theme; vm.UseCompactInterface = compact;
                await ImGuiDiagnostics.FramesAsync(window, 3);
                Check(ImGuiDiagnostics.FontSize(window) > 10 && ImGuiDiagnostics.Elements(window).Contains("field/InterfaceTheme"),
                    $"CyUI theme {theme}, density {(compact ? "compact" : "comfortable")} renders on the GPU");
                await ImGuiDiagnostics.PointerGestureAsync(window, "section-tab/settings/marketplaces");
                var path = Path.Combine(Output, $"cyui-{theme}-{compact}.png");
                await ImGuiDiagnostics.CaptureAsync(window, path);
                using var capture = SKBitmap.Decode(path);
                CheckSectionContrast(window, capture, "appearance", theme + " selected");
                CheckSectionContrast(window, capture, "marketplaces", theme + " hovered");
            }
        vm.InterfaceTheme = "mid-grey"; vm.UseCompactInterface = true;
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/marketplaces");
        await ImGuiDiagnostics.KeyAsync(window, Key.Up);
        Check(ImGuiDiagnostics.Elements(window).Contains("section-focused/settings/downloads") &&
              ImGuiDiagnostics.Elements(window).Contains("section-selected/settings/marketplaces"),
            "Keyboard focus moves to Downloads without changing the selected marketplace page");
        var marketplacePath = Path.Combine(Output, "marketplaces-keyboard.png");
        await ImGuiDiagnostics.CaptureAsync(window, marketplacePath);
        using (var capture = SKBitmap.Decode(marketplacePath))
            CheckSectionContrast(window, capture, "marketplaces", "Keyboard navigation with selected");
        vm.InterfaceTheme = "light-grey"; vm.UseCompactInterface = true;
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/project-profiles");
        vm.SelectedManagedProjectProfile = vm.ProjectCreationConfigurations.First(c => c.IsBuiltIn);
        await ImGuiDiagnostics.FramesAsync(window, 3);
        await ImGuiDiagnostics.ClickAsync(window, "command/EditManagedProjectProfileCommand");
        var original = vm.ProjectProfileName;
        await ImGuiDiagnostics.ClickAsync(window, "field/ProjectProfileName", horizontal: .8f);
        await ImGuiDiagnostics.KeyAsync(window, Key.A, KeyModifiers.Control);
        await ImGuiDiagnostics.TextAsync(window, "Draft not saved");
        Check(vm.ProjectProfileName == original, "Inspector drafts do not mutate application data before commit");
        await ImGuiDiagnostics.EscapeAsync(window);
        Check(vm.ProjectProfileName == original && vm.IsProjectProfileEditorVisible, "Escape cancels an Inspector edit without closing its parent dialog");
        await ImGuiDiagnostics.ClickAsync(window, "field/ProjectProfileName", horizontal: .8f);
        await ImGuiDiagnostics.KeyAsync(window, Key.A, KeyModifiers.Control);
        await ImGuiDiagnostics.TextAsync(window, "Committed profile");
        await ImGuiDiagnostics.KeyAsync(window, Key.Z, KeyModifiers.Control);
        await ImGuiDiagnostics.KeyAsync(window, Key.Y, KeyModifiers.Control);
        await ImGuiDiagnostics.KeyAsync(window, Key.Tab);
        Check(vm.ProjectProfileName == "Committed profile", "Inspector keeps text Undo/Redo and commits once on keyboard deactivation");
        await ImGuiDiagnostics.CaptureAsync(window, Path.Combine(Output, "cyui-inspector-light.png"));
        await ImGuiDiagnostics.ClickAsync(window, "command/CloseProjectProfileEditorCommand");
        vm.InterfaceLanguage = "Français";
        await ImGuiDiagnostics.ClickAsync(window, "section-tab/settings/appearance");
        await ImGuiDiagnostics.ClickAsync(window, "action/SaveAppearanceSettingsCommand");
        await Task.Delay(100);
        vm.InterfaceLanguage = "English"; vm.InterfaceTheme = "navy";
        await (Task)typeof(MainWindowViewModel).GetMethod("LoadInterfaceAsync", Private)!.Invoke(vm, null)!;
        Check(vm.InterfaceLanguage == "Français" && vm.InterfaceTheme == "light-grey", "CyUI theme and component locale survive settings reload");
        await TestActivityLog(window, vm);
        Check(ImGuiDiagnostics.Elements(window).Contains("logs/FilteredRawLogEntries"), "Raw journals use the native CyUI Diagnostics view");
    }
}
