using System;
using UnityEngine;

namespace GazeProbe
{
    // Unity's pixel arrays start at the bottom row and planes at the top, so rows are flipped here and nowhere else.
    public static class TextureConvert
    {
        // Straight (not premultiplied) alpha, composited over a white background.
        private static double OverWhite(byte colour, byte alpha)
        {
            double a = alpha / 255.0;
            return colour / 255.0 * a + (1.0 - a);
        }

        // A camera's background can have zero alpha, so its pixels are read as opaque instead of flattened.
        public static void ToPlanes(Color32[] pixels, int width, int height, bool opaque,
                                    out MyPlane r, out MyPlane g, out MyPlane b)
        {
            if (pixels.Length != width * height)
                throw new ArgumentException($"{pixels.Length} pixels cannot be {width} x {height}.", nameof(pixels));
            r = new MyPlane(height, width);
            g = new MyPlane(height, width);
            b = new MyPlane(height, width);
            for (int row = 0; row < height; ++row)
            {
                int source = (height - 1 - row) * width;
                for (int col = 0; col < width; ++col)
                {
                    Color32 p = pixels[source + col];
                    byte a = opaque ? (byte)255 : p.a;
                    r[row, col] = OverWhite(p.r, a);
                    g[row, col] = OverWhite(p.g, a);
                    b[row, col] = OverWhite(p.b, a);
                }
            }
        }

        public static void ToPixels(MyPlane r, MyPlane g, MyPlane b, Color32[] into)
        {
            if (into.Length != r.Size)
                throw new ArgumentException($"{into.Length} pixels cannot hold {r.Cols} x {r.Rows}.", nameof(into));
            for (int row = 0; row < r.Rows; ++row)
            {
                int target = (r.Rows - 1 - row) * r.Cols;
                for (int col = 0; col < r.Cols; ++col)
                {
                    into[target + col] = new Color32((byte)PixelUtils.ToLevel(r[row, col]),
                                                     (byte)PixelUtils.ToLevel(g[row, col]),
                                                     (byte)PixelUtils.ToLevel(b[row, col]), 255);
                }
            }
        }
    }
}
