using System;
using System.Collections;
using System.Collections.Generic;
using BrickGame.Data;
using UnityEngine;
using UnityEngine.UI;

namespace BrickGame.UI
{
    /// <summary>Допоміжні діалогові вікна поверх основного інтерфейсу.</summary>
    public class Dialogs : MonoBehaviour
    {
        RectTransform _layer;
        int _open;

        public bool AnyOpen => _open > 0;

        public static Dialogs Create(Canvas canvas)
        {
            var rt = UIKit.Node("Dialogs", canvas.transform);
            rt.Stretch();
            var d = rt.gameObject.AddComponent<Dialogs>();
            d._layer = rt;
            return d;
        }

        RectTransform Window(string title, Color titleColor, float height, out Transform body, out Action close)
        {
            _layer.SetAsLastSibling();
            var shade = UIKit.Panel(_layer, new Color(0, 0, 0, 0.62f), "Shade", false);
            shade.rectTransform.Stretch();
            var win = UIKit.Panel(shade.transform, Palette.Panel, "Window");
            win.rectTransform.Center(Vector2.zero, new Vector2(760, height));
            var stack = UIKit.VStack(win.transform, 18, 32);
            ((RectTransform)stack.transform).Stretch();
            UIKit.Label(stack.transform, title, 36, titleColor, TextAnchor.MiddleCenter, FontStyle.Bold).Size(-1, 50);
            body = stack.transform;
            _open++;
            var go = shade.gameObject;
            close = () => { if (go != null) { _open--; Destroy(go); } };
            return win.rectTransform;
        }

        /// <summary>Інформаційне повідомлення або повідомлення про помилку.</summary>
        public void Message(string title, string text, bool error = false, Action onOk = null)
        {
            Window(title, error ? Palette.Danger : Palette.Accent, 400, out var body, out var close);
            var label = UIKit.Label(body, text, 26, Palette.Text, TextAnchor.MiddleCenter);
            label.Size(-1, 170);
            var row = UIKit.HStack(body, 16, 0, TextAnchor.MiddleCenter);
            row.Size(-1, 64);
            UIKit.Button(row.transform, "Гаразд", () => { close(); onOk?.Invoke(); }).Size(240, 64);
        }

        /// <summary>Підтвердження дії (наприклад, перезапис файлу).</summary>
        public void Confirm(string title, string text, string yes, Action onYes, Action onNo = null)
        {
            Window(title, Palette.AccentWarm, 400, out var body, out var close);
            UIKit.Label(body, text, 26, Palette.Text, TextAnchor.MiddleCenter).Size(-1, 170);
            var row = UIKit.HStack(body, 16, 0, TextAnchor.MiddleCenter);
            row.Size(-1, 64);
            UIKit.Button(row.transform, yes, () => { close(); onYes?.Invoke(); }, 28, Palette.Dim(Palette.Danger, 0.75f)).Size(260, 64);
            UIKit.Button(row.transform, "Скасувати", () => { close(); onNo?.Invoke(); }).Size(260, 64);
        }

        /// <summary>Введення назви файлу.</summary>
        public void Prompt(string title, string hint, string initial, Action<string> onOk, string placeholder = "Назва файлу")
        {
            Window(title, Palette.Accent, 400, out var body, out var close);
            UIKit.Label(body, hint, 24, Palette.TextDim, TextAnchor.MiddleCenter).Size(-1, 60);
            var input = UIKit.Input(body, initial, placeholder);
            input.Size(-1, 64);
            var spacer = UIKit.Node("Spacer", body);
            spacer.Size(-1, 20);
            var row = UIKit.HStack(body, 16, 0, TextAnchor.MiddleCenter);
            row.Size(-1, 64);
            UIKit.Button(row.transform, "Зберегти", () => { string v = input.text; close(); onOk?.Invoke(v); }, 28, Palette.Primary).Size(260, 64);
            UIKit.Button(row.transform, "Скасувати", () => close()).Size(260, 64);
            input.ActivateInputField();
        }

        /// <summary>Вибір одного елемента зі списку (наприклад, файла рівня).</summary>
        /// <param name="describe">Необов'язковий підпис елемента (наприклад, деталі збереження); за замовчуванням — сама назва.</param>
        public void Pick(string title, List<string> items, string emptyText, Action<string> onPick, Func<string, string> describe = null)
        {
            Window(title, Palette.Accent, 720, out var body, out var close);
            var area = UIKit.Panel(body, Palette.Background, "List");
            area.Size(-1, 480);
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            area.gameObject.AddComponent<RectMask2D>();
            var content = UIKit.VStack(area.transform, 8, 12);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0, 1);
            crt.anchorMax = new Vector2(1, 1);
            crt.pivot = new Vector2(0.5f, 1);
            crt.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = crt;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40;
            if (items.Count == 0)
                UIKit.Label(content.transform, emptyText, 24, Palette.TextDim, TextAnchor.MiddleCenter).Size(-1, 120);
            foreach (var item in items)
            {
                string captured = item;
                if (describe == null)
                    UIKit.Button(content.transform, item, () => { close(); onPick?.Invoke(captured); }, 26).Size(-1, 56);
                else
                    UIKit.Button(content.transform, describe(item), () => { close(); onPick?.Invoke(captured); }, 22).Size(-1, 104);
            }
            var row = UIKit.HStack(body, 16, 0, TextAnchor.MiddleCenter);
            row.Size(-1, 64);
            UIKit.Button(row.transform, "Закрити", () => close()).Size(260, 64);
        }

        /// <summary>Коротке сповіщення про успішну операцію, зникає саме.</summary>
        public void Toast(string text)
        {
            _layer.SetAsLastSibling();
            var box = UIKit.Panel(_layer, Palette.Dim(Palette.Good, 0.4f), "Toast");
            box.raycastTarget = false;
            box.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(720, 70));
            UIKit.Label(box.transform, text, 28, Palette.Text, TextAnchor.MiddleCenter).rectTransform.Stretch(12, 0, 12, 0);
            StartCoroutine(Fade(box.gameObject));
        }

        IEnumerator Fade(GameObject go)
        {
            var group = go.AddComponent<CanvasGroup>();
            yield return new WaitForSecondsRealtime(1.8f);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                if (go == null) yield break;
                group.alpha = 1f - t / 0.4f;
                yield return null;
            }
            if (go != null) Destroy(go);
        }
    }
}
