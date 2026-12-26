using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A work camp's own window, opened with E on the camp, as a building sign's is:
    ///  - open or closed, and "Look again" (count what's around it now);
    ///  - the five kinds of work (ore, wood, gathering, game, fish), lit for each kind it serves; click to turn one off or on;
    ///  - everything found around it, an item slot each with how much is ready: click one to leave it where it is
    ///    (greyed) or bring it again. Hover for where it comes from and when it grows back;
    ///  - what trips here take (guards, armor, an item, a drakkar), and what your settlement is still short of.
    /// Anyone may look; only whoever built the camp may change it.
    /// </summary>
    internal class CampWindow : UiWindow<CampWindow>
    {
        private const float W = 820f, Pad = 30f, Slot = 56f, Gap = 8f, NeedH = 24f, WaitH = 44f;
        private static readonly string[] KindIcons = { "CopperOre", "Wood", "Raspberry", "RawMeat", "Fish1" };
        private const int PerRow = 11;

        private class Found
        {
            public string Prefab;
            public int Kind;
            public float Ready, Full;
            public double NextAt;
            public readonly HashSet<string> From = new HashSet<string>();
        }

        private WorkCamp m_camp;
        private Text m_title, m_facts, m_empty;
        private Button m_open;
        private readonly List<UiKit.IconButton> m_kinds = new List<UiKit.IconButton>();
        private readonly List<Text> m_kindCounts = new List<Text>();
        private readonly List<GameSlot> m_slots = new List<GameSlot>();
        private List<Found> m_found = new List<Found>();
        private string m_builtFor = "";
        private float m_refreshAt;
        private List<string> m_needs = new List<string>(); // a line for each biome that takes guards
        private Text m_waiting;

        public static bool Open(WorkCamp camp)
        {
            if (camp == null || Player.m_localPlayer == null || !camp.IsValid) return false;
            List<Found> found = Gather(camp);
            int rows = Mathf.Max(1, Mathf.CeilToInt(found.Count / (float)PerRow));
            List<string> needs = NeedsOf(camp);
            float h = 330f + rows * (Slot + Gap) + NeedsHeight(needs);
            return Show("VLG_CampWindow", W, h, "work camp window", w => { w.m_camp = camp; w.m_found = found; w.m_needs = needs; }) != null;
        }

        private static List<string> NeedsOf(WorkCamp camp)
        {
            ZDO z = camp.View.GetZDO();
            return Expedition.NeedsOf(z, Expedition.ParseVeins(z.GetString(Expedition.K_Veins, "")));
        }

        private static float NeedsHeight(List<string> needs) => needs.Count == 0 ? 0f : needs.Count * NeedH + WaitH + 8f;

        protected override bool StillWanted(Player p) =>
            m_camp != null && m_camp.IsValid && Vector3.Distance(p.transform.position, m_camp.transform.position) < 12f;

        /// <summary>Everything found around the camp, by kind then most first.</summary>
        private static List<Found> Gather(WorkCamp camp)
        {
            ZDO z = camp.View.GetZDO();
            double now = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
            var by = new Dictionary<string, Found>();
            foreach (Expedition.Vein v in Expedition.ParseVeins(z.GetString(Expedition.K_Veins, "")))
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

        private static string Signature(List<Found> list, List<string> needs) =>
            string.Join(",", list.Select(f => f.Kind + f.Prefab)) + "|" + string.Join("|", needs);

        protected override void Build()
        {
            Transform t = transform;
            m_builtFor = Signature(m_found, m_needs);
            m_kinds.Clear(); m_kindCounts.Clear(); m_slots.Clear();

            // The heading: the camp's icon, its name, and open or closed.
            UiKit.Inset(t, Pad, 22f, 64f, 64f, 0.5f);
            Image icon = UiKit.Icon(t, m_camp.PieceIcon, Pad + 6f, 28f, 52f);
            icon.gameObject.SetActive(m_camp.PieceIcon != null);
            m_title = UiKit.Title(t, "Work camp", Pad + 80f, 20f, W - 2f * Pad - 80f - 300f, false);
            m_title.color = UiKit.Orange;
            m_facts = UiKit.Label(t, "", Pad + 80f, 58f, W - 2f * Pad - 80f - 300f, 28f, UiKit.SizeSmall);
            m_facts.color = UiKit.Dim;
            Button again = UiKit.Btn(t, "Look again", W - Pad - 290f, 30f, 140f, 40f, () =>
            {
                if (!Mine()) return;
                WorkCamp c = m_camp;
                c.ScanNow();
                Close();
                Open(c);
            }, UiKit.SizeSmall);
            UiKit.Hint(again, "Count the ore, trees, plants, animals and fish around the camp now");
            m_open = UiKit.Btn(t, "", W - Pad - 140f, 30f, 140f, 40f, () =>
            {
                if (!Mine()) return;
                m_camp.Change(z => z.Set(Expedition.K_Closed, !z.GetBool(Expedition.K_Closed, false)));
                Refresh();
            }, UiKit.SizeSmall);
            UiKit.Hint(m_open, "A closed camp gets no trips");
            UiKit.Divider(t, Pad, 98f, W - 2f * Pad);

            // The kinds of work it serves.
            float y = 112f;
            UiKit.Label(t, "Work", Pad, y + 14f, 70f, 28f, UiKit.SizeBody).color = UiKit.Dim;
            for (int k = 0; k < Expedition.KindCount; k++)
            {
                int kind = k;
                float x = Pad + 70f + k * 138f;
                var ib = new UiKit.IconButton(t, UiKit.ItemIcon(KindIcons[k]), Expedition.KindNames[k], x, y, 56f, 56f, () => ToggleKind(kind), "", UiKit.SizeSmall);
                m_kinds.Add(ib);
                Text n = UiKit.Label(t, "", x + 62f, y + 4f, 74f, 50f, UiKit.SizeSmall);
                m_kindCounts.Add(n);
            }
            y += 56f + 16f;
            UiKit.Divider(t, Pad, y, W - 2f * Pad);
            y += 12f;

            // What trips here take, and what's missing.
            m_waiting = null;
            if (m_needs.Count > 0)
            {
                foreach (string need in m_needs)
                {
                    UiKit.Label(t, need, Pad, y, W - 2f * Pad, NeedH, UiKit.SizeSmall);
                    y += NeedH;
                }
                m_waiting = UiKit.Label(t, "", Pad, y, W - 2f * Pad, WaitH, UiKit.SizeSmall);
                m_waiting.color = UiKit.Orange;
                y += WaitH + 8f;
            }

            // What's here.
            UiKit.Label(t, "Found here", Pad, y, 300f, 26f, UiKit.SizeBody).color = UiKit.Dim;
            Text hint = UiKit.Label(t, "Click an item to leave it where it is", Pad + 300f, y, W - 2f * Pad - 300f, 26f, UiKit.SizeSmall);
            hint.color = UiKit.Dim;
            hint.alignment = TextAnchor.MiddleRight;
            y += 32f;
            m_empty = UiKit.Label(t, "Nothing counted yet: no ore, trees, plants that grow back, animals or fishing water within "
                + VillagerConfig.ExpeditionCampRadius.Value.ToString("0") + " m", Pad, y + 8f, W - 2f * Pad, 40f, UiKit.SizeSmall);
            m_empty.color = UiKit.Dim;
            m_empty.gameObject.SetActive(m_found.Count == 0);
            for (int i = 0; i < m_found.Count; i++)
            {
                Found f = m_found[i];
                float x = Pad + (i % PerRow) * (Slot + Gap);
                float sy = y + (i / PerRow) * (Slot + Gap);
                GameSlot s = GameSlot.Make(t, x, sy, Slot);
                string prefab = f.Prefab;
                s.AsButton(() => ToggleItem(prefab));
                m_slots.Add(s);
            }
            Refresh();
        }

        private bool Mine()
        {
            Player p = Player.m_localPlayer;
            if (m_camp.MayChange(p)) return true;
            p?.Message(MessageHud.MessageType.Center, "Only whoever built this camp can change it");
            return false;
        }

        private int Kinds => m_camp.View.GetZDO().GetInt(Expedition.K_Kinds, 0);
        private bool Allows(int kind) => Kinds == 0 || (Kinds & (1 << kind)) != 0;

        private void ToggleKind(int kind)
        {
            if (!Mine()) return;
            int mask = Kinds == 0 ? Expedition.AllKinds : Kinds;
            mask ^= 1 << kind;
            if (mask == 0)
            {
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "A camp serves one kind of work at least: close it instead");
                return;
            }
            m_camp.Change(z => z.Set(Expedition.K_Kinds, mask == Expedition.AllKinds ? 0 : mask));
            Refresh();
        }

        private void ToggleItem(string prefab)
        {
            if (!Mine()) return;
            HashSet<string> skip = Expedition.Skipped(m_camp.View.GetZDO());
            if (!skip.Remove(prefab)) skip.Add(prefab);
            m_camp.Change(z => z.Set(Expedition.K_Skip, string.Join(",", skip.OrderBy(x => x))));
            Refresh();
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            List<Found> now = Gather(m_camp);
            if (Signature(now, NeedsOf(m_camp)) != m_builtFor)
            {
                // other things found (a scan, a tree used up): built again
                WorkCamp c = m_camp;
                Close();
                Open(c);
                return;
            }
            m_found = now;
            Refresh();
        }

        private void Refresh()
        {
            m_refreshAt = Time.time + 1f;
            if (m_camp == null || !m_camp.IsValid) return;
            ZDO z = m_camp.View.GetZDO();
            bool closed = z.GetBool(Expedition.K_Closed, false);
            bool mine = m_camp.MayChange(Player.m_localPlayer);
            HashSet<string> skip = Expedition.Skipped(z), notYet = Expedition.NotYet(z);
            bool Find(Found f) => f.Kind == Expedition.KindOre && notYet.Contains(f.Prefab); // its builder hasn't picked any up yet
            double now = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

            m_title.text = closed ? $"Work camp  <color={UiKit.HexRed}>closed</color>" : "Work camp";
            m_open.GetComponentInChildren<Text>().text = closed ? "Open" : "Close";
            UiKit.Greyed(m_open, !mine);
            Expedition.Camp camp = Expedition.Camps.FirstOrDefault(c => (c.Pos - m_camp.transform.position).sqrMagnitude < 4f);
            string away = camp != null && camp.Miners > 0
                ? $"{camp.Miners} worker{(camp.Miners == 1 ? "" : "s")} here, the next back in {Mathf.Max(0f, camp.NextBack):0} min"
                : "Nobody here now";
            if (m_waiting != null)
                m_waiting.text = closed || camp == null || camp.Waiting.Length == 0 ? ""
                    : char.ToUpperInvariant(camp.Waiting[0]) + camp.Waiting.Substring(1);
            m_facts.text = $"{CampSources.BiomeName(m_camp.transform.position)}   {away}";

            for (int k = 0; k < Expedition.KindCount; k++)
            {
                bool on = Allows(k);
                bool cfg = Expedition.KindOn(k);
                m_kinds[k].Dim(!on || !cfg);
                UiKit.SetTabSelected(m_kinds[k].B, on && cfg);
                float ready = m_found.Where(f => f.Kind == k && !skip.Contains(f.Prefab) && !Find(f)).Sum(f => f.Ready);
                int items = m_found.Count(f => f.Kind == k);
                m_kindCounts[k].text = items == 0 ? $"<color={UiKit.HexDim}>none</color>" : $"{ready:0}\n<color={UiKit.HexDim}>ready</color>";
                m_kinds[k].Hint.Text = $"{Expedition.KindWorkers[k]}: {(cfg ? on ? "come here" : "kept away" : "trips are off in the settings")}"
                    + (mine && cfg ? $"\nClick to {(on ? "keep them away" : "let them come")}" : "");
            }

            for (int i = 0; i < m_slots.Count && i < m_found.Count; i++)
            {
                Found f = m_found[i];
                GameSlot s = m_slots[i];
                bool left = skip.Contains(f.Prefab);
                s.SetItem(UiKit.ItemIcon(f.Prefab), f.Ready >= 1f ? Mathf.FloorToInt(f.Ready).ToString() : "0", "", -1f, Color.white);
                s.Dim(left || Find(f) || !Allows(f.Kind));
                string grows = f.NextAt > now ? $"\n{(f.Kind == Expedition.KindFish ? "More fish" : "More grows back")} in {Mathf.Max(1f, (float)(f.NextAt - now) / 60f):0} min" : "";
                string full = f.Full > f.Ready + 0.5f ? $" of {f.Full:0}" : "";
                string from = f.From.Count > 0 ? "\nFrom " + string.Join(", ", f.From.Take(4)) + (f.From.Count > 4 ? "..." : "") : "";
                string state = left ? $"\n<color={UiKit.HexRed}>Left where it is</color>" : !Allows(f.Kind) ? $"\n<color={UiKit.HexDim}>{Expedition.KindWorkers[f.Kind]} are kept away</color>"
                    : Find(f) ? $"\n<color={UiKit.HexRed}>{(mine ? "Pick some up yourself first" : "Whoever built this camp has to pick some up first")}</color>" : "";
                s.Tip(UiKit.ItemName(f.Prefab), $"About {f.Ready:0}{full} ready ({Expedition.KindNames[f.Kind]}){grows}{from}{state}"
                    + (mine ? $"\nClick to {(left ? "bring it again" : "leave it")}" : ""));
            }
        }
    }
}
