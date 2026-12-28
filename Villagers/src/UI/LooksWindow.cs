using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// One villager's looks, opened from their Gear tab. For looks only: armor always comes from what they really wear.
    ///
    /// Left: each piece, then hair, beard and skin, with where it comes from. Middle: what it can be, with a dye for cloth
    /// or leather that takes one, or a style where it has more than one. Right: the villager as everyone sees them now;
    /// drag to turn. Picks are saved on the villager and kept when they die. Only whoever hired them can change them.
    /// </summary>
    internal class LooksWindow : KitWindow<LooksWindow>
    {
        private const int Shield = 4, Hair = 5, Beard = 6, HairColor = 7, Skin = 8;
        private static readonly string[] Names = { "Helmet", "Chest", "Legs", "Cape", "Shield", "Hair", "Beard", "Hair color", "Skin" };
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
        private int m_at = 1;

        public static bool Open(Villager v)
        {
            if (v == null || !v.IsValid || Player.m_localPlayer == null) return false;
            return Open("VLG_LooksWindow", "looks window", true, w => w.m_v = v) != null;
        }

        protected override bool Wide => true;

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && Vector3.Distance(p.transform.position, m_v.transform.position) <= 40f;

        private bool Mine => m_v.IsMine(Player.m_localPlayer);

        private void Send(string what, string value)
        {
            if (!Mine) { Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "Owner only"); return; }
            if (m_v.IsRunHere) Looks.RPC_Pick(m_v, what, value);
            else m_v.m_nview.InvokeRPC(Looks.PickRpc, what, value);
        }

        protected override void OnHide()
        {
            base.OnHide();
            if (m_preview != null) Destroy(m_preview.gameObject);
            m_preview = null;
        }

        // ---------- what it shows ----------

        protected override void Describe(Page page)
        {
            ZDO z = m_v.Zdo;
            ItemDrop.ItemData.SharedData shield = Shared(PrefabOf(z.GetInt(ZDOVars.s_leftItem, 0)));
            bool shieldStyles = shield != null && shield.m_itemType == ItemDrop.ItemData.ItemType.Shield && shield.m_variants > 1;
            if (m_at == Shield && !shieldStyles) m_at = 1;

            page.Id = "looks" + m_at;
            page.Icon = VillagerIcons.Find("HelmetHat5|ArmorTunic4|CapeLinen");
            page.Title = m_v.VName + "'s looks";
            page.Sub = Mine ? "" : $"Owner: {m_v.OwnerName}";
            for (int i = 0; i < Names.Length; i++)
            {
                if (i == Shield && !shieldStyles) continue;
                int k = i;
                if (i == Hair) page.Left.Line();
                page.Left.Tag(Names[i], From(z, i), m_at == i, () => m_at = k);
            }

            if (m_at < 4) Pieces(page.Mid, z);
            else if (m_at == Shield) Styles(page.Mid, z.GetInt(ZDOVars.s_leftItemVariant, 0), shield, "shield");
            else if (m_at == Hair || m_at == Beard) Hairs(page.Mid, z);
            else Colors(page.Mid, z);

            page.Body.Own("preview", 420f, (t, w) =>
            {
                m_preview = PreviewCam.Make(t, m_v, 0f, 0f, w, 420f);
                return null;
            });
            string shown = m_at < 4 ? PrefabOf(z.GetInt(DrawnKeys[m_at], 0)) : "";
            page.Body.Head(null, m_at < 4 ? shown.Length > 0 ? UiKit.ItemName(shown) : "Nothing there" : Names[m_at], "Drag to turn");
            if (m_at < 4) page.Foot.Small("Reset\nReset to job", () => Send(Looks.Slots[m_at], ""), Mine && z.GetInt(ShownGear.K_Show[m_at], 0) != 0);
        }

        /// <summary>Where a piece's look comes from, at the right of its name.</summary>
        private static string From(ZDO z, int i)
        {
            if (i < 4)
            {
                int pick = z.GetInt(ShownGear.K_Show[i], 0);
                return pick == -1 || (pick == 0 && z.GetInt(Looks.K_Look[i], 0) == 0) ? "Real gear" : pick != 0 ? "Your pick" : "Job look";
            }
            if (i == Shield) return "Style " + (z.GetInt(ZDOVars.s_leftItemVariant, 0) + 1);
            if (i == Hair) return Short(z.GetString(Villager.K_Hair, ""), "Hair");
            return i == Beard ? Short(z.GetString(Villager.K_Beard, ""), "Beard") : "";
        }

        private static string Short(string prefab, string prefix) =>
            string.IsNullOrEmpty(prefab) ? "None" : prefab.StartsWith(prefix, StringComparison.Ordinal) ? prefab.Substring(prefix.Length) : prefab;

        private void Pieces(Parts p, ZDO z)
        {
            int slot = m_at, pick = z.GetInt(ShownGear.K_Show[slot], 0);
            string key = Looks.Slots[slot];
            p.Cap("Source");
            p.Choice("Job look", 3, pick == 0, () => Send(key, "")).Hover = $"{Villager.JobName(m_v.DutyJob)}'s outfit";
            p.Choice("Real gear", 3, pick == -1, () => Send(key, "real"));
            p.Choice("Your pick", 3, pick != 0 && pick != -1, null);

            p.Cap("Found");
            foreach (string item in Candidates(slot))
            {
                string it = item;
                ItemDrop.ItemData.SharedData sh = Shared(it);
                Cell c = p.Cell(sh.m_icons[0], "", pick == it.GetStableHashCode(), () => Send(key, it));
                c.Hover = Localization.instance.Localize(sh.m_name) + "\n" + (Looks.CanTint(it) ? "Can be dyed" : "No dye") + (sh.m_variants > 1 ? $"\n{sh.m_variants} styles" : "");
            }

            string drawn = PrefabOf(z.GetInt(DrawnKeys[slot], 0));
            if (Looks.CanTint(drawn))
            {
                int now = z.GetInt(Looks.K_PTint[slot], 0);
                p.Cap("Dye");
                p.Choice("Undyed", 2, now == 0, () => Send("tint:" + key, ""));
                p.Choice("Undyed", 2, now == -1, () => Send("tint:" + key, "none"));
                for (int sh = 0; sh < Looks.ShadeCount; sh++)
                    for (int d = 0; d < Looks.DyeCount; d++)
                    {
                        Color c = Looks.Palette(d, sh);
                        string hex = "#" + ColorUtility.ToHtmlStringRGB(c);
                        Swatch(p, c, Looks.Pack(c) == now, $"{Looks.DyeColours[d]}, {Looks.ShadeNames[sh]}", () => Send("tint:" + key, hex));
                    }
            }
            ItemDrop.ItemData.SharedData cape = slot == 3 ? Shared(drawn) : null;
            if (cape != null && cape.m_variants > 1 && z.GetInt(Looks.K_Look[3], 0) != 0) Styles(p, Mathf.Max(0, z.GetInt(Looks.K_PVarCape, 0) - 1), cape, "capestyle");
        }

        private static void Swatch(Parts p, Color c, bool on, string hover, Action click)
        {
            Cell cell = p.Cell(null, "", on, click);
            cell.Fill = c;
            cell.Px = 34f;
            cell.Hover = hover;
        }

        private void Styles(Parts p, int now, ItemDrop.ItemData.SharedData sh, string what)
        {
            p.Cap("Style");
            for (int i = 0; i < sh.m_variants; i++)
            {
                int k = i;
                Sprite icon = sh.m_icons != null && i < sh.m_icons.Length ? sh.m_icons[i] : sh.m_icons != null && sh.m_icons.Length > 0 ? sh.m_icons[0] : null;
                p.Cell(icon, (i + 1).ToString(), i == now, () => Send(what, k.ToString(CultureInfo.InvariantCulture)));
            }
        }

        private void Hairs(Parts p, ZDO z)
        {
            bool beard = m_at == Beard;
            string prefix = beard ? "Beard" : "Hair", now = z.GetString(beard ? Villager.K_Beard : Villager.K_Hair, "");
            p.Cap(beard ? "Beard" : "Hair");
            if (beard) p.Choice("No beard", 4, now.Length == 0, () => Send("beard", ""));
            foreach (string item in Customizations(prefix))
            {
                string it = item;
                p.Choice(Short(it, prefix), 4, it == now, () => Send(beard ? "beard" : "hair", it));
            }
        }

        private void Colors(Parts p, ZDO z)
        {
            bool skin = m_at == Skin;
            Vector3 now = z.GetVec3(skin ? Villager.K_Skin : Villager.K_HairColor, Vector3.one);
            p.Cap(skin ? "Skin" : "Hair color");
            foreach (Vector3 tone in skin ? SkinTones : HairTones)
            {
                Vector3 c = tone;
                Cell cell = p.Cell(null, "", (c - now).sqrMagnitude < 0.0004f, () => Send(skin ? "skin" : "haircolor", Vec(c)));
                cell.Fill = skin ? new Color(0.93f * c.x, 0.78f * c.y, 0.66f * c.z) : new Color(c.x, c.y, c.z);
            }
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

        private static List<string> Customizations(string prefix)
        {
            if (ObjectDB.instance == null) return new List<string>();
            return ObjectDB.instance.m_items
                .Where(go => go != null && go.name.StartsWith(prefix) && !go.name.EndsWith("None"))
                .Where(go => go.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Customization)
                .Select(go => go.name).OrderBy(n => n).ToList();
        }
    }
}
