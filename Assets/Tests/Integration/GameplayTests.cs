using System.Collections;
using System.Linq;
using BrickGame.Data;
using BrickGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace BrickGame.Tests
{
    /// <summary>Ігровий процес: куля, блоки, бонуси, вороги, пауза, перемога й поразка.</summary>
    public class GameplayTests : GameTestBase
    {
        [UnityTest]
        public IEnumerator DefaultLevel_BuildsAllBricks([NUnit.Framework.Range(0, 7)] int index)
        {
            App.StartLevel(DefaultLevels.Build(index), false, index);
            yield return null;
            Assert.AreEqual(DefaultLevels.Build(index).cells.Count, Bricks.Count);
            Assert.AreEqual(DefaultLevels.Build(index).lives, Lives);
            Assert.AreEqual(1, Balls.Count);
        }

        [UnityTest]
        public IEnumerator Space_LaunchesBall()
        {
            yield return Start(Level(Cell(0, 0)));
            Assert.IsFalse(Balls[0].Launched);
            yield return Press(Key.Space);
            Assert.IsTrue(Balls[0].Launched);
        }

        [UnityTest]
        public IEnumerator Arrow_MovesPaddle()
        {
            yield return Start(Level(Cell(0, 0)));
            var paddle = Get<Paddle>(Session, "_paddle");
            float x = paddle.transform.position.x;
            Hold(Key.RightArrow);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(paddle.transform.position.x, x + 0.5f);
            Hold(Key.A, Key.LeftShift);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(GameSession.FieldLeft + paddle.Width / 2, paddle.transform.position.x, 0.1f);
        }

        [UnityTest]
        public IEnumerator NormalBrick_IsDestroyedByOneHit()
        {
            yield return Start(Level(Cell(3, 2), Cell(0, 0)));
            yield return HitFromBelow(Bricks[0]);
            Assert.AreEqual(1, Bricks.Count);
            Assert.AreEqual(50, Score);
        }

        [UnityTest]
        public IEnumerator StrongBrick_IsDestroyedBySeveralHits()
        {
            yield return Start(Level(Cell(3, 2, BrickType.Strong, 3), Cell(0, 0)));
            var brick = Bricks[0];
            Assert.IsFalse(brick.Hit());
            Assert.IsFalse(brick.Hit());
            Assert.IsTrue(brick.Hit());
            Assert.AreEqual(200, Score);
        }

        [UnityTest]
        public IEnumerator UnbreakableBrick_IsNotDestroyed()
        {
            yield return Start(Level(Cell(3, 2, BrickType.Unbreakable), Cell(0, 0)));
            yield return HitFromBelow(Bricks[0]);
            Assert.AreEqual(2, Bricks.Count);
            Assert.AreEqual(0, Score);
        }

        [UnityTest]
        public IEnumerator LastBrick_WinsLevel()
        {
            yield return Start(Level(Cell(3, 2), Cell(0, 0, BrickType.Unbreakable)));
            yield return HitFromBelow(Bricks[0]);
            Assert.IsTrue(HasText("Рівень пройдено!"));
            Assert.AreEqual(50 + 3 * 500, Score);
            Assert.IsTrue(App.Records.entries.Any(e => e.level == "Тестовий рівень" && e.score == Score));
            Click("Зіграти ще раз");
            yield return null;
            yield return null;
            Assert.AreEqual(2, Bricks.Count);
        }

        [UnityTest]
        public IEnumerator NextLevel_OpensAfterVictory()
        {
            App.StartLevel(DefaultLevels.Build(0), false, 0);
            yield return null;
            Call(Session, "Finish", true);
            Click("Наступний рівень");
            yield return null;
            yield return null;
            Assert.AreEqual(DefaultLevels.Build(1).cells.Count, Bricks.Count);
        }

        [UnityTest]
        public IEnumerator LostBall_TakesLifeAndRespawns()
        {
            yield return Start(Level(Cell(0, 0)));
            Balls[0].Launch(Vector2.down);
            Balls[0].PlaceAt(new Vector2(5, GameSession.FieldBottom - 1f));
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(2, Lives);
            yield return new WaitForSeconds(1.3f);
            Assert.AreEqual(1, Balls.Count);
            Assert.IsFalse(Balls[0].Launched);
        }

        [UnityTest]
        public IEnumerator LastLife_EndsGame()
        {
            var level = Level(Cell(0, 0));
            level.lives = 1;
            yield return Start(level);
            Balls[0].Launch(Vector2.down);
            Balls[0].PlaceAt(new Vector2(5, GameSession.FieldBottom - 1f));
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(HasText("Гру завершено"));
            Click("До вибору рівня");
            yield return null;
            Assert.IsTrue(HasText("Вибір рівня"));
        }

        [UnityTest]
        public IEnumerator Escape_PausesAndResumesGame()
        {
            yield return Start(Level(Cell(0, 0)));
            yield return Press(Key.Escape);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(HasText("Пауза"));
            Click("Продовжити");
            yield return null;
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator FallingBonus_IsCaughtByPaddle()
        {
            yield return Start(Level(Cell(3, 2, BrickType.Bonus), Cell(0, 0)));
            var brick = Bricks[0];
            Get<Paddle>(Session, "_paddle").Body.position = new Vector2(brick.transform.position.x, GameSession.PaddleY);
            Set(Session, "_paddleX", brick.transform.position.x);
            Set(Session, "_paddleTarget", brick.transform.position.x);
            brick.Hit();
            int score = Score;
            yield return WaitFor(() => Score >= score + 100, 6f, "Бонус не підібрано");
        }

        [UnityTest]
        public IEnumerator ExtraLife_AddsLife()
        {
            yield return Start(Level(Cell(0, 0)));
            Call(Session, "ApplyBonus", BonusType.ExtraLife);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(4, Lives);
        }

        [UnityTest]
        public IEnumerator MultiBall_AddsTwoBalls()
        {
            yield return Start(Level(Cell(0, 0)));
            Balls[0].Launch(Vector2.up);
            Call(Session, "ApplyBonus", BonusType.MultiBall);
            yield return null;
            Assert.AreEqual(3, Balls.Count);
        }

        [UnityTest]
        public IEnumerator SlowBall_ReducesSpeed()
        {
            yield return Start(Level(Cell(0, 0)));
            float speed = Session.BallSpeed;
            Call(Session, "ApplyBonus", BonusType.SlowBall);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(speed * 0.65f, Session.BallSpeed, 0.01f);
        }

        [UnityTest]
        public IEnumerator ExpandPaddle_IsTemporary()
        {
            yield return Start(Level(Cell(0, 0)));
            var paddle = Get<Paddle>(Session, "_paddle");
            float width = paddle.Width;
            Call(Session, "ApplyBonus", BonusType.ExpandPaddle);
            yield return new WaitForSeconds(1f);
            Assert.Greater(paddle.Width, width + 0.5f);
            Balls[0].Launch(Vector2.up);
            Set(Session, "_wideTimer", 0.1f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(width, paddle.Width, 0.01f);
        }

        [UnityTest]
        public IEnumerator Catch_HoldsBallUntilFire()
        {
            yield return Start(Level(Cell(0, 0)));
            Call(Session, "ApplyBonus", BonusType.Catch);
            Balls[0].PlaceAt(new Vector2(0.2f, GameSession.PaddleY + 1.5f));
            Balls[0].Launch(Vector2.down);
            yield return WaitFor(() => Balls[0].Stuck, 2f, "Куля не прилипла");
            yield return Press(Key.Space);
            Assert.IsFalse(Balls[0].Stuck);
        }

        [UnityTest]
        public IEnumerator Laser_DestroysBrick()
        {
            yield return Start(Level(Cell(3, 4), Cell(4, 4), Cell(0, 0)));
            Balls[0].PlaceAt(new Vector2(-5f, 0f));
            Balls[0].Launch(Vector2.up);
            Call(Session, "ApplyBonus", BonusType.Laser);
            int bricks = Bricks.Count;
            Hold(Key.Space);
            yield return WaitFor(() => Bricks.Count < bricks, 3f, "Лазер не зруйнував блок");
        }

        [UnityTest]
        public IEnumerator Enemy_GivesScoreWhenKilled()
        {
            yield return Start(Level(Cell(0, 0)));
            Call(Session, "SpawnEnemy");
            yield return new WaitForSeconds(0.3f);
            var enemy = Object.FindFirstObjectByType<Enemy>();
            Assert.IsNotNull(enemy);
            Session.KillEnemy(enemy);
            yield return null;
            Assert.AreEqual(100, Score);
        }

        [UnityTest]
        public IEnumerator FiveThousandPoints_GiveLife()
        {
            yield return Start(Level(Cell(0, 0)));
            Call(Session, "AddScore", 5000);
            Assert.AreEqual(4, Lives);
            Call(Session, "AddScore", 4999);
            Assert.AreEqual(4, Lives);
        }

        [UnityTest]
        public IEnumerator Ball_StaysInsideField()
        {
            yield return Start(Level(Cell(0, 0, BrickType.Unbreakable), Cell(7, 0)));
            Balls[0].PlaceAt(new Vector2(GameSession.FieldRight + 0.3f, 0f));
            Balls[0].Launch(new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.3f);
            Vector2 p = Balls[0].transform.position;
            Assert.Less(p.x, GameSession.FieldRight);
            Assert.Greater(Mathf.Abs(Balls[0].Body.linearVelocity.y), 0.5f);
        }

        [UnityTest]
        public IEnumerator SavedGame_IsRestored()
        {
            yield return Start(Level(Cell(3, 2), Cell(0, 0)));
            yield return HitFromBelow(Bricks[0]);
            yield return Press(Key.Escape);
            Click("Зберегти гру");
            yield return null;
            Type(FileName);
            Click("Зберегти");
            yield return null;
            Assert.IsTrue(Storage.SaveExists(FileName));
            App.ShowMainMenu();
            yield return null;
            Click("Завантажити гру");
            yield return null;
            Click(FileName);
            yield return null;
            yield return null;
            Assert.AreEqual(1, Bricks.Count);
            Assert.AreEqual(50, Score);
        }
    }
}
