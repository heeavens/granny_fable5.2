using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GlukhoyMys.EditorTools
{
    // Generates the whole playable scene from code: architecture, dressing, gameplay wiring, lighting, navmesh.
    // Layout (metres): house footprint x 0..14, z 0..11. Yard to the south (z < 0), sea cliff to the north.
    public static partial class LevelBuilder
    {
        public const string ScenePath = "Assets/Game/Scenes/Game.unity";

        const float T = 0.16f;       // wall thickness
        const float H = 2.8f;        // room height
        const float SlabT = 0.3f;    // floor slab
        const float Y1 = 0f, Y2 = 3.1f, YC = -3.1f, YG = -6.5f, YWater = -7.1f, YGround = -0.2f;

        enum OpKind { Door, HeavyDoor, Window, Arch }

        class Op
        {
            public OpKind kind;
            public float at, width, bottom, top;
            public string id;
            public int hinge = 1;
            public bool boarded;
        }

        static Op D(float at, string id, int hinge = 1) => new Op { kind = OpKind.Door, at = at, width = 0.9f, bottom = 0f, top = 2.05f, id = id, hinge = hinge };
        static Op HD(float at, string id, int hinge = 1) => new Op { kind = OpKind.HeavyDoor, at = at, width = 0.9f, bottom = 0f, top = 2.05f, id = id, hinge = hinge };
        static Op Win(float at, bool boarded = false) => new Op { kind = OpKind.Window, at = at, width = 1.0f, bottom = 0.95f, top = 2.25f, boarded = boarded };
        static Op Arch(float at, float width = 1.5f, float top = 2.3f) => new Op { kind = OpKind.Arch, at = at, width = width, bottom = 0f, top = top };

        // Build state
        static Transform root, archRoot, propRoot, lightRoot, playRoot;
        static MeshBatch solid, decor;
        static float curY;
        static readonly Dictionary<string, Door> doors = new Dictionary<string, Door>();
        static readonly List<ItemSpot> spots = new List<ItemSpot>();
        static readonly List<ItemPickup> items = new List<ItemPickup>();
        static readonly List<Transform> patrol = new List<Transform>();
        static readonly List<Transform> ghostSpawns = new List<Transform>();
        static readonly List<ExtraLock> extraLocks = new List<ExtraLock>();
        static readonly List<Light> poweredLights = new List<Light>();
        static readonly List<LoopEmitter> poweredLoops = new List<LoopEmitter>();

        // Materials
        static Material mFloorDark, mFloorWorn, mPlaster, mPeeling, mWallpaper, mNursery, mWoodWall, mCeiling, mCeilCellar, mStone,
            mConcrete, mTiles, mBrick, mRock, mMud, mGravel, mExt, mRoof, mWeathered, mTrim, mRust, mCorrugated;

        [MenuItem("Glukhoy Mys/Build Level")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureLayers();
            ArtLibrary.ClearCache();
            ArtLibrary.PrepareModels();
            doors.Clear(); spots.Clear(); items.Clear(); patrol.Clear(); ghostSpawns.Clear(); extraLocks.Clear();
            poweredLights.Clear(); poweredLoops.Clear();

            root = new GameObject("World").transform;
            archRoot = Child(root, "Architecture");
            propRoot = Child(root, "Props");
            lightRoot = Child(root, "Lights");
            playRoot = Child(root, "Gameplay");
            solid = new MeshBatch();
            decor = new MeshBatch();

            LoadMaterials();
            BuildHouse();
            BuildCellar();
            BuildGrotto();
            BuildExterior();

            solid.Build("Solid", archRoot, Layers.Environment, true, SurfaceOf);
            decor.Build("Trim", archRoot, Layers.Decor, false);

            BuildDressing();
            BuildGameplay();
            BuildLighting();
            BuildActorsAndSystems();

            Physics.SyncTransforms();
            BakeNavMesh();

            System.IO.Directory.CreateDirectory("Assets/Game/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[LevelBuilder] built: doors={doors.Count} spots={spots.Count} items={items.Count} patrol={patrol.Count}");
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            string[] wanted = { Layers.EnvironmentName, Layers.DoorName, Layers.InteractName, Layers.PlayerName, Layers.HunterName, Layers.HeldName, Layers.DecorName };
            foreach (string name in wanted)
            {
                bool found = false;
                for (int i = 0; i < layers.arraySize; i++)
                    if (layers.GetArrayElementAtIndex(i).stringValue == name) { found = true; break; }
                if (found) continue;
                for (int i = 8; i < layers.arraySize; i++)
                {
                    var p = layers.GetArrayElementAtIndex(i);
                    if (!string.IsNullOrEmpty(p.stringValue)) continue;
                    p.stringValue = name;
                    break;
                }
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            // Held items never collide with the player; hunters and the player do not push each other.
            Physics.IgnoreLayerCollision(Layers.Held, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Interact, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Hunter, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Hunter, Layers.Interact, true);
            Physics.IgnoreLayerCollision(Layers.Hunter, Layers.Door, true);
        }

        static void LoadMaterials()
        {
            mFloorDark = ArtLibrary.Tiled("wood_floor_dark", null, new Color(1.0f, 0.96f, 0.92f));
            mFloorWorn = ArtLibrary.Tiled("wood_floor_worn", null, new Color(0.96f, 0.92f, 0.86f));
            mPlaster = ArtLibrary.Tiled("plaster_damp", null, new Color(0.98f, 0.96f, 0.88f));
            mPeeling = ArtLibrary.Tiled("plaster_peeling", null, new Color(1.0f, 0.98f, 0.92f));
            mWallpaper = ArtLibrary.Tiled("wallpaper_old", null, new Color(0.96f, 1.0f, 0.86f));
            mNursery = ArtLibrary.Tiled("wallpaper_old", "wallpaper_nursery", new Color(1.0f, 0.84f, 0.80f));
            mWoodWall = ArtLibrary.Tiled("wood_wall_planks", null, new Color(0.95f, 0.90f, 0.84f));
            mCeiling = ArtLibrary.Tiled("ceiling_old", null, new Color(0.86f, 0.84f, 0.78f));
            mCeilCellar = ArtLibrary.Tiled("wood_wall_planks", "ceiling_cellar", new Color(0.62f, 0.58f, 0.54f));
            mStone = ArtLibrary.Tiled("stone_wall_cellar", null, new Color(1.0f, 1.0f, 0.98f));
            mConcrete = ArtLibrary.Tiled("concrete_floor_dirty", null, new Color(0.95f, 0.95f, 0.93f), 1.1f);
            mTiles = ArtLibrary.Tiled("tiles_old", null, new Color(0.98f, 0.98f, 0.94f), 1.1f);
            mBrick = ArtLibrary.Tiled("brick_old", null, new Color(0.95f, 0.88f, 0.84f));
            mRock = ArtLibrary.Tiled("rock_cliff", null, new Color(0.85f, 0.88f, 0.92f), 1.15f, 1.2f, 0.5f);
            mMud = ArtLibrary.Tiled("ground_mud", null, new Color(0.92f, 0.92f, 0.86f), 1.25f);
            mGravel = ArtLibrary.Tiled("gravel_dark", null, new Color(0.88f, 0.88f, 0.88f), 1.1f);
            mExt = ArtLibrary.Tiled("whitewash_wall", "exterior_wall", new Color(0.66f, 0.66f, 0.62f), 0.9f, 1f, 0.5f);
            mRoof = ArtLibrary.Tiled("roof_slate", null, new Color(0.55f, 0.56f, 0.60f), 1.1f);
            mWeathered = ArtLibrary.Lib("M_WoodWeathered");
            mTrim = ArtLibrary.Lib("M_WoodDark");
            mRust = ArtLibrary.Lib("M_Rust");
            mCorrugated = ArtLibrary.Tiled("metal_corrugated", null, new Color(0.7f, 0.7f, 0.7f), 0.9f, 1f, 1f, 1024);
        }

        static SurfaceKind SurfaceOf(Material m)
        {
            if (m == mConcrete || m == mTiles || m == mStone || m == mRock || m == mBrick) return SurfaceKind.Stone;
            if (m == mMud || m == mGravel) return SurfaceKind.Gravel;
            return SurfaceKind.Wood;
        }

        // ---------------------------------------------------------------- primitives

        // Wall from (x0,z0) to (x1,z1) at the current level. "left" faces the left-hand side when walking a to b.
        static void Wall(float x0, float z0, float x1, float z1, Material left, Material right, params Op[] ops)
        {
            Vector3 a = new Vector3(x0, curY, z0), b = new Vector3(x1, curY, z1);
            float len = Vector3.Distance(a, b);
            Vector3 d = (b - a) / len;
            Vector3 n = new Vector3(-d.z, 0f, d.x);
            var sorted = ops.OrderBy(o => o.at).ToArray();

            for (int side = 0; side < 2; side++)
            {
                Material mat = side == 0 ? left : right;
                float o0 = side == 0 ? 0f : -T * 0.5f, o1 = side == 0 ? T * 0.5f : 0f;
                bool ext = mat == mExt;
                float down = ext ? (Mathf.Approximately(curY, Y1) ? 0.45f : 0f) : 0f;
                float up = ext ? SlabT : 0f;
                void Piece(float s0, float s1, float h0, float h1)
                {
                    if (s1 - s0 < 0.001f || h1 - h0 < 0.001f) return;
                    Vector3 p0 = a + d * s0 + n * o0, p1 = a + d * s1 + n * o1;
                    Vector3 min = Vector3.Min(p0, p1), max = Vector3.Max(p0, p1);
                    min.y = curY + h0; max.y = curY + h1;
                    solid.Box(min, max, mat);
                }
                float cursor = -T * 0.5f;
                foreach (var op in sorted)
                {
                    float s = op.at - op.width * 0.5f, e = op.at + op.width * 0.5f;
                    Piece(cursor, s, -down, H + up);
                    if (op.bottom > 0f) Piece(s, e, -down, op.bottom);
                    Piece(s, e, op.top, H + up);
                    if (op.bottom <= 0f && down > 0f) Piece(s, e, -down, 0f);
                    cursor = e;
                }
                Piece(cursor, len + T * 0.5f, -down, H + up);
            }

            foreach (var op in sorted) Fit(op, a + d * op.at, d, n);
        }

        static void Fit(Op op, Vector3 center, Vector3 d, Vector3 n)
        {
            switch (op.kind)
            {
                case OpKind.Door:
                case OpKind.HeavyDoor:
                {
                    var frame = SpawnCustom("Props", "door_frame", archRoot, center, Quaternion.LookRotation(n));
                    if (frame != null) Layers.SetLayerRecursive(frame, Layers.Decor);
                    Vector3 leafDir = d * op.hinge;
                    var hinge = new GameObject("Door_" + op.id);
                    hinge.transform.SetParent(playRoot, false);
                    hinge.transform.SetPositionAndRotation(center - leafDir * 0.45f, Quaternion.LookRotation(Vector3.Cross(-leafDir, Vector3.up)));
                    SpawnCustom("Props", op.kind == OpKind.HeavyDoor ? "door_heavy" : "door_interior", hinge.transform, hinge.transform.position, hinge.transform.rotation);
                    var col = hinge.AddComponent<BoxCollider>();
                    col.center = new Vector3(-0.45f, 1.025f, 0f);
                    col.size = new Vector3(0.9f, 2.05f, 0.055f);
                    var obstacle = hinge.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.center = new Vector3(-0.45f, 1f, 0f);
                    obstacle.size = new Vector3(0.9f, 2f, 0.3f);
                    obstacle.carving = true;
                    obstacle.enabled = false;
                    var door = hinge.AddComponent<Door>();
                    door.leafSign = -1f;
                    door.obstacle = obstacle;
                    if (op.kind == OpKind.HeavyDoor) { door.noise = 7f; door.speed = 2f; }
                    Layers.SetLayerRecursive(hinge, Layers.Door);
                    doors[op.id] = door;
                    break;
                }
                case OpKind.Window:
                {
                    Vector3 pos = center + Vector3.up * op.bottom;
                    var win = SpawnCustom("Props", "window", archRoot, pos, Quaternion.LookRotation(n));
                    if (win != null)
                    {
                        Layers.SetLayerRecursive(win, Layers.Environment);
                        var glass = Geo.FindDeep(win.transform, "Glass");
                        if (glass != null)
                        {
                            var r = glass.GetComponent<Renderer>();
                            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        var col = win.AddComponent<BoxCollider>();
                        col.center = new Vector3(0f, (op.top - op.bottom) * 0.5f, 0f);
                        col.size = new Vector3(op.width, op.top - op.bottom, 0.05f);
                    }
                    if (op.boarded)
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 p = pos + Vector3.up * (0.25f + i * 0.42f) + n * (T * 0.5f + 0.03f);
                            var plank = SpawnCustom("Items", "plank", archRoot, p, Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, (i - 1) * 7f + 3f));
                            if (plank != null) Layers.SetLayerRecursive(plank, Layers.Decor);
                        }
                    break;
                }
            }
        }

        static void Floor(float x0, float z0, float x1, float z1, Material floor, Material ceilingBelow)
        {
            if (ceilingBelow == null)
            {
                solid.Box(new Vector3(x0, curY - SlabT, z0), new Vector3(x1, curY, z1), floor);
                return;
            }
            solid.Box(new Vector3(x0, curY - SlabT * 0.5f, z0), new Vector3(x1, curY, z1), floor);
            solid.Box(new Vector3(x0, curY - SlabT, z0), new Vector3(x1, curY - SlabT * 0.5f, z1), ceilingBelow);
        }

        // Solid stair flight plus an invisible ramp so walking and navigation stay smooth.
        static void Stairs(string name, Vector3 bottom, Vector3 dir, float width, float rise, float run, Material mat, int banister = 0)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(rise / 0.185f));
            float sh = rise / n, sd = run / n;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (width * 0.5f);
            for (int i = 0; i < n; i++)
            {
                // Each step is a block running to the end of the flight, so the stair is solid underneath.
                Vector3 p0 = bottom + dir * (i * sd) - side, p1 = bottom + dir * run + side;
                Vector3 min = Vector3.Min(p0, p1), max = Vector3.Max(p0, p1);
                min.y = bottom.y; max.y = bottom.y + (i + 1) * sh - 0.04f;
                solid.Box(min, max, mat);
                // Separate tread with a small nosing.
                Vector3 q0 = bottom + dir * (i * sd - 0.02f) - side, q1 = bottom + dir * ((i + 1) * sd) + side;
                Vector3 tmin = Vector3.Min(q0, q1), tmax = Vector3.Max(q0, q1);
                tmin.y = bottom.y + (i + 1) * sh - 0.04f; tmax.y = bottom.y + (i + 1) * sh;
                decor.Box(tmin, tmax, mTrim);
            }
            Vector3 slope = (dir * run + Vector3.up * rise).normalized;
            Vector3 normal = Vector3.Cross(slope, new Vector3(-dir.z, 0f, dir.x)).normalized;
            if (normal.y < 0f) normal = -normal;
            float length = Mathf.Sqrt(run * run + rise * rise);
            Vector3 center = bottom + dir * (run * 0.5f) + Vector3.up * (rise * 0.5f) - normal * 0.06f + Vector3.up * (sh * 0.5f);
            var ramp = Geo.Slab(name + "_Ramp", archRoot, center, Quaternion.LookRotation(slope, normal), new Vector3(width, 0.12f, length + 0.3f),
                null, Layers.Environment, true, false);
            ramp.AddComponent<Surface>().kind = SurfaceOf(mat);

            if (banister != 0)
            {
                // Open side of the flight: handrail, spindles and a collider that follows the slope.
                Vector3 sideDir = new Vector3(-dir.z, 0f, dir.x) * banister;
                Vector3 edge = sideDir * (width * 0.5f - 0.03f);
                // Upright boxes per step: a tilted slab would lean out over the foot of the stairs and seal it.
                var guard = new GameObject(name + "_BanisterCollider");
                guard.transform.SetParent(archRoot, false);
                guard.layer = Layers.Environment;
                guard.isStatic = true;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = bottom + dir * ((i + 0.5f) * sd) + edge;
                    var box = guard.AddComponent<BoxCollider>();
                    box.center = new Vector3(p.x, bottom.y + (i + 1) * sh + 0.55f, p.z);
                    box.size = new Vector3(Mathf.Abs(dir.x) * sd + Mathf.Abs(dir.z) * 0.06f + 0.001f, 1.1f, Mathf.Abs(dir.z) * sd + Mathf.Abs(dir.x) * 0.06f + 0.001f);
                }
                var rail = Geo.Slab(name + "_Handrail", archRoot, bottom + dir * (run * 0.5f) + Vector3.up * (rise * 0.5f + sh * 0.5f + 0.93f) + edge,
                    Quaternion.LookRotation(slope, normal), new Vector3(0.07f, 0.05f, length), mTrim, Layers.Decor, false);
                rail.isStatic = true;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = bottom + dir * ((i + 0.5f) * sd) + edge;
                    float y0 = bottom.y + (i + 1) * sh, y1 = bottom.y + (i + 0.5f) * sh + sh * 0.5f + 0.92f;
                    decor.Box(new Vector3(p.x - 0.018f, y0, p.z - 0.018f), new Vector3(p.x + 0.018f, y1, p.z + 0.018f), mTrim);
                }
                Vector3 foot = bottom + edge - dir * 0.05f;
                decor.Box(new Vector3(foot.x - 0.06f, bottom.y, foot.z - 0.06f), new Vector3(foot.x + 0.06f, bottom.y + 1.15f, foot.z + 0.06f), mTrim);
            }
        }

        static GameObject SpawnAsset(GameObject asset, Transform parent, Vector3 position, Quaternion rotation)
        {
            if (asset == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            return go;
        }

        static readonly HashSet<string> missing = new HashSet<string>();

        // Blender models import with their front on local -Z. The wrapper turns them so that, in the
        // wrapper's space, front is +Z and a Blender point (x, y, z) sits at (-x, z, -y): see Geo.B2U.
        static GameObject SpawnCustom(string group, string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            var asset = ArtLibrary.Custom(group, name);
            if (asset == null)
            {
                if (missing.Add(name)) Debug.LogWarning($"[LevelBuilder] model missing: {group}/{name}");
                return null;
            }
            var wrap = new GameObject(name);
            wrap.transform.SetParent(parent, false);
            wrap.transform.SetPositionAndRotation(position, rotation);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.name = name + "_Model";
            inst.transform.SetParent(wrap.transform, false);
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return wrap;
        }

        // Poly Haven scans have arbitrary pivots: wrap them so the wrapper origin is bottom centre.
        static GameObject SpawnPH(string id, Vector3 position, float yaw, float scale = 1f, bool collide = true, bool nav = true)
        {
            var asset = ArtLibrary.PolyHaven(id);
            if (asset == null)
            {
                if (missing.Add(id)) Debug.LogWarning($"[LevelBuilder] Poly Haven model missing: {id}");
                return null;
            }
            var wrap = new GameObject(id);
            wrap.transform.SetParent(propRoot, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(wrap.transform, false);
            inst.transform.localScale *= scale;
            // Parts that arrived without a texture set (cables and the like) must not keep the default material.
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == null || mats[i].name == "Lit" || mats[i].name.StartsWith("Default"))
                    {
                        mats[i] = ArtLibrary.Lib("M_RubberBlack");
                        changed = true;
                    }
                if (changed) r.sharedMaterials = mats;
            }
            var b = Geo.RendererBounds(inst);
            inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            if (collide)
            {
                var col = wrap.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                col.size = b.size;
            }
            wrap.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Layers.SetLayerRecursive(wrap, nav ? Layers.Environment : Layers.Decor);
            wrap.isStatic = true;
            foreach (Transform t in wrap.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return wrap;
        }

        // A custom prop with a fitted box collider.
        static GameObject SpawnProp(string name, Vector3 position, float yaw, bool collide = true, bool nav = true, Transform parent = null)
        {
            var go = SpawnCustom("Props", name, parent != null ? parent : propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            if (collide)
            {
                go.transform.rotation = Quaternion.identity;
                var b = Geo.RendererBounds(go);
                var col = go.AddComponent<BoxCollider>();
                col.center = go.transform.InverseTransformPoint(b.center);
                col.size = b.size;
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            Layers.SetLayerRecursive(go, nav ? Layers.Environment : Layers.Decor);
            return go;
        }

        static Transform Marker(string name, Transform parent, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        // ---------------------------------------------------------------- house

        static void BuildHouse()
        {
            // ----- ground floor -----
            curY = Y1;
            Floor(0, 0, 5.5f, 6, mFloorDark, mCeilCellar);          // living room
            Floor(0, 6, 5.5f, 11, mFloorWorn, mCeilCellar);         // workshop
            Floor(5.5f, 0, 8.5f, 11, mFloorDark, mCeilCellar);      // hall + stair hall
            Floor(8.5f, 0, 14, 5, mTiles, mCeilCellar);             // kitchen
            Floor(8.5f, 5, 14, 8, mFloorWorn, mCeilCellar);         // pantry
            Floor(8.5f, 8, 14, 9.8f, mFloorWorn, mCeilCellar);      // cellar stair room
            Floor(8.5f, 9.8f, 8.9f, 11, mFloorWorn, mCeilCellar);
            Floor(13f, 9.8f, 14, 11, mFloorWorn, mCeilCellar);

            // perimeter (interior on the left)
            Wall(0, 0, 5.5f, 0, mPeeling, mExt, Win(1.5f), Win(4.0f));
            Wall(5.5f, 0, 8.5f, 0, mWallpaper, mExt, HD(1.5f, "front"));
            Wall(8.5f, 0, 14, 0, mPlaster, mExt, Win(2.75f));
            Wall(14, 0, 14, 5, mPlaster, mExt, Win(2.5f));
            Wall(14, 5, 14, 8, mPlaster, mExt);
            Wall(14, 8, 14, 11, mPeeling, mExt, Win(1.5f));
            Wall(14, 11, 8.5f, 11, mPeeling, mExt);
            Wall(8.5f, 11, 5.5f, 11, mWallpaper, mExt, Win(1.5f));
            Wall(5.5f, 11, 0, 11, mWoodWall, mExt, Win(2.75f));
            Wall(0, 11, 0, 6, mWoodWall, mExt, Win(2.5f));
            Wall(0, 6, 0, 0, mPeeling, mExt);
            // interior
            Wall(5.5f, 0, 5.5f, 4.5f, mPeeling, mWallpaper, D(2.5f, "living"));
            Wall(5.5f, 4.5f, 5.5f, 6, mPeeling, mWallpaper);
            Wall(5.5f, 6, 5.5f, 11, mWoodWall, mWallpaper, D(4.45f, "workshop", -1));
            Wall(8.5f, 0, 8.5f, 4.5f, mWallpaper, mPlaster, D(2.5f, "kitchen"));
            Wall(8.5f, 4.5f, 8.5f, 5, mWallpaper, mPlaster);
            Wall(8.5f, 5, 8.5f, 8, mWallpaper, mPlaster, D(1.5f, "pantry_hall"));
            Wall(8.5f, 8, 8.5f, 11, mWallpaper, mPeeling, D(0.8f, "cellar_stairs"));
            Wall(5.5f, 4.5f, 8.5f, 4.5f, mWallpaper, mWallpaper, Arch(1.5f, 1.7f));
            Wall(0, 6, 5.5f, 6, mWoodWall, mPeeling, D(2.0f, "living_workshop"));
            Wall(8.5f, 5, 14, 5, mPlaster, mPlaster, D(3.5f, "pantry"));
            Wall(8.5f, 8, 14, 8, mPeeling, mPlaster);
            // main stairs up: along the west side of the stair hall, climbing north
            Stairs("StairsUp", new Vector3(6.05f, Y1, 5.6f), Vector3.forward, 1.1f, Y2 - Y1, 4.4f, mFloorDark, -1);

            // ----- upper floor -----
            curY = Y2;
            Floor(0, 0, 5.5f, 5, mFloorDark, mCeiling);             // nursery
            Floor(0, 5, 5.5f, 11, mFloorDark, mCeiling);            // study
            Floor(8.5f, 0, 14, 4, mFloorDark, mCeiling);            // keeper's bedroom
            Floor(8.5f, 4, 14, 7, mTiles, mCeiling);                // bathroom
            Floor(8.5f, 7, 14, 11, mFloorWorn, mCeiling);           // guest room (start)
            Floor(5.5f, 0, 8.5f, 5.6f, mFloorWorn, mCeiling);       // corridor south
            Floor(6.6f, 5.6f, 8.5f, 10, mFloorWorn, mCeiling);      // corridor beside the stairwell
            Floor(5.5f, 10, 8.5f, 11, mFloorWorn, mCeiling);        // landing

            Wall(0, 0, 5.5f, 0, mNursery, mExt, Win(2.75f));
            Wall(5.5f, 0, 8.5f, 0, mWallpaper, mExt, Win(1.5f));
            Wall(8.5f, 0, 14, 0, mWallpaper, mExt, Win(2.75f));
            Wall(14, 0, 14, 4, mWallpaper, mExt, Win(2f));
            Wall(14, 4, 14, 7, mPlaster, mExt, Win(1.5f));
            Wall(14, 7, 14, 11, mPeeling, mExt, Win(2f, true));
            Wall(14, 11, 8.5f, 11, mPeeling, mExt);
            Wall(8.5f, 11, 5.5f, 11, mWallpaper, mExt, Win(1.5f));
            Wall(5.5f, 11, 0, 11, mWoodWall, mExt, Win(2.75f));
            Wall(0, 11, 0, 5, mWoodWall, mExt, Win(3f));
            Wall(0, 5, 0, 0, mNursery, mExt, Win(2.5f));
            Wall(5.5f, 0, 5.5f, 5, mNursery, mWallpaper, D(2.5f, "nursery"));
            Wall(5.5f, 5, 5.5f, 11, mWoodWall, mWallpaper, D(5.45f, "study", -1));
            Wall(8.5f, 0, 8.5f, 4, mWallpaper, mWallpaper, D(2f, "keeper_bedroom"));
            Wall(8.5f, 4, 8.5f, 7, mWallpaper, mPlaster, D(1.5f, "bathroom"));
            Wall(8.5f, 7, 8.5f, 11, mWallpaper, mPeeling, D(2f, "guest"));
            Wall(0, 5, 5.5f, 5, mWoodWall, mNursery);
            Wall(8.5f, 4, 14, 4, mPlaster, mWallpaper);
            Wall(8.5f, 7, 14, 7, mPeeling, mPlaster);

            // top ceiling
            solid.Box(new Vector3(-0.08f, Y2 + H, -0.08f), new Vector3(14.08f, Y2 + H + SlabT, 11.08f), mCeiling);

            // stairwell railing on the upper floor
            Railing(new Vector3(6.65f, Y2, 5.6f), new Vector3(6.65f, Y2, 10f));
            Railing(new Vector3(5.6f, Y2, 5.55f), new Vector3(6.65f, Y2, 5.55f));
            // cellar stairwell railing on the ground floor
            Railing(new Vector3(8.95f, Y1, 9.75f), new Vector3(13f, Y1, 9.75f));
            Railing(new Vector3(8.95f, Y1, 9.75f), new Vector3(8.95f, Y1, 10.9f));

            // skirting boards and ceiling beams give the rooms scale
            Skirting(Y1); Skirting(Y2);
        }

        static void Railing(Vector3 a, Vector3 b)
        {
            Vector3 d = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            Vector3 min = Vector3.Min(a, b) - new Vector3(0.03f, 0f, 0.03f), max = Vector3.Max(a, b) + new Vector3(0.03f, 0f, 0.03f);
            decor.Box(new Vector3(min.x, a.y + 0.92f, min.z), new Vector3(max.x, a.y + 0.98f, max.z), mTrim);
            decor.Box(new Vector3(min.x, a.y + 0.05f, min.z), new Vector3(max.x, a.y + 0.10f, max.z), mTrim);
            int count = Mathf.Max(2, Mathf.RoundToInt(len / 0.22f));
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = a + d * (len * i / count);
                bool post = i == 0 || i == count;
                float w = post ? 0.055f : 0.018f;
                decor.Box(new Vector3(p.x - w, a.y, p.z - w), new Vector3(p.x + w, a.y + (post ? 1.08f : 0.95f), p.z + w), mTrim);
            }
            // Collision as one thin wall so nobody falls into the stairwell.
            var blocker = new GameObject("RailingCollider");
            blocker.transform.SetParent(archRoot, false);
            blocker.layer = Layers.Environment;
            blocker.isStatic = true;
            var col = blocker.AddComponent<BoxCollider>();
            col.center = (a + b) * 0.5f + Vector3.up * 0.55f;
            col.size = new Vector3(Mathf.Abs(b.x - a.x) + 0.08f, 1.1f, Mathf.Abs(b.z - a.z) + 0.08f);
        }

        // Skirting along the inside of the outer walls and around the main rooms of a level.
        static void Skirting(float y)
        {
            void Run(float x0, float z0, float x1, float z1)
            {
                Vector3 min = new Vector3(Mathf.Min(x0, x1), y, Mathf.Min(z0, z1)), max = new Vector3(Mathf.Max(x0, x1), y + 0.11f, Mathf.Max(z0, z1));
                if (max.x - min.x < 0.01f) { min.x -= 0.012f; max.x += 0.012f; }
                if (max.z - min.z < 0.01f) { min.z -= 0.012f; max.z += 0.012f; }
                decor.Box(min, max, mTrim);
            }
            float i = T * 0.5f + 0.012f;
            Run(i, i, i, 11 - i);
            Run(14 - i, i, 14 - i, 11 - i);
            Run(i, 11 - i, 5.5f - i, 11 - i);
            Run(8.5f + i, 11 - i, 14 - i, 11 - i);
            Run(i, i, 2.3f, i); Run(3.3f, i, 5.5f - i, i);
            Run(8.5f + i, i, 14 - i, i);
        }

        // ---------------------------------------------------------------- cellar

        static void BuildCellar()
        {
            curY = YC;
            Floor(-0.08f, -0.08f, 14.08f, 11.08f, mConcrete, null);
            Wall(0, 0, 14, 0, mStone, mStone);
            // the laundry vent needs a real hole through the east wall
            Wall(14, 0, 14, 11, mStone, mStone, new Op { kind = OpKind.Arch, at = 2.2f, width = 0.56f, bottom = 0.29f, top = 0.71f });
            Wall(14, 11, 0, 11, mStone, mStone, HD(7f, "grotto"));
            Wall(0, 11, 0, 0, mStone, mStone);
            Wall(5.5f, 0, 5.5f, 4.5f, mStone, mStone);
            Wall(5.5f, 4.5f, 5.5f, 11, mStone, mStone, D(3.5f, "storage"));
            Wall(0, 4.5f, 5.5f, 4.5f, mStone, mStone, D(2.5f, "memorial"));
            Wall(5.5f, 4.5f, 8.5f, 4.5f, mStone, mStone, D(1.5f, "laundry"));
            Wall(8.5f, 4.5f, 14, 4.5f, mStone, mStone);
            Wall(8.5f, 4.5f, 8.5f, 9.8f, mStone, mStone, D(2.5f, "boiler"));
            Wall(8.5f, 9.8f, 14, 9.8f, mStone, mStone);
            // stairs from the ground floor: top at x=13, descending west to x=8.9
            Stairs("StairsCellar", new Vector3(8.9f, YC, 10.4f), Vector3.right, 1.2f, Y1 - YC, 4.1f, mConcrete);
        }

        // ---------------------------------------------------------------- grotto

        static void BuildGrotto()
        {
            // tunnel behind the cellar door: landing, then steps down to the north
            solid.Box(new Vector3(6.2f, YC - SlabT, 11.08f), new Vector3(7.8f, YC, 11.6f), mRock);
            Stairs("StairsGrotto", new Vector3(7f, YG, 16.7f), Vector3.back, 1.5f, YC - YG, 5.1f, mRock);
            solid.Box(new Vector3(5.5f, YG - 2f, 11.08f), new Vector3(6.25f, -0.5f, 16.7f), mRock);
            solid.Box(new Vector3(7.75f, YG - 2f, 11.08f), new Vector3(8.5f, -0.5f, 16.7f), mRock);
            solid.Box(new Vector3(5.5f, -0.9f, 11.08f), new Vector3(8.5f, -0.5f, 13f), mRock);
            solid.Box(new Vector3(5.5f, -1.65f, 13f), new Vector3(8.5f, -0.5f, 15f), mRock);
            solid.Box(new Vector3(5.5f, -2.95f, 15f), new Vector3(8.5f, -0.5f, 16.7f), mRock);

            // cave hall: quays, basin, walls, ceiling
            const float x0 = -1.5f, x1 = 15.5f, z0 = 16.7f, z1 = 31f;
            solid.Box(new Vector3(x0, YG - 2.5f, z0), new Vector3(x1, YG, 21f), mRock);            // south quay
            solid.Box(new Vector3(x0, YG - 2.5f, 21f), new Vector3(4.5f, YG, z1), mRock);          // west quay
            solid.Box(new Vector3(4.5f, YG - 2.8f, 21f), new Vector3(x1, YG - 2.5f, z1 + 6f), mRock); // basin floor
            solid.Box(new Vector3(x0 - 1.2f, YG - 2.5f, z0 - 1f), new Vector3(x0, -1.6f, z1 + 1f), mRock);   // west wall
            solid.Box(new Vector3(x1, YG - 2.5f, z0 - 1f), new Vector3(x1 + 1.2f, -1.6f, z1 + 1f), mRock);   // east wall
            solid.Box(new Vector3(x0, YG - 0.5f, z0 - 1f), new Vector3(5.5f, -1.6f, z0), mRock);    // south wall, west of tunnel
            solid.Box(new Vector3(8.5f, YG - 0.5f, z0 - 1f), new Vector3(x1, -1.6f, z0), mRock);    // south wall, east of tunnel
            solid.Box(new Vector3(5.5f, -2.95f, z0 - 1f), new Vector3(8.5f, -1.6f, z0), mRock);      // above tunnel mouth
            solid.Box(new Vector3(x0 - 1.2f, -2.1f, z0 - 1f), new Vector3(x1 + 1.2f, -1.6f, z1 + 1f), mRock); // ceiling
            // wooden dock boards over the quay edges
            for (int i = 0; i < 28; i++)
            {
                float x = x0 + 0.1f + i * 0.6f;
                if (x > x1 - 0.6f) break;
                decor.Box(new Vector3(x, YG, 19.2f), new Vector3(x + 0.56f, YG + 0.035f, 21.25f), mWeathered);
            }
            for (int i = 0; i < 16; i++)
                decor.Box(new Vector3(2.6f, YG, 21.3f + i * 0.6f), new Vector3(4.75f, YG + 0.035f, 21.86f + i * 0.6f), mWeathered);
            // cliff face with the sea-gate mouth (x 7.3..10.7)
            solid.Box(new Vector3(-40f, YG - 3f, z1), new Vector3(7.3f, YGround, z1 + 1.4f), mRock);
            solid.Box(new Vector3(10.7f, YG - 3f, z1), new Vector3(54f, YGround, z1 + 1.4f), mRock);
            solid.Box(new Vector3(7.3f, -4.98f, z1), new Vector3(10.7f, YGround, z1 + 1.4f), mRock);
            // the quay must not swallow the channel to the gate: nothing to add, basin spans x 4.5..15.5
        }

        // ---------------------------------------------------------------- exterior

        static void BuildExterior()
        {
            // ground around the house footprint
            solid.Box(new Vector3(-40f, YGround - 0.6f, -50f), new Vector3(54f, YGround, -0.08f), mMud);
            solid.Box(new Vector3(-40f, YGround - 0.6f, 11.08f), new Vector3(54f, YGround, 31f), mMud);
            solid.Box(new Vector3(-40f, YGround - 0.6f, -0.08f), new Vector3(-0.08f, YGround, 11.08f), mMud);
            solid.Box(new Vector3(14.08f, YGround - 0.6f, -0.08f), new Vector3(54f, YGround, 11.08f), mMud);
            // gravel path from the porch to the gate, and to the shed
            solid.Box(new Vector3(6.1f, YGround, -18f), new Vector3(7.9f, YGround + 0.03f, -0.9f), mGravel);
            solid.Box(new Vector3(7.9f, YGround, -9.6f), new Vector3(15.5f, YGround + 0.03f, -8.4f), mGravel);
            // porch
            solid.Box(new Vector3(6.0f, YGround, -1.1f), new Vector3(8.0f, Y1 - 0.02f, -0.08f), mStone);

            // roof: two slate slabs and gable ends
            const float eave = Y2 + H + SlabT, ridge = eave + 3.0f, over = 0.55f;
            float half = 5.5f + over, slopeLen = Mathf.Sqrt(half * half + 3.0f * 3.0f) + 0.2f;
            float angle = Mathf.Atan2(3.0f, 5.5f) * Mathf.Rad2Deg;
            Geo.Slab("RoofSouth", archRoot, new Vector3(7f, (eave + ridge) * 0.5f - 0.12f, 5.5f - half * 0.5f + 0.1f),
                Quaternion.Euler(-angle, 0f, 0f), new Vector3(14f + over * 2f, 0.14f, slopeLen), mRoof, Layers.Environment, true);
            Geo.Slab("RoofNorth", archRoot, new Vector3(7f, (eave + ridge) * 0.5f - 0.12f, 5.5f + half * 0.5f - 0.1f),
                Quaternion.Euler(angle, 0f, 0f), new Vector3(14f + over * 2f, 0.14f, slopeLen), mRoof, Layers.Environment, true);
            Geo.Gable("GableWest", archRoot, new Vector3(-0.08f, eave, 11.08f), new Vector3(-0.08f, eave, -0.08f), new Vector3(-0.08f, ridge, 5.5f), 0.16f, mExt, Layers.Environment);
            Geo.Gable("GableEast", archRoot, new Vector3(14.08f, eave, -0.08f), new Vector3(14.08f, eave, 11.08f), new Vector3(14.08f, ridge, 5.5f), 0.16f, mExt, Layers.Environment);
            // chimney above the living-room fireplace
            solid.Box(new Vector3(0.2f, eave - 0.2f, 2.5f), new Vector3(1.1f, ridge + 0.9f, 3.5f), mBrick);

            // shed (x 15.5..20.5, z -12..-7), door on the west side
            float sy = YGround;
            curY = sy;
            solid.Box(new Vector3(15.5f, sy, -12f), new Vector3(20.5f, sy + 0.06f, -7f), mFloorWorn);
            ShedWall(15.5f, -12f, 20.5f, -12f);
            ShedWall(20.5f, -12f, 20.5f, -7f);
            ShedWall(20.5f, -7f, 15.5f, -7f);
            // west wall with the door opening (z -10.05..-9.15)
            solid.Box(new Vector3(15.44f, sy, -12.06f), new Vector3(15.56f, sy + 2.5f, -10.05f), mWeathered);
            solid.Box(new Vector3(15.44f, sy, -9.15f), new Vector3(15.56f, sy + 2.5f, -6.94f), mWeathered);
            solid.Box(new Vector3(15.44f, sy + 2.05f, -10.05f), new Vector3(15.56f, sy + 2.5f, -9.15f), mWeathered);
            Fit(HD(0f, "shed"), new Vector3(15.5f, sy + 0.06f, -9.6f), Vector3.forward, Vector3.left);
            Geo.Slab("ShedRoof", archRoot, new Vector3(18f, sy + 2.75f, -9.5f), Quaternion.Euler(0f, 0f, -7f), new Vector3(5.9f, 0.06f, 5.9f), mCorrugated, Layers.Environment, true);
        }

        static void ShedWall(float x0, float z0, float x1, float z1)
        {
            Vector3 min = new Vector3(Mathf.Min(x0, x1) - 0.06f, YGround, Mathf.Min(z0, z1) - 0.06f);
            Vector3 max = new Vector3(Mathf.Max(x0, x1) + 0.06f, YGround + 2.5f, Mathf.Max(z0, z1) + 0.06f);
            solid.Box(min, max, mWeathered);
        }

        // ---------------------------------------------------------------- navmesh

        // Doors are 0.9 m wide: the default 0.5 m agent radius would seal every doorway.
        static void ConfigureNavAgent()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var settings = so.FindProperty("m_Settings");
            if (settings == null || settings.arraySize == 0) return;
            var s0 = settings.GetArrayElementAtIndex(0);
            s0.FindPropertyRelative("agentRadius").floatValue = 0.27f;
            s0.FindPropertyRelative("agentHeight").floatValue = 1.85f;
            s0.FindPropertyRelative("agentClimb").floatValue = 0.42f;
            s0.FindPropertyRelative("agentSlope").floatValue = 45f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BakeNavMesh()
        {
            ConfigureNavAgent();
            var go = new GameObject("NavMesh");
            go.transform.SetParent(root, false);
            var surface = go.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            surface.collectObjects = Unity.AI.Navigation.CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = LayerMask.GetMask(Layers.EnvironmentName);
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.07f;
            surface.overrideTileSize = true;
            surface.tileSize = 128;
            surface.BuildNavMesh();
            System.IO.Directory.CreateDirectory("Assets/Game/Scenes");
            string path = "Assets/Game/Scenes/GameNavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            if (surface.navMeshData != null) AssetDatabase.CreateAsset(surface.navMeshData, path);
        }
    }
}
