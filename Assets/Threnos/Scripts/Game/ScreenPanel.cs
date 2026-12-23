using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// One layer of the screens. It fades and slides in and out over a moment, and costs nothing while it is hidden.
    /// </summary>
    internal sealed class ScreenPanel
    {
        /// <summary>From here on it can be read, so it can be pressed.</summary>
        private const float ReadyAmount = 0.5f;

        private readonly VisualElement _element;
        private readonly Vector2 _from;
        private readonly float _seconds;
        private float _amount;
        private bool _keepsPlace;

        /// <param name="from">Where it slides in from, in panel units.</param>
        /// <param name="mainButton">The one Enter presses. Null for a layer without buttons.</param>
        public ScreenPanel(VisualElement element, Vector2 from, float seconds, string mainButton = null)
        {
            _element = element;
            _from = from;
            _seconds = seconds;
            Buttons = element.Query(className: ScreenButtons.ButtonClass).ToList().ToArray();
            if (mainButton != null) MainButton = Buttons.First(button => button.name == mainButton);
            Draw();
        }

        public VisualElement[] Buttons { get; }
        public VisualElement MainButton { get; }
        public bool IsShown { get; set; }

        /// <summary>Takes up its space while it is still invisible, for something that is on its way there.</summary>
        public bool KeepsPlace
        {
            set
            {
                if (_keepsPlace == value) return;

                _keepsPlace = value;
                Draw();
            }
        }

        public bool IsReady => IsShown && _amount >= ReadyAmount;

        public bool IsFull => _amount == 1f;

        private bool IsMoving => _amount != (IsShown ? 1f : 0f);

        public void SkipToEnd()
        {
            _amount = IsShown ? 1f : 0f;
            Draw();
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            if (!IsMoving) return;

            _amount = Mathf.MoveTowards(_amount, IsShown ? 1f : 0f, seconds / _seconds);
            Draw();
        }

        private void Draw()
        {
            _element.style.display = _amount > 0f || _keepsPlace ? DisplayStyle.Flex : DisplayStyle.None;
            var eased = Mathf.SmoothStep(0f, 1f, _amount);
            _element.style.opacity = eased;
            _element.style.translate = new Translate(_from.x * (1f - eased), _from.y * (1f - eased));
        }
    }
}
