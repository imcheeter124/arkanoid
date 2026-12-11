using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BrickGame.Data;
using BrickGame.Game;
using BrickGame.Screens;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BrickGame.Tests
{
    /// <summary>
    /// Основа інтеграційних тестів: натискання кнопок за підписом, імітація клавіш, доступ до стану гри.
    /// Налаштування й рекорди гравця відновлюються після тестів, а тестові файли видаляються.
    /// </summary>
    public abstract class GameTestBase
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        protected string FileName;
        Keyboard _keyboard;
        bool _ownKeyboard;
        readonly Dictionary<string, byte[]> _backup = new Dictionary<string, byte[]>();

        protected static App App => BrickGame.App.I;
        protected static GameSession Session => UnityEngine.Object.FindFirstObjectByType<GameSession>();
        protected static EditorScreen Editor => UnityEngine.Object.FindFirstObjectByType<EditorScreen>();

        [OneTimeSetUp]
        public void BackUpPlayerFiles()
        {
            foreach (string file in new[] { "config.json", "records.json", "records.json.bak" })
            {
                string path = Path.Combine(Storage.Root, file);
                _backup[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            }
        }

        [OneTimeTearDown]
        public void RestorePlayerFiles()
        {
            foreach (var pair in _backup)
            {
                if (pair.Value != null) File.WriteAllBytes(pair.Key, pair.Value);
                else if (File.Exists(pair.Key)) File.Delete(pair.Key);
            }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            FileName = "test-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _ownKeyboard = Keyboard.current == null;
            _keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            App.Config.input = ControlDevice.Keyboard;
            CloseDialogs();
            App.ShowMainMenu();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            CloseDialogs();
            App.ShowMainMenu();
            yield return null;
            if (_ownKeyboard) InputSystem.RemoveDevice(_keyboard);
            foreach (string path in new[] { Storage.LevelPath(FileName), Storage.SavePath(FileName) })
                if (File.Exists(path)) File.Delete(path);
        }

        static void CloseDialogs()
        {
            for (int i = 0; i < 5 && App.Dialogs.AnyOpen; i++)
            {
                var button = Buttons().LastOrDefault(b => IsIn(b, "Dialogs")
                    && (Caption(b) == "Гаразд" || Caption(b) == "Скасувати" || Caption(b) == "Закрити"));
                if (button == null) return;
                var window = Window(button);
                button.onClick.Invoke();
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        static GameObject Window(Button button)
        {
            var t = button.transform;
            while (t != null && t.name != "Shade") t = t.parent;
            return t == null ? null : t.gameObject;
        }

        static bool IsIn(Component c, string parent)
        {
            for (var t = c.transform; t != null; t = t.parent) if (t.name == parent) return true;
            return false;
        }

        static IEnumerable<Button> Buttons() =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.InstanceID);

        static string Caption(Button b) => string.Join("\n", b.GetComponentsInChildren<Text>().Select(t => t.text)).Trim();

        /// <summary>Натискає кнопку, підпис якої починається з тексту; спершу шукає серед відкритих вікон.</summary>
        protected static void Click(string caption)
        {
            var found = Buttons().Where(b => b.interactable && Caption(b).StartsWith(caption)).ToList();
            Assert.IsNotEmpty(found, "Немає кнопки «" + caption + "»");
            (found.Find(b => IsIn(b, "Dialogs")) ?? found[0]).onClick.Invoke();
        }

        protected static bool HasButton(string caption) => Buttons().Any(b => Caption(b).StartsWith(caption));

        protected static bool HasText(string text) =>
            UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text.Contains(text));

        protected static void Type(string text)
        {
            var input = UnityEngine.Object.FindFirstObjectByType<InputField>();
            Assert.IsNotNull(input, "Немає поля введення");
            input.text = text;
        }

        protected IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        protected void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        protected static IEnumerator WaitFor(Func<bool> condition, float seconds, string message)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), message);
        }

        // ---------- стан гри ----------

        protected static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Any).GetValue(target);

        protected static void Set(object target, string field, object value) => target.GetType().GetField(field, Any).SetValue(target, value);

        protected static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Any).Invoke(target, args);

        protected static List<Ball> Balls => Get<List<Ball>>(Session, "_balls");
        protected static List<Brick> Bricks => Get<List<Brick>>(Session, "_bricks");
        protected static int Score => Get<int>(Session, "_score");
        protected static int Lives => Get<int>(Session, "_lives");

        protected static LevelData Level(params CellData[] cells)
        {
            var level = new LevelData { name = "Тестовий рівень", cols = 8, rows = 6 };
            level.cells.AddRange(cells);
            return level;
        }

        protected static CellData Cell(int x, int y, BrickType type = BrickType.Normal, int hp = 1) =>
            new CellData { x = x, y = y, type = type, hp = hp };

        protected static IEnumerator Start(LevelData level)
        {
            App.StartLevel(level, true);
            yield return null;
            yield return null;
            Set(Session, "_enemyTimer", 1000f); // вороги не з'являються випадково
        }

        /// <summary>Ставить кулю під блок і запускає вгору.</summary>
        protected static IEnumerator HitFromBelow(Brick brick)
        {
            Balls[0].Launch(Vector2.up);
            Balls[0].PlaceAt(brick.transform.position + Vector3.down * 0.8f);
            Balls[0].Launch(Vector2.up);
            yield return new WaitForSeconds(0.25f);
        }
    }
}
