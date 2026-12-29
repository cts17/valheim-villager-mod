using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Villagers
{
    /// <summary>
    /// A hired villager's pack, as an object of its own that walks along with the villager.
    ///
    /// Opening any chest hands its network object to the game that opened it; with the pack on the villager's own
    /// object, that would move the villager's whole brain to your PC. So only the pack moves to your PC while you look
    /// in it. The villager stands still and waits,
    /// and when you close the pack it goes back to the server.
    /// </summary>
    public class VillagerPack : MonoBehaviour
    {
        public const string PrefabName = "VLG_VillagerPack";

        private const string K_Villager = "vlg_villager";
        private static readonly int K_Name = "vlg_name".GetStableHashCode();
        private static readonly int K_OwnerId = "vlg_ownerid".GetStableHashCode();
        internal static readonly int K_Open = "vlg_open".GetStableHashCode();

        private ZNetView m_nview;
        private Container m_container;
        private float m_handBack;
        private float m_follow;
        private float m_orphanCheck;
        private int m_orphanStrikes;

        public bool IsValid => m_nview != null && m_nview.IsValid() && m_container != null;
        public bool OwnedHere => IsValid && m_nview.IsOwner();
        public bool IsOpen => IsValid && m_nview.GetZDO().GetInt(K_Open, 0) == 1;
        /// <summary>
        /// A pack marked open, with a player still there who could have it open. A dedicated server never opens one: a mark
        /// on a pack it owns was left behind when that player's game stopped.
        /// </summary>
        internal static bool HeldOpen(ZDO pack)
        {
            if (pack == null || pack.GetInt(K_Open, 0) != 1 || ZNet.instance == null) return false;
            long owner = pack.GetOwner();
            if (owner == 0L) return false;
            return owner == Net.MyUid ? !ZNet.instance.IsDedicated() : ChestUtil.InGame(owner);
        }

        public long Owner => IsValid ? m_nview.GetZDO().GetOwner() : 0L;
        public ZDOID ZdoId => m_nview.GetZDO().m_uid;
        public ZDOID VillagerId => ZdoLinks.Get(m_nview.GetZDO(), K_Villager);
        public Inventory Inventory
        {
            get
            {
                Inventory inv = m_container.GetInventory();
                if (!m_gearRows && inv != null) { GearSlots.Register(inv); m_gearRows = true; }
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
            pack.m_width = GearSlots.Width;   // 8 wide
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

        /// <summary>
        /// Their new name, for the pack's window and the tombstone. On whoever runs them. While another player has the pack
        /// open it keeps the old one: taking it over would close it on them. It's named when it comes back (UpdatePack).
        /// </summary>
        internal void Rename(string name)
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            if (!m_nview.IsOwner())
            {
                if (IsOpen) return;
                m_nview.ClaimOwnership();
            }
            if (m_nview.GetZDO().GetString(K_Name, "") != name) m_nview.GetZDO().Set(K_Name, name);
            SetTitle(name);
        }

        /// <summary>Taken over from the game that still has it, unless someone has it open.</summary>
        internal void TakeOver()
        {
            if (IsValid && !IsOpen && !m_nview.IsOwner()) m_nview.ClaimOwnership();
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

            // Marked open, but it isn't open here and only its owner can have it open: left behind by a game that stopped
            // while someone looked in it (also in a saved world). Its villager waited for it for good.
            if (IsOpen && !m_container.IsInUse()) m_nview.GetZDO().Set(K_Open, 0);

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

        /// <summary>
        /// A pack whose villager is gone turns into a tombstone (if it holds anything) after 15 seconds. So does one whose
        /// villager has another pack by now: nobody could open it, and it went along with them unseen.
        /// </summary>
        private void CheckOrphan()
        {
            if (IsOpen) { m_orphanStrikes = 0; return; }
            bool away = m_nview.GetZDO().GetBool(Expedition.K_PackAway, false); // out at a camp with them, where they may load after it: a minute
            ZDOID vid = VillagerId;
            ZDO villager = vid.IsNone() ? null : ZDOMan.instance.GetZDO(vid);
            bool gone = villager == null || HasAnother(villager);
            if (gone && RelinkByUid()) gone = false; // its villager may be loaded with a new id (world reloaded)
            m_orphanStrikes = gone ? m_orphanStrikes + 1 : 0;
            if (m_orphanStrikes < (away ? 12 : 3)) return;
            TurnIntoTombstone();
        }

        /// <summary>This villager's own link is to a pack other than this one (none at all isn't: they're about to be linked).</summary>
        private bool HasAnother(ZDO villager)
        {
            ZDOID theirs = ZdoLinks.Get(villager, Villager.K_Pack);
            return !theirs.IsNone() && theirs != ZdoId;
        }

        /// <summary>Finds this pack's villager among those loaded here by their lasting id, and links to them again.</summary>
        private bool RelinkByUid()
        {
            long uid = m_nview.GetZDO().GetLong(TombReclaim.K_Uid, 0L);
            if (uid == 0L) return false;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || v.Zdo.GetLong(TombReclaim.K_Uid, 0L) != uid || HasAnother(v.Zdo)) continue;
                ZdoLinks.Set(m_nview.GetZDO(), K_Villager, v.Zdo.m_uid);
                return true;
            }
            return false;
        }

        /// <summary>The villager's id, so a tombstone this pack turns into is marked as theirs.</summary>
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
            GearSlots.Unfile(inv, transform.position); // worn gear into the pack rows (a tombstone has no gear cells)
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
                    TombReclaim.Tag(tomb, z.GetLong(TombReclaim.K_Uid, 0L));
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
            if (inUse) return;

            // Give it straight back to whoever runs the villager (the server, another PC, or nobody to change if it's us).
            ZDO vz = ZDOMan.instance.GetZDO(VillagerId);
            long vOwner = vz != null ? vz.GetOwner() : 0L;
            if (vOwner != 0L && vOwner != Net.MyUid) z.SetOwner(vOwner);
        }

    }
}
