using System.Collections;
using System.IO;
using System.Linq;
using BrickGame.Data;
using BrickGame.Screens;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BrickGame.Tests
{
    /// <summary>Екрани: меню, вибір рівня, налаштування, редактор рівнів.</summary>
    public class ScreenTests : GameTestBase
    {
        static EditorCell FindCell(int x, int y) =>
            Object.FindObjectsByType<EditorCell>(FindObjectsSortMode.None).First(c => c.X == x && c.Y == y);

        static void Paint(int x, int y, PointerEventData.InputButton button = PointerEventData.InputButton.Left) =>
            FindCell(x, y).OnPointerDown(new PointerEventData(EventSystem.current) { button = button });

        static LevelData Edited => Get<LevelData>(Editor, "_level");

        static IEnumerator OpenEditor()
        {
            Click("Редактор рівнів");
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator MainMenu_OpensScreens()
        {
            Click("Нова гра");
            yield return null;
            Assert.IsTrue(HasText("Вибір рівня"));
            Click("‹ Меню");
            yield return null;
            Click("Налаштування");
            yield return null;
            Assert.IsTrue(HasText("Роздільна здатність"));
            Click("‹ Меню");
            yield return null;
            Click("Редактор рівнів");
            yield return null;
            Assert.IsNotNull(Editor);
        }

        [UnityTest]
        public IEnumerator LevelSelect_ShowsAndStartsDefaultLevel()
        {
            Click("Нова гра");
            yield return null;
            for (int i = 0; i < DefaultLevels.Count; i++) Assert.IsTrue(HasText(DefaultLevels.Build(i).name));
            Click(DefaultLevels.Build(2).name);
            yield return null;
            Assert.IsNotNull(Session);
        }

        [UnityTest]
        public IEnumerator LevelSelect_StartsCustomLevel()
        {
            var level = Level(Cell(1, 1));
            level.name = FileName;
            Storage.SaveLevel(level);
            App.ShowLevelSelect(true);
            yield return null;
            Click(FileName);
            yield return null;
            Assert.IsNotNull(Session);
        }

        [UnityTest]
        public IEnumerator LevelSelect_RejectsImpassableLevel()
        {
            var level = Level(Cell(0, 0));
            for (int x = 0; x < level.cols; x++) level.cells.Add(Cell(x, 3, BrickType.Unbreakable));
            level.name = FileName;
            Storage.SaveLevel(level);
            App.ShowLevelSelect(true);
            yield return null;
            Click(FileName);
            yield return null;
            Assert.IsNull(Session);
            Assert.IsTrue(HasText("Некоректний рівень"));
        }

        [UnityTest]
        public IEnumerator LevelSelect_ReportsDamagedFile()
        {
            Directory.CreateDirectory(Storage.LevelsDir);
            File.WriteAllText(Storage.LevelPath(FileName), "{ пошкоджено");
            App.ShowLevelSelect(true);
            yield return null;
            Assert.IsTrue(HasText("Помилка читання файлу"));
        }

        [UnityTest]
        public IEnumerator DamagedSave_IsReported()
        {
            Directory.CreateDirectory(Storage.SavesDir);
            File.WriteAllText(Storage.SavePath(FileName), "");
            App.LoadSavedGame(FileName);
            yield return null;
            Assert.IsNull(Session);
            Assert.IsTrue(HasText("Помилка читання файлу"));
        }

        [UnityTest]
        public IEnumerator DamagedConfig_DoesNotStopGame()
        {
            File.WriteAllText(Path.Combine(Storage.Root, "config.json"), "{ пошкоджено");
            File.WriteAllText(Path.Combine(Storage.Root, "records.json"), "{ пошкоджено");
            // перезапуск гри: знищуємо її об'єкти й створюємо заново
            Object.Destroy(App.Canvas.gameObject);
            Object.Destroy(App.gameObject);
            foreach (string name in new[] { "Backdrop", "PostFx", "Scanlines", "EventSystem" })
                Object.Destroy(GameObject.Find(name));
            yield return null;
            typeof(BrickGame.App).GetMethod("Boot", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
            yield return null;
            yield return null;
            Assert.IsTrue(HasText("Помилка читання файлу"));
            Assert.AreEqual(new GameConfig().width, App.Config.width);
            Assert.AreEqual(0, App.Records.entries.Count);
        }

        [UnityTest]
        public IEnumerator Settings_AreSaved()
        {
            App.ShowSettings();
            yield return null;
            var slider = Object.FindObjectsByType<Slider>(FindObjectsSortMode.InstanceID).First(s => s.maxValue > 2f);
            slider.value = 2f;
            Click("Зберегти та застосувати");
            yield return null;
            Assert.AreEqual(2f, Storage.LoadConfig(out _).mouseSensitivity, 0.01f);
        }

        [UnityTest]
        public IEnumerator UnsavedSettings_AreRestored()
        {
            App.ShowSettings();
            yield return null;
            float before = App.Config.mouseSensitivity;
            Object.FindObjectsByType<Slider>(FindObjectsSortMode.InstanceID).First(s => s.maxValue > 2f).value = before + 0.5f;
            Click("‹ Меню");
            yield return null;
            Assert.IsTrue(HasText("Незбережені зміни"));
            Click("Не зберігати");
            yield return null;
            Assert.AreEqual(before, App.Config.mouseSensitivity, 0.01f);
        }

        [UnityTest]
        public IEnumerator Records_AreCleared()
        {
            App.Records.entries.Add(new RecordEntry { level = "A", score = 1 });
            App.ShowSettings();
            yield return null;
            Click("Скинути рекорди");
            yield return null;
            Click("Скинути");
            yield return null;
            Assert.AreEqual(0, Storage.LoadRecords(out _).entries.Count);
        }

        [UnityTest]
        public IEnumerator Editor_PaintsAndErasesBricks()
        {
            yield return OpenEditor();
            Click("Міцний");
            Paint(2, 1);
            Assert.AreEqual(BrickType.Strong, Edited.Get(2, 1).type);
            yield return null;
            Paint(2, 1, PointerEventData.InputButton.Right);
            Assert.IsNull(Edited.Get(2, 1));
        }

        [UnityTest]
        public IEnumerator Editor_FillsGapsOfFastStroke()
        {
            yield return OpenEditor();
            Editor.BeginStroke();
            Editor.StrokeTo(0, 0, false);
            Editor.StrokeTo(5, 0, false);
            Assert.AreEqual(6, Edited.cells.Count);
        }

        [UnityTest]
        public IEnumerator Editor_UndoAndRedo()
        {
            yield return OpenEditor();
            Paint(1, 1);
            yield return null;
            Click("Undo");
            Assert.AreEqual(0, Edited.cells.Count);
            Click("Redo");
            Assert.AreEqual(1, Edited.cells.Count);
            Click("Очистити");
            Assert.AreEqual(0, Edited.cells.Count);
        }

        [UnityTest]
        public IEnumerator Editor_UndoRestoresGridSize()
        {
            yield return OpenEditor();
            Call(Editor, "Resize", 1, 0);
            Assert.AreEqual(15, Edited.cols);
            yield return null;
            Click("Undo");
            yield return null;
            yield return null;
            Assert.AreEqual(14, Edited.cols);
        }

        [UnityTest]
        public IEnumerator Editor_RejectsEmptyLevel()
        {
            yield return OpenEditor();
            Click("Зберегти");
            yield return null;
            Assert.IsTrue(HasText("Помилка валідації"));
        }

        [UnityTest]
        public IEnumerator Editor_RejectsWrongName()
        {
            yield return OpenEditor();
            Paint(1, 1);
            Click("Зберегти");
            yield return null;
            Type("CON");
            Click("Зберегти");
            yield return null;
            Assert.IsTrue(HasText("Некоректна назва"));
        }

        [UnityTest]
        public IEnumerator Editor_SavesOverwritesAndLoadsLevel()
        {
            yield return OpenEditor();
            Paint(1, 1);
            Click("Зберегти");
            yield return null;
            Type(FileName);
            Click("Зберегти");
            yield return null;
            Assert.AreEqual(1, Storage.LoadLevel(FileName).Value.cells.Count);

            Paint(2, 1);
            Click("Зберегти");
            yield return null;
            Click("Зберегти");
            yield return null;
            Click("Перезаписати");
            yield return null;
            Assert.AreEqual(2, Storage.LoadLevel(FileName).Value.cells.Count);

            Click("Новий");
            yield return null;
            yield return null;
            Assert.AreEqual(0, Edited.cells.Count);
            Click("Завантажити");
            yield return null;
            Click(FileName);
            yield return null;
            yield return null;
            Assert.AreEqual(2, Edited.cells.Count);
        }

        [UnityTest]
        public IEnumerator Editor_AsksBeforeLosingChanges()
        {
            yield return OpenEditor();
            Paint(1, 1);
            Click("‹ Меню");
            yield return null;
            Assert.IsTrue(HasText("Незбережені зміни"));
            Click("Скасувати");
            yield return null;
            Assert.IsNotNull(Editor);
        }

        [UnityTest]
        public IEnumerator PlayTest_ReturnsToEditor()
        {
            yield return OpenEditor();
            Paint(1, 1);
            Click("Play Test");
            yield return null;
            yield return null;
            Assert.IsNotNull(Session);
            int records = App.Records.entries.Count;
            Call(Session, "Finish", true);
            Assert.AreEqual(records, App.Records.entries.Count);
            Click("Повернутися до редактора");
            yield return null;
            yield return null;
            Assert.AreEqual(1, Edited.cells.Count);
        }
    }
}
