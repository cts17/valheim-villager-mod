using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Approved requests: what an approval covers, and when it's used up.</summary>
    internal static class ApprovalRulesTests
    {
        private static string Up(int quality) => ApprovalRules.Key(0, "upgrade:SwordBronze", ApprovalRules.UpgradeWhy(quality));

        private static void Setting()
        {
            string axe = ApprovalRules.Key(0, "tool:axe", "can't chop wood without one"), mead = ApprovalRules.Key(2, "mead:heal", "keeps watch with none");
            string text = ApprovalRules.Set(ApprovalRules.Set("", axe, true), mead, true);
            T.True(ApprovalRules.Has(text, axe) && ApprovalRules.Has(text, mead), "both are approved");
            text = ApprovalRules.Set(text, axe, false);
            T.False(ApprovalRules.Has(text, axe), "taken back");
            T.True(ApprovalRules.Has(text, mead), "the other one stays");
            T.Eq(ApprovalRules.Key(0, "ammo:$ammo_arrows", "only 9 left"), ApprovalRules.Key(0, "ammo:$ammo_arrows", "out of them"), "running lower is the same request");
            T.False(ApprovalRules.Has("", axe), "nothing is approved at first");
        }

        private static void OneStep()
        {
            string text = ApprovalRules.Set("", Up(1), true);
            T.True(ApprovalRules.Has(text, Up(1)), "to quality 2");
            T.False(ApprovalRules.Has(text, Up(2)), "not on to quality 3");
            T.Eq("", ApprovalRules.Keep(text, new List<string> { Up(2) }), "used up once it's done");
        }

        private static void UsedUp()
        {
            string axe = ApprovalRules.Key(0, "tool:axe", ""), helmet = ApprovalRules.Key(0, "armor:Helmet", ""), arrows = ApprovalRules.Key(0, "ammo:$ammo_arrows", "");
            string text = ApprovalRules.Set("", axe, true);
            T.Eq(text, ApprovalRules.Keep(text, new List<string> { axe }), "still asked for");
            T.Eq("", ApprovalRules.Keep(text, new List<string> { helmet }), "they have it, and want something else");
            T.Eq("", ApprovalRules.Keep(text, new List<string>()), "they have it, and want nothing");
            T.Eq(text, ApprovalRules.Keep(text, new List<string> { arrows }), "arrows come first for now");
            string both = ApprovalRules.Set(text, arrows, true);
            T.Eq(text, ApprovalRules.Keep(both, new List<string> { axe }), "the arrows came");
            T.Eq("", ApprovalRules.Keep(text, new List<string> { ApprovalRules.Key(2, "item:MeadTasty", "") }), "a mead doesn't hold up gear");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("approval: given and taken back", Setting));
            to.Add(new KeyValuePair<string, Action>("approval: an upgrade is one step", OneStep));
            to.Add(new KeyValuePair<string, Action>("approval: used up when the request is filled", UsedUp));
        }
    }
}
