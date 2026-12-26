using ChatTranslated.Utils;
using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal sealed class AssetManager(string directory, HttpClient http, Action<string, string> notify) : IDisposable
{
    private readonly CancellationTokenSource shutdown = new();
    internal readonly Asset[] Model = AssetManifest.MixLid(directory);
    internal readonly Asset Helper = AssetManifest.DeepLx(directory);
    internal volatile Task HelperCheck = Task.CompletedTask;
    private Task current = Task.CompletedTask;
    private bool repairing;

    internal bool Busy => !current.IsCompleted;

    // Called on the UI thread. Queue consent received during the initial disk check.
    internal void Check(bool repair = false)
    {
        if (Busy && (!repair || repairing)) return;
        repairing = repair;
        HelperCheck = QueueCheck(current, () => CheckAsync(Helper, "DeepLX", repair));
        current = Task.WhenAll(HelperCheck, QueueCheck(current, () => CheckModelAsync(repair)));
    }

    private Task QueueCheck(Task previous, Func<Task> check) =>
        Task.Run(async () =>
        {
            try
            {
                await previous.ConfigureAwait(false);
                await check().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Service.pluginLog.Error(ex, "Asset check failed.");
            }
        });

    private async Task CheckModelAsync(bool repair)
    {
        foreach (var asset in Model)
            await CheckAsync(asset, "MixLID", repair).ConfigureAwait(false);
        if (Model.All(a => a.Status == AssetStatus.Ready))
            await LanguageDetector.InitializeAsync(AssetManifest.ModelDirectory(directory)).ConfigureAwait(false);
    }

    private async Task CheckAsync(Asset asset, string title, bool repair)
    {
        var token = shutdown.Token;
        token.ThrowIfCancellationRequested();
        asset.Status = AssetStatus.Checking;
        try
        {
            asset.Status = asset.Verify();
            if (!repair || !asset.NeedsRepair) return;

            token.ThrowIfCancellationRequested();
            asset.Status = AssetStatus.Downloading;
            notify(title, $"Downloading {asset.DisplayName}...");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            await asset.DownloadAsync(http, timeout.Token).ConfigureAwait(false);
            if (asset == Helper) Service.deepLx.OnRepaired();
            asset.Status = AssetStatus.Ready;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            asset.Status = AssetStatus.Failed;
            Service.pluginLog.Warning(ex, $"Failed to prepare {asset.FilePath}");
            if (repair) notify(title, $"Failed to download {asset.Name}. Retry in Assets.");
        }
    }

    public void Dispose()
    {
        shutdown.Cancel();
        current.GetAwaiter().GetResult();
        shutdown.Dispose();
    }
}
