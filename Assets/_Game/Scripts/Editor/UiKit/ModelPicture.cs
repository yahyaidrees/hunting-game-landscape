using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// A photograph of a model on a clear background, for the interface's pictures. It is taken twice, on black and on
    /// white: what differs between the two is how much shows through. Tools/ImageGen/finish_render_icon.py then gives it
    /// the icons' ink outline.
    /// </summary>
    public static class ModelPicture
    {
        /// <summary>
        /// Photographs the object from the side it is looked at along <paramref name="look"/>, turned by
        /// <paramref name="roll"/> degrees, without perspective, filling the picture's width. The object is used up.
        /// </summary>
        public static void Take(GameObject model, string path, Vector3 look, float roll, int width, int height)
        {
            var shots = new Texture2D[2];
            var lab = new PreviewRenderUtility();
            try
            {
                lab.AddSingleGO(model);
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                look = look.normalized;
                var cam = lab.camera;
                cam.orthographic = true;
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f;
                cam.transform.rotation = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
                var frame = Outline(model, cam.transform);
                cam.orthographicSize = Mathf.Max(frame.extents.y, frame.extents.x * height / width) * 1.06f;
                cam.transform.position = cam.transform.rotation * new Vector3(frame.center.x, frame.center.y, frame.min.z - 2f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                // warm from above, a cool light from the other side to show the edges
                lab.lights[0].intensity = 1.35f; lab.lights[0].color = new Color(1f, 0.95f, 0.86f);
                lab.lights[0].transform.rotation = Quaternion.LookRotation(look + Vector3.down * 0.9f + cam.transform.right * 0.35f);
                lab.lights[1].intensity = 0.7f; lab.lights[1].color = new Color(0.8f, 0.88f, 1f);
                lab.lights[1].transform.rotation = Quaternion.LookRotation(look + Vector3.down * 0.1f - cam.transform.right * 0.8f);
                lab.ambientColor = new Color(0.42f, 0.42f, 0.43f);
                for (int k = 0; k < 2; k++)
                {
                    cam.backgroundColor = k == 0 ? Color.black : Color.white;
                    lab.BeginStaticPreview(new Rect(0, 0, width, height));
                    lab.Render(true);
                    shots[k] = lab.EndStaticPreview();
                }
            }
            finally { lab.Cleanup(); }

            Color[] onBlack = shots[0].GetPixels(), onWhite = shots[1].GetPixels(), clear = new Color[onBlack.Length];
            for (int i = 0; i < clear.Length; i++)
            {
                Color b = onBlack[i], w = onWhite[i];
                float alpha = Mathf.Clamp01(1f - (w.r - b.r + w.g - b.g + w.b - b.b) / 3f);
                clear[i] = alpha < 0.003f ? Color.clear : new Color(Mathf.Clamp01(b.r / alpha), Mathf.Clamp01(b.g / alpha), Mathf.Clamp01(b.b / alpha), alpha);
            }
            var picture = new Texture2D(shots[0].width, shots[0].height, TextureFormat.RGBA32, false);
            picture.SetPixels(clear);
            picture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            foreach (var t in shots) Object.DestroyImmediate(t);
            Object.DestroyImmediate(picture);
        }

        /// <summary>The model's box as the camera sees it: x to its right, y up, z away.</summary>
        static Bounds Outline(GameObject model, Transform camera)
        {
            var toCamera = Matrix4x4.Rotate(Quaternion.Inverse(camera.rotation));
            bool first = true;
            var box = new Bounds();
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = toCamera * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (first) { box = new Bounds(p, Vector3.zero); first = false; } else box.Encapsulate(p);
                }
            }
            return box;
        }
    }
}
