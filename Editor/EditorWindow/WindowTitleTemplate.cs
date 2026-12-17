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

        // A pair of these right around a token goes away with the token when it is empty.
        private const string OpeningBrackets = "([<";
        private const string ClosingBrackets = ")]>";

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
        /// <c>{a} - {b} - {c}</c> with an empty <c>b</c> gives <c>a - c</c>. Brackets right
        /// around an empty token go with it, so <c>{a} ({b})</c> gives <c>a</c>.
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
                index = RemoveBracketsAround(parts, index);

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

        /// <summary>
        /// Drops a bracket pair left empty by the token that was just removed at
        /// <paramref name="index"/>, as in "main ()". Returns where the token would be now.
        /// </summary>
        private static int RemoveBracketsAround(List<Part> parts, int index)
        {
            if (index <= 0 || index >= parts.Count)
                return index;

            Part before = parts[index - 1];
            Part after = parts[index];
            if (
                before.IsToken
                || after.IsToken
                || before.Text.Length == 0
                || after.Text.Length == 0
            )
                return index;

            int bracket = OpeningBrackets.IndexOf(before.Text[before.Text.Length - 1]);
            if (bracket < 0 || after.Text[0] != ClosingBrackets[bracket])
                return index;

            before.Text = before.Text.Substring(0, before.Text.Length - 1);
            after.Text = after.Text.Substring(1);

            // The text after goes first, so the position of the one before stays valid.
            if (after.Text.Length > 0)
                parts[index] = after;
            else
                parts.RemoveAt(index);

            if (before.Text.Length > 0)
            {
                parts[index - 1] = before;
                return index;
            }

            parts.RemoveAt(index - 1);
            return index - 1;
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
