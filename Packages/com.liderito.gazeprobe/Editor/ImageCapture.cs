using System.IO;
using UnityEngine;

namespace GazeProbe
{
    public static class ImageCapture
    {
        // Decodes the file's own bytes, bypassing import settings and compression, so the values are what the PNG stores.
        public static Color32[] FromFile(string path, out int width, out int height)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes)) throw new InvalidDataException($"{path} is not a PNG or JPEG.");
                width = texture.width;
                height = texture.height;
                return texture.GetPixels32();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
