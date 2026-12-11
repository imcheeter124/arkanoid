using System;
using System.IO;
using BrickGame.Data;
using NUnit.Framework;

namespace BrickGame.Tests
{
    /// <summary>Збереження й завантаження файлів JSON. Усі тестові файли видаляються після кожного тесту.</summary>
    public class StorageTests
    {
        string _name;
        string _path;

        [SetUp]
        public void SetUp()
        {
            // унікальна назва, щоб не зачепити рівні та збереження гравця
            _name = "unit-test-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            _path = Path.Combine(Path.GetTempPath(), _name + ".json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var path in new[] { _path, Storage.LevelPath(_name), Storage.SavePath(_name) })
                if (File.Exists(path)) File.Delete(path);
        }

        LevelData TestLevel()
        {
            var level = new LevelData { name = _name, cols = 8, rows = 6, ballSpeed = 7.5f, lives = 5 };
            level.cells.Add(new CellData { x = 2, y = 1, type = BrickType.Strong, color = 4, hp = 3 });
            level.cells.Add(new CellData { x = 3, y = 1, type = BrickType.Bonus });
            return level;
        }

        [Test]
        public void SavedLevel_IsLoadedWithoutChanges()
        {
            Assert.IsNull(Storage.SaveLevel(TestLevel()));
            var loaded = Storage.LoadLevel(_name);
            Assert.IsTrue(loaded.Ok, loaded.Error);
            Assert.AreEqual(_name, loaded.Value.name);
            Assert.AreEqual(8, loaded.Value.cols);
            Assert.AreEqual(6, loaded.Value.rows);
            Assert.AreEqual(7.5f, loaded.Value.ballSpeed);
            Assert.AreEqual(5, loaded.Value.lives);
            Assert.AreEqual(2, loaded.Value.cells.Count);
            var cell = loaded.Value.Get(2, 1);
            Assert.AreEqual(BrickType.Strong, cell.type);
            Assert.AreEqual(4, cell.color);
            Assert.AreEqual(3, cell.hp);
        }

        [Test]
        public void SecondSave_OverwritesFile()
        {
            var level = TestLevel();
            Storage.SaveLevel(level);
            level.lives = 7;
            Assert.IsNull(Storage.SaveLevel(level));
            Assert.AreEqual(7, Storage.LoadLevel(_name).Value.lives);
            Assert.IsFalse(File.Exists(Storage.LevelPath(_name) + ".tmp"));
        }

        [Test]
        public void DeletedLevel_DoesNotExist()
        {
            Storage.SaveLevel(TestLevel());
            Assert.IsTrue(Storage.LevelExists(_name));
            Assert.IsNull(Storage.DeleteLevel(_name));
            Assert.IsFalse(Storage.LevelExists(_name));
        }

        [Test]
        public void MissingFile_ReturnsError()
        {
            StringAssert.Contains("не знайдено", Storage.LoadLevelFile(_path).Error);
        }

        [TestCase("", "порожній")]
        [TestCase("це не JSON", "пошкоджено")]
        [TestCase("{\"cols\": 14, \"rows\":", "пошкоджено")]
        [TestCase("{\"cells\": \"текст\"}", "пошкоджено")]
        [TestCase("{\"cols\": 500}", "розмір сітки")]
        public void DamagedFile_ReturnsErrorWithoutException(string text, string expected)
        {
            File.WriteAllText(_path, text);
            var result = Storage.LoadLevelFile(_path);
            Assert.IsFalse(result.Ok);
            StringAssert.Contains(expected, result.Error);
        }

        [Test]
        public void SavedGame_RestoresProgress()
        {
            var save = new SaveGame { level = TestLevel(), levelName = _name, score = 1250, lives = 2, time = 61.5f };
            Assert.IsNull(Storage.SaveProgress(_name, save));
            var loaded = Storage.LoadProgress(_name);
            Assert.IsTrue(loaded.Ok, loaded.Error);
            Assert.AreEqual(1250, loaded.Value.score);
            Assert.AreEqual(2, loaded.Value.lives);
            Assert.AreEqual(61.5f, loaded.Value.time);
            Assert.AreEqual(2, loaded.Value.level.cells.Count);
        }

        [Test]
        public void SavedGameWithWrongValues_IsCorrected()
        {
            Storage.SaveProgress(_name, new SaveGame { level = TestLevel(), score = -5, lives = 0, time = -1f });
            var loaded = Storage.LoadProgress(_name).Value;
            Assert.AreEqual(0, loaded.score);
            Assert.AreEqual(1, loaded.lives);
            Assert.AreEqual(0f, loaded.time);
        }

        [Test]
        public void SavedGameWithoutLevel_ReturnsError()
        {
            Storage.SaveProgress(_name, new SaveGame());
            StringAssert.Contains("відсутній рівень", Storage.LoadProgress(_name).Error);
        }
    }
}
