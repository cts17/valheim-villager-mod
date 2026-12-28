using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A live picture of a villager in a window (the Looks window). A small camera of our own stands in front of
    /// them, follows them, and draws them into a picture in the window: what you see is what every player sees, picks and
    /// colours included, as soon as their PC draws them. Things further than a few metres behind them are left out.
    /// Removed with the window.
    /// </summary>
    internal class PreviewCam : MonoBehaviour
    {
        private Camera m_cam;
        private RenderTexture m_rt;
        private RawImage m_img;
        private Villager m_v;
        private float m_angle;

        public static PreviewCam Make(Transform ui, Villager v, float x, float y, float w, float h)
        {
            var imgGo = new GameObject("vlg_preview", typeof(RectTransform));
            imgGo.transform.SetParent(ui, false);
            UiKit.Place(imgGo, x, y, w, h);
            RawImage img = imgGo.AddComponent<RawImage>();
            img.raycastTarget = true;
            PreviewTurn drag = imgGo.AddComponent<PreviewTurn>();
            var rt = new RenderTexture(Mathf.RoundToInt(w * 2f), Mathf.RoundToInt(h * 2f), 24, RenderTextureFormat.ARGB32) { antiAliasing = 2, name = "vlg_preview" };
            img.texture = rt;

            var camGo = new GameObject("VLG_PreviewCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 7f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.10f, 0.09f, 1f);
            Camera main = Camera.main;
            if (main != null) cam.cullingMask = main.cullingMask;
            cam.depth = -50f;
            PreviewCam pc = camGo.AddComponent<PreviewCam>();
            pc.m_cam = cam;
            pc.m_rt = rt;
            pc.m_img = img;
            pc.m_v = v;
            drag.Cam = pc;
            pc.LateUpdate();
            return pc;
        }

        /// <summary>Walks the camera round them, in degrees.</summary>
        public void Turn(float by) => m_angle = (m_angle + by) % 360f;

        private void LateUpdate()
        {
            if (m_v == null || !m_v || m_img == null) { Destroy(gameObject); return; }
            Vector3 centre = m_v.transform.position + Vector3.up * 0.95f;
            Vector3 front = Quaternion.Euler(0f, m_angle, 0f) * m_v.transform.forward;
            transform.position = centre + front * 4.4f + Vector3.up * 0.15f;
            transform.LookAt(centre);
        }

        private void OnDestroy()
        {
            if (m_cam != null) m_cam.targetTexture = null;
            if (m_rt != null) { m_rt.Release(); Destroy(m_rt); }
            if (m_img != null) Destroy(m_img.gameObject);
        }
    }

    /// <summary>A drag across the picture turns whoever is on it.</summary>
    internal class PreviewTurn : MonoBehaviour, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IBeginDragHandler
    {
        public PreviewCam Cam;
        public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) { }
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { if (Cam != null) Cam.Turn(e.delta.x * 0.5f); }
    }
}
