using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Draws the boxes combat really uses: both bodies, and the strike while it can hit.</summary>
    internal sealed class BoxView : MonoBehaviour
    {
        private const float StrikeWidth = 0.2f;

        [SerializeField] private Transform _fighterBody;
        [SerializeField] private Transform _dummyBody;
        [SerializeField] private Transform _strike;

        private bool _visible;

        public void Toggle() => _visible = !_visible;

        public void Show(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            var move = fighter.Move;
            var striking = fighter.Action == FighterAction.Attack && move.Frames.PhaseAt(fighter.Frame) == MovePhase.Active;

            SetVisible(_fighterBody, _visible);
            SetVisible(_dummyBody, _visible);
            SetVisible(_strike, _visible && striking);
            if (!_visible) return;

            var position = GroundSpace.ToWorld(fighter.Position);
            var dummy = GroundSpace.ToWorld(fight.Dummy.Position);
            var facing = Quaternion.LookRotation(dummy - position, Vector3.up);
            PlaceBody(_fighterBody, position, facing, fighter.Data.Movement.BodyRadius);
            PlaceBody(_dummyBody, dummy, facing, DummyState.BodyRadius);
            if (!striking) return;

            var box = move.Hit.Box;
            var reach = box.Reach * GroundSpace.MetersPerUnit;
            var bottom = box.Bottom * GroundSpace.MetersPerUnit;
            var top = box.Top * GroundSpace.MetersPerUnit;
            _strike.SetPositionAndRotation(
                position + facing * new Vector3(0f, (bottom + top) * 0.5f, reach * 0.5f), facing);
            _strike.localScale = new Vector3(StrikeWidth, top - bottom, reach);
        }

        private static void PlaceBody(Transform box, Vector3 position, Quaternion facing, int radius)
        {
            var width = radius * 2 * GroundSpace.MetersPerUnit;
            var height = DummyState.Height * GroundSpace.MetersPerUnit;
            box.SetPositionAndRotation(position + Vector3.up * (height * 0.5f), facing);
            box.localScale = new Vector3(width, height, width);
        }

        private static void SetVisible(Transform box, bool visible)
        {
            if (box.gameObject.activeSelf != visible) box.gameObject.SetActive(visible);
        }
    }
}
