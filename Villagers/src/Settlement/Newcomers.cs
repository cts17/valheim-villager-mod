using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Newcomers. A settlement with room for one more, whose villagers are happy, draws a stranger now and then: at most one
    /// a day, with NewcomerChance each day everything is right. They come from one of the two biomes the settlement's owner is
    /// working through (JoinRules.Tiers, as on the quest board), walk in from the edge and wait by the stone. Whether they offer to
    /// join is up to the inn (Petition, InnLacks). Those who join belong to whoever owns most of the settlement's villagers
    /// and take the job it has fewest of.
    ///
    /// Decided by the game that holds the settlement stone, checked once a minute. Each day's roll is kept on the stone,
    /// so it's one roll a day whoever holds it. The idea of villagers who move in on their own is common to settlement
    /// mods; this is our own code.
    /// </summary>
    internal static class Newcomers
    {
        private static readonly int K_RollDay = "vlg_newroll".GetStableHashCode();
        private static readonly int K_LastDay = "vlg_newday".GetStableHashCode();
        private static readonly int K_Boss = "vlg_lastboss".GetStableHashCode(); // on a player, and on a stone for its owner: LastBoss + 2, 0 when not known

        private class Pending { public Villager V; public long Owner; public string OwnerName; public Vector3 Home; public Villager.JobType Job; public float Until; }
        private static readonly List<Pending> s_pending = new List<Pending>();
        private static float s_checkAt, s_visitAt, s_bossAt;
        public static int Arrived;

        /// <summary>The jobs a newcomer may take: the one the settlement has fewest of.</summary>
        private static readonly Villager.JobType[] Starters =
        {
            Villager.JobType.Woodcutter, Villager.JobType.Gatherer, Villager.JobType.Farmer, Villager.JobType.Miner, Villager.JobType.Guard,
        };

        internal static void ResetWorld() { s_pending.Clear(); s_checkAt = s_visitAt = s_bossAt = 0f; }

        internal static void Tick()
        {
            // Strangers made here join once their first-time setup has run (it runs in their Start).
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                Pending p = s_pending[i];
                if (p.V == null || Time.time > p.Until) { s_pending.RemoveAt(i); continue; }
                if (!p.V.SetUp) continue;
                s_pending.RemoveAt(i);
                Petition.Start(p.V, p.Owner, p.OwnerName, p.Home, p.Job); // they wait by the stone
            }

            TellBoss();
            if (Time.time >= s_visitAt)
            {
                s_visitAt = Time.time + 10f;
                Petition.Tick();
            }
            if (Time.time < s_checkAt) return;
            s_checkAt = Time.time + 60f;
            if (!VillagerConfig.Newcomers.Value || EnvMan.instance == null || ZNetScene.instance == null) return;
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                try { Check(b); }
                catch (System.Exception e) { VLog.Once("newcomers", "Couldn't check for newcomers: " + e.Message); }
            }
        }

        private static void Check(SettlementBanner b)
        {
            if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner()) return;
            ZDO z = b.NView.GetZDO();
            NoteBoss(z, b.transform.position);
            int day = EnvMan.instance.GetDay();
            if (z.GetInt(K_LastDay, -1) == day || z.GetInt(K_RollDay, -1) == day) return;
            Vector3 home = b.transform.position;

            if (!Ready(home, out string why, out List<Villager> people)) return;
            z.Set(K_RollDay, day); // everything is right today: one roll
            if (Random.value > VillagerConfig.NewcomerChance.Value) return;
            if (!Arrive(home, people)) return;
            z.Set(K_LastDay, day);
        }

        private static List<Villager> PeopleOf(Vector3 home) =>
            Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome && Vector3.Distance(v.HomePos, home) < 1f).ToList();

        /// <summary>Whether the settlement has work for one more, and why not.</summary>
        private static bool Room(Vector3 home, int people, out string why)
        {
            if (people >= VillagerConfig.NewcomerMax.Value) { why = $"full ({people} villagers)"; return false; }
            int tier = Tiers.Of(SettlementBanner.FindAtHome(home));
            if (people + Party.PlacesKept(home) >= Tiers.WorkerCap(tier)) { why = $"a {Tiers.Name(tier)} has work for {Tiers.WorkerCap(tier)}"; return false; }
            why = "";
            return true;
        }

        /// <summary>Whether a stranger would come by now, and why not.</summary>
        internal static bool Ready(Vector3 home, out string why, out List<Villager> people)
        {
            people = PeopleOf(home);
            if (people.Count == 0) { why = "nobody lives here yet"; return false; }
            // strangers come to an Outpost or bigger, and only while it has work for one more.
            if (Tiers.Of(SettlementBanner.FindAtHome(home)) < Tiers.Outpost) { why = $"a Camp gets no newcomers (they come once it's an {Tiers.Name(Tiers.Outpost)})"; return false; }
            int want = Reputation.NewcomersWant(SettlementBanner.FindAtHome(home));
            if (want > 0) { why = $"its reputation is under {want}"; return false; }
            if (!Room(home, people.Count, out why)) return false;
            if (Petition.Pending(home)) { why = "a stranger is already here"; return false; }
            float happy = people.Average(v => Needs.Happiness(v));
            if (happy < VillagerConfig.NewcomerHappiness.Value) { why = $"villagers only {happy:0}% happy"; return false; }
            why = "";
            return true;
        }

        // ---------- the inn ----------

        /// <summary>What keeps this visitor from offering to join: the bed they'd have at the inn, and a cook with food to serve there.</summary>
        internal static JoinRules.Lacks InnLacks(Villager v, Vector3 home, out Bed bed)
        {
            bed = null;
            List<Villager> people = PeopleOf(home);
            bool room = Room(home, people.Count, out _);
            Settlement s = Settlement.For(home, SettlementBanner.RangeAt(home));
            bool inn = s.HasRole(RoleSign.Role.Tavern);
            if (!room || !inn) return JoinRules.Offer(room, inn, false, false, 0, 1);

            ZDOID kept = Houses.BedId(v);
            foreach (Bed x in s.PiecesWith<Bed>())
            {
                if (x == null || !Houses.IsVillagerBed(x) || !AtInn(s, x)) continue;
                ZDOID id = Houses.IdOf(x);
                Villager holder = Houses.OwnerOfBed(id);
                if ((holder != null && holder != v) || Kept.BedOf(id) != null) continue; // someone who's away has it
                bed = x;
                if (id == kept) break; // the one they have already
            }
            bool cook = people.Any(p => p.Holds(Villager.JobType.Cook) && !p.IsDown && !Expedition.IsAway(p));
            return JoinRules.Offer(true, true, bed != null, cook, Meals(s), VillagerConfig.NewcomerMeals.Value);
        }

        private static bool AtInn(Settlement s, Component c)
        {
            RoleSign b = s.BuildingAt(c.transform.position);
            return b != null && b.CurrentRole == RoleSign.Role.Tavern;
        }

        /// <summary>Food the cook could serve at the inn: on its tables and in its chests, also while someone looks in them.</summary>
        private static int Meals(Settlement s)
        {
            int n = 0;
            foreach (DiningTable t in DiningTable.All)
                if (t && t.Box != null && s.Contains(t.transform.position) && !s.IsWarded(t.Box) && AtInn(s, t)) n += Food(t.Box);
            foreach (Container c in s.Chests()) if (AtInn(s, c)) n += Food(c);
            foreach (Container c in s.OpenChests()) if (AtInn(s, c)) n += Food(c);
            return n;
        }

        private static int Food(Container c)
        {
            int n = 0;
            if (c == null || c.GetInventory() == null) return 0;
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                if (ItemUtil.IsFood(it) && !Feasts.IsFeast(it)) n += it.m_stack;
            return n;
        }

        // ---------- which biomes ----------

        /// <summary>Your last boss, shown on your player for whoever runs your settlement: only your own game knows it.</summary>
        private static void TellBoss()
        {
            Player p = Player.m_localPlayer;
            if (p == null || Time.time < s_bossAt) return;
            s_bossAt = Time.time + 20f;
            if (p.m_nview != null && p.m_nview.IsValid() && p.m_nview.IsOwner()) p.m_nview.GetZDO().Set(K_Boss, QuestBoard.LastBoss(p) + 2);
        }

        /// <summary>Kept on the stone while its owner is about, for when they aren't.</summary>
        private static void NoteBoss(ZDO stone, Vector3 home)
        {
            List<Villager> people = PeopleOf(home);
            if (people.Count == 0) return;
            ZDO owner = Players.ZdoOf(OwnerOf(people).OwnerId);
            int boss = owner != null ? owner.GetInt(K_Boss, 0) : 0;
            if (boss > 0 && boss != stone.GetInt(K_Boss, 0)) stone.Set(K_Boss, boss);
        }

        /// <summary>One of the biomes the settlement's owner is working through; the world's bosses when theirs aren't known yet.</summary>
        internal static int PickTier(ZDO stone)
        {
            int boss = stone != null ? stone.GetInt(K_Boss, 0) - 2 : -2;
            if (boss < -1)
            {
                boss = -1;
                for (int i = 0; i < BiomeInfo.BossKeys.Length; i++)
                    if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(BiomeInfo.BossKeys[i])) boss = i;
            }
            int[] tiers = JoinRules.Tiers(boss, BiomeInfo.Ids.Length);
            return tiers[Random.Range(0, tiers.Length)];
        }

        /// <summary>One of whoever owns most of the settlement's villagers: whose settlement it is.</summary>
        private static Villager OwnerOf(List<Villager> people) => people.GroupBy(v => v.OwnerId).OrderByDescending(g => g.Count()).First().First();

        /// <summary>Where strangers come in: at a settlement's edge, on dry ground.</summary>
        internal static bool AtEdge(Vector3 home, out Vector3 at)
        {
            float r = Mathf.Max(5f, SettlementBanner.RangeAt(home) - 4f);
            at = Vector3.zero;
            bool found = false;
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < 12 && !found; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, start + i * 30f, 0f) * Vector3.forward;
                Vector3 p = home + dir * r;
                if (ZoneSystem.instance == null || !ZoneSystem.instance.GetSolidHeight(p, out float y)) continue;
                if (y < ZoneSystem.instance.m_waterLevel + 0.3f) continue;
                if (Floors.OnRoof(new Vector3(p.x, y, p.z))) // a house at the edge: in under its roof
                {
                    if (!Floors.Down(new Vector3(p.x, y, p.z), 0.5f, 30f, out RaycastHit floor) || !Floors.Room(floor.point)) continue;
                    y = floor.point.y;
                }
                at = new Vector3(p.x, y + 0.3f, p.z);
                found = true;
            }
            return found;
        }

        private static bool Arrive(Vector3 home, List<Villager> people)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return false;

            Villager owner = OwnerOf(people);
            SettlementBanner stone = SettlementBanner.FindAtHome(home);

            if (!AtEdge(home, out Vector3 at)) return false;

            int tier = Tiers.Of(stone); // a job the settlement has opened
            Villager.JobType[] open = Starters.Where(j => Tiers.JobOpen(j, tier)).ToArray();
            if (open.Length == 0) open = new[] { Villager.JobType.Woodcutter };
            Villager.JobType job = open.OrderBy(j => people.Count(v => v.Holds(j))).ThenBy(j => System.Array.IndexOf(Starters, j)).First();
            GameObject go = Object.Instantiate(prefab, at, Quaternion.LookRotation(home - at));
            Villager nv = go.GetComponent<Villager>();
            if (nv == null) { ZNetScene.instance.Destroy(go); return false; }
            nv.ComesFrom(PickTier(stone != null && stone.NView != null ? stone.NView.GetZDO() : null)); // before their first-time setup
            s_pending.Add(new Pending { V = nv, Owner = owner.OwnerId, OwnerName = owner.OwnerName, Home = home, Job = job, Until = Time.time + 30f });
            return true;
        }
    }
}
