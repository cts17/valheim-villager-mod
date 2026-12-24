using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Players go down before they die, as villagers do (KnockOut): on the ground at 1 health for DownSeconds, while
    /// another player (E, 3 s beside them) or a companion can help them up. When nobody does, or a creature hits them again after
    /// the first few seconds, they die as they always would.
    ///
    /// Only the game's own check for death is held back (Character.CheckDeath). The death itself, when it comes, is the
    /// game's from start to finish: tombstone, skills, stats, respawn, and whatever other mods do with any of them.
    ///
    /// Your own game decides everything about you. The others read it from your character's data: when you went down, and
    /// the seconds you have left. Whoever helps you up tells your game. What must outlast a logout (being down, and having
    /// been helped up lately) is kept on the character, so leaving the world is no way out: you come back still down.
    /// </summary>
    internal static class PlayerDown
    {
        private static readonly int K_DownAt = "vlg_pdown_at".GetStableHashCode();      // on the player: when they went down (0: they aren't)
        private static readonly int K_Left = "vlg_pdown_left".GetStableHashCode();      // seconds left, written about once a second
        private static readonly int K_Helping = "vlg_helping".GetStableHashCode();      // on a villager or player: the player id they're helping up
        private static readonly int K_HelpingAt = "vlg_helping_at".GetStableHashCode(); // when that was last true, so a claim left behind runs out

        private const string ReviveRpc = "VLG_PlayerRevive", NewsRpc = "VLG_PlayerDownNews";
        private const string SaveDown = "vlg_down", SaveShaken = "vlg_shaken"; // Player.m_customData
        private const string LieAnim = "attach_bed"; // as a knocked-out villager
        private const float GiveUpHold = 2f;

        public static bool Enabled => VillagerConfig.PlayerKnockOut.Value;

        // ---------- any player, on any game ----------

        private static ZDO ZdoOf(Character c) => c != null && c.m_nview != null && c.m_nview.IsValid() ? c.m_nview.GetZDO() : null;

        public static bool IsDown(Player p)
        {
            ZDO z = p ? ZdoOf(p) : null;
            return z != null && z.GetLong(K_DownAt, 0L) != 0L && !p.IsDead();
        }

        public static float SecondsLeft(Player p)
        {
            if (p == s_me && s_isDown) return s_left;
            ZDO z = p ? ZdoOf(p) : null;
            return z != null ? Mathf.Max(0f, z.GetFloat(K_Left, 0f)) : 0f;
        }

        /// <summary>You, on this game.</summary>
        public static bool Me => s_isDown && s_me != null;

        // everyone down whom this game has loaded, looked up four times a second
        private static readonly List<Player> s_fallen = new List<Player>();
        private static readonly List<Player> s_was = new List<Player>();
        private static readonly Dictionary<int, float> s_signAt = new Dictionary<int, float>();
        private static float s_trackAt;

        private static void Track()
        {
            s_was.Clear();
            s_was.AddRange(s_fallen);
            s_fallen.Clear();
            foreach (Player p in Player.GetAllPlayers()) if (IsDown(p)) s_fallen.Add(p);
            foreach (Player p in s_was)
            {
                if (s_fallen.Contains(p)) continue;
                KnockOut.TrackPlayer(p, false);
                if (!p) continue;
                s_signAt.Remove(p.GetInstanceID());
                DownedPlayer d = p.GetComponent<DownedPlayer>();
                if (d != null) UnityEngine.Object.Destroy(d);
            }
            foreach (Player p in s_fallen)
            {
                KnockOut.TrackPlayer(p, true); // creatures lose interest, on whichever game runs them
                if (p == Player.m_localPlayer) continue;
                if (p.GetComponent<DownedPlayer>() == null) p.gameObject.AddComponent<DownedPlayer>(); // E on them
                int id = p.GetInstanceID();
                if (s_signAt.TryGetValue(id, out float at) && Time.time < at) continue;
                s_signAt[id] = Time.time + 10f;
                Speech.Show(p.gameObject, "Down! Help me up", 9f, 60f);
            }
        }

        public static string HoverText(Player p) => Localization.instance.Localize(
            $"{p.GetPlayerName()}\n<color=#ff8080>Down: {SecondsLeft(p):0} s left</color>\n[<color=yellow><b>$KEY_Use</b></color>] Help up (stay 3 s, unhit)");

        // ---------- setting up ----------

        private static StatusEffect s_effect;

        /// <summary>From Plugin.Awake: the Shaken status effect, shown with the others.</summary>
        public static void RegisterEffect()
        {
            s_effect = ScriptableObject.CreateInstance<StatusEffect>();
            s_effect.name = "VLG_Shaken";
            s_effect.m_name = "Shaken";
            s_effect.m_tooltip = "You were helped up a short while ago. While this lasts, a killing blow kills you.";
            s_effect.m_ttl = 300f;
            Jotunn.Managers.ItemManager.Instance.AddStatusEffect(new Jotunn.Entities.CustomStatusEffect(s_effect, false));
        }

        public static void RegisterRpcs()
        {
            ZRoutedRpc.instance.Register<long, string, float>(ReviveRpc, RPC_Revive);
            ZRoutedRpc.instance.Register<long, string, Vector3, float>(NewsRpc, RPC_News);
        }

        /// <summary>
        /// Lying there you move nothing, use nothing and open nothing, but can look round, chat and open the menu. Each patch
        /// stands alone: one the game no longer has a place for is logged and left out.
        /// </summary>
        public static void Patch(Harmony h)
        {
            Hook(h, typeof(Player), "SetControls", nameof(StillPrefix), null);
            Hook(h, typeof(Player), "TakeInput", null, nameof(InputPostfix));
            Hook(h, typeof(InventoryGui), "Show", nameof(StillPrefix), null);
            MethodInfo hover = AccessTools.DeclaredMethod(typeof(Player), "GetHoverText"); // else the one on Character (Patches) does it
            if (hover != null) h.Patch(hover, postfix: new HarmonyMethod(typeof(PlayerDown), nameof(HoverPostfix)));
        }

        private static void Hook(Harmony h, Type type, string name, string prefix, string postfix)
        {
            try
            {
                MethodInfo m = AccessTools.Method(type, name);
                if (m == null) { Plugin.Log.LogWarning($"{type.Name}.{name} not found; a player who is down can still use it"); return; }
                h.Patch(m, prefix: prefix != null ? new HarmonyMethod(typeof(PlayerDown), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(PlayerDown), postfix) : null);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not hold {type.Name}.{name} back for a player who is down: {e.Message}"); }
        }

        private static bool StillPrefix() => !Me;

        private static void InputPostfix(ref bool __result) { if (Me) __result = false; }

        private static void HoverPostfix(Player __instance, ref string __result) { if (IsDown(__instance)) __result = HoverText(__instance); }

        internal static void ResetWorld()
        {
            Forget();
            s_me = null;
            s_fallen.Clear();
            s_was.Clear();
            s_signAt.Clear();
            s_trackAt = 0f;
            PlayerDownHud.Reset();
        }

        // ---------- you ----------

        private static Player s_me;
        private static bool s_isDown, s_finishing;
        private static float s_left, s_saved, s_downAt, s_sinking, s_held, s_safeUntil, s_poseAt;
        private static HitData s_blow; // what put you down: the death is still its doing when nobody comes

        /// <summary>How far through giving up, 0 to 1.</summary>
        public static float GivingUp => Mathf.Clamp01(s_held / GiveUpHold);

        private static void Forget()
        {
            s_isDown = s_finishing = false;
            s_left = s_saved = s_sinking = s_held = s_safeUntil = 0f;
            s_blow = null;
        }

        /// <summary>
        /// The game found your health at 0 and is about to have you die. True: not now (you're down instead). When you were
        /// down already, this is the end of it, and the game goes on with the death.
        /// </summary>
        internal static bool Catch(Player p, HitData blow)
        {
            if (s_isDown && p == s_me)
            {
                if (s_finishing && s_blow != null) p.m_lastHit = s_blow;
                GetUp(p);
                return false;
            }
            if (p != s_me) Meet(p); // died before the first frame's look at the character
            string cause = blow != null ? blow.m_hitType.ToString() : null;
            bool down = DownRules.GoesDown(new DownRules.Fall
            {
                Enabled = Enabled,
                Cause = cause,
                Sinking = p.IsSwimming() || Lava.At(p.transform.position),
                Helpers = Enabled && AnyHelp(p),
                EvenAlone = VillagerConfig.PlayerDownAlone.Value,
                Shaken = ShakenFor(p) > 0f,
            });
            if (!down) { Save(p, SaveShaken, null); return false; } // dead: a fresh start
            GoDown(p, blow, Mathf.Max(5f, VillagerConfig.DownSeconds.Value));
            return true;
        }

        /// <summary>
        /// A hit on you, before the game counts it. False: it does nothing. That's most of them while you're down (DownRules.Finishes),
        /// and all of them for a moment once you're up again.
        /// </summary>
        internal static bool Lands(Player p, HitData hit)
        {
            if (p == null || hit == null || p != s_me || s_finishing) return true;
            string cause = hit.m_hitType.ToString();
            if (!s_isDown) return Time.time >= s_safeUntil || DownRules.Hopeless(cause);
            Character by = hit.GetAttacker();
            Player foe = by as Player;
            return DownRules.Finishes(cause, Time.time - s_downAt,
                by != null && foe == null && !by.IsTamed() && by.GetComponent<Villager>() == null,
                foe != null && foe != p && foe.IsPVPEnabled() && p.IsPVPEnabled());
        }

        private static void GoDown(Player p, HitData blow, float seconds)
        {
            ZDO z = ZdoOf(p);
            if (z == null) return;
            s_isDown = true;
            s_finishing = false;
            s_left = s_saved = seconds;
            s_downAt = Time.time;
            s_sinking = s_held = 0f;
            s_blow = blow;
            p.SetHealth(1f);
            z.Set(K_Left, seconds);
            z.Set(K_DownAt, Orders.Now);
            Save(p, SaveDown, seconds.ToString("0", CultureInfo.InvariantCulture));
            LetGoOfEverything(p);
            Lie(p, true);
            Track();
            CombatDriver.NudgeNear(p.transform.position, DownRules.FollowerRange, null); // whoever is near decides at once
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, NewsRpc, p.GetPlayerID(), p.GetPlayerName(), p.transform.position, seconds);
        }

        /// <summary>Out of a chair, off the helm or saddle, no swing held on, and every window shut.</summary>
        private static void LetGoOfEverything(Player p)
        {
            Call(p, "StopDoodadControl");
            Call(p, "AttachStop");
            try { if (p.InEmote()) p.StopEmote(); } catch { }
            p.SetMoveDir(Vector3.zero);
            p.SetRun(false);
            foreach (string held in s_heldFields)
            {
                FieldInfo f = AccessTools.Field(typeof(Player), held);
                if (f != null && f.FieldType == typeof(bool)) f.SetValue(p, false);
            }
            Call(p, "HideHandItems");
            if (InventoryGui.instance != null && InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            EscCloses.CloseAll();
        }

        // what SetControls last wrote: it isn't called again until you're up
        private static readonly string[] s_heldFields =
            { "m_attack", "m_attackHold", "m_secondaryAttack", "m_secondaryAttackHold", "m_blocking", "m_autoRun", "m_crouchToggled" };

        private static void Call(Player p, string method)
        {
            try
            {
                MethodInfo m = AccessTools.Method(typeof(Player), method);
                if (m == null) return;
                ParameterInfo[] ps = m.GetParameters();
                var args = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++)
                {
                    if (!ps[i].HasDefaultValue) return;
                    args[i] = ps[i].DefaultValue;
                }
                m.Invoke(p, args);
            }
            catch (Exception e) { VLog.Once("pdown-" + method, $"Player.{method} failed for a player going down: {e.Message}"); }
        }

        private static void Lie(Player p, bool down)
        {
            s_poseAt = Time.time + 1f;
            if (p.m_zanim != null) p.m_zanim.SetBool(LieAnim, down);
        }

        /// <summary>No longer down: helped up, or about to die.</summary>
        private static void GetUp(Player p)
        {
            Forget();
            ZDO z = ZdoOf(p);
            if (z != null) z.Set(K_DownAt, 0L);
            Save(p, SaveDown, null);
            Lie(p, false);
            PlayerDownHud.Hide();
            Track();
        }

        /// <summary>Nobody came, or you gave up: health to 0, and the game's own check does the rest.</summary>
        private static void Finish(Player p)
        {
            s_finishing = true;
            p.SetHealth(0f);
        }

        /// <summary>From whoever helped you up.</summary>
        internal static void AskRevive(Player who, string by, float share = -1f)
        {
            ZDO z = who ? ZdoOf(who) : null;
            if (z != null && ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(z.GetOwner(), ReviveRpc, who.GetPlayerID(), by ?? "someone", share);
        }

        private static void RPC_Revive(long sender, long playerId, string by, float share)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p != s_me || !s_isDown || s_finishing || p.IsDead() || p.GetPlayerID() != playerId) return;
            GetUp(p);
            float back = Mathf.Max(VillagerConfig.ReviveHealth.Value, Mathf.Min(share, 0.75f)); // a Reviver gives more
            p.SetHealth(Mathf.Max(1f, p.GetMaxHealth() * Mathf.Clamp01(back)));
            s_safeUntil = Time.time + DownRules.Grace;
            Shake(p);
            p.Message(MessageHud.MessageType.Center, $"{by} helped you up");
        }

        // ---------- shaken: not twice in a row ----------

        private static void Shake(Player p)
        {
            float seconds = Mathf.Max(0f, VillagerConfig.PlayerDownAgain.Value);
            if (seconds <= 0f) return;
            // by the clock on the wall: logging out and in, or sleeping the night away, doesn't shorten it
            Save(p, SaveShaken, DateTime.UtcNow.AddSeconds(seconds).Ticks.ToString(CultureInfo.InvariantCulture));
            ShowShaken(p, seconds);
        }

        private static float ShakenFor(Player p)
        {
            if (VillagerConfig.PlayerDownAgain.Value <= 0f || p.m_customData == null || !p.m_customData.TryGetValue(SaveShaken, out string s)
                || !long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long until)) return 0f;
            double left = new TimeSpan(until - DateTime.UtcNow.Ticks).TotalSeconds;
            return left > VillagerConfig.PlayerDownAgain.Value + 5f ? 0f : Mathf.Max(0f, (float)left); // a clock set back: not for ever
        }

        private static void ShowShaken(Player p, float seconds)
        {
            if (s_effect == null) return;
            try
            {
                SEMan seman = p.GetSEMan();
                if (s_effect.m_icon == null) s_effect.m_icon = VillagerIcons.Find("TrophySkeleton|BoneFragments");
                s_effect.m_ttl = seconds;
                StatusEffect have = seman.GetStatusEffect(s_effect.NameHash());
                if (have != null) { have.m_ttl = seconds; have.ResetTime(); return; }
                seman.AddStatusEffect(s_effect, true);
            }
            catch (Exception e) { VLog.Once("shaken-se", "The Shaken effect couldn't be shown (it still counts): " + e.Message); }
        }

        private static void Save(Player p, string key, string value)
        {
            if (p.m_customData == null) return;
            if (value == null) p.m_customData.Remove(key);
            else p.m_customData[key] = value;
        }

        // ---------- every frame ----------

        /// <summary>On every game, a server with no player too (p is null there).</summary>
        public static void Tick(Player p)
        {
            if (Time.time >= s_trackAt) { s_trackAt = Time.time + 0.25f; Track(); }
            if (p == null) return;
            if (p != s_me) Meet(p);
            if (!s_isDown) { NearHand(p); return; }
            if (p.IsDead()) { GetUp(p); return; }
            if (s_finishing) return; // the game's next check for death ends it

            s_left -= Time.deltaTime;
            if (s_saved - s_left >= 1f)
            {
                s_saved = s_left;
                ZdoOf(p)?.Set(K_Left, Mathf.Max(0f, s_left));
                Save(p, SaveDown, Mathf.Max(1f, s_left).ToString("0", CultureInfo.InvariantCulture));
            }
            if (p.GetHealth() > 1f) p.SetHealth(1f); // no food, mead or staff heals you on the ground
            if (Time.time >= s_poseAt) Lie(p, true);
            s_sinking = p.IsSwimming() || Lava.At(p.transform.position) ? s_sinking + Time.deltaTime : 0f;
            // a press that began before you fell (you were at a chest, or fighting on) isn't giving up
            bool use = Time.time - s_downAt > 1f && !Typing() && (ZInput.GetButton("Use") || ZInput.GetButton("JoyUse"));
            s_held = use ? s_held + Time.deltaTime : 0f;
            if (s_left <= 0f || s_sinking >= DownRules.SinkAfter || s_held >= GiveUpHold) { Finish(p); PlayerDownHud.Hide(); return; }
            PlayerDownHud.Show(p, s_left);
        }

        private static bool Typing() => global::Console.IsVisible() || (Chat.instance != null && Chat.instance.HasFocus()) || TextInput.IsVisible() || Menu.IsVisible();

        /// <summary>A character new to this game: spawned, or just come into the world. Down when they left it: still down.</summary>
        private static void Meet(Player p)
        {
            Forget();
            s_me = p;
            float shaken = ShakenFor(p);
            if (shaken > 0f) ShowShaken(p, shaken);
            if (p.m_customData == null || !p.m_customData.TryGetValue(SaveDown, out string s)) return;
            // healthy again: they've been playing without the mod since
            if (Enabled && !p.IsDead() && p.GetHealth() <= 5f && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float left))
                GoDown(p, null, Mathf.Clamp(left, 10f, Mathf.Max(10f, VillagerConfig.DownSeconds.Value)));
            else Save(p, SaveDown, null);
        }

        /// <summary>E right beside someone who's down, with nothing else under the crosshair: they lie lower than you look.</summary>
        private static void NearHand(Player p)
        {
            if (s_fallen.Count == 0 || Typing() || InventoryGui.IsVisible() || p.GetHoverObject() != null || !(ZInput.GetButtonDown("Use") || ZInput.GetButtonDown("JoyUse"))) return;
            foreach (Player o in s_fallen)
                if (o && o != p && Vector3.Distance(o.transform.position, p.transform.position) <= 2f) { PlayerHelpUp.Begin(p, o); return; }
        }

        // ---------- news ----------

        private static void RPC_News(long sender, long playerId, string name, Vector3 at, float seconds)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.GetPlayerID() == playerId) { ReactNear(playerId, name, at); return; }
            float d = Vector3.Distance(p.transform.position, at);
            p.Message(d < 100f ? MessageHud.MessageType.Center : MessageHud.MessageType.TopLeft,
                $"{name} is down{(d < 100f ? "! Help them up (E, 3 s)" : $", {d:0} m away. Help them up")} within {seconds:0} s");
            ReactNear(playerId, name, at);
        }

        /// <summary>A villager beside them says something, from the one game that runs it.</summary>
        private static void ReactNear(long playerId, string name, Vector3 at) => Reactions.PlayerDown(playerId, name, at);

        // ---------- who can help, and who does ----------

        /// <summary>
        /// Whether this villager would help this player up: their own always, another player's when they don't have PvP on.
        /// Wanderers don't.
        /// </summary>
        private static bool Willing(Villager v, Player p) =>
            v != null && v.IsValid && v.CurrentMode != Villager.Mode.Wild && !v.IsDown && v.m_humanoid != null && !v.m_humanoid.IsDead()
            && !Expedition.IsAway(v) && (v.OwnerId == p.GetPlayerID() || !p.IsPVPEnabled());

        private static bool Follows(Villager v, Player p) => v.CurrentMode == Villager.Mode.Follow && v.OwnerId == p.GetPlayerID();

        private static bool InRange(Villager v, Player p, out float d)
        {
            d = Vector3.Distance(v.transform.position, p.transform.position);
            return d <= (Follows(v, p) ? DownRules.FollowerRange : DownRules.VillagerRange);
        }

        /// <summary>
        /// Somebody who could come: another player anywhere in the world, one of your followers on their feet (they come back to
        /// you, and the call key works lying down), or any friendly villager close by.
        /// </summary>
        private static bool AnyHelp(Player p)
        {
            if (ZNet.instance != null && ZNet.instance.GetPlayerList().Count > 1) return true;
            foreach (Villager v in Villager.Instances)
                if (Willing(v, p) && (Follows(v, p) || InRange(v, p, out _))) return true;
            return false;
        }

        /// <summary>The same, for what you're told while you lie there.</summary>
        internal static bool HelpAbout(Player p) => AnyHelp(p);

        private static bool Claims(ZDO z, long playerId) =>
            z != null && z.GetLong(K_Helping, 0L) == playerId && Orders.SecondsSince(z.GetLong(K_HelpingAt, 0L)) < 3f;

        /// <summary>Called while on the way to a player, or kneeling by them: everyone sees it, and the rest carry on fighting.</summary>
        internal static void Claim(Character helper, Player who)
        {
            ZDO z = ZdoOf(helper);
            if (z == null || !z.IsOwner() || !who) return;
            if (z.GetLong(K_Helping, 0L) != who.GetPlayerID()) z.Set(K_Helping, who.GetPlayerID());
            if (Orders.SecondsSince(z.GetLong(K_HelpingAt, 0L)) >= 1f) z.Set(K_HelpingAt, Orders.Now);
        }

        internal static void Unclaim(Character helper)
        {
            ZDO z = ZdoOf(helper);
            if (z != null && z.IsOwner() && z.GetLong(K_Helping, 0L) != 0L) z.Set(K_Helping, 0L);
        }

        /// <summary>Who's coming to this player, or already beside them; "" when nobody is.</summary>
        internal static string HelperOf(Player who, out bool beside)
        {
            beside = false;
            string name = "";
            long id = who.GetPlayerID();
            float best = float.MaxValue;
            foreach (Player o in Player.GetAllPlayers())
                if (o && o != who && Claims(ZdoOf(o), id)) Closer(o.transform.position, o.GetPlayerName());
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && Claims(v.Zdo, id)) Closer(v.transform.position, v.VName);
            beside = best <= 2.6f;
            return name;

            void Closer(Vector3 at, string n)
            {
                float d = Vector3.Distance(at, who.transform.position);
                if (d < best) { best = d; name = n; }
            }
        }

        private static float Turn(Villager v, float d) => DownRules.Turn(d,
            v.m_combat != null && v.m_combat.Role == CombatRole.Role.Healer, Specialisations.Has(v, Specialisations.Path.Reviver));

        private static float Share(Villager v) => v.m_humanoid.GetHealth() / Mathf.Max(1f, v.m_humanoid.GetMaxHealth());

        /// <summary>Whoever is hounded or badly hurt isn't in line until the last seconds, or nobody would go.</summary>
        private static bool Free(Villager v) => Share(v) >= 0.25f && Threats.After(v.m_humanoid, 12f).Count == 0;

        private static bool FirstInLine(Villager v, Player p, float mine, bool last, bool fight)
        {
            foreach (Villager o in Villager.Instances)
            {
                if (o == v || !Willing(o, p) || !InRange(o, p, out float d)) continue;
                float turn = Turn(o, d);
                if (turn > mine || (Mathf.Approximately(turn, mine) && After(o.Zdo.m_uid, v.Zdo.m_uid))) continue;
                if (last || (Free(o) && (fight || !o.InCombat))) return false; // out of the fight yourself, you go before one who's in it
            }
            return true;
        }

        private static bool After(ZDOID a, ZDOID b) => a.UserID != b.UserID ? a.UserID > b.UserID : a.ID > b.ID;

        /// <summary>
        /// The player this villager goes to help up now, or null (on the game that runs it). fighting: before its fight has had
        /// its say, so it may break off from one; without, there's no fight for it.
        /// </summary>
        internal static Player ToHelp(Villager v, Player now, bool fighting)
        {
            if (s_fallen.Count == 0) return null;
            Player p = null;
            float best = float.MaxValue, dist = 0f;
            foreach (Player o in s_fallen)
            {
                if (!IsDown(o) || !Willing(v, o) || !InRange(v, o, out float d)) continue;
                float rank = d - (o.GetPlayerID() == v.OwnerId ? 30f : 0f) - (o == now ? 10f : 0f); // your leader first, then the nearest
                if (rank < best) { best = rank; p = o; dist = d; }
            }
            if (p == null) return null;
            float left = SecondsLeft(p);
            bool last = left <= DownRules.LastChance;
            if (!last && KnockOut.JustRaised(v)) return null;
            Vector3 at = p.transform.position;
            bool fight = fighting && Threats.CountNear(v.transform.position, 30f) > 0;
            bool taken = false, others = false;
            long id = p.GetPlayerID();
            foreach (Player o in Player.GetAllPlayers())
            {
                if (!o || o == p || o.IsDead() || IsDown(o)) continue;
                if (Claims(ZdoOf(o), id)) taken = true;
                else if (Vector3.Distance(o.transform.position, at) < 25f) others = true;
            }
            foreach (Villager o in Villager.Instances)
            {
                if (o == v || !Willing(o, p)) continue;
                if (Claims(o.Zdo, id)) taken = true;
                else if (o.InCombat && Vector3.Distance(o.transform.position, at) < 25f) others = true;
            }
            return DownRules.Goes(new DownRules.Aid
            {
                Fighting = fight,
                Reviver = Specialisations.Has(v, Specialisations.Path.Reviver),
                Nearest = FirstInLine(v, p, Turn(v, dist), last, fight),
                Taken = taken,
                Already = p == now,
                Hounded = fight && Threats.After(v.m_humanoid, 12f).Count > 0,
                EnemyBy = fight && Threats.CountNear(at, 6f) > 0,
                OthersFight = others,
                Health = Share(v),
                SecondsLeft = left,
            }) ? p : null;
        }

        /// <summary>Aboard a ship nobody walks about: the one seated nearest helps from where it is.</summary>
        internal static Player ToHelpAboard(Villager v, Ship ship)
        {
            if (s_fallen.Count == 0 || ship == null) return null;
            foreach (Player p in s_fallen)
                if (IsDown(p) && Willing(v, p) && InRange(v, p, out float d) && ShipSeats.LeaderShip(p) == ship && FirstInLine(v, p, Turn(v, d), true, false)) return p;
            return null;
        }
    }

    /// <summary>The game's check for death: a player goes down first. After any other mod's say, and only when they'd still die.</summary>
    [HarmonyPatch(typeof(Character), "CheckDeath")]
    internal static class PlayerDeathNet
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Character __instance, HitData ___m_lastHit)
        {
            try
            {
                if (!(__instance is Player p) || p != Player.m_localPlayer || p.IsDead() || p.GetHealth() > 0f) return true;
                return !PlayerDown.Catch(p, ___m_lastHit);
            }
            catch (Exception e)
            {
                VLog.Once("pdown-death", "Going down failed, so the death went on as usual: " + e);
                return true;
            }
        }
    }

    /// <summary>On another player's character while they're down: E helps them up.</summary>
    internal class DownedPlayer : MonoBehaviour, Interactable
    {
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            Player me = user as Player, them = GetComponent<Player>();
            if (hold || me == null || them == null || me == them || !PlayerDown.IsDown(them)) return false;
            PlayerHelpUp.Begin(me, them);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
