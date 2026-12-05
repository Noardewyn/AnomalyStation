using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>A download the guidebook stops at once (the wiki asked it to slow down, the total cap is reached): the message says why.</summary>
public sealed class WikiStopException : Exception
{
    public WikiStopException(string message) : base(message) { }
}

/// <summary>
/// The guidebook's only way to the network (docs/ai/specs/guidebook.md, "Downloading"): GET requests over HTTPS to the /tg/station wiki's host
/// and nowhere else. A redirect is followed only when it stays on that host over HTTPS; every response has a size cap and every request counts
/// towards <see cref="TotalCap"/>; at most <see cref="MaxInFlight"/> requests are under way and their starts are at least
/// <see cref="Spacing"/> apart, so the wiki sees a few requests a second. A generic User-Agent names the client and nothing about the player.
/// The <see cref="HttpMessageHandler"/> is the tests' seam: they answer from fixtures and nothing goes to the network.
/// </summary>
public sealed class WikiClient : IDisposable
{
    public const string Host = "wiki.tgstation13.org";
    public const string UserAgent = "AnomalyStation-Guidebook/1.0";
    public static readonly Uri Api = new("https://" + Host + "/api.php");

    public const int MaxInFlight = 2;
    public static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(250);
    public const int MaxRedirects = 3;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    /// <summary>All the responses of one download together.</summary>
    public const long TotalCap = 256L * 1024 * 1024;

    private readonly HttpClient _http;
    private readonly TimeSpan _spacing;
    private readonly long _totalCap;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _slots = new(MaxInFlight, MaxInFlight);
    private readonly object _gate = new();
    private DateTime _nextStart = DateTime.MinValue;
    private long _received;

    /// <param name="handler">null: the network (no automatic redirects, no cookies); a test's handler otherwise.</param>
    /// <param name="spacing">The least time between two requests' starts; null: <see cref="Spacing"/>.</param>
    /// <param name="totalCap">The cap on all the responses together; null: <see cref="TotalCap"/>.</param>
    /// <param name="timeout">How long one request may take, its body included; null: <see cref="Timeout"/>.</param>
    public WikiClient(HttpMessageHandler handler = null, TimeSpan? spacing = null, long? totalCap = null, TimeSpan? timeout = null)
    {
        handler ??= new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.All };
        _http = new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan }; // each request's own deadline covers its body too (GetAsync)
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        _spacing = spacing ?? Spacing;
        _totalCap = totalCap ?? TotalCap;
        _timeout = timeout ?? Timeout;
    }

    /// <summary>The bytes received so far.</summary>
    public long Received => Interlocked.Read(ref _received);

    /// <summary>Whether the guidebook may fetch <paramref name="uri"/>: HTTPS, the wiki's host, its default port, no user name in it.</summary>
    public static bool Allowed(Uri uri) =>
        uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase)
        && uri.IsDefaultPort && uri.UserInfo.Length == 0;

    /// <summary>
    /// The body of <paramref name="uri"/>, at most <paramref name="maxBytes"/> long. Throws <see cref="HttpRequestException"/> (or
    /// <see cref="IOException"/>, <see cref="TimeoutException"/>) when this one request fails, and <see cref="WikiStopException"/> when the whole
    /// download must stop. Each request (each redirect's too) has its own deadline, its body included: a server that sends the headers and then
    /// stalls fails the request as timed out instead of holding a slot. <paramref name="cancel"/> (the player's Cancel) cancels as such.
    /// </summary>
    public async Task<byte[]> GetAsync(Uri uri, int maxBytes, CancellationToken cancel)
    {
        for (int hop = 0; ; hop++)
        {
            if (!Allowed(uri))
                throw new HttpRequestException("refused: " + (hop == 0 ? "not the wiki's address" : "a redirect off the wiki") + $" ({uri})");
            await _slots.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                await WaitForTurn(cancel).ConfigureAwait(false);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                deadline.CancelAfter(_timeout);
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
                    int status = (int)response.StatusCode;
                    if (status is >= 300 and < 400)
                    {
                        if (hop >= MaxRedirects || response.Headers.Location is not Uri location)
                            throw new HttpRequestException($"too many redirects or none named ({uri})");
                        uri = location.IsAbsoluteUri ? location : new Uri(uri, location);
                        continue;
                    }
                    if (status is 429 or 503)
                        throw new WikiStopException($"the wiki asked to slow down (HTTP {status}); try again later");
                    if (!response.IsSuccessStatusCode)
                        throw new HttpRequestException($"HTTP {status}", null, response.StatusCode);
                    if (response.Content.Headers.ContentLength is long length && length > maxBytes)
                        throw new HttpRequestException($"too large ({length} bytes, at most {maxBytes})");
                    await using Stream body = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
                    return await ReadCapped(body, maxBytes, deadline.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
                {
                    throw new TimeoutException($"timed out after {_timeout.TotalSeconds:0.#} s ({uri})");
                }
            }
            finally
            {
                _slots.Release();
            }
        }
    }

    // the request's start, at least the spacing after the one before
    private Task WaitForTurn(CancellationToken cancel)
    {
        TimeSpan wait;
        lock (_gate)
        {
            DateTime now = DateTime.UtcNow, start = now > _nextStart ? now : _nextStart;
            _nextStart = start + _spacing;
            wait = start - now;
        }
        return wait > TimeSpan.Zero ? Task.Delay(wait, cancel) : Task.CompletedTask;
    }

    private async Task<byte[]> ReadCapped(Stream body, int maxBytes, CancellationToken cancel)
    {
        var buffer = new byte[81920];
        using var output = new MemoryStream();
        int n;
        while ((n = await body.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
        {
            if (output.Length + n > maxBytes)
                throw new HttpRequestException($"too large (over {maxBytes} bytes)");
            if (Interlocked.Add(ref _received, n) > _totalCap)
                throw new WikiStopException($"the download passed its cap of {_totalCap / (1024 * 1024)} MiB");
            output.Write(buffer, 0, n);
        }
        return output.ToArray();
    }

    public void Dispose()
    {
        _http.Dispose();
        _slots.Dispose();
    }
}
