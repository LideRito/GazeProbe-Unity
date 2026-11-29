using System;
using NUnit.Framework;

namespace GazeProbe.Tests
{
    public class FilterTests
    {
        private static double MaxAbsDiff(MyPlane p, double value)
        {
            double worst = 0.0;
            for (int i = 0; i < p.Size; ++i) worst = Math.Max(worst, Math.Abs(p.V[i] - value));
            return worst;
        }

        private static double MaxAbsDiff(MyPlane a, MyPlane b)
        {
            Assert.IsTrue(a.Rows == b.Rows && a.Cols == b.Cols, "shape mismatch");
            double worst = 0.0;
            for (int i = 0; i < a.Size; ++i) worst = Math.Max(worst, Math.Abs(a.V[i] - b.V[i]));
            return worst;
        }

        private static readonly MyPlane FLAT = new MyPlane(20, 30, 0.37);

        [Test]
        public void WindowSizes()
        {
            Assert.AreEqual(21, Filters.WindowSize(1024, 715), "a 1024 edge");
            Assert.AreEqual(3, Filters.WindowSize(40, 30), "never below 3");
            Assert.AreEqual(11, Filters.WindowSize(500, 100), "an even window is made odd");
        }

        // Reflect repeats the edge sample, so a 3-wide box at the start of 0,1,2... averages 0,0,1.
        [Test]
        public void BoxReflectsAtTheEdges()
        {
            var ramp = new MyPlane(1, 8);
            for (int c = 0; c < 8; ++c) ramp[0, c] = c;
            MyPlane boxed = Filters.BoxFilter(ramp, 3, Border.Reflect);
            Assert.That(boxed[0, 0], Is.EqualTo(1.0 / 3.0).Within(1e-15), "first sample");
            Assert.That(boxed[0, 3], Is.EqualTo(3.0).Within(1e-15), "plain mean inside");
            Assert.That(boxed[0, 7], Is.EqualTo(20.0 / 3.0).Within(1e-15), "last sample");
        }

        [Test]
        public void AnEvenBoxCoversIMinus2ToIPlus1()
        {
            var impulse = new MyPlane(1, 9);
            impulse[0, 4] = 1.0;
            MyPlane even = Filters.BoxFilter(impulse, 4, Border.Nearest);
            Assert.AreEqual(0.0, even[0, 2]);
            Assert.AreEqual(0.25, even[0, 3]);
            Assert.AreEqual(0.25, even[0, 6]);
            Assert.AreEqual(0.0, even[0, 7]);
        }

        [Test]
        public void FiltersLeaveAFlatFieldAlone()
        {
            Assert.That(MaxAbsDiff(Filters.BoxFilter(FLAT, 5, Border.Reflect), 0.37), Is.EqualTo(0.0).Within(1e-15), "box");
            Assert.That(MaxAbsDiff(Filters.GaussianFilter(FLAT, 2.5, Border.Nearest), 0.37), Is.EqualTo(0.0).Within(1e-15), "gaussian");
            Assert.That(MaxAbsDiff(Filters.Blur(FLAT, 40.0), 0.37), Is.EqualTo(0.0).Within(1e-15), "wide blur");
        }

        [Test]
        public void GaussianOfAnImpulse()
        {
            var dot = new MyPlane(41, 41);
            dot[20, 20] = 1.0;
            MyPlane g = Filters.GaussianFilter(dot, 3.0, Border.Nearest);
            double mass = 0.0;
            for (int i = 0; i < g.Size; ++i) mass += g.V[i];
            Assert.That(mass, Is.EqualTo(1.0).Within(1e-14), "keeps the mass");
            Assert.IsTrue(g[20, 15] == g[20, 25] && g[15, 20] == g[25, 20], "symmetric");
            Assert.IsTrue(g[20, 32] > 0.0 && g[20, 33] == 0.0, "radius is 4 sigma");
        }

        // Linear interpolation is exact on a linear ramp, in both directions.
        [Test]
        public void CornerResizeOfARamp()
        {
            var line = new MyPlane(1, 4);
            for (int c = 0; c < 4; ++c) line[0, c] = c;
            MyPlane wide = Filters.ResizeLinear(line, 1, 8, Align.Corners);
            double worst = 0.0;
            for (int c = 0; c < 8; ++c) worst = Math.Max(worst, Math.Abs(wide[0, c] - c * 3.0 / 7.0));
            Assert.That(worst, Is.EqualTo(0.0).Within(1e-15), "upsampling stays linear");
            Assert.That(wide[0, 7], Is.EqualTo(3.0).Within(0.0), "the last sample lines up");
            MyPlane back = Filters.ResizeLinear(wide, 1, 4, Align.Corners);
            Assert.That(back[0, 2], Is.EqualTo(2.0).Within(1e-15), "down again recovers it");
        }

