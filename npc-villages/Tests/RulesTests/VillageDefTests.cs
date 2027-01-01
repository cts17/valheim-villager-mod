using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages.Tests
{
    internal static class VillageDefTests
    {
        public const string Sample = @"
name ""Little Camp""   # what it's called
knownfor beer and bread
biome Meadows
radius 25
days 1
stage Struggling
build hut as hut1 at -5 4 turn 90 worn
build hut as hut2 at 5 4 sink 0.2
build fire at 0 0
person elder elder at 0 2
person anna villager at 3 3 range 5 named Anna
stage Fed
food 3
bring Wood 10
bring Stone 4
build longhouse at 0 -8
mend hut1
person tom trader at 2 -4
sell Bread 1 20 daily 5
sell Honey 1 12
share Wood 5
share Honey 1
stage Safe
bring DeerHide 2
clear Greyling 2
clear Boar 1
person g1 guard at 0 15
move elder at 1 1
sell Honey 2 20
share Wood 9
offer anna
";
        public static VillageDef Def() => VillageDef.Read("sample", Sample);

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Village file: " + n, a));

            Add("everything in it is read", () =>
            {
                VillageDef d = Def();
                T.Eq("", string.Join("|", d.Problems), "problems");
                T.Eq("Little Camp", d.Name, "name"); T.Eq("beer and bread", d.KnownFor, "known for"); T.Near(25f, d.Radius, "radius");
                T.Eq(3, d.Stages.Count, "stages");
                BuildDef h = d.Stages[0].Builds[0];
                T.Eq("hut1", h.Id, "id"); T.Eq("hut", h.File, "file"); T.Near(-5f, h.X, "x"); T.Near(4f, h.Z, "z"); T.Near(90f, h.Turn, "turn"); T.True(h.Worn, "worn");
                T.Near(0.2f, d.Stages[0].Builds[1].Sink, "sink"); T.False(d.Stages[0].Builds[1].Worn, "not worn");
                T.Eq("Anna", d.Stages[0].People[1].Name, "name"); T.Near(5f, d.Stages[0].People[1].Range, "range");
                T.Eq(5, d.Stages[1].Sells[0].Daily, "daily"); T.Eq(0, d.Stages[1].Sells[1].Daily, "no limit");
                T.Eq(2, d.Stages[2].Foes.Count, "foes"); T.Eq("anna", d.Stages[2].Offer, "offer");
            });
            Add("a line that's wrong is named and left out, the rest counts", () =>
            {
                VillageDef d = VillageDef.Read("x", "name A\nstage One\nbuild hut at 1\nbuild hut at 1 two\nperson bob king at 1 1\nfrobnicate\nbring Wood 0\nbring Wo;od 1\nbuild fire at 0 0\nstage Two\nbuild fire at 2 2\nbring Wood 5\nbring Wood 6\nmend tower\nmove nobody at 1 1\noffer nobody\n");
                T.Eq(11, d.Problems.Count, "problems: " + string.Join(" | ", d.Problems));
                T.Eq(1, d.Stages[0].Builds.Count, "the good building");
                T.Eq(1, d.Stages[1].Asks.Count, "the first wood");
                T.Eq("", d.Stages[1].Offer, "no offer");
                T.True(d.Problems[0].StartsWith("line 3"), d.Problems[0]);
            });
            Add("no stage: not a village", () => { VillageDef d = VillageDef.Read("x", "name A\n"); T.False(d.Valid, "valid"); T.Eq(1, d.Problems.Count, "says so"); });
            Add("the first stage can't ask for anything", () => { VillageDef d = VillageDef.Read("x", "stage A\nbring Wood 5\nfood 2"); T.Eq(0, d.Stages[0].Asks.Count, "asks"); T.Eq(0, d.Stages[0].Food, "food"); });
            Add("the files 0.1.0 to 2.1.0 wrote are known, one that was changed isn't", () =>
            {
                foreach (string v in new[] { "0.2.0", "0.3.0", "0.4.0", "0.5.0", "2.0.0", "2.1.0" }) T.True(PartRules.Untouched(System.IO.File.ReadAllText(System.IO.Path.Combine(T.Folder("Tests/RulesTests"), "meadows-" + v + ".txt"))), v);
                string old = System.IO.File.ReadAllText(System.IO.Path.Combine(T.Folder("Tests/RulesTests"), "meadows-0.1.0.txt"));
                T.True(PartRules.Untouched(old), "as it was"); T.True(PartRules.Untouched(old.Replace("\n", "\r\n")), "with Windows line ends"); T.False(PartRules.Untouched(old + "\n# mine"), "changed"); T.False(PartRules.Untouched(null), "nothing");
            });
            Add("amounts by a factor", () =>
            {
                VillageDef d = Def();
                d.Scale(0.1f);
                T.Eq(1, d.Stages[1].Food, "food"); T.Eq(1, d.Stages[1].Asks[0].Count, "wood"); T.Eq(1, d.Stages[1].Asks[1].Count, "never none");
                VillageDef e = Def();
                e.Scale(2f);
                T.Eq(20, e.Stages[1].Asks[0].Count, "doubled"); T.Eq(2, e.Stages[2].Foes[0].Count, "not the foes");
            });
        }
    }
}
