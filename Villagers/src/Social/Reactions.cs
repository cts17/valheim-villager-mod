using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What villagers do about things that happen: a level reached, a friend down or helped up, a kill, a fight or a boss over, an
    /// order, being hired, something made or eaten, and the emotes you make at them. Each is called from where it
    /// happens; the words come from the line book and the gestures from EmoteRules. Remarks are dropped while someone nearby
    /// is talking or a player has only just heard chatter (Speech.MayChat); answers to a player and replies aren't.
    /// </summary>
    internal static class Reactions
    {
        private static bool On => VillagerConfig.Reactions.Value;

        /// <summary>
        /// One of them says something from this category. extra: more facts. must: only lines that ask for this fact.
        /// urgent: a reply, said even over others. answer: to a player's order, said unless someone is talking.
        /// False when nothing was said.
        /// </summary>
        public static bool Remark(Villager v, string category, IDictionary<string, string> names = null, string[] extra = null, string must = null, bool urgent = false, bool answer = false)
        {
            if (!Social.Usable(v) || !Social.Heard(v.transform.position)) return false;
            if (!urgent && (!(answer ? Speech.Quiet(v.transform.position) : Speech.MayChat(v.transform.position)) || Talks.Talking(v))) return false;
            HashSet<string> f = Social.Facts(v);
            if (extra != null) foreach (string e in extra) f.Add(e);
            Exchange x = Talks.Pick(category, f, 1, must);
            if (x == null) return false;
            var all = new Dictionary<string, string> { ["a"] = v.VName };
            if (v.CurrentMode == Villager.Mode.Wild) all["p"] = "stranger";
            else if (v.CurrentMode == Villager.Mode.Follow) all["p"] = v.OwnerName;
            if (names != null) foreach (KeyValuePair<string, string> n in names) all[n.Key] = n.Value;
            string text = Talks.Words(x.Lines[0].Text, all);
            if (text == null) return false;
            Speech.Say(v, text);
            if (x.Lines[0].Emote.Length > 0) Social.Gesture(v, x.Lines[0].Emote);
            return true;
        }

        private static Dictionary<string, string> Name(string key, string value) => new Dictionary<string, string> { [key] = value };

        private static IEnumerable<Villager> Near(Vector3 at, float range, Villager except) =>
            Villager.Instances.Where(o => o != except && Social.Usable(o) && o.CurrentMode != Villager.Mode.Wild
                    && Vector3.Distance(o.transform.position, at) < range)
                .OrderBy(o => (o.transform.position - at).sqrMagnitude);

        /// <summary>Those near answer with a gesture, one after another, and one of them with words ("Skål!").</summary>
        public static void Chorus(Villager v, float range, string emote, string category, int most, float speaks = 1f)
        {
            if (!On || !Social.Heard(v.transform.position)) return;
            int n = 0;
            foreach (Villager o in Near(v.transform.position, range, v).ToList())
            {
                if (n >= most) break;
                if (o.InCombat || Social.Occupied(o)) continue;
                Villager one = o;
                bool says = n == 0 && category != null && Random.value < speaks;
                Talks.Later(1f + 0.4f * n + Random.Range(0f, 0.5f), () =>
                {
                    Social.Gesture(one, emote);
                    if (says) Remark(one, category, null, null, null, true);
                });
                n++;
            }
        }

        // ---------- good news ----------

        public static void LevelUp(Villager v)
        {
            if (!On || v.InCombat) return;
            Talks.Later(0.5f, () =>
            {
                if (!Social.Usable(v)) return;
                Social.Gesture(v, Traits.Has(v, Traits.T.Strong) ? "flex" : "cheer", true);
                if (!Remark(v, "levelup")) return;
                Villager friend = Near(v.transform.position, 9f, v).FirstOrDefault(o => !o.InCombat && !Social.Occupied(o));
                if (friend == null) return;
                Talks.Later(3f, () =>
                {
                    if (!Social.Usable(friend) || !Social.Usable(v)) return;
                    bool rival = Bonds.IsRival(friend, v);
                    if (friend.IsRunHere && Social.Free(friend)) friend.m_social.Hold(3f, v.transform);
                    Social.Gesture(friend, rival ? "shrug" : "thumbsup");
                    Remark(friend, "grats", Name("who", v.VName), new[] { rival ? "rival" : Bonds.IsFriend(friend, v) ? "friend" : "" }, rival ? "rival" : null, true);
                });
            });
        }

        /// <summary>From the work log, on the game that runs them: made, ate, mended, stored or sold something.</summary>
        public static void Worked(Villager v, string key)
        {
            if (!On || Time.time < v.m_social.NextWorked || v.InCombat) return;
            string category = null, item = null;
            float chance = 0f;
            if (key.StartsWith("c:")) { category = "made"; item = key.Substring(2); chance = 0.3f; }
            else if (key.StartsWith("e:")) { category = "ate"; item = key.Substring(2); chance = 0.4f; }
            else if (key.StartsWith("s:")) { category = "stored"; chance = 0.06f; }
            else if (key == "#fixed") { category = "fixed"; chance = 0.15f; }
            else if (key == "#coins") { category = "sold"; chance = 0.5f; }
            if (category == null || Random.value > chance) return;
            v.m_social.NextWorked = Time.time + Random.Range(60f, 120f) / Chatter.Liveliness;
            Remark(v, category, item != null ? Name("item", ItemName(item)) : null);
        }

        private static string ItemName(string prefab)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? Localization.instance.Localize(d.m_itemData.m_shared.m_name).ToLower() : null;
        }

        // ---------- fights ----------

        /// <summary>A villager killed a creature (on the game that ran the creature).</summary>
        public static void Killed(Villager v, Character what)
        {
            if (!On || what == null || what.IsBoss() || what.IsTamed() || what.GetFaction() == Character.Faction.AnimalsVeg) return;
            if (v.CurrentMode == Villager.Mode.Work && v.MainJob == Villager.JobType.Hunter) return; // that's their work
            bool big = what.GetMaxHealth() >= 500f || what.GetLevel() >= 3;
            if (Random.value > (big ? 0.8f : 0.15f)) return;
            Remark(v, big ? "bigkill" : "kill", Name("what", Localization.instance.Localize(what.m_name)));
        }

        /// <summary>A boss died near them, whoever killed it.</summary>
        public static void BossFell(Character boss)
        {
            if (!On) return;
            string name = Localization.instance.Localize(boss.m_name);
            int n = 0;
            foreach (Villager o in Near(boss.transform.position, 50f, null).ToList())
            {
                Villager one = o;
                bool says = n == 0;
                Talks.Later(1.5f + 0.5f * n, () =>
                {
                    Social.Gesture(one, Random.value < 0.5f ? "cheer" : "roar", true);
                    if (says) Remark(one, "bosskill", Name("what", name));
                });
                if (++n >= 8) break;
            }
        }

        public static void Down(Villager v)
        {
            if (!On) return;
            Villager o = Near(v.transform.position, 18f, v).FirstOrDefault();
            if (o != null) Remark(o, "allydown", Name("who", v.VName), new[] { Bonds.IsFriend(o, v) ? "friend" : "" });
        }

        /// <summary>A player is down: the villager nearest to them calls out (on the game that runs it).</summary>
        public static void PlayerDown(long playerId, string name, Vector3 at)
        {
            if (!On) return;
            Villager o = Near(at, 18f, null).FirstOrDefault();
            if (o != null && o.IsRunHere) Remark(o, "allydown", Name("who", name), new[] { o.OwnerId == playerId ? "friend" : "" });
        }

        public static void Raised(Villager v, string by)
        {
            if (!On || string.IsNullOrEmpty(by) || by == Specialisations.OwnGrit) return; // up by themselves: nobody to thank
            Talks.Later(1.5f, () => Remark(v, "raised", Name("who", by)));
        }

        /// <summary>Calm again after a fight of some length.</summary>
        public static void FightOver(Villager v)
        {
            if (!On) return;
            Talks.Later(Random.Range(0.3f, 2f), () =>
            {
                if (!Social.Usable(v) || v.InCombat) return;
                Social.Gesture(v, EmoteRules.AfterFight(Social.Facts(v), Talks.Rng));
                if (Random.value < 0.6f) Remark(v, "afterfight");
            });
        }

        // ---------- orders ----------

        public static void Order(Villager v, Villager.Mode mode)
        {
            if (!On) return;
            string which = mode == Villager.Mode.Follow ? "follow" : mode == Villager.Mode.Wait ? "wait" : mode == Villager.Mode.Work ? "work" : null;
            if (which == null || v.InCombat) return;
            Talks.Later(Random.Range(0.2f, 0.6f), () =>
            {
                if (mode != Villager.Mode.Follow) Social.Gesture(v, "thumbsup");
                Remark(v, "order", Name("p", v.OwnerName), new[] { "order:" + which }, "order:" + which, false, true); // several told at once: one answers
            });
        }

        public static void Hired(Villager v, string player)
        {
            if (!On) return;
            Talks.Later(0.4f, () => { Social.Gesture(v, "bow|thumbsup", true); Remark(v, "hired", Name("p", player), null, null, true); });
        }

        // ---------- your emotes ----------

        private static readonly Dictionary<long, int> s_emoteSeen = new Dictionary<long, int>();
        private static readonly Dictionary<long, float> s_answeredAt = new Dictionary<long, float>();
        private static readonly HashSet<string> s_catching = new HashSet<string> { "dance", "toast", "cheer", "headbang", "laugh", "roar" };

        internal static void ResetWorld() { s_emoteSeen.Clear(); s_answeredAt.Clear(); }

        /// <summary>A few times a second: a player began an emote with villagers near, and those it was meant for answer.</summary>
        internal static void WatchPlayers()
        {
            if (!VillagerConfig.AnswerEmotes.Value) return;
            foreach (Player p in Player.GetAllPlayers())
            {
                if (p == null || p.IsDead() || p.m_nview == null || !p.m_nview.IsValid()) continue;
                ZDO z = p.m_nview.GetZDO();
                long id = p.GetPlayerID();
                int now = z.GetInt(ZDOVars.s_emoteID, 0);
                bool known = s_emoteSeen.TryGetValue(id, out int had);
                s_emoteSeen[id] = now;
                if (!known || had == now) continue;
                string did = z.GetString(ZDOVars.s_emote, "");
                if (did.Length == 0) continue; // stopped one
                if (s_answeredAt.TryGetValue(id, out float at) && Time.time - at < 2.5f) continue;
                if (Answer(p, did.ToLowerInvariant())) s_answeredAt[id] = Time.time;
            }
        }

        private static bool Answer(Player p, string did)
        {
            Vector3 me = p.transform.position, look = p.transform.forward;
            bool catching = s_catching.Contains(did); // the whole room joins in
            int n = 0;
            foreach (Villager o in Villager.Instances.Where(o => Social.Usable(o) && o.IsRunHere && !o.InCombat && !Social.Occupied(o)
                             && Vector3.Distance(o.transform.position, me) < (o.CurrentMode == Villager.Mode.Follow ? Formation.Keep + 6f : 9f))
                         .OrderBy(o => (o.transform.position - me).sqrMagnitude).ToList())
            {
                Vector3 to = o.transform.position - me;
                to.y = 0f;
                if (!catching && to.magnitude > 3f && Vector3.Angle(look, to) > 60f) continue; // not meant for them
                Villager one = o;
                bool says = n == 0;
                if (Social.Free(one) || Social.Still(one)) one.m_social.Hold(3.5f + 0.4f * n, p.transform);
                Talks.Later(0.6f + 0.4f * n + Random.Range(0f, 0.4f), () =>
                {
                    if (!Social.Usable(one) || p == null) return;
                    Social.Gesture(one, EmoteRules.Answer(did, Social.Facts(one), Talks.Rng), true);
                    if (says && Random.value < 0.7f)
                        Remark(one, "emote", one.CurrentMode == Villager.Mode.Wild ? null : Name("p", p.GetPlayerName()), new[] { "did:" + did }, "did:" + did, true);
                });
                if (++n >= (catching ? 6 : 2)) break;
            }
            return n > 0;
        }
    }
}
