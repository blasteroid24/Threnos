namespace Threnos.Game
{
    /// <summary>The two key poses of a placeholder attack, and the limb it lands with.</summary>
    internal readonly struct PlaceholderStrike
    {
        public PlaceholderStrike(
            StrikeLimb limb, in PlaceholderPose windUp, in PlaceholderPose strike, float endTurn = 0f)
        {
            Limb = limb;
            WindUp = windUp;
            Strike = strike;
            EndTurn = endTurn;
        }

        public StrikeLimb Limb { get; }
        public PlaceholderPose WindUp { get; }
        public PlaceholderPose Strike { get; }

        /// <summary>How far the body has turned once it recovers: 360 for a full spin.</summary>
        public float EndTurn { get; }
    }
}
