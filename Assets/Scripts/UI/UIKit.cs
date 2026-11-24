using System;
using BrickGame.Core;
using BrickGame.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BrickGame.UI
{
    /// <summary>Невеликий набір будівельних блоків інтерфейсу (uGUI), створюваних у коді.</summary>
    public static class UIKit
    {
        static Font _font;

        /// <summary>
        /// Піксельний аркадний шрифт 8×8 (Press Start 2P, ліцензія OFL) з повною кирилицею.
        /// Найчіткіший при розмірах, кратних 8, тому розміри тексту округлюються (див. <see cref="PixelSize"/>).
        /// </summary>
        public static Font Font
        {
            get
            {
                // перевірка == Unity (а не ??=), щоб не тримати посилання на знищений об'єкт
                if (_font == null) _font = LoadFont("Fonts/PressStart2P");
                return _font;
            }
        }

        /// <summary>Шрифт заголовків — той самий піксельний шрифт.</summary>
        public static Font TitleFont => Font;

        /// <summary>Переводить «звичний» розмір кегля в розмір піксельного шрифту, кратний 8 (не менше 16).</summary>
        public static int PixelSize(int size) => Mathf.Max(16, Mathf.RoundToInt(size * 0.64f / 8f) * 8);

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f == null) return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // атлас динамічного шрифту перебудовується під час роботи — щоразу вмикаємо точкову фільтрацію,
            // щоб піксельні літери не розмивалися при масштабуванні
            PointFilter(f);
            Font.textureRebuilt += rebuilt => { if (rebuilt == f) PointFilter(f); };
            return f;
        }

        static void PointFilter(Font f)
        {
            if (f.material != null && f.material.mainTexture != null) f.material.mainTexture.filterMode = FilterMode.Point;
        }

        public static Action ClickSound;

        public static Canvas CreateCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // Expand: увесь макет 1920×1080 завжди вміщується, хоч би яким було співвідношення сторін
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                UnityEngine.Object.DontDestroyOnLoad(es);
            }
            return canvas;
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Розміщення з прив'язкою до точки батьківського прямокутника.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Center(this RectTransform rt, Vector2 pos, Vector2 size)
            => rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);

        public static T Size<T>(this T c, float w, float h) where T : Component
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) { le.preferredWidth = w; le.minWidth = w; }
            if (h >= 0) { le.preferredHeight = h; le.minHeight = h; }
            return c;
        }

        /// <summary>
        /// Панель із піксельною рамкою. <paramref name="pixel"/> — скільки пікселів інтерфейсу займає
        /// один піксель рамки (4 для вікон і кнопок, 2 для дрібних елементів).
        /// </summary>
        public static Image Panel(Transform parent, Color color, string name = "Panel", bool rounded = true, float pixel = 4f)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded)
            {
                img.sprite = Gfx.UiPixel;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f / pixel;
            }
            return img;
        }

        /// <summary>
        /// Текст піксельним шрифтом. Великі жирні підписи (заголовки, від 40 пт) отримують «об'ємну»
        /// двошарову тінь, як аркадні логотипи; решта — жорстку тінь на один піксель униз.
        /// Жирність і курсив не синтезуються: вони розмивають піксельні літери.
        /// </summary>
        public static Text Label(Transform parent, string text, int size = 28, Color? color = null,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Node("Label", parent);
            var t = rt.gameObject.AddComponent<Text>();
            var c = color ?? Palette.Text;
            int s = PixelSize(size);
            t.font = Font;
            t.fontSize = s;
            t.fontStyle = FontStyle.Normal;
            t.lineSpacing = 1.35f;
            if (style == FontStyle.Bold && size >= 40)
            {
                float d = Mathf.Max(4f, Mathf.Round(s / 10f / 2f) * 2f);
                var depth = rt.gameObject.AddComponent<Shadow>();
                depth.effectColor = Palette.Dim(c, 0.42f);
                depth.effectDistance = new Vector2(0, -d);
                var drop = rt.gameObject.AddComponent<Shadow>();
                drop.effectColor = Palette.Shadow;
                drop.effectDistance = new Vector2(d, -d * 2f);
            }
            else
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.6f);
                sh.effectDistance = new Vector2(0, -s / 8f); // рівно один піксель шрифту вниз
            }
            t.text = text;
            t.color = c;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, int fontSize = 28, Color? color = null)
        {
            var img = Panel(parent, color ?? Palette.PanelLight, "Button");
            // жорстка піксельна тінь під кнопкою — «об'ємна» аркадна кнопка
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Palette.Shadow;
            shadow.effectDistance = new Vector2(0, -6);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.68f, 0.66f, 0.72f, 1f);
            colors.selectedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.55f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => { ClickSound?.Invoke(); onClick?.Invoke(); });
            img.gameObject.AddComponent<UiHover>();
            var label = Label(img.transform, text, fontSize, Palette.Text, TextAnchor.MiddleCenter);
            label.rectTransform.Stretch(8, 4, 8, 2);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return btn;
        }

        public static Text TextOf(this Button b) => b.GetComponentInChildren<Text>();

        public static Slider Slider(Transform parent, float min, float max, float value, Action<float> onChange)
        {
            var root = Node("Slider", parent);
            var slider = root.gameObject.AddComponent<Slider>();
            // Фон, заливка й зона повзунка мають однаковий відступ від країв (половина ширини повзунка),
            // тож кінець заливки завжди збігається з центром повзунка і фон не виглядає з-під неї.
            const float inset = 14f;
            var bg = Panel(root, Palette.Background, "Background", true, 2f);
            bg.rectTransform.anchorMin = new Vector2(0, 0.5f);
            bg.rectTransform.anchorMax = new Vector2(1, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(-inset * 2, 14);
            var fillArea = Node("FillArea", root);
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(-inset * 2, 14);
            var fill = Panel(fillArea, Palette.Accent, "Fill", true, 2f);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Node("HandleArea", root);
            handleArea.Stretch(inset, 0, inset, 0);
            var handle = Panel(handleArea, Palette.Text, "Handle", true, 2f);
            handle.rectTransform.sizeDelta = new Vector2(28, 0);
            handle.raycastTarget = true;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.onValueChanged.AddListener(v => onChange?.Invoke(v));
            return slider;
        }

        public static InputField Input(Transform parent, string value, string placeholder, int limit = 40)
        {
            var bg = Panel(parent, Palette.Background, "Input");
            var field = bg.gameObject.AddComponent<InputField>();
            var text = Label(bg.transform, "", 28);
            text.rectTransform.Stretch(16, 6, 16, 6);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Label(bg.transform, placeholder, 28, Palette.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            ph.rectTransform.Stretch(16, 6, 16, 6);
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = limit;
            field.text = value ?? "";
            field.caretColor = Palette.Accent;
            field.selectionColor = new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f);
            return field;
        }

        public static VerticalLayoutGroup VStack(Transform parent, float spacing = 12, int pad = 0,
            TextAnchor align = TextAnchor.UpperCenter, string name = "VStack")
        {
            var rt = Node(name, parent);
            var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            return g;
        }

        public static HorizontalLayoutGroup HStack(Transform parent, float spacing = 12, int pad = 0,
            TextAnchor align = TextAnchor.MiddleLeft, string name = "HStack")
        {
            var rt = Node(name, parent);
            var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            return g;
        }

        /// <summary>Рядок «підпис — значення — кнопки ± » для перемикання параметра.</summary>
        public static Text Stepper(Transform parent, string caption, Func<string> value, Action minus, Action plus, float captionWidth = 230)
        {
            var row = HStack(parent, 10);
            row.Size(-1, 54);
            Label(row.transform, caption, 24, Palette.TextDim).Size(captionWidth, 54);
            Text val = null;
            Button(row.transform, "‹", () => { minus(); val.text = value(); }, 30).Size(54, 54);
            val = Label(row.transform, value(), 24, Palette.Text, TextAnchor.MiddleCenter);
            val.horizontalOverflow = HorizontalWrapMode.Overflow; // довге значення не переноситься на другий рядок
            val.Size(-1, 54);
            val.gameObject.GetComponent<LayoutElement>().flexibleWidth = 1;
            Button(row.transform, "›", () => { plus(); val.text = value(); }, 30).Size(54, 54);
            return val;
        }
    }
}
