using System.Collections.Generic;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Draws the touch controls, and tells the pad where on the screen they are.</summary>
    internal sealed class TouchPadView
    {
        private const string TouchClass = "touch";
        private const string PressedClass = "pressed";
        private const string ReadyClass = "touch-button--ready";

        private readonly TouchPad _pad;
        private readonly VisualElement _root;
        private readonly VisualElement _stickZone;
        private readonly VisualElement _stick;
        private readonly VisualElement _knob;
        private readonly List<Part> _parts = new List<Part>();
        private readonly VisualElement _special;
        private readonly int _specialCost;
        private bool _shown;
        private bool _stickHeld;
        private int _power = -1;
        private readonly VisualElement _palm;
        private readonly Label _palmName;
        private readonly string _palmWord;
        private readonly string _returnWord;
        private bool _returns;

        public TouchPadView(VisualElement root, FighterData data, TouchPad pad, bool devTools, Texts texts)
        {
            _pad = pad;
            _root = root.Q("safe-area");
            _stickZone = root.Q("stick-zone");
            _stick = root.Q("stick");
            _knob = root.Q("stick-knob");

            Add("touch-light", pad.Light);
            Add("touch-heavy", pad.Heavy);
            Add("touch-palm", pad.Palm);
            Add("touch-special", pad.Special);
            if (devTools)
            {
                Add("touch-fill-power", pad.FillPower);
                Add("touch-slow-motion", pad.SlowMotion);
                Add("touch-show-boxes", pad.ShowBoxes);
                Add("touch-reset", pad.Reset);
            }

            // While a strike is stored, the palm button gives it back. While a bomb is out, it bursts it.
            var press = data.FindStarter(FighterButtons.Palm, FighterButtons.None, hasOut: true);
            _palm = root.Q("touch-palm");
            _palmName = _palm.Q<Label>();
            var palm = data.FindStarter(FighterButtons.Palm, FighterButtons.None);
            _palmWord = palm.Effect is MoveEffect.Cast or MoveEffect.Toss ? texts.NameOf(data, palm) : texts["button.palm"];
            _returnWord = texts.NameOf(data, press);
            _palmName.text = _palmWord;
            _palm.EnableInClassList(ReadyClass, false);

            _special = root.Q("touch-special");
            _specialCost = data.FindStarter(FighterButtons.Special, FighterButtons.None).Cost;
        }

        public void Show(FighterState fighter)
        {
            if (_pad.IsShown != _shown)
            {
                _shown = _pad.IsShown;
                _root.EnableInClassList(TouchClass, _shown);
            }

            if (!_shown) return;

            Place();
            foreach (var part in _parts) part.Show();
            ShowStick();
            ShowPower(fighter.Power);
            ShowReturn(fighter.HasSomethingOut);
        }

        private void Add(string name, TouchButton button) => _parts.Add(new Part(_root.Q(name), button));

        /// <summary>Every frame, because turning the phone around moves its safe area.</summary>
        private void Place()
        {
            _pad.StickZone = _stickZone.worldBound;
            _pad.Stick.Place(CenterOf(_stick), RadiusOf(_stick));
            foreach (var part in _parts) part.Button.Place(CenterOf(part.Element), RadiusOf(part.Element));
        }

        private void ShowStick()
        {
            var held = _pad.StickIsHeld;
            if (!held && !_stickHeld) return;

            _stickHeld = held;
            _stick.EnableInClassList(PressedClass, held);
            Move(_stick, held ? _pad.Stick.Center - _pad.Stick.Home : Vector2.zero);
            Move(_knob, held ? _pad.Stick.Knob - _pad.Stick.Center : Vector2.zero);
        }

        private void ShowPower(int power)
        {
            if (power == _power) return;

            _power = power;
            _special.EnableInClassList(ReadyClass, power >= _specialCost);
        }

        private void ShowReturn(bool returns)
        {
            if (returns == _returns) return;

            _returns = returns;
            _palmName.text = returns ? _returnWord : _palmWord;
            _palm.EnableInClassList(ReadyClass, returns);
        }

        private static void Move(VisualElement element, Vector2 by) =>
            element.style.translate = new Translate(by.x, by.y);

        /// <summary>From the layout, which does not change while an element is moved or scaled.</summary>
        private static Vector2 CenterOf(VisualElement element) => element.parent.LocalToWorld(element.layout.center);

        private static float RadiusOf(VisualElement element) => element.layout.width * 0.5f;

        private sealed class Part
        {
            private bool _pressed;

            public Part(VisualElement element, TouchButton button)
            {
                Element = element;
                Button = button;
            }

            public VisualElement Element { get; }
            public TouchButton Button { get; }

            /// <summary>A tap shorter than a frame lights the button too.</summary>
            public void Show()
            {
                var pressed = Button.IsHeld || Button.WasPressed;
                if (pressed == _pressed) return;

                _pressed = pressed;
                Element.EnableInClassList(PressedClass, pressed);
            }
        }
    }
}
