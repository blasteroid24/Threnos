using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Draws the boxes combat really uses: both bodies, and each strike while it can hit.</summary>
    internal sealed class BoxView : MonoBehaviour
    {
        [SerializeField] private Transform _fighterBody;
        [SerializeField] private Transform _opponentBody;
        [SerializeField] private Transform _strike;

        private Transform _opponentStrike;
        private bool _visible;

        private void Awake() => _opponentStrike = Instantiate(_strike, _strike.parent);

        public void Toggle() => _visible = !_visible;

        public void Show(Fight fight)
        {
            Show(fight.Fighter, _fighterBody, _strike);
            Show(fight.Opponent, _opponentBody, _opponentStrike);
        }

        private void Show(FighterState side, Transform body, Transform strike)
        {
            var striking = side.Action == FighterAction.Attack &&
                side.Move.Frames.PhaseAt(side.Frame) == MovePhase.Active;
            SetVisible(body, _visible);
            SetVisible(strike, _visible && striking);
            if (!_visible) return;

            var position = GroundSpace.ToWorld(side.Position);
            var facing = Quaternion.LookRotation(GroundSpace.ToWorld(side.Opponent.Position) - position, Vector3.up);
            var width = side.Data.Movement.HurtRadius * 2 * GroundSpace.MetersPerUnit;
            var height = side.Data.Movement.Height * GroundSpace.MetersPerUnit;
            body.SetPositionAndRotation(position + Vector3.up * (height * 0.5f), facing);
            body.localScale = new Vector3(width, height, width);
            if (!striking) return;

            var box = side.Move.Hit.Box;
            var reach = box.Reach * GroundSpace.MetersPerUnit;
            var bottom = box.Bottom * GroundSpace.MetersPerUnit;
            var top = box.Top * GroundSpace.MetersPerUnit;
            var aim = Quaternion.LookRotation(GroundSpace.ToWorld(side.Aim), Vector3.up);
            strike.SetPositionAndRotation(
                position + aim * new Vector3(0f, (bottom + top) * 0.5f, reach * 0.5f), aim);
            strike.localScale = new Vector3(box.Width * 2 * GroundSpace.MetersPerUnit, top - bottom, reach);
        }

        private static void SetVisible(Transform box, bool visible)
        {
            if (box.gameObject.activeSelf != visible) box.gameObject.SetActive(visible);
        }
    }
}
