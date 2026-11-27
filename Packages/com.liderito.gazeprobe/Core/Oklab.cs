using System;

namespace GazeProbe
{
    // One colour in Oklab: lightness L, then a (green to red) and b (blue to yellow).
    public readonly struct Lab
    {
        public readonly double L;
        public readonly double A;
        public readonly double B;

        public Lab(double l, double a, double b)
        {
            L = l;
            A = a;
            B = b;
        }
    }

    // Oklab is three channels; chroma and hue are just (a, b) in polar form, derived where needed.
    public sealed class PreparedImage
    {
        public readonly MyPlane L;
        public readonly MyPlane A;
        public readonly MyPlane B;

        public PreparedImage(MyPlane l, MyPlane a, MyPlane b)
        {
            L = l;
            A = a;
            B = b;
        }

        public int Rows => L.Rows;
        public int Cols => L.Cols;
    }

    public static class Oklab
    {
        // Oklab is defined through the LMS cone responses: linear RGB -> LMS, cube root, LMS' -> Lab.
        private static readonly double[,] LMS_FROM_LINEAR_RGB =
        {
            { 0.4122214708, 0.5363325363, 0.0514459929 },
            { 0.2119034982, 0.6806995451, 0.1073969566 },
            { 0.0883024619, 0.2817188376, 0.6299787005 },
        };

        private static readonly double[,] OKLAB_FROM_LMS_PRIME =
        {
            { 0.2104542553, 0.7936177850, -0.0040720468 },
            { 1.9779984951, -2.4285922050, 0.4505937099 },
            { 0.0259040371, 0.7827717662, -0.8086757660 },
        };

        private static void Apply(double[,] t, double x, double y, double z,
                                  out double ox, out double oy, out double oz)
        {
            ox = t[0, 0] * x + t[0, 1] * y + t[0, 2] * z;
            oy = t[1, 0] * x + t[1, 1] * y + t[1, 2] * z;
            oz = t[2, 0] * x + t[2, 1] * y + t[2, 2] * z;
        }

        // sRGB stores an encoded value rather than light, and this curve undoes the encoding.
        public static double SrgbToLinear(double x)
        {
            return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }

        public static Lab FromSrgb(double r, double g, double b)
        {
            Apply(LMS_FROM_LINEAR_RGB, SrgbToLinear(r), SrgbToLinear(g), SrgbToLinear(b),
                  out double l, out double m, out double s);
            // Cbrt and not Pow(x, 1/3): out-of-gamut input makes LMS negative, where Pow is NaN.
            Apply(OKLAB_FROM_LMS_PRIME, Math.Cbrt(l), Math.Cbrt(m), Math.Cbrt(s),
                  out double labL, out double labA, out double labB);
            return new Lab(labL, labA, labB);
        }

        public static PreparedImage Convert(MyPlane r, MyPlane g, MyPlane b)
        {
            var outL = new MyPlane(r.Rows, r.Cols);
            var outA = new MyPlane(r.Rows, r.Cols);
            var outB = new MyPlane(r.Rows, r.Cols);
            for (int i = 0; i < r.Size; ++i)
            {
                Lab lab = FromSrgb(r.V[i], g.V[i], b.V[i]);
                outL.V[i] = lab.L;
                outA.V[i] = lab.A;
                outB.V[i] = lab.B;
            }
            return new PreparedImage(outL, outA, outB);
        }
    }
}
