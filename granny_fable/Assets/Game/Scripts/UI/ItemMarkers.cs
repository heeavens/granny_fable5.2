using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GlukhoyMys
{
    // Optional tags over every item still lying in the house, seen through walls and drawers,
    // for players who want to get through quickly or record a run.
    public class ItemMarkers : MonoBehaviour
    {
        const float NearDistance = 8f, FarDistance = 45f;

        class Marker
        {
            public RectTransform rt;
            public Image dot;
            public TextMeshProUGUI label;
        }

        RectTransform area;
        readonly List<Marker> pool = new List<Marker>();
        ItemPickup[] items = new ItemPickup[0];
        float nextScan;

        public void Init(RectTransform hudArea) => area = hudArea;

        void LateUpdate()
        {
            int used = 0;
            var gm = GameManager.I;
            var ui = UIManager.I;
            if (GameSettings.ItemMarkers && area != null && gm != null && gm.Player != null && gm.State == GameState.Playing &&
                ui != null && !ui.ModalOpen)
            {
                // Items get destroyed when used, so the list is refreshed rather than kept forever.
                if (Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + 1f;
                    items = FindObjectsByType<ItemPickup>();
                }
                var cam = gm.Player.cam;
                Vector2 size = area.rect.size;
                foreach (var item in items)
                {
                    if (item == null || item.IsHeld || !item.isActiveAndEnabled) continue;
                    Vector3 pos = item.transform.position;
                    Vector3 vp = cam.WorldToViewportPoint(pos);
                    if (vp.z <= 0.2f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f) continue;
                    float d = Vector3.Distance(cam.transform.position, pos);
                    float a = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(NearDistance, FarDistance, d));
                    var m = Get(used++);
                    m.rt.anchoredPosition = new Vector2(vp.x * size.x, vp.y * size.y);
                    m.dot.color = Palette.Amber.WithAlpha(a);
                    m.label.color = Palette.Bone.WithAlpha(a * 0.9f);
                    m.label.text = $"{Texts.ItemName(item.id)}  {Mathf.RoundToInt(d)} м";
                    if (!m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(true);
                }
            }
            for (int i = used; i < pool.Count; i++)
                if (pool[i].rt.gameObject.activeSelf) pool[i].rt.gameObject.SetActive(false);
        }

        Marker Get(int index)
        {
            if (index < pool.Count) return pool[index];
            var rt = UIKit.Rect("ItemMarker", area);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(16, 16);
            var dot = UIKit.Image("Dot", rt, Palette.Amber, UIKit.Dot());
            dot.rectTransform.Stretch();
            var label = UIKit.Text("Label", rt, "", 20, Palette.Bone, UIKit.Body, TextAlignmentOptions.Bottom);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(400, 30), new Vector2(0, 4), new Vector2(0.5f, 0f));
            var m = new Marker { rt = rt, dot = dot, label = label };
            pool.Add(m);
            return m;
        }
    }
}
