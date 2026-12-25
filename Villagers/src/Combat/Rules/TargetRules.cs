using System;
using System.Collections.Generic;

// Pure rules: no UnityEngine, no game types. The rules test project (Tests/RulesTests) compiles this file on its own,
// so keep it that way: plain numbers, flags and enums in, a pick out.
namespace Villagers
{
    /// <summary>
    /// Why a villager picked the enemy it fights. Behaviour checks these, never the words shown in the status line or
    /// the fight log (PickReasons.Text), so rewording a line can't change who fights whom.
    /// </summary>
    internal enum PickReason : byte
    {
        None,
        YouSaidAttack,     // "you said attack": the wheel's Attack my target
        FriendWasHurt,     // "helping a friend": it hurt a villager this one is friends with
        ProtectingFriend,  // "protecting a friend": Protective, it hurt a villager nearby
        YourTarget,        // "your target": you hit it last, or you're swinging at it
        PullingOff,        // "pulling it off <whose>": a tank peels it off someone hurt
        AfterMe,           // "after me"
        Cornered,          // "cornered": a worker with one on top of it
        ProtectingYou,     // "protecting <you>": it's after you
        AfterYourVillager, // "helping a friend": it's after one of your villagers
        AfterOtherParty,   // "helping another player's party"
        Nearest,           // "nearest enemy"
        ThickOfThem,       // "the thick of them": Stormcaller
        Reeling,           // "hitting it while it reels"
        ClearShot,         // "a clear shot": an archer switched to one it can see
        LatchedOnMe,       // "latched onto me": a tick
        LatchedOnFriend,   // "latched onto a friend"
    }

    internal static class PickReasons
    {
        /// <summary>The words for the status line and the fight log.</summary>
        public static string Text(PickReason r, string ownerName, string whose)
        {
            switch (r)
            {
                case PickReason.YouSaidAttack: return "you said attack";
                case PickReason.FriendWasHurt: return "helping a friend";
                case PickReason.ProtectingFriend: return "protecting a friend";
                case PickReason.YourTarget: return "your target";
                case PickReason.PullingOff: return "pulling it off " + whose;
                case PickReason.AfterMe: return "after me";
                case PickReason.Cornered: return "cornered";
                case PickReason.ProtectingYou: return "protecting " + ownerName;
                case PickReason.AfterYourVillager: return "helping a friend";
                case PickReason.AfterOtherParty: return "helping another player's party";
                case PickReason.Nearest: return "nearest enemy";
                case PickReason.ThickOfThem: return "the thick of them";
                case PickReason.Reeling: return "hitting it while it reels";
                case PickReason.ClearShot: return "a clear shot";
                case PickReason.LatchedOnMe: return "latched onto me";
                case PickReason.LatchedOnFriend: return "latched onto a friend";
                default: return "";
            }
        }

        /// <summary>Picks that stand up for you, this villager or a friend: a Stormcaller doesn't leave these for a crowd.</summary>
        public static bool Defends(PickReason r) =>
            r == PickReason.YourTarget || r == PickReason.AfterMe || r == PickReason.ProtectingYou
            || r == PickReason.FriendWasHurt || r == PickReason.AfterYourVillager || r == PickReason.ProtectingFriend;
    }

    /// <summary>Whom an enemy is after, as this villager sees it.</summary>
    internal enum Victim : byte
    {
        None,          // no one
        Me,            // this villager
        You,           // its owner
        YourVillager,  // another villager of the same owner
        Friend,        // another player not at war with it, or a villager another player hired
        Other,         // anyone else (a player at war, a wild villager, a tame animal)
    }

