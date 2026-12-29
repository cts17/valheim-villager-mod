using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a work area's panel shows and the settlement's map shows of the same area: its name, its state, what can grow
    /// there, its size and whether anyone works it.
    /// </summary>
    internal static class AreaParts
    {
        public static string Name(AreaMarker m)
        {
            switch (m.m_kind)
            {
                case AreaMarker.Kind.Field: return "Field";
                case AreaMarker.Kind.Forest: return "Forest";
                case AreaMarker.Kind.Fishing: return "Fishing spot";
                default: return "Pen";
            }
        }

        public static Sprite Icon(AreaMarker m) => VillagerIcons.Find(VillagerIcons.AreaSpec(m.m_kind));

        public static string Worker(AreaMarker m)
        {
            switch (m.m_kind)
            {
                case AreaMarker.Kind.Field: return "Farmers";
                case AreaMarker.Kind.Forest: return "Woodcutters";
                case AreaMarker.Kind.Fishing: return "Fishers";
                default: return "Herders";
            }
        }

        /// <summary>Its size, or what's wrong with its fence.</summary>
        public static string State(AreaMarker m)
        {
            if (!m.m_fenced) return $"{m.Radius:0} m";
            FenceField f = m.m_field;
            if (f == null || (f.Working && !f.Closed)) return "Checking the fence";
            return f.Closed ? $"{f.Area:0} m²" : UiKit.Col(KitLook.HexBad, "Fence open");
        }

        /// <summary>What stops it from being worked, or "".</summary>
        public static string Trouble(AreaMarker m)
        {
            FenceField f = m.m_field;
            if (m.m_fenced && f != null && !f.Working && !f.Closed)
                return m.m_kind == AreaMarker.Kind.Pen ? VillagerPanel.Sure(f.Why.Replace("plant", "keep animals in")) : VillagerPanel.Sure(f.Why);
            return Home(m) == null ? "No settlement near" : "";
        }

        /// <summary>The settlement it counts for, or null.</summary>
        public static SettlementBanner Home(AreaMarker m)
        {
            Vector3 at = m.transform.position;
            SettlementBanner b = SettlementBanner.FindCovering(at);
            if (b != null) return b;
            foreach (SettlementBanner s in SettlementBanner.All)
                if (s && Vector3.Distance(s.transform.position, at) <= AreaMarker.RangeFor(m.m_kind, s.Range)) return s;
            return null;
        }

        public static Dictionary<string, int> StockAt(AreaMarker m)
        {
            SettlementBanner b = Home(m);
            return b != null ? Settlement.For(b.transform.position, b.Range).Stock() : new Dictionary<string, int>();
        }

        /// <summary>Every seed you know, or that lies in the chests, for this kind of ground.</summary>
        public static List<PlantInfo> Seeds(AreaMarker m, Dictionary<string, int> stock)
        {
            Player p = Player.m_localPlayer;
            bool trees = m.m_kind == AreaMarker.Kind.Forest;
            return PlantTable.All.Where(i => i.IsTree == trees && (i.SeedPrefab == m.Seed || Count(stock, i) > 0 || (p != null && p.IsKnownMaterial(i.SeedShared))))
                .GroupBy(i => i.SeedPrefab).Select(g => g.First()).OrderBy(i => i.Label).ToList();
        }

        public static int Count(Dictionary<string, int> stock, PlantInfo i) => stock.TryGetValue(i.SeedPrefab, out int n) ? n : 0;

        public static Sprite Picture(PlantInfo i) => UiKit.ItemIcon(i.Yield.Length > 0 ? i.Yield : i.SeedPrefab) ?? UiKit.ItemIcon(i.SeedPrefab);

        public static string Seeds(int n) => n == 0 ? "No seeds" : n == 1 ? "1 seed" : $"{n} seeds";

        /// <summary>The seed they'd take by themselves: the one there are most of.</summary>
        public static PlantInfo Most(List<PlantInfo> seeds, Dictionary<string, int> stock, AreaMarker m) =>
            seeds.Where(i => Count(stock, i) > 0 && PlantTable.GrowsIn(i, m.transform.position)).OrderByDescending(i => Count(stock, i)).FirstOrDefault();

        /// <summary>Every choice for the ground, taken at a click.</summary>
        public static void Grows(Parts p, AreaMarker m)
        {
            Dictionary<string, int> stock = StockAt(m);
            List<PlantInfo> seeds = Seeds(m, stock);
            p.Cap("Crop");
            PlantInfo most = Most(seeds, stock, m);
            p.Row(VillagerIcons.Find("Cultivator"), "Auto", "", most != null ? most.Label : "No seeds", m.Seed.Length == 0, () => m.Choose("")).About = "Whatever has most seeds";
            foreach (PlantInfo i in seeds)
            {
                PlantInfo it = i;
                bool ok = PlantTable.GrowsIn(i, m.transform.position);
                Row r = p.Row(Picture(i), i.Label, "", ok ? Seeds(Count(stock, i)) : "Won't grow", m.Seed == i.SeedPrefab, () => { if (ok) m.Choose(it.SeedPrefab); });
                r.Grey = !ok;
            }
        }

        public static Amount Size(Parts p, AreaMarker m) =>
            p.Amount("Size", m.Radius, AreaMarker.SmallestRadius, m.LargestRadius, v => { if (PrivateArea.CheckAccess(m.transform.position)) m.SetRadius(v); }, v => $"{v:0} m");

        /// <summary>A field's compost: whether farmers spread it here, and how long what's there lasts.</summary>
        public static void Compost(Parts p, AreaMarker m)
        {
            if (!CompostBin.On || m.m_kind != AreaMarker.Kind.Field) return;
            bool on = m.FieldUsesCompost;
            int left = m.FieldCompost;
            if (on || left > 0) p.Fact("Compost", left > 0 ? $"{left} crops left" : "None spread", left > 0 ? KitLook.Good : KitLook.Needs);
            p.Check("Use compost", "", on, () => { if (PrivateArea.CheckAccess(m.transform.position)) m.SetFieldUsesCompost(!on); }).About = "Farmers spread it. Some crops then give 1 or 2 more";
        }

        public static void Works(Parts p, AreaMarker m) =>
            p.Check("Work here", "", !m.Paused, () => { if (PrivateArea.CheckAccess(m.transform.position)) m.SetPaused(!m.Paused); }).About = $"Off, {Worker(m).ToLowerInvariant()} leave it alone.";
    }
}
