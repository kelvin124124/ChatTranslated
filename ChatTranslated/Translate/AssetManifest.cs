using ChatTranslated.Utils;
using System.IO;

namespace ChatTranslated.Translate;

internal sealed record Asset(string RelativePath, string DisplayName, string Url, string Sha256)
{
    internal string FilePath => Path.Combine(Service.pluginInterface.ConfigDirectory.FullName, RelativePath);
    internal bool Exists => File.Exists(FilePath);
}

// Download links and SHA-256 checksums. A new version needs a new folder.
internal static class AssetManifest
{
    internal static readonly Asset[] MixLid =
    [
        new("MixLID/7108cfd1/int8.ort", "int8.ort (143 MB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/7108cfd105862c6556f28da5065e1c52c3fa9c4c/int8.ort",
            "9A4F2583EE4BC5742D7FB432F6D64DDC8FE9CB92684ACDDB06EB21B3748A8DBA"),
        new("MixLID/7108cfd1/tokenizer.json", "tokenizer.json (34.4 MB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/7108cfd105862c6556f28da5065e1c52c3fa9c4c/tokenizer.json",
            "A919DF3596ECC3DA31343106620DC367DF9B12FB41C4B96E8AD773FAAADE7B5B"),
        new("MixLID/7108cfd1/config.json", "config.json (6.2 KB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/7108cfd105862c6556f28da5065e1c52c3fa9c4c/config.json",
            "3B953A43661C5B53FDD90CF8382FA1966936D2FAA607563D32F93247CFE7158D"),
    ];

    internal static readonly Asset DeepLx =
        new("DeepLX/v1.3.3/deeplx_windows_amd64.exe", "DeepLX v1.3.3 (24.5 MiB)",
            "https://github.com/OwO-Network/DLX/releases/download/v1.3.3/deeplx_windows_amd64.exe",
            "78C2D8D9B57E6D98DFE21B161EB36D99B9DB49106244BA5AE34DB6D6D4BD44CD");
}
