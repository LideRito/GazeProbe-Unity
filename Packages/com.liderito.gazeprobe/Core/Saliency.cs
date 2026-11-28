using System;
using System.Collections.Generic;

namespace GazeProbe
{
    public enum Channel { Contrast, Colour, Chroma, Face, Centre }

    public readonly struct FixationPoint
    {
        public readonly double X;
        public readonly double Y;

        public FixationPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        // Where the eye rests when nothing in the picture stands out.
        public static readonly FixationPoint CENTRE = new FixationPoint(0.5, 0.5);
    }

    public static class Channels
    {
        public const int COUNT = 5;

        private static readonly string[] CHANNEL_NAMES = { "contrast", "colour", "chroma", "face", "centre" };

        private const double SURROUND = 0.06;
        private const double CENTRE_SIGMA = 0.28;
        private const double TOP_FRACTION = 0.1;

        // A channel narrower than this is flat; it has to sit above LocalStd's ~1e-8 residue.
        private const double FLAT = 1e-4;

        // The top clip is 99.9 and not 98 because a face or an accent can be under 2% of the canvas.
        private const double CLIP_LOW = 2.0;
        private const double CLIP_HIGH = 99.9;

        public static string Name(Channel c)
        {
            return CHANNEL_NAMES[(int)c];
        }

        // Evenly spaced from 0 to 1 inclusive.
        private static double UnitCoord(int i, int n)
        {
            return n == 1 ? 0.0 : (double)i / (n - 1);
        }

        // Linear interpolation between the two nearest order statistics, the usual definition of a percentile.
        private static double Percentile(double[] sorted, double q)
        {
            double position = (sorted.Length - 1) * (q / 100.0);
            int i0 = (int)position;
            int i1 = Math.Min(i0 + 1, sorted.Length - 1);
            return sorted[i0] + (sorted[i1] - sorted[i0]) * (position - i0);
        }

        internal static void MinMax(MyPlane p, out double lo, out double hi)
        {
            lo = p.V[0];
            hi = p.V[0];
            for (int i = 1; i < p.Size; ++i)
            {
                if (p.V[i] < lo) lo = p.V[i];
                if (p.V[i] > hi) hi = p.V[i];
            }
        }

        // 4-connected components, numbered from 1 in the raster order of their first pixel.
        private static int LabelComponents(bool[] mask, int rows, int cols, int[] labels)
        {
            var stack = new Stack<int>();
            int count = 0;
            for (int start = 0; start < rows * cols; ++start)
            {
                if (!mask[start] || labels[start] != 0) continue;
                ++count;
                labels[start] = count;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int r = i / cols, c = i % cols;
                    if (r > 0) Visit(i - cols);
                    if (r < rows - 1) Visit(i + cols);
                    if (c > 0) Visit(i - 1);
                    if (c < cols - 1) Visit(i + 1);
                }
            }
            return count;

            void Visit(int j)
            {
                if (!mask[j] || labels[j] != 0) return;
                labels[j] = count;
                stack.Push(j);
            }
        }

        // Local standard deviation of lightness, over a window 2% of the long edge.
        public static MyPlane Contrast(PreparedImage img)
        {
            return Filters.LocalStd(img.L, Filters.WindowSize(img.Rows, img.Cols));
        }

        // How far each pixel's colour sits from the average colour of its surroundings.
        public static MyPlane Colour(PreparedImage img)
        {
            double sigma = SURROUND * Math.Max(img.Rows, img.Cols);
            MyPlane aroundA = Filters.Blur(img.A, sigma);
            MyPlane aroundB = Filters.Blur(img.B, sigma);
            var output = new MyPlane(img.Rows, img.Cols);
            for (int i = 0; i < output.Size; ++i)
            {
                double da = img.A.V[i] - aroundA.V[i];
                double db = img.B.V[i] - aroundB.V[i];
                output.V[i] = Math.Sqrt(da * da + db * db);
            }
            return output;
        }

