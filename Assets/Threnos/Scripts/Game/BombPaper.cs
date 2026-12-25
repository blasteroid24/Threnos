using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Shows Oriel's bomb: a packet that folds itself together in her hand, flies, holds on to a chest with four strips or lies on the
    /// floor, swells three times and bursts into wind and paper. When and where is combat's.
    /// </summary>
    internal sealed class BombPaper
    {
        private const float Size = 0.18f;
        private const float SwellSize = 0.042f;
        private const float SwellKick = 0.035f;
        private const float SwellGap = 0.33f;
        private const float SwellTicks = 3f;

        // In frames of the throw.
        private const int SheetsComeFrame = 2;
        private const float FoldsFrom = 3f;
        private const float FoldedBy = 12f;

        private const float ArcHeight = 0.16f;
        private const float EndHeight = 1.15f;
        private const float FloorHeight = 0.12f;
        private const float TumblesPerTick = 31f;

        /// <summary>Her hand is ahead of where combat lets go of it, and it takes so long until both are one.</summary>
        private const float HandTicks = 8f;
        private const float LandTicks = 9f;
        private const float StickTicks = 3f;

        /// <summary>From the chest bone to the front of the coat, and up.</summary>
        private const float InFront = 0.29f;
        private const float Above = 0.06f;
        private const float Upward = 14f;
        private const float TickSeconds = 1f / CombatClock.TicksPerSecond;

        private readonly PaperSheets _sheets;
        private readonly WindLines _wind;
        private readonly PaperPacket _packet;
        private Vector3 _hand;
        private Vector3 _from;
        private Quaternion _fromTurn;
        private float _swollen;
        private float _sinceSwell;
        private int _swells;
        private float _age;
        private bool _hasGathered;
        private BombState _state;
        private Pose _onBody;

        public BombPaper(PaperSheets sheets, WindLines wind, PaperPacket packet)
        {
            _sheets = sheets;
            _wind = wind;
            _packet = packet;
            Forget();
        }

        /// <summary>Its middle, in the world. Stays after the burst.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>How often it has swollen.</summary>
        internal int Swells => _swells;

        public void Forget()
        {
            _state = BombState.Away;
            _swells = 0;
            _swollen = 0f;
            _age = 0f;
        }

        /// <param name="hand">In the palm that throws, in the world.</param>
        /// <param name="body">The other one, or null for a dummy.</param>
        public void Tick(Fight fight, FighterState side, float frame, float pace, Vector3 hand, FighterBody body)
        {
            _hand = hand;
            var bomb = side.Bomb;
            if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Toss && !bomb.IsOut && frame < side.Move.Frames.FirstActiveFrame)
                FoldInHand(side, frame);

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var what = fight.Events[i];
                if (what.By == side) React(what.Kind, side, body);
            }

            if (!bomb.IsOut)
            {
                _state = BombState.Away;
                return;
            }

            _age += pace;
            _sinceSwell += pace;
            var pose = PoseOf(side, bomb, body);
            Swell(side, bomb, pose);
            Place = pose.position;
            Show(pose, bomb);
        }

        private void FoldInHand(FighterState side, float frame)
        {
            // Combat can stay on one frame for a while.
            if (side.Frame == SheetsComeFrame && !_hasGathered)
                _sheets.Gather(_hand, 9, 0.4f, 0.1f, FoldedBy - SheetsComeFrame);
            _hasGathered = side.Frame == SheetsComeFrame;
            var closed = Mathf.InverseLerp(FoldsFrom, FoldedBy, frame);
            if (closed > 0f)
                _packet.Show(_sheets, _hand, Quaternion.Euler(frame * 5f, frame * 9f, 0f), Size * (0.5f + 0.5f * closed), 0f, closed);
        }

        private void React(CombatEventKind kind, FighterState side, FighterBody body)
        {
            var way = GroundSpace.ToWorld(side.Bomb.Aim).normalized;
            switch (kind)
            {
                case CombatEventKind.BombThrown:
                    Forget();
                    Begin(BombState.Flying, _hand);
                    var reach = side.Move.Hit.Box.Reach * GroundSpace.MetersPerUnit * 0.7f;
                    _wind.Along(_hand, _hand + way * reach, ArcHeight, 0.05f, 18, 0.45f);
                    _wind.Along(_hand + Vector3.up * 0.08f, _hand + way * (reach * 0.8f) + Vector3.up * 0.1f, ArcHeight * 0.8f, 0.03f, 20, 0.3f);
                    break;
                case CombatEventKind.BombStuck:
                    var goal = GoalOn(side, body);
                    Begin(BombState.Stuck, Place);
                    if (body != null)
                    {
                        var chest = body.JointOf(BodyJoint.Chest);
                        var back = Quaternion.Inverse(chest.rotation);
                        _onBody = new Pose(back * (goal.position - chest.position), back * goal.rotation);
                    }

                    _sheets.Scatter(goal.position, -way, 0.6f, 7, 0.08f, 3f, 40);
                    _wind.Out(goal.position, 5, 0.35f, 0.03f, 9, 0.4f);
                    break;
                case CombatEventKind.BombLanded:
                    Begin(BombState.Lying, Place);
                    break;
                case CombatEventKind.BombBurst:
                    Burst(side);
                    break;
                case CombatEventKind.BombLost:
                    _sheets.Scatter(Place, Vector3.up, 1f, 8, 0.12f, 1.6f, 50);
                    break;
            }
        }

        private void Begin(BombState state, Vector3 from)
        {
            _state = state;
            _from = from;
            _fromTurn = Quaternion.Euler(_age * TumblesPerTick, 0f, 0f);
            _age = 0f;
            Place = from;
        }

        private Pose PoseOf(FighterState side, PaperBomb bomb, FighterBody body)
        {
            var way = GroundSpace.ToWorld(bomb.Aim).normalized;
            var across = Quaternion.LookRotation(way, Vector3.up);
            if (bomb.State == BombState.Flying)
            {
                var share = bomb.Flown / (float)side.Data.FindMove(MoveEffect.Toss).Hit.Box.Reach;
                var place = GroundSpace.ToWorld(bomb.Place);
                place.y = Mathf.Lerp(_from.y, EndHeight, share) + ArcHeight * 4f * share * (1f - share);
                // What is left of the way from her hand to combat's line.
                var start = GroundSpace.ToWorld(bomb.Place) - way * (bomb.Flown * GroundSpace.MetersPerUnit);
                var aside = _from - start;
                aside.y = 0f;
                place += aside * (1f - Mathf.SmoothStep(0f, 1f, bomb.Clock / HandTicks));
                return new Pose(place, across * Quaternion.Euler(_age * TumblesPerTick, 0f, _age * 8f));
            }

            if (bomb.State == BombState.Lying)
            {
                var floor = GroundSpace.ToWorld(bomb.Place) + Vector3.up * FloorHeight;
                var fallen = Mathf.Clamp01(_age / LandTicks);
                var place = Vector3.Lerp(_from, floor, fallen);
                place.y = Mathf.Lerp(_from.y, floor.y, fallen * fallen);
                return new Pose(place, Quaternion.Slerp(_fromTurn, across * Quaternion.Euler(74f, 20f, 0f), fallen));
            }

            var goal = GoalOn(side, body);
            if (body != null && _state == BombState.Stuck)
            {
                var chest = body.JointOf(BodyJoint.Chest);
                goal = new Pose(chest.position + chest.rotation * _onBody.position, chest.rotation * _onBody.rotation);
            }

            var holds = Mathf.Clamp01(_age / StickTicks);
            return new Pose(Vector3.Lerp(_from, goal.position, holds), Quaternion.Slerp(_fromTurn, goal.rotation, holds));
        }

        /// <summary>On the front of the one it meets, with its tip toward her.</summary>
        private static Pose GoalOn(FighterState side, FighterBody body)
        {
            var toHer = -GroundSpace.ToWorld(side.Bomb.Aim).normalized;
            var chest = body == null
                ? GroundSpace.ToWorld(side.Opponent.Position) + Vector3.up * 1.2f
                : body.JointOf(BodyJoint.Chest).position;
            var turn = Quaternion.LookRotation(toHer, Vector3.up) * Quaternion.Euler(90f - Upward, 0f, 0f);
            return new Pose(chest + toHer * InFront + Vector3.up * Above, turn);
        }

        private void Swell(FighterState side, PaperBomb bomb, in Pose pose)
        {
            var swells = PaperPath.SwellsOf(bomb, side.Data.Bomb);
            if (swells > _swells)
            {
                _sinceSwell = 0f;
                _sheets.Scatter(pose.position, pose.rotation * Vector3.up, 0.8f, 1 + 2 * swells, 0.07f, 2.8f, 40);
                _wind.Out(pose.position, 3 + 2 * swells, 0.26f + 0.1f * swells, 0.022f, 9, 0.4f);
            }

            _swells = swells;
            var grown = swells == 0 ? 0f : swells - 1 + 1f - Mathf.Pow(1f - Mathf.Clamp01(_sinceSwell / SwellTicks), 4f);
            _swollen = Mathf.Max(_swollen, grown);
        }

        private void Show(in Pose pose, PaperBomb bomb)
        {
            var kick = _swells == 0 ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (_sinceSwell - 1f) / 7f);
            var size = Size + SwellSize * _swollen + SwellKick * kick;
            var gap = SwellGap * _swollen;
            // The last moments: it can hardly hold together.
            if (_swells == PaperPath.Swells && bomb.FuseLeft < 8)
            {
                size *= 1f + 0.05f * Mathf.Sin(bomb.FuseLeft * 2.6f);
                gap += 0.12f * (1f - bomb.FuseLeft / 8f);
            }

            _packet.Show(_sheets, pose.position, pose.rotation, size, gap, 1f);
            if (bomb.State != BombState.Stuck) return;

            // Four strips hold it to the coat.
            var held = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 6f), 4f);
            for (var i = 0; i < 4; i++)
            {
                var way = pose.rotation * (Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward);
                var side = Vector3.Cross(way, pose.rotation * Vector3.up) * 0.026f;
                var near = pose.position + way * (size * 0.55f);
                var far = pose.position + way * (size * 0.6f + 0.17f * held) - pose.rotation * Vector3.up * (0.11f * held);
                _sheets.Add(near - side, near + side, far + side * 0.4f, i % 2 == 0 ? PaperShape.Paper : PaperShape.Shade);
                _sheets.Add(near - side, far + side * 0.4f, far - side * 0.4f, PaperShape.Paper);
            }
        }

        private void Burst(FighterState side)
        {
            _state = BombState.Away;
            var floor = GroundSpace.ToWorld(side.Bomb.Place) + Vector3.up * 0.03f;
            _sheets.Scatter(Place, Vector3.up, 1.6f, 52, 0.16f, 9.5f, 80, 0.12f);
            _sheets.Scatter(Place, Vector3.up, 2.4f, 18, 0.22f, 14f, 62, 0.12f);
            _wind.Out(Place, 16, 1.7f, 0.075f, 18, 0.6f);
            _wind.Out(Place, 9, 1.2f, 0.05f, 18, 0.45f, 0.25f, 2);
            _wind.Ring(floor, 0.25f, 2.3f, 0.32f, 22, 0.42f);
            _wind.Ring(floor, 0.2f, 1.7f, 0.16f, 22, 0.35f, 3);
        }
    }
}
