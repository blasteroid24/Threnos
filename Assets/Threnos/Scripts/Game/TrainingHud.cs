using System;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Everything drawn on top of the training room.</summary>
    internal sealed class TrainingHud : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;

        private VisualElement _safeArea;
        private Rect _shownSafeArea;
        private Vector2Int _shownScreen;
        private StatusBars _bars;
        private Readout _readout;
        private DamageNumbers _damageNumbers;
        private MarkPips _markPips;
        private TouchPadView _touchPad;
        private bool _hidden;

        public IPanel Panel => _document.rootVisualElement.panel;

        public void Build(FighterData data, Func<FighterButtons, string> keyFor, TouchPad touchPad)
        {
            var root = _document.rootVisualElement;
            _safeArea = root.Q("safe-area");
            _bars = new StatusBars(root, data, keyFor);
            _readout = new Readout(root);
            _damageNumbers = new DamageNumbers(root.Q("damage-numbers"));
            _markPips = new MarkPips(root.Q("mark-pips"));
            _touchPad = new TouchPadView(root, data, touchPad);
        }

        public void ResetTo(TrainingFight fight)
        {
            _bars.Show(fight.Fighter);
            _bars.Reset();
            _readout.Reset();
            _damageNumbers.Reset();
        }

        public void ShowTick(TrainingFight fight, Camera camera)
        {
            _bars.Tick(fight);
            _readout.ShowEvents(fight);
            _damageNumbers.Tick(fight, camera);
        }

        public void ShowFrame(TrainingFight fight, Camera camera, string speed, float seconds)
        {
            KeepInsideSafeArea();
            _bars.Show(fight.Fighter);
            _readout.Show(fight, speed);
            _readout.CountFrame(seconds);
            _touchPad.Show(fight.Fighter);
            _damageNumbers.Place(camera);
            _markPips.Show(fight, camera);
            HideDuringFinisher(fight.Fighter.Action == FighterAction.Finisher);
        }

        private void HideDuringFinisher(bool hide)
        {
            if (hide == _hidden) return;

            _hidden = hide;
            _safeArea.EnableInClassList("safe-area--hidden", hide);
        }

        private void KeepInsideSafeArea()
        {
            var area = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (area == _shownSafeArea && screen == _shownScreen) return;

            _shownSafeArea = area;
            _shownScreen = screen;
            _safeArea.style.left = Length.Percent(100f * area.xMin / screen.x);
            _safeArea.style.right = Length.Percent(100f * (screen.x - area.xMax) / screen.x);
            _safeArea.style.top = Length.Percent(100f * (screen.y - area.yMax) / screen.y);
            _safeArea.style.bottom = Length.Percent(100f * area.yMin / screen.y);
        }
    }
}
