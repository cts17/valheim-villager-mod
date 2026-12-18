using System.Collections.Generic;

namespace Villagers
{
    /// <summary>Warnings written once per game session.</summary>
    internal static class VLog
    {
        private static readonly HashSet<string> s_once = new HashSet<string>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_once.Clear();
        }

        /// <summary>A warning written once per game session.</summary>
        public static void Once(string key, string message)
        {
            if (s_once.Add(key)) Plugin.Log.LogWarning(message);
        }
    }
}
