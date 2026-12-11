using BrickGame.Data;
using NUnit.Framework;

namespace BrickGame.Tests
{
    /// <summary>Перевірка прохідності рівня (пошук у ширину).</summary>
    public class LevelValidatorTests
    {
        static LevelData EmptyLevel()
        {
            return new LevelData { cols = 6, rows = 4 };
        }

        static void Add(LevelData level, int x, int y, BrickType type)
        {
            level.cells.Add(new CellData { x = x, y = y, type = type });
        }

        [Test]
        public void EmptyLevel_IsRejected()
        {
            StringAssert.Contains("не містить жодного блоку", LevelValidator.Validate(EmptyLevel()));
        }

        [Test]
        public void OnlyUnbreakableBricks_AreRejected()
        {
            var level = EmptyLevel();
            Add(level, 2, 1, BrickType.Unbreakable);
            StringAssert.Contains("не містить жодного блоку", LevelValidator.Validate(level));
        }

        [TestCase(BrickType.Normal)]
        [TestCase(BrickType.Strong)]
        [TestCase(BrickType.Bonus)]
        public void ReachableBrick_IsAccepted(BrickType type)
        {
            var level = EmptyLevel();
            Add(level, 2, 0, type);
            Assert.IsNull(LevelValidator.Validate(level));
        }

        [Test]
        public void FullUnbreakableRow_BlocksTrajectory()
        {
            var level = EmptyLevel();
            Add(level, 2, 0, BrickType.Normal);
            for (int x = 0; x < level.cols; x++) Add(level, x, 2, BrickType.Unbreakable);
            StringAssert.Contains("повністю заблокована", LevelValidator.Validate(level));
        }

        [Test]
        public void GapInUnbreakableRow_OpensTrajectory()
        {
            var level = EmptyLevel();
            Add(level, 2, 0, BrickType.Normal);
            for (int x = 0; x < level.cols - 1; x++) Add(level, x, 2, BrickType.Unbreakable);
            Assert.IsNull(LevelValidator.Validate(level));
        }

        [Test]
        public void OneEnclosedBrick_IsReported()
        {
            var level = EmptyLevel();
            Add(level, 0, 0, BrickType.Normal);
            Add(level, 1, 0, BrickType.Unbreakable);
            Add(level, 0, 1, BrickType.Unbreakable);
            Add(level, 4, 0, BrickType.Normal);
            StringAssert.Contains("до 1 бл.", LevelValidator.Validate(level));
        }

        [Test]
        public void BrickBehindDestructibleBricks_IsAccepted()
        {
            var level = EmptyLevel();
            Add(level, 2, 0, BrickType.Normal);
            for (int x = 0; x < level.cols; x++) Add(level, x, 2, BrickType.Strong);
            Assert.IsNull(LevelValidator.Validate(level));
        }

        [Test]
        public void DiagonalGap_DoesNotOpenTrajectory()
        {
            var level = EmptyLevel();
            Add(level, 0, 0, BrickType.Normal);
            Add(level, 1, 0, BrickType.Unbreakable);
            Add(level, 0, 1, BrickType.Unbreakable);
            StringAssert.Contains("повністю заблокована", LevelValidator.Validate(level));
        }
    }
}
