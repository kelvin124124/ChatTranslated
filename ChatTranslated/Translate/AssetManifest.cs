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
        new("MixLID/74f1073d/int8.onnx", "int8.onnx (1.3 MB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/74f1073dcbad7840fbb36c90c06464ee75eea4a9/int8.onnx",
            "D034971EA2666DC3A6713EEC1E642EDFD727F23F7C9536226F9201BEB0090192"),
        new("MixLID/74f1073d/int8.onnx.data", "int8.onnx.data (142 MB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/74f1073dcbad7840fbb36c90c06464ee75eea4a9/int8.onnx.data",
            "1B4043853089107D27267DC5F33053BDE5E59335218DA15561F3C0ADDFC96EF0"),
        new("MixLID/74f1073d/tokenizer.json", "tokenizer.json (34.4 MB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/74f1073dcbad7840fbb36c90c06464ee75eea4a9/tokenizer.json",
            "A919DF3596ECC3DA31343106620DC367DF9B12FB41C4B96E8AD773FAAADE7B5B"),
        new("MixLID/74f1073d/config.json", "config.json (6.2 KB)",
            "https://huggingface.co/kelpc/MixLid-onnx/resolve/74f1073dcbad7840fbb36c90c06464ee75eea4a9/config.json",
            "3B953A43661C5B53FDD90CF8382FA1966936D2FAA607563D32F93247CFE7158D"),
    ];

    internal static readonly Asset DeepLx =
        new("DeepLX/v1.3.3/deeplx_windows_amd64.exe", "DeepLX v1.3.3 (24.5 MiB)",
            "https://github.com/OwO-Network/DLX/releases/download/v1.3.3/deeplx_windows_amd64.exe",
            "78C2D8D9B57E6D98DFE21B161EB36D99B9DB49106244BA5AE34DB6D6D4BD44CD");
}
