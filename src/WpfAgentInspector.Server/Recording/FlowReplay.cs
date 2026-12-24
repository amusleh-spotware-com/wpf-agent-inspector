using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.Server.Recording;

internal static class FlowReplay
{
    public static async Task<string> RunAsync(IReadOnlyList<RecordedStep> steps, Func<RecordedStep, Task<AgentReply>> send)
    {
        for (var index = 0; index < steps.Count; index++)
        {
            if (await FailureAsync(steps[index], send).ConfigureAwait(false) is { } failure)
                return string.Create(CultureInfo.InvariantCulture, $"FAIL step {index + 1} of {steps.Count}: {steps[index].Render()} - {failure}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"PASS {steps.Count} steps");
    }

    private static async Task<string?> FailureAsync(RecordedStep step, Func<RecordedStep, Task<AgentReply>> send)
    {
        if (step.Blocker is { } blocker)
            return blocker + "\nremedy: do this step by hand; the steps after it did not run";

        try
        {
            var reply = await send(step).ConfigureAwait(false);

            return StepBuilder.Succeeded(reply) ? null : reply.Text;
        }
        catch (ServerException exception)
        {
            return exception.Render();
        }
        catch (TimeoutException exception)
        {
            return exception.Message;
        }
    }
}
