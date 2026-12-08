namespace MiniSnip
{
    internal static class UiText
    {
        internal const string AppName = "SCREENSNIPY";

        internal static string Choose(string chinese, string english)
        {
#if MINISNIPY_ENGLISH
            return english;
#else
            return chinese;
#endif
        }
    }
}
