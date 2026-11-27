using UnityEngine;

namespace GazeProbe
{
    // Serialised as an int, so new kinds go at the end with an explicit value and existing values never change.
    public enum GazeSourceKind
    {
        Face = 0,
    }

    // Marks something in the scene that draws the eye; the window projects it through the camera into a region.
    [AddComponentMenu("GazeProbe/Gaze Source")]
    public sealed class GazeSource : MonoBehaviour
    {
        [Tooltip("What kind of attraction this is; each kind feeds its own channel.")]
        public GazeSourceKind kind = GazeSourceKind.Face;

        [Tooltip("World-space radius, projected along the camera's up axis to give the region's sigma.")]
        [Min(0f)]
        public float radius = 0.15f;
    }
}
