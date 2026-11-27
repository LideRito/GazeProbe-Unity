using System;
using NUnit.Framework;

namespace GazeProbe.Tests
{
    public class OklabTests
    {
        [Test]
        public void SrgbEndpointsAndMidpoint()
        {
            Assert.That(Oklab.SrgbToLinear(0.0), Is.EqualTo(0.0).Within(0.0));
            Assert.That(Oklab.SrgbToLinear(1.0), Is.EqualTo(1.0).Within(1e-15));
            Assert.That(Oklab.SrgbToLinear(0.5), Is.EqualTo(0.21404114048223255).Within(1e-15));
        }

        // The curve is piecewise, so the two halves have to meet at the 0.04045 join.
        [Test]
        public void TheTwoHalvesMeet()
        {
            Assert.That(Oklab.SrgbToLinear(0.04045 - 1e-12),
                        Is.EqualTo(Oklab.SrgbToLinear(0.04045 + 1e-12)).Within(1e-8));
        }

        // sRGB red, which CSS Color 4 lists as oklch(62.8% 0.2577 29.23).
        [Test]
        public void RedMatchesCssColor4()
        {
            Lab red = Oklab.FromSrgb(1.0, 0.0, 0.0);
            Assert.That(red.L, Is.EqualTo(0.628).Within(5e-4), "lightness");
            Assert.That(Math.Sqrt(red.A * red.A + red.B * red.B), Is.EqualTo(0.2577).Within(5e-5), "chroma");
            Assert.That(Math.Atan2(red.B, red.A) * 180.0 / Math.PI, Is.EqualTo(29.23).Within(5e-3), "hue");
        }

        // Not zero: the published LMS rows do not sum to exactly 1, leaving ~3.7e-8 at white.
        [Test]
        public void GreyStaysAchromatic()
        {
            double worst = 0.0;
            for (int i = 0; i <= 32; ++i)
            {
                Lab grey = Oklab.FromSrgb(i / 32.0, i / 32.0, i / 32.0);
                worst = Math.Max(worst, Math.Max(Math.Abs(grey.A), Math.Abs(grey.B)));
            }
            Assert.That(worst, Is.EqualTo(0.0).Within(1e-6));
        }

        [Test]
        public void WhiteAndBlackLightness()
        {
            Assert.That(Oklab.FromSrgb(1.0, 1.0, 1.0).L, Is.EqualTo(1.0).Within(1e-6));
            Assert.That(Oklab.FromSrgb(0.0, 0.0, 0.0).L, Is.EqualTo(0.0).Within(1e-9));
        }

        // Lightness has to be monotonic in grey level or every value measure is meaningless.
        [Test]
        public void LightnessRisesWithGreyLevel()
        {
            double previous = -1.0;
            for (int i = 0; i <= 64; ++i)
            {
                double l = Oklab.FromSrgb(i / 64.0, i / 64.0, i / 64.0).L;
                Assert.That(l, Is.GreaterThan(previous), $"grey level {i}/64");
                previous = l;
            }
        }

        [Test]
        public void OutOfGamutInputStaysFinite()
        {
            Lab beyond = Oklab.FromSrgb(0.0, 0.0, 1.2);
            Assert.IsTrue(double.IsFinite(beyond.L) && double.IsFinite(beyond.A) && double.IsFinite(beyond.B));
        }

        [Test]
        public void AFlatPatchStaysFlat()
        {
            const int n = 8;
            var r = new MyPlane(n, n, 0.8);
            var g = new MyPlane(n, n, 0.3);
            var b = new MyPlane(n, n, 0.2);
            PreparedImage flat = Oklab.Convert(r, g, b);
            double spread = 0.0;
            for (int i = 0; i < flat.L.Size; ++i)
                spread = Math.Max(spread, Math.Abs(flat.L.V[i] - flat.L.V[0]));
            Assert.That(spread, Is.EqualTo(0.0).Within(0.0));
        }
    }
}