        // Chroma is the distance from the grey axis in the (a, b) plane.
        public static MyPlane Chroma(PreparedImage img)
        {
            var output = new MyPlane(img.Rows, img.Cols);
            for (int i = 0; i < output.Size; ++i)
            {
                double a = img.A.V[i], b = img.B.V[i];
                output.V[i] = Math.Sqrt(a * a + b * b);
            }
            return output;
        }

        // A Gaussian per face; where faces overlap the larger value wins, so the channel stays in [0, 1].
        public static MyPlane Face(IReadOnlyList<FaceRegion> faces, int rows, int cols)
        {
            var output = new MyPlane(rows, cols);
            foreach (FaceRegion f in faces)
            {
                for (int r = 0; r < rows; ++r)
                {
                    double dy = (r - f.CentreY) / f.SigmaY;
                    for (int c = 0; c < cols; ++c)
                    {
                        double dx = (c - f.CentreX) / f.SigmaX;
                        output[r, c] = Math.Max(output[r, c], Math.Exp(-0.5 * (dx * dx + dy * dy)));
                    }
                }
            }
            return output;
        }

        // Viewers look at the middle of a canvas first, whatever is in it.
        public static MyPlane Centre(int rows, int cols)
        {
            var output = new MyPlane(rows, cols);
            double spread = 2.0 * (CENTRE_SIGMA * CENTRE_SIGMA);
            for (int r = 0; r < rows; ++r)
            {
                double dy = UnitCoord(r, rows) - 0.5;
                for (int c = 0; c < cols; ++c)
                {
                    double dx = UnitCoord(c, cols) - 0.5;
                    output[r, c] = Math.Exp(-(dx * dx + dy * dy) / spread);
                }
            }
            return output;
        }

        // Maps the 2nd to 99.9th percentile onto [0, 1], so channels with different units can be summed.
        public static MyPlane Stretch(MyPlane raw)
        {
            var output = new MyPlane(raw.Rows, raw.Cols);
            if (raw.Size == 0) return output;
            var values = (double[])raw.V.Clone();
            Array.Sort(values);

            double lo = Percentile(values, CLIP_LOW);
            double hi = Percentile(values, CLIP_HIGH);
            if (hi - lo < FLAT)
            {
                lo = values[0];
                hi = values[values.Length - 1];
            }
            if (hi - lo < FLAT) return output;
            for (int i = 0; i < output.Size; ++i)
                output.V[i] = Math.Clamp((raw.V[i] - lo) / (hi - lo), 0.0, 1.0);
            return output;
        }

        // The top tenth of the value range, which is not the same as the brightest tenth of the pixels.
        public static double TopLevel(MyPlane total)
        {
            MinMax(total, out double lo, out double hi);
            return hi - TOP_FRACTION * (hi - lo);
        }

        public static bool[] TopRegion(MyPlane total)
        {
            double level = TopLevel(total);
            var top = new bool[total.Size];
            // Only positive pixels count, so a blank total has no region rather than one covering everything.
            for (int i = 0; i < total.Size; ++i) top[i] = total.V[i] >= level && total.V[i] > 0.0;
            return top;
        }

