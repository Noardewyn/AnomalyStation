using System.IO;
using System.Threading;
using Anomaly.Net;

namespace Anomaly.Server;

/// <summary>
/// Applies the settings a running server can change (now only <see cref="ServerConfig.NetworkTimeoutSeconds"/>) from its config file:
/// every few seconds it looks at the file's write time and, when it changed, parses the file and the command line again as at the
/// start. A file that no longer parses is reported and changes nothing; every other setting still waits for a restart.
/// </summary>
public sealed class ConfigWatch : IDisposable
{
    private readonly string[] _args;
    private readonly string _file;
    private readonly LiteNetServerTransport _transport;
    private readonly TextWriter _out;
    private readonly Timer _timer;
    private DateTime _seen;
    private int _busy;

    public ConfigWatch(string[] args, ServerConfig config, LiteNetServerTransport transport, TextWriter output, TimeSpan every)
    {
        _args = args;
        _file = config.ConfigFile;
        _transport = transport;
        _out = output;
        _seen = WriteTime();
        _timer = new Timer(_ => Check(), null, every, every);
    }

    /// <summary>Re-reads the file if it was written since the last look; also the tests' way in.</summary>
    public void Check()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
            return;
        try
        {
            DateTime written = WriteTime();
            if (written == _seen)
                return;
            _seen = written;
            ServerConfig config = ServerConfig.Parse(_args, path => File.Exists(path) ? File.ReadAllText(path) : null, out string error, () => 0);
            if (config == null)
            {
                _out.WriteLine($"config: {_file} changed but was not applied: {error ?? "it does not parse"}");
                return;
            }
            int timeoutMs = config.NetworkTimeoutSeconds * 1000;
            if (timeoutMs != _transport.DisconnectTimeoutMs)
            {
                _transport.DisconnectTimeoutMs = timeoutMs;
                _out.WriteLine($"config: NETWORK_TIMEOUT is now {config.NetworkTimeoutSeconds} s");
            }
        }
        catch (IOException e)
        {
            _out.WriteLine($"config: could not read {_file}: {e.Message}");
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private DateTime WriteTime() => File.Exists(_file) ? File.GetLastWriteTimeUtc(_file) : DateTime.MinValue;

    public void Dispose() => _timer.Dispose();
}
