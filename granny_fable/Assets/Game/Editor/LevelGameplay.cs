using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GlukhoyMys.EditorTools
{
    public static partial class LevelBuilder
    {
        // Scene-wide references gathered while building.
        static GateController gateCtl;
        static CodeLock gateCode;
        static Transform boatRoot;
        static UseSlot locketSlot;
        static Readable noteA, noteB;
        static Transform playerStart;
        static readonly List<HidingSpot> hides = new List<HidingSpot>();

        // ---------------------------------------------------------------- helpers

        static ItemSpot Spot(string group, Transform parent, Vector3 localPosition, float yaw = 0f)
        {
            var go = new GameObject("Spot_" + group);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var s = go.AddComponent<ItemSpot>();
            s.group = group;
            s.where = spotWhere;
            s.requires = spotNeeds;
            s.requiresExtra = spotNeedsExtra;
            spots.Add(s);
            return s;
        }

        static string spotWhere = "";
        static ItemId spotNeeds, spotNeedsExtra;

        // Describes the spots created next, for the route page.
        static void At(string where, ItemId needs = ItemId.None, ItemId needsExtra = ItemId.None)
        {
            spotWhere = where;
            spotNeeds = needs;
            spotNeedsExtra = needsExtra;
        }

        static ItemSpot SpotWorld(string group, Vector3 position, float yaw = 0f)
        {
            var s = Spot(group, playRoot, Vector3.zero, yaw);
            s.transform.position = position;
            return s;
        }

        static BoxCollider FitBox(GameObject go, float minSize = 0f, Transform measure = null)
        {
            var t = go.transform;
            Quaternion r = t.rotation;
            Transform parent = t.parent;
            // Measure in the object's own axes.
            var rs = (measure != null ? measure : t).GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds();
            bool any = false;
            foreach (var rend in rs)
            {
                var mf = rend.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = t.InverseTransformPoint(rend.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                    else b.Encapsulate(local);
                }
            }
            var col = go.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = Vector3.Max(b.size, Vector3.one * minSize);
            return col;
        }

        // Thin collider walls around a local box, so the inside stays reachable by the interaction ray.
        static void Shell(GameObject go, Vector3 min, Vector3 max, bool openFront, bool openTop, float t = 0.03f)
        {
            void Add(Vector3 a, Vector3 b)
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = (a + b) * 0.5f;
                c.size = new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), Mathf.Abs(b.z - a.z));
            }
            Add(new Vector3(min.x, min.y, min.z), new Vector3(max.x, max.y, min.z + t));                    // back
            Add(new Vector3(min.x, min.y, min.z), new Vector3(min.x + t, max.y, max.z));                    // -x side
            Add(new Vector3(max.x - t, min.y, min.z), new Vector3(max.x, max.y, max.z));                    // +x side
            Add(new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y + t, max.z));                    // bottom
            if (!openTop) Add(new Vector3(min.x, max.y - t, min.z), new Vector3(max.x, max.y, max.z));      // top
            if (!openFront) Add(new Vector3(min.x, min.y, max.z - t), new Vector3(max.x, max.y, max.z));    // front
        }

        static Light Glint(GameObject go, float height = 0.12f)
        {
            var g = new GameObject("Glint");
            g.transform.SetParent(go.transform, false);
            g.transform.localPosition = new Vector3(0f, height, 0f);
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Palette.Amber;
            l.intensity = 0.55f;
            l.range = 0.75f;
            l.shadows = LightShadows.None;
            return l;
        }

        static ItemPickup Item(ItemId id, string model, string group, Vector3 holdPos, Vector3 holdEuler, bool metallic, float mass = 0.6f)
        {
            var go = SpawnCustom("Items", model, playRoot, Vector3.zero, Quaternion.identity);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(playRoot, false);
                go.transform.localScale = Vector3.one * 0.15f;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.name = "Item_" + id;
            FitBox(go, 0.07f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var item = go.AddComponent<ItemPickup>();
            item.id = id;
            item.spotGroup = group;
            item.holdPosition = holdPos;
            item.holdEuler = holdEuler;
            item.metallic = metallic;
            item.glint = Glint(go);
            Layers.SetLayerRecursive(go, Layers.Interact);
            items.Add(item);
            return item;
        }

        static Readable Note(string title, string body, Vector3 position, float yaw, bool handwritten = true, float tilt = 0f)
        {
            var go = SpawnCustom("Items", "journal_page", playRoot, position, Quaternion.Euler(tilt, yaw, 0f));
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(playRoot, false);
                go.transform.SetPositionAndRotation(position, Quaternion.Euler(tilt, yaw, 0f));
                go.transform.localScale = new Vector3(0.15f, 0.005f, 0.21f);
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.name = "Note_" + title;
            var col = FitBox(go, 0.02f);
            col.size = new Vector3(Mathf.Max(col.size.x, 0.16f), Mathf.Max(col.size.y, 0.05f), Mathf.Max(col.size.z, 0.16f));
            var r = go.AddComponent<Readable>();
            r.title = title;
            r.body = body;
            r.handwritten = handwritten;
            Glint(go, 0.15f);
            Layers.SetLayerRecursive(go, Layers.Interact);
            return r;
        }

        static void Flare(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Items", "flare_cartridge", playRoot, position, Quaternion.Euler(0f, yaw, 90f));
            if (go == null) return;
            go.name = "FlareAmmo";
            FitBox(go, 0.08f);
            go.AddComponent<FlareAmmo>();
            Glint(go, 0.1f);
            Layers.SetLayerRecursive(go, Layers.Interact);
        }

        static Door PartDoor(Transform part, int swing, float leafSign, float angle = 100f, bool collider = false)
        {
            if (part == null) return null;
            var d = part.gameObject.AddComponent<Door>();
            d.fixedSwing = swing;
            d.leafSign = leafSign;
            d.openAngle = angle;
            d.aiCanOpen = false;
            d.noise = 3.5f;
            d.speed = 3.2f;
            d.openSfx = "wardrobe_open";
            d.closeSfx = "wardrobe_close";
            if (collider)
            {
                FitBox(part.gameObject, 0.02f);
                Layers.SetLayerRecursive(part.gameObject, Layers.Door);
            }
            return d;
        }

        static UseSlot Slot(GameObject go, ItemId required, bool consume, string label, string prompt, string sfx, float noise)
        {
            var s = go.AddComponent<UseSlot>();
            s.required = required;
            s.consume = consume;
            s.label = label;
            s.usePrompt = prompt;
            s.sfx = sfx;
            s.noise = noise;
            s.hideOnUse = new GameObject[0];
            s.showOnUse = new GameObject[0];
            s.dropOnUse = new Rigidbody[0];
            return s;
        }

        static GameObject Trigger(string name, Transform parent, Vector3 localPos, float radius, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.layer = layer;
            go.AddComponent<SphereCollider>().radius = radius;
            return go;
        }

        static Rigidbody Loose(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.mass = 2f;
            return rb;
        }

        // ---------------------------------------------------------------- furniture with moving parts

        static GameObject Wardrobe(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Props", "wardrobe", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            var body = go.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1f, -0.015f);
            body.size = new Vector3(1.1f, 2f, 0.63f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            var l = PartDoor(Geo.FindDeep(go.transform, "DoorL"), 1, -1f);
            var r = PartDoor(Geo.FindDeep(go.transform, "DoorR"), -1, 1f);
            var hide = go.AddComponent<HidingSpot>();
            hide.insidePoint = Marker("Inside", go.transform, Vector3.zero);
            hide.insidePoint.localPosition = new Vector3(0f, 1.45f, 0.02f);
            hide.insidePoint.localRotation = Quaternion.identity;
            hide.exitPoint = Marker("Exit", go.transform, Vector3.zero);
            hide.exitPoint.localPosition = new Vector3(0f, 0f, 0.95f);
            hide.exitPoint.localRotation = Quaternion.identity;
            hide.doors = new[] { l, r };
            hide.lookLimit = 40f;
            hides.Add(hide);
            return go;
        }

        // Bed you can crawl under. openSide: +1 the room is on local +X, -1 on local -X.
        static GameObject Bed(Vector3 position, float yaw, int openSide)
        {
            var go = SpawnCustom("Props", "bed", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            // Mattress slab and the two ends collide; the space underneath stays open.
            var top = go.AddComponent<BoxCollider>();
            top.center = new Vector3(0f, 0.55f, 0f);
            top.size = new Vector3(0.95f, 0.3f, 2f);
            var head = go.AddComponent<BoxCollider>();
            head.center = new Vector3(0f, 0.55f, -0.98f);
            head.size = new Vector3(0.95f, 1.1f, 0.06f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            var hide = go.AddComponent<HidingSpot>();
            hide.insidePoint = Marker("Inside", go.transform, Vector3.zero);
            hide.insidePoint.localPosition = new Vector3(0f, 0.2f, 0.1f);
            hide.insidePoint.localRotation = Quaternion.Euler(0f, 90f * openSide, 0f);
            hide.exitPoint = Marker("Exit", go.transform, Vector3.zero);
            hide.exitPoint.localPosition = new Vector3(0.95f * openSide, 0f, 0.1f);
            hide.exitPoint.localRotation = Quaternion.Euler(0f, 90f * openSide, 0f);
            hide.doors = new Door[0];
            hide.lookLimit = 55f;
            hide.enterSfx = "bed_creak";
            hide.exitSfx = "bed_creak";
            hides.Add(hide);
            return go;
        }

        static GameObject Drawers(string model, Vector3 position, float yaw, string spotGroup, Vector3 bodyMin, Vector3 bodyMax, params int[] spotDrawers)
        {
            var go = SpawnCustom("Props", model, propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            Shell(go, bodyMin, bodyMax, true, false);
            Layers.SetLayerRecursive(go, Layers.Environment);
            for (int i = 1; i <= 3; i++)
            {
                var part = Geo.FindDeep(go.transform, "Drawer" + i);
                if (part == null) continue;
                var col = FitBox(part.gameObject, 0.02f);
                // Only the front panel collides, so an open drawer does not hide what is inside it.
                // The model sits turned inside its wrapper, so in the drawer's own axes the front is -Z.
                float front = col.center.z - col.size.z * 0.5f;
                col.center = new Vector3(col.center.x, col.center.y, front + 0.02f);
                col.size = new Vector3(col.size.x, col.size.y, 0.04f);
                var d = part.gameObject.AddComponent<Drawer>();
                d.slideAxis = Vector3.back;
                d.distance = 0.34f;
                Layers.SetLayerRecursive(part.gameObject, Layers.Interact);
                if (System.Array.IndexOf(spotDrawers, i) >= 0 && spotGroup != null)
                    Spot(spotGroup, part, new Vector3(0f, -0.03f, 0.02f), Random.Range(0f, 360f));
            }
            return go;
        }

        static GameObject Cabinet(string model, Vector3 position, float yaw, string spotGroup, Vector3 bodyMin, Vector3 bodyMax, params Vector3[] spotLocals)
        {
            var go = SpawnCustom("Props", model, propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            Shell(go, bodyMin, bodyMax, true, false);
            Layers.SetLayerRecursive(go, Layers.Environment);
            PartDoor(Geo.FindDeep(go.transform, "DoorL"), 1, -1f, 105f, true);
            PartDoor(Geo.FindDeep(go.transform, "DoorR"), -1, 1f, 105f, true);
            if (spotGroup != null)
                foreach (var p in spotLocals) Spot(spotGroup, go.transform, p, Random.Range(0f, 360f));
            return go;
        }

        // ---------------------------------------------------------------- gameplay

        static void BuildGameplay()
        {
            hides.Clear();

            // ---- doors: locks
            LockDoor("front", ItemId.KeyFrontDoor);
            LockDoor("nursery", ItemId.KeyNursery);
            LockDoor("grotto", ItemId.KeyBoathouse);

            // ================= upper floor =================
            // guest room (start)
            Bed(new Vector3(12.9f, Y2, 9.86f), 180f, 1);
            At("2 этаж, стартовая комната: тумбочка у кровати");
            Drawers("nightstand", new Vector3(11.75f, Y2, 10.68f), 180f, "free_small", new Vector3(-0.225f, 0f, -0.2f), new Vector3(0.225f, 0.58f, 0.2f), 1);
            Wardrobe(new Vector3(12.6f, Y2, 7.42f), 0f);
            playerStart = Marker("PlayerStart", playRoot, new Vector3(10.9f, Y2 + 0.02f, 9.1f), 250f);
            Note(Texts.Note5Title, Texts.Note5Body, new Vector3(9.25f, Y2 + 0.012f, 9.35f), 70f);

            // keeper's bedroom
            Bed(new Vector3(12.95f, Y2, 2.86f), 180f, 1);
            Bed(new Vector3(11.75f, Y2, 2.86f), 180f, -1);
            Wardrobe(new Vector3(8.92f, Y2, 3.25f), 90f);
            At("2 этаж, спальня хозяев: комод");
            Drawers("dresser", new Vector3(12.4f, Y2, 0.37f), 0f, "free_small", new Vector3(-0.47f, 0f, -0.24f), new Vector3(0.47f, 0.88f, 0.24f), 1, 3);
            At("2 этаж, спальня хозяев: сейф", ItemId.KeySafe);
            BuildSafe(new Vector3(9.6f, Y2, 0.36f), 0f);
            Note(Texts.Note3Title, Texts.Note3Body, new Vector3(12.25f, Y2 + 0.89f, 0.4f), 20f);

            // bathroom
            At("2 этаж, ванная: шкафчик на стене");
            Cabinet("wall_cabinet", new Vector3(10.6f, Y2 + 1.45f, 4.09f), 0f, "free_small", new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.6f, 0.3f),
                new Vector3(-0.15f, 0.03f, 0.2f), new Vector3(0.15f, 0.33f, 0.2f));

            // nursery (locked)
            Bed(new Vector3(4.3f, Y2, 3.86f), 180f, -1);
            Wardrobe(new Vector3(5.08f, Y2, 0.9f), 270f);
            At("2 этаж, детская: средний ящик комода", ItemId.KeyNursery, ItemId.Screwdriver);
            var nurseryDresser = Drawers("dresser", new Vector3(1.3f, Y2, 0.37f), 0f, "nursery", new Vector3(-0.47f, 0f, -0.24f), new Vector3(0.47f, 0.88f, 0.24f), 2);
            At("2 этаж, детская: на подушке", ItemId.KeyNursery, ItemId.Screwdriver);
            SpotWorld("nursery", new Vector3(4.3f, Y2 + 0.62f, 4.55f));
            At("2 этаж, детская: в колыбели", ItemId.KeyNursery, ItemId.Screwdriver);
            SpotWorld("nursery", new Vector3(1.35f, Y2 + 0.32f, 3.3f));
            noteB = Note(Texts.Note2Title, Texts.Note2Body, new Vector3(1.05f, Y2 + 0.89f, 0.42f), -15f);
            var box = SpawnCustom("Items", "music_box", propRoot, new Vector3(1.6f, Y2 + 0.88f, 0.38f), Quaternion.Euler(0f, 15f, 0f));
            if (box != null)
            {
                var loop = box.AddComponent<LoopEmitter>();
                loop.key = "music_box"; loop.volume = 0.22f; loop.minDistance = 0.8f; loop.maxDistance = 6f;
            }

            // study
            noteA = Note(Texts.Note1Title, Texts.Note1Body, new Vector3(2.35f, Y2 + 0.765f, 7.75f), 35f);
            At("2 этаж, кабинет: на столе");
            SpotWorld("free_big", new Vector3(2.9f, Y2 + 0.78f, 8.05f), 60f);
            Flare(new Vector3(2.55f, Y2 + 0.785f, 8.3f), 30f);
            At("2 этаж, кабинет: комод");
            Drawers("dresser", new Vector3(0.36f, Y2, 6.2f), 90f, "free_small", new Vector3(-0.47f, 0f, -0.24f), new Vector3(0.47f, 0.88f, 0.24f), 1, 2);

            // corridor
            At("2 этаж, коридор: тумбочка");
            Drawers("nightstand", new Vector3(7.95f, Y2, 0.32f), 0f, "free_small", new Vector3(-0.225f, 0f, -0.2f), new Vector3(0.225f, 0.58f, 0.2f), 1);
            // none right outside the start room: the first steps of a night should not wake the house
            Creak(new Vector3(7.5f, Y2, 6.4f)); Creak(new Vector3(7.0f, Y2, 3.1f));

            // ================= ground floor =================
            Wardrobe(new Vector3(2.75f, Y1, 0.42f), 0f);                      // living room
            At("1 этаж, гостиная: комод");
            Drawers("dresser", new Vector3(5.06f, Y1, 5.0f), 270f, "free_small", new Vector3(-0.47f, 0f, -0.24f), new Vector3(0.47f, 0.88f, 0.24f), 1, 2, 3);
            Creak(new Vector3(7.5f, Y1, 5.3f)); Creak(new Vector3(7.0f, Y1, 1.4f)); Creak(new Vector3(3.0f, Y1, 4.4f));

            // kitchen: base cabinets along the south wall, two wall cabinets
            float[] cab = { 9.1f, 10.0f, 12.3f, 13.2f };
            for (int i = 0; i < cab.Length; i++)
            {
                At(i == 0 ? "1 этаж, кухня: нижний шкафчик ближе к коридору" : "1 этаж, кухня: нижний шкафчик в дальнем конце");
                Cabinet("kitchen_cabinet", new Vector3(cab[i], Y1, 0.42f), 0f, i % 2 == 0 ? "free_small" : null,
                    new Vector3(-0.45f, 0f, -0.3f), new Vector3(0.45f, 0.9f, 0.3f), new Vector3(0.1f, 0.5f, 0.12f));
            }
            At("1 этаж, кухня: навесной шкафчик");
            Cabinet("wall_cabinet", new Vector3(9.3f, Y1 + 1.5f, 0.09f), 0f, "free_small", new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.6f, 0.3f),
                new Vector3(0.1f, 0.03f, 0.2f));
            Cabinet("wall_cabinet", new Vector3(13.2f, Y1 + 1.5f, 0.09f), 0f, null, new Vector3(-0.4f, 0f, 0f), new Vector3(0.4f, 0.6f, 0.3f));
            Flare(new Vector3(13.25f, Y1 + 1.83f, 0.3f), 80f);

            // pantry and workshop: places for the big tools
            At("1 этаж, кладовая за кухней: на полу, дальний конец");
            SpotWorld("free_big", new Vector3(13.2f, Y1 + 0.02f, 7.4f), 20f);
            At("1 этаж, кладовая за кухней: на полу, ближний к коридору конец");
            SpotWorld("free_big", new Vector3(9.3f, Y1 + 0.02f, 5.5f), 110f);
            At("1 этаж, мастерская: на полу в дальнем углу");
            SpotWorld("free_big", new Vector3(1.0f, Y1 + 0.02f, 10.3f), 75f);
            At("1 этаж, мастерская: на полу у шкафа");
            SpotWorld("free_big", new Vector3(4.6f, Y1 + 0.02f, 9.4f), 160f);
            Wardrobe(new Vector3(4.4f, Y1, 6.42f), 0f);                       // workshop locker
            Note(Texts.Note4Title, Texts.Note4Body, new Vector3(0.75f, Y1 + 0.72f, 8.2f), 100f, false);
            At("1 этаж, мастерская: на верстаке");
            SpotWorld("free_small", new Vector3(0.8f, Y1 + 0.72f, 8.9f), 40f);
            Flare(new Vector3(0.7f, Y1 + 0.73f, 7.7f), 10f);

            // ================= cellar =================
            BuildFuseBox(new Vector3(11f, YC + 0.95f, 4.59f), 0f);
            At("подвал, прачечная: за вентиляционной решёткой", ItemId.Screwdriver);
            BuildVent(new Vector3(13.92f, YC + 0.5f, 2.2f), 270f);
            At("подвал: заколоченный ящик в дальнем углу", ItemId.Crowbar);
            BuildCrate(new Vector3(1.1f, YC, 10.1f), 20f);
            Wardrobe(new Vector3(4.3f, YC, 10.58f), 180f);                     // storage cupboard
            At("подвал, прачечная: на полу");
            SpotWorld("free_big", new Vector3(12.8f, YC + 0.02f, 1.0f), 30f);
            At("подвал, котельная: на полу");
            SpotWorld("free_big", new Vector3(13.0f, YC + 0.02f, 9.0f), 80f);
            BuildMemorial(new Vector3(2.75f, YC, 0.38f), 0f);
            Creak(new Vector3(7.0f, YC, 6.0f));

            // ================= yard, shed, grotto =================
            BuildGate(new Vector3(7f, YGround, -18f));
            At("двор, колодец (справа, если выйти из дома): в ведре, покрутите ворот", ItemId.KeyFrontDoor);
            BuildWell(new Vector3(1.0f, YGround, -8.5f));
            At("двор, сарай (слева, если выйти из дома): на полу в дальнем углу", ItemId.KeyFrontDoor, ItemId.BoltCutters);
            SpotWorld("shed_big", new Vector3(19.6f, YGround + 0.08f, -11.2f), 40f);
            At("двор, сарай (слева, если выйти из дома): на полу у входа", ItemId.KeyFrontDoor, ItemId.BoltCutters);
            SpotWorld("shed_big", new Vector3(16.6f, YGround + 0.08f, -7.6f), 200f);
            At("двор, сарай (слева, если выйти из дома): на полке", ItemId.KeyFrontDoor, ItemId.BoltCutters);
            SpotWorld("outer", new Vector3(19.9f, YGround + 0.95f, -9.0f), 15f);
            At("двор, сарай (слева, если выйти из дома): на полу", ItemId.KeyFrontDoor, ItemId.BoltCutters);
            SpotWorld("outer", new Vector3(18.2f, YGround + 0.08f, -11.5f), 100f);
            Flare(new Vector3(19.9f, YGround + 0.96f, -8.3f), 50f);
            BuildBoat(new Vector3(5.45f, YWater - 0.16f, 24.6f));
            At("грот за подвалом: на ящике в конце причала", ItemId.KeyBoathouse, ItemId.BoltCutters);
            SpotWorld("outer", new Vector3(1.2f, YG + 0.5f, 28.6f), 30f);
            At("грот за подвалом: в углу причала", ItemId.KeyBoathouse, ItemId.BoltCutters);
            SpotWorld("outer", new Vector3(13.6f, YG + 0.04f, 17.6f), 120f);
            At("");

            // ---- items
            Item(ItemId.KeyNursery, "key_nursery", "free_small", new Vector3(0.2f, -0.16f, 0.38f), new Vector3(-70f, 10f, 10f), true, 0.1f);
            Item(ItemId.Screwdriver, "screwdriver", "free_small", new Vector3(0.22f, -0.2f, 0.42f), new Vector3(-20f, -10f, 0f), true, 0.3f);
            Item(ItemId.SparkPlug, "spark_plug", "free_small", new Vector3(0.2f, -0.16f, 0.38f), new Vector3(-60f, 0f, 0f), true, 0.15f);
            Item(ItemId.Crowbar, "crowbar", "free_big", new Vector3(0.28f, -0.3f, 0.5f), new Vector3(-35f, -8f, 0f), true, 2.2f);
            Item(ItemId.FlareGun, "flare_gun", "free_big", new Vector3(0.24f, -0.2f, 0.46f), new Vector3(0f, 0f, 0f), true, 0.9f);
            Item(ItemId.KeySafe, "key_safe", "nursery", new Vector3(0.2f, -0.16f, 0.36f), new Vector3(-70f, 10f, 10f), true, 0.1f);
            Item(ItemId.KeyFrontDoor, "key_front_door", "locked", new Vector3(0.2f, -0.16f, 0.38f), new Vector3(-70f, 10f, 10f), true, 0.15f);
            Item(ItemId.Fuse, "fuse", "locked", new Vector3(0.2f, -0.16f, 0.38f), new Vector3(-50f, 20f, 0f), false, 0.15f);
            Item(ItemId.KeyBoathouse, "key_boathouse", "locked", new Vector3(0.2f, -0.17f, 0.4f), new Vector3(-70f, 10f, 10f), true, 0.2f);
            Item(ItemId.BoltCutters, "bolt_cutters", "crate", new Vector3(0.26f, -0.3f, 0.5f), new Vector3(-35f, -8f, 0f), true, 2.4f);
            Item(ItemId.FuelCan, "fuel_can", "shed_big", new Vector3(0.3f, -0.42f, 0.55f), new Vector3(0f, -100f, 0f), true, 4f);
            Item(ItemId.KeyPadlock, "key_padlock", "outer", new Vector3(0.2f, -0.16f, 0.36f), new Vector3(-70f, 10f, 10f), true, 0.1f);
            Item(ItemId.StarterCord, "starter_cord", "outer", new Vector3(0.22f, -0.2f, 0.42f), new Vector3(-60f, 0f, 0f), false, 0.3f);
            Item(ItemId.Locket, "locket", "outer", new Vector3(0.2f, -0.15f, 0.36f), new Vector3(-70f, 0f, 0f), true, 0.1f);

            // ---- optional extra locks
            ExtraLockOn("nursery", new Vector3(0.38f, 1.12f, -0.04f), ItemId.Screwdriver, Texts.NurseryHasp, Texts.Unscrew, "screw", false);
            ExtraLockOn("shed", new Vector3(-0.45f, 1.0f, -0.07f), ItemId.BoltCutters, Texts.ShedChain, Texts.CutChain, "chain_cut", true);
            ExtraLockOn("grotto", new Vector3(-0.45f, 1.0f, -0.07f), ItemId.BoltCutters, Texts.GateChain, Texts.CutChain, "chain_cut", true);
        }

        static void LockDoor(string id, ItemId key)
        {
            if (!doors.TryGetValue(id, out var d)) return;
            d.locked = true;
            d.requiredKey = key;
        }

        static void Creak(Vector3 position)
        {
            var go = new GameObject("CreakyBoard");
            go.transform.SetParent(playRoot, false);
            go.transform.position = position + Vector3.up * 0.3f;
            go.layer = 2; // Ignore Raycast
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.6f, 0.6f, 0.6f);
            go.AddComponent<CreakyBoard>();
            // Three pale, loose boards mark the spot exactly, so an attentive player can step around it.
            for (int i = -1; i <= 1; i++)
                decor.Box(position + new Vector3(-0.3f, 0f, i * 0.2f - 0.08f), position + new Vector3(0.3f, 0.014f, i * 0.2f + 0.08f), mWeathered);
        }

        static void ExtraLockOn(string doorId, Vector3 localOnHinge, ItemId tool, string label, string prompt, string sfx, bool chain)
        {
            if (!doors.TryGetValue(doorId, out var door)) return;
            var holder = new GameObject("ExtraLock_" + doorId);
            holder.transform.SetParent(playRoot, false);
            holder.transform.SetPositionAndRotation(door.transform.TransformPoint(localOnHinge), door.transform.rotation);
            GameObject visual;
            if (chain)
            {
                visual = SpawnCustom("Items", "chain", holder.transform, holder.transform.position, holder.transform.rotation * Quaternion.Euler(0f, 0f, 12f));
                if (visual != null) visual.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.transform.SetParent(holder.transform, false);
                visual.transform.localScale = new Vector3(0.22f, 0.07f, 0.012f);
                visual.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Lib("M_SteelDark");
            }
            var col = holder.AddComponent<BoxCollider>();
            col.size = chain ? new Vector3(1.0f, 0.3f, 0.12f) : new Vector3(0.26f, 0.12f, 0.08f);
            var slot = Slot(holder, tool, false, label, prompt, sfx, 7f);
            if (visual != null) slot.dropOnUse = new[] { Loose(visual) };
            slot.dropImpulse = new Vector3(0f, 0.3f, -0.8f);
            var extra = holder.AddComponent<ExtraLock>();
            extra.slot = slot;
            extra.door = door;
            Layers.SetLayerRecursive(holder, Layers.Interact);
            extraLocks.Add(extra);
        }

        static void BuildSafe(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Props", "safe", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return;
            Shell(go, new Vector3(-0.25f, 0f, -0.25f), new Vector3(0.25f, 0.65f, 0.25f), true, false, 0.04f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            var door = PartDoor(Geo.FindDeep(go.transform, "Door"), 1, -1f, 110f, true);
            if (door != null)
            {
                door.locked = true;
                door.requiredKey = ItemId.KeySafe;
                door.lockedMessage = $"{Texts.SafeLocked}. {Texts.ItemNeed(ItemId.KeySafe)}";
                door.openSfx = "safe_open";
                door.closeSfx = "safe_open";
                door.noise = 6f;
                door.speed = 1.6f;
            }
            Spot("locked", go.transform, new Vector3(0f, 0.36f, 0.08f), 30f);
            Spot("locked", go.transform, new Vector3(0f, 0.085f, 0.08f), 200f);
        }

        static void BuildFuseBox(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Props", "fuse_box", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return;
            Shell(go, new Vector3(-0.23f, 0f, 0f), new Vector3(0.23f, 0.62f, 0.16f), true, false, 0.02f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            PartDoor(Geo.FindDeep(go.transform, "Door"), 1, -1f, 115f, true);

            var slotGo = Trigger("FuseSlot", go.transform, Geo.B2U(0.045f, -0.061f, 0.44f), 0.06f, Layers.Interact);
            var slot = Slot(slotGo, ItemId.Fuse, true, "Пустое гнездо", Texts.InsertFuse, "fuse_insert", 4f);
            var fuse = SpawnCustom("Items", "fuse", slotGo.transform, slotGo.transform.position, go.transform.rotation * Quaternion.Euler(90f, 0f, 0f));
            if (fuse != null)
            {
                fuse.SetActive(false);
                slot.showOnUse = new[] { fuse };
            }

            var lever = Geo.FindDeep(go.transform, "Lever");
            if (lever != null)
            {
                var col = FitBox(lever.gameObject, 0.08f);
                col.size += new Vector3(0.04f, 0.04f, 0.04f);
                var sw = lever.gameObject.AddComponent<PowerSwitch>();
                sw.fuseSlot = slot;
                sw.lever = lever;
                sw.onEuler = new Vector3(140f, 0f, 0f);
                Layers.SetLayerRecursive(lever.gameObject, Layers.Interact);
            }
            var hum = go.AddComponent<LoopEmitter>();
            hum.key = "electric_hum"; hum.volume = 0.35f; hum.minDistance = 0.8f; hum.maxDistance = 7f; hum.playOnStart = false;
            poweredLoops.Add(hum);
        }

        static void BuildVent(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Props", "vent", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return;
            // The duct sits outside the cellar wall, over nothing: give it a floor and sides.
            Shell(go, new Vector3(-0.27f, -0.2f, -0.31f), new Vector3(0.27f, 0.2f, -0.01f), true, false, 0.03f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            var grate = Geo.FindDeep(go.transform, "Grate");
            if (grate != null)
            {
                var col = FitBox(grate.gameObject, 0.03f);
                col.size = new Vector3(col.size.x, col.size.y, Mathf.Max(col.size.z, 0.05f));
                var slot = Slot(grate.gameObject, ItemId.Screwdriver, false, "Вентиляционная решётка", Texts.Unscrew, "screw", 5f);
                slot.dropOnUse = new[] { Loose(grate.gameObject) };
                slot.dropImpulse = new Vector3(0f, 0.2f, 1.0f);
                slot.disableColliderOnUse = false;
                Layers.SetLayerRecursive(grate.gameObject, Layers.Interact);
            }
            Spot("locked", go.transform, Geo.B2U(-0.13f, 0.14f, -0.19f), 40f);
            Spot("locked", go.transform, Geo.B2U(0.13f, 0.16f, -0.19f), 130f);
        }

        static void BuildCrate(Vector3 position, float yaw)
        {
            var go = SpawnCustom("Props", "crate_nailed", propRoot, position, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return;
            Shell(go, new Vector3(-0.36f, 0f, -0.25f), new Vector3(0.36f, 0.42f, 0.25f), false, true, 0.03f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            var lid = Geo.FindDeep(go.transform, "Lid");
            if (lid != null)
            {
                FitBox(lid.gameObject, 0.03f);
                var slot = Slot(lid.gameObject, ItemId.Crowbar, false, "Заколоченный ящик", Texts.PryLid, "wood_pry", 9f);
                slot.dropOnUse = new[] { Loose(lid.gameObject) };
                slot.dropImpulse = new Vector3(0.4f, 1.6f, -0.8f);
                slot.disableColliderOnUse = false;
                Layers.SetLayerRecursive(lid.gameObject, Layers.Interact);
            }
            Spot("crate", go.transform, new Vector3(0f, 0.06f, 0f), 80f);
            Spot("locked", go.transform, new Vector3(0.2f, 0.06f, 0.1f), 10f);
        }

        static void BuildMemorial(Vector3 position, float yaw)
        {
            var go = SpawnProp("memorial", position, yaw, true, true);
            if (go == null) return;
            var slotGo = Trigger("LocketSlot", go.transform, new Vector3(0f, 0.66f, 0.36f), 0.15f, Layers.Interact);
            locketSlot = Slot(slotGo, ItemId.Locket, true, "Крест Марьи", Texts.PlaceLocket, "pickup", 0f);
            var locket = SpawnCustom("Items", "locket", slotGo.transform, go.transform.TransformPoint(Geo.B2U(0f, -0.05f, 0.62f)), go.transform.rotation * Quaternion.Euler(-90f, 0f, 0f));
            if (locket != null)
            {
                locket.SetActive(false);
                locketSlot.showOnUse = new[] { locket };
            }
        }

        static void BuildGate(Vector3 position)
        {
            var go = SpawnCustom("Props", "gate", propRoot, position, Quaternion.identity);
            if (go == null) return;
            var body = go.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1.2f, 0f);
            body.size = new Vector3(3.55f, 2.4f, 0.12f);
            Layers.SetLayerRecursive(go, Layers.Environment);
            gateCtl = go.AddComponent<GateController>();
            gateCtl.leafL = Geo.FindDeep(go.transform, "LeafL");
            gateCtl.leafR = Geo.FindDeep(go.transform, "LeafR");
            gateCtl.extra = new UseSlot[0];
            gateCtl.range = 2.6f;

            // 1. boards nailed across the bar: crowbar
            var bar = Geo.FindDeep(go.transform, "Bar");
            var boardsGo = new GameObject("Lock_Boards");
            boardsGo.transform.SetParent(go.transform, false);
            boardsGo.transform.localPosition = new Vector3(0f, 1.1f, 0.13f);
            var bc = boardsGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.4f, 0.5f, 0.1f);
            var boards = Slot(boardsGo, ItemId.Crowbar, false, Texts.GateBoards, Texts.PryBoards, "wood_pry", 11f);
            var drops = new List<Rigidbody>();
            for (int i = 0; i < 2; i++)
            {
                var plank = SpawnCustom("Items", "plank", boardsGo.transform, boardsGo.transform.position + new Vector3((i - 0.5f) * 0.9f, 0f, 0.03f),
                    Quaternion.Euler(0f, 0f, i == 0 ? 24f : -19f));
                if (plank != null) drops.Add(Loose(plank));
            }
            if (bar != null) drops.Add(Loose(bar.gameObject));
            boards.dropOnUse = drops.ToArray();
            boards.dropImpulse = new Vector3(0f, 0.5f, 1.4f);
            Layers.SetLayerRecursive(boardsGo, Layers.Interact);

            // 2. chain: bolt cutters
            var chainGo = new GameObject("Lock_Chain");
            chainGo.transform.SetParent(go.transform, false);
            chainGo.transform.localPosition = new Vector3(0f, 0.72f, 0.1f);
            chainGo.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.2f, 0.1f);
            var chain = Slot(chainGo, ItemId.BoltCutters, false, Texts.GateChain, Texts.CutChain, "chain_cut", 9f);
            var chainVis = SpawnCustom("Items", "chain", chainGo.transform, chainGo.transform.position, Quaternion.Euler(0f, 0f, -6f));
            if (chainVis != null)
            {
                chainVis.transform.localScale = Vector3.one * 1.3f;
                chain.dropOnUse = new[] { Loose(chainVis) };
            }
            chain.dropImpulse = new Vector3(0f, 0.2f, 0.8f);
            Layers.SetLayerRecursive(chainGo, Layers.Interact);

            // 3. padlock: rusty key
            var padGo = new GameObject("Lock_Padlock");
            padGo.transform.SetParent(go.transform, false);
            padGo.transform.localPosition = new Vector3(-0.03f, 1.45f, 0.11f);
            padGo.AddComponent<BoxCollider>().size = new Vector3(0.16f, 0.22f, 0.1f);
            var pad = Slot(padGo, ItemId.KeyPadlock, true, Texts.GatePadlock, Texts.UnlockPadlock, "padlock_open", 5f);
            var padVis = SpawnCustom("Items", "padlock", padGo.transform, padGo.transform.position, Quaternion.identity);
            if (padVis != null)
            {
                padVis.transform.localScale = Vector3.one * 1.5f;
                pad.dropOnUse = new[] { Loose(padVis) };
            }
            pad.dropImpulse = new Vector3(0f, 0.1f, 0.6f);
            Layers.SetLayerRecursive(padGo, Layers.Interact);

            // 4. combination lock: four brass wheels
            var codeGo = new GameObject("Lock_Code");
            codeGo.transform.SetParent(go.transform, false);
            codeGo.transform.localPosition = new Vector3(0f, 1.78f, 0.1f);
            codeGo.AddComponent<BoxCollider>().size = new Vector3(0.26f, 0.14f, 0.1f);
            var vis = new GameObject("Visual");
            vis.transform.SetParent(codeGo.transform, false);
            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(housing.GetComponent<Collider>());
            housing.transform.SetParent(vis.transform, false);
            housing.transform.localScale = new Vector3(0.24f, 0.11f, 0.06f);
            housing.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Lib("M_SteelDark");
            for (int i = 0; i < 4; i++)
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(wheel.GetComponent<Collider>());
                wheel.transform.SetParent(vis.transform, false);
                wheel.transform.localPosition = new Vector3(-0.075f + i * 0.05f, 0f, 0.022f);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.075f, 0.018f, 0.075f);
                wheel.GetComponent<Renderer>().sharedMaterial = ArtLibrary.Lib("M_Brass");
            }
            gateCode = codeGo.AddComponent<CodeLock>();
            gateCode.hideOnSolved = new GameObject[0];
            gateCode.dropOnSolved = new[] { Loose(vis) };
            Layers.SetLayerRecursive(codeGo, Layers.Interact);

            gateCtl.boards = boards;
            gateCtl.chain = chain;
            gateCtl.padlock = pad;
            gateCtl.code = gateCode;
        }

        static void BuildWell(Vector3 position)
        {
            var go = SpawnCustom("Props", "well", propRoot, position, Quaternion.identity);
            if (go == null) return;
            Layers.SetLayerRecursive(go, Layers.Environment);
            // square ring of colliders: the middle stays open so the bucket can be reached
            foreach (var (c, s) in new[]
                     {
                         (new Vector3(0f, 0.42f, 0.66f), new Vector3(1.6f, 0.86f, 0.3f)),
                         (new Vector3(0f, 0.42f, -0.66f), new Vector3(1.6f, 0.86f, 0.3f)),
                         (new Vector3(0.66f, 0.42f, 0f), new Vector3(0.3f, 0.86f, 1.0f)),
                         (new Vector3(-0.66f, 0.42f, 0f), new Vector3(0.3f, 0.86f, 1.0f))
                     })
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = c;
                col.size = s;
            }
            var bucket = Geo.FindDeep(go.transform, "Bucket");
            var roller = Geo.FindDeep(go.transform, "Roller");
            var crank = Trigger("Crank", go.transform, Geo.B2U(1.13f, 0f, 1.1f), 0.22f, Layers.Interact);
            var well = crank.AddComponent<WellController>();
            well.roller = roller;
            well.bucket = bucket;
            well.raise = 1.5f;
            well.range = 2.6f;
            if (bucket != null)
            {
                Spot("outer", bucket, new Vector3(0f, -0.4f, 0f), 0f);
                bucket.localPosition += Vector3.down * 1.5f;
            }
        }

        static void BuildBoat(Vector3 position)
        {
            var go = SpawnCustom("Props", "motorboat", propRoot, position, Quaternion.identity);
            if (go == null) return;
            boatRoot = go.transform;
            Layers.SetLayerRecursive(go, Layers.Decor);
            var outboard = Geo.FindDeep(go.transform, "Outboard");
            Transform host = outboard != null ? outboard : go.transform;

            var startGo = new GameObject("StartMotor");
            startGo.transform.SetParent(go.transform, false);
            startGo.transform.localPosition = Geo.B2U(0f, 1.6f, 0.7f);
            startGo.layer = Layers.Interact;
            startGo.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.3f, 0.45f);
            var boat = startGo.AddComponent<BoatController>();
            boat.range = 2.9f;

            var plugGo = Trigger("Slot_Plug", go.transform, Geo.B2U(-0.2f, 2.03f, 0.68f), 0.1f, Layers.Interact);
            var plug = Slot(plugGo, ItemId.SparkPlug, true, "Гнездо свечи", Texts.InstallPlug, "screw", 4f);
            plug.range = 2.9f;
            var plugVis = SpawnCustom("Items", "spark_plug", plugGo.transform, go.transform.TransformPoint(Geo.B2U(-0.15f, 2.03f, 0.68f)), Quaternion.Euler(0f, 0f, 90f));
            if (plugVis != null) { plugVis.SetActive(false); plug.showOnUse = new[] { plugVis }; }

            var fuelGo = Trigger("Slot_Fuel", go.transform, Geo.B2U(0.1f, 2.14f, 0.9f), 0.1f, Layers.Interact);
            var fuel = Slot(fuelGo, ItemId.FuelCan, true, "Бак мотора", Texts.PourFuel, "fuel_pour", 4f);
            fuel.range = 2.9f;

            var cordGo = Trigger("Slot_Cord", go.transform, Geo.B2U(-0.02f, 1.86f, 0.9f), 0.1f, Layers.Interact);
            var cord = Slot(cordGo, ItemId.StarterCord, true, "Маховик стартера", Texts.AttachCord, "pickup", 2f);
            cord.range = 2.9f;
            var cordVis = SpawnCustom("Items", "starter_cord", cordGo.transform, go.transform.TransformPoint(Geo.B2U(0f, 1.8f, 0.86f)), Quaternion.Euler(0f, 0f, 0f));
            if (cordVis != null) { cordVis.transform.localScale = Vector3.one * 0.8f; cordVis.SetActive(false); cord.showOnUse = new[] { cordVis }; }

            boat.plug = plug; boat.fuel = fuel; boat.cord = cord;

            // sea gate and its winch
            var grille = SpawnCustom("Props", "sea_gate", propRoot, new Vector3(9f, YWater - 0.75f, 31.2f), Quaternion.identity);
            if (grille != null)
            {
                var gc = grille.AddComponent<BoxCollider>();
                gc.center = new Vector3(0f, 1.45f, 0f);
                gc.size = new Vector3(3.5f, 2.9f, 0.1f);
                Layers.SetLayerRecursive(grille, Layers.Decor);
            }
            var winch = SpawnCustom("Props", "boathouse_winch", propRoot, new Vector3(3.4f, YG + 1.3f, 30.98f), Quaternion.Euler(0f, 180f, 0f));
            if (winch != null && grille != null)
            {
                Layers.SetLayerRecursive(winch, Layers.Decor);
                var button = Geo.FindDeep(winch.transform, "Button");
                var btnGo = Trigger("WinchButton", winch.transform, Geo.B2U(0.48f, -0.1f, 0.03f), 0.12f, Layers.Interact);
                var sea = btnGo.AddComponent<SeaGate>();
                sea.grille = grille.transform;
                sea.button = button;
                sea.lift = 2.9f;
                boat.gate = sea;
            }
        }
    }
}