        // Centre alignment averages each pair of 0, 1, 2, 3 on the way down, and holds the edges on the way up.
        [Test]
        public void CentreResize()
        {
            var line = new MyPlane(1, 4);
            for (int c = 0; c < 4; ++c) line[0, c] = c;
            MyPlane halved = Filters.ResizeLinear(line, 1, 2, Align.Centres);
            Assert.AreEqual(0.5, halved[0, 0]);
            Assert.AreEqual(2.5, halved[0, 1]);

            var pair = new MyPlane(1, 2);
            pair[0, 1] = 1.0;
            MyPlane doubled = Filters.ResizeLinear(pair, 1, 4, Align.Centres);
            Assert.AreEqual(0.0, doubled[0, 0]);
            Assert.AreEqual(0.25, doubled[0, 1]);
            Assert.AreEqual(0.75, doubled[0, 2]);
            Assert.AreEqual(1.0, doubled[0, 3]);
        }

        [Test]
        public void BlurOfAStep()
        {
            var step = new MyPlane(12, 80);
            for (int r = 0; r < 12; ++r)
                for (int c = 0; c < 80; ++c) step[r, c] = c < 40 ? 0.0 : 1.0;
            MyPlane soft = Filters.Blur(step, 20.0);
            for (int c = 1; c < 80; ++c)
                Assert.IsTrue(soft[6, c] >= soft[6, c - 1] - 1e-15, $"a wide blur rises monotonically at column {c}");
            Assert.IsTrue(soft[6, 0] >= 0.0 && soft[6, 79] <= 1.0, "stays inside the step's range");
            Assert.That(MaxAbsDiff(Filters.Blur(step, 3.0), Filters.GaussianFilter(step, 3.0, Border.Nearest)),
                        Is.EqualTo(0.0).Within(0.0), "a narrow blur is a plain gaussian");
        }

        [Test]
        public void LocalStdOfAFlatFieldIsNearZero()
        {
            Assert.That(MaxAbsDiff(Filters.LocalStd(FLAT, 5), 0.0), Is.EqualTo(0.0).Within(1e-7));
        }

        // A 5-wide window across a 0.2 / 0.8 edge sees three of one and two of the other.
        [Test]
        public void LocalStdAcrossAnEdge()
        {
            var edge = new MyPlane(30, 60);
            for (int r = 0; r < 30; ++r)
                for (int c = 0; c < 60; ++c) edge[r, c] = c < 30 ? 0.2 : 0.8;
            MyPlane spread = Filters.LocalStd(edge, 5);
            Assert.That(spread[15, 29], Is.EqualTo(Math.Sqrt(0.0864)).Within(1e-12), "at the edge");
            Assert.That(spread[15, 5], Is.EqualTo(0.0).Within(1e-7), "zero away from it");
            Assert.That(spread[15, 30], Is.EqualTo(spread[15, 29]).Within(1e-15), "symmetric about it");
        }

        [Test]
        public void ShrinkingKeepsTheAspectAndNeverEnlarges()
        {
            MyPlane shrunk = Filters.Shrink(new MyPlane(30, 40), 20);
            Assert.IsTrue(shrunk.Rows == 15 && shrunk.Cols == 20, "30 x 40 to a long edge of 20");
            MyPlane kept = Filters.Shrink(new MyPlane(30, 40), 4096);
            Assert.IsTrue(kept.Rows == 30 && kept.Cols == 40, "a larger long edge leaves it alone");
        }

        // Output pixel j covers input pixels 2j and 2j + 1, so a ramp c should read 2j + 0.5 there.
        [Test]
        public void ShrinkingDoesNotShiftThePicture()
        {
            var ramp = new MyPlane(30, 40);
            for (int r = 0; r < 30; ++r)
                for (int c = 0; c < 40; ++c) ramp[r, c] = c;
            MyPlane half = Filters.Shrink(ramp, 20);
            double worst = 0.0;
            for (int j = 1; j < 19; ++j) worst = Math.Max(worst, Math.Abs(half[7, j] - (2 * j + 0.5)));
            Assert.That(worst, Is.EqualTo(0.0).Within(1e-12), "away from the edges");
            Assert.That(MaxAbsDiff(Filters.Shrink(new MyPlane(30, 40, 0.7), 20), 0.7), Is.EqualTo(0.0).Within(1e-15),
                        "a flat field stays flat");
        }
    }
}
