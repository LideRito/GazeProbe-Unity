using System;
using NUnit.Framework;

namespace GazeProbe.Tests
{
    public class SaliencyTests
    {
        private static readonly FaceRegion[] NO_FACES = new FaceRegion[0];

        private static PreparedImage Grey(int rows, int cols, double l)
        {
            return new PreparedImage(new MyPlane(rows, cols, l), new MyPlane(rows, cols), new MyPlane(rows, cols));
        }

        private static void Disc(PreparedImage img, int cr, int cc, int radius, double l, double a, double b)
        {
            for (int r = cr - radius; r <= cr + radius; ++r)
            {
                for (int c = cc - radius; c <= cc + radius; ++c)
                {
                    if ((r - cr) * (r - cr) + (c - cc) * (c - cc) > radius * radius) continue;
                    img.L[r, c] = l;
                    img.A[r, c] = a;
                    img.B[r, c] = b;
                }
            }
        }

        private static double Largest(MyPlane p)
        {
            double m = 0.0;
            for (int i = 0; i < p.Size; ++i) m = Math.Max(m, Math.Abs(p.V[i]));
            return m;
        }

        // Distance in pixels from the fixation to (row, col).
        private static double PixelsFrom(FixationPoint f, int rows, int cols, double row, double col)
        {
            double dx = f.X * cols - col, dy = f.Y * rows - row;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static SaliencyModel OneDot()
        {
            PreparedImage one = Grey(120, 160, 0.5);
            Disc(one, 30, 40, 6, 0.9, 0.12, 0.06);
            var model = new SaliencyModel();
            model.SetImage(one, NO_FACES);
            return model;
        }

        [Test]
        public void ChannelsAreNamedInOrder()
        {
            Assert.IsTrue(Channels.Name(Channel.Contrast) == "contrast" && Channels.Name(Channel.Colour) == "colour" &&
                          Channels.Name(Channel.Chroma) == "chroma" && Channels.Name(Channel.Face) == "face" &&
                          Channels.Name(Channel.Centre) == "centre");
        }

        [Test]
        public void AFlatPictureLeavesOnlyTheCentre()
        {
            var flat = new SaliencyModel();
            flat.SetImage(Grey(81, 121, 0.5), NO_FACES);
            Assert.That(Largest(flat.ChannelMap(Channel.Contrast)), Is.EqualTo(0.0).Within(0.0), "no contrast");
            Assert.That(Largest(flat.ChannelMap(Channel.Colour)), Is.EqualTo(0.0).Within(0.0), "no colour contrast");
            Assert.That(Largest(flat.ChannelMap(Channel.Chroma)), Is.EqualTo(0.0).Within(0.0), "no chroma");
            Assert.That(Largest(flat.ChannelMap(Channel.Face)), Is.EqualTo(0.0).Within(0.0), "no faces");
            Assert.That(Largest(flat.ChannelMap(Channel.Centre)), Is.EqualTo(1.0).Within(0.0), "only the centre is left");
            Assert.IsTrue(Math.Abs(flat.Fixation.X - 0.5) <= 1.0 / 121 && Math.Abs(flat.Fixation.Y - 0.5) <= 1.0 / 81,
                          "so the eye lands in the middle");
        }

        // Contrast is an edge measure, so the eye lands on the dot's rim rather than its middle.
        [Test]
        public void ABrightSaturatedDotDrawsTheEyeOntoIt()
        {
            Assert.IsTrue(PixelsFrom(OneDot().Fixation, 120, 160, 30, 40) <= 6.0);
        }

        [Test]
        public void SharesAddUpToTheWhole()
        {
            SaliencyModel model = OneDot();
            double shares = 0.0, topShares = 0.0;
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                shares += model.Share((Channel)c);
                topShares += model.TopShare((Channel)c);
            }
            Assert.That(shares, Is.EqualTo(1.0).Within(1e-12), "whole picture");
            Assert.That(topShares, Is.EqualTo(1.0).Within(1e-12), "top region");
        }

        // Two equal peaks: the answer is one of them, never the empty gap between.
        [Test]
        public void TwoPeaksLandOnOneOfThem()
        {
            PreparedImage two = Grey(100, 200, 0.5);
            Disc(two, 50, 40, 6, 0.9, 0.12, 0.06);
            Disc(two, 50, 160, 6, 0.9, 0.12, 0.06);
            var pair = new SaliencyModel();
            pair.SetImage(two, NO_FACES);
            double nearOne = Math.Min(PixelsFrom(pair.Fixation, 100, 200, 50, 40),
                                      PixelsFrom(pair.Fixation, 100, 200, 50, 160));
            Assert.IsTrue(nearOne <= 6.0, "lands on one of them");
            Assert.IsTrue(PixelsFrom(pair.Fixation, 100, 200, 50, 100) > 40.0, "not in the gap between them");
        }

        // A gently varying background with an accent covering 1% of the canvas.
        [Test]
        public void ASmallAccentReachesTheTop()
        {
            PreparedImage accent = Grey(100, 100, 0.5);
            for (int r = 0; r < 100; ++r)
                for (int c = 0; c < 100; ++c) accent.A[r, c] = 0.05 * c / 99.0;
            for (int r = 45; r < 55; ++r)
                for (int c = 45; c < 55; ++c) accent.A[r, c] = 0.2;
            MyPlane stretched = Channels.Stretch(Channels.Chroma(accent));
            Assert.That(stretched[50, 50], Is.EqualTo(1.0).Within(0.0), "reaches the top");
            Assert.IsTrue(stretched[10, 99] < 0.5, "stays apart from the background");
        }

