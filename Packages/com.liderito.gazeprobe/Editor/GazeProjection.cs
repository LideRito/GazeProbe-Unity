using System.Collections.Generic;
using UnityEngine;

namespace GazeProbe
{
    // Turns the gaze sources in a scene into regions on the camera's picture.
    public static class GazeProjection
    {
        public static List<FaceRegion> FromScene(Camera camera, int width, int height)
        {
            GazeSource[] sources = Object.FindObjectsByType<GazeSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            return Project(camera, sources, width, height);
        }

        // Sources behind the camera or with their centre off the picture are left out; nothing tests whether they are hidden.
        public static List<FaceRegion> Project(Camera camera, IEnumerable<GazeSource> sources, int width, int height)
        {
            var regions = new List<FaceRegion>();
            foreach (GazeSource source in sources)
            {
                if (source == null || !source.isActiveAndEnabled || source.kind != GazeSourceKind.Face) continue;
                Vector3 centre = source.transform.position;
                Vector3 v = camera.WorldToViewportPoint(centre);
                if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
                // The radius is measured along the camera's up axis, so it stays a radius however the head is turned.
                Vector3 e = camera.WorldToViewportPoint(centre + camera.transform.up * source.radius);
                regions.Add(FaceRegion.FromViewport(v.x, v.y, e.y, width, height));
            }
            return regions;
        }
    }
}
