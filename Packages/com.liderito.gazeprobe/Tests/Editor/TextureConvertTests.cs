using System;
using NUnit.Framework;
using UnityEngine;

namespace GazeProbe.Tests
{
    public class TextureConvertTests
    {
        // Two rows as Unity hands them over, bottom row first: red at the bottom left, blue at the top left.
        private static readonly Color32[] BOTTOM_FIRST =
        {
            new Color32(255, 0, 0, 255), new Color32(0, 0, 0, 128),
            new Color32(0, 0, 255, 255), new Color32(10, 20, 30, 0),
        };

        [Test]
        public void TheTopRowComesFirst()
        {
            TextureConvert.ToPlanes(BOTTOM_FIRST, 2, 2, true, out MyPlane r, out MyPlane g, out MyPlane b);
            Assert.IsTrue(r.Rows == 2 && r.Cols == 2, "same size");
            Assert.IsTrue(b[0, 0] == 1.0 && r[0, 0] == 0.0, "blue at the top left");
            Assert.IsTrue(r[1, 0] == 1.0 && b[1, 0] == 0.0, "red at the bottom left");
        }

        [Test]
        public void TransparencyFlattensOntoWhite()
        {
            TextureConvert.ToPlanes(BOTTOM_FIRST, 2, 2, false, out MyPlane r, out MyPlane g, out MyPlane b);
            Assert.That(r[1, 1], Is.EqualTo(1.0 - 128 / 255.0).Within(1e-15), "half see-through black is light grey");
            Assert.IsTrue(r[0, 1] == 1.0 && g[0, 1] == 1.0 && b[0, 1] == 1.0, "fully see-through is white");
            Assert.That(r[1, 0], Is.EqualTo(1.0).Within(0.0), "opaque pixels are untouched");
        }

        [Test]
        public void OpaqueIgnoresAlpha()
        {
            TextureConvert.ToPlanes(BOTTOM_FIRST, 2, 2, true, out MyPlane r, out MyPlane g, out MyPlane b);
            Assert.IsTrue(r[0, 1] == 10 / 255.0 && g[0, 1] == 20 / 255.0 && b[0, 1] == 30 / 255.0);
        }

        [Test]
        public void EightBitLevelsSurviveARoundTrip()
        {
            var pixels = new Color32[256 * 3];
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = new Color32((byte)(i % 256), (byte)(255 - i % 256), (byte)(i / 256 * 100), 255);
            TextureConvert.ToPlanes(pixels, 256, 3, true, out MyPlane r, out MyPlane g, out MyPlane b);
            var back = new Color32[pixels.Length];
            TextureConvert.ToPixels(r, g, b, back);
            int mismatches = 0;
            for (int i = 0; i < pixels.Length; ++i)
            {
                Color32 p = pixels[i], q = back[i];
                if (p.r != q.r || p.g != q.g || p.b != q.b || q.a != 255) ++mismatches;
            }
            Assert.AreEqual(0, mismatches);
        }

        [Test]
        public void AWrongPixelCountIsRefused()
        {
            Assert.Throws<ArgumentException>(() =>
                TextureConvert.ToPlanes(BOTTOM_FIRST, 3, 2, true, out MyPlane r, out MyPlane g, out MyPlane b));
        }
    }
}
