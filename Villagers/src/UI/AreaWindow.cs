using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The window of a field gate, a forest marker, a fishing marker or a pen gate: what grows or lives there, its size,
    /// whether anyone works it. The settlement's map shows the same of the area picked there.
    /// </summary>
    internal class AreaWindow : KitWindow<AreaWindow>
    {
        private AreaMarker m_m;
        private string m_pick;

        internal static AreaMarker Of => Shown != null ? Shown.m_m : null;

        internal static bool Open(AreaMarker m) => m != null && m.IsValid && Open("VLG_Area", "work area's window", false, w => w.m_m = m) != null;

        protected override bool StillWanted(Player p) => m_m != null && m_m.IsValid && Vector3.Distance(p.transform.position, m_m.transform.position) <= 8f;

        protected override void Describe(Page page)
        {
            AreaMarker m = m_m;
            Player p = Player.m_localPlayer;
            string name = AreaParts.Name(m), what = name.ToLowerInvariant();
            page.Id = "area";
            page.Icon = AreaParts.Icon(m);
            page.Title = name;
            page.Sub = AreaParts.State(m);
            Dictionary<string, int> stock = AreaParts.StockAt(m);
            List<PlantInfo> seeds = m.Plants ? AreaParts.Seeds(m, stock) : new List<PlantInfo>();
            List<KeyValuePair<string, List<Character>>> pen = m.m_kind == AreaMarker.Kind.Pen ? KeeperJob.InPen(m) : new List<KeyValuePair<string, List<Character>>>();
            if (m_pick == null) m_pick = m.Plants ? "seed" : pen.Count > 0 ? "a" + pen[0].Key : m.m_fenced ? "work" : "size";
            if (m_pick[0] == 'a' && !pen.Exists(a => "a" + a.Key == m_pick)) m_pick = "work";
            page.PickId = m_pick + m.Seed;

            PlantInfo most = m.Plants ? AreaParts.Most(seeds, stock, m) : null;
            if (m.Plants)
            {
                page.Left.Cap("Crop");
                page.Left.Row(VillagerIcons.Find("Cultivator"), "Auto", "", "", m.Seed.Length == 0, () => { m_pick = "seed"; m.Choose(""); }).About = "Whatever has most seeds";
                foreach (PlantInfo x in seeds)
                {
                    PlantInfo i = x;
                    bool ok = PlantTable.GrowsIn(i, m.transform.position);
                    Row r = page.Left.Row(AreaParts.Picture(i), i.Label, "", ok ? AreaParts.Seeds(AreaParts.Count(stock, i)) : "Won't grow", m.Seed == i.SeedPrefab, () => { m_pick = "seed"; if (ok) m.Choose(i.SeedPrefab); });
                    r.Grey = !ok || AreaParts.Count(stock, i) == 0;
                }
            }
            if (pen.Count > 0)
            {
                page.Left.Cap("In this pen");
                foreach (KeyValuePair<string, List<Character>> x in pen)
                {
                    string id = "a" + x.Key;
                    page.Left.Row(UiKit.ItemIcon(Trophy(x.Value[0])), Kind(x.Key), "", x.Value.Count.ToString(), m_pick == id, () => m_pick = id);
                }
            }
            page.Left.Cap("This " + what);
            if (!m.m_fenced) page.Left.Row(VillagerIcons.Find("Hammer"), "Size", "", $"{m.Radius:0} m", m_pick == "size", () => m_pick = "size").About = "How far from the post they work";
            page.Left.Row(VillagerIcons.Find(VillagerIcons.WorkHere), "Work here", "", m.Paused ? "Off" : "On", m_pick == "work", () => m_pick = "work").About = $"Off, {AreaParts.Worker(m).ToLowerInvariant()} leave it alone."
                + (m.m_kind == AreaMarker.Kind.Fishing ? "\nFishers use only marked shores" : "");

            Parts b = page.Body, f = page.Foot;
            string bad = AreaParts.Trouble(m);
            if (bad.Length > 0) bad = UiKit.Col(KitLook.HexBad, bad.TrimEnd('.') + ".");
            switch (m_pick[0])
            {
                case 's' when m_pick == "seed":
                    PlantInfo at = m.Seed.Length > 0 ? PlantTable.BySeed(m.Seed) : null;
                    bool tree = m.m_kind == AreaMarker.Kind.Forest;
                    if (at == null) b.Head(VillagerIcons.Find("Cultivator"), "Auto", most != null ? $"Most seeds: {most.Label.ToLowerInvariant()}, {AreaParts.Count(stock, most)}" : "No seeds");
                    else b.Head(AreaParts.Picture(at), at.Label, AreaParts.Count(stock, at) > 0 ? AreaParts.Seeds(AreaParts.Count(stock, at)) : "No seeds");
                    b.Text(bad);
                    b.More(tree ? "Woodcutters fell the grown trees inside the ring, then plant new ones where there is room."
                        : at != null ? $"Farmers plant the whole field with {at.Label.ToLowerInvariant()}, weed it, then harvest it." : "Farmers plant whatever there are most seeds for, weed it, then harvest it.");
                    if (at != null && AreaParts.Count(stock, at) == 0) b.Text(UiKit.Col(KitLook.HexNeeds, "No seeds in stock"));
                    AreaParts.Compost(b, m);
                    Workers(b, m);
                    b.More("Using a seed on the post or gate chooses that seed too.");
                    break;
                case 's':
                    b.Head(VillagerIcons.Find("Hammer"), "Size", $"{m.Radius:0} m");
                    b.Text(bad);
                    AreaParts.Size(b, m);
                    break;
                case 'a':
                    KeyValuePair<string, List<Character>> kind = pen.Find(a => "a" + a.Key == m_pick);
                    Animals(b, kind.Key, kind.Value, bad, HerdLimits.Of(AreaParts.Home(m), kind.Key));
                    break;
                default:
                    b.Head(VillagerIcons.Find(VillagerIcons.WorkHere), "Work here");
                    b.Text(bad);
                    AreaParts.Works(b, m);
                    Workers(b, m);
                    if (m.m_kind == AreaMarker.Kind.Pen && pen.Count == 0) b.Text("No animals yet");
                    break;
            }
            if (m.m_fenced)
            {
                Door d = m.GetComponent<Door>();
                if (d != null) f.Small("Use gate", () => d.Interact(p, false, false));
            }
        }

        internal static string Kind(string prefab)
        {
            Character c = ZNetScene.instance.GetPrefab(prefab) is GameObject go ? go.GetComponent<Character>() : null;
            return c != null ? Loc.Of(c.m_name) : prefab;
        }

        internal static string Trophy(Character c)
        {
            CharacterDrop drop = c.GetComponent<CharacterDrop>();
            CharacterDrop.Drop t = drop != null ? drop.m_drops.Find(x => x.m_prefab != null && x.m_prefab.name.StartsWith("Trophy")) ?? drop.m_drops.Find(x => x.m_prefab != null) : null;
            if (t != null) return t.m_prefab.name;
            return c.name.StartsWith("Chicken") || c.name.StartsWith("Hen") ? "ChickenEgg" : "TrophyBoar";
        }

        /// <summary>Who does this work in the settlement, or that nobody does.</summary>
        private static void Workers(Parts b, AreaMarker m)
        {
            SettlementBanner home = AreaParts.Home(m);
            if (home == null) return;
            Villager.JobType job = m.m_kind == AreaMarker.Kind.Field ? Villager.JobType.Farmer : m.m_kind == AreaMarker.Kind.Forest ? Villager.JobType.Woodcutter
                : m.m_kind == AreaMarker.Kind.Fishing ? Villager.JobType.Fisher : Villager.JobType.Keeper;
            List<string> who = Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.Holds(job) && Vector3.Distance(v.Center, home.transform.position) <= home.Range).Select(v => v.VName).OrderBy(n => n).ToList();
            b.Fact(AreaParts.Worker(m), who.Count > 0 ? string.Join(", ", who.Take(4)) + (who.Count > 4 ? $", {who.Count - 4} more" : "") : "Nobody yet", who.Count > 0 ? (Color?)null : KitLook.Needs);
        }

        private static void Animals(Parts b, string kind, List<Character> all, string bad, HerdLimit keep)
        {
            int young = all.Count(c => c.GetComponent<Growup>() != null), hungry = all.Count(c => c.GetComponent<Tameable>() is Tameable t && t.IsHungry());
            b.Head(UiKit.ItemIcon(Trophy(all[0])), Kind(kind), young > 0 ? $"{all.Count - young} grown, {young} young" : $"{all.Count} grown");
            b.Text(bad);
            b.More("Herders feed them so they breed. Extra ones become meat.");
            b.Fact("Min", keep.Min.ToString());
            b.Fact("Max", keep.Max.ToString());
            MonsterAI ai = all[0].GetComponent<MonsterAI>();
            if (ai != null && ai.m_consumeItems != null && ai.m_consumeItems.Count > 0)
                b.Fact("Eats", string.Join(", ", ai.m_consumeItems.Where(i => i != null).Take(3).Select(i => Loc.Of(i.m_itemData.m_shared.m_name))));
            b.Fact("Hungry", hungry == 0 ? "None" : hungry.ToString(), hungry == 0 ? KitLook.Good : KitLook.Needs);
        }
    }
}
