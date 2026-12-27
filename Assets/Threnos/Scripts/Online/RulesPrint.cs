using System.Collections.Generic;

namespace Threnos.Online
{
    /// <summary>One number for everything that decides a fight. Two devices with different ones must not play each other.</summary>
    public static class RulesPrint
    {
        // 64-bit FNV-1a.
        private const ulong Start = 14695981039346656037;
        private const ulong Prime = 1099511628211;

        /// <param name="texts">The version of the game and the files of all fighters, in the same order everywhere.</param>
        public static ulong Of(IEnumerable<string> texts)
        {
            var print = Start;
            foreach (var text in texts)
            {
                foreach (var letter in text) print = unchecked((print ^ letter) * Prime);

                // So that a letter cannot move from one text to the next unnoticed.
                print = unchecked((print ^ char.MaxValue) * Prime);
            }

            return print;
        }
    }
}
