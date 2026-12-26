using ChatTranslated.Utils;
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ChatTranslated.Translate;

internal sealed class DeepLxClient(Asset helper) : IDisposable
{
    private readonly Lock gate = new();
    private readonly CancellationTokenSource shutdown = new();
    private readonly HttpClient local = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };
    private readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private Task<Uri>? startup;
    private Process? process;
    private DateTime retryAfter;

    internal bool IsStopping => shutdown.IsCancellationRequested;

    internal void OnRepaired()
    {
        lock (gate) retryAfter = default;
    }

    internal async Task<string> TranslateAsync(string text, string target)
    {
        await Service.assets.HelperCheck.ConfigureAwait(false);
        Task<Uri> ready;
        lock (gate)
        {
            shutdown.Token.ThrowIfCancellationRequested();
            if (startup == null || startup.IsCompleted && process is not { HasExited: false }
                && DateTime.UtcNow >= retryAfter)
            {
                // Keep hashing and process creation off the framework thread, even on a cache hit.
                startup = Task.Run(StartAsync);
            }
            ready = startup;
        }

        var endpoint = await ready.ConfigureAwait(false);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) },
            Content = JsonContent.Create(new { text, target_lang = target })
        };
        using var json = await TranslationHandler.SendJsonAsync(request, local, shutdown.Token).ConfigureAwait(false);
        return TranslationHandler.RequireTranslatedText(json.RootElement.GetProperty("data"));
    }

    private async Task<Uri> StartAsync()
    {
        try
        {
            return await WaitForServerAsync(Launch()).ConfigureAwait(false);
        }
        catch
        {
            lock (gate)
            {
                retryAfter = DateTime.UtcNow.AddMinutes(1);
                StopProcess();
            }
            throw;
        }
    }

    private int Launch()
    {
        shutdown.Token.ThrowIfCancellationRequested();
        var path = helper.FilePath;
        // Keep the verified executable open without write/delete sharing until launch.
        using var file = File.OpenRead(path);
        if (!helper.Matches(file)) throw new InvalidDataException("DeepLX checksum mismatch.");
        var port = GetAvailablePort();
        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(path)!,
            ArgumentList = { "-ip", "127.0.0.1", "-port", port.ToString() }
        };
        info.Environment["TOKEN"] = token;
        info.Environment.Remove("DL_SESSION");
        info.Environment.Remove("PROXY");

        lock (gate)
        {
            shutdown.Token.ThrowIfCancellationRequested();
            StopProcess();
            process = Process.Start(info) ?? throw new InvalidOperationException("Could not start DeepLX.");
        }
        return port;
    }

    private async Task<Uri> WaitForServerAsync(int port)
    {
        var address = new Uri($"http://127.0.0.1:{port}/");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            timeout.Token.ThrowIfCancellationRequested();
            lock (gate)
            {
                shutdown.Token.ThrowIfCancellationRequested();
                if (process is not { HasExited: false }) throw new InvalidOperationException("DeepLX exited during startup.");
            }
            try
            {
                var body = await local.GetStringAsync(address, timeout.Token).ConfigureAwait(false);
                if (!body.Contains("DLX Translation API", StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected DeepLX server response.");
                return new Uri(address, "translate");
            }
            catch (HttpRequestException ex) when (ex.InnerException is SocketException)
            {
                // The helper has not bound its listener yet.
            }
            await Task.Delay(100, timeout.Token).ConfigureAwait(false);
        }
    }

    private static int GetAvailablePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void StopProcess()
    {
        if (process == null) return;
        try
        {
            if (!process.HasExited) process.Kill();
        }
        catch (Exception ex)
        {
            Service.pluginLog.Warning($"Could not stop DeepLX: {ex.Message}");
        }
        finally
        {
            process.Dispose();
            process = null;
        }
    }

    public void Dispose()
    {
        shutdown.Cancel();
        lock (gate) StopProcess();
        local.Dispose();
    }
}
