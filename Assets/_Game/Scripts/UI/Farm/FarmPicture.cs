using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Game.UI.Farm
{
    /// <summary>
    /// A small picture of the farm as it looks now, without the buttons (Phase 2 plan, M6): players see it in Google Play
    /// Games, beside their saved farm. Taken once a visit. The picture comes back from the graphics chip in its own time and
    /// is packed on another thread, so the farm does not stop for it.
    /// </summary>
    public static class FarmPicture
    {
        const int Width = 640, Height = 360, Quality = 80;

        static string FilePath => Path.Combine(Application.temporaryCachePath, "farm.jpg");

        /// <summary>The last one taken on this phone ("": none).</summary>
        public static string Last => File.Exists(FilePath) ? FilePath : "";

        /// <summary><paramref name="done"/> gets the file, on Unity's thread; it is not called when there is no picture.</summary>
        public static void Take(Camera view, Action<string> done)
        {
            var target = RenderTexture.GetTemporary(Width, Height, 24, GraphicsFormat.R8G8B8A8_SRGB);
            var eye = new GameObject("FarmPicture");
            try
            {
                var cam = eye.AddComponent<Camera>();
                cam.CopyFrom(view);
                cam.enabled = false;
                cam.targetTexture = target;
                cam.aspect = (float)Width / Height;
                var look = eye.AddComponent<UniversalAdditionalCameraData>();
                look.renderPostProcessing = view.GetUniversalAdditionalCameraData().renderPostProcessing;
                look.renderShadows = false;
                cam.Render();
                if (SystemInfo.supportsAsyncGPUReadback)
                    AsyncGPUReadback.Request(target, 0, GraphicsFormat.R8G8B8A8_SRGB, r => { if (!r.hasError) Pack(r.GetData<byte>().ToArray(), done); });
                else Pack(Read(target), done);
            }
            finally
            {
                Object.Destroy(eye);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        static byte[] Read(RenderTexture target)
        {
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var t = new Texture2D(Width, Height, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.None);
            t.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = before;
            var pixels = t.GetRawTextureData();
            Object.Destroy(t);
            return pixels;
        }

        static void Pack(byte[] pixels, Action<string> done)
        {
            var unity = SynchronizationContext.Current;
            string file = FilePath;
            Task.Run(() =>
            {
                try
                {
                    // under another name first: Google's side may be reading the last one
                    string temp = file + ".tmp";
                    File.WriteAllBytes(temp, ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, Width, Height, 0, Quality));
                    File.Delete(file);
                    File.Move(temp, file);
                    unity.Post(_ => done(file), null);
                }
                catch (Exception e) { Debug.LogWarning("[cloud] no picture of the farm: " + e.Message); }
            });
        }
    }
}
