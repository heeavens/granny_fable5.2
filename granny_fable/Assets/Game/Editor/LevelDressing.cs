using UnityEngine;

namespace GlukhoyMys.EditorTools
{
    public static partial class LevelBuilder
    {
        static Material mCarpet, mWater;
        static Renderer towerLamp;

        static GameObject Deco(string customName, Vector3 position, float yaw, bool collide = false, string group = "Props")
        {
            var go = SpawnCustom(group, customName, propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            if (collide)
            {
                FitBox(go);
                Layers.SetLayerRecursive(go, Layers.Environment);
            }
            else Layers.SetLayerRecursive(go, Layers.Decor);
            return go;
        }

        // Two curtain panels flanking a window. inward: unit normal pointing into the room.
        static void Curtains(Vector3 windowBase, Vector3 inward)
        {
            Vector3 tangent = Vector3.Cross(Vector3.up, inward);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = windowBase + tangent * (0.62f * s) + inward * 0.17f + Vector3.up * 2.36f;
                Deco("curtain", p, Quaternion.LookRotation(inward).eulerAngles.y);
            }
        }

        static void Picture(Vector3 position, float yaw, float scale = 1f)
        {
            var go = Deco("picture_frame", position, yaw);
            if (go == null) return;
            go.transform.localScale = Vector3.one * scale;
            var canvas = Geo.FindDeep(go.transform, "Canvas");
            if (canvas != null)
            {
                var r = canvas.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = ArtLibrary.Plain("canvas_dark", new Color(0.09f, 0.075f, 0.06f), 0f, 0.35f, "plaster_peeling", 1f);
            }
        }

        static void Rug(float x0, float z0, float x1, float z1, float y)
        {
            decor.Box(new Vector3(x0, y, z0), new Vector3(x1, y + 0.012f, z1), mCarpet);
        }

