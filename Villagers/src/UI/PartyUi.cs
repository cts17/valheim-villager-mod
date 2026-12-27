using System;
using UnityEngine;

namespace Villagers
{
    /// <summary>The wolf's head: marks a villager as your companion (Party). The same button on every panel and list, lit while they are.</summary>
    internal static class PartyUi
    {
        public static UiKit.IconButton Make(Transform parent, Func<Villager> who, float x, float y, float size, Action after, out Action refresh)
        {
            UiKit.IconButton b = New(parent, x, y, size, () => { Party.Toggle(who()); after?.Invoke(); });
            refresh = () =>
            {
                Villager v = who();
                if (v && v.IsValid) Show(b, v.VName, Party.Marked(v));
            };
            return b;
        }

        /// <summary>On the list of all your villagers, where most aren't near.</summary>
        public static void Make(Transform parent, Roster.Entry e, float x, float y, float size)
        {
            UiKit.IconButton b = New(parent, x, y, size, () => Party.Toggle(e));
            Show(b, e.Name, e.Companion);
        }

        /// <summary>On the settlement's list, for one who isn't near you.</summary>
        public static void Make(Transform parent, Func<Roster.Entry> who, float x, float y, float size, Action after, out Action refresh)
        {
            UiKit.IconButton b = New(parent, x, y, size, () => { Party.Toggle(who()); after?.Invoke(); });
            refresh = () => { Roster.Entry e = who(); Show(b, e.Name, e.Companion); };
        }

        private static UiKit.IconButton New(Transform parent, float x, float y, float size, Action click) =>
            new UiKit.IconButton(parent, VillagerIcons.Find(Party.Icon), "Companion", x, y, size, size, click, "", UiKit.SizeSmall);

        private static void Show(UiKit.IconButton b, string name, bool on)
        {
            UiKit.SetTabSelected(b.B, on);
            b.Dim(!on);
            string key = VillagerConfig.FormPartyKey.Value.ToString();
            b.Hint.Text = on
                ? $"Your companion\n{key} brings {name} to you from anywhere, and pressed again sends them home\nClick to unmark"
                : $"Make {name} your companion\n{key} then brings them to you from anywhere, with your other companions\nAt home they keep their job and shifts";
        }
    }
}
