using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// A settings row: name on the left, "&lt; value &gt;" on the right. Left/right (keys, D-pad, stick) step through
    /// the choices; clicking the left or right half of the value steps back or forward; Enter / A steps forward.
    /// Up/down move between rows as usual.
    /// </summary>
    public class OptionRow : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Text label, value;
        public Func<string[]> choices;
        public Func<int> get;
        public Action<int> set;

        public void Refresh()
        {
            var c = choices();
            if (c.Length == 0) { value.text = "-"; return; }
            int i = Mathf.Clamp(get(), 0, c.Length - 1);
            value.text = $"<color=#FAC77588>‹</color>   {c[i]}   <color=#FAC77588>›</color>";
        }

        void Step(int dir)
        {
            int n = choices().Length;
            if (n == 0) return;
            set(((get() + dir) % n + n) % n);
        }

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Step(-1); e.Use(); return; }
            if (e.moveDir == MoveDirection.Right) { Step(1); e.Use(); return; }
            base.OnMove(e);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(value.rectTransform, e.position, e.pressEventCamera, out var local);
            Step(local.x < value.rectTransform.rect.center.x ? -1 : 1);
            Select();
        }

        public void OnSubmit(BaseEventData e) => Step(1);
    }
}
