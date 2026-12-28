using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Draws the opening of the app. The crack in the bell runs into the crack in the name on every shape of screen.</summary>
    internal sealed class IntroView
    {
        private const float PictureShape = 2048f / 1152f;

        /// <summary>The spot of the picture that belongs in the middle of the screen, as shares of its size.</summary>
        private const float MiddleAcross = 0.466f;
        private const float MiddleDown = 0.5f;
        private const float NameWidth = 0.56f;
        private const float NameShape = 1922f / 360f;

        /// <summary>The part of the picture that the light in the crack covers.</summary>
        private const float CrackLeft = 900f / 2048f;
        private const float CrackWidth = 768f / 2048f;

        private const float BellZoom = 0.05f;
        private const float NameZoom = 0.09f;
        private const float RingFrom = 0.35f;
        private const float OuterRingFrom = 0.45f;

        private readonly VisualElement _root;
        private readonly VisualElement _bell;
        private readonly VisualElement _crack;
        private readonly VisualElement _crackPicture;
        private readonly VisualElement _name;
        private readonly VisualElement _studio;
        private readonly VisualElement _ring;
        private readonly VisualElement _outerRing;
        private readonly VisualElement _line;
        private readonly LoadingLine _loading;
        private float _height;

        public IntroView(VisualElement root, Texts texts)
        {
            texts.WriteInto(root);
            _root = root.Q("intro");
            _bell = root.Q("intro-bell");
            _crack = root.Q("intro-crack");
            _crackPicture = root.Q("intro-crack-picture");
            _name = root.Q("intro-name");
            _studio = root.Q("intro-studio");
            _ring = root.Q("intro-ring");
            _outerRing = root.Q("intro-outer-ring");
            _line = root.Q("intro-line");
            _loading = new LoadingLine(root, "intro-fill");
            _root.RegisterCallback<GeometryChangedEvent>(change => Fit(change.newRect.size));
        }

        /// <param name="loadedShare">How much of the game is loaded, from 0 to 1.</param>
        public void Show(IntroTimeline timeline, float loadedShare)
        {
            _root.style.opacity = timeline.Cover;
            Show(_bell, timeline.Light);
            _bell.style.scale = Vector2.one * (1f + BellZoom * (1f - timeline.Light));
            _crack.style.height = _height * timeline.Crack;
            Show(_name, timeline.Name);
            _name.style.scale = Vector2.one * (1f + NameZoom * (1f - timeline.Name));
            Show(_studio, timeline.Studio);
            _ring.style.scale = Vector2.one * Mathf.Lerp(RingFrom, 1f, timeline.Ring);
            _outerRing.style.scale = Vector2.one * Mathf.Lerp(OuterRingFrom, 1f, timeline.Ring);
            _line.style.opacity = timeline.Line;
            _loading.Show(loadedShare);
        }

        private static void Show(VisualElement element, float amount)
        {
            element.style.display = amount > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            element.style.opacity = amount;
        }

        /// <summary>The picture covers the screen, and what must be in the middle is.</summary>
        private void Fit(Vector2 screen)
        {
            var width = Mathf.Max(screen.x * 0.5f / MiddleAcross, screen.y * PictureShape);
            _height = width / PictureShape;
            Place(_bell, screen.x * 0.5f - width * MiddleAcross, screen.y * 0.5f - _height * MiddleDown, width, _height);
            _crack.style.left = width * CrackLeft;
            _crack.style.width = width * CrackWidth;
            _crackPicture.style.width = width * CrackWidth;
            _crackPicture.style.height = _height;

            var name = new Vector2(width * NameWidth, width * NameWidth / NameShape);
            Place(_name, (screen.x - name.x) * 0.5f, (screen.y - name.y) * 0.5f, name.x, name.y);
        }

        private static void Place(VisualElement element, float left, float top, float width, float height)
        {
            element.style.left = left;
            element.style.top = top;
            element.style.width = width;
            element.style.height = height;
        }
    }
}
