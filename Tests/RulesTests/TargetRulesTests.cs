using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Whom a villager fights: one test per rule, mostly from fights seen in the logs.</summary>
    internal static class TargetRulesTests
    {
        // ---------- building a situation ----------

        /// <summary>A companion out with you: follows, fights, sees 30 m, goes 40 m for you.</summary>
        private static TargetSituation Companion()
        {
            TargetSituation s = new TargetSituation();
            s.FollowingYou = true;
            s.OwnerHere = true;
            s.Tactics = true;
            s.FocusFire = true;
            s.JumpsOnStagger = true;
            s.Range = 30f;
            s.YourRange = 40f;
            s.OrderRange = 40f;
            s.CorneredRange = 5f;
            s.MyHp = 1f;
            s.MyOwnerDist = 5f;
            return s;
        }

        /// <summary>A worker at home: fights only what corners it.</summary>
        private static TargetSituation Worker()
        {
            TargetSituation s = Companion();
            s.FollowingYou = false;
            s.Worker = true;
            s.Range = 20f;
            s.YourRange = 20f;
            return s;
        }

        /// <summary>A fighter at this distance, after no one, standing near you.</summary>
        private static EnemyFacts Foe(float dist, Victim after = Victim.None, float victimHp = 1f)
        {
            return new EnemyFacts
            {
                InNear = true, Dist = dist, Weighted = dist, OwnerDist = dist, Hp = 1f,
                After = after, VictimHp = after == Victim.None ? -1f : victimHp,
            };
        }

        private static int Add(TargetSituation s, EnemyFacts e)
        {
            s.Enemies.Add(e);
            return s.Enemies.Count - 1;
        }

        private static TargetPick Decide(TargetSituation s, ITargetProbe probe = null) => TargetRules.Decide(s, probe);

        private static void Picks(TargetSituation s, int index, PickReason reason)
        {
            TargetPick p = Decide(s);
            T.Eq(index, p.Index, "pick");
            T.Eq(reason, p.Reason, "reason");
        }

        private sealed class Probe : ITargetProbe
        {
            public int Calls, Answer = -1;
            public int BowLine(int pick, ref PickReason reason)
            {
                Calls++;
                if (Answer < 0) return pick;
                reason = PickReason.ClearShot;
                return Answer;
            }
        }

        // ---------- the tests ----------

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add_(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));

            Add_("nothing near: no pick", () =>
            {
                TargetPick p = Decide(Companion());
                T.Eq(-1, p.Index, "pick");
                T.Eq(PickReason.None, p.Reason, "reason");
            });

            Add_("your order beats one after me", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(3f, Victim.Me));
                int deer = Add(s, Foe(35f));
                s.Ordered = deer;
                Picks(s, deer, PickReason.YouSaidAttack);
                T.True(Decide(s).OrderedFight, "ordered fight");
                T.True(Decide(s).ForYou, "for you");
            });

            Add_("your order out of reach: on to what's after me", () =>
            {
                TargetSituation s = Companion();
                int wolf = Add(s, Foe(3f, Victim.Me));
                int far = Add(s, Foe(55f));
                s.Ordered = far;
                Picks(s, wolf, PickReason.AfterMe);
            });

            Add_("your order not on the threat list (a deer you pointed at)", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts deer = Foe(20f);
                deer.InNear = false;
                deer.Harmless = true;
                s.Ordered = Add(s, deer);
                Picks(s, 0, PickReason.YouSaidAttack);
            });

            Add_("the one after me beats the nearest", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(4f));
                int after = Add(s, Foe(12f, Victim.Me));
                Picks(s, after, PickReason.AfterMe);
            });

            Add_("one that hit me lately counts as after me", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(4f));
                EnemyFacts hitter = Foe(9f, Victim.You);
                hitter.HitMeLately = true;
                int h = Add(s, hitter);
                Picks(s, h, PickReason.AfterMe);
            });

            Add_("a worker fights only what corners it", () =>
            {
                TargetSituation s = Worker();
                int close = Add(s, Foe(4f, Victim.Me));
                Picks(s, close, PickReason.Cornered);
                s.Enemies[close] = Foe(8f, Victim.Me);
                Picks(s, -1, PickReason.None);
            });

            Add_("a worker ignores your order and what's after you", () =>
            {
                TargetSituation s = Worker();
                Add(s, Foe(6f, Victim.You));
                Add(s, Foe(3f));
                Picks(s, -1, PickReason.None);
            });

            Add_("passive: no fight of its own, but it sees what's after it", () =>
            {
                TargetSituation s = Companion();
                s.Passive = true;
                int near = Add(s, Foe(3f));
                Picks(s, -1, PickReason.None);
                s.Enemies[near] = Foe(3f, Victim.Me);
                Picks(s, near, PickReason.AfterMe);
            });

            Add_("protecting you reaches further than its own range", () =>
            {
                TargetSituation s = Companion();
                int onYou = Add(s, Foe(36f, Victim.You));
                Add(s, Foe(10f, Victim.YourVillager));
                Picks(s, onYou, PickReason.ProtectingYou);
            });

            Add_("helping the more hurt villager first", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(7f, Victim.YourVillager, 1f));          // 7 x 1.4 = 9.8
                int hurt = Add(s, Foe(10f, Victim.YourVillager, 0.2f)); // 10 x 0.6 = 6
                Picks(s, hurt, PickReason.AfterYourVillager);
            });

            Add_("your villagers come before another player's party", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(3f, Victim.Friend));
                int yours = Add(s, Foe(20f, Victim.YourVillager));
                Picks(s, yours, PickReason.AfterYourVillager);
            });

            Add_("another party, then the nearest", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(3f));
                int party = Add(s, Foe(20f, Victim.Friend));
                Picks(s, party, PickReason.AfterOtherParty);
            });

            Add_("wait for you: no fight of its own, but it protects you", () =>
            {
                TargetSituation s = Companion();
                s.WaitForYou = true;
                Add(s, Foe(3f));
                Picks(s, -1, PickReason.None);
                int onYou = Add(s, Foe(15f, Victim.You));
                Picks(s, onYou, PickReason.ProtectingYou);
            });

            Add_("a deer is skipped while anything fights back", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts deer = Foe(2f);
                deer.Harmless = true;
                Add(s, deer);
                int boar = Add(s, Foe(25f));
                Picks(s, boar, PickReason.Nearest);
            });

            Add_("a deer alone is left alone", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts deer = Foe(5f);
                deer.Harmless = true;
                int d = Add(s, deer);
                Picks(s, -1, PickReason.None);
                T.Eq(-1, TargetRules.Closest(s.Enemies, 30f, TargetRules.Want.Any), "a worker doesn't run from it");
                s.Ordered = d; // you point at it
                Picks(s, d, PickReason.YouSaidAttack);
                s.Ordered = -1;
                deer.YourFocus = true; // you hit it
                s.Enemies[d] = deer;
                Picks(s, d, PickReason.YourTarget);
            });

            Add_("a deer it was on is dropped for nothing", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts deer = Foe(5f);
                deer.Harmless = true;
                s.Current = Add(s, deer);
                s.CurrentReason = PickReason.Nearest;
                Picks(s, -1, PickReason.None);
            });

            Add_("your focus and your swing are your target", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(3f, Victim.Me));
                EnemyFacts troll = Foe(35f);
                troll.YourFocus = true;
                int t = Add(s, troll);
                Picks(s, t, PickReason.YourTarget);
                TargetPick p = Decide(s);
                T.True(p.ForYou, "for you");

                s.FocusFire = false;
                EnemyFacts swung = s.Enemies[t];
                swung.YourFocus = false;
                swung.YouSwingAtIt = true;
                s.Enemies[t] = swung;
                Picks(s, t, PickReason.YourTarget);
            });

            Add_("the enemy you hit last, not the first on the list", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts a = Foe(4f), b = Foe(12f), c = Foe(8f);
                a.YourFocus = b.YourFocus = c.YourFocus = true;
                a.FocusAge = 6f;
                b.FocusAge = 0.5f;
                c.FocusAge = 0.1f; c.Spotted = true;
                Add(s, a);
                int bi = Add(s, b);
                Add(s, c);
                Picks(s, bi, PickReason.YourTarget); // the newest of your own; a Spotter's mark comes after them
                s.Current = 0;
                s.CurrentReason = PickReason.YourTarget;
                Picks(s, bi, PickReason.YourTarget); // and it leaves the old one
            });

            Add_("one sweep over several: stays on its own, else the nearest", () =>
            {
                TargetSituation s = Companion();
                for (int i = 0; i < 3; i++)
                {
                    EnemyFacts e = Foe(9f - 2f * i); // 9, 7, 5 m
                    e.YourFocus = true;
                    e.FocusAge = 1f + 0.05f * i;
                    Add(s, e);
                }
                Picks(s, 2, PickReason.YourTarget);
                s.Current = 1;
                s.CurrentReason = PickReason.YourTarget;
                Picks(s, 1, PickReason.YourTarget);
            });

            Add_("a friend's attacker, and Protective", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(3f));
                EnemyFacts hurtFriend = Foe(20f);
                hurtFriend.HurtAFriend = true;
                int h = Add(s, hurtFriend);
                T.Eq(0, Decide(s).Index, "not Protective: the nearest");
                s.Protective = true;
                Picks(s, h, PickReason.ProtectingFriend);
                EnemyFacts mine = Foe(25f);
                mine.HurtMyFriend = true;
                int m = Add(s, mine);
                Picks(s, m, PickReason.FriendWasHurt);
            });

            Add_("a tank peels the one on the most hurt friend", () =>
            {
                TargetSituation s = Companion();
                s.Tank = true;
                Add(s, Foe(3f, Victim.Me));
                Add(s, Foe(10f, Victim.YourVillager, 0.6f));
                int onYou = Add(s, Foe(12f, Victim.You, 0.3f));
                Add(s, Foe(8f, Victim.Friend, 0.25f)); // 0.25 + 0.1 for another party: after you
                TargetPick p = Decide(s);
                T.Eq(onYou, p.Index, "pick");
                T.Eq(PickReason.PullingOff, p.Reason, "reason");
                T.True(p.FreshPeel, "fresh peel");
                s.Current = onYou;
                s.CurrentReason = PickReason.PullingOff;
                T.False(Decide(s).FreshPeel, "same one: no fresh taunt");
            });

            Add_("a tank leaves friends above 70 % to themselves", () =>
            {
                TargetSituation s = Companion();
                s.Tank = true;
                int me = Add(s, Foe(3f, Victim.Me));
                Add(s, Foe(10f, Victim.YourVillager, 0.75f));
                Picks(s, me, PickReason.AfterMe);
            });

            Add_("stays on its fight unless the new one is clearly closer", () =>
            {
                TargetSituation s = Companion();
                int now = Add(s, Foe(6f));
                int next = Add(s, Foe(4f));
                s.Current = now;
                s.CurrentReason = PickReason.Nearest;
                Picks(s, now, PickReason.Nearest);
                T.True(Decide(s).Kept, "kept");
                s.Enemies[next] = Foe(2.5f);
                Picks(s, next, PickReason.Nearest);
                T.False(Decide(s).Kept, "not kept");
            });

            Add_("leaves a deer for a fighter, and an idle one for an attacker", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts deer = Foe(4f);
                deer.Harmless = true;
                int now = Add(s, deer);
                int boar = Add(s, Foe(5f));
                s.Current = now;
                s.CurrentReason = PickReason.Nearest;
                Picks(s, boar, PickReason.Nearest);

                s.Enemies[now] = Foe(4f);                       // a boar minding its own business
                s.Enemies[boar] = Foe(6f, Victim.YourVillager); // a troll after your villager
                Picks(s, boar, PickReason.AfterYourVillager);
            });

            Add_("switches to a reeling one", () =>
            {
                TargetSituation s = Companion();
                s.JumpsOnStagger = false; // only the stickiness rule here
                int now = Add(s, Foe(6f));
                EnemyFacts reel = Foe(5f);
                reel.Staggering = true;
                int r = Add(s, reel);
                s.Current = now;
                s.CurrentReason = PickReason.Nearest;
                Picks(s, r, PickReason.Nearest);
            });

            Add_("a dead one isn't kept", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts dead = Foe(5f);
                dead.Dead = true;
                int now = Add(s, dead);
                int next = Add(s, Foe(4f));
                s.Current = now;
                s.CurrentReason = PickReason.Nearest;
                Picks(s, next, PickReason.Nearest);
                s.Duelist = true;
                Picks(s, next, PickReason.Nearest);
            });

            Add_("a tank doesn't peel off a friend already dead", () =>
            {
                TargetSituation s = Companion();
                s.Tank = true;
                EnemyFacts onDead = Foe(5f, Victim.YourVillager, 0f);
                onDead.VictimDead = true;
                Add(s, onDead);
                int me = Add(s, Foe(8f, Victim.Me));
                Picks(s, me, PickReason.AfterMe);
            });

            Add_("hold back: no nearest, but it helps you and yours", () =>
            {
                TargetSituation s = Companion();
                s.HoldBack = true;
                Add(s, Foe(3f));
                Picks(s, -1, PickReason.None);
                int onYours = Add(s, Foe(10f, Victim.YourVillager));
                Picks(s, onYours, PickReason.AfterYourVillager);
            });

            Add_("hold back: goes for what you attack, lets the rest come", () =>
            {
                TargetSituation s = Companion();
                s.HoldBack = true;
                s.Range = 6f;
                Add(s, Foe(20f, Victim.You));
                Picks(s, -1, PickReason.None); // after you, but far from it
                EnemyFacts hit = Foe(35f);
                hit.YourFocus = hit.Spotted = true;
                int yours = Add(s, hit);
                Picks(s, -1, PickReason.None); // only a Spotter's mark
                hit.Spotted = false;
                s.Enemies[yours] = hit;
                Picks(s, yours, PickReason.YourTarget);
                T.False(TargetRules.LetsItCome(s, Decide(s)), "goes for what you hit");
                hit.YourFocus = false;
                hit.YouSwingAtIt = true;
                s.Enemies[yours] = hit;
                Picks(s, yours, PickReason.YourTarget);
                T.False(TargetRules.LetsItCome(s, Decide(s)), "goes for what you swing at");
                hit.YouSwingAtIt = false;
                s.Enemies[yours] = hit;
                int me = Add(s, Foe(5f, Victim.Me));
                Picks(s, me, PickReason.AfterMe);
                T.True(TargetRules.LetsItCome(s, Decide(s)), "lets its own attacker come");
                s.HoldBack = false;
                T.False(TargetRules.LetsItCome(s, Decide(s)), "only when defensive");
            });

            Add_("a Duelist stays on its fight", () =>
            {
                TargetSituation s = Companion();
                s.Duelist = true;
                int now = Add(s, Foe(20f));
                Add(s, Foe(2f));
                s.Current = now;
                s.CurrentReason = PickReason.Nearest;
                Picks(s, now, PickReason.Nearest);
            });

            Add_("a Stormcaller goes for a crowd, but not over what's after it", () =>
            {
                TargetSituation s = Companion();
                s.Stormcaller = true;
                Add(s, Foe(3f));
                EnemyFacts mid = Foe(15f);
                mid.Crowd = 4;
                int crowd = Add(s, mid);
                Picks(s, crowd, PickReason.ThickOfThem);
                int onMe = Add(s, Foe(6f, Victim.Me));
                Picks(s, onMe, PickReason.AfterMe);
            });

            Add_("a Stormcaller needs 3 fighters together", () =>
            {
                TargetSituation s = Companion();
                s.Stormcaller = true;
                int near = Add(s, Foe(3f));
                EnemyFacts two = Foe(10f);
                two.Crowd = 2;
                Add(s, two);
                Picks(s, near, PickReason.Nearest);
            });

            Add_("the leash: a companion doesn't chase far from you", () =>
            {
                TargetSituation s = Companion();
                s.Leash = 25f;
                EnemyFacts far = Foe(20f);
                far.OwnerDist = 30f;
                Add(s, far);
                TargetPick p = Decide(s);
                T.Eq(-1, p.Index, "pick");
                T.Eq("too far from you (leash)", p.Dropped, "dropped");
            });

            Add_("the leash keeps what's on top of it, and what's after you", () =>
            {
                TargetSituation s = Companion();
                s.Leash = 25f;
                EnemyFacts close = Foe(4f);
                close.OwnerDist = 30f;
                int c = Add(s, close);
                Picks(s, c, PickReason.Nearest);

                s.Enemies.Clear();
                EnemyFacts onYou = Foe(20f, Victim.You);
                onYou.OwnerDist = 30f; // can't be after you from 30 m, but the rule mustn't care
                int y = Add(s, onYou);
                Picks(s, y, PickReason.ProtectingYou);
            });

            Add_("no leash outside Follow mode", () =>
            {
                TargetSituation s = Companion();
                s.FollowingYou = false;
                s.Leash = 25f;
                EnemyFacts far = Foe(20f);
                far.OwnerDist = 60f;
                int f = Add(s, far);
                Picks(s, f, PickReason.Nearest);
            });

            Add_("you're moving off: it comes after you", () =>
            {
                TargetSituation s = Companion();
                s.LeavingFor = 1f;
                s.MyOwnerDist = 20f;
                EnemyFacts e = Foe(6f);
                e.OwnerDist = 25f;
                Add(s, e);
                TargetPick p = Decide(s);
                T.Eq(-1, p.Index, "pick");
                T.Eq("you're moving off", p.Dropped, "dropped");
            });

            Add_("you're moving off: one more blow finishes it", () =>
            {
                TargetSituation s = Companion();
                s.LeavingFor = 2f;
                s.MyOwnerDist = 20f;
                EnemyFacts e = Foe(3f);
                e.OwnerDist = 25f;
                e.Hp = 0.2f;
                int i = Add(s, e);
                TargetPick p = Decide(s);
                T.Eq(i, p.Index, "pick");
                T.True(p.FinishingOff, "finishing off");
                s.LeavingFor = 6f; // gone too long
                T.Eq(-1, Decide(s).Index, "after 5 s");
                s.LeavingFor = 2f;
                s.MyHp = 0.3f;    // too hurt itself
                T.Eq(-1, Decide(s).Index, "hurt");
            });

            Add_("you're moving off: a fight on your way is kept", () =>
            {
                TargetSituation s = Companion();
                s.LeavingFor = 1f;
                s.MyOwnerDist = 20f;
                EnemyFacts ahead = Foe(15f);
                ahead.OwnerDist = 10f; // nearer you than the villager is
                int a = Add(s, ahead);
                Picks(s, a, PickReason.Nearest);
                EnemyFacts behind = s.Enemies[a];
                behind.OwnerDist = 17f;
                s.Enemies[a] = behind;
                Picks(s, -1, PickReason.None);
                s.Bold = true; // Bold: within 15 m of you is fine
                behind.OwnerDist = 14f;
                s.Enemies[a] = behind;
                Picks(s, a, PickReason.Nearest);
            });

            Add_("you're moving off: your order holds", () =>
            {
                TargetSituation s = Companion();
                s.LeavingFor = 1f;
                s.MyOwnerDist = 20f;
                EnemyFacts e = Foe(15f);
                e.OwnerDist = 35f;
                s.Ordered = Add(s, e);
                Picks(s, 0, PickReason.YouSaidAttack);
            });

            Add_("break off: only what's hitting it right now", () =>
            {
                TargetSituation s = Companion();
                s.BreakOff = true;
                int a = Add(s, Foe(2f, Victim.Me));
                TargetPick p = Decide(s);
                T.Eq(-1, p.Index, "pick");
                T.Eq("you said break off", p.Dropped, "dropped");
                EnemyFacts hitting = s.Enemies[a];
                hitting.HitMeJustNow = true;
                s.Enemies[a] = hitting;
                Picks(s, a, PickReason.AfterMe);
                s.Recovering = true;
                s.Enemies[a] = Foe(2f, Victim.Me);
                T.Eq("just helped up", Decide(s).Dropped, "recovering");
            });

            Add_("jumps on a reeling enemy within 4 m", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(2f, Victim.Me));
                EnemyFacts reel = Foe(3.5f);
                reel.Staggering = true;
                int r = Add(s, reel);
                TargetPick p = Decide(s);
                T.Eq(r, p.Index, "pick");
                T.Eq(PickReason.Reeling, p.Reason, "reason");
                T.True(p.JumpedOnStagger, "logged");
                s.JumpsOnStagger = false; // an archer, mage or healer
                Picks(s, 0, PickReason.AfterMe);
            });

            Add_("a reeling enemy doesn't start a fight of its own", () =>
            {
                TargetSituation s = Companion();
                s.WaitForYou = true;
                EnemyFacts reel = Foe(3f);
                reel.Staggering = true;
                Add(s, reel);
                Picks(s, -1, PickReason.None);
            });

            Add_("an archer looks for a clear line only with its bow out", () =>
            {
                TargetSituation s = Companion();
                Add(s, Foe(10f));
                int other = Add(s, Foe(20f));
                Probe probe = new Probe { Answer = other };
                TargetPick p = Decide(s, probe);
                T.Eq(0, probe.Calls, "not an archer: no rays");
                T.Eq(0, p.Index, "pick");
                s.ChecksBowLine = true;
                p = Decide(s, probe);
                T.Eq(1, probe.Calls, "rays");
                T.Eq(other, p.Index, "pick");
                T.Eq(PickReason.ClearShot, p.Reason, "reason");
            });

            Add_("a tick latched on beats everything, even your order", () =>
            {
                TargetSituation s = Companion();
                int ordered = Add(s, Foe(5f));
                s.Ordered = ordered;
                EnemyFacts onFriend = Foe(4f);
                onFriend.LatchedOnUs = true;
                int f = Add(s, onFriend);
                Picks(s, f, PickReason.LatchedOnFriend);
                EnemyFacts onMe = Foe(9f);
                onMe.LatchedOnMe = true;
                int m = Add(s, onMe);
                Picks(s, m, PickReason.LatchedOnMe);
            });

            Add_("no jumping on a stagger while a tick is on me", () =>
            {
                TargetSituation s = Companion();
                EnemyFacts tick = Foe(1f);
                tick.LatchedOnMe = true;
                int t = Add(s, tick);
                EnemyFacts reel = Foe(2f);
                reel.Staggering = true;
                Add(s, reel);
                s.Current = t;
                s.CurrentReason = PickReason.LatchedOnMe;
                TargetPick p = Decide(s);
                T.False(p.JumpedOnStagger, "no jump");
                T.Eq(t, p.Index, "pick");
            });

            Add_("Closest after me only: strictly within range", () =>
            {
                TargetSituation s = Worker();
                Add(s, Foe(15f, Victim.Me));
                T.Eq(-1, TargetRules.Closest(s.Enemies, 15f, TargetRules.Want.AfterMeOnly), "at 15 m");
                Add(s, Foe(14f, Victim.Me));
                T.Eq(1, TargetRules.Closest(s.Enemies, 15f, TargetRules.Want.AfterMeOnly), "at 14 m");
            });

            Add_("reason words", () =>
            {
                T.Eq("pulling it off Ragnar", PickReasons.Text(PickReason.PullingOff, "Ragnar", "Ragnar"), "peel");
                T.Eq("protecting Ragnar", PickReasons.Text(PickReason.ProtectingYou, "Ragnar", ""), "you");
                T.Eq("helping a friend", PickReasons.Text(PickReason.AfterYourVillager, "Ragnar", ""), "ally");
                T.Eq("helping a friend", PickReasons.Text(PickReason.FriendWasHurt, "Ragnar", ""), "friend");
                T.Eq("latched onto me", PickReasons.Text(PickReason.LatchedOnMe, "Ragnar", ""), "tick");
                T.Eq("", PickReasons.Text(PickReason.None, "Ragnar", ""), "none");
                foreach (PickReason r in Enum.GetValues(typeof(PickReason)))
                    if (r != PickReason.None) T.True(PickReasons.Text(r, "Ragnar", "Liv").Length > 0, "words for " + r);
            });
        }
    }
}
