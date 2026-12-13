using System;
using System.Collections.Generic;
using System.Text;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Turns a template such as <c>{activeScene} - {gitBranch}</c> into text. Plain C#, no
    /// Unity API.
    /// </summary>
    public static class WindowTitleTemplate
    {
        // Text made only of these (and spaces) between two tokens is a separator.
        private const string SeparatorCharacters = "-–—|·•/\\:,;";

        private struct Part
        {
            public string Text;
            public bool IsToken;
        }

        /// <summary>
        /// Replaces every <c>{name}</c> in <paramref name="template"/> with what
        /// <paramref name="resolveToken"/> returns for <c>name</c>. A null return means "not
        /// a token" and leaves the text as typed. An empty return removes the token together
        /// with the separator before it (or after it, for the first one), so
        /// <c>{a} - {b} - {c}</c> with an empty <c>b</c> gives <c>a - c</c>.
        /// </summary>
        public static string Format(string template, Func<string, string> resolveToken)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;

            List<Part> parts = Parse(template, resolveToken);
            RemoveEmptyTokens(parts);

            // A separator left dangling at either end by literal text, as in "Unity - {a}".
            if (parts.Count > 0 && !parts[0].IsToken)
                parts[0] = new Part { Text = TrimSeparators(parts[0].Text, true) };
            if (parts.Count > 0 && !parts[parts.Count - 1].IsToken)
            {
                int last = parts.Count - 1;
                parts[last] = new Part { Text = TrimSeparators(parts[last].Text, false) };
            }

            var result = new StringBuilder();
            foreach (Part part in parts)
                result.Append(part.Text);

            return result.ToString().Trim();
        }

        private static List<Part> Parse(string template, Func<string, string> resolveToken)
        {
            var parts = new List<Part>();
            var literal = new StringBuilder();
            int index = 0;

            while (index < template.Length)
            {
                if (template[index] == '{')
                {
                    int close = template.IndexOf('}', index + 1);
                    if (close > index + 1)
                    {
                        string name = template.Substring(index + 1, close - index - 1);
                        string value = IsTokenName(name) ? resolveToken(name) : null;
                        if (value != null)
                        {
                            if (literal.Length > 0)
                            {
                                parts.Add(new Part { Text = literal.ToString() });
                                literal.Length = 0;
                            }

                            parts.Add(new Part { Text = value.Trim(), IsToken = true });
                            index = close + 1;
                            continue;
                        }
                    }
                }

                literal.Append(template[index]);
                index++;
            }

            if (literal.Length > 0)
                parts.Add(new Part { Text = literal.ToString() });

            return parts;
        }

        private static void RemoveEmptyTokens(List<Part> parts)
        {
            int index = 0;
            while (index < parts.Count)
            {
                if (!parts[index].IsToken || parts[index].Text.Length > 0)
                {
                    index++;
                    continue;
                }

                parts.RemoveAt(index);

                if (index > 0 && IsSeparator(parts[index - 1]))
                {
                    parts.RemoveAt(index - 1);
                    index--;
                }
                else if (index < parts.Count && IsSeparator(parts[index]))
                {
                    parts.RemoveAt(index);
                }
            }
        }

        private static bool IsTokenName(string name)
        {
            foreach (char character in name)
            {
                if (!char.IsLetterOrDigit(character) && character != '_')
                    return false;
            }

            return true;
        }

        private static bool IsSeparator(Part part)
        {
            if (part.IsToken)
                return false;

            foreach (char character in part.Text)
            {
                if (!IsSeparatorCharacter(character))
                    return false;
            }

            return true;
        }

        private static bool IsSeparatorCharacter(char character)
        {
            return char.IsWhiteSpace(character) || SeparatorCharacters.IndexOf(character) >= 0;
        }

        private static string TrimSeparators(string text, bool atStart)
        {
            int start = 0;
            int end = text.Length;

            if (atStart)
            {
                while (start < end && IsSeparatorCharacter(text[start]))
                    start++;
            }
            else
            {
                while (end > start && IsSeparatorCharacter(text[end - 1]))
                    end--;
            }

            return text.Substring(start, end - start);
        }
    }
}
