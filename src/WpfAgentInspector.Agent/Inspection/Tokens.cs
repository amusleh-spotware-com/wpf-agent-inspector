using System.Text;

namespace WpfAgentInspector.Agent.Inspection;

internal static class Tokens
{
    public static string Normalize(string text)
    {
        var kept = new StringBuilder(text.Length);

        foreach (var letter in text)
        {
            if (letter is not ('-' or '_' or ' '))
                kept.Append(char.ToLowerInvariant(letter));
        }

        return kept.ToString();
    }
}
