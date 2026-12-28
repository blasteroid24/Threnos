namespace Threnos.Game
{
    /// <summary>One line of the move list: what to press, and what comes of it.</summary>
    internal sealed class MoveLine
    {
        public MoveLine(string icon, string keys, string name, string text, string cost = null, string presses = null)
        {
            Icon = icon;
            Keys = keys;
            Name = name;
            Text = text;
            Cost = cost;
            Presses = presses;
        }

        /// <summary>The picture of the touch button, by the end of its class.</summary>
        public string Icon { get; }

        /// <summary>What to press on a keyboard.</summary>
        public string Keys { get; }

        public string Name { get; }
        public string Text { get; }

        /// <summary>The power it takes, in words. Null unless it is a special.</summary>
        public string Cost { get; }

        /// <summary>How a special is pressed, in words. Null for the rest: there <see cref="Name"/> says it.</summary>
        public string Presses { get; }
    }
}
