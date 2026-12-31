namespace WpfAgentInspector.Agent.Diagnostics;

internal readonly record struct LogLine(long Sequence, DateTime Utc, string Text, string Detail, long? StartedAs = null);