        public static FixationPoint FindFixation(MyPlane total, bool[] top)
        {
            var labels = new int[total.Size];
            int count = LabelComponents(top, total.Rows, total.Cols, labels);
            if (count == 0) return FixationPoint.CENTRE;

            // One peak, not the average of all of them: two faces would centroid into the gap between.
            var mass = new double[count + 1];
            for (int i = 0; i < labels.Length; ++i) mass[labels[i]] += total.V[i];
            int keep = 1;
            for (int k = 2; k <= count; ++k)
                if (mass[k] > mass[keep]) keep = k;

            double sum = 0.0, sumX = 0.0, sumY = 0.0;
            for (int r = 0; r < total.Rows; ++r)
            {
                for (int c = 0; c < total.Cols; ++c)
                {
                    if (labels[r * total.Cols + c] != keep) continue;
                    double w = total[r, c];
                    sum += w;
                    sumX += c * w;
                    sumY += r * w;
                }
            }
            return new FixationPoint(sumX / sum / total.Cols, sumY / sum / total.Rows);
        }
    }

    // The channel maps are built once per image; changing a weight only recombines them.
    public sealed class SaliencyModel
    {
        // A guess rather than a fit: nobody has eye-tracked these pictures.
        private static readonly double[] DEFAULT_WEIGHTS = { 1.0, 0.4, 0.7, 1.2, 0.3 };

        private readonly double[] _weights = (double[])DEFAULT_WEIGHTS.Clone();
        private readonly MyPlane[] _channels = new MyPlane[Channels.COUNT];
        private readonly double[] _shares = new double[Channels.COUNT];
        private readonly double[] _topShares = new double[Channels.COUNT];

        public MyPlane Total { get; private set; }
        public bool[] Top { get; private set; }
        public FixationPoint Fixation { get; private set; } = FixationPoint.CENTRE;
        public bool HasImage => _channels[0] != null;

        public double Weight(Channel c) => _weights[(int)c];
        public MyPlane ChannelMap(Channel c) => _channels[(int)c];
        public double Share(Channel c) => _shares[(int)c];
        public double TopShare(Channel c) => _topShares[(int)c];

        public void SetImage(PreparedImage img, IReadOnlyList<FaceRegion> faces)
        {
            _channels[(int)Channel.Contrast] = Channels.Stretch(Channels.Contrast(img));
            _channels[(int)Channel.Colour] = Channels.Stretch(Channels.Colour(img));
            _channels[(int)Channel.Chroma] = Channels.Stretch(Channels.Chroma(img));
            _channels[(int)Channel.Face] = Channels.Face(faces, img.Rows, img.Cols);
            _channels[(int)Channel.Centre] = Channels.Stretch(Channels.Centre(img.Rows, img.Cols));
            Combine();
        }

        public void SetWeight(Channel c, double w)
        {
            _weights[(int)c] = w;
            if (HasImage) Combine();
        }

        private void Combine()
        {
            var total = new MyPlane(_channels[0].Rows, _channels[0].Cols);
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                double w = Math.Max(0.0, _weights[c]);
                double[] channel = _channels[c].V;
                for (int i = 0; i < total.Size; ++i) total.V[i] += w * channel[i];
            }
            Normalise(total);
            bool[] top = Channels.TopRegion(total);
            Total = total;
            Top = top;
            Fixation = Channels.FindFixation(total, top);

            // The sum is linear, so each channel's part of it can be read off exactly.
            var whole = new double[Channels.COUNT];
            var inTop = new double[Channels.COUNT];
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                double w = Math.Max(0.0, _weights[c]);
                double[] channel = _channels[c].V;
                for (int i = 0; i < total.Size; ++i)
                {
                    double part = w * channel[i];
                    whole[c] += part;
                    if (top[i]) inTop[c] += part;
                }
            }
            ToShares(whole, _shares);
            ToShares(inTop, _topShares);
        }

        private static void Normalise(MyPlane p)
        {
            Channels.MinMax(p, out double lo, out double hi);
            if (hi - lo < 1e-12)
            {
                Array.Clear(p.V, 0, p.Size);
                return;
            }
            for (int i = 0; i < p.Size; ++i) p.V[i] = (p.V[i] - lo) / (hi - lo);
        }

        private static void ToShares(double[] totals, double[] output)
        {
            double grand = 0.0;
            for (int c = 0; c < Channels.COUNT; ++c) grand += totals[c];
            for (int c = 0; c < Channels.COUNT; ++c) output[c] = grand > 0.0 ? totals[c] / grand : 0.0;
        }
    }
}
