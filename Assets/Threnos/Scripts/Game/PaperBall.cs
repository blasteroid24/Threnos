using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A crumpled figure on its way to the floor. First the figure itself draws in, then one small ball stands for it.</summary>
    internal struct PaperBall
    {
        public const float Size = 0.36f;
        private const float RollPerTick = 9f;

        private Vector3 _from;
        private Vector3 _push;
        private Vector3 _apart;
        private bool _isTorn;

        /// <summary>Ticks since it began, or below 0 when there is none.</summary>
        public float Age { get; private set; }

        public bool IsThere => Age >= 0f;
        public Vector3 Place => PaperPath.Falling(_from, _push, Age);
        public Quaternion Turn => Quaternion.AngleAxis(RollPerTick * Mathf.Min(Age, 30f), new Vector3(0.7f, 0.2f, 0.6f).normalized);

        public void Forget() => Age = -1f;

        /// <param name="push">Meters on the first tick.</param>
        /// <param name="apart">How far each half goes to its side, or nothing for a sheet that stays whole.</param>
        public void Start(Vector3 from, Vector3 push, Vector3 apart = default)
        {
            _from = from;
            _push = push;
            _apart = apart;
            _isTorn = apart != Vector3.zero;
            Age = 0f;
        }

        public void Tick(float pace) => Age += pace;

        /// <summary>Shows it, as the figure or as a ball, or as two for a torn one.</summary>
        /// <param name="size">1 is all of it.</param>
        public void Show(PaperFigure figure, PaperSheets sheets, float size = 1f)
        {
            var half = Vector3.Lerp(Vector3.zero, _apart, 1f - Mathf.Pow(0.86f, Age));
            if (Age < PaperPath.CrumpleTicks)
            {
                figure.Crumple(Place, Age / PaperPath.CrumpleTicks);
                figure.Rip(half);
                figure.Upload();
                return;
            }

            if (figure.IsShown) figure.Hide();
            if (!_isTorn)
            {
                sheets.Show(sheets.Ball, new Pose(Place, Turn), Size * size);
                return;
            }

            sheets.Show(sheets.Ball, new Pose(Place + half, Turn), Size * 0.72f * size);
            sheets.Show(sheets.Ball, new Pose(Place - half, Quaternion.Inverse(Turn)), Size * 0.66f * size);
        }
    }
}
