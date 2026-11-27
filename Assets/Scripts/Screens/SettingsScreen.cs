using System.Collections.Generic;
using BrickGame.Data;
using BrickGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BrickGame.Screens
{
    /// <summary>Налаштування відео, звуку, керування та локальних даних.</summary>
    public static class SettingsScreen
    {
        static readonly string[] Modes = { "Повноекранний (Fullscreen)", "Повноекранне вікно (Borderless)", "Віконний (Windowed)" };

        public static void Build(App app)
        {
            var cfg = app.Config;
            var root = app.NewScreen("Settings");
            // Елементи змінюють налаштування одразу (щоб, наприклад, гучність було чути під час перетягування),
            // тому запам'ятовуємо збережений стан: вихід без «Зберегти» повертає його.
            string saved = JsonUtility.ToJson(cfg);

            var title = UIKit.Label(root, "Налаштування", 60, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(900, 80));

            var panel = UIKit.Panel(root, Palette.Panel, "Panel");
            panel.rectTransform.Center(new Vector2(0, -20), new Vector2(1000, 800));
            var stack = UIKit.VStack(panel.transform, 10, 36);
            ((RectTransform)stack.transform).Stretch();

            // ---- відео ----
            Header(stack.transform, "Відео");
            var resolutions = Resolutions();
            int resIndex = resolutions.FindIndex(r => r.x == cfg.width && r.y == cfg.height);
            if (resIndex < 0)
            {
                // збережена роздільність не підходить для монітора, на якому зараз гра (наприклад, 2560×1440
                // з іншого екрана на моніторі 1920×1080) — пропонуємо найбільшу, яку цей монітор підтримує
                resIndex = resolutions.Count - 1;
                cfg.width = resolutions[resIndex].x;
                cfg.height = resolutions[resIndex].y;
                saved = JsonUtility.ToJson(cfg); // це автоматичне виправлення, а не зміна користувача
            }
            UIKit.Stepper(stack.transform, "Режим екрана", () => Modes[cfg.screenMode],
                () => cfg.screenMode = (cfg.screenMode + 2) % 3, () => cfg.screenMode = (cfg.screenMode + 1) % 3, 300);
            UIKit.Stepper(stack.transform, "Роздільна здатність", () => $"{cfg.width} × {cfg.height}",
                () => { resIndex = (resIndex + resolutions.Count - 1) % resolutions.Count; cfg.width = resolutions[resIndex].x; cfg.height = resolutions[resIndex].y; },
                () => { resIndex = (resIndex + 1) % resolutions.Count; cfg.width = resolutions[resIndex].x; cfg.height = resolutions[resIndex].y; }, 300);

            // ---- звук ----
            Header(stack.transform, "Звук");
            SliderRow(stack.transform, "Загальна гучність", 0, 1, cfg.masterVolume, v => { cfg.masterVolume = v; app.Audio.Apply(cfg); }, Percent);
            SliderRow(stack.transform, "Фонова музика", 0, 1, cfg.musicVolume, v => { cfg.musicVolume = v; app.Audio.Apply(cfg); }, Percent);
            SliderRow(stack.transform, "Звукові ефекти", 0, 1, cfg.sfxVolume, v => { cfg.sfxVolume = v; app.Audio.Apply(cfg); }, Percent);

            // ---- керування ----
            Header(stack.transform, "Керування");
            UIKit.Stepper(stack.transform, "Пристрій вводу", () => cfg.input == ControlDevice.Mouse ? "Миша" : "Клавіатура",
                () => cfg.input = cfg.input == ControlDevice.Mouse ? ControlDevice.Keyboard : ControlDevice.Mouse,
                () => cfg.input = cfg.input == ControlDevice.Mouse ? ControlDevice.Keyboard : ControlDevice.Mouse, 300);
            SliderRow(stack.transform, "Чутливість", 0.2f, 3f, cfg.mouseSensitivity, v => cfg.mouseSensitivity = v, v => v.ToString("0.0") + "×");

            // ---- дані ----
            Header(stack.transform, "Локальні дані");
            var dataRow = UIKit.HStack(stack.transform, 16);
            dataRow.Size(-1, 60);
            var count = UIKit.Label(dataRow.transform, RecordsText(app), 24, Palette.TextDim);
            count.Size(-1, 60);
            count.GetComponent<LayoutElement>().flexibleWidth = 1;
            UIKit.Button(dataRow.transform, "Скинути рекорди", () =>
                app.Dialogs.Confirm("Скидання рекордів", "Таблицю рекордів буде очищено.\nЦю дію не можна скасувати.", "Скинути", () =>
                {
                    app.Records.entries.Clear();
                    app.SaveRecords();
                    count.text = RecordsText(app);
                    app.Dialogs.Toast("Таблицю рекордів очищено");
                }), 24, Palette.Dim(Palette.Danger, 0.7f)).Size(300, 56);

            // ---- кнопки ----
            var buttons = UIKit.HStack(root, 20, 0, TextAnchor.MiddleCenter, "Buttons");
            ((RectTransform)buttons.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(900, 72));
            UIKit.Button(buttons.transform, "Зберегти та застосувати", () =>
            {
                app.ApplyConfig(true);
                string error = Storage.SaveConfig(cfg);
                if (error != null) app.Dialogs.Message("Помилка запису", "Налаштування не збережено: " + error, true);
                else
                {
                    saved = JsonUtility.ToJson(cfg);
                    app.Dialogs.Toast("Налаштування збережено");
                }
            }, 28, Palette.Primary).Size(440, 72);
            UIKit.Button(buttons.transform, "‹ Меню", () =>
            {
                if (JsonUtility.ToJson(cfg) == saved) { app.ShowMainMenu(); return; }
                app.Dialogs.Confirm("Незбережені зміни", "Налаштування змінено, але не збережено.\nВийти без збереження?",
                    "Не зберігати", () =>
                    {
                        JsonUtility.FromJsonOverwrite(saved, cfg); // повертаємо збережені значення
                        app.Audio.Apply(cfg);
                        app.ShowMainMenu();
                    });
            }, 28).Size(260, 72);
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100) + " %";

        static string RecordsText(App app) => $"Записів у таблиці рекордів: {app.Records.entries.Count}";

        static void Header(Transform parent, string text)
            => UIKit.Label(parent, text, 28, Palette.Accent, TextAnchor.LowerLeft, FontStyle.Bold).Size(-1, 44);

        static void SliderRow(Transform parent, string caption, float min, float max, float value,
            System.Action<float> onChange, System.Func<float, string> format)
        {
            var row = UIKit.HStack(parent, 16);
            row.Size(-1, 50);
            UIKit.Label(row.transform, caption, 24, Palette.TextDim).Size(300, 50);
            Text val = null;
            var slider = UIKit.Slider(row.transform, min, max, value, v => { onChange(v); if (val != null) val.text = format(v); });
            slider.Size(-1, 50);
            slider.GetComponent<LayoutElement>().flexibleWidth = 1;
            val = UIKit.Label(row.transform, format(value), 24, Palette.Text, TextAnchor.MiddleRight);
            val.Size(110, 50);
        }

        /// <summary>Роздільності, які підтримує монітор, на якому зараз відкрито гру (не більші за його власну).</summary>
        static List<Vector2Int> Resolutions()
        {
            var display = Screen.mainWindowDisplayInfo;
            int maxW = display.width > 0 ? display.width : Screen.currentResolution.width;
            int maxH = display.height > 0 ? display.height : Screen.currentResolution.height;
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (r.width >= 1024 && r.width <= maxW && r.height <= maxH && !list.Contains(v)) list.Add(v);
            }
            // стандартні 16:9, якщо драйвер їх не перелічив (лише ті, що вміщуються на монітор)
            foreach (var v in new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) })
                if (v.x <= maxW && v.y <= maxH && !list.Contains(v)) list.Add(v);
            var native = new Vector2Int(maxW, maxH);
            if (!list.Contains(native)) list.Add(native);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }
    }
}
