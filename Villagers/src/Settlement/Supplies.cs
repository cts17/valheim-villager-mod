using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What the settlement's crafters have had to fetch from chests outside their own building lately (by
    /// building role and item), so the Bard can bring it in ahead of time; and news for the Bard to bring to the Tavern
    /// (a work camp trip back, a quest done). Kept in memory on each game: wants come from the crafters that game runs.
    /// </summary>
    internal static class Supplies
    {
        public static bool On => VillagerConfig.BardCarries == null || VillagerConfig.BardCarries.Value;

        public const int Bring = 20, Enough = 10;

        public class Want { public Vector3 Stone; public RoleSign.Role Role; public string Shared, Prefab; public float At; }

        private static readonly List<Want> s_wants = new List<Want>();

        /// <summary>A crafter took this from a chest; noted when the chest isn't in a building of its own trade.</summary>
        public static void Fetched(Villager v, Container from, ItemDrop.ItemData sample)
        {
            if (!On || v == null || from == null || sample == null) return;
            RoleSign.Role[] roles = Houses.WorkRoles(v.DutyJob);
            // those who work out of doors only keep their tools at home
            if (roles.Length == 0 || roles[0] == RoleSign.Role.Dock || Houses.WorksIn(v.DutyJob, RoleSign.Role.Storehouse) || v.DutyJob == Villager.JobType.Bard) return;
            Settlement s = Settlement.For(v.Center, v.Radius);
            RoleSign b = s.BuildingOfChest(from);
            if (b != null && Houses.WorksIn(v.DutyJob, b.CurrentRole)) return; // already in their own building
            // a job with two buildings: the one they're in, else the one that stands here
            RoleSign at = RoleSign.Owning(v.transform.position);
            if (at == null || !Houses.WorksIn(v.DutyJob, at.CurrentRole)) at = Houses.WorkSign(s, v.DutyJob);
            RoleSign.Role role = at != null ? at.CurrentRole : roles[0];
            string shared = sample.m_shared.m_name;
            Want w = s_wants.FirstOrDefault(x => x.Role == role && x.Shared == shared && (x.Stone - v.Center).sqrMagnitude < 4f);
            if (w == null)
            {
                if (s_wants.Count > 60) s_wants.RemoveAt(0);
                s_wants.Add(w = new Want { Stone = v.Center, Role = role, Shared = shared, Prefab = ItemUtil.PrefabName(sample) });
            }
            w.At = Time.time;
        }

        /// <summary>Wants of the last 30 minutes for this settlement, newest first.</summary>
        public static IEnumerable<Want> For(Vector3 stone) =>
            s_wants.Where(w => (w.Stone - stone).sqrMagnitude < 4f && Time.time - w.At < 1800f).OrderByDescending(w => w.At);

        public static bool Wanted(Vector3 stone, RoleSign.Role role, string shared) =>
            For(stone).Any(w => w.Role == role && w.Shared == shared);

        // ---------- news ----------

        public class News { public Vector3 Where; public string Text; public float At; }
        private static readonly List<News> s_news = new List<News>();

        /// <summary>Something worth telling at the Tavern; the Bard of that settlement brings it (and the saga keeps it).</summary>
        public static void Tell(Vector3 where, string text)
        {
            if (!On || string.IsNullOrEmpty(text)) return;
            if (s_news.Count > 10) s_news.RemoveAt(0);
            s_news.Add(new News { Where = where, Text = text, At = Time.time });
        }

        public static News Next(Vector3 center, float radius)
        {
            s_news.RemoveAll(n => Time.time - n.At > 1800f);
            return s_news.FirstOrDefault(n => Vector3.Distance(n.Where, center) <= radius + 10f);
        }

        public static void Told(News n) => s_news.Remove(n);

        internal static void ResetWorld() { s_wants.Clear(); s_news.Clear(); }
    }
}
