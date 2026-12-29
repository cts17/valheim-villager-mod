using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Farm's own tabs: its settlement's fields, the animals and how many to keep, and what goes in the compost bin.
    /// </summary>
    internal partial class BuildingWindow
    {
        private const string Fields = "Fields", Herds = "Animals", Rot = "Compost";
        private const int KeepAtFirst = 50; // of something newly added to the compost list

        private static IEnumerable<string> FarmTabs => CompostBin.On ? new[] { Fields, Herds, Rot } : new[] { Fields, Herds };

        private void FarmTab(Page page, SettlementBanner stone)
        {
            if (m_tab == Rot) { CompostTab(page); return; }
            if (stone == null)
            {
                page.Body.Head(VillagerIcons.Building(RoleSign.Role.Farm), m_tab);
                page.Body.Text(UiKit.Col(KitLook.HexNeeds, "No settlement here"));
            }
            else if (m_tab == Fields) FieldsTab(page, stone);
            else AnimalsTab(page, stone);
        }

        // ---------- Fields ----------

        private void FieldsTab(Page page, SettlementBanner stone)
        {
            List<AreaMarker> fields = FieldCrops.Fields(stone);
            Parts b = page.Body, f = page.Foot;
            if (fields.Count == 0)
            {
                b.Head(VillagerIcons.Find("Cultivator"), "No fields yet");
                b.Text("Build a field gate in a fence");
                b.More("Only fields near enough to be loaded are listed.");
                return;
            }
            AreaMarker at = fields.Find(m => Id(m) == Pick) ?? fields[0];
            Pick = Id(at);
            Dictionary<string, int> stock = AreaParts.StockAt(at);
            foreach (AreaMarker m in fields)
            {
                PlantInfo crop = m.Seed.Length > 0 ? PlantTable.BySeed(m.Seed) : null;
                string bad = AreaParts.Trouble(m);
                FieldCrops.Count c = FieldCrops.Of(m);
                bool noSeeds = crop != null && AreaParts.Count(stock, crop) == 0 && c.Planted == 0;
                string right = m.Paused ? "Off" : bad.Length > 0 ? "Fence open" : noSeeds ? "No seeds" : c.Planted > 0 ? $"{c.Ripe}/{c.Planted} ripe" : "Empty";
                Line(page, Id(m), crop != null ? AreaParts.Picture(crop) : VillagerIcons.Find("Cultivator"), crop != null ? crop.Label : "Auto", right,
                    bad.Length > 0 || noSeeds ? KitLook.Needs : c.Ripe > 0 ? KitLook.Good : (Color?)null, SettlementPanel.FromStone(m.transform.position - stone.transform.position));
            }

            PlantInfo grows = at.Seed.Length > 0 ? PlantTable.BySeed(at.Seed) : null;
            FieldCrops.Count n = FieldCrops.Of(at);
            string trouble = AreaParts.Trouble(at);
            b.Head(grows != null ? AreaParts.Picture(grows) : VillagerIcons.Find("Cultivator"), grows != null ? grows.Label : "Auto", AreaParts.State(at));
            if (trouble.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, trouble));
            b.Fact("Where", SettlementPanel.FromStone(at.transform.position - stone.transform.position));
            b.Fact("Planted", n.Planted.ToString());
            b.Fact("Ripe", n.Ripe.ToString(), n.Ripe > 0 ? KitLook.Good : (Color?)null);
            AreaParts.Compost(b, at);
            AreaParts.Works(b, at);
            AreaParts.Grows(b, at);
            b.More("A new crop goes in as the old one is picked. Only fields near enough to be loaded are listed.");
            f.Small("Map\nShow the fields on the map", () => Away(() => SettlementPanel.OpenAreas(stone, AreaMarker.Kind.Field)));
        }

        private static string Id(AreaMarker m) => "f" + m.GetInstanceID();

        // ---------- Animals ----------

        private void AnimalsTab(Page page, SettlementBanner stone)
        {
            Dictionary<string, HerdLimit> own = HerdLimits.Own(stone);
            Dictionary<string, List<Character>> herds = KeeperJob.AnimalsAt(stone.transform.position, stone.Range).GroupBy(KeeperJob.KindOf).ToDictionary(g => g.Key, g => g.ToList());
            List<string> kinds = herds.Keys.Union(own.Keys).OrderBy(AreaWindow.Kind, StringComparer.CurrentCulture).ToList();
            Parts b = page.Body, f = page.Foot;
            if (kinds.Count == 0)
            {
                b.Head(VillagerIcons.Find("TrophyBoar"), "No animals yet");
                b.Text("Tame some, or fence a pen");
                return;
            }
            string at = kinds.Contains(Pick) ? Pick : kinds[0];
            Pick = at;
            foreach (string kind in kinds)
            {
                int count = herds.TryGetValue(kind, out List<Character> h) ? h.Count : 0;
                HerdLimit keep = HerdLimits.Of(stone, kind);
                Line(page, kind, KindIcon(kind), AreaWindow.Kind(kind), $"{count}/{keep.Max}", count > keep.Max ? KitLook.Needs : (Color?)null, own.ContainsKey(kind) ? "Set here" : null);
            }

            List<Character> all = herds.TryGetValue(at, out List<Character> x) ? x : new List<Character>();
            HerdLimit now = HerdLimits.Of(stone, at);
            int young = all.Count(c => c.GetComponent<Growup>() != null), hungry = all.Count(c => c.GetComponent<Tameable>() is Tameable t && t.IsHungry());
            b.Head(KindIcon(at), AreaWindow.Kind(at), $"{all.Count - young} grown, {young} young");
            b.Fact("Hungry", hungry == 0 ? "None" : hungry.ToString(), hungry == 0 ? KitLook.Good : KitLook.Needs);
            b.Space(4f);
            void Set(bool max, float v) { if (m_sign.CanEdit) HerdLimits.RequestSet(stone, at, max, Mathf.RoundToInt(v)); else Say(Ward); }
            if (KeeperJob.Butcherable(at)) b.Amount("Min", now.Min, 0f, HerdLimits.ServerMax, v => Set(false, v)).About = "Never butchered below this";
            b.Amount("Max", now.Max, 1f, Mathf.Max(1, HerdLimits.ServerMax), v => Set(true, v)).About = "They breed up to this. More become meat";
            b.More($"Young ones count too. The server allows up to {HerdLimits.ServerMax} of a kind.");
            if (own.ContainsKey(at))
                f.Small("Default\nBack to the server's numbers", () => { if (m_sign.CanEdit) HerdLimits.RequestClear(stone, at); else Say(Ward); });
        }

        private static Sprite KindIcon(string kind)
        {
            Character c = ZNetScene.instance.GetPrefab(kind) is GameObject go ? go.GetComponent<Character>() : null;
            return c != null ? UiKit.ItemIcon(AreaWindow.Trophy(c)) : null;
        }

        // ---------- Compost ----------

        private void ChangeRot(Action<Dictionary<string, int>> change)
        {
            Dictionary<string, int> d = VillagerConfig.ParseTargets(m_sign.TargetsText);
            change(d);
            if (!m_sign.SetList(d, RoleSign.Role.Farm)) Say(Ward);
        }

        private void CompostTab(Page page)
        {
            const string BinId = "bin";
            Settlement place = TableMeals.PlaceOf(m_sign);
            Dictionary<string, int> stock = place.Stock(), list = m_sign.ListOrDefault();
            CompostBin bin = CompostBin.Of(m_sign);
            CompostRules.Bin has = bin != null ? bin.Now : default;
            stock.TryGetValue(CompostItem.Prefab, out int made);
            int Held(string prefab) => stock.TryGetValue(prefab, out int n) ? n : 0;

            page.Find = "Find an item";
            List<string> all = list.Keys.Concat(stock.Keys.Where(CompostItem.MayRot)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(k => Finds(UiKit.ItemName(k))).OrderBy(UiKit.ItemName, StringComparer.CurrentCulture).ToList();
            if (Pick == null || (Pick != BinId && !all.Contains(Pick))) Pick = BinId;
            Line(page, BinId, VillagerIcons.Piece(CompostBin.PrefabName), "Compost bin", bin == null ? "Missing" : has.Ready > 0 ? $"{has.Ready} ready" : $"{has.Waiting}/{CompostBin.Holds}",
                bin == null ? KitLook.Needs : has.Ready > 0 ? KitLook.Good : (Color?)null);
            foreach (bool on in new[] { true, false })
            {
                List<string> some = all.Where(k => list.ContainsKey(k) == on).ToList();
                if (some.Count > 0) page.Left.Cap(on ? "To compost" : "In stock");
                foreach (string k in some) Line(page, k, UiKit.ItemIcon(k), UiKit.ItemName(k), on ? $"keep {Few(list[k])}" : Few(Held(k)));
            }

            Parts b = page.Body, f = page.Foot;
            if (Pick == BinId)
            {
                b.Head(VillagerIcons.Piece(CompostBin.PrefabName), "Compost bin", bin == null ? "Missing" : "");
                if (bin == null) b.Text(UiKit.Col(KitLook.HexNeeds, "Build one inside this Farm"));
                else
                {
                    b.Meter("Rotting", $"{has.Waiting}/{CompostBin.Holds}", Mathf.Clamp01(has.Waiting / (float)CompostBin.Holds), UiKit.Orange);
                    double left = CompostRules.Left(has, CompostBin.Clock, CompostBin.Per, CompostBin.Seconds);
                    b.Fact("Next", left >= 0 ? $"{Mathf.CeilToInt((float)left / 60f)} min" : $"Needs {CompostBin.Per - has.Waiting} more");
                    b.Fact("Ready", has.Ready.ToString(), has.Ready > 0 ? KitLook.Good : (Color?)null);
                }
                b.Fact("In stock", made.ToString());
                if (list.Count == 0) b.Text(UiKit.Col(KitLook.HexNeeds, "Nothing chosen to compost"));
                if (made >= VillagerConfig.CompostKept.Value) b.Text($"Enough made. Farmers wait below {VillagerConfig.CompostKept.Value}", true);
                b.More($"{CompostBin.Per} things make 1 compost, enough for {CompostBin.Covers} crops. A composted crop has a {VillagerConfig.CompostOneExtra.Value:0}% chance of one more, "
                    + $"{VillagerConfig.CompostTwoExtra.Value:0}% of two more. Turn it on for each field.");
                return;
            }

            string item = Pick;
            bool chosen = list.TryGetValue(item, out int keep);
            b.Head(UiKit.ItemIcon(item), UiKit.ItemName(item), $"{Held(item)} in stock");
            if (chosen)
            {
                Amount a = b.Amount("Keep", keep, 0f, Mathf.Max(200, keep), v => ChangeRot(d => { if (d.ContainsKey(item)) d[item] = Mathf.RoundToInt(v); }));
                a.Typed = 9999f;
                a.About = "Only what's over this rots";
                ItemDrop.ItemData it = UiKit.ItemData(item);
                int min = it != null ? StockControl.MinOf(place, it.m_shared.m_name) : 0;
                if (min > keep) b.Text(UiKit.Col(KitLook.HexNeeds, $"Stock tab min: {min}"));
                b.Fact("To compost", CompostRules.Surplus(Held(item), keep, min).ToString());
                f.Big("Remove", () => ChangeRot(d => d.Remove(item)));
            }
            else f.Big("Add", () => ChangeRot(d => { if (!d.ContainsKey(item)) d[item] = KeepAtFirst; }));
            b.More("Farmers put what's over the amount to keep in the bin.");
        }
    }
}
