using System;

namespace GazeProbe
{
    public enum Border { Reflect, Nearest }

    public enum Align { Corners, Centres }

    public static class Filters
    {
        // Wider Gaussians run on a shrunk copy, which is off by a few percent at worst but far cheaper.
        private const double MAX_DIRECT_SIGMA = 4.0;

        private const double WINDOW_FRACTION = 0.02;
        private const int MIN_WINDOW = 3;

        private static int BorderIndex(int i, int n, Border border)
        {
            if (border == Border.Nearest) return Math.Clamp(i, 0, n - 1);
            if (n == 1) return 0;
            // Reflect repeats the edge sample: d c b a | a b c d | d c b a
            int period = 2 * n;
            i %= period;
            if (i < 0) i += period;
            return i < n ? i : period - 1 - i;
        }

        // Correlates every line along one axis with the kernel; its first tap sits `left` samples before the output.
        private static MyPlane FilterAxis(MyPlane input, int axis, double[] kernel, int left, Border border)
        {
            var output = new MyPlane(input.Rows, input.Cols);
            int n = axis == 0 ? input.Rows : input.Cols;
            int lines = axis == 0 ? input.Cols : input.Rows;
            int taps = kernel.Length;
            int right = taps - 1 - left;

            var line = new double[n + taps - 1];
            for (int l = 0; l < lines; ++l)
            {
                for (int k = -left; k < n + right; ++k)
                {
                    int src = BorderIndex(k, n, border);
                    line[k + left] = axis == 0 ? input[src, l] : input[l, src];
                }
                for (int i = 0; i < n; ++i)
                {
                    double sum = 0.0;
                    for (int t = 0; t < taps; ++t) sum += kernel[t] * line[i + t];
                    if (axis == 0) output[i, l] = sum;
                    else output[l, i] = sum;
                }
            }
            return output;
        }

        private static MyPlane ResizeAxis(MyPlane input, int axis, int nOut, Align align)
        {
            int nIn = axis == 0 ? input.Rows : input.Cols;
            var output = new MyPlane(axis == 0 ? nOut : input.Rows, axis == 0 ? input.Cols : nOut);
            double cornerStep = nOut > 1 ? (double)(nIn - 1) / (nOut - 1) : 1.0;
            double centreStep = (double)nIn / nOut;
            int lines = axis == 0 ? input.Cols : input.Rows;

            for (int j = 0; j < nOut; ++j)
            {
                // Corners: first and last samples coincide. Centres: pixel j's centre, j + 0.5, maps to the input's.
                double coord = align == Align.Corners
                    ? j * cornerStep
                    : Math.Clamp((j + 0.5) * centreStep - 0.5, 0.0, nIn - 1);
                int i0 = Math.Min((int)Math.Floor(coord), nIn - 1);
                int i1 = Math.Min(i0 + 1, nIn - 1);
                double t = coord - i0;
                for (int l = 0; l < lines; ++l)
                {
                    double a = axis == 0 ? input[i0, l] : input[l, i0];
                    double b = axis == 0 ? input[i1, l] : input[l, i1];
                    double v = (1.0 - t) * a + t * b;
                    if (axis == 0) output[j, l] = v;
                    else output[l, j] = v;
                }
            }
            return output;
        }

        public static int WindowSize(int rows, int cols)
        {
            int size = PixelUtils.RoundHalfEven(Math.Max(rows, cols) * WINDOW_FRACTION);
            size = Math.Max(MIN_WINDOW, size);
            return size % 2 == 0 ? size + 1 : size;
        }

        public static MyPlane BoxFilter(MyPlane input, int size, Border border)
        {
            var ones = new double[size];
            Array.Fill(ones, 1.0);
            MyPlane output = FilterAxis(input, 0, ones, size / 2, border);
            for (int i = 0; i < output.Size; ++i) output.V[i] /= size;
            output = FilterAxis(output, 1, ones, size / 2, border);
            for (int i = 0; i < output.Size; ++i) output.V[i] /= size;
            return output;
        }

        public static MyPlane GaussianFilter(MyPlane input, double sigma, Border border)
        {
            int radius = (int)(4.0 * sigma + 0.5);
            var kernel = new double[2 * radius + 1];
            double sum = 0.0;
            for (int x = -radius; x <= radius; ++x)
            {
                double w = (-0.5 / (sigma * sigma)) * ((double)x * x);
                kernel[x + radius] = Math.Exp(w);
                sum += kernel[x + radius];
            }
            for (int i = 0; i < kernel.Length; ++i) kernel[i] /= sum;
            return FilterAxis(FilterAxis(input, 0, kernel, radius, border), 1, kernel, radius, border);
        }

        public static MyPlane ResizeLinear(MyPlane input, int rows, int cols, Align align)
        {
            return ResizeAxis(ResizeAxis(input, 0, rows, align), 1, cols, align);
        }

        public static MyPlane Blur(MyPlane input, double sigma)
        {
            if (sigma <= MAX_DIRECT_SIGMA) return GaussianFilter(input, sigma, Border.Nearest);

            double scale = MAX_DIRECT_SIGMA / sigma;
            // A box pass first, or fine detail aliases into the shrunk copy.
            int box = Math.Max(2, PixelUtils.RoundHalfEven(1.0 / scale));
            MyPlane filtered = BoxFilter(input, box, Border.Nearest);
            MyPlane shrunk = ResizeLinear(filtered, PixelUtils.ScaledSize(input.Rows, scale),
                                          PixelUtils.ScaledSize(input.Cols, scale), Align.Corners);
            return ResizeLinear(GaussianFilter(shrunk, MAX_DIRECT_SIGMA, Border.Nearest),
                                input.Rows, input.Cols, Align.Corners);
        }

        // Shrinks so the long edge is at most longEdge, keeping the aspect; never enlarges.
        public static MyPlane Shrink(MyPlane input, int longEdge)
        {
            double scale = (double)longEdge / Math.Max(input.Rows, input.Cols);
            if (scale >= 1.0) return input;
            // An odd box stays centred on its pixel; an even one would shift the picture by half a pixel.
            int box = PixelUtils.RoundHalfEven(1.0 / scale);
            if (box % 2 == 0) ++box;
            MyPlane filtered = box > 1 ? BoxFilter(input, box, Border.Nearest) : input;
            return ResizeLinear(filtered, PixelUtils.ScaledSize(input.Rows, scale),
                                PixelUtils.ScaledSize(input.Cols, scale), Align.Centres);
        }

        // Standard deviation as sqrt(E[x^2] - E[x]^2), which leaves ~1e-8 rather than 0 on flat regions.
        public static MyPlane LocalStd(MyPlane input, int size)
        {
            var sq = new MyPlane(input.Rows, input.Cols);
            for (int i = 0; i < input.Size; ++i) sq.V[i] = input.V[i] * input.V[i];
            MyPlane mean = BoxFilter(input, size, Border.Reflect);
            MyPlane meanSq = BoxFilter(sq, size, Border.Reflect);

            var output = new MyPlane(input.Rows, input.Cols);
            for (int i = 0; i < output.Size; ++i)
                output.V[i] = Math.Sqrt(Math.Max(meanSq.V[i] - mean.V[i] * mean.V[i], 0.0));
            return output;
        }
    }
}
