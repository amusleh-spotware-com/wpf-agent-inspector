#if NET
using System.Collections.Concurrent;
using System.Net.Http;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class HttpLog
{
    private const int Capacity = 500;
    private const int MaxAddressLength = 400;

#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif
    private static readonly Queue<HttpExchange> Exchanges = new();
    private static readonly ConcurrentDictionary<Guid, InFlight> Running = new();
    private static long sequence;

    public static DateTime SinceUtc { get; private set; } = DateTime.UtcNow;

    public static void Started(Guid id, HttpRequestMessage request) =>
        Running[id] = new InFlight(request, Append(request.Method.Method + " " + TextScan.Clip(HttpAddress.Redact(request.RequestUri), MaxAddressLength)));

    public static void Failed(HttpRequestMessage request, Exception exception)
    {
        var error = exception is OperationCanceledException ? null : exception.GetType().Name + ": " + exception.Message.Replace('\r', ' ').Replace('\n', ' ');

        foreach (var running in Running.Values.Where(running => ReferenceEquals(running.Request, request)))
            Complete(running.Exchange, null, error);
    }

    public static void Ended(Guid id, int? status)
    {
        if (Running.TryRemove(id, out var running))
            Complete(running.Exchange, status, null);
    }

    public static HttpReading[] Snapshot()
    {
        lock (Gate)
            return [.. Exchanges.Select(static exchange => new HttpReading(exchange, exchange.Outcome))];
    }

    public static void Clear()
    {
        lock (Gate)
        {
            Exchanges.Clear();
            SinceUtc = DateTime.UtcNow;
        }
    }

    public static void Reset()
    {
        Running.Clear();
        Clear();
    }

    private static void Complete(HttpExchange exchange, int? status, string? error)
    {
        lock (Gate)
        {
            if (exchange.Outcome is null)
                exchange.Complete(++sequence, status, error);
        }
    }

    private static HttpExchange Append(string request)
    {
        lock (Gate)
        {
            if (Exchanges.Count >= Capacity)
                Exchanges.Dequeue();

            var exchange = new HttpExchange(++sequence, request);

            Exchanges.Enqueue(exchange);

            return exchange;
        }
    }

    private sealed record InFlight(HttpRequestMessage Request, HttpExchange Exchange);
}
#endif