    /// <summary>
    /// What a villager knows about one enemy when it decides whom to fight. Filled in by CombatDriver.Gather from the
    /// game; the rules only read it.
    /// </summary>
    internal struct EnemyFacts
    {
        /// <summary>On the threat list. False only for the one your order names when it isn't (a deer you pointed at).</summary>
        public bool InNear;
        public bool Dead;
        /// <summary>Never fights back: not a humanoid, or an animal's brain (a deer, a hare).</summary>
        public bool Harmless;
        public bool Staggering;
        /// <summary>From this villager, metres.</summary>
        public float Dist;
        /// <summary>Dist as the party planner sees it (crowding, who hurt whom, an archer's own picks); Dist without Tactics.</summary>
        public float Weighted;
        /// <summary>From you, metres (float.MaxValue: you're not here).</summary>
        public float OwnerDist;
        /// <summary>Its health share, 0..1.</summary>
        public float Hp;
        public Victim After;
        /// <summary>Whom it's after: their health share, or -1 when it has none to speak of (no max health).</summary>
        public float VictimHp;
        public bool VictimDead;
        /// <summary>It hit this villager in the last 8 s.</summary>
        public bool HitMeLately;
        /// <summary>It hit this villager in the last 3 s and is within 3 m: the one a break-off still fights.</summary>
        public bool HitMeJustNow;
        /// <summary>It hit a villager this one is friends with in the last 8 s (Traits).</summary>
        public bool HurtMyFriend;
        /// <summary>It hit a villager within 15 m in the last 8 s (only filled in for a Protective villager).</summary>
        public bool HurtAFriend;
        /// <summary>You hit it within the last 10 s, or a Spotter marked it for you (focus fire).</summary>
        public bool YourFocus;
        /// <summary>YourFocus: how long ago, seconds.</summary>
        public float FocusAge;
        /// <summary>YourFocus: a Spotter's mark, not your own hit.</summary>
        public bool Spotted;
        /// <summary>You're swinging at it (or were, within 8 s).</summary>
        public bool YouSwingAtIt;
        /// <summary>Latched onto this villager (a tick).</summary>
        public bool LatchedOnMe;
        /// <summary>Latched onto you, a player, one of your villagers or a friend.</summary>
        public bool LatchedOnUs;
        /// <summary>The biggest hit it's known to land on a villager (SwingTimes), before armor, for its stars; 0: not known.
        /// Only filled in within RetreatRules.ThreatReach.</summary>
        public float KnownHit;
        /// <summary>Fighters within 6 m of it, itself included (only filled in for a Stormcaller; 0 otherwise).</summary>
        public int Crowd;

        /// <summary>After anyone at all, or it just hit this villager.</summary>
        public bool AfterSomeone => After != Victim.None || HitMeLately;
        public bool AfterMe => After == Victim.Me || HitMeLately;
    }

    /// <summary>One villager's decision, all of it: who it is, what it's doing, and every enemy it knows of.</summary>
    internal sealed class TargetSituation
    {
        public readonly List<EnemyFacts> Enemies = new List<EnemyFacts>();

        // who it is and what it's doing
        public bool Worker;          // at work (not a guard): fights only what corners it
        public bool FollowingYou;    // a companion (Follow mode)
        public bool OwnerHere;       // you're in the world
        public bool Passive, HoldBack, WaitForYou; // stances; WaitForYou: "start fights themselves" off
        public bool BreakOff;        // you said break off, or it was just helped up
        public bool Recovering;      // the break-off is because it was just helped up
        public bool Tactics;         // smart combat on
        public bool FocusFire;       // the focus-fire option is on
        public bool Tank, JumpsOnStagger, ChecksBowLine; // from its role (ChecksBowLine: an archer with its bow out)
        public bool Protective, Duelist, Stormcaller, Bold;

        // distances
        public float Range;          // how far it goes for a fight of its own
        public float YourRange;      // how far it goes for yours
        public float OrderRange;     // how far your Attack order reaches
        public float CorneredRange;
        public float Leash;          // how far from you a companion chases (0: no leash)

        // you, and itself
        public float LeavingFor = -1f; // you've been moving off for this long, seconds (-1: you aren't)
        public float MyHp = 1f;
        public float MyOwnerDist = float.MaxValue;

        // what it was doing
        public int Ordered = -1;     // the enemy your order names (index into Enemies), or -1
        public int Current = -1;     // the one it's fighting now, or -1
        public PickReason CurrentReason;

        public void Clear()
        {
            Enemies.Clear();
            Ordered = Current = -1;
            CurrentReason = PickReason.None;
            LeavingFor = -1f;
            MyHp = 1f;
            MyOwnerDist = float.MaxValue;
        }
    }

