using System.Text;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.Server.Guard;

internal enum ScriptLanguage
{
    Posix,
    PowerShell,
    Python,
}

internal readonly record struct ShellWord(string Text, string Bare);

internal sealed record ShellCommand(IReadOnlyList<ShellWord> Words, bool Called, string Input = "");

internal sealed partial class ShellScanner(string source, bool posix)
{
    private const string PosixEscapable = "\"\\$`";

    private readonly List<ShellCommand> commands = [];
    private readonly Queue<HereDocument> documents = [];
    private readonly StringBuilder text = new();
    private readonly StringBuilder bare = new();
    private List<ShellWord> words = [];
    private bool inWord;
    private bool discard;
    private bool called;
    private int position;

    private char Escape => posix ? '\\' : '`';

    public static IReadOnlyList<ShellCommand> Commands(string source, ScriptLanguage language) =>
        new ShellScanner(source, language is ScriptLanguage.Posix).Scan();

    private List<ShellCommand> Scan()
    {
        while (position < source.Length)
            position = Next(source[position]);

        EndCommand();

        return commands;
    }

    private int Next(char current) => current switch
    {
        '\'' or '"' => Quoted(current),
        '@' when OpensHereString() => HereString(source[position + 1]),
        '#' when !inWord => EndOfLine(position),
        '<' when posix && HereMark().Match(source, position) is { Success: true } mark => Announce(mark),
        '>' => Redirect(),
        '\n' => NewLine(),
        _ when current == Escape => Escaped(),
        _ => Plain(current),
    };

    private int Plain(char current) => current switch
    {
        ' ' or '\t' or '\r' => Space(),
        ')' => Close(),
        '=' when IsAssigned() => Separate(),
        '{' or '}' when inWord && source[position - 1] is not ')' => Keep(),
        ';' or '|' or '&' or '(' or '{' or '}' => Separate(),
        _ => Keep(),
    };

    private int Keep()
    {
        inWord = true;
        text.Append(source[position]);
        bare.Append(source[position]);

        return position + 1;
    }

    private int Space()
    {
        EndWord();

        return position + 1;
    }

    private int Redirect()
    {
        EndWord();
        discard = true;

        return position + 1;
    }

    private int Separate()
    {
        EndCommand();
        called = source[position] is '&';

        return position + 1;
    }

    private int Close()
    {
        EndCommand();

        return Keep();
    }

    private int Escaped()
    {
        position++;

        if (position >= source.Length)
            return position;

        return source[position] is '\r' or '\n' ? EndOfLine(position) + 1 : Keep();
    }

    private int Quoted(char quote)
    {
        var next = position + 1;

        inWord = true;

        while (next < source.Length && source[next] != quote)
            next = quote is '"' ? DoubleQuoted(next) : Literal(next);

        return next + 1;
    }

    private int DoubleQuoted(int at)
    {
        if (IsSubstitutedDocument(at) && HereMark().Match(source, at) is { Success: true } mark)
            return BodyFrom(EndOfLine(mark.Index + mark.Length) + 1, mark.Groups["delimiter"].Value).Next;

        return Literal(IsEscaped(at) ? at + 1 : at);
    }

    private int Literal(int at)
    {
        text.Append(source[at]);

        return at + 1;
    }

    private bool IsEscaped(int at) =>
        source[at] == Escape && at + 1 < source.Length && (!posix || PosixEscapable.Contains(source[at + 1]));

    private bool IsSubstitutedDocument(int at) =>
        posix && source[at] is '<' && source.AsSpan(position, at - position).Contains("$(", StringComparison.Ordinal);

    private bool OpensHereString() => !posix && source.AsSpan(position + 1) is ['\'' or '"', ..];

    private int HereString(char quote)
    {
        var start = position + 2;
        var end = source.IndexOf(quote is '"' ? "\n\"@" : "\n'@", start, StringComparison.Ordinal);

        inWord = true;
        text.Append(source.AsSpan(start, (end < 0 ? source.Length : end) - start));

        return end < 0 ? source.Length : end + 3;
    }

    private int Announce(Match mark)
    {
        EndWord();
        documents.Enqueue(new HereDocument(mark.Groups["delimiter"].Value, commands.Count));

        return mark.Index + mark.Length;
    }

    private int NewLine()
    {
        EndCommand();

        var next = position + 1;

        while (documents.TryDequeue(out var document))
        {
            var body = BodyFrom(next, document.Delimiter);

            if (document.Owner < commands.Count)
                commands[document.Owner] = commands[document.Owner] with { Input = source[next..body.End] };

            next = body.Next;
        }

        return next;
    }

    private HereBody BodyFrom(int start, string delimiter)
    {
        for (var line = start; line < source.Length; line = EndOfLine(line) + 1)
        {
            var end = EndOfLine(line);

            if (source.AsSpan(line, end - line).Trim().SequenceEqual(delimiter))
                return new HereBody(line, Math.Min(end + 1, source.Length));
        }

        return new HereBody(source.Length, source.Length);
    }

    private int EndOfLine(int from) => source.IndexOf('\n', from) is >= 0 and var end ? end : source.Length;

    private bool IsAssigned() =>
        !posix && words.Count < 2 && (words.Count > 0 ? words[0].Bare : bare.ToString()) is ['$' or '[', ..];

    private void EndWord()
    {
        if (!inWord)
            return;

        if (!discard)
            words.Add(new ShellWord(text.ToString(), bare.ToString()));

        text.Clear();
        bare.Clear();
        inWord = false;
        discard = false;
    }

    private void EndCommand()
    {
        EndWord();

        if (words.Count > 0)
            commands.Add(new ShellCommand(words, called));

        words = [];
        discard = false;
        called = false;
    }

    [GeneratedRegex(@"\G<<-?[ \t]*\\?(?<quote>['""]?)(?<delimiter>[A-Za-z_]\w*)\k<quote>", RegexOptions.CultureInvariant)]
    private static partial Regex HereMark();

    private readonly record struct HereDocument(string Delimiter, int Owner);

    private readonly record struct HereBody(int End, int Next);
}
