namespace Threnos.Game
{
    /// <summary>Ready-made text for small numbers, so counters on screen allocate nothing during a fight.</summary>
    internal static class NumberText
    {
        private const int Count = 1000;
        private static readonly string[] Cached = Build();

        public static string For(int number) =>
            number >= 0 && number < Count ? Cached[number] : number.ToString();

        private static string[] Build()
        {
            var texts = new string[Count];
            for (var i = 0; i < Count; i++) texts[i] = i.ToString();
            return texts;
        }
    }
}
