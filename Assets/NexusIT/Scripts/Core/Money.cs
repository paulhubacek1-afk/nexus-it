using System.Text;

namespace NexusIT.Core
{
    /// <summary>Money is stored as whole cents (long) everywhere: no float rounding, easy to validate server-side.</summary>
    public static class Money
    {
        /// <summary>German/Austrian format without depending on installed cultures: 1.234,50 € / 1.200 €.</summary>
        public static string Format(long cents)
        {
            bool neg = cents < 0;
            ulong abs = neg ? (ulong)(-cents) : (ulong)cents;
            string euros = (abs / 100).ToString();
            var sb = new StringBuilder();
            if (neg) sb.Append('-');
            for (int i = 0; i < euros.Length; i++)
            {
                if (i > 0 && (euros.Length - i) % 3 == 0) sb.Append('.');
                sb.Append(euros[i]);
            }
            ulong rest = abs % 100;
            if (rest != 0) sb.Append(',').Append(rest.ToString("00"));
            sb.Append(" €");
            return sb.ToString();
        }
    }
}
