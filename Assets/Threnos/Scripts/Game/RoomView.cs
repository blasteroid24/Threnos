using System.Collections.Generic;
using System.Linq;
using Threnos.Online;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The page to open or find a room, and the page of the room itself.</summary>
    internal sealed class RoomView
    {
        private const string EnteringClass = "friend--entering";

        private readonly Texts _texts;
        private readonly VisualElement _friendPage;
        private readonly Label _message;
        private readonly Label _code;
        private readonly Label _note;
        private readonly Label _mapName;
        private readonly Label _readyWord;
        private readonly VisualElement _share;
        private readonly VisualElement _maps;
        private readonly RoomSeat _own;
        private readonly RoomSeat _other;
        private readonly string[] _arenaNames;

        public RoomView(VisualElement root, IReadOnlyList<PlayableFighter> fighters, IReadOnlyList<PlayableArena> arenas, Texts texts)
        {
            _texts = texts;
            _friendPage = root.Q("friend");
            _message = root.Q<Label>("friend-message");
            _code = root.Q<Label>("room-code");
            _note = root.Q<Label>("room-note");
            _mapName = root.Q<Label>("room-arena-name");
            _readyWord = root.Q<Label>("ready-word");
            _share = root.Q("share-code");
            _maps = root.Q("room-arenas");
            Pad = new CodePad(root.Q("code-slots"), root.Q("code-keys"), texts);
            Fighters = new FilmStrip(
                root.Q<FilmFrame>("room-fighters"), "room-fighter-", fighters.Select(fighter => fighter.Portrait).ToArray(),
                root.Q<Label>("room-fighters-count"));
            Arenas = new PictureRow(_maps, "room-arena-", arenas.Select(arena => arena.Picture));
            var faces = fighters.Select(fighter =>
                (fighter.Portrait, texts[fighter.File.name + ".name"].ToUpperInvariant())).ToArray();
            _own = new RoomSeat(root.Q("own-seat"), faces);
            _other = new RoomSeat(root.Q("other-seat"), faces);
            _arenaNames = arenas.Select(arena => texts[arena.NameKey]).ToArray();
        }

        public CodePad Pad { get; }
        public FilmStrip Fighters { get; }
        public PictureRow Arenas { get; }

        /// <summary>What is going on, or what went wrong, in the head of the page.</summary>
        public string Message
        {
            set => _message.text = value;
        }

        /// <summary>While a room is being opened or looked for, nothing but BACK can be pressed.</summary>
        public bool IsEntering
        {
            set => _friendPage.EnableInClassList(EnteringClass, value);
        }

        /// <param name="note">Beside the code of the own room, or empty for what belongs there.</param>
        public void Show(Room room, string code, string note)
        {
            _code.text = code;
            _share.style.display = room.HasOther || !room.IsCreator ? DisplayStyle.None : DisplayStyle.Flex;
            _note.text = !room.IsCreator ? _texts["room.friend-chooses-map"]
                : room.HasOther ? string.Empty
                : note.Length > 0 ? note : _texts["room.friend-types-code"];
            var isReady = room.Stage != RoomStage.Choosing;
            _own.Show(room.Name, room.Fighter, _texts[isReady ? "room.ready" : "room.choosing"], isReady);
            if (room.HasOther) _other.Show(room.OtherName, room.OtherFighter, _texts[StateOfOther(room)], IsOtherReady(room));
            else _other.ShowNobody(_texts[room.IsCreator ? "room.not-here" : "room.connecting"]);
            _readyWord.text = _texts[isReady ? "room.not-ready" : "room.ready"];
            _mapName.text = _arenaNames[room.Arena];
            _maps.EnableInClassList("menu__tiles--fixed", !room.IsCreator);
            Fighters.Choose(room.Fighter);
            Arenas.Choose(room.Arena);
        }

        private static bool IsOtherReady(Room room) => room.OtherStage is RoomStage.Ready or RoomStage.Preparing or RoomStage.Prepared;

        /// <returns>The key of the words.</returns>
        private static string StateOfOther(Room room)
        {
            if (room.SilentTicks > Room.TicksUntilWorry) return "room.away";
            if (room.OtherStage == RoomStage.Playing) return "room.at-result";
            return IsOtherReady(room) ? "room.ready" : "room.choosing";
        }
    }
}
