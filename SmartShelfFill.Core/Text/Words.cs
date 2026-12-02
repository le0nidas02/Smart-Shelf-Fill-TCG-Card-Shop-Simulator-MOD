using System.Text;

namespace SmartShelfFill.Core
{
    /// <summary>Turns identifiers into readable words.</summary>
    public static class Words
    {
        /// <summary>
        /// "FillKey" -> "Fill Key", "EXTeamMagmavsTeamAquaBoosterBox" -> "EX Team Magmavs Team Aqua Booster Box".
        /// Same rule as the "Mod Config" app of the ShopOS tablet (Page.Readable, ShopOS 1.2.4), so the F1 menu shows the
        /// same names as the tablet. A new word starts before an upper-case letter that follows a lower-case letter or a
        /// digit, before the last upper-case letter of an abbreviation ("EXTeam") and before a digit that follows a letter.
        /// </summary>
        public static string FromIdentifier(string identifier)
        {
            if (string.IsNullOrEmpty(identifier))
                return identifier ?? "";

            var text = new StringBuilder(identifier.Length + 8);
            for (int i = 0; i < identifier.Length; i++)
            {
                char current = identifier[i];
                if (current == '_' || current == '-')
                    current = ' ';

                char previous = text.Length > 0 ? text[text.Length - 1] : ' ';
                if (current != ' ' && previous != ' ')
                {
                    bool nextIsLower = i + 1 < identifier.Length && char.IsLower(identifier[i + 1]);
                    bool startsNewWord = char.IsUpper(current)
                        ? char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower)
                        : char.IsDigit(current) && char.IsLetter(previous);

                    if (startsNewWord)
                        text.Append(' ');
                }

                if (current != ' ' || previous != ' ')
                    text.Append(current);
            }

            string words = text.ToString().Trim();
            if (words.Length == 0)
                return identifier;

            return char.ToUpperInvariant(words[0]) + words.Substring(1);
        }
    }
}
