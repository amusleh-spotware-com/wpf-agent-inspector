using System.ComponentModel;
using System.Dynamic;
using System.Reflection;
using System.Windows;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.Agent.Inspection;

internal sealed record PathWalk(List<string> Lines, object? Value, bool Stopped);

internal static class BindingPathWalk
{
    private const string StopMark = "  <- stops here";

    public static PathWalk Walk(object? source, PropertyPath? path)
    {
        var steps = PathStep.Parse(path?.Path ?? string.Empty);
        var reader = new PathStepReader(path);
        var walk = new PathWalk([], source, source is null);

        for (var index = 0; index < steps.Count && walk is { Stopped: false, Value: { } owner }; index++)
        {
            var hop = Hop(reader, owner, steps[index], index == steps.Count - 1);

            walk.Lines.Add(hop.Text);
            walk = walk with { Value = hop.Value, Stopped = hop.Stopped };
        }

        return walk;
    }

    private static PathHop Hop(PathStepReader reader, object owner, PathStep step, bool last)
    {
        var label = reader.Label(step);

        try
        {
            return reader.Read(owner, step) is { } read
                ? Found(ReferenceEquals(read.Owner, owner) ? label : label + " (of the current item)", read, last)
                : Stop(label + " - " + Missing(owner, reader.Name(step)));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return Stop(label + Reason(exception));
        }
    }

    private static PathHop Found(string label, PathValue read, bool last) => read.Value switch
    {
        null when !last => Stop(label + " = null"),
        { } value when !last => new PathHop(label + " : " + ValueText.TypeName(value.GetType()), value, false),
        var value => new PathHop(label + " = " + ValueText.Format(value) + " : " + ValueText.TypeName(value?.GetType() ?? read.Type), value, false),
    };

    private static PathHop Stop(string text) => new(text + StopMark, null, true);

    private static string Missing(object owner, string name)
    {
        var type = ValueText.TypeName(owner.GetType());

        if (owner is IDynamicMetaObjectProvider)
            return type + " is a dynamic object, whose members this walk cannot read";

        if (owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance) is not null)
            return "a field of " + type + ", and WPF binds only to properties";

        var closest = ClosestNames.Rank(name, TypeDescriptor.GetProperties(owner).Cast<PropertyDescriptor>().Select(static property => property.Name));

        return type + " has no property '" + name + "'" + (closest.Count is 0 ? string.Empty : ", closest: " + string.Join(", ", closest));
    }

    private static string Reason(Exception exception) => exception switch
    {
        TargetInvocationException { InnerException: { } inner } => Reason(inner),
        AgentException agent => " - " + agent.Message,
        _ => " threw " + exception.GetType().Name + ": " + Texts.Clip(exception.Message, 200),
    };

    private sealed record PathHop(string Text, object? Value, bool Stopped);
}
