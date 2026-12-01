using System;
using NUnit.Framework;

namespace GazeProbe.Tests
{
    public class HeatmapTests
    {
        private static bool[] Block(int rows, int cols, int top, int left, int height, int width)
        {
            var mask = new bool[rows * cols];
            for (int r = top; r < top + height; ++r)
                for (int c = left; c < left + width; ++c) mask[r * cols + c] = true;
            return mask;
        }

        private static int Count(bool[] mask)
        {
            int n = 0;
            foreach (bool m in mask) if (m) ++n;
            return n;
        }

        [Test]
        public void TheEndsAreTheFirstAndLastStops()
        {
            Heatmap.Inferno(0.0, out double r0, out double g0, out double b0);
            Heatmap.Inferno(1.0, out double r1, out double g1, out double b1);
            Assert.IsTrue(r0 == 0.0015 && g0 == 0.0005 && b0 == 0.0139, "nothing is near black");
            Assert.IsTrue(r1 == 0.9884 && g1 == 0.9984 && b1 == 0.6449, "the peak is pale yellow");
        }

        [Test]
        public void HalfWayIsTheMiddleStop()
        {
            Heatmap.Inferno(0.5, out double r, out double g, out double b);
            Assert.IsTrue(r == 0.7355 && g == 0.2155 && b == 0.3303);
        }

        [Test]
        public void BetweenStopsItInterpolates()
        {
            Heatmap.Inferno(0.125, out double r, out _, out _);
            Assert.That(r, Is.EqualTo((0.0015 + 0.3411) / 2).Within(1e-15));
        }

        [Test]
        public void OutOfRangeIsClamped()
        {
            Heatmap.Inferno(-3.0, out double lowR, out _, out _);
            Heatmap.Inferno(7.0, out double highR, out _, out _);
            Assert.IsTrue(lowR == 0.0015 && highR == 0.9884);
        }

        [Test]
        public void AnInnerBlockKeepsOnlyItsRim()
        {
            bool[] edge = Heatmap.RegionEdge(Block(10, 10, 2, 3, 4, 5), 10, 10);
            Assert.AreEqual(4 * 5 - 2 * 3, Count(edge), "a 4 x 5 block has a 14-pixel rim");
            Assert.IsTrue(edge[2 * 10 + 3] && !edge[3 * 10 + 4], "corner in, middle out");
        }

        [Test]
        public void TheCanvasBorderCountsAsOutside()
        {
            bool[] edge = Heatmap.RegionEdge(Block(4, 5, 0, 0, 4, 5), 4, 5);
            Assert.AreEqual(4 * 5 - 2 * 3, Count(edge), "a full canvas is outlined along its border");
        }

        [Test]
        public void WideningIsThreeByThreeAndStaysOnTheCanvas()
        {
            bool[] dot = Heatmap.Widen(Block(5, 5, 2, 2, 1, 1), 5, 5);
            Assert.AreEqual(9, Count(dot), "one pixel grows to 3 x 3");
            bool[] corner = Heatmap.Widen(Block(5, 5, 0, 0, 1, 1), 5, 5);
            Assert.AreEqual(4, Count(corner), "clipped at the corner");
        }

        [Test]
        public void BlendMixesAtTheOpacity()
        {
            MyPlane total = new MyPlane(1, 1, 0.5), picture = new MyPlane(1, 1, 0.2);
            MyPlane r = new MyPlane(1, 1), g = new MyPlane(1, 1), b = new MyPlane(1, 1);
            Heatmap.Blend(total, picture, picture, picture, 0.55, r, g, b);
            Assert.That(r.V[0], Is.EqualTo(0.45 * 0.2 + 0.55 * 0.7355).Within(1e-15), "red");
            Assert.That(b.V[0], Is.EqualTo(0.45 * 0.2 + 0.55 * 0.3303).Within(1e-15), "blue");
        }

        [Test]
        public void FullOpacityIsTheHeatMapAlone()
        {
            MyPlane total = new MyPlane(1, 1, 1.0), picture = new MyPlane(1, 1, 0.2);
            MyPlane r = new MyPlane(1, 1), g = new MyPlane(1, 1), b = new MyPlane(1, 1);
            Heatmap.Blend(total, picture, picture, picture, 1.0, r, g, b);
            Assert.IsTrue(r.V[0] == 0.9884 && g.V[0] == 0.9984 && b.V[0] == 0.6449);
        }

        [Test]
        public void GreyAndPaint()
        {
            var map = new MyPlane(1, 3);
            map.V[1] = 0.25;
            map.V[2] = 1.0;
            MyPlane r = new MyPlane(1, 3), g = new MyPlane(1, 3), b = new MyPlane(1, 3);
            Heatmap.Grey(map, r, g, b);
            Assert.IsTrue(r.V[1] == 0.25 && g.V[1] == 0.25 && b.V[1] == 0.25, "the same value in every channel");
            Heatmap.Paint(new[] { false, false, true }, 0.0, 1.0, 0.53, r, g, b);
            Assert.IsTrue(r.V[2] == 0.0 && g.V[2] == 1.0 && b.V[2] == 0.53, "painted where the mask is set");
            Assert.IsTrue(r.V[1] == 0.25, "and nowhere else");
        }

        // The C++ viewer widens with a 3-wide box filter and keeps whatever is above zero.
        [Test]
        public void WideningMatchesTheBoxFilterVersion()
        {
            var mask = new bool[30 * 40];
            for (int i = 0; i < mask.Length; ++i) mask[i] = (i * 7919) % 11 == 0;
            var line = new MyPlane(30, 40);
            for (int i = 0; i < mask.Length; ++i) line.V[i] = mask[i] ? 1.0 : 0.0;
            MyPlane box = Filters.BoxFilter(line, 3, Border.Nearest);
            bool[] wide = Heatmap.Widen(mask, 30, 40);
            int mismatches = 0;
            for (int i = 0; i < mask.Length; ++i)
                if (wide[i] != box.V[i] > 0.0) ++mismatches;
            Assert.AreEqual(0, mismatches);
        }
    }
}
