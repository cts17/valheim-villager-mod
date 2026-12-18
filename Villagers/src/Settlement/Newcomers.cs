using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.69.0: newcomers. A settlement with a free villager bed, spare food in its chests and happy villagers draws a
    /// stranger now and then: at most one a day, with NewcomerChance each day everything is right. They walk in from the
    /// edge of the settlement, belong to whoever owns most of its villagers, and take the job it has fewest of.
    ///
    /// Decided by the game that holds the settlement stone, checked once a minute. Each day's roll is kept on the stone,
    /// so it's one roll a day whoever holds it. The idea of villagers who move in on their own is common to settlement
    /// mods; this is our own code.
    /// </summary>
    internal static class Newcomers
    {
        private static readonly int K_RollDay = "vlg_newroll".GetStableHashCode();
        private static readonly int K_LastDay = "vlg_newday".GetStableHashCode();

        private class Pending { public Villager V; public long Owner; public string OwnerName; public Vector3 Home; public Villager.JobType Job; public float Until; }
        private static readonly List<Pending> s_pending = new List<Pending>();
        private static float s_checkAt;
        public static int Arrived;

        /// <summary>The jobs a newcomer may take: the one the settlement has fewest of.</summary>
        private static readonly Villager.JobType[] Starters =
        {
            Villager.JobType.Woodcutter, Villager.JobType.Gatherer, Villager.JobType.Farmer, Villager.JobType.Miner, Villager.JobType.Guard,
        };

        internal static void ResetWorld() { s_pending.Clear(); s_checkAt = 0f; }

        internal static void Tick()
        {
            // Strangers made here join once their first-time setup has run (it runs in their Start).
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                Pending p = s_pending[i];
                if (p.V == null || Time.time > p.Until) { s_pending.RemoveAt(i); continue; }
                if (!p.V.SetUp) continue;
                s_pending.RemoveAt(i);
                // 0.100.3: they ask to join and wait by the stone for an answer.
                Petition.Start(p.V, p.Owner, p.OwnerName, p.Home, p.Job);
                Speech.Say(p.V, "I heard there was a bed going here. Mind if I stay?");
                Plugin.Log.LogInfo($"Villagers: {p.V.VName} asks to join the settlement at {p.Home:F0} as a {Villager.JobName(p.Job)}");
                Player local = Player.m_localPlayer;
                if (local != null && local.GetPlayerID() == p.Owner)
                    local.Message(MessageHud.MessageType.TopLeft, $"A stranger, {p.V.VName}, is at your settlement stone asking to join");
            }

            if (Time.time < s_checkAt) return;
            s_checkAt = Time.time + 60f;
            Petition.Expire(); // 0.100.3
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
            int day = EnvMan.instance.GetDay();
            if (z.GetInt(K_LastDay, -1) == day || z.GetInt(K_RollDay, -1) == day) return;
            Vector3 home = b.transform.position;

            if (!Ready(home, out string why, out List<Villager> people)) { if (VLog.On) VLog.Info($"newcomers at {home:F0}: not yet ({why})"); return; }
            z.Set(K_RollDay, day); // everything is right today: one roll
            if (Random.value > VillagerConfig.NewcomerChance.Value) return;
            if (!Arrive(home, people)) return;
            z.Set(K_LastDay, day);
        }

        /// <summary>Whether a settlement would take a stranger now, and why not.</summary>
        internal static bool Ready(Vector3 home, out string why, out List<Villager> people)
        {
            float r = SettlementBanner.RangeAt(home);
            people = Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome
                && Vector3.Distance(v.HomePos, home) < 1f).ToList();
            if (people.Count == 0) { why = "nobody lives here yet"; return false; }
            if (people.Count >= VillagerConfig.NewcomerMax.Value) { why = $"full ({people.Count} villagers)"; return false; }
            // 0.120.0: strangers come to a Hamlet or bigger, and only while it has work for one more.
            SettlementBanner stone = SettlementBanner.FindAtHome(home);
            int tier = Tiers.Of(stone);
            if (tier < Tiers.Outpost) { why = $"a Camp gets no newcomers (they come once it's an {Tiers.Name(Tiers.Outpost)})"; return false; }
            if (people.Count >= Tiers.WorkerCap(tier)) { why = $"a {Tiers.Name(tier)} has work for {Tiers.WorkerCap(tier)}"; return false; }
            if (Petition.Pending(home)) { why = "a stranger is already asking to join"; return false; }

            Settlement s = Settlement.For(home, r);
            bool bed = s.PiecesWith<Bed>().Any(x => x != null && Houses.IsVillagerBed(x) && Houses.OwnerOfBed(Houses.IdOf(x)) == null);
            if (!bed) { why = "no free bed in a House"; return false; }

            int food = 0;
            foreach (Container c in s.Chests())
            {
                if (c == null || c.GetInventory() == null) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (ItemUtil.IsFood(it)) food += it.m_stack;
            }
            if (food < VillagerConfig.NewcomerFood.Value) { why = $"only {food} food in the chests"; return false; }

            float happy = people.Average(v => Needs.Happiness(v));
            if (happy < VillagerConfig.NewcomerHappiness.Value) { why = $"villagers only {happy:0}% happy"; return false; }
            why = "";
            return true;
        }

        private static bool Arrive(Vector3 home, List<Villager> people)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return false;

            // Whose settlement: whoever owns most of its villagers.
            var owner = people.GroupBy(v => v.OwnerId).OrderByDescending(g => g.Count()).First();
            string ownerName = owner.First().OwnerName;

            // In from the edge, on dry ground.
            float r = Mathf.Max(5f, SettlementBanner.RangeAt(home) - 4f);
            Vector3 at = Vector3.zero;
            bool found = false;
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < 12 && !found; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, start + i * 30f, 0f) * Vector3.forward;
                Vector3 p = home + dir * r;
                if (ZoneSystem.instance == null || !ZoneSystem.instance.GetSolidHeight(p, out float y)) continue;
                if (y < ZoneSystem.instance.m_waterLevel + 0.3f) continue;
                at = new Vector3(p.x, y + 0.3f, p.z);
                found = true;
            }
            if (!found) return false;

            int tier = Tiers.Of(SettlementBanner.FindAtHome(home)); // 0.120.0: a job the settlement has opened
            Villager.JobType[] open = Starters.Where(j => Tiers.JobOpen(j, tier)).ToArray();
            if (open.Length == 0) open = new[] { Villager.JobType.Woodcutter };
            Villager.JobType job = open.OrderBy(j => people.Count(v => v.Job == j)).ThenBy(j => System.Array.IndexOf(Starters, j)).First();
            GameObject go = Object.Instantiate(prefab, at, Quaternion.LookRotation(home - at));
            Villager nv = go.GetComponent<Villager>();
            if (nv == null) { ZNetScene.instance.Destroy(go); return false; }
            s_pending.Add(new Pending { V = nv, Owner = owner.Key, OwnerName = ownerName, Home = home, Job = job, Until = Time.time + 30f });
            return true;
        }
    }
}