    /// <summary>What the rules decided.</summary>
    internal struct TargetPick
    {
        public int Index;            // into TargetSituation.Enemies, or -1: nothing to fight
        public PickReason Reason;
        /// <summary>The pick and reason are the ones it already had (it stays on its fight).</summary>
        public bool Kept;
        /// <summary>For the fight log only: why it let a pick go.</summary>
        public string Dropped;
        public bool ForYou;          // your order, your target, or protecting you: a follower chases it further
        public bool OrderedFight;    // it's fighting what you told it to
        public bool FinishingOff;    // you're leaving, but one more blow finishes it
        public bool FreshPeel;       // a tank's peel onto a new enemy (its taunt starts over)
        public bool JumpedOnStagger; // switched to a reeling enemy (fight log)
    }

    /// <summary>
    /// The one impure step the rules need: an archer whose pick has been out of sight for a while looks for one it can
    /// see. CombatDriver casts rays for it; tests answer as they like.
    /// </summary>
    internal interface ITargetProbe
    {
        int BowLine(int pick, ref PickReason reason);
    }

    /// <summary>
    /// Whom a villager fights, as an ordered list of rules. The first rules make a pick; the later ones keep, change or
    /// drop it. Each rule is a small method below, in the order it runs:
    ///
    ///  picks:   your order, a friend's attacker, Protective, your focus, your swing, a tank's peel, after me,
    ///           after you, after your villagers, after another party, the nearest (then: stay on the current one)
    ///  then:    Duelist stays on its fight; Stormcaller goes for a crowd; the leash; you moving off; break off;
    ///           a reeling enemy; an archer's line; a tick latched on (always last: it wins over everything)
    /// </summary>
    internal static class TargetRules
    {
        /// <summary>How much closer a new enemy must be before it leaves the one it's fighting (metres).</summary>
        public const float SwitchMargin = 3f;
        public const float StaggerReach = 4f;
        public const float FinishOffReach = 5f;
        public const float FinishOffEnemyHp = 0.25f;
        public const float FinishOffMyHp = 0.4f;
        public const float FinishOffSeconds = 5f;
        public const float PeelBelowHp = 0.7f;
        /// <summary>Your hits this close together (seconds) are one swing.</summary>
        public const float SameSweep = 0.3f;

        public static TargetPick Decide(TargetSituation s, ITargetProbe probe)
        {
            List<EnemyFacts> es = s.Enemies;
            TargetPick p = new TargetPick { Index = -1 };
            int ordered = s.Ordered;

            // ---- picks: the first that finds one wins ----
            if (ordered >= 0 && es[ordered].Dist <= s.OrderRange) Set(ref p, ordered, PickReason.YouSaidAttack);
            bool fights = !s.Worker && !s.Passive;
            if (p.Index < 0 && fights && !s.BreakOff) Set(ref p, FirstWithin(es, s.Range, F_HurtMyFriend), PickReason.FriendWasHurt);
            if (p.Index < 0 && fights && !s.BreakOff && s.Protective) Set(ref p, FirstWithin(es, s.Range, F_HurtAFriend), PickReason.ProtectingFriend);
            if (p.Index < 0 && fights && s.FocusFire) Set(ref p, NewestFocus(s), PickReason.YourTarget);
            if (p.Index < 0 && fights && !s.BreakOff) Set(ref p, FirstWithin(es, s.YourRange, F_YouSwing), PickReason.YourTarget);
            if (p.Index < 0 && fights && !s.BreakOff && s.Tank)
            {
                Set(ref p, Peel(s), PickReason.PullingOff);
                p.FreshPeel = p.Index >= 0 && p.Index != s.Current;
            }
            if (p.Index < 0) AfterMeRule(s, ref p);
            if (p.Index < 0 && fights)
            {
                if (s.OwnerHere) Set(ref p, Closest(es, s.HoldBack ? s.Range : s.YourRange, Want.AfterYou), PickReason.ProtectingYou);
                if (p.Index < 0) Set(ref p, Closest(es, s.Range, Want.AfterYourVillager), PickReason.AfterYourVillager);
                if (p.Index < 0) Set(ref p, Closest(es, s.Range, Want.AfterOtherParty), PickReason.AfterOtherParty);
                if (p.Index < 0 && !s.HoldBack && !s.WaitForYou) Set(ref p, Closest(es, s.Range, Want.Any), PickReason.Nearest);
                if (StaysOnCurrent(s, p.Index)) Keep(ref p, s);
            }

            // ---- then: keep, change or drop it ----
            DuelistOrStormcaller(s, ref p);
            p.ForYou = p.Index >= 0 && (p.Index == ordered || p.Reason == PickReason.YourTarget || p.Reason == PickReason.ProtectingYou);
            LeashRule(s, ref p);
            LeavingRule(s, ref p);
            p.OrderedFight = p.Index >= 0 && p.Index == ordered;
            BreakOffRule(s, ref p);
            StaggerRule(s, ref p);
            if (s.Tactics && s.ChecksBowLine && !s.Worker && !s.BreakOff && p.Index >= 0 && probe != null)
            {
                PickReason r = p.Reason;
                int line = probe.BowLine(p.Index, ref r);
                if (line != p.Index || r != p.Reason) { p.Index = line; p.Reason = r; p.Kept = false; }
            }
            LatchedRule(s, ref p);
            return p;
        }