        static void BuildDressing()
        {
            mCarpet = ArtLibrary.Tiled("carpet_old", null, new Color(0.42f, 0.20f, 0.17f), 0.5f, 1f, 1f, 1024);
            var late = new MeshBatch();
            var lateSolid = new MeshBatch();

            // ================= upper floor =================
            // guest room
            SpawnPH("painted_wooden_chair_01", new Vector3(10.1f, Y2, 7.7f), 35f);
            Deco("lantern", new Vector3(11.75f, Y2 + 0.58f, 10.68f), 20f, false, "Items");
            Curtains(new Vector3(14f, Y2, 9f), Vector3.left);
            late.Box(new Vector3(9.6f, Y2, 8.2f), new Vector3(11.8f, Y2 + 0.012f, 9.9f), mCarpet);
            Picture(new Vector3(8.59f, Y2 + 1.6f, 7.8f), 90f, 0.8f);

            // keeper's bedroom
            SpawnPH("Rockingchair_01", new Vector3(10.2f, Y2, 1.1f), 40f);
            SpawnPH("vintage_oil_lamp", new Vector3(12.75f, Y2 + 0.88f, 0.4f), 0f, 0.55f, false, false);
            SpawnPH("ornate_mirror_01", new Vector3(12.4f, Y2 + 1.25f, 0.11f), 0f, 1f, false, false);
            Picture(new Vector3(12.35f, Y2 + 1.75f, 3.91f), 180f);
            Curtains(new Vector3(11.25f, Y2, 0f), Vector3.forward);
            Curtains(new Vector3(14f, Y2, 2f), Vector3.left);
            late.Box(new Vector3(10.6f, Y2, 0.9f), new Vector3(13.4f, Y2 + 0.012f, 1.8f), mCarpet);

            // bathroom
            Deco("bathtub", new Vector3(12.3f, Y2, 6.5f), 0f, true);
            Deco("toilet", new Vector3(13.1f, Y2, 4.09f), 0f, true);
            Deco("sink", new Vector3(10.6f, Y2, 4.09f), 0f, true);
            SpawnPH("wooden_bucket_01", new Vector3(10.9f, Y2, 6.4f), 30f);

            // nursery
            var cradle = Deco("cradle", new Vector3(1.35f, Y2, 3.3f), 25f);
            if (cradle != null)
            {
                // open-topped shell so whatever lies on the bedding can be picked up
                Shell(cradle, new Vector3(-0.44f, 0f, -0.27f), new Vector3(0.44f, 0.46f, 0.27f), false, true, 0.04f);
                Layers.SetLayerRecursive(cradle, Layers.Environment);
            }
            Deco("doll", new Vector3(4.25f, Y2 + 0.6f, 3.55f), 140f, false, "Items");
            SpawnPH("Rockingchair_01", new Vector3(2.7f, Y2, 1.7f), 210f);
            SpawnPH("wooden_stool_01", new Vector3(0.7f, Y2, 1.8f), 0f);
            Curtains(new Vector3(2.75f, Y2, 0f), Vector3.forward);
            Curtains(new Vector3(0f, Y2, 2.5f), Vector3.right);
            Picture(new Vector3(2.8f, Y2 + 1.6f, 4.91f), 180f, 0.7f);
            late.Box(new Vector3(1.6f, Y2, 1.6f), new Vector3(4.0f, Y2 + 0.012f, 3.4f), mCarpet);

            // study
            SpawnPH("round_wooden_table_01", new Vector3(2.6f, Y2, 8.0f), 0f, 0.75f);
            SpawnPH("vintage_radio_transceiver", new Vector3(2.25f, Y2 + 0.755f, 8.45f), 150f, 0.8f, false, false);
            SpawnPH("vintage_oil_lamp", new Vector3(3.0f, Y2 + 0.755f, 7.6f), 0f, 0.55f, false, false);
            SpawnPH("ArmChair_01", new Vector3(1.5f, Y2, 7.2f), 55f);
            SpawnPH("wooden_bookshelf_worn", new Vector3(4.3f, Y2, 5.42f), 0f);
            SpawnPH("GothicCommode_01", new Vector3(1.3f, Y2, 10.58f), 180f);
            SpawnPH("book_encyclopedia_set_01", new Vector3(1.3f, Y2 + 1.21f, 10.6f), 180f, 1f, false, false);
            SpawnPH("vintage_telephone_wall_clock", new Vector3(5.38f, Y2 + 1.25f, 7.4f), 270f, 1f, false, false);
            Curtains(new Vector3(2.75f, Y2, 11f), Vector3.back);
            Picture(new Vector3(0.09f, Y2 + 1.65f, 9.9f), 90f);

            // corridor
            Deco("lantern", new Vector3(7.95f, Y2 + 0.58f, 0.32f), 70f, false, "Items");
            SpawnPH("painted_wooden_bench", new Vector3(8.12f, Y2, 7.35f), 270f);
            Picture(new Vector3(8.41f, Y2 + 1.6f, 3.2f), 270f, 0.75f);
            Picture(new Vector3(5.59f, Y2 + 1.6f, 1.1f), 90f, 0.75f);
            late.Box(new Vector3(6.4f, Y2, 0.5f), new Vector3(7.6f, Y2 + 0.012f, 5.2f), mCarpet);

            // ================= ground floor =================
            // hall
            SpawnPH("painted_wooden_bench", new Vector3(5.9f, Y1, 1.0f), 90f);
            SpawnPH("vintage_telephone_wall_clock", new Vector3(8.38f, Y1 + 1.3f, 0.9f), 270f, 1f, false, false);
            late.Box(new Vector3(6.3f, Y1, 0.6f), new Vector3(7.7f, Y1 + 0.012f, 3.8f), mCarpet);
            Picture(new Vector3(5.59f, Y1 + 1.6f, 3.6f), 90f, 0.75f);

            // stair hall
            Picture(new Vector3(8.41f, Y1 + 1.6f, 7.6f), 270f, 0.8f);
            SpawnPH("wooden_crate_01", new Vector3(7.9f, Y1, 10.5f), 15f);

            // living room: fireplace on the west wall
            lateSolid.Box(new Vector3(0.08f, Y1, 2.1f), new Vector3(0.95f, Y1 + 0.06f, 3.9f), mBrick);
            lateSolid.Box(new Vector3(0.08f, Y1, 2.15f), new Vector3(0.7f, Y1 + 1.25f, 2.45f), mBrick);
            lateSolid.Box(new Vector3(0.08f, Y1, 3.55f), new Vector3(0.7f, Y1 + 1.25f, 3.85f), mBrick);
            lateSolid.Box(new Vector3(0.08f, Y1 + 1.0f, 2.45f), new Vector3(0.7f, Y1 + 1.25f, 3.55f), mBrick);
            lateSolid.Box(new Vector3(0.08f, Y1 + 1.25f, 2.0f), new Vector3(0.82f, Y1 + 1.33f, 4.0f), mTrim);
            lateSolid.Box(new Vector3(0.08f, Y1 + 1.33f, 2.3f), new Vector3(0.55f, Y1 + H, 3.7f), mBrick);
            Deco("fire_grate", new Vector3(0.42f, Y1 + 0.06f, 3.0f), 90f);
            SpawnPH("mantel_clock_01", new Vector3(0.45f, Y1 + 1.33f, 3.0f), 90f, 1f, false, false);
            SpawnPH("sofa_03", new Vector3(3.4f, Y1, 3.0f), 270f);
            SpawnPH("ArmChair_01", new Vector3(1.9f, Y1, 1.45f), 40f);
            SpawnPH("round_wooden_table_01", new Vector3(2.0f, Y1, 3.1f), 0f, 0.5f);
            SpawnPH("vintage_oil_lamp", new Vector3(2.0f, Y1 + 0.505f, 3.1f), 0f, 0.5f, false, false);
            SpawnPH("wooden_bookshelf_worn", new Vector3(4.4f, Y1, 5.58f), 180f);
            Picture(new Vector3(0.57f, Y1 + 2.0f, 3.0f), 90f, 0.9f);
            Curtains(new Vector3(1.5f, Y1, 0f), Vector3.forward);
            Curtains(new Vector3(4.0f, Y1, 0f), Vector3.forward);
            late.Box(new Vector3(1.2f, Y1, 1.9f), new Vector3(3.0f, Y1 + 0.012f, 4.3f), mCarpet);

            // kitchen
            Deco("stove", new Vector3(9.6f, Y1, 4.56f), 180f, true);
            SpawnPH("vintage_electric_kettle", new Vector3(9.34f, Y1 + 0.86f, 4.55f), 200f, 1f, false, false);
            SpawnPH("pot_enamel_01", new Vector3(9.9f, Y1 + 0.86f, 4.65f), 20f, 1f, false, false);
            SpawnPH("dining_table", new Vector3(11.6f, Y1, 2.9f), 0f);
            SpawnPH("painted_wooden_chair_02", new Vector3(11.0f, Y1, 1.9f), 10f);
            SpawnPH("painted_wooden_chair_02", new Vector3(12.3f, Y1, 3.9f), 190f);
            SpawnPH("painted_wooden_chair_01", new Vector3(13.2f, Y1, 2.8f), 265f);
            SpawnPH("wine_bottles_01", new Vector3(11.9f, Y1 + 0.885f, 2.8f), 30f, 1f, false, false);
            SpawnPH("wooden_cutting_board", new Vector3(10.0f, Y1 + 0.905f, 0.45f), 15f, 1f, false, false);
            Deco("sink", new Vector3(13.91f, Y1, 4.2f), 270f, true);
            Curtains(new Vector3(11.25f, Y1, 0f), Vector3.forward);

            // pantry
            SpawnPH("wooden_bookshelf_worn", new Vector3(11.0f, Y1, 7.58f), 180f);
            SpawnPH("wine_barrel_01", new Vector3(13.3f, Y1, 5.65f), 0f);
            SpawnPH("wine_barrel_01", new Vector3(12.45f, Y1, 5.6f), 70f);
            SpawnPH("compost_bag_02", new Vector3(9.3f, Y1, 7.4f), 20f);
            SpawnPH("compost_bag_02", new Vector3(9.9f, Y1, 7.5f), 110f);
            SpawnPH("wooden_crate_01", new Vector3(13.2f, Y1, 6.6f), 80f);

            // cellar-stair room
            SpawnPH("wooden_ladder", new Vector3(13.55f, Y1, 8.5f), 270f);
            SpawnPH("Barrel_01", new Vector3(12.6f, Y1, 8.5f), 0f);

            // workshop
            SpawnPH("dining_table", new Vector3(0.82f, Y1, 8.4f), 90f, 0.8f);
            SpawnPH("metal_toolbox", new Vector3(0.75f, Y1 + 0.705f, 9.3f), 80f, 1f, false, false);
            SpawnPH("metal_jerrycan", new Vector3(0.5f, Y1, 6.6f), 10f);
            SpawnPH("Barrel_01", new Vector3(5.0f, Y1, 7.4f), 0f);
            SpawnPH("wooden_military_crate", new Vector3(2.7f, Y1, 10.5f), 5f);
            SpawnPH("wooden_stool_01", new Vector3(1.7f, Y1, 8.2f), 20f);
            SpawnPH("lifebuoy", new Vector3(3.6f, Y1 + 1.2f, 10.84f), 0f, 1f, false, false);
            SpawnPH("wooden_axe", new Vector3(5.25f, Y1, 8.6f), 0f, 1f, false, false);

            // ================= cellar =================
            SpawnPH("scandinavian_masonry_heater", new Vector3(13.2f, YC, 7.2f), 270f);
            SpawnPH("Barrel_01", new Vector3(9.3f, YC, 5.2f), 0f);
            SpawnPH("Barrel_01", new Vector3(10.0f, YC, 5.1f), 40f);
            SpawnPH("compost_bag_02", new Vector3(13.2f, YC, 5.3f), 0f);
            SpawnPH("compost_bag_02", new Vector3(12.5f, YC, 5.2f), 60f);
            for (int i = 0; i < 4; i++) SpawnPH("wine_barrel_01", new Vector3(0.6f, YC, 5.4f + i * 1.0f), i * 37f);
            SpawnPH("wooden_military_crate", new Vector3(2.6f, YC, 10.4f), 10f);
            SpawnPH("wooden_bookshelf_worn", new Vector3(4.3f, YC, 4.94f), 0f);
            SpawnPH("wine_bottles_01", new Vector3(3.1f, YC + 0.48f, 10.4f), 0f, 1f, false, false);
            for (int i = 0; i < 3; i++)
                SpawnPH("wooden_candlestick", new Vector3(2.35f + i * 0.4f, YC, 0.75f + (i == 1 ? 0.2f : 0f)), i * 50f, 1f, false, false);
            Deco("doll", new Vector3(3.15f, YC + 0.14f, 0.5f), 200f, false, "Items");
            Picture(new Vector3(2.75f, YC + 1.75f, 0.09f), 0f, 0.8f);
            SpawnPH("wooden_bucket_01", new Vector3(8.3f, YC, 1.0f), 0f);
            SpawnPH("wooden_bucket_01", new Vector3(7.8f, YC, 0.6f), 60f);
            SpawnPH("painted_wooden_bench", new Vector3(10.5f, YC, 0.4f), 0f);
            Deco("bathtub", new Vector3(7.0f, YC, 2.8f), 90f, true);
            SpawnPH("wooden_crate_01", new Vector3(8.0f, YC, 10.4f), 100f);
            // exposed pipes along the cellar corridor ceiling
            lateSolid.Box(new Vector3(5.75f, YC + 2.45f, 4.6f), new Vector3(5.87f, YC + 2.57f, 10.9f), mRust);
            lateSolid.Box(new Vector3(5.95f, YC + 2.5f, 4.6f), new Vector3(6.02f, YC + 2.57f, 10.9f), mRust);

            // ================= grotto =================
            SpawnPH("wooden_military_crate", new Vector3(1.2f, YG, 28.6f), 20f);
            SpawnPH("Barrel_01", new Vector3(3.0f, YG, 18.2f), 0f);
            SpawnPH("Barrel_01", new Vector3(12.4f, YG, 17.4f), 30f);
            SpawnPH("wine_barrel_01", new Vector3(13.4f, YG, 18.6f), 80f);
            SpawnPH("lifebuoy", new Vector3(-1.42f, YG + 1.5f, 24f), 90f, 1f, false, false);
            SpawnPH("wooden_crate_01", new Vector3(0.2f, YG, 22f), 70f);
            Deco("lantern", new Vector3(3.0f, YG + 0.88f, 18.2f), 0f, false, "Items");
            SpawnPH("rock_face_01", new Vector3(13.0f, YG, 26.5f), 250f, 0.9f, false, false);
            SpawnPH("boulder_01", new Vector3(-0.6f, YG, 30f), 0f, 1.2f, true, true);
            // invisible rails keep the player out of the water
            Blocker(new Vector3(4.6f, YG + 0.5f, 26f), new Vector3(0.1f, 1.2f, 10f));
            Blocker(new Vector3(10f, YG + 0.5f, 21.1f), new Vector3(11f, 1.2f, 0.1f));
            mWater = ArtLibrary.Tiled("gravel_dark", "water_dark", new Color(0.02f, 0.04f, 0.05f), 2.0f, 0.22f, 0.06f, 1024);
            mWater.SetFloat("_Metallic", 0f);
            var sea = Geo.Slab("Sea", propRoot, new Vector3(7f, YWater - 0.02f, 80f), Quaternion.identity, new Vector3(400f, 0.04f, 400f), mWater, Layers.Decor, false);
            sea.isStatic = false;
            foreach (var r in sea.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sea.AddComponent<UvScroll>();

            // broken rock along the sea face of the cliff, so the boat ending does not sail past a flat wall
            for (int i = 0; i < 7; i++)
                SpawnPH("rock_face_01", new Vector3(-14f + i * 8.5f + (i >= 3 ? 4f : 0f), YWater - 2.2f, 33.6f + (i % 2) * 0.8f), 180f + (i % 3 - 1) * 14f, 1.9f, false, false);

            // ================= yard =================
            var tower = Deco("lighthouse", new Vector3(21.5f, YGround, 4.5f), 270f);
            if (tower != null)
            {
                var col = tower.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 9f, 0f);
                col.radius = 2.5f;
                col.height = 18f;
                Layers.SetLayerRecursive(tower, Layers.Environment);
                var lamp = Geo.FindDeep(tower.transform, "Lamp");
                if (lamp != null && lamp.GetComponent<Renderer>() != null)
                {
                    towerLamp = lamp.GetComponent<Renderer>();
                    towerLamp.sharedMaterial = ArtLibrary.Lib("M_Mirror");
                }
            }
            Fence(-9f, -18f, 5.2f, -18f);
            Fence(8.8f, -18f, 26f, -18f);
            Fence(26f, -18f, 26f, 15f);
            Fence(26f, 15f, -9f, 15f);
            Fence(-9f, 15f, -9f, -18f);
            SpawnPH("tree_stump_01", new Vector3(-3.5f, YGround, -6f), 0f);
            SpawnPH("wooden_axe", new Vector3(-3.4f, YGround + 0.5f, -6.1f), 30f, 1f, false, false);
            SpawnPH("boulder_01", new Vector3(11.5f, YGround, -13f), 60f, 1.3f);
            SpawnPH("boulder_01", new Vector3(-6.5f, YGround, 6f), 140f, 1.6f);
            SpawnPH("rock_moss_set_01", new Vector3(-3f, YGround, -14f), 20f, 1f, false, false);
            SpawnPH("dead_tree_trunk", new Vector3(3.5f, YGround, -13.5f), 70f);
            SpawnPH("Barrel_01", new Vector3(15.0f, YGround, -6.6f), 0f);
            SpawnPH("wooden_crate_01", new Vector3(14.6f, YGround, -7.6f), 40f);
            Deco("lantern", new Vector3(8.0f, Y1 + 1.75f, -0.2f), 0f, false, "Items");
            Deco("lantern", new Vector3(8.95f, YGround + 1.78f, -17.6f), 0f, false, "Items");
            Deco("lantern", new Vector3(1.2f, YG + 0.48f, 28.2f), 0f, false, "Items");
            // shed interior: shelf along the east wall, clutter
            lateSolid.Box(new Vector3(19.95f, YGround + 0.90f, -11.4f), new Vector3(20.44f, YGround + 0.94f, -7.6f), mWeathered);
            lateSolid.Box(new Vector3(20.36f, YGround, -11.3f), new Vector3(20.44f, YGround + 0.9f, -11.2f), mWeathered);
            lateSolid.Box(new Vector3(20.36f, YGround, -7.8f), new Vector3(20.44f, YGround + 0.9f, -7.7f), mWeathered);
            SpawnPH("metal_jerrycan", new Vector3(17.2f, YGround + 0.06f, -11.4f), 40f);
            SpawnPH("wooden_ladder", new Vector3(18.6f, YGround + 0.06f, -7.3f), 180f);
            SpawnPH("metal_toolbox", new Vector3(20.15f, YGround + 0.945f, -10.4f), 280f, 1f, false, false);
            Deco("lantern", new Vector3(20.15f, YGround + 0.945f, -9.6f), 0f, false, "Items");

            late.Build("Rugs", archRoot, Layers.Decor, false, null, false);
            lateSolid.Build("BuiltIns", archRoot, Layers.Environment, true, SurfaceOf);
        }

