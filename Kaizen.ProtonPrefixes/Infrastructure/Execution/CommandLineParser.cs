// Why: Parses raw user-entered command lines (quotes, escapes, %command%, KEY=VALUE) without invoking a shell.

using System.Text;

namespace Kaizen.ProtonPrefixes.Infrastructure.Execution;

/// <summary>
/// Tokenizes raw command-line strings into individual arguments while preserving quoted strings and escapes.
/// </summary>
public static class CommandLineParser
{
    /// <summary>
    /// Splits a raw command-line string into individual argument tokens using POSIX-like quoting rules.
    /// </summary>
    /// <param name="commandLine">The raw command-line string (for example, <c>gamemoderun %command% "--name=My Game"</c>).</param>
    /// <returns>A read-only list of unquoted argument tokens.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="commandLine"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">Thrown when a quoted string is not properly closed.</exception>
    public static IReadOnlyList<string> SplitArguments(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);

        var tokens = new List<string>();
        var current = new StringBuilder();
        bool inToken = false;
        bool inSingleQuote = false;
        bool inDoubleQuote = false;

        for (int i = 0; i < commandLine.Length; i++)
        {
            char c = commandLine[i];

            if (inSingleQuote)
            {
                if (c == '\'')
                {
                    inSingleQuote = false;
                }
                else
                {
                    current.Append(c);
                }

                continue;
            }

            if (inDoubleQuote)
            {
                if (c == '"')
                {
                    inDoubleQuote = false;
                }
                else if (c == '\\' && i + 1 < commandLine.Length && commandLine[i + 1] is '"' or '\\' or '$' or '`')
                {
                    current.Append(commandLine[++i]);
                }
                else
                {
                    current.Append(c);
                }

                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (inToken)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    inToken = false;
                }

                continue;
            }

            inToken = true;

            if (c == '\'')
            {
                inSingleQuote = true;
            }
            else if (c == '"')
            {
                inDoubleQuote = true;
            }
            else if (c == '\\' && i + 1 < commandLine.Length)
            {
                current.Append(commandLine[++i]);
            }
            else
            {
                current.Append(c);
            }
        }

        if (inSingleQuote || inDoubleQuote)
        {
            throw new FormatException("Unterminated quoted string in command-line arguments.");
        }

        if (inToken)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    internal static bool TryParseEnvironmentAssignment(string token, out string key, out string value)
    {
        key = string.Empty;
        value = string.Empty;

        int eqIdx = token.IndexOf('=');
        if (eqIdx <= 0)
        {
            return false;
        }

        string candidateKey = token[..eqIdx];
        if (!IsValidEnvKey(candidateKey))
        {
            return false;
        }

        key = candidateKey;
        value = token[(eqIdx + 1)..];
        return true;
    }

    private static bool IsValidEnvKey(string key)
    {
        if (string.IsNullOrEmpty(key) || !(char.IsAsciiLetter(key[0]) || key[0] == '_'))
        {
            return false;
        }

        for (int i = 1; i < key.Length; i++)
        {
            char c = key[i];
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return false;
            }
        }

        return true;
    }
}
