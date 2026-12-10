// Why: Decouples Valve KeyValues (VDF/ACF) text parsing from Steam and Proton discovery rules.

using System.Text;

namespace Kaizen.ProtonPrefixes.Infrastructure.Parsing;

/// <summary>
/// Parses Valve KeyValues (VDF/ACF) text files such as <c>toolmanifest.vdf</c>,
/// <c>compatibilitytool.vdf</c>, and <c>libraryfolders.vdf</c>.
/// </summary>
internal static class VdfParser
{
    /// <summary>
    /// Represents a case-insensitive section node inside a parsed VDF document.
    /// </summary>
    public sealed class VdfSection : Dictionary<string, object>
    {
        public VdfSection() : base(StringComparer.OrdinalIgnoreCase)
        {
        }

        public VdfSection? GetSection(string key)
        {
            return TryGetValue(key, out object? value) && value is VdfSection section ? section : null;
        }

        public string? GetString(string key)
        {
            return TryGetValue(key, out object? value) && value is string text ? text : null;
        }
    }

    public static VdfSection ParseFile(string path)
    {
        string content = File.ReadAllText(path, Encoding.UTF8);
        return Parse(content);
    }

    public static VdfSection Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<Token> tokens = Tokenize(content);
        int index = 0;
        return ParseBlock(tokens, ref index, expectClosingBrace: false);
    }

    private static VdfSection ParseBlock(List<Token> tokens, ref int index, bool expectClosingBrace)
    {
        var section = new VdfSection();

        while (index < tokens.Count)
        {
            Token token = tokens[index];
            if (token.Kind == TokenKind.CloseBrace)
            {
                if (!expectClosingBrace)
                {
                    throw new FormatException("Unexpected '}' in VDF content.");
                }

                index++;
                return section;
            }

            if (token.Kind != TokenKind.Word)
            {
                throw new FormatException($"Unexpected token '{token.Value}' in VDF content.");
            }

            string key = token.Value;
            index++;

            if (index >= tokens.Count)
            {
                throw new FormatException($"Unexpected end of VDF content after key '{key}'.");
            }

            Token next = tokens[index];
            if (next.Kind == TokenKind.OpenBrace)
            {
                index++;
                VdfSection child = ParseBlock(tokens, ref index, expectClosingBrace: true);
                if (section.TryGetValue(key, out object? existing) && existing is VdfSection existingSection)
                {
                    MergeSections(existingSection, child);
                }
                else
                {
                    section[key] = child;
                }
            }
            else if (next.Kind == TokenKind.Word)
            {
                section[key] = next.Value;
                index++;
            }
            else
            {
                throw new FormatException($"Expected value or '{{' after VDF key '{key}'.");
            }
        }

        if (expectClosingBrace)
        {
            throw new FormatException("Unclosed '{' in VDF content.");
        }

        return section;
    }

    private static void MergeSections(VdfSection target, VdfSection source)
    {
        foreach (KeyValuePair<string, object> pair in source)
        {
            if (pair.Value is VdfSection sourceChild &&
                target.TryGetValue(pair.Key, out object? targetValue) &&
                targetValue is VdfSection targetChild)
            {
                MergeSections(targetChild, sourceChild);
            }
            else
            {
                target[pair.Key] = pair.Value;
            }
        }
    }

    private enum TokenKind
    {
        Word,
        OpenBrace,
        CloseBrace
    }

    private readonly record struct Token(TokenKind Kind, string Value);

    private static List<Token> Tokenize(string content)
    {
        var tokens = new List<Token>();
        int i = 0;

        if (content.Length > 0 && (content[0] == '\uFEFF' || content[0] == '\uFFFE'))
        {
            i = 1;
        }

        while (i < content.Length)
        {
            char c = content[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '/' && i + 1 < content.Length && content[i + 1] == '/')
            {
                i += 2;
                while (i < content.Length && content[i] != '\n' && content[i] != '\r')
                {
                    i++;
                }
                continue;
            }

            if (c == '{')
            {
                tokens.Add(new Token(TokenKind.OpenBrace, "{"));
                i++;
                continue;
            }

            if (c == '}')
            {
                tokens.Add(new Token(TokenKind.CloseBrace, "}"));
                i++;
                continue;
            }

            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                bool closed = false;
                while (i < content.Length)
                {
                    char ch = content[i++];
                    if (ch == '"')
                    {
                        closed = true;
                        break;
                    }

                    if (ch == '\\' && i < content.Length)
                    {
                        char escaped = content[i++];
                        sb.Append(escaped switch
                        {
                            'n' => '\n',
                            't' => '\t',
                            'r' => '\r',
                            '\\' => '\\',
                            '"' => '"',
                            '\'' => '\'',
                            _ => escaped
                        });
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }

                if (!closed)
                {
                    throw new FormatException("Unterminated quoted string in VDF content.");
                }

                tokens.Add(new Token(TokenKind.Word, sb.ToString()));
                continue;
            }

            int start = i;
            while (i < content.Length &&
                   !char.IsWhiteSpace(content[i]) &&
                   content[i] != '{' &&
                   content[i] != '}' &&
                   content[i] != '"')
            {
                if (content[i] == '/' && i + 1 < content.Length && content[i + 1] == '/')
                {
                    break;
                }
                i++;
            }

            tokens.Add(new Token(TokenKind.Word, content[start..i]));
        }

        return tokens;
    }
}
