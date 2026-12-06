using System;

namespace GazeProbe
{
    // Pixel coordinates with the origin at the top left; a detector box (x, y, w, h) has sigma = size / 2.
    public readonly struct FaceRegion
    {
        public readonly double CentreX;
        public readonly double CentreY;
        public readonly double SigmaX;
        public readonly double SigmaY;

        public FaceRegion(double centreX, double centreY, double sigmaX, double sigmaY)
        {
            CentreX = centreX;
            CentreY = centreY;
            SigmaX = sigmaX;
            SigmaY = sigmaY;
        }

        public static FaceRegion FromBox(int x, int y, int w, int h)
        {
            double sx = Math.Max(w, 1) / 2.0;
            double sy = Math.Max(h, 1) / 2.0;
            return new FaceRegion(x + sx, y + sy, sx, sy);
        }

        // Viewport y runs up from the bottom and pixel y down from the top; a detector box about 2r wide has sigma r.
        public static FaceRegion FromViewport(double centreX, double centreY, double edgeY, int width, int height)
        {
            // Never narrower than FromBox allows, or a zero radius would divide by zero in the face channel.
            double sigma = Math.Max(Math.Abs(edgeY - centreY) * height, 0.5);
            return new FaceRegion(centreX * width, (1.0 - centreY) * height, sigma, sigma);
        }
    }
}
