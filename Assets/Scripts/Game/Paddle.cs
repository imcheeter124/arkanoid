using UnityEngine;

namespace BrickGame.Game
{
    /// <summary>Платформа гравця.</summary>
    public class Paddle : MonoBehaviour
    {
        public float Width { get; private set; }
        public Rigidbody2D Body { get; private set; }
        BoxCollider2D _collider;
        SpriteRenderer _visual;

        public void Init(float width, SpriteRenderer visual)
        {
            Body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            _visual = visual;
            SetWidth(width);
        }

        public void SetWidth(float width)
        {
            Width = width;
            _collider.size = new Vector2(width, GameSession.PaddleHeight);
            // спрайт 9-slice: змінюється лише середня частина, піксельні торці лишаються незмінними
            _visual.size = new Vector2(width, GameSession.PaddleHeight);
        }
    }
}
