using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Five pips at a fighter's feet that fill up with the marks on them.</summary>
    internal sealed class MarkPips
    {
        private const string FullClass = "pip--full";

        private readonly VisualElement _row;
        private readonly VisualElement[] _pips = new VisualElement[FighterState.MostMarks];
        private int _shown = -1;

        public MarkPips(VisualElement row)
        {
            _row = row;
            for (var i = 0; i < _pips.Length; i++)
            {
                _pips[i] = new VisualElement();
                _pips[i].AddToClassList("pip");
                row.Add(_pips[i]);
            }
        }

        public void Show(Fight fight, FighterState target, Camera camera)
        {
            // The finisher shows the marks themselves, large, in an empty room.
            var marks = fight.IsInFinisher ? 0 : target.Marks;
            if (marks != _shown)
            {
                _shown = marks;
                _row.style.display = marks > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                for (var i = 0; i < _pips.Length; i++) _pips[i].EnableInClassList(FullClass, i < marks);
            }

            if (marks == 0) return;

            var position = RuntimePanelUtils.CameraTransformWorldToPanel(
                _row.panel, GroundSpace.ToWorld(target.Position), camera);
            _row.style.translate = new Translate(position.x, position.y);
        }
    }
}
