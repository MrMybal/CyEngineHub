using System.Globalization;
using System.Runtime.CompilerServices;
using CyEngineHub.Fab.Storage;
using Gui = Hexa.NET.ImGui.ImGui;

namespace CyEngineHub.Desktop.ImGui;

internal sealed partial class ImGuiWorkspace
{
    private readonly ConditionalWeakTable<object, LibraryUsage> _usage = new();
    private static readonly SemaphoreSlim LibraryScanSlots = new(2);

    private sealed class LibraryUsage
    {
        private string? _path;
        private Action? _cancel;
        private long _lastDraw;
        public long? UsedBytes { get; private set; }
        public string Message { get; private set; } = "";
        public bool Busy => _cancel != null;

        public void Observe(string path, bool refresh = false)
        {
            var now = Environment.TickCount64;
            var reopened = now - _lastDraw > 5000;
            _lastDraw = now;
            if (path == _path && !refresh && (!reopened || Busy)) return;
            _path = path;
            _cancel?.Invoke();
            _cancel = null;
            UsedBytes = null;
            if (!Path.IsPathFullyQualified(path))
            {
                Message = "Indiquez le chemin complet de la bibliothèque.";
                return;
            }
            Message = "Mesure en cours…";
            _ = MeasureAsync(path);
        }

        private async Task MeasureAsync(string path)
        {
            using (var pending = new CancellationTokenSource())
            {
                _cancel = pending.Cancel;
                var token = pending.Token;
                try
                {
                    await Task.Delay(500, token).ConfigureAwait(true);
                    await LibraryScanSlots.WaitAsync(token).ConfigureAwait(true);
                    try
                    {
                        var bytes = await Task.Run(() => MarketplaceStorageRouter.MeasureLibrary(path, token), token).ConfigureAwait(true);
                        if (!token.IsCancellationRequested) UsedBytes = bytes;
                    }
                    finally { LibraryScanSlots.Release(); }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or OverflowException)
                {
                    if (!token.IsCancellationRequested)
                        Message = e is DirectoryNotFoundException or FileNotFoundException ? "Dossier introuvable" : "Mesure indisponible";
                }
                finally { if (!token.IsCancellationRequested) _cancel = null; }
            }
        }
    }

    private void DrawLibraryUsage(object row, string path, string quota)
    {
        var usage = _usage.GetOrCreateValue(row);
        path = path.Trim();
        usage.Observe(path);
        Gui.BeginDisabled(usage.Busy);
        if (Gui.SmallButton("Mesurer")) usage.Observe(path, true);
        Gui.EndDisabled();
        Gui.SameLine();
        if (usage.UsedBytes is { } bytes)
        {
            var valid = double.TryParse(quota.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var gib)
                && gib is >= 0 and <= 1048576 || string.IsNullOrWhiteSpace(quota);
            var limit = valid && gib > 0 ? gib * 1073741824d : 0;
            var size = bytes switch
            {
                >= 1073741824 => $"{bytes / 1073741824d:N2} Gio",
                >= 1048576 => $"{bytes / 1048576d:N1} Mio",
                >= 1024 => $"{bytes / 1024d:N1} Kio",
                _ => $"{bytes:N0} o"
            };
            var percent = bytes > 0 && bytes < limit / 100 ? "< 1 %" : $"{100 * bytes / limit:N0} %";
            var capacity = !valid ? "· quota invalide" : limit > 0 ? $"sur {gib:0.##} Gio   ·   {percent}" : "· sans quota";
            Gui.PushStyleColor(Hexa.NET.ImGui.ImGuiCol.Text, !valid || limit > 0 && bytes >= limit ? ImGuiTheme.Warning : ImGuiTheme.AccentLabel);
            Gui.TextUnformatted($"Espace utilisé   {size} {capacity}");
            Gui.PopStyleColor();
            Record("library-used/" + bytes);
            if (Gui.IsItemHovered()) Gui.SetTooltip("Tous les fichiers de ce dossier comptent dans le quota. Les liens ne sont pas suivis.");
        }
        else Gui.TextColored(usage.Busy ? ImGuiTheme.Muted : ImGuiTheme.Warning, usage.Message);
        Gui.Spacing();
    }
}
