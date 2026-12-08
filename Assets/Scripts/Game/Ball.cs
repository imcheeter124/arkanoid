using BrickGame.Core;
using UnityEngine;

namespace BrickGame.Game
{
    /// <summary>
    /// Куля. Рух і зіткнення обчислює Unity 2D Physics; тут підтримується стала швидкість
    /// і задається кут відбиття від платформи залежно від точки контакту.
    /// Під дією бонусу «Липка платформа» куля прилипає до платформи до наступного запуску.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Ball : MonoBehaviour
    {
        public const float Radius = 0.14f;
        const float MaxPaddleAngle = 62f;     // градусів від вертикалі на краю платформи
        const float MinVerticalShare = 0.22f; // щоб куля не «зависала» в горизонтальному русі

        public Rigidbody2D Body { get; private set; }
        public bool Launched { get; private set; }

        /// <summary>Куля прилипла до платформи (бонус «Липка платформа»).</summary>
        public bool Stuck { get; private set; }
        /// <summary>Зміщення прилиплої кулі від центру платформи.</summary>
        public float StickOffset { get; private set; }
        /// <summary>Скільки секунд куля вже тримається на платформі.</summary>
        public float StuckTime { get; set; }

        GameSession _session;
        bool _stickPending;
        float _pendingOffset;

        public void Init(GameSession session)
        {
            _session = session;
            Body = GetComponent<Rigidbody2D>();
        }

        /// <summary>Напрямок відбиття від платформи: offset від -1 (лівий край) до 1 (правий край).</summary>
        public static Vector2 PaddleDirection(float offset)
        {
            float angle = Mathf.Clamp(offset, -1f, 1f) * MaxPaddleAngle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        public void Launch(Vector2 direction)
        {
            Launched = true;
            Stuck = false;
            Body.simulated = true;
            Body.linearVelocity = direction.normalized * _session.BallSpeed;
        }

        public void Hold(Vector2 position)
        {
            Launched = false;
            Stuck = false;
            _stickPending = false;
            Body.simulated = false;
            Body.linearVelocity = Vector2.zero;
            PlaceAt(position);
        }

        /// <summary>Прилипання до платформи: куля лишається «запущеною», але не рухається сама.</summary>
        public void Stick(float offset)
        {
            Stuck = true;
            StickOffset = offset;
            StuckTime = 0f;
            Body.simulated = false;
            Body.linearVelocity = Vector2.zero;
        }

        public void PlaceAt(Vector2 position)
        {
            Body.position = position;
            transform.position = position;
        }

        void FixedUpdate()
        {
            if (!Launched || Stuck) return;
            if (_stickPending)
            {
                // фізичний стан змінюємо поза обробником зіткнення
                _stickPending = false;
                Stick(_pendingOffset);
                return;
            }
            Vector2 v = Body.linearVelocity;
            // страховка: якщо фізика все ж виштовхнула кулю за борт (наприклад, платформа затисла її
            // біля стіни), повертаємо кулю в поле й відбиваємо від цього борту
            Vector2 p = Body.position;
            float minX = GameSession.FieldLeft + Radius, maxX = GameSession.FieldRight - Radius, maxY = GameSession.FieldTop - Radius;
            bool outside = false;
            if (p.x < minX) { p.x = minX; v.x = Mathf.Abs(v.x); outside = true; }
            else if (p.x > maxX) { p.x = maxX; v.x = -Mathf.Abs(v.x); outside = true; }
            if (p.y > maxY) { p.y = maxY; v.y = -Mathf.Abs(v.y); outside = true; }
            if (outside) Body.position = p;
            if (v.sqrMagnitude < 0.01f) v = Vector2.up;
            Vector2 dir = v.normalized;
            if (Mathf.Abs(dir.y) < MinVerticalShare)
            {
                dir.y = MinVerticalShare * (dir.y < 0 ? -1f : 1f);
                dir.Normalize();
            }
            Body.linearVelocity = dir * _session.BallSpeed;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (!Launched || Stuck) return;
            var paddle = collision.collider.GetComponent<Paddle>();
            if (paddle != null)
            {
                // відбиваємо лише від верхньої грані платформи
                if (transform.position.y > paddle.transform.position.y)
                {
                    float dx = transform.position.x - paddle.transform.position.x;
                    Body.linearVelocity = PaddleDirection(dx / (paddle.Width * 0.5f)) * _session.BallSpeed;
                    if (_session.CatchActive)
                    {
                        _stickPending = true;
                        _pendingOffset = Mathf.Clamp(dx, -paddle.Width * 0.5f, paddle.Width * 0.5f);
                    }
                }
                _session.App.Audio.Play(Sfx.Paddle);
                return;
            }

            var enemy = collision.collider.GetComponent<Enemy>();
            if (enemy != null)
            {
                _session.KillEnemy(enemy);
                return;
            }

            var brick = collision.collider.GetComponent<Brick>();
            if (brick != null)
            {
                _session.OnBallHitBrick();
                bool destroyed = brick.Hit();
                _session.App.Audio.Play(destroyed ? Sfx.Brick : Sfx.BrickStrong);
                return;
            }
            _session.App.Audio.Play(Sfx.Wall);
        }
    }
}
