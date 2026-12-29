// Pure data: no UnityEngine, no game types (the rules tests compile this file on its own).
namespace Villagers
{
    /// <summary>What families say. {0} is the one they say it to, or of.</summary>
    internal static class FamilyLines
    {
        public static string Pick(string[] from, int roll) => from[(roll & int.MaxValue) % from.Length];

        public static readonly string[] Sweet =
        {
            "You've sawdust in your hair, {0}. It suits you.", "Walk with me after supper, {0}?", "I saved you the good stool, {0}.", "I forget what I was carrying when you walk by, {0}.",
            "There were flowers by the wall, {0}. Now there's one less.", "Same time tomorrow, {0}?",
        };

        public static readonly string[] Married =
        {
            "Come home before the soup goes cold, {0}.", "I warmed your side of the bench, {0}.", "You snore, {0}. I've grown fond of it.", "Long day, {0}? Sit down.", "I'd marry you again, {0}. Same mead, though.",
            "Did you eat, {0}? Properly?", "Your cloak's mended, {0}.",
        };

        public static readonly string[] PriestNordic =
        {
            "Friends, stand close. Two houses become one tonight.", "Frigg sees you both. Say what you came to say.",
        };

        public static readonly string[] PriestChurch =
        {
            "Friends, we are gathered to see these two made one.", "Stand together, and speak before God and these witnesses.",
        };

        public static readonly string[] Vow =
        {
            "My hearth is your hearth, {0}.", "In plenty and in winter, {0}, I'm yours.", "I'll stand by you, {0}, in calm and in storm.", "All my days, {0}. All of them.",
        };

        public static readonly string[] Guests = { "To the two of them!", "Long life and a warm hearth!", "May the roof never leak!", "About time!", "Skål!" };

        public static readonly string[] Play =
        {
            "Can't catch me!", "I'm a troll! Grrr!", "Look how high I can jump!", "I found a beetle. It's mine.", "When I'm big I'll have a boat.", "Do greylings have mothers?", "I counted all the sheep. There's one.",
        };

        public static readonly string[] Learn = { "Show me again?", "Can I hold it?", "I nearly had it that time.", "Is it always this heavy?", "One day I'll do this on my own." };

        public static readonly string[] Hungry = { "Is there any food?", "My belly's talking.", "There's nothing on the table." };
    }
}
