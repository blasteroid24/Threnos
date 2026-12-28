using Threnos.Combat;
using Threnos.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// How good the connection is, in bars and as a number: the thousandths of a second that something takes to the other
    /// device and back. When nothing comes any more, it says so in words.
    /// </summary>
    internal sealed class ConnectionSign
    {
        private const string FullClass = "connection__bar--full";
        private const string WeakClass = "connection--weak";
        private const int WeakBars = 1;
        private const int NumbersPerSecond = 2;

        /// <summary>At most this long for four bars, for three and for two.</summary>
        private static readonly int[] Milliseconds = { 70, 130, 200 };

        private readonly VisualElement _root;
        private readonly VisualElement _waiting;
        private readonly VisualElement[] _bars;
        private readonly Label _number;
        private readonly Label _word;
        private readonly Label _time;
        private readonly Texts _texts;
        private int _shownBars = -1;
        private int _shownPeriod = -1;
        private int _shownSeconds = -1;
        private bool _isShown = true;

        public ConnectionSign(VisualElement root, Texts texts)
        {
            _texts = texts;
            _root = root.Q("connection");
            _waiting = root.Q("connection-waiting");
            _bars = root.Query(className: "connection__bar").ToList().ToArray();
            _number = root.Q<Label>("connection-number");
            _word = root.Q<Label>("connection-word");
            _time = root.Q<Label>("connection-seconds");
            Hide();
        }

        /// <summary>Call once per rendered frame of an online match.</summary>
        public void Show(Room room)
        {
            var side = room.Side;
            if (side == null) return;

            var isSilent = room.SilentTicks > Room.TicksUntilWorry && !room.IsMatchDone;
            _isShown = true;
            Display(_root, true);
            Display(_waiting, isSilent);
            if (isSilent) SayWhatIsWrong(room.SecondsUntilLost);
            else _shownSeconds = -1;

            // A number that changes all the time cannot be read.
            var period = side.Tick * NumbersPerSecond / CombatClock.TicksPerSecond;
            if (period == _shownPeriod && !isSilent) return;

            _shownPeriod = period;
            var milliseconds = side.RoundTrip * 1000 / CombatClock.TicksPerSecond;
            _number.text = NumberText.For(milliseconds);
            ShowBars(isSilent ? 0 : BarsFor(milliseconds));
        }

        public void Hide()
        {
            if (!_isShown) return;

            _isShown = false;
            Display(_root, false);
            Display(_waiting, false);
            _shownPeriod = -1;
            _shownSeconds = -1;
        }

        /// <param name="hasInternet">Whether this device itself is connected to anything.</param>
        /// <returns>The key of the words.</returns>
        internal static string KeyFor(bool hasInternet) => hasInternet ? "connection.waiting" : "connection.no-internet";

        /// <summary>Once a second: asking the phone and building words is too much for every frame.</summary>
        private void SayWhatIsWrong(int seconds)
        {
            if (seconds == _shownSeconds) return;

            _shownSeconds = seconds;
            _word.text = _texts[KeyFor(Application.internetReachability != NetworkReachability.NotReachable)];
            _time.text = seconds == 1 ? _texts["connection.second-left"] : _texts.With("connection.seconds-left", "seconds", seconds);
        }

        internal static int BarsFor(int milliseconds)
        {
            var bars = Milliseconds.Length + 1;
            foreach (var most in Milliseconds)
                if (milliseconds > most) bars--;

            return bars;
        }

        private void ShowBars(int count)
        {
            if (count == _shownBars) return;

            _shownBars = count;
            for (var i = 0; i < _bars.Length; i++) _bars[i].EnableInClassList(FullClass, i < count);
            _root.EnableInClassList(WeakClass, count <= WeakBars);
        }

        private static void Display(VisualElement element, bool isShown) =>
            element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
