using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace GazeProbe.Tests
{
    // The whole file-to-fixation path, against what the C++ build printed for the same picture.
    public class ParityTests
    {
        private const string SAMPLE_SHA256 = "53e3d4d8f98f2f4accb64c379af7053e63f60c98bb88c2faa37f10c85cd9167d";
        private const int LONG_EDGE = 1024;

        // The C++ build prints the point to 4 decimals and shares to 0.1%, so the tolerances cover that rounding.
        private const double POINT_TOLERANCE = 0.0002;
        private const double SHARE_TOLERANCE = 0.0006;

        // Contrast, colour, chroma, face, centre.
        internal static readonly double[] FACE_SHARES = { 0.308, 0.102, 0.340, 0.088, 0.162 };
        internal static readonly double[] FACE_TOP_SHARES = { 0.235, 0.131, 0.205, 0.361, 0.068 };
        internal static readonly double[] NO_FACE_SHARES = { 0.338, 0.112, 0.372, 0.0, 0.178 };
        internal static readonly double[] NO_FACE_TOP_SHARES = { 0.376, 0.197, 0.327, 0.0, 0.100 };

        // The box the C++ face detector found in the sample.
        internal static readonly FaceRegion[] SAMPLE_FACES = { FaceRegion.FromBox(307, 135, 156, 140) };

        // The author's own picture, kept out of the repository; copy it into TestData next to Assets to run these.
        private static string SamplePath =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), "TestData", "sample_1024.png");

        private static Color32[] LoadSample(out int width, out int height)
        {
            string path = SamplePath;
            if (!File.Exists(path)) Assert.Ignore($"{path} is missing.");
            using (SHA256 sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
                Assert.IsTrue(string.Equals(hash, SAMPLE_SHA256, StringComparison.OrdinalIgnoreCase),
                              "TestData/sample_1024.png is not the reference picture.");
            }
            return ImageCapture.FromFile(path, out width, out height);
        }

        internal static SaliencyModel Analyse(Color32[] pixels, int width, int height, FaceRegion[] faces)
        {
            TextureConvert.ToPlanes(pixels, width, height, false, out MyPlane r, out MyPlane g, out MyPlane b);
            PreparedImage img = Oklab.Convert(Filters.Shrink(r, LONG_EDGE), Filters.Shrink(g, LONG_EDGE),
                                              Filters.Shrink(b, LONG_EDGE));
            var model = new SaliencyModel();
            model.SetImage(img, faces);
            return model;
        }

        internal static void Expect(SaliencyModel model, double x, double y, double[] shares, double[] topShares)
        {
            Assert.That(model.Fixation.X, Is.EqualTo(x).Within(POINT_TOLERANCE), "fixation x");
            Assert.That(model.Fixation.Y, Is.EqualTo(y).Within(POINT_TOLERANCE), "fixation y");
            for (int c = 0; c < Channels.COUNT; ++c)
            {
                string name = Channels.Name((Channel)c);
                Assert.That(model.Share((Channel)c), Is.EqualTo(shares[c]).Within(SHARE_TOLERANCE), name + " share");
                Assert.That(model.TopShare((Channel)c), Is.EqualTo(topShares[c]).Within(SHARE_TOLERANCE),
                            name + " share in the top region");
            }
        }

        [Test]
        public void WithTheFaceItMatchesTheCppBuild()
        {
            Color32[] pixels = LoadSample(out int width, out int height);
            Assert.IsTrue(width == 1024 && height == 654, "already at the long edge, so nothing is resampled");
            Expect(Analyse(pixels, width, height, SAMPLE_FACES), 0.4011, 0.3014, FACE_SHARES, FACE_TOP_SHARES);
        }

        [Test]
        public void WithoutFacesItMatchesTheCppBuild()
        {
            Color32[] pixels = LoadSample(out int width, out int height);
            Expect(Analyse(pixels, width, height, new FaceRegion[0]), 0.4013, 0.3011, NO_FACE_SHARES, NO_FACE_TOP_SHARES);
        }
    }
}
