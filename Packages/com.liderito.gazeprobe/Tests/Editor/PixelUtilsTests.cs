using NUnit.Framework;

namespace GazeProbe.Tests
{
    public class PixelUtilsTests
    {
        [Test]
        public void HalvesRoundToEven()
        {
            Assert.AreEqual(2, PixelUtils.RoundHalfEven(2.5));
            Assert.AreEqual(4, PixelUtils.RoundHalfEven(3.5));
            Assert.AreEqual(0, PixelUtils.RoundHalfEven(-0.5));
        }

        [Test]
        public void EverythingElseToTheNearest()
        {
            Assert.AreEqual(2, PixelUtils.RoundHalfEven(2.4));
            Assert.AreEqual(3, PixelUtils.RoundHalfEven(2.6));
        }

        [Test]
        public void LevelsSpan0To255()
        {
            Assert.AreEqual(0, PixelUtils.ToLevel(0.0));
            Assert.AreEqual(255, PixelUtils.ToLevel(1.0));
        }

        [Test]
        public void AHalfIsLevel128()
        {
            Assert.AreEqual(128, PixelUtils.ToLevel(0.5));
        }

        [Test]
        public void OutOfRangeIsClamped()
        {
            Assert.AreEqual(0, PixelUtils.ToLevel(-0.2));
            Assert.AreEqual(255, PixelUtils.ToLevel(1.3));
        }

        [Test]
        public void ALongEdgeScalesExactly()
        {
            Assert.AreEqual(640, PixelUtils.ScaledSize(1024, 0.625));
        }

        [Test]
        public void AScaledEdgeKeepsAtLeastOnePixel()
        {
            Assert.AreEqual(1, PixelUtils.ScaledSize(3, 0.1));
        }
    }
}