        [Test]
        public void FlatChannelsStretchToZero()
        {
            var dust = new MyPlane(50, 50);
            for (int i = 0; i < dust.Size; ++i) dust.V[i] = 0.5 + 1e-6 * ((i * 7919) % 13) / 13.0;
            Assert.That(Largest(Channels.Stretch(dust)), Is.EqualTo(0.0).Within(0.0), "rounding noise is not a signal");
            Assert.That(Largest(Channels.Stretch(new MyPlane(10, 10, 0.3))), Is.EqualTo(0.0).Within(0.0), "a constant");
        }

        [Test]
        public void TheTopRegionIsTheTopTenthOfTheRange()
        {
            var levels = new MyPlane(1, 3);
            levels[0, 1] = 0.5;
            levels[0, 2] = 1.0;
            Assert.That(Channels.TopLevel(levels), Is.EqualTo(0.9).Within(1e-15), "starts at 0.9");
            bool[] top = Channels.TopRegion(levels);
            Assert.IsTrue(!top[0] && !top[1] && top[2], "only the highest sample is in it");
            bool[] blank = Channels.TopRegion(new MyPlane(4, 4));
            Assert.IsTrue(Array.IndexOf(blank, true) < 0, "a blank total has no top region");
        }

        [Test]
        public void AFaceIsAGaussianAsWideAsItsBox()
        {
            MyPlane face = Channels.Face(new[] { FaceRegion.FromBox(10, 30, 20, 40) }, 100, 80);
            Assert.That(face[50, 20], Is.EqualTo(1.0).Within(0.0), "peaks at its centre");
            Assert.That(face[50, 30], Is.EqualTo(Math.Exp(-0.5)).Within(1e-15), "exp(-1/2) at the box's side");
            Assert.That(face[30, 20], Is.EqualTo(Math.Exp(-0.5)).Within(1e-15), "and at its top");
            MyPlane both = Channels.Face(new[] { FaceRegion.FromBox(10, 30, 20, 40), FaceRegion.FromBox(14, 30, 20, 40) }, 100, 80);
            Assert.That(Largest(both), Is.EqualTo(1.0).Within(0.0), "overlapping faces do not add up");
        }

        // Viewport y counts up from the bottom; a region's centre counts down from the top.
        [Test]
        public void AViewportPointIsFlippedIntoPixels()
        {
            FaceRegion f = FaceRegion.FromViewport(0.25, 0.8, 0.9, 200, 100);
            Assert.That(f.CentreX, Is.EqualTo(50.0).Within(1e-12), "x scales with the width");
            Assert.That(f.CentreY, Is.EqualTo(20.0).Within(1e-12), "high in the viewport is near the top");
            Assert.That(f.SigmaX, Is.EqualTo(10.0).Within(1e-12), "the projected radius, in pixels");
            Assert.That(f.SigmaY, Is.EqualTo(10.0).Within(1e-12), "the same both ways");
        }

        [Test]
        public void AZeroRadiusStillMakesAUsableFace()
        {
            FaceRegion f = FaceRegion.FromViewport(0.5, 0.5, 0.5, 100, 100);
            Assert.That(f.SigmaX, Is.EqualTo(0.5).Within(0.0), "as narrow as a one-pixel box");
            MyPlane face = Channels.Face(new[] { f }, 100, 100);
            Assert.That(face[50, 50], Is.EqualTo(1.0).Within(0.0), "and no division by zero");
        }

        // A face off to one side of an empty picture: only the centre prior pulls the other way.
        [Test]
        public void AFaceDrawsTheEyeOntoIt()
        {
            var withFace = new SaliencyModel();
            withFace.SetImage(Grey(120, 160, 0.5), new[] { FaceRegion.FromBox(100, 60, 30, 36) });
            Assert.IsTrue(PixelsFrom(withFace.Fixation, 120, 160, 78, 115) <= 15.0, "lands on the face");
            Assert.IsTrue(withFace.TopShare(Channel.Face) > 0.5, "the face channel explains most of it");
        }

        [Test]
        public void ANewWeightOnlyRecombines()
        {
            SaliencyModel model = OneDot();
            MyPlane colourBefore = model.ChannelMap(Channel.Colour).Clone();
            MyPlane totalBefore = model.Total.Clone();
            model.SetWeight(Channel.Colour, 2.0);

            MyPlane colourAfter = model.ChannelMap(Channel.Colour);
            double channelMoved = 0.0, totalMoved = 0.0;
            for (int i = 0; i < totalBefore.Size; ++i)
            {
                channelMoved = Math.Max(channelMoved, Math.Abs(colourAfter.V[i] - colourBefore.V[i]));
                totalMoved = Math.Max(totalMoved, Math.Abs(model.Total.V[i] - totalBefore.V[i]));
            }
            Assert.That(channelMoved, Is.EqualTo(0.0).Within(0.0), "the channels are left alone");
            Assert.IsTrue(totalMoved > 0.0, "but the total changes");
        }

        [Test]
        public void ANegativeWeightCountsAsZero()
        {
            SaliencyModel model = OneDot();
            model.SetWeight(Channel.Chroma, -1.0);
            Assert.That(model.Share(Channel.Chroma), Is.EqualTo(0.0).Within(0.0));
        }

        [Test]
        public void AllWeightsOffLeavesNothingToLookAt()
        {
            SaliencyModel model = OneDot();
            for (int c = 0; c < Channels.COUNT; ++c) model.SetWeight((Channel)c, 0.0);
            Assert.That(Largest(model.Total), Is.EqualTo(0.0).Within(0.0), "a blank total");
            Assert.IsTrue(model.Fixation.X == 0.5 && model.Fixation.Y == 0.5, "the eye rests in the middle");
        }
    }
}
