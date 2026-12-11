using UnityEngine;

namespace NightCafe
{
    public sealed class InventoryCell : MonoBehaviour
    {
        public const float RestingBorderWidth = 2f;
        private const float FocusBorderWidth = 7f;
        private static readonly Color FocusColor = new Color32(117, 247, 219, 255);

        public UnityEngine.UI.Image frame, icon;
        public RectTransform interior;
        public UnityEngine.UI.Text label;

        internal bool Focused { get; private set; }

        internal void PaintFrame(bool focused, bool accented)
        {
            frame.color = focused ? FocusColor : accented ? CafeUi.Amber : CafeUi.Muted;
            if (Focused == focused) return;

            Focused = focused;
            Vector2 inset = Vector2.one * (focused ? FocusBorderWidth : RestingBorderWidth);
            interior.offsetMin = inset;
            interior.offsetMax = -inset;
        }
    }
}
