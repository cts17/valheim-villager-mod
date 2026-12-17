using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Villagers
{
    /// <summary>
    /// A hired villager's pack, as an object of its own that walks along with the villager.
    ///
    /// In version 2 the pack shared the villager's network object, and opening any chest hands that
    /// object to the game that opened it. So opening the pack moved the villager's whole brain to your PC.
    /// Now only the pack moves to your PC while you look in it. The villager stands still and waits,
    /// and when you close the pack it goes back to the server.
    /// </summary>
    public class VillagerPack : MonoBehaviour
    {
        public const string PrefabName = "VLG_VillagerPack";

        private const string K_Villager = "vlg_villager";
        private static readonly int K_Name = "vlg_name".GetStableHashCode();
        private static readonly int K_OwnerId = "vlg_ownerid".GetStableHashCode();
        private static readonly int K_Open = "vlg_open".GetStableHashCode();

        private ZNetView m_nview;
        private Container m_container;
        private float m_handBack;
        private float m_follow;
        private float m_orphanCheck;
        private int m_orphanStrikes;

        public bool IsValid => m_nview != null && m_nview.IsValid() && m_container != null;
        public bool OwnedHere => IsValid && m_nview.IsOwner();
        public bool IsOpen => IsValid && m_nview.GetZDO().GetInt(K_Open, 0) == 1;
        public long Owner => IsValid ? m_nview.GetZDO().GetOwner() : 0L;
        public ZDOID ZdoId => m_nview.GetZDO().m_uid;
        public ZDOID VillagerId => ZdoLinks.Get(m_nview.GetZDO(), K_Villager);
        public Inventory Inventory
        {
            get
            {
                Inventory inv = m_container.GetInventory();
                if (!m_gearRows && inv != null) { GearSlots.Register(inv); m_gearRows = true; } // 0.113.0
                return inv;
            }
        }
        private bool m_gearRows;
        public Container Container => m_container;

        // ---------- prefab ----------

        public static void Register()
        {
            GameObject go = PrefabManager.Instance.CreateEmptyPrefab(PrefabName, true);
            StripVisuals(go);

            ZNetView nview = go.GetComponent<ZNetView>();
            if (nview == null) nview = go.AddComponent<ZNetView>();
            nview.m_persistent = true;
            nview.m_distant = false;
            nview.m_type = ZDO.ObjectType.Default;

            ZSyncTransform sync = go.AddComponent<ZSyncTransform>();
            sync.m_syncPosition = true;
            sync.m_syncRotation = false;

            Container pack = go.AddComponent<Container>();
            pack.m_name = "Pack";
            pack.m_width = GearSlots.Width;   // 0.124.3: 8 wide (6 from 0.120.1)
            pack.m_height = GearSlots.Height; // four rows of pack, two of gear cells (GearSlots)
            pack.m_privacy = Container.PrivacySetting.Public;
            pack.m_checkGuardStone = false;
            pack.m_autoDestroyEmpty = false;
            pack.m_defaultItems = new DropTable();
            pack.m_openEffects = new EffectList();
            pack.m_closeEffects = new EffectList();
            GameObject chest = PrefabManager.Cache.GetPrefab<GameObject>("piece_chest_wood");
            Container chestContainer = chest ? chest.GetComponent<Container>() : null;
            if (chestContainer) pack.m_bkg = chestContainer.m_bkg;

            go.AddComponent<VillagerPack>();
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
            Plugin.Log.LogInfo("Villager pack registered");
        }

        /// <summary>Removes the cube Jotunn's empty prefab may come with: no mesh, no collider.</summary>
        internal static void StripVisuals(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r);
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);
        }

        // ---------- lifecycle ----------

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_container = GetComponent<Container>();
            if (m_container != null && m_container.GetInventory() != null) { GearSlots.Register(m_container.GetInventory()); m_gearRows = true; }
        }

        internal void Link(Villager v)
        {
            ZDO z = m_nview.GetZDO();
            ZdoLinks.Set(z, K_Villager, v.m_nview.GetZDO().m_uid);
            z.Set(K_Name, v.VName);
            z.Set(K_OwnerId, v.OwnerId);
            m_container.m_name = v.VName;
        }

        internal void SetTitle(string name)
        {
            if (m_container) m_container.m_name = name;
        }

        private void Update()
        {
            if (!IsValid) return;
            float dt = Time.deltaTime;

            if (!m_nview.IsOwner()) return;

            // The pack belongs with whoever runs its villager. Once nobody has it open, pass it on after a second.
            // (The server also does this, and frees a pack whose opener left the game.)
            ZDO vz = IsOpen ? null : ZDOMan.instance.GetZDO(VillagerId);
            long vOwner = vz != null ? vz.GetOwner() : 0L;
            if (vOwner != 0L && vOwner != Net.MyUid)
            {
                m_handBack += dt;
                if (m_handBack >= 1f)
                {
                    m_handBack = 0f;
                    VLogPack($"handed to {Net.RunnerLabel(vOwner)}, who runs the villager");
                    m_nview.GetZDO().SetOwner(vOwner);
                    return;
                }
            }
            else m_handBack = 0f;

            m_follow -= dt;
            if (m_follow <= 0f)
            {
                m_follow = 0.25f;
                GameObject v = ZNetScene.instance.FindInstance(VillagerId);
                if (v) transform.position = v.transform.position + Vector3.up;
            }

            m_orphanCheck -= dt;
            if (m_orphanCheck <= 0f)
            {
                m_orphanCheck = 5f;
                CheckOrphan();
            }
        }

        /// <summary>A pack whose villager is gone turns into a tombstone (if it holds anything) after 15 seconds.</summary>
        private void CheckOrphan()
        {
            if (IsOpen || m_nview.GetZDO().GetBool(Expedition.K_PackAway, false)) { m_orphanStrikes = 0; return; } // 0.85.0: away with its miner
            ZDOID vid = VillagerId;
            bool gone = vid.IsNone() || ZDOMan.instance.GetZDO(vid) == null;
            if (gone && RelinkByUid()) gone = false; // 0.78.0: its villager may be loaded with a new id (world reloaded)
            m_orphanStrikes = gone ? m_orphanStrikes + 1 : 0;
            if (m_orphanStrikes < 3) return;
            VLogPack($"villager is gone, so the pack becomes a tombstone ({Inventory.NrOfItems()} stacks)");
            TurnIntoTombstone();
        }

        /// <summary>0.78.0: finds this pack's villager among those loaded here by their lasting id, and links to them again.</summary>
        private bool RelinkByUid()
        {
            long uid = m_nview.GetZDO().GetLong(TombReclaim.K_Uid, 0L);
            if (uid == 0L) return false;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || v.Zdo.GetLong(TombReclaim.K_Uid, 0L) != uid) continue;
                ZdoLinks.Set(m_nview.GetZDO(), K_Villager, v.Zdo.m_uid);
                VLogPack("found its villager again after the world loaded");
                return true;
            }
            return false;
        }

        /// <summary>0.32.0: the villager's id, so a tombstone this pack turns into is marked as theirs.</summary>
        internal void SetVillagerUid(long uid)
        {
            if (!OwnedHere || uid == 0L) return;
            ZDO z = m_nview.GetZDO();
            if (z.GetLong(TombReclaim.K_Uid, 0L) != uid) z.Set(TombReclaim.K_Uid, uid);
        }

        /// <summary>Moves everything into a tombstone for the villager's owner, then removes the pack.</summary>
        internal void TurnIntoTombstone()
        {
            if (!OwnedHere) return;
            ZDO z = m_nview.GetZDO();
            Inventory inv = Inventory;
            GearSlots.Unfile(inv, transform.position); // 0.113.0: worn gear into the pack rows (a tombstone has no gear cells)
            foreach (ItemDrop.ItemData it in inv.GetAllItems()) it.m_equipped = false;

            long ownerId = z.GetLong(K_OwnerId, 0L);
            if (inv.NrOfItems() > 0)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab("Player_tombstone");
                if (prefab)
                {
                    GameObject tomb = Object.Instantiate(prefab, transform.position, Quaternion.identity);
                    tomb.GetComponent<Container>().GetInventory().MoveInventoryToGrave(inv);
                    tomb.GetComponent<TombStone>().Setup(z.GetString(K_Name, "Villager"), ownerId);
                    TombReclaim.Tag(tomb, z.GetLong(TombReclaim.K_Uid, 0L)); // 0.32.0
                }
                else Plugin.Log.LogWarning("Couldn't find the tombstone prefab; the villager's pack stays where it is.");
            }
            if (inv.NrOfItems() == 0) ZNetScene.instance.Destroy(gameObject);
        }

        /// <summary>
        /// Called when the chest window opens or closes this pack, on the game that has it open.
        /// Marks it open so nobody moves it while you look, and hands it straight back on close.
        /// </summary>
        internal void OnUseChanged(bool inUse)
        {
            if (!OwnedHere) return;
            ZDO z = m_nview.GetZDO();
            z.Set(K_Open, inUse ? 1 : 0);
            VLogPack(inUse ? "opened" : "closed");
            if (inUse) return;

            // Give it straight back to whoever runs the villager (the server, another PC, or nobody to change if it's us).
            ZDO vz = ZDOMan.instance.GetZDO(VillagerId);
            long vOwner = vz != null ? vz.GetOwner() : 0L;
            if (vOwner != 0L && vOwner != Net.MyUid) z.SetOwner(vOwner);
        }

        private void VLogPack(string what)
        {
            if (VLog.On) Plugin.Log.LogInfo($"[{m_nview.GetZDO().GetString(K_Name, "Villager")}'s pack] {what}");
        }
    }
}
