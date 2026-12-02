using UnityEngine;

namespace AllTheCircles.Game
{
    /// <summary>
    /// Builds the whole sandbox from code when you press Play, so no scenes or prefabs need
    /// hand-authoring yet. Open any scene (even an empty one) and press Play.
    /// Add a <see cref="NoAutoBootstrap"/> component to a scene to opt out.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindFirstObjectByType<GameRoot>() != null) return;
            if (Object.FindFirstObjectByType<NoAutoBootstrap>() != null) return;
            new GameObject("AllTheCircles").AddComponent<GameRoot>();
        }
    }

    /// <summary>Marker: put this on any object in a scene that should NOT get the sandbox auto-created.</summary>
    public sealed class NoAutoBootstrap : MonoBehaviour { }
}
