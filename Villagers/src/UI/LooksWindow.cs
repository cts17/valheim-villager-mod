using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// One villager's looks, opened from the villager panel (the mirror icon by their name). For looks only:
    /// armour always comes from what they really have equipped.
    ///
    /// Left: helmet, chest, legs and cape as they show now (click one to choose for it), hair and beard (arrows), hair
    /// and skin colour, and their shield's style where it has more than one.
    /// Right, for the piece chosen: their job's look, their real gear, or any piece you have found or bought (Hildir's
    /// clothes too); a colour, only for cloth and leather pieces that take one; and the cape's style where it has styles.
    /// Picks are saved on the villager (everyone sees them) and kept when they die and come back. Only their owner can change them.
    /// </summary>
    internal class LooksWindow : UiWindow<LooksWindow>
    {
        private const float W = 1190f, H = 790f, Pad = 30f; // taller, for the dye palette
        private const float X0 = Pad + 250f;      // the preview is left of everything
        private const float RightX = 650f;
        private const int Cols = 8, Rows = 5, PerPage = Cols * Rows;
        private static readonly string[] SlotNames = { "Helmet", "Chest", "Legs", "Cape" };
        private static readonly ItemDrop.ItemData.ItemType[] SlotTypes =
        {
            ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest, ItemDrop.ItemData.ItemType.Legs, ItemDrop.ItemData.ItemType.Shoulder,
        };
        private static readonly Vector3[] SkinTones = Enumerable.Range(0, 8).Select(i => Vector3.Lerp(Vector3.one, new Vector3(0.55f, 0.42f, 0.33f), i / 7f)).ToArray();
        private static readonly Vector3[] HairTones =
        {
            new Vector3(0.95f, 0.80f, 0.50f), new Vector3(0.85f, 0.65f, 0.35f), new Vector3(0.55f, 0.35f, 0.18f), new Vector3(0.40f, 0.24f, 0.12f),
            new Vector3(0.22f, 0.14f, 0.08f), new Vector3(0.08f, 0.06f, 0.05f), new Vector3(0.70f, 0.28f, 0.10f), new Vector3(0.85f, 0.40f, 0.15f),
            new Vector3(0.60f, 0.60f, 0.60f), new Vector3(0.92f, 0.92f, 0.90f),
        };

        private Villager m_v;
        private PreviewCam m_preview;
        private int m_slot = 1, m_page;
        private readonly GameSlot[] m_worn = new GameSlot[4];
        private readonly Text[] m_from = new Text[4];
        private Text m_title, m_pickHead, m_page_, m_hair, m_beard, m_shield, m_style;
        private readonly List<GameSlot> m_grid = new List<GameSlot>();
        private readonly List<GameObject> m_tints = new List<GameObject>(), m_tintMarks = new List<GameObject>();
        private readonly List<GameObject> m_hairMarks = new List<GameObject>(), m_skinMarks = new List<GameObject>();
        private GameObject m_tintRow, m_styleRow, m_shieldRow;
        private Button m_prev, m_next;
        private List<string> m_items = new List<string>();
        private float m_refreshAt;

        public static bool Open(Villager v)
        {
            if (v == null || !v.IsValid || Player.m_localPlayer == null) return false;
            return Show("VLG_LooksWindow", W, H, "looks window", w => { w.m_v = v; w.m_page = 0; w.m_slot = 1; }) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && Vector3.Distance(p.transform.position, m_v.transform.position) <= 40f;

        private bool Mine => m_v.IsMine(Player.m_localPlayer);

        private void Send(string what, string value)
        {
            if (!Mine) { Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "Only whoever hired them can change their looks"); return; }
            if (m_v.IsRunHere) Looks.RPC_Pick(m_v, what, value);
            else m_v.m_nview.InvokeRPC(Looks.PickRpc, what, value);
            m_refreshAt = Time.time + 0.35f;
        }

        // ---------- building ----------

        private static Text Dim(Text t) { t.color = UiKit.Dim; return t; }

        private GameObject Swatch(Transform t, Color c, float x, float y, float size, System.Action click, string hint, List<GameObject> marks)
        {
            GameObject mark = UiKit.Box(t, UiKit.Orange);
            UiKit.Place(mark, x - 3f, y - 3f, size + 6f, size + 6f);
            mark.SetActive(false);
            marks?.Add(mark);
            GameObject sw = UiKit.Box(t, c);
            UiKit.Place(sw, x, y, size, size);
            UiKit.Click(sw, b => { if (b == UnityEngine.EventSystems.PointerEventData.InputButton.Left) click(); });
            UiKit.Hint(sw.GetComponent<Image>(), hint);
            return sw;
        }

        private static Button Arrow(Transform t, string s, float x, float y, System.Action a) => UiKit.Btn(t, s, x, y, 40f, 36f, a, UiKit.SizeBody);

        protected override void Build()
        {
            Transform t = transform;
            m_grid.Clear(); m_tints.Clear(); m_tintMarks.Clear(); m_hairMarks.Clear(); m_skinMarks.Clear();
            m_title = UiKit.Title(t, "", Pad, 20f, W - 2f * Pad - 70f);
            m_title.color = UiKit.Orange;
            // their name, for whoever hired them
            Button quill = UiKit.IconBtn(t, "Feathers", "Rename", W - Pad - 56f, 20f, 52f, 48f, () => RenameBox.Ask(m_v), "Give them another name");
            quill.gameObject.SetActive(Mine);
            UiKit.Divider(t, Pad, 80f, W - 2f * Pad);

            // the villager as everyone sees them now
            UiKit.Inset(t, Pad, 96f, 230f, 470f, 0.6f);
            m_preview = PreviewCam.Make(t, m_v, Pad + 5f, 101f, 220f, 460f);
            UiKit.Btn(t, "Turn", Pad + 75f, 572f, 80f, 32f, () => { if (m_preview != null) m_preview.Turn(); }, UiKit.SizeSmall);

            // left: what shows now
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                float y = 96f + i * 72f;
                Dim(UiKit.Label(t, SlotNames[i], X0, y + 16f, 70f, 28f, UiKit.SizeBody));
                // arrows either side step through the job's look, their real gear and what you've found
                UiKit.Btn(t, "<", X0 + 66f, y + 12f, 30f, 36f, () => Cycle(slot, -1), UiKit.SizeBody);
                GameSlot s = GameSlot.Make(t, X0 + 100f, y, 60f);
                s.AsButton(() => { m_slot = slot; m_page = 0; Refresh(); });
                UiKit.Btn(t, ">", X0 + 164f, y + 12f, 30f, 36f, () => Cycle(slot, 1), UiKit.SizeBody);
                m_worn[i] = s;
                m_from[i] = Dim(UiKit.Label(t, "", X0 + 200f, y + 4f, RightX - X0 - 210f, 52f, UiKit.SizeSmall));
            }
            float hy = 392f;
            UiKit.Divider(t, X0, hy - 8f, RightX - X0 - 24f);
            Dim(UiKit.Label(t, "Hair", X0, hy + 6f, 80f, 28f, UiKit.SizeBody));
            Arrow(t, "<", X0 + 84f, hy, () => Step("hair", -1));
            m_hair = UiKit.Label(t, "", X0 + 128f, hy + 6f, 150f, 28f, UiKit.SizeSmall);
            m_hair.alignment = TextAnchor.MiddleCenter;
            Arrow(t, ">", X0 + 282f, hy, () => Step("hair", 1));
            hy += 44f;
            Dim(UiKit.Label(t, "Beard", X0, hy + 6f, 80f, 28f, UiKit.SizeBody));
            Arrow(t, "<", X0 + 84f, hy, () => Step("beard", -1));
            m_beard = UiKit.Label(t, "", X0 + 128f, hy + 6f, 150f, 28f, UiKit.SizeSmall);
            m_beard.alignment = TextAnchor.MiddleCenter;
            Arrow(t, ">", X0 + 282f, hy, () => Step("beard", 1));
            hy += 48f;
            Dim(UiKit.Label(t, "Hair colour", X0, hy, 84f, 40f, UiKit.SizeSmall));
            for (int k = 0; k < HairTones.Length; k++)
            {
                Vector3 c = HairTones[k];
                Swatch(t, new Color(c.x, c.y, c.z), X0 + 84f + k * 25f, hy + 6f, 20f, () => Send("haircolor", Vec(c)), "", m_hairMarks);
            }
            hy += 36f;
            Dim(UiKit.Label(t, "Skin", X0, hy, 84f, 32f, UiKit.SizeSmall));
            for (int k = 0; k < SkinTones.Length; k++)
            {
                Vector3 c = SkinTones[k];
                Color shown = new Color(0.93f * c.x, 0.78f * c.y, 0.66f * c.z);
                Swatch(t, shown, X0 + 84f + k * 25f, hy + 6f, 20f, () => Send("skin", Vec(c)), "", m_skinMarks);
            }
            hy += 40f;
            m_shieldRow = new GameObject("shield", typeof(RectTransform));
            m_shieldRow.transform.SetParent(t, false);
            UiKit.Place(m_shieldRow, 0f, 0f, W, H);
            Dim(UiKit.Label(m_shieldRow.transform, "Shield", X0, hy + 6f, 80f, 28f, UiKit.SizeBody));
            Arrow(m_shieldRow.transform, "<", X0 + 84f, hy, () => ShieldStep(-1));
            m_shield = UiKit.Label(m_shieldRow.transform, "", X0 + 128f, hy + 6f, 150f, 28f, UiKit.SizeSmall);
            m_shield.alignment = TextAnchor.MiddleCenter;
            Arrow(m_shieldRow.transform, ">", X0 + 282f, hy, () => ShieldStep(1));

            // right: choices for the chosen piece
            m_pickHead = UiKit.Label(t, "", RightX, 92f, W - RightX - Pad, 28f, UiKit.SizeBody);
            for (int i = 0; i < PerPage; i++)
            {
                int cell = i;
                GameSlot s = GameSlot.Make(t, RightX + (i % Cols) * 62f, 126f + (i / Cols) * 64f, 56f);
                s.AsButton(() => PickCell(cell));
                m_grid.Add(s);
            }
            float py = 126f + Rows * 64f + 4f;
            m_prev = Arrow(t, "<", RightX, py, () => { m_page = Mathf.Max(0, m_page - 1); Refresh(); });
            m_page_ = Dim(UiKit.Label(t, "", RightX + 44f, py + 6f, 120f, 28f, UiKit.SizeSmall));
            m_page_.alignment = TextAnchor.MiddleCenter;
            m_next = Arrow(t, ">", RightX + 168f, py, () => { m_page++; Refresh(); });

            float ty = py + 50f;
            m_tintRow = new GameObject("tints", typeof(RectTransform));
            m_tintRow.transform.SetParent(t, false);
            UiKit.Place(m_tintRow, 0f, 0f, W, H);
            Dim(UiKit.Label(m_tintRow.transform, "Colour", RightX, ty, 80f, 28f, UiKit.SizeSmall));
            float sx = RightX + 70f;
            m_tints.Add(Swatch(m_tintRow.transform, new Color(0.35f, 0.33f, 0.30f), sx, ty + 2f, 22f, () => Send("tint:" + Looks.Slots[m_slot], ""), "Its own colour (or the job's)", m_tintMarks));
            m_tints.Add(Swatch(m_tintRow.transform, new Color(0.75f, 0.70f, 0.62f), sx, ty + 2f + 25f, 22f, () => Send("tint:" + Looks.Slots[m_slot], "none"), "No colour: as the game made it", m_tintMarks));
            sx += 38f;
            // the dye palette, 12 dyes across and 5 shades down
            for (int sh = 0; sh < Looks.ShadeCount; sh++)
                for (int d = 0; d < Looks.DyeCount; d++)
                {
                    Color c = Looks.Palette(d, sh);
                    string hex = "#" + ColorUtility.ToHtmlStringRGB(c);
                    string label = $"{Looks.ShadeNames[sh]} {Looks.DyeNames[d]} ({Looks.DyeColours[d].ToLowerInvariant()})";
                    m_tints.Add(Swatch(m_tintRow.transform, c, sx + d * 25f, ty + 2f + sh * 25f, 22f, () => Send("tint:" + Looks.Slots[m_slot], hex), label, m_tintMarks));
                }
            float cy = ty + 2f + Looks.ShadeCount * 25f + 14f;
            m_styleRow = new GameObject("style", typeof(RectTransform));
            m_styleRow.transform.SetParent(t, false);
            UiKit.Place(m_styleRow, 0f, 0f, W, H);
            Dim(UiKit.Label(m_styleRow.transform, "Style", RightX, cy + 6f, 80f, 28f, UiKit.SizeSmall));
            Arrow(m_styleRow.transform, "<", RightX + 70f, cy, () => CapeStep(-1));
            m_style = UiKit.Label(m_styleRow.transform, "", RightX + 114f, cy + 6f, 110f, 28f, UiKit.SizeSmall);
            m_style.alignment = TextAnchor.MiddleCenter;
            Arrow(m_styleRow.transform, ">", RightX + 228f, cy, () => CapeStep(1));

            Dim(UiKit.Label(t, "For looks only: armour always comes from what they really wear.", Pad, H - 44f, W - 2f * Pad, 26f, UiKit.SizeSmall));
            Refresh();
        }

        private static string Vec(Vector3 c) => string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", c.x, c.y, c.z);

        // ---------- what can be picked ----------

        /// <summary>
        /// Always on offer, found or not: all of Hildir's clothes, and the armour of the Meadows and the Black Forest.
        /// Later armour joins once you've found it, as before. A name the game doesn't have is skipped.
        /// </summary>
        private static readonly HashSet<string> Baseline = new HashSet<string>(BaselineNames());

        private static IEnumerable<string> BaselineNames()
        {
            for (int i = 1; i <= 10; i++) { yield return "ArmorDress" + i; yield return "ArmorTunic" + i; yield return "HelmetHat" + i; }
            foreach (string n in new[]
            {
                "ArmorHarvester1", "ArmorHarvester2", "HelmetStrawHat", "HelmetSweatBand",               // Hildir
                "ArmorRagsChest", "ArmorRagsLegs", "ArmorLeatherChest", "ArmorLeatherLegs", "HelmetLeather", "CapeDeerHide", // Meadows
                "ArmorTrollLeatherChest", "ArmorTrollLeatherLegs", "HelmetTrollLeather", "CapeTrollHide",                  // Black Forest
                "ArmorBronzeChest", "ArmorBronzeLegs", "HelmetBronze",
            }) yield return n;
        }

        private static List<string> Candidates(int slot)
        {
            Player p = Player.m_localPlayer;
            var list = new List<string>();
            if (ObjectDB.instance == null || p == null) return list;
            foreach (GameObject go in ObjectDB.instance.m_items)
            {
                ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                ItemDrop.ItemData.SharedData sh = d.m_itemData.m_shared;
                if (sh.m_itemType != SlotTypes[slot] || sh.m_icons == null || sh.m_icons.Length == 0) continue;
                if (!Baseline.Contains(go.name) && !p.IsKnownMaterial(sh.m_name) && !p.m_noPlacementCost) continue; // the baseline, or found or bought
                list.Add(go.name);
            }
            return list.OrderBy(n => Localization.instance.Localize(ObjectDB.instance.GetItemPrefab(n).GetComponent<ItemDrop>().m_itemData.m_shared.m_name)).ToList();
        }

        private static ItemDrop.ItemData.SharedData Shared(string prefab) =>
            ObjectDB.instance?.GetItemPrefab(prefab)?.GetComponent<ItemDrop>()?.m_itemData.m_shared;

        private static string PrefabOf(int hash)
        {
            GameObject go = hash != 0 && ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(hash) : null;
            return go != null ? go.name : "";
        }

        private static readonly int[] DrawnKeys = { ZDOVars.s_helmetItem, ZDOVars.s_chestItem, ZDOVars.s_legItem, ZDOVars.s_shoulderItem };

        /// <summary>The arrows by a slot: job look, real gear, then each piece found, round and round.</summary>
        private void Cycle(int slot, int dir)
        {
            m_slot = slot;
            List<string> items = Candidates(slot);
            var all = new List<string> { "", "real" };
            all.AddRange(items);
            int pick = m_v.Zdo.GetInt(ShownGear.K_Show[slot], 0);
            int i = pick == 0 ? 0 : pick == -1 ? 1 : all.FindIndex(x => x.Length > 0 && x != "real" && x.GetStableHashCode() == pick);
            if (i < 0) i = 0;
            i = ((i + dir) % all.Count + all.Count) % all.Count;
            Send(Looks.Slots[slot], all[i]);
            Refresh();
        }

        protected override void OnHide()
        {
            if (m_preview != null) Destroy(m_preview.gameObject);
            m_preview = null;
        }

        private void PickCell(int cell)
        {
            int i = m_page * PerPage + cell;
            if (i == 0) Send(Looks.Slots[m_slot], "");
            else if (i == 1) Send(Looks.Slots[m_slot], "real");
            else if (i - 2 < m_items.Count) Send(Looks.Slots[m_slot], m_items[i - 2]);
        }

        private static List<string> Customizations(string prefix)
        {
            if (ObjectDB.instance == null) return new List<string>();
            return ObjectDB.instance.m_items
                .Where(go => go != null && go.name.StartsWith(prefix) && !go.name.EndsWith("None"))
                .Where(go => go.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Customization)
                .Select(go => go.name).OrderBy(n => n).ToList();
        }

        private void Step(string what, int dir)
        {
            List<string> all = Customizations(what == "hair" ? "Hair" : "Beard");
            if (what == "beard") all.Insert(0, "");
            if (all.Count == 0) return;
            string now = m_v.Zdo.GetString(what == "hair" ? Villager.K_Hair : Villager.K_Beard, "");
            int i = all.IndexOf(now);
            i = ((i < 0 ? 0 : i + dir) % all.Count + all.Count) % all.Count;
            Send(what, all[i]);
        }

        private void CapeStep(int dir)
        {
            string cape = PrefabOf(m_v.Zdo.GetInt(ZDOVars.s_shoulderItem, 0));
            int n = Shared(cape)?.m_variants ?? 1;
            if (n <= 1) return;
            int now = Mathf.Max(0, m_v.Zdo.GetInt(Looks.K_PVarCape, 0) - 1);
            Send("capestyle", (((now + dir) % n + n) % n).ToString(CultureInfo.InvariantCulture));
        }

        private void ShieldStep(int dir)
        {
            string sh = PrefabOf(m_v.Zdo.GetInt(ZDOVars.s_leftItem, 0));
            int n = Shared(sh)?.m_variants ?? 1;
            if (n <= 1) return;
            int now = m_v.Zdo.GetInt(ZDOVars.s_leftItemVariant, 0);
            Send("shield", (((now + dir) % n + n) % n).ToString(CultureInfo.InvariantCulture));
        }

        // ---------- refresh ----------

        protected override void Tick(Player p)
        {
            if (Time.time >= m_refreshAt) Refresh();
        }

        private static string Name(string prefab)
        {
            ItemDrop.ItemData.SharedData sh = Shared(prefab);
            return sh != null ? Localization.instance.Localize(sh.m_name) : prefab;
        }

        private static string Pretty(string prefab, string prefix) =>
            string.IsNullOrEmpty(prefab) ? "none" : prefab.StartsWith(prefix) ? prefix + " " + prefab.Substring(prefix.Length) : prefab;

        private static bool Near(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 0.0004f;

        private void Refresh()
        {
            m_refreshAt = Time.time + 1f;
            if (m_v == null || !m_v.IsValid) return;
            ZDO z = m_v.Zdo;
            bool mine = Mine;
            m_title.text = $"{m_v.VName}'s looks" + (mine ? "" : $"  <color={UiKit.HexDim}>(only whoever hired them can change these)</color>");

            for (int i = 0; i < 4; i++)
            {
                string drawn = PrefabOf(z.GetInt(DrawnKeys[i], 0));
                ItemDrop.ItemData.SharedData sh = Shared(drawn);
                int pick = z.GetInt(ShownGear.K_Show[i], 0);
                int rgb = z.GetInt(Looks.K_Tint[i], 0);
                m_worn[i].SetItem(sh != null && sh.m_icons.Length > 0 ? sh.m_icons[0] : null, "", "", -1f, Color.white);
                m_worn[i].Select(i == m_slot);
                string from = pick == -1 || (pick == 0 && z.GetInt(Looks.K_Look[i], 0) == 0) ? "Real gear" : pick != 0 ? "Your pick" : "Job look";
                m_from[i].text = (sh != null ? Name(drawn) : "nothing") + $"\n{from}" + (rgb != 0 ? $", <color=#{ColorUtility.ToHtmlStringRGB(Looks.Unpack(rgb))}>dyed</color>" : "");
                m_worn[i].Tip(SlotNames[i], "Click to choose what shows here");
            }

            // the hair
            m_hair.text = Pretty(z.GetString(Villager.K_Hair, ""), "Hair");
            m_beard.text = Pretty(z.GetString(Villager.K_Beard, ""), "Beard");
            Vector3 hc = z.GetVec3(Villager.K_HairColor, Vector3.one), sk = z.GetVec3(Villager.K_Skin, Vector3.one);
            for (int k = 0; k < m_hairMarks.Count; k++) m_hairMarks[k].SetActive(Near(HairTones[k], hc));
            for (int k = 0; k < m_skinMarks.Count; k++) m_skinMarks[k].SetActive(Near(SkinTones[k], sk));
            string shield = PrefabOf(z.GetInt(ZDOVars.s_leftItem, 0));
            ItemDrop.ItemData.SharedData shs = Shared(shield);
            bool styles = shs != null && shs.m_itemType == ItemDrop.ItemData.ItemType.Shield && shs.m_variants > 1;
            m_shieldRow.SetActive(styles);
            if (styles) m_shield.text = $"style {z.GetInt(ZDOVars.s_leftItemVariant, 0) + 1} of {shs.m_variants}";

            // the choices for the chosen piece
            m_items = Candidates(m_slot);
            int total = m_items.Count + 2;
            int pages = Mathf.Max(1, Mathf.CeilToInt(total / (float)PerPage));
            m_page = Mathf.Clamp(m_page, 0, pages - 1);
            m_page_.text = pages > 1 ? $"{m_page + 1} of {pages}" : "";
            m_prev.gameObject.SetActive(pages > 1);
            m_next.gameObject.SetActive(pages > 1);
            m_pickHead.text = $"{SlotNames[m_slot]}: the job's look, their real gear, or anything you've found";
            int pickNow = z.GetInt(ShownGear.K_Show[m_slot], 0);
            for (int c = 0; c < PerPage; c++)
            {
                int i = m_page * PerPage + c;
                GameSlot s = m_grid[c];
                bool used = i < total;
                s.Go.SetActive(used);
                if (!used) continue;
                if (i == 0)
                {
                    s.SetItem(VillagerIcons.Job(m_v.DutyJob), "", "", -1f, Color.white);
                    s.Select(pickNow == 0);
                    s.Tip("Job look", $"What a {Villager.JobName(m_v.DutyJob).ToLowerInvariant()} wears (villagers.looks.yaml), over their real gear");
                    continue;
                }
                if (i == 1)
                {
                    s.SetItem(null, "", "", -1f, Color.white);
                    s.Label("Real");
                    s.Select(pickNow == -1);
                    s.Tip("Real gear", "What they really wear in this slot");
                    continue;
                }
                s.Label("");
                string item = m_items[i - 2];
                ItemDrop.ItemData.SharedData sh = Shared(item);
                s.SetItem(sh.m_icons[0], "", "", -1f, Color.white);
                s.Select(pickNow == item.GetStableHashCode());
                s.Tip(Name(item), (Looks.CanTint(item) ? "Takes a colour" : "Keeps its own colours") + (sh.m_variants > 1 ? $"\n{sh.m_variants} styles" : ""));
            }

            // a colour, for a piece that takes one
            string drawnNow = PrefabOf(z.GetInt(DrawnKeys[m_slot], 0));
            m_tintRow.SetActive(Looks.CanTint(drawnNow));
            int ptint = z.GetInt(Looks.K_PTint[m_slot], 0);
            for (int k = 0; k < m_tintMarks.Count; k++)
            {
                bool on = k == 0 ? ptint == 0 : k == 1 ? ptint == -1
                    : Looks.Pack(Looks.Palette((k - 2) % Looks.DyeCount, (k - 2) / Looks.DyeCount)) == ptint;
                m_tintMarks[k].SetActive(on);
            }

            // the cape's style
            ItemDrop.ItemData.SharedData cape = Shared(PrefabOf(z.GetInt(ZDOVars.s_shoulderItem, 0)));
            bool capeStyles = m_slot == 3 && cape != null && cape.m_variants > 1 && z.GetInt(Looks.K_Look[3], 0) != 0;
            m_styleRow.SetActive(capeStyles);
            if (capeStyles) m_style.text = $"{Mathf.Max(0, z.GetInt(Looks.K_PVarCape, 0) - 1) + 1} of {cape.m_variants}";
        }
    }
}
