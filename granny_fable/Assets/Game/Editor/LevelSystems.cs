using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlukhoyMys.EditorTools
{
    public static partial class LevelBuilder
    {
        const float LightBoost = 1.9f;
        static Light moonLight;
        static Light towerBeacon;

        // ---------------------------------------------------------------- lights

        static Light AddLight(string name, Vector3 position, LightType type, Color color, float intensity, float range, bool shadows,
            float flicker = 0f, float spotAngle = 125f, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : lightRoot, false);
            go.transform.position = position;
            if (type == LightType.Spot) go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity * LightBoost;
            l.range = range * 1.25f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.92f;
            l.shadowNearPlane = 0.08f;
            if (type == LightType.Spot)
            {
                l.spotAngle = spotAngle;
                l.innerSpotAngle = spotAngle * 0.55f;
            }
            if (flicker > 0f)
            {
                var f = go.AddComponent<LightFlicker>();
                f.amount = flicker;
            }
            return l;
        }

        // Pendant lamp model with a shadowed downlight and a faint fill.
        static Light CeilingLamp(string name, Vector3 ceilingPoint, float intensity, float flicker, bool on = true, bool powered = false)
        {
            var prop = SpawnCustom("Props", "ceiling_lamp", propRoot, ceilingPoint, Quaternion.identity);
            if (prop != null) Layers.SetLayerRecursive(prop, Layers.Decor);
            Vector3 bulb = ceilingPoint + Vector3.down * 0.74f;
            var spot = AddLight(name, bulb, LightType.Spot, Palette.BulbLight, intensity, 8f, true, flicker, 140f);
            var fill = AddLight(name + "_Fill", bulb + Vector3.down * 0.05f, LightType.Point, Palette.BulbLight, intensity * 0.06f, 4.5f, false, flicker);
            if (prop != null)
            {
                var bulbT = Geo.FindDeep(prop.transform, "Bulb");
                var flick = spot.GetComponent<LightFlicker>();
                if (bulbT != null && flick != null)
                {
                    flick.emissive = bulbT.GetComponent<Renderer>();
                    flick.emissiveColor = Palette.BulbLight;
                    flick.emissiveIntensity = 5f;
                }
            }
            spot.enabled = fill.enabled = on;
            if (powered) { poweredLights.Add(spot); poweredLights.Add(fill); }
            return spot;
        }

        static Light Lantern(string name, Vector3 flame, float intensity, float range, bool shadows)
        {
            var l = AddLight(name, flame, LightType.Point, Palette.LampLight, intensity, range, shadows, 0.2f);
            var loop = l.gameObject.AddComponent<LoopEmitter>();
            loop.key = "fire_crackle"; loop.volume = 0.12f; loop.minDistance = 0.5f; loop.maxDistance = 4f;
            return l;
        }

        static void Motes(Vector3 center, Vector3 size)
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(lightRoot, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = Palette.BulbLight.WithAlpha(0.5f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ArtLibrary.Unlit("fx_motes", new Color(1f, 0.85f, 0.65f, 0.55f), true);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildLighting()
        {
            // upper floor
            Lantern("L_Guest", new Vector3(11.75f, Y2 + 0.72f, 10.68f), 3.2f, 6f, true);
            Lantern("L_Corridor2", new Vector3(7.95f, Y2 + 0.72f, 0.32f), 2.6f, 5f, false);
            CeilingLamp("L_Landing", new Vector3(7.5f, Y2 + H, 8.4f), 7f, 0.5f);
            AddLight("L_KeeperLamp", new Vector3(12.75f, Y2 + 1.2f, 0.45f), LightType.Point, Palette.LampLight, 2.4f, 5.5f, false, 0.15f);
            AddLight("L_StudyLamp", new Vector3(3.0f, Y2 + 1.1f, 7.6f), LightType.Point, Palette.LampLight, 3.0f, 6f, false, 0.15f);
            // ground floor
            CeilingLamp("L_Hall", new Vector3(7f, Y1 + H, 2.3f), 11f, 0.25f);
            CeilingLamp("L_StairHall", new Vector3(7.6f, Y1 + H, 7.6f), 5f, 0.6f);
            CeilingLamp("L_Kitchen", new Vector3(11.6f, Y1 + H, 2.9f), 13f, 0.12f);
            CeilingLamp("L_Workshop", new Vector3(1.6f, Y1 + H, 8.4f), 11f, 0.2f);
            CeilingLamp("L_StairRoom", new Vector3(9.4f, Y1 + H, 8.9f), 4f, 0.7f);
            AddLight("L_Embers", new Vector3(0.62f, Y1 + 0.3f, 3.0f), LightType.Point, new Color(1f, 0.36f, 0.12f), 3.2f, 5.5f, true, 0.35f);
            AddLight("L_LivingLamp", new Vector3(2.0f, Y1 + 0.85f, 3.1f), LightType.Point, Palette.LampLight, 1.6f, 4.5f, false, 0.15f);
            Lantern("L_Porch", new Vector3(8.0f, Y1 + 1.88f, -0.2f), 3.5f, 9f, true);
            // cellar
            CeilingLamp("L_CellarCorridor", new Vector3(7f, YC + H, 7.6f), 7f, 0.75f);
            AddLight("L_Boiler", new Vector3(12.4f, YC + 0.7f, 7.2f), LightType.Point, new Color(1f, 0.3f, 0.1f), 2.6f, 5.5f, false, 0.3f);
            AddLight("L_Candles", new Vector3(2.75f, YC + 0.45f, 0.95f), LightType.Point, Palette.LampLight, 1.5f, 4.2f, false, 0.3f);
            // grotto: one lantern that always burns, two bulbs that need the fuse
            Lantern("L_Grotto", new Vector3(3.0f, YG + 1.02f, 18.2f), 3.2f, 8f, false);
            CeilingLamp("L_GrottoA", new Vector3(3.2f, -2.1f, 25f), 16f, 0.2f, false, true);
            CeilingLamp("L_GrottoB", new Vector3(9f, -2.1f, 20f), 16f, 0.2f, false, true);
            // shed
            Lantern("L_Shed", new Vector3(20.15f, YGround + 1.08f, -9.6f), 2.8f, 6f, false);

            Lantern("L_Gate", new Vector3(8.95f, YGround + 1.9f, -17.6f), 3.2f, 8f, false);
            Lantern("L_GrottoDock", new Vector3(1.2f, YG + 0.62f, 28.2f), 2.4f, 7f, false);

            // Soft unshadowed fills so unlit rooms keep their shape: cool moon bounce upstairs, damp teal below.
            Color moonFill = new Color(0.50f, 0.62f, 0.85f), dampFill = new Color(0.36f, 0.55f, 0.55f), caveFill = new Color(0.30f, 0.52f, 0.66f);
            void Fill(float x, float y, float z, Color c, float intensity = 1.5f, float range = 7.5f) =>
                AddLight("Fill", new Vector3(x, y, z), LightType.Point, c, intensity, range, false);
            // rooms with their own lamp get a weaker fill so the warm pools keep their contrast
            foreach (var p in new[] { new Vector2(11.2f, 9f), new Vector2(11.2f, 2f), new Vector2(2.75f, 8f) }) Fill(p.x, Y2 + 2.0f, p.y, moonFill, 0.8f);
            foreach (var p in new[] { new Vector2(11.2f, 5.5f), new Vector2(2.75f, 2.5f), new Vector2(7f, 3f), new Vector2(7.5f, 8f) }) Fill(p.x, Y2 + 2.0f, p.y, moonFill, 1.5f);
            foreach (var p in new[] { new Vector2(2.75f, 3f), new Vector2(2.75f, 8.5f), new Vector2(7f, 2.2f), new Vector2(11.2f, 2.5f) }) Fill(p.x, Y1 + 2.0f, p.y, moonFill, 0.7f);
            foreach (var p in new[] { new Vector2(7.5f, 8f), new Vector2(11.2f, 6.5f), new Vector2(11f, 8.8f) }) Fill(p.x, Y1 + 2.0f, p.y, moonFill, 1.4f);
            foreach (var p in new[] { new Vector2(7f, 7.7f), new Vector2(11.2f, 7.2f), new Vector2(2.75f, 7.7f), new Vector2(2.75f, 2.2f), new Vector2(9.8f, 2.2f) })
                Fill(p.x, YC + 2.0f, p.y, dampFill, 1.9f);
            Fill(7f, -4.4f, 14f, dampFill, 1.6f, 6f);
            Fill(1.5f, YG + 2.6f, 19f, caveFill, 7f, 11f);
            Fill(10f, YG + 2.6f, 19f, caveFill, 7f, 11f);
            Fill(1.5f, YG + 2.6f, 26.5f, caveFill, 7f, 11f);
            Fill(10f, YG + 2.2f, 27f, caveFill, 8f, 12f);
            Fill(18f, YGround + 2.0f, -9.5f, moonFill, 1.0f, 5f);

            Motes(new Vector3(7f, Y1 + 1.6f, 2.3f), new Vector3(2.4f, 2f, 3.5f));
            Motes(new Vector3(11.6f, Y1 + 1.6f, 2.9f), new Vector3(4f, 2f, 3.5f));
            Motes(new Vector3(1.8f, Y1 + 1.6f, 8.4f), new Vector3(3f, 2f, 3.5f));
            Motes(new Vector3(11.5f, Y2 + 1.4f, 9.6f), new Vector3(4f, 2f, 3f));

            // the dead beacon, lit only in the gate ending
            towerBeacon = AddLight("TowerBeacon", new Vector3(21.5f, YGround + 16.9f, 4.5f), LightType.Point, Palette.BulbLight, 900f, 90f, false);
            towerBeacon.enabled = false;
        }

        // ---------------------------------------------------------------- render settings

        static VolumeProfile BuildVolumeProfile()
        {
            const string path = "Assets/Game/Settings/GamePostFX.asset";
            System.IO.Directory.CreateDirectory("Assets/Game/Settings");
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var tone = Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>();
            bloom.intensity.Override(0.42f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.82f));
            var vig = Add<Vignette>();
            vig.intensity.Override(0.3f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Palette.Shadow);
            var ca = Add<ColorAdjustments>();
            ca.postExposure.Override(0.9f);
            ca.contrast.Override(14f);
            ca.saturation.Override(-16f);
            ca.colorFilter.Override(new Color(0.96f, 0.98f, 1f));
            var wb = Add<WhiteBalance>();
            wb.temperature.Override(-7f);
            wb.tint.Override(4f);
            var grain = Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.intensity.Override(0.32f);
            grain.response.Override(0.7f);
            var chroma = Add<ChromaticAberration>();
            chroma.intensity.Override(0.09f);
            var lens = Add<LensDistortion>();
            lens.intensity.Override(-0.07f);
            var smh = Add<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(0.94f, 0.98f, 1.08f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.0f, 0.93f, 0f));
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static Material SkyMaterial(string name, string hdr, float exposure, float rotation)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture>($"Assets/Art/HDRI/{hdr}.hdr");
            string path = $"{ArtLibrary.MatRoot}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Skybox/Panoramic");
            mat.SetTexture("_MainTex", tex);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Rotation", rotation);
            mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void ConfigurePipeline()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                var so = new SerializedObject(urp);
                void Set(string prop, int v) { var p = so.FindProperty(prop); if (p != null) p.intValue = v; }
                void SetF(string prop, float v) { var p = so.FindProperty(prop); if (p != null) p.floatValue = v; }
                void SetB(string prop, bool v) { var p = so.FindProperty(prop); if (p != null) p.boolValue = v; }
                Set("m_MainLightShadowmapResolution", 4096);
                Set("m_AdditionalLightsShadowmapResolution", 4096);
                SetB("m_AdditionalLightShadowsSupported", true);
                SetB("m_MainLightShadowsSupported", true);
                SetB("m_SoftShadowsSupported", true);
                SetB("m_SupportsHDR", true);
                Set("m_ShadowCascadeCount", 4);
                SetF("m_ShadowDistance", 38f);
                Set("m_AdditionalLightsRenderingMode", 1);
                Set("m_AdditionalLightsPerObjectLimit", 8);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
            }
            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/PC_Renderer.asset");
            if (renderer != null)
            {
                var so = new SerializedObject(renderer);
                var mode = so.FindProperty("m_RenderingMode");
                if (mode != null) mode.intValue = 2; // Forward+: no per-object light limit on the merged level meshes
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
            }
        }

        // ---------------------------------------------------------------- fonts

        static TMP_FontAsset FontAsset(string ttf, string name)
        {
            string outPath = $"Assets/Game/Fonts/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>($"Assets/Game/Fonts/{ttf}");
            if (font == null)
            {
                Debug.LogWarning("[LevelBuilder] font missing: " + ttf);
                return null;
            }
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            fa.name = name;
            AssetDatabase.CreateAsset(fa, outPath);
            fa.material.name = name + " Material";
            fa.atlasTexture.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            const string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
                                 "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя«»—–…№·‹›▲▼";
            fa.TryAddCharacters(chars, out string missingChars);
            if (!string.IsNullOrEmpty(missingChars)) Debug.Log($"[LevelBuilder] {name}: glyphs not in font: {missingChars}");
            EditorUtility.SetDirty(fa);
            return fa;
        }

        // ---------------------------------------------------------------- actors and systems

        static void BuildActorsAndSystems()
        {
            ConfigurePipeline();

            // --- environment
            var skyNight = SkyMaterial("sky_night", "sky_night", 0.5f, 40f);
            var skyDawn = SkyMaterial("sky_dawn", "sky_dawn", 0.9f, 200f);
            RenderSettings.skybox = skyNight;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambSky = new Color(0.170f, 0.215f, 0.300f), ambEq = new Color(0.120f, 0.135f, 0.170f), ambGround = new Color(0.070f, 0.062f, 0.055f);
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.Fog;
            RenderSettings.fogDensity = 0.026f;
            RenderSettings.reflectionIntensity = 0.07f;

            var moonGo = new GameObject("Moon");
            moonGo.transform.SetParent(lightRoot, false);
            moonGo.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            moonLight = moonGo.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            moonLight.color = Palette.MoonLight;
            moonLight.intensity = 1.0f;
            moonLight.shadows = LightShadows.Soft;
            moonLight.shadowStrength = 0.95f;
            RenderSettings.sun = moonLight;

            var volumeGo = new GameObject("PostFX");
            volumeGo.transform.SetParent(root, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = BuildVolumeProfile();

            // rain
            var rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(root, false);
            rainGo.transform.position = new Vector3(7f, 15f, 0f);
            var rain = rainGo.AddComponent<ParticleSystem>();
            {
                var main = rain.main;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = 1.1f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.009f);
                main.startColor = new Color(0.85f, 0.9f, 1f, 0.55f);
                main.maxParticles = 5000;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0f;
                var emission = rain.emission;
                emission.rateOverTime = 3600f;
                var shape = rain.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(46f, 0.5f, 46f);
                var vel = rain.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-3.5f, -2.5f);
                vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
                vel.z = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                var col = rain.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.quality = ParticleSystemCollisionQuality.High;
                col.collidesWith = LayerMask.GetMask(Layers.EnvironmentName);
                col.lifetimeLoss = 1f;
                col.bounce = 0f;
                col.dampen = 1f;
                var r = rainGo.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2.2f;
                r.velocityScale = 0.035f;
                r.sharedMaterial = ArtLibrary.Unlit("fx_rain", new Color(0.82f, 0.88f, 0.98f, 0.32f), false);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // --- fonts and UI
            var display = FontAsset("RubikDistressed-Regular.ttf", "Display SDF");
            var body = FontAsset("PTSerif-Regular.ttf", "Body SDF");
            var bold = FontAsset("PTSerif-Bold.ttf", "Bold SDF");
            var handFont = FontAsset("Caveat.ttf", "Hand SDF");
            var uiGo = new GameObject("UI");
            var ui = uiGo.AddComponent<UIManager>();
            ui.displayFont = display; ui.bodyFont = body; ui.boldFont = bold; ui.handFont = handFont;

            // --- player
            var player = new GameObject("Player");
            player.layer = Layers.Player;
            player.transform.SetPositionAndRotation(playerStart.position, playerStart.rotation);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 50f; cc.stepOffset = 0.35f; cc.skinWidth = 0.04f;
            var head = new GameObject("Head");
            head.transform.SetParent(player.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(head.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 68f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            SetupCameraData(cam);
            var flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0.16f, -0.14f, 0.05f);
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.color = new Color(0.95f, 0.93f, 0.84f);
            flash.intensity = 30f; flash.range = 17f; flash.spotAngle = 56f; flash.innerSpotAngle = 26f;
            flash.shadows = LightShadows.Soft; flash.shadowNearPlane = 0.15f;
            flash.enabled = false;
            var hand = new GameObject("Hand");
            hand.transform.SetParent(camGo.transform, false);
            var pc = player.AddComponent<PlayerController>();
            pc.head = head.transform; pc.cam = cam; pc.flashlight = flash;
            var pi = player.AddComponent<PlayerInteraction>();
            pi.Controller = pc; pi.cam = cam; pi.hand = hand.transform;

            // flare template
            var flareGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flareGo.name = "FlareTemplate";
            Object.DestroyImmediate(flareGo.GetComponent<Collider>());
            flareGo.transform.localScale = Vector3.one * 0.07f;
            flareGo.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Emissive("fx_flare", Palette.FlareLight * 14f, Palette.FlareLight);
            flareGo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var flareLight = flareGo.AddComponent<Light>();
            flareLight.type = LightType.Point; flareLight.color = Palette.FlareLight; flareLight.intensity = 60f; flareLight.range = 18f;
            flareLight.shadows = LightShadows.Soft;
            var shot = flareGo.AddComponent<FlareShot>();
            shot.glow = flareLight; shot.core = flareGo.GetComponent<Renderer>();
            flareGo.SetActive(false);
            pi.flareTemplate = shot;

            // --- patrol routes and apparition spawn points
            Vector3[] patrolPoints =
            {
                new Vector3(11f, Y2, 9f), new Vector3(7.5f, Y2, 10.4f), new Vector3(7.5f, Y2, 6f), new Vector3(7f, Y2, 1.5f),
                new Vector3(11f, Y2, 2f), new Vector3(10.5f, Y2, 5.6f), new Vector3(3f, Y2, 8.6f), new Vector3(2.6f, Y2, 2.6f),
                new Vector3(7f, Y1, 2.3f), new Vector3(7.6f, Y1, 7f), new Vector3(3.2f, Y1, 4.6f), new Vector3(9.5f, Y1, 2.6f),
                new Vector3(11f, Y1, 6.4f), new Vector3(2.8f, Y1, 8.8f), new Vector3(9.6f, Y1, 8.8f),
                new Vector3(7f, YC, 7.5f), new Vector3(11f, YC, 7f), new Vector3(3f, YC, 7.5f), new Vector3(2.75f, YC, 2.6f), new Vector3(10f, YC, 2.5f)
            };
            var patrolRoot = Child(playRoot, "Patrol");
            foreach (var p in patrolPoints) patrol.Add(Marker("P", patrolRoot, p));
            Vector3[] ghostPoints =
            {
                new Vector3(7f, Y2, 0.8f), new Vector3(6.9f, Y2, 10.5f), new Vector3(12.2f, Y2, 5.2f), new Vector3(2.7f, Y2, 10.2f), new Vector3(2.5f, Y2, 2.5f),
                new Vector3(7.4f, Y1, 10.3f), new Vector3(0.9f, Y1, 5.2f), new Vector3(13.3f, Y1, 4.4f), new Vector3(13.2f, Y1, 7.3f),
                new Vector3(7f, YC, 10.3f), new Vector3(2.75f, YC, 1.6f), new Vector3(12.5f, YC, 3.5f), new Vector3(1.4f, YC, 8.6f),
                new Vector3(2f, YG, 29f), new Vector3(2.4f, YGround, -8.5f)
            };
            var ghostRoot = Child(playRoot, "GhostSpawns");
            foreach (var p in ghostPoints) ghostSpawns.Add(Marker("G", ghostRoot, p));

            // --- hunters
            var keeper = BuildHunter(HunterKind.Keeper, "keeper", new Vector3(2.4f, Y1, 4.6f), 90f);
            var wife = BuildHunter(HunterKind.Wife, "wife", new Vector3(9.6f, Y1, 2.6f), 200f);
            var ghost = BuildGhost();

            // --- cameras
            var titleGo = new GameObject("TitleCamera");
            var titleCam = titleGo.AddComponent<Camera>();
            titleCam.fieldOfView = 46f; titleCam.nearClipPlane = 0.2f; titleCam.farClipPlane = 500f;
            titleGo.AddComponent<AudioListener>();
            SetupCameraData(titleCam);
            var tc = titleGo.AddComponent<TitleCamera>();
            tc.pivot = Marker("TitlePivot", root, new Vector3(9f, 0f, 4f));
            tc.radius = 31f; tc.height = 5.5f; tc.startAngle = 196f; tc.sweep = 46f; tc.degreesPerSecond = 3f;
            tc.lookOffset = new Vector3(0f, 5.5f, 0f);

            var cutGo = new GameObject("CutCamera");
            var cutCam = cutGo.AddComponent<Camera>();
            cutCam.fieldOfView = 50f; cutCam.nearClipPlane = 0.1f; cutCam.farClipPlane = 600f;
            cutGo.AddComponent<AudioListener>();
            SetupCameraData(cutCam);
            cutGo.SetActive(false);
            var shots = Child(root, "Shots");
            var gateA = Marker("GateShotStart", shots, new Vector3(7.6f, 1.5f, -14.2f), 184f);
            var gateB = Marker("GateShotEnd", shots, new Vector3(5.2f, 2.4f, -31f), 8f);
            gateB.rotation = Quaternion.Euler(-9f, 8f, 0f);
            var boatA = Marker("BoatShotStart", shots, new Vector3(4.6f, YWater + 1.5f, 21.6f), 22f);
            boatA.rotation = Quaternion.Euler(6f, 24f, 0f);
            var boatB = Marker("BoatShotEnd", shots, new Vector3(20f, YWater + 2.2f, 52f), 205f);
            boatB.rotation = Quaternion.Euler(-12f, 205f, 0f);

            // --- managers
            var game = new GameObject("Game");
            game.AddComponent<Sfx>();
            var storm = game.AddComponent<StormController>();
            storm.moon = moonLight; storm.rain = rain; storm.follow = player.transform; storm.moonBase = 1.0f;
            storm.ambientSky = ambSky; storm.ambientEquator = ambEq; storm.ambientGround = ambGround;
            var amb = game.AddComponent<AmbienceController>();
            amb.storm = storm;
            amb.house = new Bounds(new Vector3(7f, 2.95f, 5.5f), new Vector3(14.2f, 6.5f, 11.2f));
            amb.cellar = new Bounds(new Vector3(7f, -1.75f, 5.5f), new Vector3(14.3f, 3.1f, 11.3f));
            amb.grotto = new Bounds(new Vector3(7f, -4.6f, 21.8f), new Vector3(20f, 6.6f, 21.4f));
            var gm = game.AddComponent<GameManager>();
            gm.Player = pc; gm.Interaction = pi;
            gm.keeper = keeper; gm.wife = wife; gm.ghost = ghost;
            gm.playerStart = playerStart;
            gm.storm = storm; gm.ambience = amb; gm.postVolume = volume; gm.skyDawn = skyDawn;
            gm.titleCamera = titleCam; gm.cutCamera = cutCam;
            gm.gateShotStart = gateA; gm.gateShotEnd = gateB; gm.boatShotStart = boatA; gm.boatShotEnd = boatB;
            gm.items = items.ToArray(); gm.spots = spots.ToArray();
            gm.noteCodeA = noteA; gm.noteCodeB = noteB; gm.gateCode = gateCode; gm.gate = gateCtl;
            gm.boat = boatRoot;
            gm.boatExit = Marker("BoatExit", shots, new Vector3(25.5f, YWater - 0.16f, 61f));
            gm.locketSlot = locketSlot;
            gm.extraLocks = extraLocks.ToArray();
            gm.poweredLights = poweredLights.ToArray();
            gm.poweredLoops = poweredLoops.ToArray();
            gm.towerBeacon = towerBeacon;
            gm.towerLamp = towerLamp;
            gm.towerLampLit = ArtLibrary.Lib("M_Emissive");
            gm.wifeEndGate = Marker("WifeEndGate", shots, new Vector3(7f, Y1, -0.7f), 180f);
            gm.keeperEndGate = Marker("KeeperEndGate", shots, new Vector3(6.2f, YGround, -6f), 180f);
            gm.wifeEndBoat = Marker("WifeEndBoat", shots, new Vector3(13.5f, YGround, 30.4f), 20f);
            gm.keeperEndBoat = Marker("KeeperEndBoat", shots, new Vector3(4.2f, YG, 23.5f), 60f);
        }

        static void SetupCameraData(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
        }

        static Transform Bone(GameObject visual, string name) => visual != null ? Geo.FindDeep(visual.transform, name) : null;

        static void AssignBones(RigAnimator rig, GameObject visual)
        {
            rig.hips = Bone(visual, "Hips"); rig.spine = Bone(visual, "Spine"); rig.chest = Bone(visual, "Chest");
            rig.neck = Bone(visual, "Neck"); rig.head = Bone(visual, "Head");
            rig.upperArmL = Bone(visual, "UpperArm_L"); rig.lowerArmL = Bone(visual, "LowerArm_L"); rig.handL = Bone(visual, "Hand_L");
            rig.upperArmR = Bone(visual, "UpperArm_R"); rig.lowerArmR = Bone(visual, "LowerArm_R"); rig.handR = Bone(visual, "Hand_R");
            rig.upperLegL = Bone(visual, "UpperLeg_L"); rig.lowerLegL = Bone(visual, "LowerLeg_L"); rig.footL = Bone(visual, "Foot_L");
            rig.upperLegR = Bone(visual, "UpperLeg_R"); rig.lowerLegR = Bone(visual, "LowerLeg_R"); rig.footR = Bone(visual, "Foot_R");
        }

        static GameObject CharacterVisual(string model, Transform parent, float placeholderHeight, Color placeholderColor)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtLibrary.ModelRoot}/Characters/{model}.fbx");
            if (asset != null)
            {
                var v = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                v.transform.SetParent(parent, false);
                foreach (var smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
                return v;
            }
            Debug.LogWarning($"[LevelBuilder] character model missing, using a placeholder: {model}");
            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.name = model + "_placeholder";
            cap.transform.SetParent(parent, false);
            cap.transform.localScale = new Vector3(0.55f, placeholderHeight * 0.5f, 0.4f);
            cap.transform.localPosition = new Vector3(0f, placeholderHeight * 0.5f, 0f);
            cap.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Plain("placeholder_" + model, placeholderColor, 0f, 0.2f);
            return cap;
        }

        static HunterAI BuildHunter(HunterKind kind, string model, Vector3 home, float yaw)
        {
            bool keeper = kind == HunterKind.Keeper;
            var go = new GameObject(keeper ? "Keeper" : "Wife");
            go.transform.SetPositionAndRotation(home, Quaternion.Euler(0f, yaw, 0f));
            var visual = CharacterVisual(model, go.transform, keeper ? 1.92f : 1.8f, keeper ? Palette.HunterPrimary : Palette.Shadow);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f; agent.height = 1.85f; agent.speed = 1.4f; agent.angularSpeed = 280f; agent.acceleration = 10f;
            agent.stoppingDistance = 0.25f; agent.autoBraking = true;
            agent.enabled = false; // HunterAI.Start enables it once the navmesh is registered
            // The two of them would deadlock in a 0.9 m doorway: let them pass through each other instead.
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f); col.height = 1.9f; col.radius = 0.34f;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            var rig = go.AddComponent<RigAnimator>();
            AssignBones(rig, visual);
            rig.hunch = keeper ? 20f : 9f;
            rig.limp = keeper ? 0.5f : 0f;
            rig.carryLeft = !keeper;
            rig.weaponRight = true;
            rig.strideWalk = keeper ? 1.25f : 1.35f;

            var eye = Marker("Eye", go.transform, Vector3.zero);
            eye.localPosition = new Vector3(0f, keeper ? 1.72f : 1.66f, 0.12f);
            eye.localRotation = Quaternion.identity;

            var ai = go.AddComponent<HunterAI>();
            ai.kind = kind;
            ai.rig = rig;
            ai.eye = eye;
            ai.homePoint = Marker(go.name + "Home", playRoot, home, yaw);
            ai.patrolPoints = patrol.ToArray();
            if (keeper)
            {
                ai.loopKey = "keeper_breath"; ai.alertKey = "keeper_alert"; ai.idleKey = "keeper_cough";
                ai.stepKey = "hunter_step"; ai.stepVolume = 1f; ai.stepRange = 24f;
            }
            else
            {
                ai.loopKey = "woman_hum"; ai.alertKey = "woman_alert"; ai.idleKey = "woman_hum";
                ai.stepKey = "step_wood"; ai.stepVolume = 0.75f; ai.stepRange = 15f;
            }

            // what they carry
            if (rig.handR != null)
            {
                var weapon = SpawnCustom("Items", keeper ? "boat_hook" : "poker", rig.handR, rig.handR.position, go.transform.rotation * Quaternion.Euler(keeper ? 70f : 55f, 0f, 0f));
                if (weapon != null) Layers.SetLayerRecursive(weapon, Layers.Decor);
            }
            if (!keeper)
            {
                Transform holder = rig.handL != null ? rig.handL : go.transform;
                var lantern = SpawnCustom("Items", "lantern", holder, holder.position, go.transform.rotation);
                if (lantern != null)
                {
                    if (rig.handL == null) lantern.transform.localPosition = new Vector3(-0.35f, 1.1f, 0.35f);
                    else lantern.transform.position = holder.position + Vector3.down * 0.3f;
                    Layers.SetLayerRecursive(lantern, Layers.Decor);
                    var light = AddLight("WifeLantern", lantern.transform.position + Vector3.up * 0.12f, LightType.Point, Palette.LampLight, 4.2f, 9f, true, 0.18f, 0f, lantern.transform);
                    ai.carriedLight = light;
                }
            }
            Layers.SetLayerRecursive(go, Layers.Hunter);
            return ai;
        }

        static Apparition BuildGhost()
        {
            var go = new GameObject("Marya");
            go.transform.position = new Vector3(2.5f, Y2, 2.5f);
            var holder = new GameObject("Visual");
            holder.transform.SetParent(go.transform, false);
            var visual = CharacterVisual("marya", holder.transform, 1.36f, Palette.GhostLight);
            foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            var rig = go.AddComponent<RigAnimator>();
            AssignBones(rig, visual);
            rig.hunch = 8f;
            rig.armRestRoll = 26f;
            var glow = AddLight("GhostGlow", go.transform.position + Vector3.up * 1.1f, LightType.Point, Palette.GhostLight, 1.6f, 5.5f, false, 0f, 0f, go.transform);
            var a = go.AddComponent<Apparition>();
            a.visual = holder;
            a.glow = glow;
            a.headPoint = Marker("HeadPoint", go.transform, Vector3.zero);
            a.headPoint.localPosition = new Vector3(0f, 1.22f, 0f);
            a.spawnPoints = ghostSpawns.ToArray();
            Layers.SetLayerRecursive(go, Layers.Decor);
            return a;
        }
    }
}
