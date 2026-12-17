namespace CyEngineHub.Desktop.ViewModels;

// Stable storage keys are kept separate from their user-facing labels.
public sealed record MarketplaceCompressionChoice(string StorageMode, string Label, string Description)
{
    public string DisplayLabel => Format(StorageMode, Label);

    internal static string Format(string mode, string label) => mode switch
    {
        "Uncompressed" => "Dossier sans compression",
        "ZipStore" => "ZIP sans compression",
        _ => "ZIP · " + label,
    };

    public static IReadOnlyList<MarketplaceCompressionChoice> AllOptions { get; } =
    [
        new("Uncompressed", "Non compressé", "Fichiers directement accessibles dans le dossier"),
        new("ZipStore", "Stockage", "Fichiers regroupés dans une archive ZIP sans réduire leur taille"),
        new("ZipFastest", "Rapide", "Priorité à la vitesse"),
        new("ZipBalanced", "Moyen", "Équilibre vitesse et taille"),
        new("ZipHigh", "Élevé", "Réduction de taille renforcée"),
        new("ZipUltra", "Ultra", "Taille minimale, plus lent"),
    ];
}
