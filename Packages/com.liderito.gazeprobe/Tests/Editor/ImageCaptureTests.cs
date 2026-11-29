using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GazeProbe.Tests
{
    public class ImageCaptureTests
    {
        // A 3 x 2 RGBA PNG. Top row: red, black at alpha 128, white. Bottom row: green, blue, yellow at alpha 0.
        private const string TINY_PNG =
            "iVBORw0KGgoAAAANSUhEUgAAAAMAAAACCAYAAACddGYaAAAAF0lEQVR42mP4z8AARAwN/4EAxAQRYCYAm4cMdcJV2NgAAAAASUVORK5CYII=";

        private static string WriteTemp(byte[] bytes)
        {
            string path = Path.Combine(Path.GetTempPath(), "gazeprobe_" + Guid.NewGuid().ToString("N") + ".png");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        // The red-dot check: what the file stores as its top-left pixel has to land on the plane's (0, 0).
        [Test]
        public void TheFilesTopLeftIsThePlanesOrigin()
        {
            string path = WriteTemp(Convert.FromBase64String(TINY_PNG));
            try
            {
                Color32[] pixels = ImageCapture.FromFile(path, out int width, out int height);
                Assert.IsTrue(width == 3 && height == 2, "size");
                TextureConvert.ToPlanes(pixels, width, height, false, out MyPlane r, out MyPlane g, out MyPlane b);
                Assert.IsTrue(r[0, 0] == 1.0 && g[0, 0] == 0.0 && b[0, 0] == 0.0, "red at the top left");
                Assert.IsTrue(g[1, 0] == 1.0 && r[1, 0] == 0.0, "green at the bottom left");
                Assert.That(r[0, 1], Is.EqualTo(1.0 - 128 / 255.0).Within(1e-15), "alpha survives decoding");
                Assert.IsTrue(r[1, 2] == 1.0 && g[1, 2] == 1.0 && b[1, 2] == 1.0, "a see-through pixel is white");
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ANonImageIsAnError()
        {
            string path = WriteTemp(new byte[] { 1, 2, 3, 4 });
            try
            {
                Assert.Throws<InvalidDataException>(() => ImageCapture.FromFile(path, out int w, out int h));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
