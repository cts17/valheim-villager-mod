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

        private static void Emoji()
        {
            const string bear = "\U0001F43B";
            string letters = new string('a', NameRules.MaxLength - 1);
            T.Eq("Bjorn" + bear, NameRules.Clean("Bjorn" + bear), "a whole one stays");
            T.Eq(letters, NameRules.Clean(letters + bear), "23 letters and one more than fits: all of it goes");
            T.Eq(letters, NameRules.Clean(letters + bear.Substring(0, 1)), "cut in half by the text box");
            T.Eq("ab", NameRules.Clean("a" + bear.Substring(1) + "b"), "the other half");
            foreach (string s in new[] { letters + bear, bear + letters, letters.Substring(1) + bear, bear.Substring(0, 1) + bear })
                new System.Text.UTF8Encoding(false, true).GetBytes(NameRules.Clean(s)); // as strict as saving is
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("names: what's kept of what you type", Clean));
            to.Add(new KeyValuePair<string, Action>("names: never half an emoji", Emoji));
        }
    }
}
