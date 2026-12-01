using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GlukhoyMys.EditorTools
{
    // Renders several viewpoints into one contact sheet, for looking at many rooms at once.
    public static class CaptureTool
    {
        // data: 6 floats per shot (position xyz, euler xyz).
        public static string Sheet(string outPath, int cols, int w, int h, float fov, float[] data)
        {
            int count = data.Length / 6;
            int rows = Mathf.CeilToInt(count / (float)cols);
            var go = new GameObject("__capture") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            var cell = new Texture2D(w, h, TextureFormat.RGB24, false);
            var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
            var black = new Color32[w * cols * h * rows];
            sheet.SetPixels32(black);
            for (int i = 0; i < count; i++)
            {
                go.transform.SetPositionAndRotation(new Vector3(data[i * 6], data[i * 6 + 1], data[i * 6 + 2]),
                    Quaternion.Euler(data[i * 6 + 3], data[i * 6 + 4], data[i * 6 + 5]));
                // Two renders: the first after a camera move can come back without temporal data.
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                cell.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                cell.Apply();
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels(cx * w, cy * h, w, h, cell.GetPixels());
            }
            RenderTexture.active = null;
            sheet.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath));
            System.IO.File.WriteAllBytes(outPath, sheet.EncodeToJPG(88));
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(cell);
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(go);
            return outPath;
        }
    }
}
