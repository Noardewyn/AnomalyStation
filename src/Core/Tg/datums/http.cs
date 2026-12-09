// Translated from tgstation (snapshot 1d99bd7f): code/datums/http.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (the admin help's Discord webhook and the VPN lookup): prepare, fire_and_forget, execute_blocking (the VPN lookup of ipintel.dm), build_options
// and into_response, rust-g's request through the host's HttpSeam. Not translated: the async request (begin_async, is_complete): nothing ported
// polls for an answer.

// tg: code/datums/http.dm:88
[DmPath("/datum/http_response")]
public partial class datum_http_response : datum
{
    public object status_code;
    public object body;
    public DmList headers;
    public float errored = 0;
    public object error;
}

// tg: code/datums/http.dm:1
public partial class datum_http_request : datum
{
    // tg: code/datums/http.dm:17
    public virtual void prepare(object method = null, object url = null, object body = null, DmList headers = null, object output_file = null, object timeout_seconds = null)
    {
        body ??= "";
        object encoded_headers;
        if (!Dm.truthy(Dm.length(headers)))
            encoded_headers = "";
        else
            encoded_headers = Dm.json_encode(headers);

        this.method = method;
        this.url = url;
        this.body = body;
        this.headers = encoded_headers;
        this.output_file = output_file;
        this.timeout_seconds = timeout_seconds;
    }

    // tg: code/datums/http.dm:30
    public virtual void fire_and_forget()
    {
        // rustg_http_request_fire_and_forget(method, url, body, headers, build_options()): the host's HttpSeam, which answers "ok"
        IHttpRequests requests = HttpSeam.Current;
        if (requests == null)
            return; // no HTTP in this world (rust-g's HTTP is the host's)
        requests.FireAndForget(Dm.str(method), Dm.str(url), Dm.str(body), Dm.str(headers));
    }

    // tg: code/datums/http.dm:35
    public virtual void execute_blocking()
    {
        // rustg_http_request_blocking(method, url, body, headers, build_options()): the host's HttpSeam; a world without one has no HTTP
        IHttpRequests requests = HttpSeam.Current;
        _raw_response = requests == null ? "Proc error: this world has no HTTP" : requests.RequestBlocking(Dm.str(method), Dm.str(url), Dm.str(body), Dm.str(headers), build_options());
    }

    // tg: code/datums/http.dm:75
    public virtual datum_http_response into_response()
    {
        var response = Dm.@new<datum_http_response>();

        try
        {
            DmList response_data = Dm.json_decode(_raw_response) as DmList;
            if (response_data == null)
                throw new DmRuntimeException("not a response");
            response.status_code = response_data["status_code"];
            response.headers = response_data["headers"] as DmList;
            response.body = response_data["body"];
        }
        catch (DmRuntimeException)
        {
            response.errored = TRUE;
            response.error = _raw_response;
        }

        return response;
    }

    // tg: code/datums/http.dm:50
    public virtual string build_options()
    {
        return Dm.json_encode(Dm.list(
            Dm.kv("output_filename", Dm.truthy(output_file) ? output_file : null),
            Dm.kv("body_filename", null),
            Dm.kv("timeout_seconds", Dm.truthy(timeout_seconds) ? timeout_seconds : null)));
    }
}
