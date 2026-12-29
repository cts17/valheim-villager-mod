// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>A sunken crypt by a work camp holds so much scrap iron. After that the camp digs a shaft for it.</summary>
    internal static class CryptRules
    {
        /// <summary>What's left in one crypt.</summary>
        public static float Left(int holds, float taken) => Math.Max(0f, holds - Math.Max(0f, taken));

        /// <summary>Nothing left worth going down for.</summary>
        public static bool Empty(float left) => left < 1f;

        /// <summary>What a miner brings up. aDay always fits, however small the ship.</summary>
        public static int Load(float aDay, float days, float factor, float left, int room) =>
            (int)Math.Floor(Math.Max(0f, Math.Min(Math.Min(aDay * days * factor, Math.Max(aDay, room)), left)) + 0.01f);
    }
}
