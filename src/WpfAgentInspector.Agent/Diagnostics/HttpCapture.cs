#if NET
using System.Diagnostics;
using System.Net.Http;

namespace WpfAgentInspector.Agent.Diagnostics;

internal static class HttpCapture
{
    public const string Switch = "System.Net.Http.EnableActivityPropagation";
    public const string Variable = "DOTNET_SYSTEM_NET_HTTP_ENABLEACTIVITYPROPAGATION";
    private const string ListenerName = "HttpHandlerDiagnosticListener";
    private const string RequestEvent = "System.Net.Http.Request";
    private const string ResponseEvent = "System.Net.Http.Response";
    private const string ExceptionEvent = "System.Net.Http.Exception";

    private static IDisposable? listeners;
    private static IDisposable? events;

    public static bool TurnedOff => AppContext.TryGetSwitch(Switch, out var enabled)
        ? !enabled
        : Environment.GetEnvironmentVariable(Variable) is { } value && (value is "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase));

    public static void Install()
    {
        HttpLog.Reset();
        listeners ??= DiagnosticListener.AllListeners.Subscribe(new SafeObserver<DiagnosticListener>(OnListener));
    }

    public static void Uninstall()
    {
        Interlocked.Exchange(ref listeners, null)?.Dispose();
        Interlocked.Exchange(ref events, null)?.Dispose();
        HttpLog.Reset();
    }

    private static void OnListener(DiagnosticListener listener)
    {
        if (listener.Name is ListenerName)
            Interlocked.Exchange(ref events, listener.Subscribe(new SafeObserver<KeyValuePair<string, object?>>(OnEvent), IsRecorded))?.Dispose();
    }

    private static bool IsRecorded(string name) => name is RequestEvent or ResponseEvent or ExceptionEvent;

    private static void OnEvent(KeyValuePair<string, object?> written)
    {
        switch (written)
        {
            case { Key: RequestEvent, Value: { } payload } when Read(payload, "LoggingRequestId") is Guid id && Read(payload, "Request") is HttpRequestMessage request:
                HttpLog.Started(id, request);
                break;
            case { Key: ResponseEvent, Value: { } payload } when Read(payload, "LoggingRequestId") is Guid id:
                HttpLog.Ended(id, Read(payload, "Response") is HttpResponseMessage response ? (int)response.StatusCode : null);
                break;
            case { Key: ExceptionEvent, Value: { } payload } when Read(payload, "Request") is HttpRequestMessage request && Read(payload, "Exception") is Exception exception:
                HttpLog.Failed(request, exception);
                break;
        }
    }

    private static object? Read(object payload, string property) => payload.GetType().GetProperty(property)?.GetValue(payload);
}
#endif
