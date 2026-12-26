using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal enum AssetStatus { Checking, Ready, Missing, Invalid, Downloading, Failed }

internal sealed record Asset(string FilePath, string Size, string Url, string Hash)
{
    internal volatile AssetStatus Status = AssetStatus.Checking;
    internal string Name => Path.GetFileName(FilePath);
    internal string DisplayName => $"{Name} ({Size})";
    internal bool NeedsRepair => Status is AssetStatus.Missing or AssetStatus.Invalid or AssetStatus.Failed;
    internal bool Matches(Stream file) => Convert.ToHexString(SHA256.HashData(file)) == Hash;

    internal AssetStatus Verify()
    {
        if (!File.Exists(FilePath)) return AssetStatus.Missing;
        using var file = File.OpenRead(FilePath);
        return Matches(file) ? AssetStatus.Ready : AssetStatus.Invalid;
    }

    internal async Task DownloadAsync(HttpClient http, CancellationToken token)
    {
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = Path.Combine(directory.FullName, Path.GetRandomFileName());
        try
        {
            using var source = await http.GetStreamAsync(Url, token).ConfigureAwait(false);
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await source.CopyToAsync(file, token).ConfigureAwait(false);
                file.Position = 0;
                if (!Matches(file)) throw new InvalidDataException($"Checksum mismatch: {Name}");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
