using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace Villagers
{
    /// <summary>
    /// The home dishes and beers (HomeMenu) as items of the game: each a copy of a game item, in its own colours, with its
    /// recipe. Skewers are cut by hand and roasted at a cooking station. Porridge and pottage come from the cauldron, bread from
    /// the oven by way of a dough, beer from a base made at the mead ketill. The rye itself is RyeCrop's.
    /// </summary>
    internal static class HomeFoods
    {
        private const string Cook = "piece_cauldron", Ketill = "piece_MeadCauldron", Oven = "piece_oven";
        private const float RoastSeconds = 25f, BakeSeconds = 50f; // as the game's own small pieces of meat, and its bread
        private const float BeerSeconds = 30f, BeerStamina = 1.25f; // a Tasty mead doubles it for 10 seconds
        private static readonly Color s_plain = Color.white;
        private static Mesh s_foam;
        private static SE_Stats s_cheer;

        /// <summary>False on a server without a screen: there's nothing to draw with, nor anyone to see it.</summary>
        private static bool Draws => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static void Register()
        {
            Try("rye", RyeCrop.Register);
            foreach (HomeDish d in HomeMenu.Dishes) Try(d.Name, () => AddDish(d));
            foreach (HomeBeer b in HomeMenu.Beers) Try(b.Name, () => AddBeer(b));
        }

        private static void Try(string name, System.Action make)
        {
            try { make(); }
            catch (System.Exception e) { Plugin.Log.LogError($"Could not create {name}: {e}"); }
        }

        // ---------- the items ----------

        private static void AddDish(HomeDish d)
        {
            GameObject go = Copy(d.Prefab, d.Look.Model, d.Look);
            if (go == null) return;
            ItemDrop.ItemData.SharedData sh = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            sh.m_itemType = ItemDrop.ItemData.ItemType.Consumable;
            sh.m_food = d.Good;
            sh.m_foodStamina = d.Good;
            sh.m_foodEitr = 0f;
            sh.m_foodBurnTime = HomeMenu.DishSeconds;
            sh.m_foodRegen = HomeMenu.DishRegen;
            sh.m_consumeStatusEffect = null;
            sh.m_isDrink = false;
            bool twice = d.RawLook != null;
            Add(go, d.Name, d.Text, d.Makes, 20, 0.5f, d.Look, twice ? null : Cook, twice ? null : d.Needs, d.CauldronLevel);
            if (!twice) return;

            GameObject raw = Copy(d.RawPrefab, d.RawLook.Model, d.RawLook);
            if (raw == null) return;
            foreach (ParticleSystem p in raw.GetComponentsInChildren<ParticleSystem>(true))
                if (p != null && p.name.StartsWith("fx_FoodSteam")) Object.DestroyImmediate(p.gameObject); // raw food doesn't steam
            ItemDrop.ItemData.SharedData rs = raw.GetComponent<ItemDrop>().m_itemData.m_shared;
            rs.m_itemType = ItemDrop.ItemData.ItemType.Material;
            rs.m_food = rs.m_foodStamina = rs.m_foodEitr = rs.m_foodBurnTime = rs.m_foodRegen = 0f;
            rs.m_consumeStatusEffect = null;
            Add(raw, d.RawName, d.RawText, d.Makes, 20, 0.5f, d.RawLook, d.ByHand ? "" : Cook, d.Needs, d.CauldronLevel);
            foreach (string station in d.ByHand ? new[] { "piece_cookingstation", "piece_cookingstation_iron" } : new[] { Oven })
                ItemManager.Instance.AddItemConversion(new CustomItemConversion(new CookingConversionConfig
                {
                    Station = station, FromItem = d.RawPrefab, ToItem = d.Prefab, CookTime = d.ByHand ? RoastSeconds : BakeSeconds
                }));
        }

        private static void AddBeer(HomeBeer b)
        {
            GameObject go = Copy(b.Prefab, EatRules.Tasty, b.Look); // drunk as a mead is, from a tankard
            if (go == null) return;
            ItemDrop.ItemData.SharedData sh = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            bool first = s_cheer == null;
            if (first) s_cheer = Cheer();
            sh.m_consumeStatusEffect = s_cheer;
            Add(go, b.Name, b.Text, HomeMenu.BeerBatch, 20, 0.5f, b.Look, null, null);
            if (first)
            {
                if (sh.m_icons != null && sh.m_icons.Length > 0) s_cheer.m_icon = sh.m_icons[0];
                ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(s_cheer, false));
            }

            GameObject from = Copy(b.BasePrefab, b.BaseLook.Model, b.BaseLook);
            if (from == null) return;
            ItemDrop.ItemData.SharedData bs = from.GetComponent<ItemDrop>().m_itemData.m_shared;
            bs.m_consumeStatusEffect = null;
            Add(from, b.BaseName, "Needs to ferment.", 1, bs.m_maxStackSize, bs.m_weight, b.BaseLook, Ketill, b.Needs);
            ItemManager.Instance.AddItemConversion(new CustomItemConversion(new FermenterConversionConfig { FromItem = b.BasePrefab, ToItem = b.Prefab, ProducedItems = HomeMenu.BeerBatch }));
        }

        /// <summary>What a beer does, one for all of them: a second beer doesn't add to the first.</summary>
        private static SE_Stats Cheer()
        {
            var se = ScriptableObject.CreateInstance<SE_Stats>();
            se.name = "vlg_se_beer";
            se.m_name = "Beer";
            se.m_tooltip = "Stamina comes back a little faster.";
            se.m_ttl = BeerSeconds;
            se.m_staminaRegenMultiplier = BeerStamina;
            return se;
        }

        /// <summary>Hands the item to the game. Station null: no recipe; "": made by hand.</summary>
        internal static void Add(GameObject go, string name, string text, int makes, int stack, float weight, FoodLook look, string station, Ingredient[] needs, int level = 1)
        {
            ItemDrop.ItemData.SharedData sh = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            sh.m_maxQuality = 1;
            sh.m_value = 0;
            sh.m_teleportable = true;
            sh.m_name = name;
            sh.m_description = text;
            sh.m_maxStackSize = stack;
            sh.m_weight = weight;
            Sprite icon = Draws ? Picture(go, look.Drink >= 0 ? 32f : 30f, look.Drink >= 0 ? 225f : 210f) : null;
            if (icon != null) sh.m_icons = new[] { icon };
            if (station == null) { ItemManager.Instance.AddItem(new CustomItem(go, true)); return; }
            var config = new ItemConfig { Name = name, Description = text, Amount = makes, StackSize = stack, Weight = weight, MinStationLevel = level };
            if (icon != null) config.Icon = icon;
            if (station.Length > 0) config.CraftingStation = station;
            config.Requirements = new RequirementConfig[needs.Length];
            for (int i = 0; i < needs.Length; i++) config.Requirements[i] = new RequirementConfig(needs[i].Item, needs[i].Amount);
            ItemManager.Instance.AddItem(new CustomItem(go, true, config));
        }

        // ---------- how they look ----------

        /// <summary>Drawn from a little above, without the steam and sparkles of an item on the ground.</summary>
        private static Sprite Picture(GameObject go, float above, float turned) =>
            RenderManager.Instance.Render(new RenderManager.RenderRequest(go)
            {
                Rotation = Quaternion.Euler(above, 0f, 0f) * Quaternion.Euler(0f, turned, 0f), Width = 128, Height = 128, ParticleSimulationTime = -1f
            });

        internal static GameObject Copy(string prefab, string of, FoodLook look)
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefab, of);
            if (go == null) { VLog.Once(prefab, $"Couldn't make {prefab}: the game's {of} wasn't found"); return null; }
            if (look.Drink >= 0) IntoTankard(go, look);
            else if (Draws) Repaint(go, look, prefab);
            if (Draws && look.On.Length > 0) LayOn(go, look, prefab);
            return go;
        }

        /// <summary>Puts the toppings on: the meshes of other game items, in their own materials. They belong to the dish's own mesh, so they go wherever it's shown.</summary>
        private static void LayOn(GameObject go, FoodLook look, string name)
        {
            MeshRenderer dish = null;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (dish == null && r.enabled && ItemLook.Shown(r.transform, go.transform)) dish = r;
            if (dish == null) { VLog.Once(name + "_on", $"Nothing to lay anything on in {name}"); return; }
            Transform root = go.transform;
            foreach (Topping t in look.On)
            {
                GameObject from = PrefabManager.Instance.GetPrefab(t.Item); // the item itself, not a model of the same name
                ItemLook what = from != null ? ItemLook.Read(from, t.One) : null;
                if (what == null) { VLog.Once(name + t.Item, $"Couldn't lay {t.Item} on {name}: its model wasn't found"); continue; }
                float size = t.Size / Mathf.Max(0.01f, Mathf.Max(what.Size.x, Mathf.Max(what.Size.y, what.Size.z)));
                Quaternion turn = Quaternion.Euler(t.Pitch, t.Yaw, t.Roll);
                var on = new GameObject("topping") { layer = dish.gameObject.layer };
                on.transform.SetPositionAndRotation(root.TransformPoint(new Vector3(t.X, t.Y, t.Z) - turn * ((what.Foot + Vector3.up * (what.Size.y / 2f)) * size)), root.rotation * turn);
                on.transform.localScale = Vector3.one * size;
                what.Build(on.transform);
                foreach (Transform part in on.transform) part.gameObject.layer = on.layer;
                on.transform.SetParent(dish.transform, true);
            }
            // out of sight at the same distance as the dish
            Renderer[] laid = dish.GetComponentsInChildren<Renderer>(true).Where(r => r != dish && r.transform.parent.name == "topping").ToArray();
            foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    if (lods[i].renderers.Contains(dish)) lods[i].renderers = lods[i].renderers.Concat(laid).ToArray();
                g.SetLODs(lods);
            }
        }

        /// <summary>The model's own picture in our colours, on each part that shows it. Each material keeps its own tint: a crop's healthy and unhealthy plants share a picture.</summary>
        private static void Repaint(GameObject go, FoodLook look, string name)
        {
            Texture main = null;
            Texture2D picture = null;
            var painted = new Dictionary<Material, Material>();
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_MainTex") || mats[i].mainTexture == null) continue;
                    if (main == null) { main = mats[i].mainTexture; picture = Picture(main, look, name); }
                    if (mats[i].mainTexture != main) continue;
                    if (!painted.TryGetValue(mats[i], out Material ours)) painted[mats[i]] = ours = new Material(mats[i]) { name = name, mainTexture = picture };
                    mats[i] = ours;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Material Painted(Material from, FoodLook look, string name) => new Material(from) { name = name, mainTexture = Picture(from.mainTexture, look, name) };

        private static Texture2D Picture(Texture src, FoodLook look, string name)
        {
            int w = src.width, h = src.height;
            // drawn onto a canvas first: the game's pictures can't be read as they are
            RenderTexture canvas = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, src.mipmapCount > 1) { name = name, filterMode = src.filterMode, wrapMode = src.wrapMode };
            try
            {
                Graphics.Blit(src, canvas);
                RenderTexture.active = canvas;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(canvas);
            }
            Color32[] px = tex.GetPixels32();
            var raw = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { raw[i * 4] = px[i].r; raw[i * 4 + 1] = px[i].g; raw[i * 4 + 2] = px[i].b; raw[i * 4 + 3] = px[i].a; }
            PaintRules.Paint(raw, w, h, look.Dabs);
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2], raw[i * 4 + 3]);
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>The game's tankard in place of the mead's pouch, full and with foam on top, on the ground as in the hand.</summary>
        private static void IntoTankard(GameObject go, FoodLook look)
        {
            GameObject from = PrefabManager.Cache.GetPrefab<GameObject>(look.Model);
            MeshFilter mug = null;
            if (from != null)
                foreach (MeshFilter f in from.GetComponentsInChildren<MeshFilter>(true))
                    if (mug == null && f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null) mug = f;
            if (mug == null) { VLog.Once("tankard", "The game's tankard wasn't found: beers look like meads"); return; }
            Quaternion turn = Quaternion.identity; // as it stands in its own item
            for (Transform t = mug.transform; t != null && t != from.transform; t = t.parent) turn = t.localRotation * turn;
            float size = mug.transform.localScale.x;

            Material[] own = mug.GetComponent<MeshRenderer>().sharedMaterials, mats = own;
            Material foam = null;
            if (Draws && own.Length > 1)
            {
                Material wood = Painted(own[0], look, go.name), beer = new Material(own[1]) { name = go.name + "_beer", color = Of(look.Drink) };
                foam = new Material(own[1]) { name = go.name + "_foam", color = Of(look.Foam) };
                mats = new[] { wood, beer };
            }
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer r = f.GetComponent<MeshRenderer>();
                if (r == null) continue;
                f.sharedMesh = mug.sharedMesh;
                r.sharedMaterials = mats;
                f.transform.localRotation = f.transform.localRotation * turn;
                f.transform.localScale = Vector3.one * size;
                if (foam != null)
                {
                    var top = new GameObject("foam") { layer = f.gameObject.layer };
                    top.transform.SetParent(f.transform, false);
                    top.AddComponent<MeshFilter>().sharedMesh = Foam();
                    top.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats[1], foam };
                }
                Collider hit = f.GetComponent<Collider>();
                if (hit == null) continue;
                Object.DestroyImmediate(hit); // the pouch's
                Bounds b = mug.sharedMesh.bounds;
                BoxCollider box = f.gameObject.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = b.size;
            }
            // the pouch's near and far models are gone: one for every distance
            foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
        }

        /// <summary>The tankard's plain material in a colour of our own. Null when the game's tankard isn't there.</summary>
        internal static Material PlainMaterial(string name, Color color)
        {
            GameObject from = PrefabManager.Cache.GetPrefab<GameObject>("Tankard");
            if (from == null) return null;
            foreach (MeshRenderer r in from.GetComponentsInChildren<MeshRenderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.HasProperty("_Color") && (!m.HasProperty("_MainTex") || m.mainTexture == null)) return new Material(m) { name = name, color = color };
            return null;
        }

        private static Mesh Foam()
        {
            if (s_foam != null) return s_foam;
            var shape = new FoamShape();
            int n = shape.Points.Count / 3;
            var verts = new List<Vector3>(n);
            var normals = new List<Vector3>(n);
            var beer = new List<int>();
            var foam = new List<int>();
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(shape.Points[i * 3], shape.Points[i * 3 + 1], shape.Points[i * 3 + 2]));
                normals.Add(new Vector3(shape.Normals[i * 3], shape.Normals[i * 3 + 1], shape.Normals[i * 3 + 2]));
                (i < shape.BeerCount ? beer : foam).Add(i);
            }
            s_foam = new Mesh { name = "vlg_foam", subMeshCount = 2 };
            s_foam.SetVertices(verts);
            s_foam.SetNormals(normals);
            s_foam.SetTriangles(beer, 0);
            s_foam.SetTriangles(foam, 1);
            s_foam.RecalculateBounds();
            return s_foam;
        }

        private static Color Of(int rgb) => rgb < 0 ? s_plain : new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // ---------- what villagers ask about a food ----------

        public static bool IsDish(ItemDrop.ItemData it) => it != null && HomeMenu.IsDish(ItemUtil.PrefabName(it));

        /// <summary>A home dish, a proper meal (made or cooked by someone), or raw.</summary>
        public static MealKind KindOf(string prefab)
        {
            if (HomeMenu.IsDish(prefab)) return MealKind.Home;
            if (prefab != null && prefab.StartsWith("Feast", System.StringComparison.Ordinal)) return MealKind.Proper;
            StockItem i = StockItems.Of(prefab);
            return i != null && i.CanCraft ? MealKind.Proper : MealKind.Raw;
        }

        // ---------- cut by hand ----------

        private static ObjectDB s_db;
        private static int s_count = -1;
        private static readonly Dictionary<string, Recipe> s_byHand = new Dictionary<string, Recipe>();

        /// <summary>The recipe for raw skewers, which takes no crafting station. Null for anything else.</summary>
        public static Recipe HandRecipe(string prefab)
        {
            ObjectDB db = ObjectDB.instance;
            if (db == null || prefab == null) return null;
            if (!ReferenceEquals(db, s_db) || s_count != db.m_recipes.Count)
            {
                s_db = db;
                s_count = db.m_recipes.Count;
                s_byHand.Clear();
                foreach (Recipe r in db.m_recipes)
                {
                    if (!r || !r.m_enabled || !r.m_item || r.m_craftingStation) continue;
                    foreach (HomeDish d in HomeMenu.Dishes)
                        if (d.ByHand && r.m_item.gameObject.name == d.RawPrefab) s_byHand[d.RawPrefab] = r;
                }
            }
            return s_byHand.TryGetValue(prefab, out Recipe found) ? found : null;
        }
    }
}
