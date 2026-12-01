using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GlukhoyMys.EditorTools
{
    // Turns the Poly Haven texture sets and the Blender FBX files into URP materials and usable models.
    public static class ArtLibrary
    {
        public const string TexRoot = "Assets/Art/Textures";
        public const string MatRoot = "Assets/Game/Materials";
        public const string ModelRoot = "Assets/Art/Models";

        [System.Serializable] class TexEntry { public string role; public float[] size_m; }
        [System.Serializable] class TexManifest { public TexEntry[] items; }

        static Dictionary<string, float> tileSize;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        public static float TileSize(string role)
        {
            if (tileSize == null)
            {
                tileSize = new Dictionary<string, float>();
                string path = TexRoot + "/textures_manifest.json";
                if (File.Exists(path))
                {
                    var m = JsonUtility.FromJson<TexManifest>("{\"items\":" + File.ReadAllText(path) + "}");
                    foreach (var e in m.items) tileSize[e.role] = e.size_m != null && e.size_m.Length > 0 ? e.size_m[0] : 1f;
                }
            }
            return tileSize.TryGetValue(role, out float s) ? s : 1f;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------------------------------------------------------- textures

        static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        static void SetImport(string path, bool normal, bool linear, int maxSize)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            var wantType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
            if (!normal && imp.sRGBTexture == linear) { imp.sRGBTexture = !linear; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (imp.anisoLevel != 4) { imp.anisoLevel = 4; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        // Poly Haven packs AO/Rough/Metal as RGB. URP Lit wants metal in R, AO in G, smoothness in A.
        static string EnsureMask(string role)
        {
            string arm = $"{TexRoot}/{role}/{role}_arm.jpg";
            string mask = $"{TexRoot}/{role}/{role}_mask.png";
            if (!File.Exists(arm)) return null;
            if (!File.Exists(mask))
            {
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                src.LoadImage(File.ReadAllBytes(arm));
                int step = src.width > 1024 ? src.width / 1024 : 1;
                int w = src.width / step, h = src.height / step;
                var px = src.GetPixels32();
                var outPx = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = px[(y * step) * src.width + x * step];
                    outPx[y * w + x] = new Color32(p.b, p.r, 0, (byte)(255 - p.g));
                }
                var dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                dst.SetPixels32(outPx);
                dst.Apply();
                File.WriteAllBytes(mask, dst.EncodeToPNG());
                Object.DestroyImmediate(src);
                Object.DestroyImmediate(dst);
                AssetDatabase.ImportAsset(mask);
            }
            SetImport(mask, false, true, 1024);
            SetImport(arm, false, true, 32);
            return mask;
        }

        // ---------------------------------------------------------------- materials

        static Material Save(Material mat, string name)
        {
            EnsureFolder(MatRoot);
            string path = $"{MatRoot}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = mat.shader;
                existing.CopyPropertiesFromMaterial(mat);
                existing.renderQueue = mat.renderQueue;
                existing.shaderKeywords = mat.shaderKeywords;
                existing.globalIlluminationFlags = mat.globalIlluminationFlags;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mat);
                cache[name] = existing;
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            cache[name] = mat;
            return mat;
        }

        static void Finish(Material mat)
        {
            // Lets the Lit shader GUI derive every keyword and pass state from the properties.
            BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
        }

        // A tiling PBR material from a texture role. uvPerMeter: mesh UVs are in metres.
        public static Material Tiled(string role, string name = null, Color? tint = null, float smoothness = 1f,
            float normalScale = 1f, float tileMul = 1f, int maxSize = 2048)
        {
            name ??= role;
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;

            string diff = $"{TexRoot}/{role}/{role}_diff.jpg";
            string nor = $"{TexRoot}/{role}/{role}_nor.jpg";
            SetImport(diff, false, false, maxSize);
            SetImport(nor, true, true, maxSize);
            string maskPath = EnsureMask(role);

            var mat = new Material(Lit);
            mat.SetTexture("_BaseMap", Tex(diff));
            mat.SetColor("_BaseColor", tint ?? Color.white);
            mat.SetTexture("_BumpMap", Tex(nor));
            mat.SetFloat("_BumpScale", normalScale);
            if (maskPath != null)
            {
                mat.SetTexture("_MetallicGlossMap", Tex(maskPath));
                mat.SetTexture("_OcclusionMap", Tex(maskPath));
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.SetFloat("_Metallic", 1f);
            }
            mat.SetFloat("_Smoothness", smoothness);
            float t = tileMul / TileSize(role);
            mat.SetTextureScale("_BaseMap", new Vector2(t, t));
            Finish(mat);
            return Save(mat, name);
        }

        public static Material Plain(string name, Color color, float metallic, float smoothness, string detailRole = null,
            float normalScale = 0.6f)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            var mat = new Material(Lit);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (detailRole != null)
            {
                string nor = $"{TexRoot}/{detailRole}/{detailRole}_nor.jpg";
                SetImport(nor, true, true, 1024);
                mat.SetTexture("_BumpMap", Tex(nor));
                mat.SetFloat("_BumpScale", normalScale);
                float t = 1f / TileSize(detailRole);
                mat.SetTextureScale("_BaseMap", new Vector2(t, t));
            }
            Finish(mat);
            return Save(mat, name);
        }

        public static Material Transparent(string name, Color color, float smoothness, Color? emission = null)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            var mat = new Material(Lit);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
            }
            Finish(mat);
            return Save(mat, name);
        }

        public static Material Emissive(string name, Color emission, Color? baseColor = null)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            var mat = new Material(Lit);
            mat.SetColor("_BaseColor", baseColor ?? Color.black);
            mat.SetFloat("_Smoothness", 0.2f);
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.EnableKeyword("_EMISSION");
            Finish(mat);
            mat.EnableKeyword("_EMISSION");
            return Save(mat, name);
        }

        public static Material Unlit(string name, Color color, bool additive)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return Save(mat, name);
        }

        // The named material library the Blender models were authored against.
        public static Material Lib(string blenderName)
        {
            switch (blenderName)
            {
                case "M_Steel": return Plain("M_Steel", new Color(0.52f, 0.53f, 0.55f), 0.95f, 0.5f, "metal_rusty", 0.35f);
                case "M_SteelDark": return Plain("M_SteelDark", new Color(0.10f, 0.10f, 0.11f), 0.85f, 0.36f, "metal_rusty", 0.6f);
                case "M_Rust": return Tiled("metal_rusty", "M_Rust", null, 0.8f, 1f, 1f, 1024);
                case "M_Brass": return Plain("M_Brass", new Color(0.72f, 0.52f, 0.22f), 1f, 0.58f, "metal_rusty", 0.25f);
                case "M_Copper": return Plain("M_Copper", new Color(0.70f, 0.40f, 0.24f), 1f, 0.5f, "metal_rusty", 0.25f);
                case "M_PaintRed": return Plain("M_PaintRed", new Color(0.50f, 0.085f, 0.065f), 0.25f, 0.42f, "metal_painted_worn", 0.8f);
                case "M_PaintGreen": return Tiled("metal_painted_worn", "M_PaintGreen", new Color(0.85f, 0.9f, 0.85f), 0.9f, 1f, 1f, 1024);
                case "M_PaintWhite": return Tiled("whitewash_wall", "M_PaintWhite", new Color(0.86f, 0.83f, 0.76f), 0.9f, 0.7f, 2f, 1024);
                case "M_PaintBlack": return Plain("M_PaintBlack", new Color(0.035f, 0.035f, 0.04f), 0.3f, 0.4f, "metal_painted_worn", 0.5f);
                case "M_WoodDark": return Tiled("wood_furniture", "M_WoodDark", new Color(0.50f, 0.42f, 0.36f), 1f, 1f, 1f, 1024);
                case "M_WoodWeathered": return Tiled("wood_weathered", "M_WoodWeathered", new Color(0.72f, 0.70f, 0.66f), 0.9f, 1f, 1f, 1024);
                case "M_WoodLight": return Tiled("wood_furniture", "M_WoodLight", new Color(0.92f, 0.82f, 0.68f), 1f, 1f, 1f, 1024);
                case "M_RubberBlack": return Plain("M_RubberBlack", new Color(0.025f, 0.025f, 0.025f), 0f, 0.22f);
                case "M_FabricRed": return Tiled("fabric_linen", "M_FabricRed", new Color(0.55f, 0.07f, 0.07f), 0.6f, 1f, 1f, 1024);
                case "M_Fabric": return Tiled("fabric_linen", "M_Fabric", new Color(0.78f, 0.74f, 0.64f), 0.6f, 1f, 1f, 1024);
                case "M_FabricDark": return Tiled("fabric_wool", "M_FabricDark", new Color(0.24f, 0.27f, 0.32f), 0.6f, 1f, 1f, 1024);
                case "M_Leather": return Tiled("leather_old", "M_Leather", new Color(0.7f, 0.6f, 0.55f), 1f, 1f, 1f, 1024);
                case "M_Paper": return Plain("M_Paper", new Color(0.78f, 0.72f, 0.58f), 0f, 0.12f, "plaster_damp", 0.3f);
                case "M_Rope": return Tiled("fabric_linen", "M_Rope", new Color(0.55f, 0.45f, 0.30f), 0.4f, 1.3f, 3f, 1024);
                case "M_Cork": return Plain("M_Cork", new Color(0.55f, 0.40f, 0.26f), 0f, 0.12f, "plaster_damp", 0.8f);
                case "M_Stone": return Tiled("stone_wall_cellar", "M_Stone", null, 1f, 1f, 1f, 1024);
                case "M_Ceramic": return Plain("M_Ceramic", new Color(0.80f, 0.79f, 0.73f), 0f, 0.78f, "plaster_damp", 0.15f);
                case "M_Glass": return Transparent("M_Glass", new Color(0.45f, 0.55f, 0.6f, 0.16f), 0.96f);
                case "M_GlassWarm": return Transparent("M_GlassWarm", new Color(1f, 0.74f, 0.42f, 0.22f), 0.9f, Palette.LampLight * 0.6f);
                case "M_Mirror": return Plain("M_Mirror", new Color(0.10f, 0.12f, 0.13f), 1f, 0.94f);
                case "M_WaterDark": return Plain("M_WaterDark", new Color(0.012f, 0.03f, 0.04f), 0f, 0.95f);
                case "M_Emissive": return Emissive("M_Emissive", Palette.LampLight * 5f, new Color(0.9f, 0.6f, 0.3f));
                default:
                    Debug.LogWarning("[ArtLibrary] unknown library material " + blenderName);
                    return Plain(blenderName, Palette.Walls, 0f, 0.3f);
            }
        }

        // ---------------------------------------------------------------- models

        public static GameObject Custom(string group, string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{group}/{name}.fbx");

        public static GameObject PolyHaven(string id) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/PH/{id}/{id}_1k.fbx");

        static readonly HashSet<string> MetalIds = new HashSet<string>
        {
            "metal_toolbox", "metal_jerrycan", "Barrel_01", "Lantern_01", "vintage_electric_kettle", "pot_enamel_01",
            "hanging_industrial_lamp", "old_bed_frame", "vintage_radio_transceiver"
        };

        // Import settings and material remaps for every model. Safe to run repeatedly.
        public static void PrepareModels()
        {
            foreach (string group in new[] { "Items", "Props", "Characters" })
            {
                string dir = $"{ModelRoot}/{group}";
                if (!Directory.Exists(dir)) continue;
                foreach (string file in Directory.GetFiles(dir, "*.fbx"))
                    PrepareCustom(file.Replace('\\', '/'), group == "Characters");
            }
            string ph = $"{ModelRoot}/PH";
            if (Directory.Exists(ph))
                foreach (string dir in Directory.GetDirectories(ph))
                    PreparePolyHaven(dir.Replace('\\', '/'));
            AssetDatabase.SaveAssets();
        }

        static bool BaseSettings(ModelImporter imp, bool character)
        {
            bool dirty = false;
            if (imp.importCameras) { imp.importCameras = false; dirty = true; }
            if (imp.importLights) { imp.importLights = false; dirty = true; }
            if (!character && imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (character && imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                dirty = true;
            }
            if (!character && !imp.bakeAxisConversion) { imp.bakeAxisConversion = true; dirty = true; }
            return dirty;
        }

        static void PrepareCustom(string path, bool character)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return;
            bool dirty = BaseSettings(imp, character);
            if (dirty) imp.SaveAndReimport();
            var map = imp.GetExternalObjectMap();
            bool remapped = false;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name);
                var target = character ? CharacterMaterial(m.name) : Lib(m.name);
                if (target == null) continue;
                if (map.TryGetValue(id, out var current) && current == target) continue;
                imp.AddRemap(id, target);
                remapped = true;
            }
            if (remapped) imp.SaveAndReimport();
        }

        // Characters bring their own baked textures: Assets/Art/Models/Characters/<material>_diff.png etc.
        static Material CharacterMaterial(string materialName)
        {
            if (materialName.StartsWith("M_")) return Lib(materialName);
            string dir = $"{ModelRoot}/Characters";
            string diff = $"{dir}/{materialName}_diff.png";
            if (!File.Exists(diff)) return null;
            string name = "Char_" + materialName;
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            SetImport(diff, false, false, 2048);
            var mat = new Material(Lit);
            mat.SetTexture("_BaseMap", Tex(diff));
            string nor = $"{dir}/{materialName}_nor.png";
            if (File.Exists(nor))
            {
                SetImport(nor, true, true, 2048);
                mat.SetTexture("_BumpMap", Tex(nor));
            }
            mat.SetFloat("_Smoothness", 0.28f);
            string emis = $"{dir}/{materialName}_emit.png";
            if (File.Exists(emis))
            {
                SetImport(emis, false, false, 1024);
                mat.SetTexture("_EmissionMap", Tex(emis));
                mat.SetColor("_EmissionColor", Color.white * 2.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.EnableKeyword("_EMISSION");
            }
            Finish(mat);
            return Save(mat, name);
        }

        static void PreparePolyHaven(string dir)
        {
            string id = Path.GetFileName(dir);
            string path = $"{dir}/{id}_1k.fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return;
            if (BaseSettings(imp, false)) imp.SaveAndReimport();

            string texDir = dir + "/textures";
            string[] textures = Directory.Exists(texDir)
                ? Directory.GetFiles(texDir).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToArray()
                : new string[0];
            // Only diffuse and normal are used; shrink the rest so they cost almost nothing.
            foreach (string t in textures)
            {
                string low = Path.GetFileName(t).ToLowerInvariant();
                if (low.Contains("_diff")) SetImport(t, false, false, 1024);
                else if (low.Contains("_nor_gl")) SetImport(t, true, true, 1024);
                else SetImport(t, false, true, 32);
            }

            var map = imp.GetExternalObjectMap();
            bool remapped = false;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var sid = new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name);
                string name = $"PH_{id}_{m.name}".Replace(' ', '_').Replace('.', '_');
                Material target;
                if (!cache.TryGetValue(name, out target) || target == null)
                {
                    string diff = Pick(textures, m.name, "_diff");
                    string nor = Pick(textures, m.name, "_nor_gl");
                    var mat = new Material(Lit);
                    if (diff != null) mat.SetTexture("_BaseMap", Tex(diff));
                    if (nor != null) mat.SetTexture("_BumpMap", Tex(nor));
                    bool metal = MetalIds.Contains(id);
                    mat.SetFloat("_Metallic", metal ? 0.65f : 0f);
                    mat.SetFloat("_Smoothness", metal ? 0.42f : 0.22f);
                    mat.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.82f));
                    Finish(mat);
                    target = Save(mat, name);
                }
                if (map.TryGetValue(sid, out var current) && current == target) continue;
                imp.AddRemap(sid, target);
                remapped = true;
            }
            if (remapped) imp.SaveAndReimport();
        }

        static string Pick(string[] textures, string materialName, string suffix)
        {
            string mat = materialName.ToLowerInvariant();
            string best = null;
            foreach (string t in textures)
            {
                string low = Path.GetFileName(t).ToLowerInvariant();
                if (!low.Contains(suffix)) continue;
                if (low.StartsWith(mat + "_")) return t;
                best ??= t;
            }
            return best;
        }

        public static void ClearCache() => cache.Clear();
    }
}
