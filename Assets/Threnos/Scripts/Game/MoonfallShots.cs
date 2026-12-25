using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The nine shots of Moonfall, by combat ticks. The clips, the moon and these numbers belong together: each cut hides that
    /// the moon stands somewhere else, or that the bodies are suddenly lower.
    /// </summary>
    internal static class MoonfallShots
    {
        /// <summary>The low shot, in which both leave the floor.</summary>
        public const int Low = 14;
        /// <summary>From here on the moon is right behind them, and the arena is far below.</summary>
        public const int Moon = 52;
        public const int FromBelow = 106;
        public const int Kick = 134;
        public const int Silence = 180;
        public const int Face = 236;
        public const int Fall = 256;
        public const int Burst = 280;
        public const int End = 420;

        /// <summary>How high they are when he kicks the target into the moon.</summary>
        public const float Height = 6.2f;

        /// <summary>From there to the surface of the moon.</summary>
        public const float ToSurface = 3.1f;

        private const float FallHeight = 7.2f;
        private const float FallCurve = 1.35f;

        /// <summary>The lenses below are for the width of a picture of this shape, and a camera wants them for its height.</summary>
        private const float Shape = 16f / 9f;

        /// <summary>Where he hangs in the silence, beside the target so that both are seen.</summary>
        private static readonly Vector3 Hanging =
            new Vector3(0f, Height - 0.42f, 0f) + MoonfallStage.Throw * 0.3f + MoonfallStage.Across * 0.62f;

        public static bool IsInSky(float frame) => frame >= Moon && frame < Fall;

        /// <summary>Meters above the floor while they come down.</summary>
        public static float FallAt(float frame) =>
            FallHeight * (1f - Mathf.Pow(Mathf.Clamp01((frame - Fall) / (Burst - Fall)), FallCurve));

        public static FinisherShot At(float frame, in MoonfallStage stage)
        {
            if (frame < Low)
            {
                var closer = Ramp.Up(frame, 0f, Low);
                return Beside(
                    stage, new Vector3(5.6f - 1.2f * closer, 1.35f - 0.35f * closer, 0.45f), new Vector3(0f, 1.05f, 0.45f), 38f,
                    closer);
            }

            if (frame < Moon)
            {
                var closer = Ramp.Up(frame, Low, 34f);
                var up = Mathf.Lerp(0.98f, 4.3f, Ramp.Up(frame, 35f, 51f));
                return Beside(stage, new Vector3(3.7f - 0.4f * closer, 0.3f, 1.7f), new Vector3(0f, up, 0.42f), 56f);
            }

            if (frame < FromBelow)
            {
                var passed = (frame - Moon) / (FromBelow - Moon);
                var up = Mathf.Lerp(4.85f, 5.75f, Ramp.Up(frame, Moon, 84f));
                return Beside(
                    stage, new Vector3(6.7f - 0.7f * passed, up - 0.05f, 0.5f - 0.5f * passed), new Vector3(0f, up, 0.5f), 41f,
                    isInSky: true);
            }

            if (frame < Kick)
            {
                var passed = (frame - FromBelow) / (Kick - FromBelow);
                var up = Mathf.Lerp(4.75f, 6f, Ramp.Up(frame, 118f, 132f));
                return Beside(
                    stage, new Vector3(3.3f, 2.9f, 1.5f - 0.3f * passed), new Vector3(0f, up, 0.55f), 56f, isInSky: true);
            }

            if (frame < Silence)
            {
                var along = Ramp.Up(frame, 150f, 174f);
                var middle = Thrown(Mathf.Lerp(0.75f, ToSurface - 0.55f, along), 0f, 0f);
                return new FinisherShot(
                    stage.World(middle + MoonfallStage.Across * (stage.Side * Mathf.Lerp(4.9f, 4.3f, along)) + Vector3.down * 0.35f),
                    stage.World(middle + Vector3.up * (0.22f + 0.16f * along)), HeightOf(Mathf.Lerp(46f, 54f, along)), 1f, true);
            }

            if (frame < Face)
            {
                var closer = Ramp.Up(frame, Silence, Face);
                return new FinisherShot(
                    stage.World(Thrown(-Mathf.Lerp(5f, 3.9f, closer), Mathf.Lerp(-1.6f, -0.9f, closer), Mathf.Lerp(-1.5f, -1f, closer))),
                    stage.World(Thrown(2f, Mathf.Lerp(0.05f, 0.12f, closer), 0.38f)), HeightOf(Mathf.Lerp(52f, 47f, closer)), 1f, true);
            }

            if (frame < Fall)
            {
                var passed = (frame - Face) / (Fall - Face);
                return new FinisherShot(
                    stage.World(
                        Hanging + MoonfallStage.Throw * (1.6f - 0.42f * passed) + MoonfallStage.Across * (0.62f - 0.12f * passed) +
                        Vector3.up * 0.5f),
                    stage.World(Hanging - MoonfallStage.Across * 0.05f + Vector3.up * 0.56f), HeightOf(46f), 1f, true);
            }

            if (frame < Burst)
            {
                var passed = (frame - Fall) / (Burst - Fall);
                var height = FallAt(frame);
                return Beside(
                    stage, new Vector3(5.8f, 1f + 0.92f * height, 2.2f - 0.7f * passed),
                    new Vector3(0f, 1.3f + 0.97f * height, 0.75f), 54f);
            }

            // Slowly around them while the pieces come down, and then back to the view of the fight.
            var turn = Mathf.Lerp(16f, -2f, Ramp.Up(frame, 284f, 384f)) * Mathf.Deg2Rad;
            var settled = Ramp.Up(frame, 300f, 370f);
            return Beside(
                stage, new Vector3(6.2f * Mathf.Cos(turn), 0.55f + 0.25f * settled, 0.8f + 6.2f * Mathf.Sin(turn)),
                new Vector3(0f, 1.35f - 0.15f * settled, 0.8f), 50f - 7f * Ramp.Up(frame, 300f, 376f),
                1f - Ramp.Up(frame, 376f, 408f));
        }

        /// <summary>A place seen from where the kick into the moon happens.</summary>
        public static Vector3 Thrown(float along, float across, float up) =>
            new Vector3(0f, Height + up, 0f) + MoonfallStage.Throw * along + MoonfallStage.Across * across;

        private static FinisherShot Beside(
            in MoonfallStage stage, Vector3 position, Vector3 target, float fieldOfView, float share = 1f, bool isInSky = false) =>
            new FinisherShot(stage.Seen(position), stage.Seen(target), HeightOf(fieldOfView), share, isInSky);

        private static float HeightOf(float degrees) =>
            2f * Mathf.Atan(Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad) / Shape) * Mathf.Rad2Deg;
    }
}