        private static void Set(ref TargetPick p, int i, PickReason r)
        {
            if (i < 0) return;
            p.Index = i;
            p.Reason = r;
            p.Kept = false;
        }

        private static void Keep(ref TargetPick p, TargetSituation s)
        {
            p.Index = s.Current;
            p.Reason = s.CurrentReason;
            p.Kept = true;
        }

        private static void Drop(ref TargetPick p, string why)
        {
            p.Index = -1;
            p.Reason = PickReason.None;
            p.Kept = false;
            p.Dropped = why;
        }

        // ---------- the picks ----------

        private const int F_HurtMyFriend = 0, F_HurtAFriend = 1, F_YouSwing = 2;

        /// <summary>The first on the list (not the nearest) with the flag, within range.</summary>
        private static int FirstWithin(List<EnemyFacts> es, float range, int flag)
        {
            for (int i = 0; i < es.Count; i++)
            {
                EnemyFacts e = es[i];
                if (!e.InNear || e.Dist > range) continue;
                bool on = flag == F_HurtMyFriend ? e.HurtMyFriend : flag == F_HurtAFriend ? e.HurtAFriend : e.YouSwingAtIt;
                if (on) return i;
            }
            return -1;
        }

        /// <summary>
        /// The enemy you hit last (each keeps its own mark for 10 s, so several can have one). Your own hits come before a
        /// Spotter's marks. Of those hit at about the same time (one sweep), the one it's fighting already, else the nearest.
        /// </summary>
        public static int NewestFocus(TargetSituation s)
        {
            int best = -1;
            for (int i = 0; i < s.Enemies.Count; i++)
                if (Marked(s, i) && (best < 0 || NewerFocus(s.Enemies[i], s.Enemies[best]))) best = i;
            if (best < 0) return -1;
            EnemyFacts newest = s.Enemies[best];
            float bestD = float.MaxValue;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!Marked(s, i) || e.Spotted != newest.Spotted || e.FocusAge > newest.FocusAge + SameSweep) continue;
                if (i == s.Current) return i;
                if (e.Dist < bestD) { bestD = e.Dist; best = i; }
            }
            return best;
        }

        private static bool Marked(TargetSituation s, int i) =>
            s.Enemies[i].InNear && s.Enemies[i].YourFocus
            && s.Enemies[i].Dist <= (s.HoldBack && s.Enemies[i].Spotted ? s.Range : s.YourRange); // Defensive goes far only for your own hits

        /// <summary>Defensive: it lets this pick come to it. What you ordered, hit or swing at it goes for instead.</summary>
        public static bool LetsItCome(TargetSituation s, TargetPick p)
        {
            if (!s.HoldBack || p.Index < 0 || p.Index == s.Ordered) return false;
            EnemyFacts e = s.Enemies[p.Index];
            return p.Reason != PickReason.YourTarget || (e.YourFocus && e.Spotted && !e.YouSwingAtIt);
        }

        private static bool NewerFocus(EnemyFacts a, EnemyFacts b) =>
            a.Spotted != b.Spotted ? !a.Spotted : a.FocusAge < b.FocusAge;

        /// <summary>A tank: the enemy after the most hurt friend (below 70 %): you, or a villager other than this one.
        /// You and yours come before other players' parties.</summary>
        public static int Peel(TargetSituation s)
        {
            int best = -1;
            float bestHp = PeelBelowHp;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || e.Dist > s.Range || e.VictimDead) continue;
                if (e.After != Victim.You && e.After != Victim.YourVillager && e.After != Victim.Friend) continue;
                float hp = e.VictimHp >= 0f ? e.VictimHp : 1f;
                if (e.After == Victim.Friend) hp += 0.1f;
                if (hp >= bestHp) continue;
                bestHp = hp;
                best = i;
            }
            return best;
        }

        /// <summary>Whoever is after this villager, nearest first; a worker only fights one right on top of it.</summary>
        private static void AfterMeRule(TargetSituation s, ref TargetPick p)
        {
            int after = -1;
            float best = float.MaxValue;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || !e.AfterMe) continue;
                if (e.Dist < best) { best = e.Dist; after = i; }
            }
            float limit = s.Worker ? s.CorneredRange : s.Range;
            if (after >= 0 && best <= limit) Set(ref p, after, s.Worker ? PickReason.Cornered : PickReason.AfterMe);
        }

        internal enum Want { AfterYou, AfterYourVillager, AfterOtherParty, Any, AfterMeOnly }

        /// <summary>
        /// The nearest as the party planner weighs it. Helping a friend, the more hurt the friend the sooner (one at 20 %
        /// counts as 0.6 x as far). The nearest of any leaves harmless animals (a deer, a hare) alone: they never fight
        /// back, so nobody chases one unless you hit it or point at it (your target, your order), and a deer nearby
        /// doesn't send a worker running. AfterMeOnly: strictly nearer than range.
        /// </summary>
        public static int Closest(List<EnemyFacts> es, float range, Want want)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < es.Count; i++)
            {
                EnemyFacts e = es[i];
                if (!e.InNear) continue;
                switch (want)
                {
                    case Want.AfterYou: if (e.After != Victim.You) continue; break;
                    case Want.AfterYourVillager: if (e.After != Victim.YourVillager) continue; break;
                    case Want.AfterOtherParty: if (e.After != Victim.Friend) continue; break;
                    case Want.AfterMeOnly: if (e.After != Victim.Me) continue; break;
                    case Want.Any: if (e.Harmless) continue; break;
                }
                float d = e.Weighted;
                if ((want == Want.AfterYourVillager || want == Want.AfterOtherParty) && e.VictimHp >= 0f)
                    d *= 0.4f + Math.Max(0f, Math.Min(1f, e.VictimHp));
                if (want == Want.AfterMeOnly ? d >= range : d > range) continue;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Stay on the one it's fighting unless the new pick is clearly closer (swapping between two enemies at about the
        /// same distance threw away every combo half-way). But never a deer over a troll that's after someone, nor a
        /// harmless one over any fighter, and a reeling one (double damage) is worth the switch.
        /// </summary>
        public static bool StaysOnCurrent(TargetSituation s, int pick)
        {
            int cur = s.Current;
            if (pick < 0 || cur < 0 || pick == cur || s.CurrentReason == PickReason.None) return false;
            EnemyFacts now = s.Enemies[cur], next = s.Enemies[pick];
            return now.InNear && !now.Dead && now.Dist <= s.Range && now.Dist <= next.Dist + SwitchMargin
                   && !AttackerOverIdle(s, pick)
                   && !(now.Harmless && !next.Harmless)
                   && !(next.Staggering && !now.Staggering);
        }

        /// <summary>The new pick is after someone and what it's fighting now isn't (a boar minding its own business):
        /// the attacker wins, whatever the distance.</summary>
        public static bool AttackerOverIdle(TargetSituation s, int pick)
        {
            bool pickAfter = pick >= 0 && s.Enemies[pick].InNear && s.Enemies[pick].After != Victim.None;
            bool nowAfter = s.Current >= 0 && s.Current != pick && s.Enemies[s.Current].InNear && s.Enemies[s.Current].AfterSomeone;
            return pickAfter && !nowAfter;
        }

        // ---------- what follows the pick ----------

        /// <summary>A Duelist stays on the one it's fighting until it falls. A Stormcaller goes for the thick of them, but
        /// not over your order, what you're fighting, or what's after you, a friend or itself.</summary>
        private static void DuelistOrStormcaller(TargetSituation s, ref TargetPick p)
        {
            if (p.Index < 0 || p.Index == s.Ordered) return;
            int cur = s.Current;
            if (s.Duelist && cur >= 0 && s.CurrentReason != PickReason.None && s.Enemies[cur].InNear && !s.Enemies[cur].Dead
                && s.Enemies[cur].Dist <= s.Range && !AttackerOverIdle(s, p.Index))
            {
                Keep(ref p, s);
                return;
            }
            if (s.Worker || !s.Stormcaller || PickReasons.Defends(p.Reason)) return;
            Set(ref p, Densest(s), PickReason.ThickOfThem);
        }

        /// <summary>Stormcaller: of the fighters within range, the one with the most others within 6 m (3 or more).</summary>
        public static int Densest(TargetSituation s)
        {
            int best = -1, bestN = 2;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || e.Dead || e.Harmless || e.Dist > s.Range) continue;
                if (e.Crowd > bestN) { bestN = e.Crowd; best = i; }
            }
            return best;
        }

        /// <summary>A companion doesn't chase far from you, except what you pointed at or what's right on top of it.</summary>
        private static void LeashRule(TargetSituation s, ref TargetPick p)
        {
            if (p.Index < 0 || p.Index == s.Ordered || p.ForYou || !s.FollowingYou || !s.OwnerHere || s.Leash <= 0f) return;
            EnemyFacts e = s.Enemies[p.Index];
            if (e.Dist > s.CorneredRange && e.OwnerDist > s.Leash) Drop(ref p, "too far from you (leash)");
        }

        /// <summary>You're running off: a companion leaves the fight and comes after you, unless one more blow finishes
        /// it or the fight is on your way (it's no further from you than the villager is, or it's Bold and the enemy is
        /// close to you).</summary>
        private static void LeavingRule(TargetSituation s, ref TargetPick p)
        {
            if (s.LeavingFor < 0f || p.Index < 0 || p.Index == s.Ordered) return;
            EnemyFacts e = s.Enemies[p.Index];
            if (FinishingOff(s, e)) { p.FinishingOff = true; return; }
            if (e.OwnerDist < s.MyOwnerDist * 0.8f || (s.Bold && e.OwnerDist <= 15f)) return; // going your way
            Drop(ref p, "you're moving off");
        }

        /// <summary>One more blow or two: it's nearly dead and close, the villager isn't, and you haven't been gone long.</summary>
        public static bool FinishingOff(TargetSituation s, EnemyFacts e) =>
            s.LeavingFor <= FinishOffSeconds && e.Dist <= FinishOffReach && e.Hp <= FinishOffEnemyHp && s.MyHp >= FinishOffMyHp;

        /// <summary>Breaking off (your order, or just helped up): only what is hitting it right now, up close.</summary>
        private static void BreakOffRule(TargetSituation s, ref TargetPick p)
        {
            if (!s.BreakOff || p.Index < 0 || s.Enemies[p.Index].HitMeJustNow) return;
            Drop(ref p, s.Recovering ? "just helped up" : "you said break off");
        }

        /// <summary>A melee villager hits an enemy reeling within 4 m while it's open (anyone's stagger). It only changes
        /// a pick it already has (or one in place of your out-of-range order): it doesn't start a fight of its own.</summary>
        private static void StaggerRule(TargetSituation s, ref TargetPick p)
        {
            if (!s.Tactics || s.Worker || s.Passive || s.BreakOff || !s.JumpsOnStagger) return;
            if (p.Index == s.Ordered || s.CurrentReason == PickReason.LatchedOnMe) return;
            int reel = -1;
            float bestD = StaggerReach;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || e.Dead || e.Harmless || !e.Staggering) continue;
                if (e.Dist < bestD) { bestD = e.Dist; reel = i; }
            }
            if (reel < 0 || reel == p.Index) return;
            p.JumpedOnStagger = reel != s.Current;
            Set(ref p, reel, PickReason.Reeling);
        }

        /// <summary>A creature latched onto this villager (first), you or a friend (the nearest) is pulled off first,
        /// whatever else is on.</summary>
        private static void LatchedRule(TargetSituation s, ref TargetPick p)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < s.Enemies.Count; i++)
            {
                EnemyFacts e = s.Enemies[i];
                if (!e.InNear || e.Dead) continue;
                if (e.LatchedOnMe) { Set(ref p, i, PickReason.LatchedOnMe); return; }
                if (e.LatchedOnUs && e.Dist < bestD) { bestD = e.Dist; best = i; }
            }
            Set(ref p, best, PickReason.LatchedOnFriend);
        }
    }
}
