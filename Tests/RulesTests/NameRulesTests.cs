using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Renaming a villager.</summary>
    internal static class NameRulesTests
    {
        private static void Clean()
        {
            T.True(NameRules.Clean("  Sigrid \n the  Red ") == "Sigrid the Red", "one line, single spaces");
            T.True(NameRules.Clean("Bjørn O'Neil-Å") == "Bjørn O'Neil-Å", "letters of any language stay");
            T.True(NameRules.Clean("<b>Ulf|~;</b>") == "bUlf/b", "no colour tags or list marks");
            T.True(NameRules.Clean(" <> ") == "" && NameRules.Clean(null) == "", "nothing left: no name");
            T.Eq(NameRules.MaxLength, NameRules.Clean(new string('a', 60)).Length, "cut to length");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to) =>
            to.Add(new KeyValuePair<string, Action>("names: what's kept of what you type", Clean));
    }
}
