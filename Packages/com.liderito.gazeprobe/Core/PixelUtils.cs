using System;

namespace GazeProbe
{
    public static class PixelUtils
    {
        // Halves go to the even neighbour, 2.5 to 2 and 3.5 to 4, matching std::nearbyint in C++.
        public static int RoundHalfEven(double x)
        {
            return (int)Math.Round(x, MidpointRounding.ToEven);
        }

        // A value in [0, 1] as an 8-bit level from 0 to 255.
        public static int ToLevel(double x)
        {
            return RoundHalfEven(Math.Clamp(x, 0.0, 1.0) * 255.0);
        }

        public static int ScaledSize(int n, double scale)
        {
            return Math.Max(1, RoundHalfEven(n * scale));
        }
    }
}
