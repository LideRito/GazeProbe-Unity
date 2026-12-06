using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace GazeProbe
{
    public static class ImageCapture
    {
        // Drawn through the GPU, so compression, the import size limit and the Read/Write flag do not matter.
        public static Color32[] FromTexture(Texture2D texture, out int width, out int height)
        {
            width = texture.width;
            height = texture.height;
            // An sRGB texture is decoded when sampled and encoded again on write; a linear one passes through as stored.
            RenderTextureReadWrite space = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat)
                ? RenderTextureReadWrite.sRGB
                : RenderTextureReadWrite.Linear;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, space);
            RenderTexture previous = RenderTexture.active;
            var readback = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(readback);
            }
        }

        // Renders into a temporary target of its own, so the camera and the Game view are left as they were.
        public static Color32[] FromCamera(Camera camera, int width, int height)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                                                              RenderTextureReadWrite.sRGB);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var readback = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                return readback.GetPixels32();
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(readback);
            }
        }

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
