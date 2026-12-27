using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Threnos.Game
{
    /// <summary>
    /// Draws the fight with at most 1080 lines, and with fewer on a phone that cannot keep up. On a phone more cannot be seen, but every
    /// extra line takes time and heat. The HUD stays at the full resolution of the screen. Not in the Editor, where it would change the
    /// asset for good.
    /// </summary>
    internal static class RenderSharpness
    {
        private static Sharpness _sharpness;

        /// <summary>With how many lines the fight is drawn.</summary>
        public static int Lines => Application.isEditor ? ShortSide : Mathf.Min(_sharpness.Lines, ShortSide);

        /// <summary>The phone can still be upright at the start, so the shorter side is what the height will be.</summary>
        private static int ShortSide => Mathf.Min(Screen.width, Screen.height);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            _sharpness = new Sharpness();
            Apply();
        }

        /// <summary>Call in every rendered frame of a fight.</summary>
        /// <param name="drawingSeconds">What the graphics chip needed for a picture, or 0 when it is not known.</param>
        public static void Look(float seconds, double drawingSeconds)
        {
            if (Application.isMobilePlatform && _sharpness.Look(seconds, drawingSeconds)) Apply();
        }

        private static void Apply()
        {
            if (!Application.isEditor) UniversalRenderPipeline.asset.renderScale = Lines / (float)ShortSide;
        }
    }
}
