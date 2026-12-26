using System.IO;

namespace ChatTranslated.Translate;

/// <summary>
/// All external files downloaded by the plugin. When upgrading, pin the new commit or release,
/// update the displayed sizes and record the uppercase SHA-256 of each exact file served.
/// </summary>
internal static class AssetManifest
{
    // MixLID INT8 model, tokenizer and language labels from the same Hugging Face commit.
    private const string MixLidSource = "https://huggingface.co/kelpc/MixLid-onnx/resolve/b6dfd208ad839f98cab4cbe04a509c140f56dacf/";
    internal const string Graph = "int8.onnx";
    internal const string Tokenizer = "tokenizer.json";
    internal const string Labels = "config.json";

    internal static string ModelDirectory(string root) => Path.Combine(root, "MixLID");

    internal static Asset[] MixLid(string root)
    {
        Asset ModelFile(string name, string size, string sha256) =>
            new(Path.Combine(ModelDirectory(root), name), size, MixLidSource + name, sha256);

        return
        [
            ModelFile(Graph, "143 MB", "1B87C955F3823DEFA88347D16366FBFAD2E7D4DBBDB02D8A173DB12DF668A833"),
            ModelFile(Tokenizer, "34.4 MB", "A919DF3596ECC3DA31343106620DC367DF9B12FB41C4B96E8AD773FAAADE7B5B"),
            ModelFile(Labels, "6.2 KB", "3B953A43661C5B53FDD90CF8382FA1966936D2FAA607563D32F93247CFE7158D"),
        ];
    }

    // DeepLX Windows x64 executable. The launcher checks this same hash before starting it.
    internal const string DeepLxVersion = "v1.3.2";
    private const string DeepLxFile = "deeplx_windows_amd64.exe";
    private const string DeepLxSource = $"https://github.com/OwO-Network/DLX/releases/download/{DeepLxVersion}/{DeepLxFile}";

    internal static Asset DeepLx(string root) =>
        new(Path.Combine(root, "DeepLX", DeepLxVersion, DeepLxFile), "24.5 MiB", DeepLxSource,
            "3F406B499424FC0CC6BC1B0F6AA656625D88F67469C10093E4001B8D7427E9DC");
}
