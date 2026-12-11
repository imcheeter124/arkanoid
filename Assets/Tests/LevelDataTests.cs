using BrickGame.Data;
using NUnit.Framework;

namespace BrickGame.Tests
{
    /// <summary>Перевірка структури рівня, стандартних рівнів і таблиці рекордів.</summary>
    public class LevelDataTests
    {
        [Test]
        public void NewLevel_HasCorrectStructure()
        {
            Assert.IsNull(new LevelData().CheckStructure());
        }

        [TestCase(5, 10)]
        [TestCase(21, 10)]
        [TestCase(14, 3)]
        [TestCase(14, 17)]
        public void WrongGridSize_IsRejected(int cols, int rows)
        {
            var level = new LevelData { cols = cols, rows = rows };
            StringAssert.Contains("розмір сітки", level.CheckStructure());
        }

        [TestCase(1.9f)]
        [TestCase(20.1f)]
        public void WrongBallSpeed_IsRejected(float speed)
        {
            StringAssert.Contains("швидкість", new LevelData { ballSpeed = speed }.CheckStructure());
        }

        [TestCase(0)]
        [TestCase(10)]
        public void WrongLives_AreRejected(int lives)
        {
            StringAssert.Contains("життів", new LevelData { lives = lives }.CheckStructure());
        }

        [Test]
        public void BrickOutsideGrid_IsRejected()
        {
            var level = new LevelData();
            level.cells.Add(new CellData { x = level.cols, y = 0 });
            StringAssert.Contains("за межами сітки", level.CheckStructure());
        }

        [Test]
        public void TwoBricksInOneCell_AreRejected()
        {
            var level = new LevelData();
            level.cells.Add(new CellData { x = 1, y = 1 });
            level.cells.Add(new CellData { x = 1, y = 1 });
            StringAssert.Contains("в одній клітинці", level.CheckStructure());
        }

        [Test]
        public void UnknownBrickType_IsRejected()
        {
            var level = new LevelData();
            level.cells.Add(new CellData { type = (BrickType)99 });
            StringAssert.Contains("невідомий тип", level.CheckStructure());
        }

        [Test]
        public void MissingCells_AreRejected()
        {
            StringAssert.Contains("список блоків", new LevelData { cells = null }.CheckStructure());
        }

        [Test]
        public void Clone_DoesNotChangeOriginal()
        {
            var level = new LevelData();
            level.cells.Add(new CellData { x = 1, y = 1, color = 3 });
            var copy = level.Clone();
            copy.cells[0].color = 5;
            copy.cells.Add(new CellData());
            Assert.AreEqual(1, level.cells.Count);
            Assert.AreEqual(3, level.cells[0].color);
        }

        [Test]
        public void DefaultLevels_AreCorrectAndPassable([Range(0, 7)] int index)
        {
            var level = DefaultLevels.Build(index);
            Assert.IsNull(level.CheckStructure());
            Assert.IsNull(LevelValidator.Validate(level));
        }

        [TestCase(0, 2)]
        [TestCase(2, 3)]
        [TestCase(4, 4)]
        [TestCase(7, 4)]
        public void StrongBrickHits_GrowWithLevel(int index, int expected)
        {
            Assert.AreEqual(expected, DefaultLevels.StrongHp(index));
        }

        [Test]
        public void BestRecord_IsMaximumOfItsLevel()
        {
            var table = new RecordTable();
            table.entries.Add(new RecordEntry { level = "A", score = 100 });
            table.entries.Add(new RecordEntry { level = "A", score = 300 });
            table.entries.Add(new RecordEntry { level = "B", score = 900 });
            Assert.AreEqual(300, table.Best("A"));
            Assert.AreEqual(0, table.Best("C"));
        }
    }
}
