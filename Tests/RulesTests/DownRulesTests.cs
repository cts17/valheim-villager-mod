using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A player going down instead of dying, and who comes to help.</summary>
    internal static class DownRulesTests
    {
        private static DownRules.Fall Fall() => new DownRules.Fall { Enabled = true, Cause = "EnemyHit", Helpers = true };

        private static bool With(Func<DownRules.Fall, DownRules.Fall> change) => DownRules.GoesDown(change(Fall()));

        private static void Down()
        {
            T.True(DownRules.GoesDown(Fall()), "a blow with a friend about");
            T.True(With(f => { f.Cause = "Fall"; return f; }), "a fall");
            T.True(With(f => { f.Cause = null; return f; }), "health set to 0 by another mod");
            T.True(!With(f => { f.Enabled = false; return f; }), "switched off");
            T.True(!With(f => { f.Helpers = false; return f; }), "nobody who could help: as in the plain game");
            T.True(With(f => { f.Helpers = false; f.EvenAlone = true; return f; }), "unless you want to lie there anyway");
            T.True(DownRules.GoesDown(Fall()) && DownRules.GoesDown(Fall()), "as often as it happens");
            T.True(!With(f => { f.Sinking = true; return f; }), "not in deep water or lava");
            foreach (string c in new[] { "Self", "EdgeOfWorld", "Drowning", "AshlandsOcean" })
                T.True(!With(f => { f.Cause = c; f.EvenAlone = true; return f; }), c);
        }

        private static void Finished()
        {
            T.True(!DownRules.Finishes("EnemyHit", 1f, true, false), "not in the first seconds");
            T.True(DownRules.Finishes("EnemyHit", 5f, true, false), "a creature");
            T.True(DownRules.Finishes("PlayerHit", 5f, false, true), "a foe in PvP");
            T.True(!DownRules.Finishes("PlayerHit", 5f, false, false), "a friend's stray swing");
            T.True(!DownRules.Finishes("Burning", 60f, false, false), "fire");
            T.True(!DownRules.Finishes("Poisoned", 60f, false, false), "poison");
            T.True(DownRules.Finishes("EdgeOfWorld", 0f, false, false), "over the edge, at once");
            T.True(DownRules.Finishes("Self", 0f, false, false), "the die command, at once");
        }

        private static DownRules.Aid Aid() =>
            new DownRules.Aid { Fighting = true, Nearest = true, Health = 1f, SecondsLeft = 80f };

        private static bool Goes(Func<DownRules.Aid, DownRules.Aid> change) => DownRules.Goes(change(Aid()));

        private static void InAFight()
        {
            T.True(DownRules.Goes(Aid()), "nothing by the fallen: goes");
            T.True(!Goes(a => { a.Nearest = false; return a; }), "someone else is nearer");
            T.True(!Goes(a => { a.Taken = true; return a; }), "someone is on their way");
            T.True(!Goes(a => { a.EnemyBy = true; return a; }), "an enemy over the fallen and nobody to keep it busy");
            T.True(Goes(a => { a.EnemyBy = true; a.OthersFight = true; return a; }), "others keep it busy");
            T.True(!Goes(a => { a.Hounded = true; a.OthersFight = true; return a; }), "it has an enemy of its own");
            T.True(!Goes(a => { a.Already = true; a.Hounded = true; return a; }), "attacked on the way: fights it off first");
            T.True(!Goes(a => { a.Health = 0.2f; return a; }), "badly hurt itself");
            T.True(Goes(a => { a.Reviver = true; a.Hounded = true; a.EnemyBy = true; a.Nearest = false; return a; }), "a Reviver goes first and fights after");
            T.True(!Goes(a => { a.Reviver = true; a.Taken = true; return a; }), "but one is enough");
        }

        private static void LastChance()
        {
            T.True(Goes(a => { a.SecondsLeft = 30f; a.Hounded = true; a.EnemyBy = true; a.Health = 0.1f; a.Taken = true; return a; }), "the nearest goes whatever happens");
            T.True(!Goes(a => { a.SecondsLeft = 30f; a.Nearest = false; return a; }), "only the nearest");
        }

        private static void Quiet()
        {
            T.True(Goes(a => { a.Fighting = false; a.Health = 0.1f; return a; }), "no fight: the nearest goes, hurt or not");
            T.True(!Goes(a => { a.Fighting = false; a.Taken = true; return a; }), "one is enough");
            T.True(Goes(a => { a.Fighting = false; a.Already = true; a.Nearest = false; return a; }), "it sees it through");
        }

        private static void Order()
        {
            T.True(DownRules.Turn(10f, true, false) < DownRules.Turn(5f, false, false), "a healer from a bit further off");
            T.True(DownRules.Turn(30f, true, false) > DownRules.Turn(5f, false, false), "but not from across the field");
            T.True(DownRules.Turn(10f, false, true) < DownRules.Turn(5f, true, false), "a Reviver before a healer");
        }

        /// <summary>Frames of a tenth of a second: how many until it's been held long enough, or -1.</summary>
        private static int Hold(ref HeldKey k, bool held, bool typing, int frames)
        {
            for (int i = 1; i <= frames; i++) if (k.Tick(held, typing, 0.1f, DownRules.GiveUpHold - 0.001f)) return i;
            return -1;
        }

        private static void DieNow()
        {
            var k = new HeldKey();
            T.Eq(-1, Hold(ref k, true, false, 50), "held since before you fell: never");
            Hold(ref k, false, false, 1);
            T.Eq(10, Hold(ref k, true, false, 50), "let go and pressed again: a second");
            k = new HeldKey();
            Hold(ref k, false, false, 1);
            T.Eq(-1, Hold(ref k, true, false, 9), "not quite a second");
            Hold(ref k, false, false, 1);
            T.Eq(-1, Hold(ref k, true, false, 9), "letting go starts it over");
            k = new HeldKey();
            Hold(ref k, false, false, 1);
            T.Eq(-1, Hold(ref k, true, true, 50), "typing an e in the chat");
            T.Eq(-1, Hold(ref k, true, false, 50), "and still holding it when the chat closes");
        }

        private static void SmallHits()
        {
            var h = new HelpHits();
            h.Start(80f);
            T.False(h.TooMuch(80f, 100f), "unhurt");
            T.False(h.TooMuch(61f, 100f), "19 of 100 lost");
            T.False(h.TooMuch(70f, 100f), "mended a little");
            T.True(h.TooMuch(69f, 100f), "20 lost in all, mending aside");
            h.Start(69f);
            T.False(h.TooMuch(50f, 100f), "a new start counts afresh");
            h.Start(50f);
            T.True(h.TooMuch(30f, 100f), "a fifth at once, of full health and not of what's left");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("player down: when, and when not", Down));
            to.Add(new KeyValuePair<string, Action>("player down: holding the key to die now", DieNow));
            to.Add(new KeyValuePair<string, Action>("player down: what finishes you", Finished));
            to.Add(new KeyValuePair<string, Action>("player down: who breaks off from a fight", InAFight));
            to.Add(new KeyValuePair<string, Action>("player down: the last seconds", LastChance));
            to.Add(new KeyValuePair<string, Action>("player down: with no fight on", Quiet));
            to.Add(new KeyValuePair<string, Action>("player down: whose turn", Order));
            to.Add(new KeyValuePair<string, Action>("helping up: small hits don't stop it", SmallHits));
        }
    }
}
