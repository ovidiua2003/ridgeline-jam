using System.Text;

namespace Ridgeline
{
    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>
    /// Identifies a level: the hand-made Test Track, or a generated level (difficulty + theme + seed).
    /// Generated levels have a shareable code that rebuilds the exact same level:
    /// "RJ-M-7F3K2Q" (Forest, the original format) or "RJ-MC-7F3K2Q" (second letter = theme).
    /// </summary>
    public struct LevelId
    {
        public bool isTestTrack;
        public Difficulty difficulty;
        public ThemeId theme;
        public uint seed; // 1 .. 2^30-1 (six base-32 characters)

        public static LevelId TestTrack => new LevelId { isTestTrack = true };

        public static LevelId Random(Difficulty d, ThemeId theme) =>
            new LevelId { difficulty = d, theme = theme, seed = (uint)UnityEngine.Random.Range(1, 1 << 30) };

        public string Code => isTestTrack ? "TEST-TRACK"
            : theme == ThemeId.Forest ? $"RJ-{Letter(difficulty)}-{Base32.Encode(seed)}"
            : $"RJ-{Letter(difficulty)}{ThemeInfo.Letter(theme)}-{Base32.Encode(seed)}";

        /// <summary>Key for best times / ghosts. Includes the generator version so old saves don't match changed levels.</summary>
        public string SaveKey => isTestTrack ? "TestTrack"
            : theme == ThemeId.Forest ? $"gen{LevelGenerator.Version}_{Letter(difficulty)}_{seed}"
            : $"gen{LevelGenerator.Version}_{Letter(difficulty)}_{ThemeInfo.Letter(theme)}_{seed}";

        public string Title => isTestTrack ? "Test Track" : $"{difficulty}  ·  {ThemeInfo.Name(theme)}  ·  {Code}";

        static char Letter(Difficulty d) => d == Difficulty.Easy ? 'E' : d == Difficulty.Medium ? 'M' : 'H';

        /// <summary>Accepts "RJ-M-7F3K2Q", "rj m 7f3k2q", "M7F3K2Q", "TEST-TRACK"...</summary>
        public static bool TryParse(string text, out LevelId id)
        {
            id = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var sb = new StringBuilder();
            foreach (char ch in text.ToUpperInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            string s = sb.ToString();

            if (s == "TESTTRACK") { id = TestTrack; return true; }
            if (s.StartsWith("RJ")) s = s.Substring(2);
            var theme = ThemeId.Forest;
            if (s.Length == 8)
            {
                if (!ThemeInfo.TryFromLetter(s[1], out theme)) return false;
                s = s[0] + s.Substring(2);
            }
            if (s.Length != 7) return false;

            Difficulty d;
            switch (s[0])
            {
                case 'E': d = Difficulty.Easy; break;
                case 'M': d = Difficulty.Medium; break;
                case 'H': d = Difficulty.Hard; break;
                default: return false;
            }
            if (!Base32.TryDecode(s.Substring(1), out uint seed) || seed == 0) return false;
            id = new LevelId { difficulty = d, theme = theme, seed = seed };
            return true;
        }
    }

    /// <summary>Crockford-style base 32 (no I, L, O, U) so codes are easy to read out and type.</summary>
    public static class Base32
    {
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string Encode(uint v)
        {
            var c = new char[6];
            for (int i = 5; i >= 0; i--) { c[i] = Alphabet[(int)(v & 31)]; v >>= 5; }
            return new string(c);
        }

        public static bool TryDecode(string s, out uint v)
        {
            v = 0;
            if (s.Length != 6) return false;
            foreach (char raw in s)
            {
                char ch = raw == 'I' || raw == 'L' ? '1' : raw == 'O' ? '0' : raw;
                int i = Alphabet.IndexOf(ch);
                if (i < 0) return false;
                v = (v << 5) | (uint)i;
            }
            return true;
        }
    }

    /// <summary>Which level the Game scene should build. Set by the menu; defaults to the Test Track.</summary>
    public static class LevelSession
    {
        public static LevelId Current = LevelId.TestTrack;

        /// <summary>Theme picked in the menu for random levels; -1 = any theme.</summary>
        public static int ThemeChoice = -1;

        public static ThemeId NextTheme() => ThemeChoice < 0 ? ThemeInfo.Random() : (ThemeId)ThemeChoice;
    }
}
