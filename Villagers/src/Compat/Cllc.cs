using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Creature Level and Loot Control: how much stronger each star makes a creature, read from its own settings, beside one
    /// without stars. Without the mod, the game's own: all of its health again and half of its damage.
    /// </summary>
    internal static class Cllc
    {
        internal const string Guid = "org.bepinex.plugins.creaturelevelcontrol";
        private static float s_next, s_health = 1f, s_hit = 0.5f;

        public static bool On => Chainloader.PluginInfos.ContainsKey(Guid);
        public static float HealthPerStar { get { Read(); return s_health; } }
        public static float HitPerStar { get { Read(); return s_hit; } }

        private static void Read()
        {
            if (Time.realtimeSinceStartup < s_next) return;
            s_next = Time.realtimeSinceStartup + 30f; // a server's settings arrive after joining
            s_health = 1f; s_hit = 0.5f;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info?.Instance == null) return;
                ConfigFile cfg = info.Instance.Config;
                s_health = Share(cfg, "Health gained per star for creatures (percentage)", "Base health for creatures (percentage)", 1f);
                s_hit = Share(cfg, "Damage gained per star for creatures (percentage)", "Base damage for creatures (percentage)", 0.5f);
            }
            catch (Exception e) { VLog.Once("cllc", "couldn't read Creature Level and Loot Control's settings: " + e.Message); }
        }

        private static float Share(ConfigFile cfg, string gained, string start, float fallback)
        {
            float g = Number(cfg, gained), b = Number(cfg, start);
            return g >= 0f && b > 0f ? g / b : fallback;
        }

        private static float Number(ConfigFile cfg, string key)
        {
            foreach (ConfigDefinition d in cfg.Keys)
                if (d.Key == key) return Convert.ToSingle(cfg[d].BoxedValue, System.Globalization.CultureInfo.InvariantCulture);
            return -1f;
        }
    }
}
