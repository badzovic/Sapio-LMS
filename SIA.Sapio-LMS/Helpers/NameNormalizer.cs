using System.Text;

namespace SIA.Sapio_LMS.Helpers
{
    // Normalizacija imena za poređenje bez obzira na
    // velika/mala slova i naša slova (č, ć, š, ž, đ).
    //
    // Primjeri (svi daju isti rezultat):
    //   "Đorđević"  -> "dordevic"
    //   "Djordjevic" -> "dordevic"
    //   "Dordevic"  -> "dordevic"
    //   "NIKIĆ"     -> "nikic"
    public static class NameNormalizer
    {
        public static string Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";

            var sb = new StringBuilder(value.Length);

            foreach (var ch in value.Trim().ToLowerInvariant())
            {
                switch (ch)
                {
                    case 'č':
                    case 'ć':
                        sb.Append('c');
                        break;
                    case 'š':
                        sb.Append('s');
                        break;
                    case 'ž':
                        sb.Append('z');
                        break;
                    case 'đ':
                        sb.Append('d');
                        break;
                    default:
                        // Višestruke razmake svodimo na jedan.
                        if (char.IsWhiteSpace(ch))
                        {
                            if (sb.Length > 0 && sb[^1] != ' ')
                                sb.Append(' ');
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }

            // "dj" se često piše umjesto "đ" (Djordjevic),
            // pa ga izjednačavamo s "d".
            return sb.ToString().Trim().Replace("dj", "d");
        }
    }
}