        static void Blocker(Vector3 center, Vector3 size)
        {
            var go = new GameObject("Blocker");
            go.transform.SetParent(archRoot, false);
            go.transform.position = center;
            go.layer = 2; // Ignore Raycast: stops bodies, never the interaction ray
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Fence(float x0, float z0, float x1, float z1)
        {
            Vector3 a = new Vector3(x0, YGround, z0), b = new Vector3(x1, YGround, z1);
            float len = Vector3.Distance(a, b);
            Vector3 d = (b - a) / len;
            int count = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            float step = len / count;
            float yaw = Quaternion.LookRotation(Vector3.Cross(d, Vector3.up)).eulerAngles.y;
            for (int i = 0; i < count; i++)
            {
                var go = SpawnCustom("Props", "fence", propRoot, a + d * (step * (i + 0.5f)), Quaternion.Euler(0f, yaw, 0f));
                if (go == null) break;
                go.transform.localScale = new Vector3(step / 3f, 1f, 1f);
                Layers.SetLayerRecursive(go, Layers.Decor);
                go.isStatic = true;
            }
            var wall = new GameObject("FenceCollider");
            wall.transform.SetParent(archRoot, false);
            wall.layer = Layers.Environment;
            wall.isStatic = true;
            var col = wall.AddComponent<BoxCollider>();
            col.center = (a + b) * 0.5f + Vector3.up * 1.1f;
            col.size = new Vector3(Mathf.Abs(b.x - a.x) + 0.2f, 2.4f, Mathf.Abs(b.z - a.z) + 0.2f);
        }
    }
}
