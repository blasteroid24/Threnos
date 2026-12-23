#if !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Threnos.Game
{
    /// <summary>
    /// Draws the fight with at most 1080 lines. On a phone more cannot be seen, but every extra line takes time and heat.
    /// The HUD stays at the full resolution of the screen. Not in the Editor, where it would change the asset for good.
    /// </summary>
    internal static class RenderSharpness
    {
        private const float MostLines = 1080f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            // The phone can still be upright here, so the shorter side is what the height will be.
            var lines = Mathf.Min(Screen.width, Screen.height);
            UniversalRenderPipeline.asset.renderScale = Mathf.Min(1f, MostLines / lines);
        }
    }
}
#endif
