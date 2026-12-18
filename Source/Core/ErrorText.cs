namespace Weathering.Core
{
    internal static class ErrorText
    {
        private const string Own = "at Weathering.";

        internal static string OwnFrame(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace)) return null;
            int at = stackTrace.IndexOf(Own, System.StringComparison.Ordinal);
            if (at < 0) return null;
            int start = at + 3, end = start;
            while (end < stackTrace.Length)
            {
                char c = stackTrace[end];
                if (c == '(' || c == ' ' || c == '\r' || c == '\n') break;
                end++;
            }
            string name = stackTrace.Substring(start, end - start);
            int layer = name.IndexOf('.', Own.Length - 3);
            return layer < 0 || layer + 1 >= name.Length ? name : name.Substring(layer + 1);
        }
    }
}
