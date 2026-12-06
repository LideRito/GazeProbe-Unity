using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GazeProbe.Tests
{
    // These build a few objects in the open scene and always remove them again.
    public class CameraTests
    {
        // Far from the origin, so whatever is in the open scene stays out of the test camera's view.
        private static readonly Vector3 FAR_AWAY = new Vector3(5000f, 5000f, 5000f);

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        [TearDown]
        public void RemoveWhatWasMade()
        {
            foreach (UnityEngine.Object o in _made)
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        private T Keep<T>(T o) where T : UnityEngine.Object
        {
            _made.Add(o);
            return o;
        }

        private Camera MakeCamera(Vector3 position)
        {
            var go = Keep(new GameObject("GazeProbe test camera"));
            go.transform.position = position;
            Camera camera = go.AddComponent<Camera>();
            // Rendered only when asked, never on its own into the Game view.
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            return camera;
        }

        private void MakeQuad(Vector3 position, Vector2 size, Color32 colour)
        {
            GameObject quad = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad));
            quad.transform.position = position;
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var material = Keep(new Material(Shader.Find("Unlit/Color")));
            material.color = colour;
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // The 4.1 and 4.2 checks for camera input: an Unlit (128, 128, 128) plane reads back as 128, the right way up.
        [Test]
        public void AGreyPlaneComesBackAt128TheRightWayUp()
        {
            Camera camera = MakeCamera(FAR_AWAY);
            camera.orthographic = true;
            camera.orthographicSize = 1f;
            camera.aspect = 1.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            // The view spans x in [-1.5, 1.5] and y in [-1, 1]; the red patch covers its top-left corner.
            MakeQuad(FAR_AWAY + new Vector3(0f, 0f, 5f), new Vector2(4f, 3f), new Color32(128, 128, 128, 255));
            MakeQuad(FAR_AWAY + new Vector3(-1.25f, 0.75f, 4f), new Vector2(0.5f, 0.5f), new Color32(255, 0, 0, 255));

            Color32[] pixels = ImageCapture.FromCamera(camera, 60, 40);
            Assert.IsTrue(camera.targetTexture == null, "the camera is given back its own target");
            TextureConvert.ToPlanes(pixels, 60, 40, true, out MyPlane r, out MyPlane g, out MyPlane b);
            Assert.IsTrue(PixelUtils.ToLevel(r[2, 2]) > 200 && PixelUtils.ToLevel(g[2, 2]) < 50, "red at the top left");
            // About 55 would mean linear values; about 186 would mean the colour was encoded twice.
            Assert.That(PixelUtils.ToLevel(g[30, 45]), Is.EqualTo(128).Within(1), "grey keeps its level");
            Assert.That(PixelUtils.ToLevel(r[2, 57]), Is.EqualTo(128).Within(1), "the top right is not mirrored");
        }

        // With a 60-degree view at distance 10, the picture's height spans 2 × 10 × tan 30° world units.
        [Test]
        public void SourcesProjectIntoPixelRegions()
        {
            Camera camera = MakeCamera(Vector3.zero);
            camera.fieldOfView = 60f;
            camera.aspect = 1f;
            double pixelsPerUnit = 100.0 / (2.0 * 10.0 * Math.Tan(Math.PI / 6.0));

            GazeSource Source(Vector3 at)
            {
                var go = Keep(new GameObject("GazeProbe test source"));
                go.transform.position = at;
                GazeSource s = go.AddComponent<GazeSource>();
                s.radius = 1f;
                return s;
            }

            var sources = new[] { Source(new Vector3(0f, 0f, 10f)), Source(new Vector3(0f, 0f, -10f)), Source(new Vector3(3f, 3f, 10f)) };
            List<FaceRegion> regions = GazeProjection.Project(camera, sources, 100, 100);
            Assert.AreEqual(2, regions.Count, "the one behind the camera is left out");
            Assert.That(regions[0].CentreX, Is.EqualTo(50.0).Within(0.01), "straight ahead is the middle");
            Assert.That(regions[0].CentreY, Is.EqualTo(50.0).Within(0.01), "in both directions");
            Assert.That(regions[0].SigmaX, Is.EqualTo(pixelsPerUnit).Within(0.01), "a radius of 1 in pixels");
            Assert.That(regions[1].CentreX, Is.EqualTo(50.0 + 3.0 * pixelsPerUnit).Within(0.01), "right is right");
            Assert.That(regions[1].CentreY, Is.EqualTo(50.0 - 3.0 * pixelsPerUnit).Within(0.01), "up is towards the top");
        }
    }
}
