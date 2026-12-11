using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BrickGame.UI
{
    /// <summary>Плавне збільшення елемента під курсором (сучасний шар поверх піксельного інтерфейсу).</summary>
    public class UiHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float Scale = 1.04f;

        /// <summary>
        /// Власний масштаб елемента без наведення. Компонент щокадру керує localScale, тому
        /// інший код має змінювати масштаб кнопки через цю властивість (наприклад, виділений колір
        /// у редакторі), а не через transform.localScale — інакше зміну одразу буде затерто.
        /// </summary>
        public Vector3 BaseScale = Vector3.one;

        Selectable _selectable;
        bool _over;

        void Awake() => _selectable = GetComponent<Selectable>();

        public void OnPointerEnter(PointerEventData eventData) => _over = true;
        public void OnPointerExit(PointerEventData eventData) => _over = false;

        void OnDisable()
        {
            _over = false;
            transform.localScale = BaseScale;
        }

        void Update()
        {
            bool active = _over && (_selectable == null || _selectable.IsInteractable());
            Vector3 target = BaseScale * (active ? Scale : 1f);
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
    }

    /// <summary>Повільне «погойдування» вгору-вниз (заголовок головного меню).</summary>
    public class UiBob : MonoBehaviour
    {
        public float Amplitude = 6f, Speed = 1.6f;
        RectTransform _rt;
        Vector2 _base;

        void Start()
        {
            _rt = (RectTransform)transform;
            _base = _rt.anchoredPosition;
        }

        void Update()
        {
            // зсув кратний 2 пікселям, щоб шрифт лишався чітким
            float dy = Mathf.Round(Mathf.Sin(Time.unscaledTime * Speed) * Amplitude / 2f) * 2f;
            _rt.anchoredPosition = _base + new Vector2(0, dy);
        }
    }
}
