using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Tasks;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server;

// The VPN lookup of tg's login check (ipintel.dm) is an HTTP request that can take seconds. The world must not wait for it, so the host makes it on a
// worker thread when the connection is accepted and holds the session's Join back until it is done; the world's blocking request then reads the
// answer from here (HostHttp). An answer, a failed one too, is kept for a minute, so reconnects from the address do not ask the service again.
public sealed partial class ServerHost
{
    private static readonly TimeSpan IpIntelAnswerLife = TimeSpan.FromMinutes(1);

    private sealed record IntelLookup(Task<string> Task, DateTime Started);

    private IHttpRequests _ownHttp;
    private readonly ConcurrentDictionary<string, IntelLookup> _intelLookups = new(StringComparer.Ordinal);
    private readonly List<(Session Session, string Key, Task Lookup)> _pendingJoins = new();
    private DateTime _intelMinute;
    private int _intelStartedThisMinute;

    // The lookup the login of a key from an address will need, started now: null when none is needed (VPN checks are off, the key is an admin or
    // whitelisted, the intel is known from this run, the database or the last minute) or the limit of lookups a minute is reached.
    private Task<string> IpIntelLookup(string ckey, string address)
    {
        if (_db == null || address == null)
            return null;
        string url;
        double cacheDays, rateMinute;
        using (World.Enter())
        {
            if (GLOB.admin_datums[ckey] != null || Dm.truthy(GLOB.deadmins[ckey]))
                return null;
            url = ipintel_prefetch_url(address, out cacheDays, out rateMinute);
        }
        if (url == null)
            return null;
        DateTime now = DateTime.UtcNow;
        if (_intelLookups.TryGetValue(url, out IntelLookup known) && now - known.Started < IpIntelAnswerLife)
            return known.Task.IsCompleted ? null : known.Task;
        if (_db.IpIntelWhitelisted(ckey) == true || _db.IpIntelCached(address, cacheDays) != null)
            return null;
        if (now - _intelMinute >= TimeSpan.FromMinutes(1))
        {
            _intelMinute = now;
            _intelStartedThisMinute = 0;
        }
        if (_intelStartedThisMinute >= rateMinute)
            return null;
        _intelStartedThisMinute++;
        foreach (KeyValuePair<string, IntelLookup> old in _intelLookups)
            if (now - old.Value.Started >= IpIntelAnswerLife && old.Value.Task.IsCompleted)
                _intelLookups.TryRemove(old.Key, out _);
        IHttpRequests sender = HttpRequests ?? _ownHttp;
        var lookup = new IntelLookup(Task.Run(() =>
        {
            try
            {
                return sender.RequestBlocking("get", url, "", "", "{}");
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                return "Proc error: " + e.Message;
            }
        }), now);
        _intelLookups[url] = lookup;
        return lookup.Task;
    }

    // The answer of the lookup the world's blocking request asks for (it is recorded by the caller).
    private string IpIntelAnswer(string url)
        => _intelLookups.TryGetValue(url, out IntelLookup lookup) && lookup.Task.IsCompletedSuccessfully ? lookup.Task.Result : "Proc error: no lookup of this address was made";

    // A session whose lookup is done joins the world; one that dropped meanwhile or waits between rounds (its join comes with the round's) does not.
    private void ReleasePendingJoins()
    {
        if (_pendingJoins.Count == 0)
            return;
        var waiting = new List<(Session Session, string Key, Task Lookup)>();
        foreach ((Session s, string key, Task lookup) in _pendingJoins)
        {
            if (s.State != SessionState.Joining || _waiting.Contains(s))
                continue;
            if (!lookup.IsCompleted)
            {
                waiting.Add((s, key, lookup));
                continue;
            }
            _queue.Enqueue(new QueuedCommand(World.Tick + 1, s.Ordinal, QueuedCommand.JoinSeq, CommandKind.Join, key, WaitsForLoad: s.WaitsForLoad));
            _out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"join #{s.Ordinal} {key} at tick {World.Tick} (after its VPN lookup)"));
        }
        _pendingJoins.Clear();
        _pendingJoins.AddRange(waiting);
    }
}
