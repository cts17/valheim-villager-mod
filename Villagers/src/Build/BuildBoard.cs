using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>A post with a board, from the hammer, to put a blueprint anywhere. E picks one, then shows how far it is.</summary>
    public class BuildBoard : MonoBehaviour, Hoverable, Interactable
    {
        public const string PrefabName = "VLG_BuildBoard";

        // a post of 2 m with the game's wooden sign on both sides
        private const string Look =
            "wood_pole2;Building;0;1;0;0;0;0;1;null;1;1;1\n" +
            "sign;Building;0;1.55;0.14;0;0;0;1;null;1;1;1\n" +
            "sign;Building;0;1.55;-0.14;0;1;0;0;null;1;1;1\n";

        public static void RegisterPiece()
        {
            List<Blueprint.Part> parts = Blueprint.Parse(Look);
            if (PrefabManager.Cache.GetPrefab<GameObject>(parts[0].Prefab) == null) { Plugin.Log.LogError("Villagers: no building site board, the game's wooden pole wasn't found"); return; }
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, parts[0].Prefab);
            try { Blueprint.Build(go, parts, 0); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Villagers: the building site's board didn't build: " + e); }
            go.AddComponent<BuildSite>();
            go.AddComponent<BuildBoard>();
            var config = new PieceConfig
            {
                Name = "Building site",
                Description = "Villagers build a blueprint here. Press E to pick one.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 4, Recover = true } }
            };
            PieceKit.RenderIcon(go);
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        private BuildSite m_site;
        private BuildSite Site => m_site != null ? m_site : m_site = GetComponent<BuildSite>();

        public string GetHoverName() => "Building site";
        public float GetHoverOffset() => 0f;

        public string GetHoverText() => Site == null || !Site.IsValid ? "" :
            Localization.instance.Localize($"{(Site.Has ? Site.PlanName : "Building site")}\n<color={KitLook.HexSoft}>{Says(Site)}</color>\n[<color=yellow><b>$KEY_Use</b></color>] Open");

        /// <summary>"Building, 212 of 2,192", "Waits for Stone", "No blueprint yet".</summary>
        internal static string Says(BuildSite s)
        {
            switch (s.Now)
            {
                case BuildSite.State.Building:
                    string lacks = s.Lacks();
                    return lacks.Length > 0 ? $"Waits for {lacks}, {s.Progress}" : s.Counted.Of > 0 && s.Counted.Stand >= s.Counted.Of ? $"{s.Counted.Locked:N0} pieces aren't known yet" : $"Building, {s.Progress}";
                case BuildSite.State.Paused: return $"Paused, {s.Progress}";
                case BuildSite.State.Done: return "Finished";
                case BuildSite.State.TakingDown: return "Coming down";
                default: return "No blueprint yet";
            }
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || alt || Site == null || !Site.IsValid) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            BlueprintWindow.Open(Site);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
