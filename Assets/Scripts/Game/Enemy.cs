using UnityEngine;

namespace BrickGame.Game
{
    /// <summary>
    /// Ворог, що повільно пролітає полем зверху вниз. Куля від нього відбивається,
    /// а від удару кулі, лазера або дотику платформи він зникає й дає очки.
    /// Рухом і анімацією ворогів керує <see cref="GameSession"/>.
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        /// <summary>Розмір у світових одиницях: 13 ігрових пікселів.</summary>
        public const float Size = 13 * Core.Gfx.P;

        public Rigidbody2D Body { get; private set; }
        public SpriteRenderer Visual { get; private set; }
        public float SpeedX { get; set; }
        public float Phase { get; private set; }
        public bool Dead { get; set; }

        public void Init(SpriteRenderer visual, float speedX)
        {
            Body = GetComponent<Rigidbody2D>();
            Visual = visual;
            SpeedX = speedX;
            Phase = Random.value * Mathf.PI * 2f;
        }
    }
}
