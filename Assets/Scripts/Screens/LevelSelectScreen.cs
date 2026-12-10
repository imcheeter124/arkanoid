using System.Collections.Generic;
using BrickGame.Core;
using BrickGame.Data;
using BrickGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BrickGame.Screens
{
    /// <summary>Вибір рівня: вкладки стандартних і користувацьких рівнів із мініатюрами.</summary>
    public static class LevelSelectScreen
    {
        public static void Build(App app, bool customTab)
        {
            var root = app.NewScreen("LevelSelect");

            var title = UIKit.Label(root, "Вибір рівня", 60, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(900, 80));

            var back = UIKit.Button(root, "‹ Меню", app.ShowMainMenu, 28);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -44), new Vector2(220, 64));

            var tabs = UIKit.HStack(root, 16, 0, TextAnchor.MiddleCenter, "Tabs");
            ((RectTransform)tabs.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(900, 64));
            UIKit.Button(tabs.transform, "Стандартні", () => app.ShowLevelSelect(false), 28,
                customTab ? Palette.PanelLight : Palette.Primary).Size(320, 64);
            UIKit.Button(tabs.transform, "Користувацькі", () => app.ShowLevelSelect(true), 28,
                customTab ? Palette.Primary : Palette.PanelLight).Size(320, 64);

            // прокручувана сітка карток
            var area = UIKit.Panel(root, Palette.Panel, "Area");
            area.rectTransform.Stretch(60, 50, 60, 230);
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            area.gameObject.AddComponent<RectMask2D>();
            var content = UIKit.Node("Content", area.transform);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(410, 330);
            grid.spacing = new Vector2(26, 26);
            grid.padding = new RectOffset(30, 30, 30, 30);
            grid.childAlignment = TextAnchor.UpperCenter;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 50;

            if (!customTab)
            {
                var levels = DefaultLevels.All();
                for (int i = 0; i < levels.Count; i++)
                {
                    int index = i;
                    Card(app, content, levels[i], () => app.StartLevel(DefaultLevels.Build(index), false, index));
                }
            }
            else
            {
                var broken = new List<string>();
                int shown = 0;
                foreach (string name in Storage.ListCustomLevels())
                {
                    var r = Storage.LoadLevel(name);
                    if (!r.Ok) { broken.Add($"«{name}»: {r.Error}"); continue; }
                    var level = r.Value;
                    level.name = name;
                    Card(app, content, level, () =>
                    {
                        // файл міг бути змінений вручну або отриманий від іншого гравця — перевіряємо прохідність
                        string invalid = LevelValidator.Validate(level);
                        if (invalid != null)
                            app.Dialogs.Message("Некоректний рівень",
                                $"Рівень «{level.name}» не можна запустити: {invalid}\nВідкрийте його в редакторі рівнів і виправте.", true);
                        else
                            app.StartLevel(level.Clone(), true);
                    });
                    shown++;
                }
                if (shown == 0)
                {
                    var empty = UIKit.Label(root, "Користувацьких рівнів ще немає.\nСтворіть перший у редакторі рівнів.", 30,
                        Palette.TextDim, TextAnchor.MiddleCenter);
                    empty.rectTransform.Center(new Vector2(0, -60), new Vector2(900, 120));
                }
                if (broken.Count > 0)
                    app.Dialogs.Message("Помилка читання файлу",
                        "Не вдалося прочитати рівні:\n" + string.Join("\n", broken.GetRange(0, Mathf.Min(3, broken.Count))), true);
            }
        }

        static void Card(App app, Transform parent, LevelData level, System.Action play)
        {
            var btn = UIKit.Button(parent, "", play, 24, Palette.PanelLight);
            var thumbBg = UIKit.Panel(btn.transform, Palette.Background, "ThumbBg");
            thumbBg.raycastTarget = false;
            thumbBg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(378, 210));
            var raw = UIKit.Node("Thumb", thumbBg.transform).gameObject.AddComponent<RawImage>();
            raw.texture = Gfx.Thumbnail(level);
            raw.raycastTarget = false;
            // зберігаємо пропорції сітки (блок удвічі ширший за висоту)
            float aspect = level.cols * 2f / level.rows;
            float w = 358, h = w / aspect;
            if (h > 190) { h = 190; w = h * aspect; }
            raw.rectTransform.Center(Vector2.zero, new Vector2(w, h));

            var name = UIKit.Label(btn.transform, level.name, 28, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 52), new Vector2(390, 40));
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            int best = app.Records.Best(level.name);
            var info = UIKit.Label(btn.transform, best > 0 ? $"Рекорд: {best}" : "Ще не пройдено", 22,
                best > 0 ? Palette.AccentWarm : Palette.TextDim, TextAnchor.MiddleCenter);
            info.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(390, 34));
        }
    }
}
