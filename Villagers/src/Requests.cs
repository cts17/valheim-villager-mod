using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    internal enum RequestKind { Gear = 0, Food = 1, Mead = 2 }

    /// <summary>One thing a villager asks for: who, from whom (the kind), what, why, how pressing, and since when.</summary>
    internal class VillagerRequest
    {
        public Villager From;
        public RequestKind Kind;
        public string What = "";   // tool:axe, tool:pickaxe, armor:Helmet, upgrade:SwordBronze, food, mead:heal, mead:Fire
        public string Why = "";
        public long Since;         // world time, ticks
        public int Urgency;

        public string Key => Requests.KeyOf(From, Kind);

        public static string WorkerName(RequestKind k) =>
            k == RequestKind.Gear ? "Blacksmith or Tanner" : k == RequestKind.Food ? "Cook" : "Brewer or Apothecary";

        public float MinutesWaiting => Mathf.Max(0f, (Orders.Now - Since) / (float)TimeSpan.TicksPerMinute);

        /// <summary>True for an item that fills this request (nothing fills an upgrade: the Blacksmith does it at the villager).</summary>
        public bool Matches(ItemDrop.ItemData it)
        {
            if (it == null || it.m_equipped) return false;
            ItemDrop.ItemData.SharedData sh = it.m_shared;
            if (What.StartsWith(Armory.BetterPrefix)) return Armory.MatchesBetter(What, it); // from the armory
            // with a version chosen for the Blacksmith, only that version fills it.
            string chosen = GearChoice.Of(From, What);
            if (chosen.Length > 0) return ItemUtil.PrefabName(it) == chosen;
            if (What == "tool:axe") return sh.m_skillType == Skills.SkillType.Axes;
            if (What == "tool:pickaxe") return sh.m_skillType == Skills.SkillType.Pickaxes;
            if (What.StartsWith("armor:"))
                return Enum.TryParse(What.Substring(6), out ItemDrop.ItemData.ItemType t) && sh.m_itemType == t;
            if (What == "food") return ItemUtil.IsFood(it);
            if (What.StartsWith("ammo:")) return Villager.IsAmmoFor(it, What.Substring(5)); // arrows or bolts
            if (What.StartsWith("item:")) return ItemUtil.PrefabName(it) == What.Substring(5); // a quick slot to fill
            if (What.StartsWith("mead:"))
            {
                if (!(sh.m_consumeStatusEffect is SE_Stats se)) return false;
                string m = What.Substring(5);
                if (m == "heal") return VillagerFood.Heals(se);
                return Enum.TryParse(m, out HitData.DamageType d) && VillagerFood.Resists(se, d);
            }
            return false;
        }

        public string Label
        {
            get
            {
                switch (What)
                {
                    case "tool:axe": return "an axe";
                    case "tool:pickaxe": return "a pickaxe";
                    case "armor:Helmet": return "a helmet";
                    case "armor:Chest": return "chest armor";
                    case "armor:Legs": return "leg armor";
                    case "food": return "a meal";
                    case "mead:heal": return "a healing mead";
                }
                if (Armory.ParseBetter(What, out ItemDrop.ItemData.ItemType better, out _)) return "a stronger " + Armory.SlotLabel(better) + " from the armory";
                if (What.StartsWith("upgrade:")) return "an upgrade for their " + Requests.ItemName(What.Substring(8));
                if (What.StartsWith("ammo:")) return Villager.AmmoLabel(What.Substring(5));
                if (What.StartsWith("item:")) return Requests.ItemName(What.Substring(5)) + " for a quick slot";
                if (What.StartsWith("mead:")) return "a mead against " + What.Substring(5).ToLowerInvariant();
                if (What.StartsWith("armor:")) return What.Substring(6).ToLowerInvariant() + " armor";
                return What;
            }
        }
    }

    /// <summary>
    /// Villagers' requests ("missions") for the settlement's Blacksmith (new or upgraded gear), Cook (food) and
    /// Brewer (meads). Idea from VillagePlebs (MIT), written fresh here.
    /// - Whoever runs a working villager looks at it every 20 s and writes what it needs on the villager (one request per
    ///   kind at most), so every game sees the same list.
    /// - The worker of that kind serves the requests from the top: the order you set in the settlement panel's Requests tab
    ///   first, then the rest by how pressing they are (no tool to work with, hungry, a guard with no healing mead...) and
    ///   how long they've waited. The order you set is kept on the settlement banner.
    /// - Food, meads and tools or armor that are already in the chests are carried to the villager. The Blacksmith makes or
    ///   upgrades what isn't there; the Brewer brews the requested meads first.
    /// </summary>
    internal static class Requests
    {
        private static readonly int K_Req = "vlg_req".GetStableHashCode();
        private static readonly int K_Pins = "vlg_req_pins".GetStableHashCode();
        private static readonly int K_Approved = "vlg_req_ok".GetStableHashCode(); // on the villager who asks
        public const string ApproveRpc = "VLG_Approve";

        private class Parsed { public string Raw; public List<VillagerRequest> List; }
        private static readonly Dictionary<ZDOID, Parsed> s_cache = new Dictionary<ZDOID, Parsed>();
        private static readonly Dictionary<string, KeyValuePair<string, float>> s_onIt = new Dictionary<string, KeyValuePair<string, float>>();

        internal static void ResetWorld()
        {
            s_cache.Clear();
            s_onIt.Clear();
        }

        /// <summary>
        /// The villager's lasting id, so the order you set holds when the world is loaded again (the game gives every object a
        /// new id then). For the moment before one just hired has it, the game's own id.
        /// </summary>
        internal static string KeyOf(Villager v, RequestKind k)
        {
            if (v == null || !v.IsValid) return "";
            long uid = v.Zdo.GetLong(TombReclaim.K_Uid, 0L);
            return uid != 0L ? $"{uid}/{(int)k}" : $"{v.Zdo.m_uid.UserID}:{v.Zdo.m_uid.ID}/{(int)k}";
        }

        internal static string ItemName(string prefab)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d ? Loc.Of(d.m_itemData.m_shared.m_name) : prefab;
        }

        // ---------- reading ----------

        /// <summary>The requests this villager has posted.</summary>
        internal static List<VillagerRequest> Of(Villager v)
        {
            if (v == null || !v.IsValid) return new List<VillagerRequest>();
            string raw = v.Zdo.GetString(K_Req, "");
            ZDOID id = v.Zdo.m_uid;
            if (s_cache.TryGetValue(id, out Parsed p) && p.Raw == raw)
            {
                foreach (VillagerRequest r in p.List) r.From = v;
                return p.List;
            }
            p = new Parsed { Raw = raw, List = Parse(v, raw) };
            s_cache[id] = p;
            return p.List;
        }

        private static List<VillagerRequest> Parse(Villager v, string raw)
        {
            var list = new List<VillagerRequest>();
            if (raw.Length == 0) return list;
            foreach (string line in raw.Split('\n'))
            {
                string[] f = line.Split('|');
                if (f.Length < 5 || !int.TryParse(f[0], out int k)) continue;
                long.TryParse(f[3], out long since);
                int.TryParse(f[4], out int urg);
                list.Add(new VillagerRequest { From = v, Kind = (RequestKind)k, What = f[1], Why = f[2], Since = since, Urgency = urg });
            }
            return list;
        }

        private static string Write(IEnumerable<VillagerRequest> list) =>
            string.Join("\n", list.Select(r => $"{(int)r.Kind}|{r.What}|{r.Why.Replace('|', '/').Replace('\n', ' ')}|{r.Since}|{r.Urgency}"));

        /// <summary>True while the villager still asks for this.</summary>
        internal static bool StillWants(VillagerRequest r) =>
            r != null && r.From && Of(r.From).Any(x => x.Kind == r.Kind && x.What == r.What);

        /// <summary>The villagers a settlement serves: inside its area, or living there.</summary>
        internal static IEnumerable<Villager> Around(Vector3 center, float radius) =>
            Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild
                && (Vector3.Distance(v.transform.position, center) <= radius || (v.HasHome && Vector3.Distance(v.HomePos, center) < 3f)));

        /// <summary>The open requests of one kind in a settlement, in the order they get served.</summary>
        internal static List<VillagerRequest> Ranked(Vector3 center, float radius, RequestKind kind)
        {
            var list = new List<VillagerRequest>();
            if (!VillagerConfig.VillagerRequests.Value) return list;
            foreach (Villager v in Around(center, radius))
                foreach (VillagerRequest r in Of(v))
                    if (r.Kind == kind) list.Add(r);
            if (list.Count < 2) return list;
            List<string> pins = Pins(SettlementBanner.FindCovering(center));
            return list
                .OrderBy(r => { int i = pins.IndexOf(r.Key); return i < 0 ? int.MaxValue : i; })
                .ThenByDescending(r => r.Urgency + Mathf.Min(60f, r.MinutesWaiting))
                .ThenBy(r => r.Since)
                .ToList();
        }

        // ---------- approving ----------

        private static string ApprovalKey(VillagerRequest r) => ApprovalRules.Key((int)r.Kind, r.What, r.Why);

        /// <summary>
        /// Whether something new has to be approved for this request: anything, while the settlement's default crafts are off.
        /// What's only handed out of the armory's stock never waits. With a Tavern menu the cook makes what's on that, so food has nothing to approve.
        /// </summary>
        internal static bool NeedsApproval(Settlement s, VillagerRequest r) =>
            !(r.Kind == RequestKind.Food && KeepLists.TavernMenu(s) != null) && !r.What.StartsWith(Armory.BetterPrefix) && !StockControl.Defaults(s);

        /// <summary>A player pressed Approve on it.</summary>
        internal static bool IsApproved(VillagerRequest r) =>
            r.From != null && r.From.IsValid && ApprovalRules.Has(r.From.Zdo.GetString(K_Approved, ""), ApprovalKey(r));

        /// <summary>Crafters may make something for this request.</summary>
        internal static bool MayMakeFor(Settlement s, VillagerRequest r) => !NeedsApproval(s, r) || IsApproved(r);

        /// <summary>What idle crafters say while requests wait.</summary>
        internal static string WaitingText(int n) =>
            $"{n} request{(n == 1 ? " waits" : "s wait")} for you, on the settlement's Requests tab";

        internal static void Approve(VillagerRequest r, bool on)
        {
            if (r.From == null || !r.From.IsValid) return;
            r.From.m_nview.InvokeRPC(ApproveRpc, ApprovalKey(r), on);
        }

        /// <summary>On the game that runs the villager.</summary>
        internal static void RPC_Approve(Villager v, string key, bool on)
        {
            if (!v.IsRunHere || string.IsNullOrEmpty(key) || key.IndexOf('|') < 0) return;
            v.Zdo.Set(K_Approved, ApprovalRules.Set(v.Zdo.GetString(K_Approved, ""), key, on));
        }

        // ---------- who is on it (this game only) ----------

        internal static void OnIt(VillagerRequest r, string worker) => s_onIt[r.Key] = new KeyValuePair<string, float>(worker, Time.time);

        internal static string WhoIsOnIt(VillagerRequest r) =>
            s_onIt.TryGetValue(r.Key, out var kv) && Time.time - kv.Value < 15f ? kv.Key : null;

        // ---------- posting (on the game that runs the villager) ----------

        /// <summary>Every 20 s from the villager's slow tick: works out what it needs and posts it.</summary>
        internal static void OwnerTick(Villager v)
        {
            v.m_reqTimer -= 1f;
            if (v.m_reqTimer > 0f) return;
            v.m_reqTimer = 20f;
            string old = v.Zdo.GetString(K_Req, "");
            List<VillagerRequest> want = VillagerConfig.VillagerRequests.Value && v.CurrentMode == Villager.Mode.Work && v.PackReady && !v.IsDown
                ? Needs(v) : new List<VillagerRequest>();
            // a follower or a waiting villager still asks for arrows, so the Tanner has them ready when it's home
            if (VillagerConfig.VillagerRequests.Value && v.CurrentMode != Villager.Mode.Work && v.CurrentMode != Villager.Mode.Wild && v.PackReady && !v.IsDown)
            {
                string ammo = v.AmmoNeed(out int have);
                if (ammo != null)
                    want.Add(new VillagerRequest { From = v, Kind = RequestKind.Gear, What = ammo, Why = have == 0 ? "out of them" : $"only {have} left",
                        Since = Orders.Now, Urgency = have == 0 ? 260 : 160 });
            }
            // A request that stays keeps the time it was first posted.
            List<VillagerRequest> before = Parse(v, old);
            foreach (VillagerRequest r in want)
            {
                VillagerRequest same = before.FirstOrDefault(b => b.Kind == r.Kind && b.What == r.What);
                if (same != null) r.Since = same.Since;
            }
            string now = Write(want);
            if (now != old) v.Zdo.Set(K_Req, now);
            // an approval goes once its request is filled; one who's away from work asks for less, which fills nothing
            string ok = v.Zdo.GetString(K_Approved, "");
            if (ok.Length > 0 && VillagerConfig.VillagerRequests.Value && v.CurrentMode == Villager.Mode.Work && v.PackReady && !v.IsDown)
            {
                string kept = ApprovalRules.Keep(ok, want.Select(ApprovalKey).ToList());
                if (kept != ok) v.Zdo.Set(K_Approved, kept);
            }
        }

        private static readonly ItemDrop.ItemData.ItemType[] s_armor =
            { ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest, ItemDrop.ItemData.ItemType.Legs };

        private static List<VillagerRequest> Needs(Villager v)
        {
            var list = new List<VillagerRequest>();
            long now = Orders.Now;
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            List<Villager.JobType> jobs = v.JobList;
            void Add(RequestKind k, string what, string why, int urgency) =>
                list.Add(new VillagerRequest { From = v, Kind = k, What = what, Why = why, Since = now, Urgency = urgency });

            // Gear, from the Blacksmith: a missing work tool, then a missing piece of armor, then an upgrade.
            // arrows for a bow (or bolts for a crossbow) come first: an archer without them can't do its part
            string ammoNeed = v.AmmoNeed(out int ammoHave);
            if (ammoNeed != null)
                Add(RequestKind.Gear, ammoNeed, ammoHave == 0 ? "out of them" : $"only {ammoHave} left", ammoHave == 0 ? 260 : 160);
            if (ammoNeed == null && !v.Holds(Villager.JobType.Blacksmith) && !v.Holds(Villager.JobType.Tanner)) // the crafters make their own
            {
                if (VillagerConfig.BlacksmithMakesGear.Value)
                {
                    if (jobs.Contains(Villager.JobType.Woodcutter) && !items.Any(it => it.m_shared.m_skillType == Skills.SkillType.Axes))
                        Add(RequestKind.Gear, "tool:axe", "can't chop wood without one", 300);
                    else if (jobs.Contains(Villager.JobType.Miner) && !items.Any(it => it.m_shared.m_skillType == Skills.SkillType.Pickaxes))
                        Add(RequestKind.Gear, "tool:pickaxe", "can't mine without one", 300);
                    else
                    {
                        foreach (ItemDrop.ItemData.ItemType slot in s_armor)
                        {
                            if (items.Any(it => it.m_shared.m_itemType == slot)) continue;
                            Add(RequestKind.Gear, "armor:" + slot, "has none", jobs.Contains(Villager.JobType.Guard) ? 200 : 150);
                            break;
                        }
                    }
                }
                if (list.Count == 0 && VillagerConfig.BlacksmithMakesGear.Value) // for the job they help with, when nothing else is wanted
                {
                    int help = v.Shifts.Help;
                    if (help == ShiftRules.Woodcutter && !items.Any(it => it.m_shared.m_skillType == Skills.SkillType.Axes))
                        Add(RequestKind.Gear, "tool:axe", "would help chop wood", 105);
                    else if (help == ShiftRules.Miner && !items.Any(it => it.m_shared.m_skillType == Skills.SkillType.Pickaxes))
                        Add(RequestKind.Gear, "tool:pickaxe", "would help mine", 105);
                }
                if (list.Count == 0)
                {
                    string better = Armory.BetterWanted(v, items);
                    if (better != null) Add(RequestKind.Gear, better, "the armory keeps a stronger one", jobs.Contains(Villager.JobType.Guard) ? 130 : 110);
                }
                if (list.Count == 0 && VillagerConfig.BlacksmithUpgrades.Value)
                {
                    ItemDrop.ItemData up = items
                        .Where(it => it.m_equipped && it.m_quality < it.m_shared.m_maxQuality)
                        .Where(it => { Recipe r = CraftUtil.RecipeFor(ItemUtil.PrefabName(it)); return r != null && KnownRecipes.Knows(v.OwnerId, r); })
                        .OrderBy(it => it.m_quality).FirstOrDefault();
                    if (up != null)
                        Add(RequestKind.Gear, "upgrade:" + ItemUtil.PrefabName(up), ApprovalRules.UpgradeWhy(up.m_quality), 100);
                }
            }

            // a food or mead you put in their quick slots that they've run out of, by name.
            string quickFood = !v.Holds(Villager.JobType.Cook) ? QuickSlots.Missing(v, v.Pack, true) : null;
            if (quickFood != null) Add(RequestKind.Food, "item:" + quickFood, "a quick slot is empty", v.m_food.IsHungry ? 300 : 220);
            string quickMead = !v.Holds(Villager.JobType.Brewer) ? QuickSlots.Missing(v, v.Pack, false) : null;
            if (quickMead != null) Add(RequestKind.Mead, "item:" + quickMead, "a quick slot is empty", 220);

            // Food, from the Cook.
            if (quickFood == null && !v.Holds(Villager.JobType.Cook) && v.m_food.SlotCount < 2 && !items.Any(v.m_food.MayEatFromPack))
                Add(RequestKind.Food, "food", v.m_food.IsHungry ? "is hungry" : "has eaten only one meal", v.m_food.IsHungry ? 300 : 200);

            // Meads, from the Brewer: fighters want a healing mead; anyone hurt by an element lately wants a mead against it.
            if (quickMead == null && !v.Holds(Villager.JobType.Brewer))
            {
                bool fights = jobs.Contains(Villager.JobType.Guard) || jobs.Contains(Villager.JobType.Hunter);
                if (fights && !items.Any(it => it.m_shared.m_consumeStatusEffect is SE_Stats se && VillagerFood.Heals(se)))
                    Add(RequestKind.Mead, "mead:heal", jobs.Contains(Villager.JobType.Guard) ? "keeps watch with none" : "hunts with none",
                        jobs.Contains(Villager.JobType.Guard) ? 250 : 200);
                else if (Time.time - v.LastElementAt < 600f && IsElement(v.LastElement)
                         && !items.Any(it => it.m_shared.m_consumeStatusEffect is SE_Stats se && VillagerFood.Resists(se, v.LastElement)))
                    Add(RequestKind.Mead, "mead:" + v.LastElement, $"was hurt by {v.LastElement.ToString().ToLowerInvariant()} lately", 150);
            }
            return list;
        }

        private static bool IsElement(HitData.DamageType t) =>
            t == HitData.DamageType.Fire || t == HitData.DamageType.Frost || t == HitData.DamageType.Poison || t == HitData.DamageType.Lightning;

        // ---------- handing over ----------

        /// <summary>Moves up to max of the items that fill the request from the worker's pack to the villager.</summary>
        internal static int Give(Villager from, Villager to, Func<ItemDrop.ItemData, bool> pred, int max) => Give(from, to, pred, max, null);

        /// <summary>Mark changes what's handed over (the armory's recycle mark) before it goes.</summary>
        internal static int Give(Villager from, Villager to, Func<ItemDrop.ItemData, bool> pred, int max, Action<ItemDrop.ItemData> mark)
        {
            int left = max;
            foreach (ItemDrop.ItemData it in from.Pack.GetAllItems().Where(x => !x.m_equipped && pred(x)).ToList())
            {
                if (left <= 0) break;
                int n = Mathf.Min(left, it.m_stack);
                ItemDrop.ItemData part = it.Clone();
                part.m_stack = n;
                mark?.Invoke(part);
                if (to.IsRunHere)
                {
                    if (!to.PackReady || !ItemUtil.AddWhole(to.Pack, part))
                        ItemDrop.DropItem(part, n, to.transform.position + Vector3.up, Quaternion.identity);
                }
                else to.RequestGive(part); // the game that runs them puts it in their pack
                from.Pack.RemoveItem(it, n);
                left -= n;
            }
            return max - left;
        }

        // ---------- the order you set (on the settlement banner) ----------

        internal static List<string> Pins(SettlementBanner b)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return new List<string>();
            string s = b.NView.GetZDO().GetString(K_Pins, "");
            return s.Length == 0 ? new List<string>() : s.Split(';').ToList();
        }

        private static void SetPins(SettlementBanner b, List<string> pins)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.ClaimOwnership();
            // with a ":" they're from before 1.1.0, kept by the game's own ids: nobody has those any more
            b.NView.GetZDO().Set(K_Pins, string.Join(";", pins.Where(p => p.Length > 0 && p.IndexOf(':') < 0).Distinct().Take(60)));
        }

        /// <summary>
        /// Moves a request in its list (dir -1 = up, +1 = down) and pins the list down to there, so what you see is the
        /// order it gets served in. Pins of other kinds stay as they are.
        /// </summary>
        internal static void Move(SettlementBanner b, List<VillagerRequest> shown, int i, int dir)
        {
            int j = i + dir;
            if (i < 0 || i >= shown.Count || j < 0 || j >= shown.Count) return;
            List<string> order = shown.Select(r => r.Key).ToList();
            string t = order[i]; order[i] = order[j]; order[j] = t;
            Repin(b, shown[i].Kind, order.Take(Mathf.Max(i, j) + 1));
        }

        internal static void Top(SettlementBanner b, VillagerRequest r)
        {
            List<string> mine = Pins(b).Where(p => p.EndsWith("/" + (int)r.Kind) && p != r.Key).ToList();
            mine.Insert(0, r.Key);
            Repin(b, r.Kind, mine);
        }

        internal static void Unpin(SettlementBanner b, VillagerRequest r)
        {
            Repin(b, r.Kind, Pins(b).Where(p => p.EndsWith("/" + (int)r.Kind) && p != r.Key));
        }

        internal static bool IsPinned(SettlementBanner b, VillagerRequest r) => Pins(b).Contains(r.Key);

        private static void Repin(SettlementBanner b, RequestKind k, IEnumerable<string> kindOrder)
        {
            string tail = "/" + (int)k;
            List<string> pins = Pins(b).Where(p => !p.EndsWith(tail)).ToList();
            pins.AddRange(kindOrder);
            SetPins(b, pins);
        }
    }

    internal abstract partial class VillagerJob
    {
        // ---------- carrying what a request asks for ----------

        private VillagerRequest m_req;
        private Container m_reqChest;
        private float m_reqPlanAt, m_reqSince;

        protected bool OnRequest => m_req != null;
        protected void DropRequest() { m_req = null; m_reqChest = null; }
        private int m_reqPlanFrom; // where a time-boxed look through the requests stopped
        private RequestKind m_reqPlanKind;

        /// <summary>This item fills the request being served now (so it isn't put away on the way).</summary>
        protected bool ServingRequest(ItemDrop.ItemData it) => m_req != null && m_req.Matches(it);

        /// <summary>
        /// Once the worker has the item: true when it's been left for the villager some other way (the Blacksmith's
        /// pickup chest), so it isn't carried to them.
        /// </summary>
        protected virtual bool HandOver(VillagerRequest r) => false;

        /// <summary>After handing a request over in person (the Bard counts its errands).</summary>
        protected virtual void Delivered(int n) { }

        /// <summary>
        /// Serves the settlement's requests of this kind from the top: something that fills one, from the worker's pack or the
        /// nearest chest, carried to the villager (up to take of it). True while busy.
        /// </summary>
        protected bool HandleRequests(float dt, RequestKind kind, int take)
        {
            if (!VillagerConfig.VillagerRequests.Value || !V.PackReady) { DropRequest(); return false; }
            if (m_req == null)
            {
                if (Time.time < m_reqPlanAt) return false;
                m_reqPlanAt = Time.time + 6f;
                // at most ~3 ms a look (a Bard's look through every request against every chest took 88 ms in
                // one frame); the rest of the list is looked at a moment later, from where this look stopped.
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                long budget = System.Diagnostics.Stopwatch.Frequency * 3 / 1000;
                int idx = 0, from = m_reqPlanKind == kind ? m_reqPlanFrom : 0;
                m_reqPlanKind = kind;
                m_reqPlanFrom = 0;
                foreach (VillagerRequest r in Requests.Ranked(V.Center, V.Radius, kind))
                {
                    if (idx++ < from) continue;
                    if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > budget)
                    {
                        m_reqPlanFrom = idx - 1;
                        m_reqPlanAt = Time.time + 0.3f;
                        break;
                    }
                    if (!r.From || r.From == V || IsIgnored(r.From)) continue;
                    if (r.What == "food" && r.From.m_food.HasTable) continue; // they eat at the dining table
                    if (kind == RequestKind.Gear && Pickup.Waiting(r.From)) continue; // it's in the pickup chest already
                    if (V.Pack.GetAllItems().Any(r.Matches)) { m_req = r; m_reqChest = null; break; }
                    Container c = ChestUtil.FindChestWith(V.Center, V.Radius, r.Matches, V.transform.position, IsIgnored);
                    if (c != null) { m_req = r; m_reqChest = c; break; }
                }
                if (m_req == null) return false;
                m_reqSince = Time.time;
                Progress();
            }

            Villager o = m_req.From;
            if (!o || !o.IsValid || Time.time - m_reqSince > 120f || !Requests.StillWants(m_req)) { DropRequest(); return false; }
            Requests.OnIt(m_req, V.VName);

            if (!V.Pack.GetAllItems().Any(m_req.Matches))
            {
                VillagerRequest req = m_req;
                Trip t = ChestTrip(dt, ref m_reqChest, req.Matches, $"fetching {req.Label} for {o.VName}",
                    c => TakeGoods(c, req.Matches, take), 60f);
                if (t == Trip.NoChest) { DropRequest(); m_reqPlanAt = Time.time + 10f; return false; }
                if (t == Trip.Unreachable || t == Trip.Nothing) { DropRequest(); return false; }
                return true;
            }

            if (HandOver(m_req))
            {
                Ignore(o, 90f);
                DropRequest();
                Progress();
                return true;
            }

            V.SetStatus($"bringing {o.VName} {m_req.Label}");
            Go at = GoTo(o, o.transform.position, 2.2f, dt);
            if (at == Go.GaveUp) { Ignore(o, 60f); DropRequest(); return false; }
            if (at != Go.Arrived) return true;

            int given = Requests.Give(V, o, m_req.Matches, take);
            Delivered(given);
            if (o.IsRunHere) o.SetStatus($"got {m_req.Label} from {V.VName}");
            Ignore(o, 90f); // their next look at what they need comes within 20 s
            DropRequest();
            GoodsDone();
            Leveling.Work(V, 0.5f);
            Progress();
            return true;
        }
    }
}
