using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The name THRENOS. It glides from the loading screen to the title and on to the menu, instead of being
    /// three pictures that replace each other.</summary>
    internal sealed class GameName
    {
        private const float GlideSeconds = 0.7f;

        /// <summary>From this part of the glide on, it is clear of what stands below its new place.</summary>
        private const float NearlyThere = 0.75f;
        private const float FadeSeconds = 0.25f;

        private readonly VisualElement _picture;
        private VisualElement _spot;
        private Rect _from;
        private Rect _shown;
        private float _glided = 1f;
        private float _opacity = 1f;

        public GameName(VisualElement picture, VisualElement spot)
        {
            _picture = picture;
            _spot = spot;
        }

        /// <param name="spot">The empty place in the layout it belongs in now. Null hides it.</param>
        public void Show(VisualElement spot)
        {
            IsShown = spot != null;
            if (spot == null || spot == _spot) return;

            _from = Place();

            // Nobody can see it move while it is hidden, so it appears where it belongs.
            _glided = _opacity > 0f ? 0f : 1f;
            _spot = spot;
        }

        public bool IsShown { get; private set; } = true;

        /// <summary>Whether it has left room for the rest of the screen.</summary>
        public bool HasPassed => _glided >= NearlyThere;

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            _glided = Mathf.MoveTowards(_glided, 1f, seconds / GlideSeconds);
            _opacity = Mathf.MoveTowards(_opacity, IsShown ? 1f : 0f, seconds / FadeSeconds);
            _picture.style.opacity = _opacity;
            if (_opacity == 0f) return;

            var place = Place();
            if (float.IsNaN(place.width)) return;

            // Laying the screen out again costs time, so only when something moved.
            if (place == _shown) return;

            _shown = place;
            var corner = place.position - CornerOf(_picture.parent);
            _picture.style.left = corner.x;
            _picture.style.top = corner.y;
            _picture.style.width = place.width;
            _picture.style.height = place.height;
        }

        private Rect Place()
        {
            var to = new Rect(CornerOf(_spot), _spot.layout.size);
            if (_glided >= 1f) return to;

            var eased = Mathf.SmoothStep(0f, 1f, _glided);
            return new Rect(Vector2.Lerp(_from.position, to.position, eased), Vector2.Lerp(_from.size, to.size, eased));
        }

        /// <summary>Where an element stands once its screen has come to rest. Its world position would move with the slide.</summary>
        private static Vector2 CornerOf(VisualElement element)
        {
            var corner = Vector2.zero;
            for (; element != null; element = element.parent) corner += element.layout.position;
            return corner;
        }
    }
}
