using System.Text;

namespace Revkora.Garage
{
    /// <summary>Plate rules: up to eight capital letters, digits, spaces or hyphens.</summary>
    public static class PlateText
    {
        public const int MaxLength = 8;

        public static string Clean(string text)
        {
            var plate = new StringBuilder();
            foreach (char c in (text ?? "").ToUpperInvariant())
            {
                if (plate.Length == MaxLength) break;
                if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-') plate.Append(c);
                else if (c == ' ' && plate.Length > 0 && plate[plate.Length - 1] != ' ') plate.Append(c);
            }
            return plate.ToString().TrimEnd();
        }
    }
}
