using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BrickGame.Screens
{
    /// <summary>Клітинка сітки редактора: малювання лівою кнопкою миші, стирання правою.</summary>
    public class EditorCell : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler
    {
        public int X, Y;
        public EditorScreen Owner;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Middle) return;
            Owner.BeginStroke();
            Owner.StrokeTo(X, Y, e.button == PointerEventData.InputButton.Right);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.leftButton.isPressed) Owner.StrokeTo(X, Y, false);
            else if (mouse.rightButton.isPressed) Owner.StrokeTo(X, Y, true);
        }
    }
}
