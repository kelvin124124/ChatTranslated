using ChatTranslated.Utils;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal static class AssetManager
{
    private static CancellationTokenSource cancel = new();
    private static Task work = Task.CompletedTask;

    internal static bool Busy => !work.IsCompleted;

    // Downloads what is missing, then loads MixLID and starts DeepLX.
    internal static void Start(bool redownload = false)
    {
        if (!Service.configuration.UseLocalAssets || Busy) return;
        work = Task.Run(async () =>
        {
            try
            {
                foreach (var asset in AssetManifest.MixLid) await DownloadAsync(asset, redownload).ConfigureAwait(false);
                LanguageDetector.Load();
                await DownloadAsync(AssetManifest.DeepLx, redownload).ConfigureAwait(false);
                DeepLxTranslate.Start();
            }
            catch (Exception ex)
            {
                Service.pluginLog.Error(ex, "MixLID or DeepLX could not start.");
            }
        });
    }

    internal static void Stop()
    {
        cancel.Cancel();
        work.Wait();
        cancel = new CancellationTokenSource();
        DeepLxTranslate.Stop();
        LanguageDetector.Unload();
    }

    // Unload first, because files in use cannot be replaced.
    internal static void Redownload()
    {
        Stop();
        Start(redownload: true);
    }

    private static async Task DownloadAsync(Asset asset, bool redownload)
    {
        if (asset.Exists && !redownload) return;

        Plugin.OutputChatLine($"Downloading {asset.DisplayName}...");
        Directory.CreateDirectory(Path.GetDirectoryName(asset.FilePath)!);
        var temp = asset.FilePath + ".tmp";
        await using (var file = File.Create(temp))
        {
            await using var source = await TranslationHandler.HttpClient.GetStreamAsync(asset.Url, cancel.Token).ConfigureAwait(false);
            await source.CopyToAsync(file, cancel.Token).ConfigureAwait(false);
            file.Position = 0;
            if (Convert.ToHexString(SHA256.HashData(file)) != asset.Sha256)
                throw new InvalidDataException($"Checksum mismatch: {asset.DisplayName}");
        }
        File.Move(temp, asset.FilePath, overwrite: true);
    }
}
