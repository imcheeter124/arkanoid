using BrickGame.Game;
using NUnit.Framework;
using UnityEngine;

namespace BrickGame.Tests
{
    /// <summary>Напрямок відбиття кулі від платформи.</summary>
    public class BallTests
    {
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 31f)]
        [TestCase(1f, 62f)]
        [TestCase(-1f, -62f)]
        [TestCase(5f, 62f)]
        public void BounceAngle_DependsOnHitPoint(float offset, float expectedAngle)
        {
            Vector2 direction = Ball.PaddleDirection(offset);
            float angle = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            Assert.AreEqual(expectedAngle, angle, 0.01f);
        }

        [Test]
        public void BounceDirection_IsUnitAndPointsUp([Values(-1f, -0.3f, 0f, 0.7f, 1f)] float offset)
        {
            Vector2 direction = Ball.PaddleDirection(offset);
            Assert.AreEqual(1f, direction.magnitude, 0.0001f);
            Assert.Greater(direction.y, 0f);
        }
    }
}
