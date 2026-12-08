namespace MiniSnip
{
    internal static class UiText
    {
        internal static readonly string AppTitle = Choose("MiniSnipy · 截图标注", "MiniSnipy · Screenshot Annotation");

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
