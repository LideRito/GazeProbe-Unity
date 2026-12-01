using System;

namespace GazeProbe
{
    public static class Heatmap
    {
        // How strongly the heat map covers the picture by default.
        public const double OPACITY = 0.55;

        // Five stops of the inferno colour map, linearly interpolated.
        private static readonly double[,] INFERNO =
        {
            { 0.0015, 0.0005, 0.0139 },
            { 0.3411, 0.0623, 0.4290 },
            { 0.7355, 0.2155, 0.3303 },
            { 0.9779, 0.5570, 0.0350 },
            { 0.9884, 0.9984, 0.6449 },
        };

        public static void Inferno(double t, out double r, out double g, out double b)
        {
            double x = Math.Clamp(t, 0.0, 1.0) * 4.0;
            int i = Math.Min((int)x, 3);
            double f = x - i;
            r = INFERNO[i, 0] + (INFERNO[i + 1, 0] - INFERNO[i, 0]) * f;
            g = INFERNO[i, 1] + (INFERNO[i + 1, 1] - INFERNO[i, 1]) * f;
            b = INFERNO[i, 2] + (INFERNO[i + 1, 2] - INFERNO[i, 2]) * f;
        }

        // picture × (1 − opacity) + heat × opacity, so an opacity of 1 leaves the heat map alone.
        public static void Blend(MyPlane total, MyPlane r, MyPlane g, MyPlane b, double opacity,
                                 MyPlane outR, MyPlane outG, MyPlane outB)
        {
            for (int i = 0; i < total.Size; ++i)
            {
                Inferno(total.V[i], out double hr, out double hg, out double hb);
                outR.V[i] = (1.0 - opacity) * r.V[i] + opacity * hr;
                outG.V[i] = (1.0 - opacity) * g.V[i] + opacity * hg;
                outB.V[i] = (1.0 - opacity) * b.V[i] + opacity * hb;
            }
        }

        public static void Grey(MyPlane map, MyPlane outR, MyPlane outG, MyPlane outB)
        {
            Array.Copy(map.V, outR.V, map.Size);
            Array.Copy(map.V, outG.V, map.Size);
            Array.Copy(map.V, outB.V, map.Size);
        }

        public static void Paint(bool[] mask, double r, double g, double b, MyPlane outR, MyPlane outG, MyPlane outB)
        {
            for (int i = 0; i < mask.Length; ++i)
            {
                if (!mask[i]) continue;
                outR.V[i] = r;
                outG.V[i] = g;
                outB.V[i] = b;
            }
        }

        // A region pixel is on the edge when it touches the canvas border or a pixel outside the region.
        public static bool[] RegionEdge(bool[] region, int rows, int cols)
        {
            var edge = new bool[region.Length];
            for (int r = 0; r < rows; ++r)
            {
                for (int c = 0; c < cols; ++c)
                {
                    int i = r * cols + c;
                    if (!region[i]) continue;
                    edge[i] = r == 0 || c == 0 || r == rows - 1 || c == cols - 1 || !region[i - cols] ||
                              !region[i + cols] || !region[i - 1] || !region[i + 1];
                }
            }
            return edge;
        }

        // A one-pixel line fades away once the picture is scaled down to fit, so it is widened to three.
        public static bool[] Widen(bool[] mask, int rows, int cols)
        {
            var wide = new bool[mask.Length];
            for (int r = 0; r < rows; ++r)
            {
                for (int c = 0; c < cols; ++c)
                {
                    if (!mask[r * cols + c]) continue;
                    for (int dr = Math.Max(r - 1, 0); dr <= Math.Min(r + 1, rows - 1); ++dr)
                        for (int dc = Math.Max(c - 1, 0); dc <= Math.Min(c + 1, cols - 1); ++dc) wide[dr * cols + dc] = true;
                }
            }
            return wide;
        }
    }
}
