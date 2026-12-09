using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// A host seam, not tg code: tg's /datum/http_request sends through rust-g's HTTP (rustg_http_request_fire_and_forget and
// rustg_http_request_blocking, __DEFINES/rust_g.dm), which is not translated (rules 13); the server sends a fire-and-forget request (the admin
// help's Discord webhook) off the world's thread, and answers a blocking one (the VPN lookup of ipintel.dm) from a request it made off the
// world's thread before the login (ipintel_prefetch_url), so the world never waits for the network. A world without one (the Core tests) sends nothing, as a server without rust-g's HTTP.

/// <summary>The HTTP requests a host sends for its world.</summary>
public interface IHttpRequests
{
    /// <summary>rust-g's fire-and-forget request: <paramref name="headers"/> is tg's JSON object of headers, or "".</summary>
    void FireAndForget(string method, string url, string body, string headers);

    /// <summary>
    /// rust-g's blocking request: the answer is rust-g's text, the JSON <c>{"status_code":..., "headers":{...}, "body":"..."}</c> of a response, or the
    /// text of the error when none came; <paramref name="options"/> is tg's JSON (<c>timeout_seconds</c>, the output file that is not honoured).
    /// A host answers it without waiting on the network (from a lookup it made earlier), or the world waits for as long as the host takes.
    /// </summary>
    string RequestBlocking(string method, string url, string body, string headers, string options);
}

/// <summary>The world's HTTP requests (none by default).</summary>
public static class HttpSeam
{
    /// <summary>Installs the world's HTTP sender (the host, before the boot; null removes it).</summary>
    public static void Install(World world, IHttpRequests requests)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.GetExtension(static _ => new Holder()).Requests = requests;
    }

    /// <summary>The current world's HTTP sender, or null.</summary>
    public static IHttpRequests Current => World.CurrentOrNull?.GetExtension(static _ => new Holder()).Requests;

    private sealed class Holder
    {
        internal IHttpRequests Requests;
    }
}
