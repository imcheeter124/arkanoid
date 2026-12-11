using BrickGame.Data;
using BrickGame.UI;
using UnityEngine;

namespace BrickGame.Screens
{
    /// <summary>Головне меню: навігація між усіма модулями застосунку.</summary>
    public static class MainMenuScreen
    {
        public static void Build(App app)
        {
            var root = app.NewScreen("MainMenu");

            // піксельний аркадний логотип з «об'ємною» тінню, що повільно погойдується
            var title = UIKit.Label(root, App.Title, 120, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1600, 120));
            title.gameObject.AddComponent<UiBob>();
            var sub = UIKit.Label(root, App.Subtitle, 32, Palette.TextDim, TextAnchor.MiddleCenter);
            sub.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -270), new Vector2(1400, 50));

            var menu = UIKit.VStack(root, 22, 0, TextAnchor.UpperCenter, "Menu");
            ((RectTransform)menu.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, 150), new Vector2(520, 620));

            UIKit.Button(menu.transform, "Нова гра", () => app.ShowLevelSelect(), 34, Palette.Primary).Size(-1, 84);
            var cont = UIKit.Button(menu.transform, "Завантажити гру", app.ContinueSavedGame, 30);
            cont.Size(-1, 72);
            cont.interactable = Storage.HasSaveGame;
            UIKit.Button(menu.transform, "Редактор рівнів", () => app.ShowEditor(), 30).Size(-1, 72);
            UIKit.Button(menu.transform, "Налаштування", app.ShowSettings, 30).Size(-1, 72);
            UIKit.Button(menu.transform, "Вихід", App.Quit, 30).Size(-1, 72);

            string controls = app.Config.input == ControlDevice.Mouse
                ? "Керування: миша · клацання — запуск кулі"
                : "Керування: стрілки або A / D (Shift — швидше) · пробіл — запуск кулі";
            var hint = UIKit.Label(root, controls + " · Esc — пауза", 22,
                Palette.TextDim, TextAnchor.MiddleCenter);
            hint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(1600, 40));
        }
    }
}
