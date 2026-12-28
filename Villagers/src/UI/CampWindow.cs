using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A work camp's own window, opened with E on the camp: who may come and what a trip needs, then everything found
    /// around it, each to bring home or leave. Anyone may look; only whoever built the camp may change it.
    /// </summary>
    internal class CampWindow : KitWindow<CampWindow>
    {
        private static readonly string[] KindIcons = { "CopperOre", "Wood", "Raspberry", "RawMeat", "Fish1" };
        private static readonly string[] KindCaps = { "Ore", "Wood", "Gathering", "Game", "Fish" };

        private class Found
        {
            public string Prefab;
            public int Kind;
            public float Ready, Full;
            public double NextAt;
            public readonly HashSet<string> From = new HashSet<string>();
            public string Id => Kind + ":" + Prefab;
        }

        private WorkCamp m_camp;
        private bool m_found;
        private int m_kind = -1;
        private string m_item;

        public static bool Open(WorkCamp camp)
        {
            if (camp == null || Player.m_localPlayer == null || !camp.IsValid) return false;
            return Open("VLG_Camp", "work camp's window", false, w => w.m_camp = camp) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_camp != null && m_camp.IsValid && Vector3.Distance(p.transform.position, m_camp.transform.position) < 12f;

        // ---------- what's here ----------

        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        /// <summary>Everything found around the camp, by kind then most first.</summary>
        private static List<Found> Gather(List<Expedition.Vein> veins)
        {
            double now = Now;
            var by = new Dictionary<string, Found>();
            foreach (Expedition.Vein v in veins)
            {
                v.Refill(now);
                Dictionary<string, float> full = v.Full ?? v.Ore;
                string src = v.Kind == Expedition.KindFish ? "the water here" : SourceName(v.Prefab);
                foreach (string item in v.Ore.Keys.Union(full.Keys))
                {
                    string key = v.Kind + ":" + item;
                    if (!by.TryGetValue(key, out Found f)) by[key] = f = new Found { Prefab = item, Kind = v.Kind };
                    v.Ore.TryGetValue(item, out float ready);
                    full.TryGetValue(item, out float most);
                    f.Ready += ready;
                    f.Full += Mathf.Max(most, ready);
                    if (src.Length > 0) f.From.Add(v.Kind == Expedition.KindGame && v.Count > 0 ? $"{src} ({v.Count} seen)" : src);
                    if (v.ReadyAt > now && (f.NextAt <= 0.0 || v.ReadyAt < f.NextAt)) f.NextAt = v.ReadyAt;
                }
            }
            return by.Values.OrderBy(f => f.Kind).ThenByDescending(f => f.Full).ToList();
        }

        private static string SourceName(int prefab)
        {
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            if (go == null) return "";
            Character c = go.GetComponent<Character>();
            if (c != null) return Localization.instance.Localize(c.m_name);
            Pickable p = go.GetComponent<Pickable>();
            if (p != null && p.m_overrideName.Length > 0) return Localization.instance.Localize(p.m_overrideName);
            HoverText ht = go.GetComponent<HoverText>();
            if (ht != null && ht.m_text.Length > 0) return Localization.instance.Localize(ht.m_text);
            return Utils.GetPrefabName(go);
        }

        // ---------- changes ----------

        private ZDO Z => m_camp.View.GetZDO();
        private int Kinds => Z.GetInt(Expedition.K_Kinds, 0);
        private bool Allows(int kind) => Kinds == 0 || (Kinds & (1 << kind)) != 0;

        private static void Say(string s) => Player.m_localPlayer?.Message(MessageHud.MessageType.Center, s);

        private bool Mine()
        {
            if (m_camp.MayChange(Player.m_localPlayer)) return true;
            Say("Only whoever built this camp can change it");
            return false;
        }

        private void ToggleKind(int kind)
        {
            if (!Mine()) return;
            int mask = (Kinds == 0 ? Expedition.AllKinds : Kinds) ^ (1 << kind);
            if (mask == 0) { Say("Keep one, or close the camp"); return; }
            m_camp.Change(z => z.Set(Expedition.K_Kinds, mask == Expedition.AllKinds ? 0 : mask));
        }

        private void ToggleItem(string prefab)
        {
            if (!Mine()) return;
            HashSet<string> skip = Expedition.Skipped(Z);
            if (!skip.Remove(prefab)) skip.Add(prefab);
            m_camp.Change(z => z.Set(Expedition.K_Skip, string.Join(",", skip.OrderBy(x => x))));
        }

        // ---------- the window ----------

        protected override void Describe(Page page)
        {
            ZDO z = Z;
            bool closed = z.GetBool(Expedition.K_Closed, false);
            List<Expedition.Vein> veins = Expedition.ParseVeins(z.GetString(Expedition.K_Veins, ""));
            List<Found> found = Gather(veins);
            page.Id = m_found ? "found" : "work";
            page.Icon = m_camp.PieceIcon;
            page.Title = "Work camp";
            page.Sub = $"In the {CampSources.BiomeName(m_camp.transform.position)}, {(closed ? UiKit.Col(KitLook.HexBad, "closed") : "open")}";
            page.Tab("Work", !m_found, () => { if (m_found) { ClearFind(); m_found = false; } });
            page.Tab("Found here", m_found, () => m_found = true, found.Count > 0 ? found.Count.ToString() : "");
            HashSet<string> skip = Expedition.Skipped(z), notYet = Expedition.NotYet(z);
            bool Unseen(Found f) => f.Kind == Expedition.KindOre && notYet.Contains(f.Prefab); // its builder hasn't picked any up yet
            if (m_found) FoundTab(page, found, skip, Unseen);
            else WorkTab(page, z, closed, veins, found, skip, Unseen);
        }

        private void WorkTab(Page page, ZDO z, bool closed, List<Expedition.Vein> veins, List<Found> found, HashSet<string> skip, System.Func<Found, bool> unseen)
        {
            bool mine = m_camp.MayChange(Player.m_localPlayer);
            var ready = new int[Expedition.KindCount];
            for (int k = 0; k < Expedition.KindCount; k++)
                ready[k] = Mathf.FloorToInt(found.Where(f => f.Kind == k && !skip.Contains(f.Prefab) && !unseen(f)).Sum(f => f.Ready));
            if (m_kind < 0) { m_kind = System.Array.FindIndex(ready, n => n > 0); if (m_kind < 0) m_kind = 0; }
            page.PickId = m_kind.ToString();
            page.Left.Cap("Workers");
            for (int i = 0; i < Expedition.KindCount; i++)
            {
                int k = i;
                bool on = Allows(k), set = Expedition.KindOn(k), any = found.Exists(f => f.Kind == k);
                Row r = page.Left.Row(UiKit.ItemIcon(KindIcons[k]), Expedition.KindWorkers[k], "", !set ? "Off" : !on ? "Off" : any ? $"{ready[k]} ready" : "None here", m_kind == k, () => m_kind = k);
                r.Grey = !set || !on || !any;
            }

            Expedition.Camp camp = Expedition.CampAt(m_camp.transform.position);
            Parts b = page.Body, f1 = page.Foot;
            string who = Expedition.KindWorkers[m_kind];
            bool lets = Allows(m_kind), cfg = Expedition.KindOn(m_kind);
            List<Found> here = found.Where(f => f.Kind == m_kind).ToList();
            b.Head(UiKit.ItemIcon(KindIcons[m_kind]), who, here.Count == 0 ? "None" : $"{ready[m_kind]} ready");
            if (!Expedition.On) b.Text(UiKit.Col(KitLook.HexBad, "Trips are off here"));
            else if (!cfg) b.Text(UiKit.Col(KitLook.HexBad, "Off on this server"));
            if (here.Count > 0)
            {
                var c = new Cost { Label = "Finds" };
                foreach (Found f in here.Take(4))
                    c.Needs.Add(new Need { Icon = UiKit.ItemIcon(f.Prefab), Name = UiKit.ItemName(f.Prefab), Count = skip.Contains(f.Prefab) ? "Left" : Mathf.FloorToInt(f.Ready).ToString(), Short = skip.Contains(f.Prefab) || unseen(f) });
                b.Add(c);
            }
            if (m_kind == Expedition.KindOre && z.GetBool(Expedition.K_Crypt, false)) { b.Fact("Crypt iron", $"{VillagerConfig.ExpeditionCryptIron.Value:0} each"); b.More("Crypt nearby: scrap iron"); }
            if (!closed && camp != null && camp.Waiting.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, VillagerPanel.Sure(camp.Waiting) + "."));
            foreach (string need in Expedition.NeedsOf(z, veins)) b.Text(VillagerPanel.Sure(need) + ".");
            b.Fact("Here", camp != null && camp.Miners > 0 ? camp.Miners.ToString() : "Nobody");
            if (camp != null && camp.Miners > 0) b.Fact("Next back", $"In {Mathf.CeilToInt(Mathf.Max(0f, camp.NextBack))} min");
            b.Check($"Allow {who.ToLowerInvariant()}", "", lets, () => ToggleKind(m_kind)).Grey = !mine || !cfg;
            if (!mine) b.Text("Builder only", true);
            f1.Big(closed ? "Open camp" : "Close camp", () => { if (Mine()) m_camp.Change(x => x.Set(Expedition.K_Closed, !closed)); }, mine);
            f1.Small("Rescan", () => { if (Mine()) m_camp.ScanNow(); }, mine);
        }

        private void FoundTab(Page page, List<Found> found, HashSet<string> skip, System.Func<Found, bool> unseen)
        {
            bool mine = m_camp.MayChange(Player.m_localPlayer);
            Parts b = page.Body;
            if (found.Count > 8) page.Find = "Find an item";
            List<Found> shown = found.Where(f => found.Count <= 8 || Finds(UiKit.ItemName(f.Prefab))).ToList();
            Found at = shown.Find(f => f.Id == m_item) ?? shown.FirstOrDefault();
            m_item = at?.Id;
            page.PickId = m_item ?? "";
            int cap = -1;
            foreach (Found x in shown)
            {
                Found f = x;
                if (f.Kind != cap) page.Left.Cap(KindCaps[cap = f.Kind]);
                bool left = skip.Contains(f.Prefab);
                Row r = page.Left.Row(UiKit.ItemIcon(f.Prefab), UiKit.ItemName(f.Prefab), "", left ? "Left" : Mathf.FloorToInt(f.Ready).ToString(), f == at, () => m_item = f.Id);
                r.Grey = left || unseen(f) || !Allows(f.Kind);
            }
            if (at == null)
            {
                b.Head(m_camp.PieceIcon, found.Count == 0 ? "Nothing here yet" : "No match", "");
                if (found.Count == 0) { b.Text($"Nothing within {VillagerConfig.ExpeditionCampRadius.Value:0} m"); b.More("Changed something? Rescan"); }
                return;
            }
            bool leave = skip.Contains(at.Prefab);
            b.Head(UiKit.ItemIcon(at.Prefab), UiKit.ItemName(at.Prefab), $"{KindCaps[at.Kind]}, about {at.Ready:0} ready");
            if (at.From.Count > 0) b.Fact("From", string.Join(", ", at.From.Take(4)));
            if (unseen(at)) b.Text(UiKit.Col(KitLook.HexNeeds, mine ? "Pick one up first" : "Its builder must pick one up first"));
            if (!Allows(at.Kind)) b.Text(UiKit.Col(KitLook.HexNeeds, $"{Expedition.KindWorkers[at.Kind]} are off"));
            if (at.Full > at.Ready + 0.5f) b.Fact("Regrown", at.Full.ToString("0"));
            if (at.NextAt > Now) b.Fact(at.Kind == Expedition.KindFish ? "More fish" : "More grows back", $"In {Mathf.Max(1f, (float)(at.NextAt - Now) / 60f):0} min");
            Check home = b.Check("Collect", "", !leave, () => ToggleItem(at.Prefab));
            home.Grey = !mine;
            if (!mine) b.Text("Builder only", true);
        }
    }
}
