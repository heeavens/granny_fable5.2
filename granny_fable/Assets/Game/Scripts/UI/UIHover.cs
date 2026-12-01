using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GlukhoyMys
{
    public class UIHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public TextMeshProUGUI label;
        public string baseText;
        public bool leftMarker;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (label == null) return;
            label.color = Palette.Amber;
            if (leftMarker) label.text = "›  " + baseText;
            Sfx.Play("ui_hover", 0.35f);
        }

        public void OnPointerExit(PointerEventData eventData) => ResetLook();

        void OnDisable() => ResetLook();

        void ResetLook()
        {
            if (label == null) return;
            label.color = Palette.Bone;
            label.text = baseText;
        }

        public void SetText(string text)
        {
            baseText = text;
            if (label != null) label.text = text;
        }
    }
}
