using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Knocked out instead of killed. A hit that would kill a villager, yours or a wanderer, leaves it on the ground at 1 health
    /// instead. Monsters lose interest in it, and a friend (another of your villagers within 20 m) or you (press E) can
    /// help it up, at a quarter of its health. Lying there too long (DownSeconds), or being hit by a creature again
    /// once the first few seconds are over, kills it as before: tombstone, and back at the banner later (a wanderer is gone for good).
    /// Only the game that runs the villager decides any of this; everyone else reads it from the villager's saved data.
    /// </summary>
    internal static class KnockOut
    {
        internal static readonly int K_DownAt = "vlg_down_at".GetStableHashCode(); // when they went down (0: they aren't)
        // Seconds left, counted down by the game that runs them, and only while it does. Measured from K_DownAt they ran out
        // when everyone slept (the world's clock jumps to morning), or while nobody was near enough to help.
        private static readonly int K_Left = "vlg_down_left".GetStableHashCode();
        private static readonly int K_SafeUntil = "vlg_safe_until".GetStableHashCode(); // world time (ticks): nothing hurts them before it
        private const float Grace = 3f;

        private static MethodInfo s_applyDamage;
        private static bool s_finishing;
        private static readonly HashSet<Character> s_down = new HashSet<Character>();
        /// <summary>Goes up each time a villager is seen going down, on any game: a resting steward gets up and looks.</summary>
        public static int Fallen { get; private set; }
        private static readonly HashSet<Character> s_meantToDie = new HashSet<Character>(); // finished on purpose

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_down.Clear();
            s_meantToDie.Clear();
            s_finishing = false;
            PlayerHelpUp.ResetWorld();
        }


        public static bool Enabled => VillagerConfig.KnockOut.Value;

        public static void Patch(Harmony h)
        {
            try
            {
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Character)))
                    if (m.Name == "ApplyDamage" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(HitData)) { s_applyDamage = m; break; }
                if (s_applyDamage == null) Plugin.Log.LogWarning("Character.ApplyDamage not found; villagers will die instead of being knocked out");
                else h.Patch(s_applyDamage, prefix: new HarmonyMethod(typeof(KnockOut), nameof(DamagePrefix)));

                MethodInfo enemy = AccessTools.Method(typeof(BaseAI), "IsEnemy", new[] { typeof(Character), typeof(Character) });
                if (enemy == null) Plugin.Log.LogWarning("BaseAI.IsEnemy not found; monsters may keep hitting knocked-out villagers");
                else h.Patch(enemy, prefix: new HarmonyMethod(typeof(KnockOut), nameof(EnemyPrefix)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not set up knock-outs: {e.Message}"); }
        }

        private static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;

        /// <summary>Helped up or raised just now: nothing hurts them for SafeSeconds. In their saved data, so it holds whichever game runs them.</summary>
        internal static void MakeSafe(Villager v)
        {
            if (VillagerConfig.SafeSeconds.Value > 0f) v.Zdo.Set(K_SafeUntil, Now + (long)(VillagerConfig.SafeSeconds.Value * TimeSpan.TicksPerSecond));
        }

        internal static bool IsSafe(Villager v) => v.IsValid && Now < v.Zdo.GetLong(K_SafeUntil, 0L);

        /// <summary>This hit does nothing: they're only just back on their feet. (One without damage passes: a staff's shield comes as one.)</summary>
        internal static bool Spares(Villager v, HitData hit) => hit.m_damage.GetTotalDamage() > 0f && IsSafe(v);

        public static bool IsDown(Villager v) => v.IsValid && v.Zdo.GetLong(K_DownAt, 0L) != 0L;

        public static float DownFor(Villager v) => IsDown(v) ? Mathf.Max(0f, VillagerConfig.DownSeconds.Value - SecondsLeft(v)) : 0f;

        /// <summary>The seconds left as last written. Someone who was down before 1.1.0 has none written: their time starts over.</summary>
        public static float SecondsLeft(Villager v) => v.IsValid ? Mathf.Max(0f, v.Zdo.GetFloat(K_Left, VillagerConfig.DownSeconds.Value)) : 0f;

        /// <summary>
        /// On the game that runs them, each time the down layer runs. left is that layer's own count (below 0: not started),
        /// written about once a second, so another game that takes them over carries on from there.
        /// </summary>
        internal static void CountDown(Villager v, ref float left, float dt)
        {
            float saved = SecondsLeft(v);
            if (left < 0f || Mathf.Abs(saved - left) > 1.5f) left = saved;
            left = Mathf.Max(0f, left - dt);
            if (saved - left >= 1f || (left <= 0f && saved > 0f)) v.Zdo.Set(K_Left, left);
        }

        /// <summary>Keeps the list that the enemy check reads up to date (on every game).</summary>
        public static void Track(Villager v)
        {
            if (v.IsChild) s_down.Add(v.m_humanoid); // no enemy ever sees a child
            else if (v.IsDown) { if (s_down.Add(v.m_humanoid)) Fallen++; }
            else s_down.Remove(v.m_humanoid);
        }

        /// <summary>A player who is down (PlayerDown), or no longer: creatures leave them alone as they do a villager.</summary>
        internal static void TrackPlayer(Player p, bool down)
        {
            if (down) s_down.Add(p);
            else s_down.Remove(p);
        }

        public static void Forget(Villager v) { if (v.m_humanoid != null) s_down.Remove(v.m_humanoid); }

        /// <summary>
        /// The share of a hit that a villager really takes here. After this check the game's ApplyDamage cuts it for anyone who
        /// isn't a player: for each further player nearby, and by the world's setting for the damage players do.
        /// </summary>
        internal static float DamageShare(Vector3 at)
        {
            if (Game.instance == null) return 1f;
            float share = Game.instance.GetDifficultyDamageScaleEnemy(at) * Game.m_playerDamageRate;
            return share > 0f ? share : 1f;
        }

        // Positional arguments: __0 is the hit.
        private static bool DamagePrefix(Character __instance, HitData __0)
        {
            try
            {
                if (__instance is Player hurt) return PlayerDown.Lands(hurt, __0); // burning, poison and falls come straight here
                if (s_finishing || __0 == null) return true;
                Villager v = __instance.GetComponent<Villager>();
                if (v != null && v.IsChild) return false; // nothing hurts a child
                if (v != null && FriendlyFire.Stops(__instance, __0)) return false; // some Epic Loot effects come straight here
                if (v == null || !v.IsRunHere || __instance.IsDead()) return true;
                if (Spares(v, __0)) return false; // fire and poison from before come straight here
                // the hit as it lands (after armor and blocks): one more like the worst, and it backs off (RetreatRules)
                Character by = __0.GetAttacker();
                float lands = __0.GetTotalDamage() * DamageShare(__instance.transform.position);
                if (!v.IsDown && by != null && !(by is Player)) v.m_combat?.NoteHitTaken(lands);
                if (!Enabled) return true;

                if (v.IsDown)
                {
                    if (DownFor(v) < Grace) return false;
                    Character a = __0.GetAttacker();
                    // Burning, poison and a player's stray swing don't finish a villager that is down; a creature does.
                    if (a == null || a is Player) return false;
                    return true; // at 1 health this kills
                }

                if (__instance.GetHealth() - lands > 0f) return true;
                GoDown(v, __0.GetAttacker());
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Knock-out check failed: {e.Message}");
                return true;
            }
        }

        private static bool Dummy(Character c) => c.m_faction == Character.Faction.TrainingDummy;
        private static bool Ours(Character c) => c.m_faction == Character.Faction.Players && c.GetComponent<Villager>() != null;

        // Positional: __0 and __1 are the two characters.
        private static bool EnemyPrefix(Character __0, Character __1, ref bool __result)
        {
            // a training dummy swings back, so the game calls it an enemy: villagers called the guards on it
            if (__0 != null && __1 != null && (Dummy(__0) ? Ours(__1) : Dummy(__1) && Ours(__0)))
            {
                __result = false;
                return false;
            }
            if (s_down.Count == 0) return true;
            if ((__0 != null && s_down.Contains(__0)) || (__1 != null && s_down.Contains(__1)))
            {
                __result = false;
                return false;
            }
            return true;
        }

        /// <summary>
        /// The game is about to kill a villager whose health reached 0 without a hit we saw (another mod or effect
        /// set it straight): knocked out instead, as from a hit. False when it should die (finished, down, or off).
        /// </summary>
        internal static bool CatchDeath(Villager v, HitData lastHit)
        {
            if (!Enabled || s_finishing || !v.IsRunHere || v.IsDown) return false;
            if (s_meantToDie.Remove(v.m_humanoid)) return false;
            if (IsSafe(v)) v.m_humanoid.SetHealth(1f);
            else GoDown(v, lastHit != null ? lastHit.GetAttacker() : null);
            return true;
        }

        private static void GoDown(Villager v, Character by)
        {
            v.m_humanoid.SetHealth(1f);
            v.Zdo.Set(K_DownAt, Now);
            v.Zdo.Set(K_Left, VillagerConfig.DownSeconds.Value);
            Mood.Add(v, Mood.Down, "knocked out", -6f, 1f);
            Track(v);
            v.m_combat.Reset();
            v.m_brain.Reset();
            v.StopMoving();
            CombatDriver.NudgeNear(v.transform.position, 20f, v); // friends nearby decide at once (help them up, pull it off)
            string who = by != null ? Localization.instance.Localize(by.m_name) : "something";
            v.SetStatus("knocked out");
            string whom = Collector.Is(v) ? v.VName + ", the tax collector," : v.IsResident ? v.VName + ", of the village," : v.CurrentMode == Villager.Mode.Wild ? v.VName + ", a wanderer," : v.VName;
            TellDown(v, $"{whom} is down! Hold E to help, {VillagerConfig.DownSeconds.Value:0} s left");
            Reactions.Down(v);
        }

        /// <summary>To the owner when they're near, whichever game runs the villager; else to the others near, who can help them up too.</summary>
        private static void TellDown(Villager v, string text)
        {
            s_near.Clear();
            foreach (Player p in Player.GetAllPlayers())
                if (p && Vector3.Distance(p.transform.position, v.transform.position) < 60f) s_near.Add(p.GetPlayerID());
            if (s_near.Contains(v.OwnerId)) Net.Tell(v.OwnerId, text, true);
            else foreach (long id in s_near) Net.Tell(id, text, true);
        }

        private static readonly List<long> s_near = new List<long>();

        /// <summary>Gets a downed villager back up (on the game that runs it).</summary>
        public static void Revive(Villager v, string by, float share = -1f) // share for a Reviver or Holdfast
        {
            if (!v.IsRunHere || !v.IsDown) return;
            v.Zdo.Set(K_DownAt, 0L);
            Track(v);
            v.m_pose.Release(true);
            float max = v.m_humanoid.GetMaxHealth();
            float back = share > 0f ? Mathf.Max(share, VillagerConfig.ReviveHealth.Value) : VillagerConfig.ReviveHealth.Value;
            v.m_humanoid.SetHealth(Mathf.Max(1f, max * Mathf.Clamp01(back)));
            v.RaisedAt = Time.time;
            MakeSafe(v);
            v.m_brain.Reset();
            v.m_combat?.NoteHelpedUp(); // keeps back with you for a while
            v.SetStatus($"back on their feet (thanks to {by})");
            Reactions.Raised(v, by);
        }

        /// <summary>
        /// Helped up a moment ago (HelpUpWaitSeconds): it doesn't run to help others up yet. Whatever knocked it out is
        /// often still standing over the rest of them.
        /// </summary>
        public static bool JustRaised(Villager v) => v != null && Time.time - v.RaisedAt < VillagerConfig.HelpUpWaitSeconds.Value;

        /// <summary>
        /// How long helping a friend up takes, without losing too much health meanwhile (HelpHits): 3 s for you or a villager, 2 s for a healer
        /// (the Healer role or a healer at home), 1 s for a Reviver.
        /// </summary>
        public static float HelpSeconds(Villager helper, bool healer = false)
        {
            if (helper == null) return PlayerHelpSeconds;
            if (Specialisations.Has(helper, Specialisations.Path.Reviver)) return 1f;
            if (healer || (helper.m_combat != null && helper.m_combat.Role == CombatRole.Role.Healer)) return 2f;
            return PlayerHelpSeconds;
        }
        public const float PlayerHelpSeconds = 3f;

        /// <summary>Down too long: dies as before.</summary>
        public static void Finish(Villager v)
        {
            if (!v.IsRunHere) return;
            v.m_pose.Release(false);
            v.Zdo.Set(K_DownAt, 0L);
            Track(v);
            if (s_meantToDie.Count > 200) s_meantToDie.Clear();
            s_meantToDie.Add(v.m_humanoid);
            var hit = new HitData();
            hit.m_damage.m_damage = 1e6f;
            hit.m_point = v.transform.position;
            if (s_applyDamage != null)
            {
                object[] args = new object[s_applyDamage.GetParameters().Length];
                ParameterInfo[] ps = s_applyDamage.GetParameters();
                args[0] = hit;
                for (int i = 1; i < ps.Length; i++)
                    args[i] = ps[i].ParameterType == typeof(bool) ? (object)true : (ps[i].HasDefaultValue ? ps[i].DefaultValue : Activator.CreateInstance(ps[i].ParameterType));
                s_finishing = true;
                try { s_applyDamage.Invoke(v.m_humanoid, args); }
                catch (Exception e) { Plugin.Log.LogWarning($"Could not finish a downed villager: {e.Message}"); }
                finally { s_finishing = false; }
            }
            else v.m_humanoid.Damage(hit);
        }
    }

    /// <summary>
    /// You helping a knocked-out villager, or a player who is down, up: hold the Use key beside them (within
    /// 2.5 m) for 3 s. Letting go, moving away, losing a fifth of your health (HelpHits), or them getting up some other way stops it; you
    /// can start again. "Help up" on the wheel or in their panel has no key to hold, so it says how.
    /// </summary>
    internal static class PlayerHelpUp
    {
        private const float Reach = 2.5f;
        private static Villager s_v;
        private static Player s_p; // one of the two
        private static float s_start;
        private static HelpHits s_hits;

        // a ring round the crosshair that fills as you help them up
        private static GameObject s_ring;
        private static Image s_fill;
        private static Text s_label;

        private static void ShowRing(float frac, string name)
        {
            try
            {
                Transform root = UiKit.Root;
                if (root == null) return;
                if (s_ring == null || s_ring.transform.parent != root)
                {
                    if (s_ring != null) UnityEngine.Object.Destroy(s_ring);
                    s_ring = new GameObject("vlg_helpup", typeof(RectTransform));
                    s_ring.transform.SetParent(root, false);
                    UiKit.PlaceCentered(s_ring, 0f, 0f, 120f, 150f);
                    Image back = UiKit.Box(s_ring.transform, new Color(0f, 0f, 0f, 0.55f)).GetComponent<Image>();
                    back.sprite = UiKit.Ring(0.78f);
                    UiKit.PlaceCentered(back.gameObject, 0f, 15f, 64f, 64f);
                    s_fill = UiKit.Box(s_ring.transform, UiKit.Orange).GetComponent<Image>();
                    s_fill.sprite = UiKit.Ring(0.78f);
                    s_fill.type = Image.Type.Filled;
                    s_fill.fillMethod = Image.FillMethod.Radial360;
                    s_fill.fillOrigin = (int)Image.Origin360.Top;
                    s_fill.fillClockwise = true;
                    UiKit.PlaceCentered(s_fill.gameObject, 0f, 15f, 64f, 64f);
                    s_label = UiKit.Label(s_ring.transform, "", 0f, 0f, 120f, 24f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
                    UiKit.PlaceCentered(s_label.gameObject, 0f, -35f, 220f, 24f);
                    s_label.color = UiKit.Beige;
                }
                s_ring.SetActive(true);
                s_ring.transform.SetAsLastSibling();
                s_fill.fillAmount = Mathf.Clamp01(frac);
                s_label.text = $"Helping {name} up";
            }
            catch (Exception e) { VLog.Once("helpup-ring", "Couldn't draw the help-up ring: " + e.Message); }
        }

        private static void HideRing() { if (s_ring != null) s_ring.SetActive(false); }

        public static void Begin(Player p, Villager v)
        {
            if (p == null || v == null || !v.IsValid || !v.IsDown || s_v == v) return; // s_v: already at it
            Start(p, v, null, v.transform.position, v.VName);
        }

        public static void Begin(Player p, Player down)
        {
            if (p == null || p == down || !PlayerDown.IsDown(down) || s_p == down) return;
            Start(p, null, down, down.transform.position, down.GetPlayerName());
        }

        private static void Start(Player p, Villager v, Player down, Vector3 at, string name)
        {
            if (Vector3.Distance(p.transform.position, at) > Reach)
            {
                p.Message(MessageHud.MessageType.Center, "Get closer");
                return;
            }
            if (!PlayerDown.UseHeld) { p.Message(MessageHud.MessageType.Center, HowTo(name)); return; }
            s_v = v;
            s_p = down;
            s_start = Time.time;
            s_hits.Start(p.GetHealth());
            try { p.StartEmote("kneel", false); } catch { }
        }

        private static string HowTo(string name) => Localization.instance.Localize($"Hold $KEY_Use beside {name} for {KnockOut.PlayerHelpSeconds:0} s to help them up");

        private static void Stop(Player p, string why)
        {
            if (p != null && !string.IsNullOrEmpty(why)) p.Message(MessageHud.MessageType.Center, why);
            try { if (p != null && p.InEmote()) p.StopEmote(); } catch { }
            PlayerDown.Unclaim(p);
            s_v = null;
            s_p = null;
            HideRing();
        }

        public static void Tick(Player p)
        {
            if (s_v is null && s_p is null) return;
            Villager v = s_v;
            Player o = s_p;
            bool there = v is null ? (bool)o : v && v.IsValid;
            if (p == null || p.IsDead() || !there) { Stop(p, null); return; }
            if (PlayerDown.Me || !(v is null ? PlayerDown.IsDown(o) : v.IsDown)) { Stop(p, null); return; }
            string name = v is null ? o.GetPlayerName() : v.VName;
            if (Vector3.Distance(p.transform.position, (v is null ? o.transform : v.transform).position) > Reach) { Stop(p, "Stopped helping"); return; }
            if (!PlayerDown.UseHeld) { Stop(p, HowTo(name)); return; }
            if (s_hits.TooMuch(p.GetHealth(), p.GetMaxHealth())) { Stop(p, "Hit too hard! Start again"); return; }
            if (o) PlayerDown.Claim(p, o);
            float left = KnockOut.PlayerHelpSeconds - (Time.time - s_start);
            if (left <= 0f)
            {
                Stop(p, null);
                if (v is null) PlayerDown.AskRevive(o, p.GetPlayerName());
                else v.RequestRevive(p.GetPlayerName());
                return;
            }
            ShowRing(1f - left / KnockOut.PlayerHelpSeconds, name);
        }

        public static void ResetWorld() { s_v = null; s_p = null; s_ring = null; }
    }

    /// <summary>Lying on the ground, knocked out. Comes before everything else.</summary>
    internal class DownLayer : BrainLayer
    {
        public DownLayer(Villager v) : base(v) { }
        public override string Name => "knocked out";
        public override bool AtCamp => true;

        private float m_left = -1f;

        public override bool Wants() => V.IsDown;

        public override bool Tick(float dt)
        {
            V.StopMoving();
            if (Specialisations.TryGetUp(V)) return false; // Holdfast, once a fight
            V.m_pose.HoldGround();
            KnockOut.CountDown(V, ref m_left, dt);
            V.SetStatus($"knocked out ({m_left:0} s left)");
            if (m_left <= 0f) { m_left = -1f; KnockOut.Finish(V); }
            return false;
        }

        public override void Leave() { m_left = -1f; V.m_pose.Release(true); }
    }

    /// <summary>
    /// A friend is down nearby: go and help them up. The copy before the fight is a Reviver's for villagers; for a player who
    /// is down any companion may break off from its fight there (DownRules.Goes says who and when).
    /// </summary>
    internal class HelpLayer : BrainLayer
    {
        public HelpLayer(Villager v, bool first = false) : base(v) { m_first = first; }
        public override string Name => m_first ? "help a friend first" : "help a friend";
        public override bool AtCamp => true;

        private readonly bool m_first; // the copy before the fight
        private Villager m_friend;
        private Player m_player;       // a player who is down goes before a villager who is
        private float m_with;
        private bool m_knelt;  // on its knees beside the friend
        private HelpHits m_hits; // what it lost while helping (too much starts it over)

        public override bool Wants()
        {
            m_friend = null;
            Player was = m_player;
            m_player = null;
            if (V.CurrentMode == Villager.Mode.Wild || V.IsDown) return false;
            m_player = PlayerDown.ToHelp(V, was, m_first);
            if (was != null && m_player == null) PlayerDown.Unclaim(V.m_humanoid);
            if (m_player != null) { if (m_player != was) m_with = 0f; return true; }
            if (!KnockOut.Enabled) return false;
            if (m_first && !Specialisations.Has(V, Specialisations.Path.Reviver)) return false;
            if (KnockOut.JustRaised(V)) return false; // back on its feet a moment ago: not straight back to the danger
            float best = 20f;
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == V || !o.IsValid || o.OwnerId != V.OwnerId || !o.IsDown) continue;
                float d = Vector3.Distance(o.transform.position, V.transform.position);
                if (d < best) { best = d; m_friend = o; }
            }
            return m_friend != null;
        }

        public override bool Tick(float dt)
        {
            if (!(m_player ? PlayerDown.IsDown(m_player) : m_friend && m_friend.IsDown)) { StandUp(); return false; }
            Vector3 at = m_player ? m_player.transform.position : m_friend.transform.position;
            string name = m_player ? m_player.GetPlayerName() : m_friend.VName;
            if (m_player) PlayerDown.Claim(V.m_humanoid, m_player);
            if (Vector3.Distance(V.transform.position, at) > 1.6f)
            {
                if (m_knelt) { m_knelt = false; Emotes.Stop(V); }
                V.SetStatus($"running to help {name} up");
                V.MoveTo(at, 1.3f, dt);
                m_with = 0f;
                return false;
            }
            V.StopMoving();
            V.m_ai.LookAt(at);
            if (m_with <= 0f) { m_hits.Start(V.m_humanoid.GetHealth()); if (!m_knelt) { m_knelt = true; Emotes.Play(V, "kneel|comehere"); } }
            // hurt too much while helping: start again
            if (m_hits.TooMuch(V.m_humanoid.GetHealth(), V.m_humanoid.GetMaxHealth())) { m_with = 0f; V.SetStatus($"hit while helping {name} up"); return false; }
            m_with += dt;
            float need = KnockOut.HelpSeconds(V);
            V.SetStatus($"helping {name} up ({Mathf.Max(0f, need - m_with):0.0} s)");
            if (m_with >= need)
            {
                m_with = 0f;
                bool half = Specialisations.Has(V, Specialisations.Path.Reviver);
                if (m_player) PlayerDown.AskRevive(m_player, V.VName, half ? 0.5f : -1f);
                else if (half) m_friend.RequestRevive(V.VName, 0.5f);
                else m_friend.RequestRevive(V.VName);
            }
            return false;
        }

        public override void Leave()
        {
            StandUp();
            PlayerDown.Unclaim(V.m_humanoid);
            m_player = null;
            V.StopMoving();
        }

        /// <summary>The friend is up (whoever helped) or it gave up: off its knees and back to what it was doing.</summary>
        private void StandUp()
        {
            m_with = 0f;
            if (m_knelt) { m_knelt = false; Emotes.Stop(V); }
            if ((V.Status ?? "").StartsWith("helping ") || (V.Status ?? "").StartsWith("running to help ") || (V.Status ?? "").StartsWith("hit while helping"))
                V.SetStatus("");
        }
    }
}
