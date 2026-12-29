using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The clips a fighter shows between moves. They stay on the spot: combat moves the fighter, and the walks play as
    /// fast as the fighter really goes, so standing feet do not slide.
    /// </summary>
    [CreateAssetMenu(menuName = "Threnos/Footwork")]
    internal sealed class Footwork : ScriptableObject
    {
        [SerializeField] private AnimationClip _stance;
        [SerializeField] private AnimationClip _guard;
        [SerializeField] private AnimationClip _walkForward;
        [SerializeField, Tooltip("Meters one loop of the clip covers.")] private float _forwardStride;
        [SerializeField] private AnimationClip _walkBack;
        [SerializeField, Tooltip("Meters one loop of the clip covers.")] private float _backStride;
        [SerializeField] private AnimationClip _sidestepLeft;
        [SerializeField] private AnimationClip _sidestepRight;
        [SerializeField] private AnimationClip _dashForward;
        [SerializeField] private AnimationClip _dashBack;

        [Header("The way in before the first round")]
        [SerializeField, Tooltip("One loop. It starts when the front foot of the stance comes down in front.")]
        private AnimationClip _entrance;
        [SerializeField, Tooltip("Meters one loop of the clip covers.")] private float _entranceStride;
        [SerializeField, Tooltip("Meters a second.")] private float _entranceSpeed;
        [SerializeField, Tooltip("What they do once they are there. It ends in the first moment of the stance.")] private AnimationClip _gesture;
        [SerializeField, Tooltip("The tick of it on which something is hit, lit or thrown.")] private int _gestureStrike;
        [SerializeField, Tooltip("On: it lifts a foot by itself.")] private bool _gestureSteps;

        [SerializeField, Range(0f, 1f), Tooltip("0 makes fists between moves, 1 holds the hands wide open.")]
        private float _openHands;

        [SerializeField, Tooltip("On: a standing foot stays where it is on the floor, and the weight of the body runs on.")]
        private bool _plantsFeet;
        [SerializeField, Tooltip("On: the walks fit their stride by themselves, and only other clips need the feet planted.")]
        private bool _walksUnplanted;
        [SerializeField, Tooltip("On: the move that opens the finisher keeps the feet where its clip has them.")]
        private bool _opensFinisherUnplanted;
        [SerializeField, Tooltip("On: the walks are slow enough to hear both feet.")] private bool _hearsBothFeet;

        [Header("When a foot comes down that should be heard, as a share of the clip")]
        // Most fighters walk so fast that both feet would rattle, so only one of them is heard.
        [SerializeField, Range(0f, 1f)] private float _forwardStep = 0.56f;
        [SerializeField, Range(0f, 1f)] private float _backStep = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _sidestepLeftStep = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _sidestepRightStep = 0.58f;
        [SerializeField, Range(0f, 1f)] private float _dashForwardLanding = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _dashBackLanding = 0.56f;

        public float OpenHands => _openHands;
        public bool PlantsFeet => _plantsFeet;
        public bool WalksUnplanted => _walksUnplanted;
        public bool OpensFinisherUnplanted => _opensFinisherUnplanted;
        public bool HearsBothFeet => _hearsBothFeet;
        public AnimationClip Stance => _stance;
        public AnimationClip Guard => _guard;
        public AnimationClip WalkForward => _walkForward;
        public float ForwardStride => _forwardStride;
        public AnimationClip WalkBack => _walkBack;
        public float BackStride => _backStride;
        public AnimationClip SidestepLeft => _sidestepLeft;
        public AnimationClip SidestepRight => _sidestepRight;
        public AnimationClip DashForward => _dashForward;
        public AnimationClip DashBack => _dashBack;
        public AnimationClip Entrance => _entrance;
        public float EntranceStride => _entranceStride;
        public float EntranceSpeed => _entranceSpeed;
        public AnimationClip Gesture => _gesture;
        public int GestureStrike => _gestureStrike;
        public bool GestureSteps => _gestureSteps;
        public float ForwardStep => _forwardStep;
        public float BackStep => _backStep;
        public float SidestepLeftStep => _sidestepLeftStep;
        public float SidestepRightStep => _sidestepRightStep;
        public float DashForwardLanding => _dashForwardLanding;
        public float DashBackLanding => _dashBackLanding;

        public IEnumerable<AnimationClip> Clips =>
            new[]
            {
                _stance, _guard, _walkForward, _walkBack, _sidestepLeft, _sidestepRight, _dashForward, _dashBack,
                _entrance, _gesture,
            };
    }
}
