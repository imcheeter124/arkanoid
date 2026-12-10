using System;
using System.Collections.Generic;
using BrickGame.Core;
using BrickGame.Data;
using BrickGame.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BrickGame.Game
{
    /// <summary>
    /// Один сеанс проходження рівня: побудова поля, ігровий цикл, бонуси, HUD,
    /// пауза, умови перемоги й поразки, збереження прогресу.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        // геометрія поля у світових одиницях (камера показує 19,2 × 10,8; 1 одиниця = 100 пікселів інтерфейсу).
        // Поле — по центру екрана, над ним — рядок HUD, ліворуч — колонка активних бонусів.
        public const float FieldLeft = -7f, FieldRight = 7f, FieldTop = 4.35f, FieldBottom = -5.1f;
        public const float FieldWidth = FieldRight - FieldLeft;
        public const float PaddleY = -4.5f, PaddleHeight = 0.28f;
        const float PaddleWidth = 1.9f, PaddleWide = 2.9f;
        const float BonusDuration = 15f, BonusFallSpeed = 3.2f;
        const float BricksTopOffset = 0.7f;
        const float LaserDuration = 12f, LaserCooldown = 0.28f, LaserSpeed = 16f;
        const float CatchHold = 3f;                              // прилипла куля сама злітає через 3 с
        const float MaxSpeedUp = 1.5f, SpeedUpPerHit = 0.01f;  // поступове прискорення кулі
        const float RespawnDelay = 1.1f;                         // пауза після вибуху платформи
        const float EnemyMinGap = 9f, EnemyMaxGap = 15f, EnemyFallSpeed = 0.45f;
        const int MaxEnemies = 3, EnemyScore = 100, BonusScore = 100, WinLifeScore = 500;
        const int LifeEveryScore = 5000, MaxLives = 9;           // додаткове життя за кожні 5000 очок
        const int FullLivesScore = 1000;                         // бонус «життя», коли життів уже максимум

        public App App { get; private set; }
        /// <summary>Поточна швидкість кулі: швидкість рівня × накопичене прискорення × сповільнення від бонусу.</summary>
        public float BallSpeed => _level.ballSpeed * _speedUp * (_slowTimer > 0f ? 0.65f : 1f);

        LevelData _level, _original;
        bool _custom, _paused, _ended;
        bool _escHeld, _spaceHeld, _mouseHeld;
        int _defaultIndex;
        LevelData _editorLevel; // не null у режимі Play Test
        string _saveName;       // файл збереження, з яким пов'язано цей сеанс (null — ще не зберігався)

        Paddle _paddle;
        float _paddleTarget;        // куди гравець веде платформу
        float _paddleX;             // де платформа фактично (наздоганяє ціль не швидше за PaddleMaxSpeed)
        float _keyVel;              // поточна швидкість руху з клавіатури (з розгоном)

        // Керування платформою. Клавіатура розганяється: коротке натискання — точний повільний рух,
        // утримання — до KeyMaxSpeed (швидше за кулю), Shift — ривок. Миша не телепортує платформу:
        // та наздоганяє курсор не швидше за PaddleMaxSpeed, тож куля не може «проскочити» крізь неї.
        const float KeyStartSpeed = 5f, KeyMaxSpeed = 16f, KeyBoostSpeed = 22f, KeyAccel = 70f;
        const float PaddleMaxSpeed = 30f;
        readonly List<Ball> _balls = new List<Ball>();
        readonly List<Brick> _bricks = new List<Brick>();
        readonly List<(Transform t, BonusType type)> _bonuses = new List<(Transform, BonusType)>();
        PhysicsMaterial2D _bounce;

        readonly List<Transform> _bolts = new List<Transform>();
        readonly List<Enemy> _enemies = new List<Enemy>();
        SpriteRenderer _paddleVisual, _paddleSide, _paddleShadow;

        /// <summary>Зсув «падаючих» тіней від об'єктів на поле: умовне верхнє світло падає згори-зліва,
        /// тож тінь лежить трохи праворуч і нижче — так блоки, платформа й куля здаються піднятими над полем.</summary>
        static readonly Vector2 ShadowOffset = new Vector2(0.12f, -0.16f);
        SpriteRenderer[] _cannons;
        Light2D _paddleLight;
        readonly List<SpriteRenderer> _bonusMarks = new List<SpriteRenderer>();
        float _shake; // сила трясіння камери, згасає з часом

        int _score, _lives, _remaining, _best, _nextLifeScore;
        float _time, _wideTimer, _slowTimer, _laserTimer, _catchTimer, _laserCooldown;
        float _speedUp = 1f, _enemyTimer, _respawnTimer;

        RectTransform _hud;
        Text _scoreText, _timeText, _hintText, _bestText;
        GameObject _overlay;

        bool PlayTest => _editorLevel != null;

        // ---------- запуск ----------

        public void Begin(App app, LevelData level, bool custom, int defaultIndex, LevelData editorLevel, SaveGame resume)
        {
            App = app;
            _level = level;
            _original = (resume?.original ?? level).Clone();
            _custom = custom;
            _defaultIndex = defaultIndex;
            _editorLevel = editorLevel;
            _lives = resume != null ? resume.lives : level.lives;
            _score = resume != null ? resume.score : 0;
            _time = resume != null ? resume.time : 0f;
            _saveName = resume?.fileName;
            _best = app.Records.Best(level.name);
            _nextLifeScore = (_score / LifeEveryScore + 1) * LifeEveryScore;
            _enemyTimer = UnityEngine.Random.Range(EnemyMinGap, EnemyMaxGap);

            _bounce = new PhysicsMaterial2D("Bounce") { bounciness = 1f, friction = 0f };
            BuildField();
            BuildKeyLight();
            BuildBricks();
            BuildPaddle();
            BuildHud();
            SpawnBallOnPaddle();
            RefreshHud();
            Banner($"{_level.name}\nГОТОВІ?", Palette.Accent);
        }

        void BuildField()
        {
            float cx = (FieldLeft + FieldRight) * 0.5f, cy = (FieldTop + FieldBottom) * 0.5f;
            float h = FieldTop - FieldBottom;
            // фон поля — плитка з ледь помітною піксельною сіткою
            var field = new GameObject("Field").AddComponent<SpriteRenderer>();
            field.transform.SetParent(transform, false);
            field.transform.position = new Vector3(cx, cy, 0);
            field.sprite = Gfx.FieldTile;
            field.drawMode = SpriteDrawMode.Tiled;
            field.size = new Vector2(FieldWidth, h);
            field.color = Palette.Field;
            field.sortingOrder = -10;

            Wall("WallLeft", new Vector2(FieldLeft - 0.5f, cy), new Vector2(1f, h + 2f));
            Wall("WallRight", new Vector2(FieldRight + 0.5f, cy), new Vector2(1f, h + 2f));
            Wall("WallTop", new Vector2(cx, FieldTop + 0.5f), new Vector2(FieldWidth + 2f, 1f));

            // піксельна металева рамка з труб завтовшки 5 пікселів
            const float pipe = 5 * Gfx.P;
            Border(Gfx.PipeV, new Vector2(FieldLeft - pipe / 2, cy - pipe / 2), new Vector2(pipe, h + pipe));
            Border(Gfx.PipeV, new Vector2(FieldRight + pipe / 2, cy - pipe / 2), new Vector2(pipe, h + pipe));
            Border(Gfx.PipeH, new Vector2(cx, FieldTop + pipe / 2), new Vector2(FieldWidth, pipe));
            foreach (float x in new[] { FieldLeft - pipe / 2, FieldRight + pipe / 2 }) // кутові «муфти»
                Border(Gfx.Square, new Vector2(x, FieldTop + pipe / 2), new Vector2(pipe, pipe), Palette.Dim(Palette.Wall, 0.75f));
        }

        /// <summary>
        /// Псевдо-3D «ключове» світло: велике м'яке джерело зліва згори над полем, що враховує карти нормалей.
        /// Завдяки йому верхні й ліві скоси блоків, платформи та кулі світлі, а нижні й праві — темні,
        /// і рельєф читається на всьому полі, навіть далеко від кулі. Тіней не відкидає (вони були б
        /// довжиною через усе поле) — падаючі тіні об'єктів намальовані окремо зі зсувом ShadowOffset.
        /// </summary>
        void BuildKeyLight()
        {
            var go = new GameObject("KeyLight");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(FieldLeft - 4f, FieldTop + 5f, 0f);
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = new Color(0.86f, 0.82f, 0.74f);
            l.intensity = 0.75f;
            l.pointLightInnerRadius = 40f; // рівномірна яскравість по всьому полю
            l.pointLightOuterRadius = 45f;
            l.shadowsEnabled = false;
            EnableNormalMaps(l, 4f);
        }

        void Wall(string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.sharedMaterial = _bounce;
        }

        void Border(Sprite sprite, Vector2 pos, Vector2 size, Color? color = null)
            => Gfx.Sprite2D("Border", transform, sprite, color ?? Palette.Wall, size, -5).transform.position = pos;

        void BuildBricks()
        {
            float bw = FieldWidth / _level.cols;
            float bh = Mathf.Min(0.42f, bw * 0.5f);
            // розмір блоку в «ігрових пікселях», щоб пікселі блоків збігалися за розміром з рештою графіки
            int pw = Mathf.RoundToInt(bw / Gfx.P), ph = Mathf.RoundToInt(bh / Gfx.P);
            foreach (var cell in _level.cells)
            {
                var sprite = Gfx.Brick(pw, ph, cell.type == BrickType.Bonus ? BrickType.Normal : cell.type);
                var sr = Gfx.Sprite2D("Brick", transform, sprite, Color.white, new Vector2(bw, bh), 0);
                sr.transform.position = new Vector3(FieldLeft + (cell.x + 0.5f) * bw,
                    FieldTop - BricksTopOffset - (cell.y + 0.5f) * bh, 0);
                var box = sr.gameObject.AddComponent<BoxCollider2D>();
                box.size = sprite.bounds.size;
                box.sharedMaterial = _bounce;
                var brick = sr.gameObject.AddComponent<Brick>();
                brick.Init(this, cell, sr);
                AddBrickDepth(sr, cell, bw, bh);
                _bricks.Add(brick);
                if (brick.Destructible) _remaining++;

                if (cell.type == BrickType.Bonus)
                {
                    // позначка бонусу — піксельна іскра в центрі блоку (мерехтить, див. UpdateBonusMarks)
                    var mark = Gfx.Sprite2D("BonusMark", sr.transform, Gfx.Sparkle, Color.white, Vector2.one, 1);
                    mark.transform.localScale = new Vector3(1f / sr.transform.localScale.x, 1f / sr.transform.localScale.y, 1f);
                    _bonusMarks.Add(mark);
                }
            }
        }

        /// <summary>
        /// Псевдо-3D для блоку: темна передня грань під ним (блок має товщину), падаюча тінь на поле
        /// та тінь від вогнів кулі й платформи (ShadowCaster2D) — за блоками лягають темні «шлейфи».
        /// </summary>
        void AddBrickDepth(SpriteRenderer brick, CellData cell, float bw, float bh)
        {
            Vector2 c = brick.transform.position;
            var face = Gfx.Sprite2D("Face", transform, Gfx.Square, Palette.Dim(Palette.CellColor(cell), 0.5f),
                new Vector2(bw - 2 * Gfx.P, 5 * Gfx.P), -1);
            face.transform.position = c + new Vector2(0f, -bh * 0.5f - 1.5f * Gfx.P);
            face.transform.SetParent(brick.transform, true); // зникає разом із блоком
            var drop = Gfx.Sprite2D("Drop", transform, Gfx.Square, new Color(0f, 0f, 0f, 0.6f),
                new Vector2(bw - 2 * Gfx.P, bh - Gfx.P), -2);
            drop.transform.position = c + ShadowOffset;
            drop.transform.SetParent(brick.transform, true);

            var caster = brick.gameObject.AddComponent<ShadowCaster2D>();
            caster.castingOption = ShadowCaster2D.ShadowCastingOptions.CastShadow; // сам блок не затемнюється своєю тінню
        }

        /// <summary>Передня грань і тінь платформи підлаштовуються під її поточну ширину.</summary>
        void UpdatePaddleDepth()
        {
            float w = _paddle.Width;
            bool on = _paddleVisual.enabled;
            _paddleSide.enabled = _paddleShadow.enabled = on;
            if (!on) return;
            _paddleSide.size = new Vector2(Mathf.Max(0.1f, w - 4 * Gfx.P), 2 * Gfx.P);
            _paddleSide.transform.localPosition = new Vector3(0f, -PaddleHeight * 0.5f - Gfx.P, 0f);
            _paddleShadow.size = new Vector2(w, PaddleHeight);
            _paddleShadow.transform.localPosition = (Vector3)(ShadowOffset * 1.4f);
        }

        void BuildPaddle()
        {
            var go = new GameObject("Paddle");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3((FieldLeft + FieldRight) * 0.5f, PaddleY, 0);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            go.AddComponent<BoxCollider2D>().sharedMaterial = _bounce;
            // піксельна платформа (9-slice: торці не розтягуються при зміні ширини)
            var visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
            visual.transform.SetParent(go.transform, false);
            visual.sprite = Gfx.Paddle;
            visual.drawMode = SpriteDrawMode.Sliced;
            visual.sortingOrder = 2;
            _paddleVisual = visual;
            _paddleLight = PointLight(go.transform, Palette.Accent, 2.6f, 0.9f, shadows: true);
            // «товщина» платформи: темна передня грань під нею і тінь на полі (див. UpdatePaddleDepth)
            _paddleSide = new GameObject("Side").AddComponent<SpriteRenderer>();
            _paddleSide.transform.SetParent(go.transform, false);
            _paddleSide.sprite = Gfx.Square;
            _paddleSide.drawMode = SpriteDrawMode.Sliced;
            _paddleSide.color = Palette.Dim(Palette.Wall, 0.35f);
            _paddleSide.sortingOrder = 1;
            _paddleShadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            _paddleShadow.transform.SetParent(go.transform, false);
            _paddleShadow.sprite = Gfx.Square;
            _paddleShadow.drawMode = SpriteDrawMode.Sliced;
            _paddleShadow.color = new Color(0f, 0f, 0f, 0.5f);
            _paddleShadow.sortingOrder = -2;
            _paddleLight.transform.localPosition = new Vector3(0, 0.15f, 0);
            // лазерні гармати (з'являються під дією бонусу «Лазер»): 3×5 ігрових пікселів
            _cannons = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                _cannons[i] = Gfx.Sprite2D("Cannon", go.transform, Gfx.Square, LaserColor, new Vector2(3 * Gfx.P, 5 * Gfx.P), 1);
                _cannons[i].enabled = false;
            }
            _cannonScale = _cannons[0].transform.localScale;
            _paddle = go.AddComponent<Paddle>();
            _paddle.Init(PaddleWidth, visual);
            _paddleTarget = _paddleX = go.transform.position.x;
        }

        /// <summary>Точкове 2D-світло (URP Light2D) — підсвічує поле довкола кулі, бонусів, ворогів.</summary>
        /// <param name="shadows">чи відкидають блоки тіні від цього вогню (лише для кулі та платформи — тіні дорогі)</param>
        static Light2D PointLight(Transform parent, Color color, float radius, float intensity, bool shadows = false)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.pointLightInnerRadius = 0f;
            l.pointLightOuterRadius = radius;
            l.falloffIntensity = 0.65f;
            EnableNormalMaps(l, 2f);
            // тіні в Light2D за замовчуванням увімкнені — залишаємо їх лише там, де просили
            l.shadowsEnabled = shadows;
            if (shadows)
            {
                l.shadowIntensity = 0.8f;
                l.shadowSoftness = 0.25f;
            }
            return l;
        }

        // Light2D не має публічних сеттерів для режиму карт нормалей (лише поле в інспекторі),
        // тому вмикаємо його через відображення (reflection) — один раз знаходимо поля.
        static readonly System.Reflection.FieldInfo NormalQualityField =
            typeof(Light2D).GetField("m_NormalMapQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        static readonly System.Reflection.FieldInfo NormalDistanceField =
            typeof(Light2D).GetField("m_NormalMapDistance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        /// <summary>
        /// Псевдо-3D: вогонь враховує карти нормалей спрайтів, тож грані, повернуті до нього, світлішають.
        /// <paramref name="height"/> — «висота» вогню над площиною поля: що нижче, то контрастніший рельєф.
        /// </summary>
        static void EnableNormalMaps(Light2D l, float height)
        {
            NormalQualityField?.SetValue(l, Light2D.NormalMapQuality.Accurate);
            NormalDistanceField?.SetValue(l, height);
        }

        Ball CreateBall(Vector2 position)
        {
            var sr = Gfx.Sprite2D("Ball", transform, Gfx.Ball, Palette.Text, Vector2.one * Ball.Radius * 2f, 3);
            sr.transform.position = position;
            // куля — головне джерело світла: у темряві блоки видно насамперед довкола неї
            PointLight(sr.transform, new Color(1f, 0.9f, 0.72f), 4f, 1.7f, shadows: true);
            // тінь кулі на полі — куля ніби летить трохи над поверхнею (світло падає згори-зліва)
            var shadow = Gfx.Sprite2D("BallShadow", sr.transform, Gfx.Circle, new Color(0f, 0f, 0f, 0.55f), Vector2.one * Ball.Radius * 2.2f, 1);
            shadow.transform.position = position + ShadowOffset * 1.6f;
            // слід за кулею — сучасний ефект поверх піксельної графіки
            var trail = sr.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = sr.sharedMaterial;
            trail.time = 0.12f;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = Ball.Radius * 1.6f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = NormalTrail;
            trail.sortingOrder = 2;
            trail.emitting = false;
            var body = sr.gameObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var circle = sr.gameObject.AddComponent<CircleCollider2D>();
            circle.radius = Ball.Radius / sr.transform.localScale.x; // у локальних одиницях спрайта
            circle.sharedMaterial = _bounce;
            var ball = sr.gameObject.AddComponent<Ball>();
            ball.Init(this);
            foreach (var other in _balls)
                Physics2D.IgnoreCollision(circle, other.GetComponent<Collider2D>());
            _balls.Add(ball);
            return ball;
        }

        Vector2 BallRestPosition => new Vector2(_paddle.transform.position.x, PaddleY + PaddleHeight * 0.5f + Ball.Radius + 0.02f);

        void SpawnBallOnPaddle()
        {
            var ball = CreateBall(BallRestPosition);
            ball.Hold(BallRestPosition);
            if (_hintText != null) _hintText.text = FireKey + " — запуск кулі";
        }

        // ---------- HUD ----------

        // Інтерфейс розмічено в пікселях макета 1920×1080 від центру екрана; 1 світова одиниця = 100 пікселів,
        // тому елементи HUD «прив'язані» до країв поля за будь-якого співвідношення сторін екрана.
        const float UnitPx = 100f;
        const int MaxHearts = 9;
        static readonly BonusType[] TimedBonuses = { BonusType.ExpandPaddle, BonusType.SlowBall, BonusType.Laser, BonusType.Catch };

        readonly Image[] _hearts = new Image[MaxHearts];
        readonly float[] _heartPop = new float[MaxHearts], _heartBreak = new float[MaxHearts];
        int _heartsShown, _heartsFlying;

        readonly RectTransform[] _bonusRows = new RectTransform[TimedBonuses.Length];
        readonly CanvasGroup[] _bonusRowGroup = new CanvasGroup[TimedBonuses.Length];
        readonly Text[] _bonusRowTimer = new Text[TimedBonuses.Length];
        readonly RectTransform[] _bonusRowFill = new RectTransform[TimedBonuses.Length];
        readonly float[] _bonusRowAge = new float[TimedBonuses.Length];
        const float BonusBarWidth = 132f, WarnTime = 2.5f;

        void BuildHud()
        {
            _hud = App.NewScreen("Hud");
            float left = FieldLeft * UnitPx, right = FieldRight * UnitPx;
            float barY = (FieldTop + 0.22f) * UnitPx + 6f; // над рамкою поля

            // ---- верхній рядок: рівень, рахунок, рекорд, час, життя, пауза ----
            var bar = UIKit.Node("TopBar", _hud);
            bar.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0, barY), new Vector2(right - left, 60));

            string levelName = _level.name.Length > 15 ? _level.name.Substring(0, 14) + "…" : _level.name;
            BarStat(bar, PlayTest ? "PLAY TEST" : "РІВЕНЬ", 0, 380, PlayTest ? Palette.AccentWarm : Palette.TextDim).text = levelName;
            _scoreText = BarStat(bar, "РАХУНОК", 400, 200, Palette.TextDim);
            _bestText = BarStat(bar, "РЕКОРД", 620, 200, Palette.TextDim);
            _bestText.text = _best > 0 ? _best.ToString("D6") : "------";
            _bestText.color = Palette.AccentWarm;
            _timeText = BarStat(bar, "ЧАС", 840, 130, Palette.TextDim);

            // життя — рядок піксельних сердечок
            var cap = UIKit.Label(bar, "ЖИТТЯ", 25, Palette.TextDim, TextAnchor.UpperLeft);
            cap.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(990, 0), new Vector2(200, 20));
            for (int i = 0; i < MaxHearts; i++)
            {
                var h = UIKit.Panel(bar, Color.white, "Heart", false);
                h.sprite = Gfx.Heart;
                h.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(990 + 13.5f + i * 30, -44), new Vector2(27, 24));
                h.enabled = false;
                _hearts[i] = h;
            }

            var pause = UIKit.Button(bar, "II", TogglePause, 25);
            ((RectTransform)pause.transform).Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(52, 52));

            // ---- ліворуч від поля: активні тимчасові бонуси з таймером ----
            for (int i = 0; i < TimedBonuses.Length; i++) BonusRow(i, left - 28f);

            // ---- підказка під полем ----
            _hintText = UIKit.Label(_hud, "", 25, Palette.TextDim, TextAnchor.MiddleCenter);
            _hintText.rectTransform.Center(new Vector2(0, FieldBottom * UnitPx - 14f), new Vector2(right - left, 26));
            _hintText.horizontalOverflow = HorizontalWrapMode.Overflow;

            _heartsShown = 0;
        }

        /// <summary>Аркадний показник: дрібний підпис зверху, значення під ним.</summary>
        static Text BarStat(RectTransform bar, string caption, float x, float width, Color captionColor)
        {
            var c = UIKit.Label(bar, caption, 25, captionColor, TextAnchor.UpperLeft);
            c.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, 0), new Vector2(width, 20));
            var v = UIKit.Label(bar, "", 38, Palette.Text, TextAnchor.LowerLeft);
            v.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(x, 0), new Vector2(width, 30));
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
            return v;
        }

        void BonusRow(int i, float rightEdge)
        {
            var type = TimedBonuses[i];
            var color = Palette.BonusColor(type);
            var row = UIKit.Node("Active" + type, _hud);
            row.Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 1f), new Vector2(rightEdge, 0), new Vector2(200, 52));
            _bonusRows[i] = row;
            _bonusRowGroup[i] = row.gameObject.AddComponent<CanvasGroup>();
            _bonusRowGroup[i].blocksRaycasts = false;

            var badge = UIKit.Panel(row, color, "Badge", false);
            badge.sprite = Gfx.Badge;
            badge.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(45, 45)); // 15 пікселів × 3
            var icon = UIKit.Panel(badge.transform, Palette.Background, "Icon", false);
            icon.sprite = Gfx.BonusIcon(type);
            icon.rectTransform.Stretch(9, 9, 9, 9); // піктограма 9 пікселів × 3

            _bonusRowTimer[i] = UIKit.Label(row, "", 38, color, TextAnchor.UpperLeft);
            _bonusRowTimer[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -2), new Vector2(BonusBarWidth, 28));
            // смужка часу, що лишився: темна підкладка + заливка кольором бонусу
            var back = UIKit.Panel(row, Palette.PanelLight, "BarBack", false);
            back.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 6), new Vector2(BonusBarWidth, 8));
            var fill = UIKit.Panel(back.transform, color, "Fill", false);
            fill.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(BonusBarWidth, 8));
            _bonusRowFill[i] = fill.rectTransform;
            row.gameObject.SetActive(false);
        }

        float TimerOf(BonusType t)
        {
            switch (t)
            {
                case BonusType.ExpandPaddle: return _wideTimer;
                case BonusType.SlowBall: return _slowTimer;
                case BonusType.Laser: return _laserTimer;
                case BonusType.Catch: return _catchTimer;
                default: return 0f;
            }
        }

        static float DurationOf(BonusType t) => t == BonusType.Laser ? LaserDuration : BonusDuration;

        void RefreshHud()
        {
            _scoreText.text = _score.ToString("D6");
            int s = Mathf.FloorToInt(_time);
            _timeText.text = $"{s / 60:00}:{s % 60:00}";
            RefreshHearts();

            // активні бонуси шикуються в колонку зверху вниз; новий «вистрибує», а перед завершенням блимає
            float dt = Time.deltaTime, y = FieldTop * UnitPx - 10f;
            for (int i = 0; i < TimedBonuses.Length; i++)
            {
                var type = TimedBonuses[i];
                float timer = TimerOf(type);
                bool active = timer > 0f;
                if (_bonusRows[i].gameObject.activeSelf != active) _bonusRows[i].gameObject.SetActive(active);
                if (!active) continue;
                _bonusRowAge[i] += dt;
                _bonusRows[i].anchoredPosition = new Vector2(_bonusRows[i].anchoredPosition.x, y);
                y -= 64f;
                float pop = EaseOutBack(Mathf.Clamp01(_bonusRowAge[i] / 0.3f));
                _bonusRows[i].localScale = new Vector3(pop, pop, 1f);
                _bonusRowTimer[i].text = Mathf.CeilToInt(timer).ToString();
                // ширина заливки кратна 4 пікселям — смужка «зменшується» піксельними кроками
                _bonusRowFill[i].sizeDelta = new Vector2(Mathf.Round(BonusBarWidth * timer / DurationOf(type) / 4f) * 4f, 8);
                _bonusRowGroup[i].alpha = timer < WarnTime && Blink(8f) ? 0.3f : 1f;
            }
        }

        /// <summary>Сердечка життів: нове «вистрибує», втрачене блимає й зникає.</summary>
        void RefreshHearts()
        {
            float dt = Time.deltaTime;
            int target = Mathf.Clamp(_lives - _heartsFlying, 0, MaxHearts);
            while (_heartsShown < target) { _heartPop[_heartsShown] = 0.001f; _heartBreak[_heartsShown] = 0f; _heartsShown++; }
            while (_heartsShown > target) { _heartsShown--; _heartBreak[_heartsShown] = 0.001f; _heartPop[_heartsShown] = 0f; }
            for (int i = 0; i < MaxHearts; i++)
            {
                var h = _hearts[i];
                if (_heartBreak[i] > 0f)
                {
                    _heartBreak[i] += dt;
                    h.enabled = _heartBreak[i] < 0.6f && Mathf.Repeat(_heartBreak[i] * 10f, 1f) < 0.5f;
                    h.color = Palette.Text;
                    h.rectTransform.localScale = Vector3.one;
                    if (_heartBreak[i] >= 0.6f) _heartBreak[i] = 0f;
                    continue;
                }
                float scale = 1f;
                if (_heartPop[i] > 0f)
                {
                    _heartPop[i] += dt;
                    scale = EaseOutBack(Mathf.Clamp01(_heartPop[i] / 0.35f));
                    if (_heartPop[i] >= 0.35f) _heartPop[i] = 0f;
                }
                h.enabled = i < _heartsShown;
                h.color = Color.white;
                h.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            t -= 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }

        static bool Blink(float hz) => Mathf.Repeat(Time.time * hz, 1f) < 0.5f;

        // ---------- ігровий цикл ----------

        void Update()
        {
            if (_paddle == null) return; // поле не побудовано — не засмічуємо консоль помилками щокадру
            UpdateCursor();
            if (_ended)
            {
                // після завершення догравають лише ефекти (вибух платформи, уламки, написи, останнє сердечко)
                RefreshHearts(); UpdateParticles();
                UpdatePopups();
                UpdateWaves();
                return;
            }
            var kb = Keyboard.current;
            // Фронт натискання визначаємо самі: порівнюємо стан клавіші з попереднім кадром.
            bool escNow = kb != null && kb.escapeKey.isPressed;
            bool spaceNow = kb != null && kb.spaceKey.isPressed;
            bool mouseNow = Mouse.current != null && Mouse.current.leftButton.isPressed;
            bool escDown = escNow && !_escHeld, spaceDown = spaceNow && !_spaceHeld, mouseDown = mouseNow && !_mouseHeld;
            _escHeld = escNow; _spaceHeld = spaceNow; _mouseHeld = mouseNow;
            if (escDown && !App.Dialogs.AnyOpen) TogglePause();
            if (_paused || App.Dialogs.AnyOpen) return;

            ReadPaddleInput(kb);
            float dt = Time.deltaTime;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            // керування строго за вибраним у налаштуваннях пристроєм:
            // «Миша» — рух мишею, запуск/постріл клацанням (пробіл теж); «Клавіатура» — лише клавіші
            bool useMouse = UseMouse;
            bool fireDown = spaceDown || (useMouse && mouseDown && !overUi);
            bool fireHeld = spaceNow || (useMouse && mouseNow && !overUi);

            if (_respawnTimer > 0f)
            {
                // пауза після втрати життя: платформа «вибухнула» й ось-ось з'явиться знову
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    _paddleVisual.enabled = true;
                    SpawnBallOnPaddle();
                    Banner("ГОТОВІ?", Palette.Accent);
                }
            }
            else
            {
                bool anyLaunched = false;
                foreach (var b in _balls) if (b.Launched) { anyLaunched = true; break; }
                if (!anyLaunched)
                {
                    foreach (var b in _balls) b.Hold(BallRestPosition);
                    if (fireDown && _balls.Count > 0)
                    {
                        float tilt = UnityEngine.Random.Range(-0.35f, 0.35f);
                        foreach (var b in _balls) b.Launch(new Vector2(tilt, 1f));
                        App.Audio.Play(Sfx.Launch);
                    }
                }
                else
                {
                    _time += dt;
                    bool released = UpdateStuckBalls(fireDown);
                    if (!released && fireHeld) TryFireLaser();
                    UpdateEnemySpawn(dt);
                }
                UpdateHint(anyLaunched);
            }

            UpdateTimers();
            UpdateBonuses();
            UpdateBolts();
            UpdateEnemies();
            UpdateParticles();
            UpdatePopups();
            UpdateWaves();
            UpdateFlyingHearts();
            if (!_ended && _respawnTimer <= 0f) CheckLostBalls();
            if (!_ended) RefreshHud();
        }

        bool UseMouse => App.Config.input == ControlDevice.Mouse;
        string FireKey => UseMouse ? "Клацання миші" : "Пробіл";

        void UpdateHint(bool anyLaunched)
        {
            string hint;
            if (!anyLaunched) hint = FireKey + " — запуск кулі";
            else if (AnyStuck) hint = FireKey + " — відпустити кулю";
            else if (_laserTimer > 0f) hint = FireKey + " (можна утримувати) — постріл";
            else hint = "";
            if (_hintText.text != hint) _hintText.text = hint;
        }

        void ReadPaddleInput(Keyboard kb)
        {
            var cfg = App.Config;
            float dt = Time.deltaTime, sens = cfg.mouseSensitivity;
            float dx = 0f;
            float dir = 0f;
            bool boost = false;
            if (kb != null && !UseMouse)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) dir -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) dir += 1f;
                boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            if (dir == 0f) _keyVel = 0f;
            else
            {
                // зміна напрямку — розгін починається заново
                if (Mathf.Sign(_keyVel) != dir || _keyVel == 0f) _keyVel = dir * KeyStartSpeed * sens;
                float top = Mathf.Min((boost ? KeyBoostSpeed : KeyMaxSpeed) * sens, PaddleMaxSpeed);
                _keyVel = Mathf.MoveTowards(_keyVel, dir * top, KeyAccel * sens * dt);
                dx += _keyVel * dt;
            }
            if (UseMouse && Mouse.current != null)
                dx += Mouse.current.delta.ReadValue().x * 0.012f * cfg.mouseSensitivity;

            float half = _paddle.Width * 0.5f;
            _paddleTarget = Mathf.Clamp(_paddleTarget + dx, FieldLeft + half, FieldRight - half);
            _paddleX = Mathf.MoveTowards(_paddleX, _paddleTarget, PaddleMaxSpeed * dt);
        }

        void FixedUpdate()
        {
            if (_paddle != null && !_ended)
                _paddle.Body.MovePosition(new Vector2(BlockedByBalls(_paddleX), PaddleY));
        }

        /// <summary>
        /// Платформа кінематична («нескінченно важка») і могла б затиснути кулю між собою та бортом,
        /// виштовхнувши її крізь стіну. Тому біля борту платформа впирається в кулю, а не тисне на неї.
        /// </summary>
        float BlockedByBalls(float x)
        {
            float half = _paddle.Width * 0.5f, cur = _paddle.Body.position.x;
            const float nearWall = Ball.Radius * 3f + 0.1f;
            foreach (var b in _balls)
            {
                if (b == null || !b.Launched || b.Stuck) continue;
                Vector2 p = b.Body.position;
                // куля на рівні платформи (включно з її верхніми кутами)
                if (p.y > PaddleY + PaddleHeight * 0.5f + Ball.Radius + 0.05f || p.y < PaddleY - PaddleHeight * 0.5f - Ball.Radius) continue;
                // лише куля збоку від платформи; платформу не штовхаємо назад, лише не пускаємо далі
                if (p.x < cur - half && p.x < FieldLeft + nearWall) x = Mathf.Max(x, Mathf.Min(cur, p.x + Ball.Radius + half));
                else if (p.x > cur + half && p.x > FieldRight - nearWall) x = Mathf.Min(x, Mathf.Max(cur, p.x - Ball.Radius - half));
            }
            if (x != _paddleX) _paddleX = _paddleTarget = x; // платформа не «проскакує» кулю, коли та відлетить
            return x;
        }

        void UpdateTimers()
        {
            float dt = Time.deltaTime;
            if (_wideTimer > 0f)
            {
                _wideTimer -= dt;
                if (_wideTimer <= 0f) TweenWidth(PaddleWidth);
            }
            if (_slowTimer > 0f) _slowTimer -= dt;
            if (_laserTimer > 0f) _laserTimer -= dt;
            if (_catchTimer > 0f) _catchTimer -= dt;
            if (_laserCooldown > 0f) _laserCooldown -= dt;
            UpdateWidthTween(dt);

            // Вигляд платформи залежить від бонусу: липка — у слизу, лазерна — з розпеченими торцями,
            // широка — із зеленою смугою. Коли бонус ось-ось закінчиться, «шкірка» блимає.
            int skin = 0;
            if (Showing(_catchTimer)) skin = 3;
            else if (Showing(_laserTimer)) skin = 2;
            else if (Showing(_wideTimer)) skin = 1;
            var skinSprite = Gfx.PaddleSkin(skin);
            if (_paddleVisual.sprite != skinSprite) _paddleVisual.sprite = skinSprite;
            _paddleLight.color = skin == 0 ? Palette.Accent : Palette.BonusColor(SkinBonus[skin]);
            _paddleLight.enabled = _paddleVisual.enabled;
            UpdatePaddleDepth();

            // лазерні гармати «висуваються» з торців платформи, доки діє бонус, і ховаються після нього
            bool laser = _laserTimer > 0f && _paddleVisual.enabled;
            _cannonOut = Mathf.MoveTowards(_cannonOut, laser ? 1f : 0f, dt / 0.25f);
            float hx = _paddle.Width * 0.5f - 0.16f;
            for (int i = 0; i < _cannons.Length; i++)
            {
                _cannons[i].enabled = _cannonOut > 0f && _paddleVisual.enabled;
                float k = Mathf.Round(_cannonOut * 5f) / 5f; // висувається по одному ігровому пікселю
                _cannons[i].transform.localScale = new Vector3(_cannonScale.x, _cannonScale.y * k, 1f);
                _cannons[i].transform.localPosition = new Vector3(i == 0 ? -hx : hx, 0.14f + 2.5f * Gfx.P * k, 0f);
            }

            // липка платформа: з неї повільно стікають краплі слизу
            if (_catchTimer > 0f && _paddleVisual.enabled)
            {
                _dripTimer -= dt;
                if (_dripTimer <= 0f)
                {
                    _dripTimer = UnityEngine.Random.Range(0.12f, 0.3f);
                    float half = _paddle.Width * 0.5f - 0.1f;
                    Drip(new Vector2(_paddle.transform.position.x + UnityEngine.Random.Range(-half, half), PaddleY - PaddleHeight * 0.5f));
                }
            }

            // повільна куля стає крижано-синьою (зі слідом і світлом того ж кольору)
            bool slow = Showing(_slowTimer);
            foreach (var b in _balls)
            {
                var sr = b.GetComponent<SpriteRenderer>();
                var light = b.GetComponentInChildren<Light2D>();
                var trail = b.GetComponent<TrailRenderer>();
                sr.color = slow ? Palette.BonusColor(BonusType.SlowBall) : Palette.Text;
                light.color = slow ? Palette.BonusColor(BonusType.SlowBall) : new Color(1f, 0.9f, 0.72f);
                trail.colorGradient = slow ? SlowTrail : NormalTrail;
                // слід лише за кулею, що летить (інакше при телепорті на платформу лишається «смуга»)
                bool emit = b.Launched && !b.Stuck;
                if (trail.emitting && !emit) trail.Clear();
                trail.emitting = emit;
            }

            // іскри на блоках із бонусом мерехтять «піксельно» — увімк./вимк. з різною фазою
            for (int i = _bonusMarks.Count - 1; i >= 0; i--)
            {
                if (_bonusMarks[i] == null) { _bonusMarks.RemoveAt(i); continue; }
                _bonusMarks[i].enabled = Mathf.Repeat(Time.time * 1.5f + i * 0.37f, 1f) < 0.8f;
            }
        }

        // ---------- вигляд бонусів ----------

        static readonly BonusType[] SkinBonus = { BonusType.MultiBall, BonusType.ExpandPaddle, BonusType.Laser, BonusType.Catch };
        float _cannonOut, _dripTimer;
        Vector3 _cannonScale;
        float _widthFrom, _widthTo = PaddleWidth, _widthT = 1f;

        /// <summary>Бонус діє і зараз його видно (в останні секунди вигляд блимає — попередження).</summary>
        static bool Showing(float timer) => timer > 0f && !(timer < WarnTime && Blink(6f));

        static Gradient _normalTrail, _slowTrail;
        static Gradient NormalTrail => _normalTrail ?? (_normalTrail = TrailGradient(Palette.Accent, Palette.AccentWarm));
        static Gradient SlowTrail => _slowTrail ?? (_slowTrail = TrailGradient(Palette.BonusColor(BonusType.SlowBall), Palette.Text));

        static Gradient TrailGradient(Color head, Color tail)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>Плавна зміна ширини платформи з невеликим «перестрибуванням» (пружинний ефект).</summary>
        void TweenWidth(float width)
        {
            _widthFrom = _paddle.Width;
            _widthTo = width;
            _widthT = 0f;
        }

        void UpdateWidthTween(float dt)
        {
            if (_widthT >= 1f) return;
            _widthT = Mathf.Min(1f, _widthT + dt / 0.35f);
            _paddle.SetWidth(Mathf.LerpUnclamped(_widthFrom, _widthTo, EaseOutBack(_widthT)));
            float half = _paddle.Width * 0.5f;
            _paddleTarget = Mathf.Clamp(_paddleTarget, FieldLeft + half, FieldRight - half);
            _paddleX = Mathf.Clamp(_paddleX, FieldLeft + half, FieldRight - half);
        }

        /// <summary>Крапля слизу, що стікає з липкої платформи.</summary>
        void Drip(Vector2 at)
        {
            var c = Palette.BonusColor(BonusType.Catch);
            var sr = Gfx.Sprite2D("Drip", transform, Gfx.Square, c, new Vector2(Gfx.P, 2 * Gfx.P), 1);
            sr.transform.position = at;
            _particles.Add(new Particle { t = sr.transform, sr = sr, color = c, v = Vector2.down * 0.2f, life = 0.45f });
        }

        class Wave
        {
            public SpriteRenderer sr;
            public Color color;
            public float age, life;
            public int r0, r1;
        }

        readonly List<Wave> _waves = new List<Wave>();

        /// <summary>Піксельна хвиля-кільце, що розходиться від точки (підібраний бонус, поява кулі).</summary>
        void RingWave(Vector2 at, Color color, int r0, int r1, float life, float delay = 0f)
        {
            var go = new GameObject("Wave");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;
            sr.enabled = false;
            _waves.Add(new Wave { sr = sr, color = color, life = life, age = -delay, r0 = r0, r1 = r1 });
        }

        void UpdateWaves()
        {
            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                var w = _waves[i];
                w.age += Time.deltaTime;
                if (w.sr == null || w.age >= w.life)
                {
                    if (w.sr != null) Destroy(w.sr.gameObject);
                    _waves.RemoveAt(i);
                    continue;
                }
                if (w.age < 0f) continue;
                float t = w.age / w.life;
                float k = 1f - (1f - t) * (1f - t);
                w.sr.enabled = true;
                w.sr.sprite = Gfx.Ring(Mathf.RoundToInt(Mathf.Lerp(w.r0, w.r1, k)));
                // прозорість змінюється «сходинками», як у старих іграх
                w.sr.color = new Color(w.color.r, w.color.g, w.color.b, Mathf.Ceil((1f - t) * 4f) / 4f);
            }
        }

        // ---------- сердечко, що летить у лічильник життів ----------

        class FlyingHeart
        {
            public RectTransform rt;
            public Vector2 from;
            public int slot;
            public float t;
        }

        readonly List<FlyingHeart> _flying = new List<FlyingHeart>();

        void FlyHeart(Vector3 worldFrom)
        {
            int slot = Mathf.Clamp(_lives - 1, 0, MaxHearts - 1);
            var img = UIKit.Panel(_hud, Color.white, "FlyingHeart", false);
            img.sprite = Gfx.Heart;
            Vector2 from = new Vector2(worldFrom.x, worldFrom.y) * UnitPx;
            img.rectTransform.Center(from, new Vector2(54, 48)); // удвічі більше за сердечко в рядку
            _heartsFlying++;
            _flying.Add(new FlyingHeart { rt = img.rectTransform, from = from, slot = slot });
        }

        void UpdateFlyingHearts()
        {
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                var f = _flying[i];
                f.t += Time.deltaTime / 0.7f;
                Vector2 to = _hud.InverseTransformPoint(_hearts[f.slot].rectTransform.position);
                if (f.rt == null || f.t >= 1f)
                {
                    if (f.rt != null) Destroy(f.rt.gameObject);
                    _flying.RemoveAt(i);
                    _heartsFlying = Mathf.Max(0, _heartsFlying - 1);
                    continue;
                }
                float k = f.t * f.t * (3f - 2f * f.t);
                Vector2 p = Vector2.Lerp(f.from, to, k) + Vector2.up * Mathf.Sin(f.t * Mathf.PI) * 140f; // дуга
                f.rt.anchoredPosition = new Vector2(Mathf.Round(p.x / 2f) * 2f, Mathf.Round(p.y / 2f) * 2f);
                float s = Mathf.Lerp(2f, 1f, k);
                f.rt.sizeDelta = new Vector2(27, 24) * s;
            }
        }

        // трясіння камери: коротке, згасає експоненційно; на інтерфейс не впливає
        void AddShake(float amount) => _shake = Mathf.Max(_shake, amount);

        void LateUpdate()
        {
            var cam = App != null ? App.Cam : null;
            if (cam == null) return;
            _shake *= Mathf.Exp(-14f * Time.unscaledDeltaTime);
            if (_shake < 0.003f || _paused) _shake = 0f;
            Vector2 o = UnityEngine.Random.insideUnitCircle * _shake;
            cam.transform.position = new Vector3(o.x, o.y, -10f);
            UpdateDarkness();
        }

        // ---------- темрява на полі ----------
        // Під час гри загальне світло приглушене: поле освітлюють переважно куля, платформа, бонуси й вороги.
        // Мінімальний рівень підібрано так, щоб блоки було трохи видно навіть далеко від кулі.
        const float DarkLight = 0.18f; // плаский загальний світ; об'єм дає «ключове» світло (BuildKeyLight)
        float _flickerTimer = 4f, _flicker;

        void UpdateDarkness()
        {
            if (App == null || App.GlobalLight == null) return;
            float k = 1f;
            if (!_paused && !_ended)
            {
                // зрідка світло «блимає», як стара лампа
                _flickerTimer -= Time.deltaTime;
                if (_flickerTimer <= 0f)
                {
                    _flicker = UnityEngine.Random.Range(0.12f, 0.3f);
                    _flickerTimer = UnityEngine.Random.Range(6f, 14f);
                }
                if (_flicker > 0f)
                {
                    _flicker -= Time.deltaTime;
                    k = Mathf.Repeat(_flicker, 0.08f) < 0.04f ? 0.55f : 1f;
                }
            }
            App.GlobalLight.intensity = DarkLight * k;
        }

        /// <summary>
        /// Під час гри мишею курсор захоплюється й ховається: платформою керує зміщення миші, а вільний
        /// курсор на кількох моніторах «тікав» би на інший екран, і клік там знімав би фокус із гри.
        /// На паузі, у діалогах і після завершення рівня курсор знову вільний — щоб натискати кнопки.
        /// </summary>
        void UpdateCursor()
        {
            bool capture = !_ended && !_paused && !App.Dialogs.AnyOpen && Application.isFocused
                           && App.Config.input == ControlDevice.Mouse;
            var mode = capture ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible == capture) Cursor.visible = !capture;
        }

        void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (App != null && App.Cam != null) App.Cam.transform.position = new Vector3(0, 0, -10f);
            if (App != null && App.GlobalLight != null) App.GlobalLight.intensity = App.MenuLight;
        }

        void UpdateBonuses()
        {
            for (int i = _bonuses.Count - 1; i >= 0; i--)
            {
                var (t, type) = _bonuses[i];
                t.position += Vector3.down * BonusFallSpeed * Time.deltaTime;
                // пульсує лише м'яке світіння — масштабування спотворило б пікселі капсули
                var glow = t.GetChild(0).GetComponent<SpriteRenderer>();
                var gc = glow.color;
                gc.a = 0.35f + 0.2f * Mathf.Sin(Time.time * 7f);
                glow.color = gc;
                Vector3 p = t.position, pp = _paddle.transform.position;
                bool caught = _paddleVisual.enabled
                    && Mathf.Abs(p.x - pp.x) < _paddle.Width * 0.5f + 0.25f && Mathf.Abs(p.y - pp.y) < 0.3f;
                if (caught) ApplyBonus(type);
                if (caught || p.y < FieldBottom - 0.5f)
                {
                    Destroy(t.gameObject);
                    _bonuses.RemoveAt(i);
                }
            }
        }

        void ApplyBonus(BonusType type)
        {
            App.Audio.Play(Sfx.Bonus);
            var color = Palette.BonusColor(type);
            Vector2 at = _paddle.transform.position;
            // життів уже максимум — бонус «Додаткове життя» замість життя дає очки
            bool livesFull = type == BonusType.ExtraLife && _lives >= MaxLives;
            string hint = livesFull ? $"максимум життів: +{FullLivesScore} очок" : Palette.BonusHint(type);
            // назва бонусу і коротка підказка, що він робить; попередній такий напис одразу зникає, щоб не накладались
            foreach (var old in _bonusCaption) if (old != null) old.age = old.life;
            _bonusCaption[0] = FloatingText(Palette.BonusName(type), color, (Vector3)at + Vector3.up * 1.15f, 32, 1.6f, 0.7f);
            _bonusCaption[1] = FloatingText(hint, Palette.Text, (Vector3)at + Vector3.up * 0.72f, 16, 1.6f, 0.7f);
            // спільний ефект підбору: хвиля кольору бонусу та іскри від платформи
            RingWave(at, color, 4, 30, 0.45f);
            Burst(at, color, 14, 3.5f);
            switch (type)
            {
                case BonusType.ExpandPaddle:
                    _wideTimer = BonusDuration;
                    TweenWidth(PaddleWide); // платформа «пружно» розтягується
                    break;
                case BonusType.SlowBall:
                    _slowTimer = BonusDuration;
                    _speedUp = 1f; // як у класичній грі, сповільнення скидає й накопичене прискорення
                    // від кожної кулі розходяться дві «крижані» хвилі — ніби час сповільнюється
                    foreach (var b in _balls)
                    {
                        RingWave(b.transform.position, color, 2, 22, 0.6f);
                        RingWave(b.transform.position, color, 2, 22, 0.6f, 0.2f);
                    }
                    break;
                case BonusType.ExtraLife:
                    if (livesFull)
                    {
                        AddScore(FullLivesScore);
                        break;
                    }
                    _lives++;
                    FlyHeart(at); // сердечко летить у лічильник життів
                    break;
                case BonusType.MultiBall:
                    Ball source = null;
                    foreach (var b in _balls) if (b.Launched && !b.Stuck) { source = b; break; }
                    if (source == null) foreach (var b in _balls) if (b.Launched) { source = b; break; }
                    if (source == null) break;
                    Vector2 v = source.Stuck ? Vector2.up : source.Body.linearVelocity.normalized;
                    // спалах у точці, де куля «розділяється» на три
                    RingWave(source.transform.position, color, 2, 16, 0.35f);
                    Burst(source.transform.position, color, 10, 3f);
                    foreach (float angle in new[] { 25f, -25f })
                    {
                        var extra = CreateBall(source.transform.position);
                        extra.Launch(Quaternion.Euler(0, 0, angle) * v);
                    }
                    break;
                case BonusType.Laser:
                    _laserTimer = LaserDuration;
                    break;
                case BonusType.Catch:
                    _catchTimer = BonusDuration;
                    for (int i = 0; i < 6; i++) Drip(at + new Vector2(UnityEngine.Random.Range(-0.8f, 0.8f), -0.1f));
                    break;
            }
            int row = Array.IndexOf(TimedBonuses, type);
            if (row >= 0) _bonusRowAge[row] = 0f; // рядок у колонці бонусів «вистрибне» знову
            AddScore(BonusScore);
        }

        /// <summary>Нарахування очок; кожні <see cref="LifeEveryScore"/> очок гравець отримує додаткове життя
        /// (якщо життів уже <see cref="MaxLives"/>, рубіж просто пропускається — очки вже нараховано).</summary>
        void AddScore(int points)
        {
            _score += points;
            while (_score >= _nextLifeScore)
            {
                int reached = _nextLifeScore;
                _nextLifeScore += LifeEveryScore;
                if (_lives >= MaxLives) continue;
                _lives++;
                App.Audio.Play(Sfx.LifeUp);
                Popup($"+1 життя за {reached} очок", Palette.Good, _paddle.transform.position + Vector3.up * 1.5f);
            }
        }

        /// <summary>Кожен удар кулі по блоку трохи пришвидшує гру (до <see cref="MaxSpeedUp"/>).</summary>
        public void OnBallHitBrick() => _speedUp = Mathf.Min(MaxSpeedUp, _speedUp + SpeedUpPerHit);

        public bool CatchActive => _catchTimer > 0f;

        void CheckLostBalls()
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                Vector2 p = _balls[i].transform.position;
                // втрачена — впала нижче поля або (про всяк випадок) опинилася далеко за бортом
                bool gone = p.y < FieldBottom - 0.4f || p.x < FieldLeft - 1f || p.x > FieldRight + 1f || p.y > FieldTop + 1f;
                if (!gone) continue;
                Destroy(_balls[i].gameObject);
                _balls.RemoveAt(i);
            }
            if (_balls.Count > 0) return;
            LoseLife();
        }

        /// <summary>Втрата життя: платформа вибухає, тимчасові бонуси й прискорення скидаються.</summary>
        void LoseLife()
        {
            _lives--;
            Vector2 at = _paddle.transform.position;
            App.Audio.Play(Sfx.Explode);
            Burst(at, Palette.Accent, 28, 5.5f);
            Burst(at, Palette.Text, 10, 4f);
            _paddleVisual.enabled = false;
            _paddleLight.enabled = false;
            AddShake(0.35f);
            foreach (var c in _cannons) c.enabled = false;
            _wideTimer = _slowTimer = _laserTimer = _catchTimer = 0f;
            _paddle.SetWidth(PaddleWidth);
            _widthTo = PaddleWidth;
            _widthT = 1f;
            _cannonOut = 0f;
            _speedUp = 1f;
            foreach (var bolt in _bolts) if (bolt != null) Destroy(bolt.gameObject);
            _bolts.Clear();

            if (_lives <= 0) { Finish(false); return; }
            App.Audio.Play(Sfx.LifeLost);
            _respawnTimer = RespawnDelay;
        }

        public void OnBrickDestroyed(Brick brick)
        {
            // очки, як у класичній грі, залежать від кольору; міцний блок — від кількості ударів
            int points = brick.Cell.type == BrickType.Strong ? 50 * (brick.MaxHp + 1) : 50 + 10 * brick.Cell.color;
            AddScore(points);
            Burst(brick.transform.position, Palette.CellColor(brick.Cell), 8, 3f);
            AddShake(0.04f);
            if (brick.Cell.type == BrickType.Bonus) DropBonus(brick.transform.position);
            _bricks.Remove(brick);
            _level.cells.Remove(brick.Cell);
            Destroy(brick.gameObject);
            // перемога — коли на полі не лишилося жодного руйнівного блоку (рахуємо фактичні блоки, а не лічильник)
            _remaining = 0;
            foreach (var b in _bricks) if (b.Destructible) _remaining++;
            if (_remaining == 0) Finish(true);
        }

        // ймовірності випадання: ExpandPaddle, SlowBall, ExtraLife, MultiBall, Laser, Catch
        static readonly int[] BonusWeights = { 18, 16, 8, 16, 18, 16 };

        static BonusType RandomBonus()
        {
            int total = 0;
            foreach (int w in BonusWeights) total += w;
            int r = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < BonusWeights.Length; i++)
            {
                if (r < BonusWeights[i]) return (BonusType)i;
                r -= BonusWeights[i];
            }
            return BonusType.ExpandPaddle;
        }

        void DropBonus(Vector3 position)
        {
            var type = RandomBonus();
            var color = Palette.BonusColor(type);
            // значок бонусу: ореол + кольоровий круг + темна піктограма
            var root = new GameObject("Bonus").transform;
            root.SetParent(transform, false);
            root.position = position;
            // значок у натуральному розмірі: капсула 15 пікселів, піктограма 9 пікселів
            Gfx.Sprite2D("Glow", root, Gfx.Glow, new Color(color.r, color.g, color.b, 0.45f), Vector2.one * 1.3f, 3);
            Gfx.Sprite2D("Badge", root, Gfx.Badge, color, Vector2.one * 15 * Gfx.P, 4);
            Gfx.Sprite2D("Icon", root, Gfx.BonusIcon(type), Palette.Background, Vector2.one * 9 * Gfx.P, 5);
            PointLight(root, color, 1.4f, 0.8f);
            Gfx.Sprite2D("Shadow", root, Gfx.Circle, new Color(0f, 0f, 0f, 0.45f), Vector2.one * 15 * Gfx.P, 2)
                .transform.localPosition = ShadowOffset * 1.5f;
            _bonuses.Add((root, type));
        }

        // ---------- липка платформа ----------

        bool AnyStuck
        {
            get
            {
                foreach (var b in _balls) if (b.Stuck) return true;
                return false;
            }
        }

        /// <summary>Тримає прилиплі кулі на платформі й відпускає їх за командою гравця,
        /// через <see cref="CatchHold"/> с або після закінчення бонусу. Повертає true, якщо кулю відпущено.</summary>
        bool UpdateStuckBalls(bool fireDown)
        {
            bool released = false;
            float half = _paddle.Width * 0.5f;
            foreach (var b in _balls)
            {
                if (!b.Stuck) continue;
                b.StuckTime += Time.deltaTime;
                float offset = Mathf.Clamp(b.StickOffset, -half, half);
                b.PlaceAt(new Vector2(_paddle.transform.position.x + offset, BallRestPosition.y));
                if (fireDown || b.StuckTime >= CatchHold || _catchTimer <= 0f)
                {
                    b.Launch(Ball.PaddleDirection(offset / half));
                    released = true;
                }
            }
            if (released) App.Audio.Play(Sfx.Launch);
            return released;
        }

        // ---------- лазер ----------

        static Color LaserColor => Palette.BonusColor(BonusType.Laser);

        void TryFireLaser()
        {
            if (_laserTimer <= 0f || _laserCooldown > 0f) return;
            _laserCooldown = LaserCooldown;
            float hx = _paddle.Width * 0.5f - 0.16f;
            foreach (float side in new[] { -1f, 1f })
            {
                // постріл 2×8 ігрових пікселів, майже білий — у кадрі він світиться завдяки Bloom
                var sr = Gfx.Sprite2D("Laser", transform, Gfx.Square, new Color(1f, 0.9f, 0.62f), new Vector2(2 * Gfx.P, 8 * Gfx.P), 6);
                sr.transform.position = _paddle.transform.position + new Vector3(side * hx, 0.4f, 0f);
                _bolts.Add(sr.transform);
                Burst(_paddle.transform.position + new Vector3(side * hx, 0.3f, 0f), LaserColor, 2, 1.5f); // спалах із дула
            }
            App.Audio.Play(Sfx.Laser);
        }

        void UpdateBolts()
        {
            float step = LaserSpeed * Time.deltaTime;
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                var t = _bolts[i];
                if (t == null) { _bolts.RemoveAt(i); continue; }
                Vector2 tip = (Vector2)t.position + Vector2.up * 0.17f;
                bool done = tip.y > FieldTop;
                if (!done)
                {
                    var hits = Physics2D.RaycastAll(tip, Vector2.up, step);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    foreach (var h in hits)
                    {
                        // кулі та платформа лазер не зупиняють
                        if (h.collider.GetComponent<Ball>() != null || h.collider.GetComponent<Paddle>() != null) continue;
                        var brick = h.collider.GetComponent<Brick>();
                        var enemy = h.collider.GetComponent<Enemy>();
                        if (brick != null)
                        {
                            bool destroyed = brick.Hit();
                            App.Audio.Play(destroyed ? Sfx.Brick : Sfx.BrickStrong);
                        }
                        else if (enemy != null) KillEnemy(enemy);
                        Burst(h.point, LaserColor, 4, 2.5f);
                        done = true;
                        break;
                    }
                }
                if (done)
                {
                    Destroy(t.gameObject);
                    _bolts.RemoveAt(i);
                }
                else t.position += Vector3.up * step;
            }
        }

        // ---------- вороги ----------

        void UpdateEnemySpawn(float dt)
        {
            _enemyTimer -= dt;
            if (_enemyTimer > 0f) return;
            _enemyTimer = UnityEngine.Random.Range(EnemyMinGap, EnemyMaxGap);
            if (_enemies.Count < MaxEnemies) SpawnEnemy();
        }

        void SpawnEnemy()
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(UnityEngine.Random.Range(FieldLeft + 0.6f, FieldRight - 0.6f), FieldTop - 0.35f, 0f);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = Enemy.Size * 0.5f;
            col.sharedMaterial = _bounce;
            var c = Palette.Enemy;
            Gfx.Sprite2D("Glow", go.transform, Gfx.Glow, new Color(c.r, c.g, c.b, 0.3f), Vector2.one * Enemy.Size * 1.9f, 5);
            var visual = Gfx.Sprite2D("Visual", go.transform, Gfx.Enemy(0), c, Vector2.one * Enemy.Size, 6);
            PointLight(go.transform, c, 1.3f, 0.6f);
            Gfx.Sprite2D("Shadow", go.transform, Gfx.Circle, new Color(0f, 0f, 0f, 0.45f), Vector2.one * Enemy.Size * 0.9f, 4)
                .transform.localPosition = ShadowOffset * 2.2f; // ворог «ширяє» вище за інші об'єкти
            var enemy = go.AddComponent<Enemy>();
            enemy.Init(visual, UnityEngine.Random.Range(0.7f, 1.3f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f));
            _enemies.Add(enemy);
        }

        void UpdateEnemies()
        {
            float dt = Time.deltaTime, r = Enemy.Size * 0.5f;
            Vector3 pp = _paddle.transform.position;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var e = _enemies[i];
                if (e == null || e.Dead) { _enemies.RemoveAt(i); continue; }
                Vector2 p = e.Body.position;
                p.x += e.SpeedX * dt;
                p.y -= EnemyFallSpeed * (1f + 0.6f * Mathf.Sin(Time.time * 2f + e.Phase)) * dt; // нерівномірне «пливання»
                if (p.x < FieldLeft + r) { p.x = FieldLeft + r; e.SpeedX = Mathf.Abs(e.SpeedX); }
                if (p.x > FieldRight - r) { p.x = FieldRight - r; e.SpeedX = -Mathf.Abs(e.SpeedX); }
                e.Body.position = p;
                e.transform.position = p;
                // піксельна анімація з двох кадрів замість обертання (обертання ламає піксельну сітку)
                e.Visual.sprite = Gfx.Enemy(Mathf.FloorToInt(Time.time * 4f + e.Phase));

                if (_paddleVisual.enabled && Mathf.Abs(p.x - pp.x) < _paddle.Width * 0.5f + r
                    && Mathf.Abs(p.y - pp.y) < r + PaddleHeight * 0.5f)
                {
                    KillEnemy(e); // дотик платформи знищує ворога
                    continue;
                }
                if (p.y < FieldBottom - 0.5f)
                {
                    e.Dead = true;
                    Destroy(e.gameObject);
                    _enemies.RemoveAt(i);
                }
            }
        }

        public void KillEnemy(Enemy e)
        {
            if (e == null || e.Dead) return;
            e.Dead = true;
            AddScore(EnemyScore);
            App.Audio.Play(Sfx.Enemy);
            Burst(e.transform.position, Palette.Enemy, 14, 4f);
            AddShake(0.07f);
            Popup($"+{EnemyScore}", Palette.Enemy, e.transform.position);
            Destroy(e.gameObject);
        }

        // ---------- частинки (уламки блоків, вибух платформи) ----------

        class Particle
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector2 v;
            public Color color;
            public float age, life;
        }

        readonly List<Particle> _particles = new List<Particle>();

        void Burst(Vector2 position, Color color, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                // уламок — квадрат в 1 або 2 ігрові пікселі, без повороту
                float size = UnityEngine.Random.value < 0.6f ? Gfx.P : 2 * Gfx.P;
                var sr = Gfx.Sprite2D("Spark", transform, Gfx.Square, color, Vector2.one * size, 7);
                sr.transform.position = position + UnityEngine.Random.insideUnitCircle * 0.12f;
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                _particles.Add(new Particle
                {
                    t = sr.transform, sr = sr, color = color,
                    v = dir * speed * UnityEngine.Random.Range(0.4f, 1f) + Vector2.up * speed * 0.3f,
                    life = UnityEngine.Random.Range(0.45f, 0.8f)
                });
            }
        }

        void UpdateParticles()
        {
            float dt = Time.deltaTime;
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.age += dt;
                if (p.t == null || p.age >= p.life)
                {
                    if (p.t != null) Destroy(p.t.gameObject);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.v += Vector2.down * 9f * dt;
                p.t.position += (Vector3)(p.v * dt);
                var c = p.color;
                c.a = 1f - p.age / p.life;
                p.sr.color = c;
            }
        }

        // ---------- спливаючі написи ----------

        // Написи малюються в шарі інтерфейсу, а не на полі: так їх не затемнює «темрява» поля
        // і не освітлюють 2D-вогні — вони завжди однаково яскраві й читабельні.
        class FloatText
        {
            public Text text;
            public Color color;
            public float age, life, rise;
        }

        readonly List<FloatText> _popups = new List<FloatText>();

        /// <summary>Напис, що спливає над полем і поступово зникає (наприклад, «+100» за ворога).</summary>
        void Popup(string text, Color color, Vector3 position) => FloatingText(text, color, position, 32, 1.2f, 1.1f);

        /// <summary>Велика заставка посеред поля («Рівень… Готові?»), як перед раундом у класичній грі.</summary>
        void Banner(string text, Color color)
            => FloatingText(text, color, new Vector3((FieldLeft + FieldRight) * 0.5f, -1.2f, 0f), 40, 2f, 0f);

        readonly FloatText[] _bonusCaption = new FloatText[2];

        /// <param name="position">точка на полі (світові координати)</param>
        /// <param name="px">розмір піксельного шрифту (кратний 8)</param>
        /// <param name="rise">швидкість підйому, світових одиниць за секунду</param>
        FloatText FloatingText(string text, Color color, Vector3 position, int px, float life, float rise)
        {
            // UIKit.Label сам переводить кегль у піксельний розмір (×0,64); великі написи отримують «об'ємну» тінь
            var label = UIKit.Label(_hud, text, Mathf.RoundToInt(px / 0.64f), color, TextAnchor.MiddleCenter,
                px >= 32 ? FontStyle.Bold : FontStyle.Normal);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.Center(new Vector2(position.x, position.y) * UnitPx, new Vector2(1200, px * 3));
            // поверх поля, але під вікнами паузи й завершення
            if (_overlay != null) label.transform.SetSiblingIndex(_overlay.transform.GetSiblingIndex());
            var ft = new FloatText { text = label, color = color, life = life, rise = rise };
            _popups.Add(ft);
            return ft;
        }

        void UpdatePopups()
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.age += Time.deltaTime;
                if (p.text == null || p.age >= p.life)
                {
                    if (p.text != null) Destroy(p.text.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                var pos = p.text.rectTransform.anchoredPosition;
                p.text.rectTransform.anchoredPosition = pos + Vector2.up * p.rise * UnitPx * Time.deltaTime;
                var c = p.color;
                c.a = 1f - Mathf.Pow(p.age / p.life, 2f);
                p.text.color = c;
            }
        }

        // ---------- пауза та завершення ----------

        void TogglePause()
        {
            if (_ended) return;
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
            CloseOverlay();
            if (!_paused) return;

            var body = Overlay("Пауза", Palette.Accent, 560, 780);
            UIKit.Button(body, "Продовжити", TogglePause, 28, Palette.Primary).Size(-1, 68);
            if (!PlayTest) UIKit.Button(body, "Зберегти гру", SaveProgress, 28).Size(-1, 68);
            UIKit.Button(body, "Почати рівень заново", Restart, 28).Size(-1, 68);
            if (PlayTest) UIKit.Button(body, "Повернутися до редактора", () => App.ShowEditor(_editorLevel), 28).Size(-1, 68);
            else UIKit.Button(body, "Вийти до вибору рівня", () => App.ShowLevelSelect(_custom), 28).Size(-1, 68);

            // довідка: які бонуси бувають у грі (раніше була на бічній панелі)
            UIKit.Label(body, "Бонуси", 25, Palette.TextDim, TextAnchor.LowerLeft).Size(-1, 40);
            var grid = UIKit.Node("Bonuses", body).gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(340, 44);
            grid.spacing = new Vector2(12, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.Size(-1, 3 * 44 + 2 * 8);
            foreach (BonusType t in Enum.GetValues(typeof(BonusType)))
            {
                var cell = UIKit.Node("Bonus", grid.transform);
                var badge = UIKit.Panel(cell, Palette.BonusColor(t), "Badge", false);
                badge.sprite = Gfx.Badge;
                badge.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(30, 30)); // 15 пікселів × 2
                var icon = UIKit.Panel(badge.transform, Palette.Background, "Icon", false);
                icon.sprite = Gfx.BonusIcon(t);
                icon.rectTransform.Stretch(6, 6, 6, 6);
                var name = UIKit.Label(cell, Palette.BonusName(t), 25, Palette.Text);
                name.rectTransform.Stretch(42, 0, 0, 0);
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }

        /// <summary>Збереження прогресу: запит назви файлу → (за потреби) підтвердження перезапису → запис JSON.</summary>
        void SaveProgress()
        {
            // знімок стану робимо одразу, поки гра стоїть на паузі
            var save = new SaveGame
            {
                level = _level.Clone(), original = _custom ? _original.Clone() : null, levelName = _level.name, score = _score, lives = _lives,
                time = _time, custom = _custom, defaultIndex = _defaultIndex
            };
            string suggested = _saveName ?? Storage.SanitizeName($"{_level.name} {DateTime.Now:dd.MM HH-mm}");
            App.Dialogs.Prompt("Збереження гри", "Введіть назву файлу збереження (без розширення)", suggested, input =>
            {
                string problem = Storage.NameProblem(input);
                if (problem != null)
                {
                    App.Dialogs.Message("Некоректна назва", problem, true);
                    return;
                }
                string name = Storage.SanitizeName(input);
                // файл з такою назвою вже є — завжди питаємо, навіть якщо це те саме збереження
                if (Storage.SaveExists(name))
                    App.Dialogs.Confirm("Перезапис файлу", $"Збереження з назвою «{name}» уже існує.\nПерезаписати його?",
                        "Перезаписати", () => WriteSave(name, save));
                else WriteSave(name, save);
            }, "Назва збереження");
        }

        void WriteSave(string name, SaveGame save)
        {
            string error = Storage.SaveProgress(name, save);
            if (error != null)
            {
                App.Dialogs.Message("Помилка запису", "Гру не збережено: " + error, true);
                return;
            }
            _saveName = name;
            App.Dialogs.Toast("Гру збережено");
        }

        void Restart()
        {
            LevelData fresh = !_custom && _defaultIndex >= 0 ? DefaultLevels.Build(_defaultIndex) : _original.Clone();
            App.StartLevel(fresh, _custom, _defaultIndex, _editorLevel);
        }

        void Finish(bool win)
        {
            _ended = true;
            foreach (var b in _balls) b.Body.simulated = false;
            if (win) _score += _lives * WinLifeScore;
            App.Audio.Play(win ? Sfx.Win : Sfx.Lose);
            RefreshHud();

            bool newRecord = false;
            if (!PlayTest && _score > 0)
            {
                newRecord = _score > _best;
                if (newRecord) { _best = _score; _bestText.text = _best.ToString("D6"); }
                var entries = App.Records.entries;
                entries.Add(new RecordEntry { level = _level.name, score = _score, time = _time, date = DateTime.Now.ToString("yyyy-MM-dd HH:mm") });
                entries.Sort((a, b) => b.score.CompareTo(a.score));
                // не більше десяти записів на рівень
                int kept = 0;
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].level == _level.name && ++kept > 10) entries.RemoveAt(i--);
                App.SaveRecords();
            }

            var body = Overlay(win ? "Рівень пройдено!" : "Гру завершено", win ? Palette.Good : Palette.Danger, 620);
            int s = Mathf.FloorToInt(_time);
            string text = win ? "Усі блоки знищено." : "Життя закінчилися.";
            text += $"\nРахунок: {_score}    Час: {s / 60:00}:{s % 60:00}";
            if (win) text += $"\nБонус за життя: +{_lives * WinLifeScore}";
            if (newRecord) text += "\nНовий рекорд!";
            UIKit.Label(body, text, 28, Palette.Text, TextAnchor.MiddleCenter).Size(-1, 170);

            if (PlayTest)
            {
                UIKit.Button(body, "Повернутися до редактора", () => App.ShowEditor(_editorLevel), 28, Palette.Primary).Size(-1, 68);
                UIKit.Button(body, "Зіграти ще раз", Restart, 28).Size(-1, 68);
                return;
            }
            if (win && !_custom && _defaultIndex >= 0 && _defaultIndex + 1 < DefaultLevels.Count)
            {
                int next = _defaultIndex + 1;
                UIKit.Button(body, "Наступний рівень", () => App.StartLevel(DefaultLevels.Build(next), false, next), 28,
                    Palette.Primary).Size(-1, 68);
            }
            UIKit.Button(body, "Зіграти ще раз", Restart, 28).Size(-1, 68);
            UIKit.Button(body, "До вибору рівня", () => App.ShowLevelSelect(_custom), 28).Size(-1, 68);
        }

        Transform Overlay(string title, Color color, float height, float width = 620)
        {
            CloseOverlay();
            // затемнення всього екрана під вікном
            var shade = UIKit.Panel(_hud, new Color(0, 0, 0, 0.55f), "Overlay", false);
            shade.rectTransform.Stretch(0, 0, 0, 0);
            _overlay = shade.gameObject;
            var win = UIKit.Panel(shade.transform, Palette.Panel, "Window");
            win.rectTransform.Center(Vector2.zero, new Vector2(width, height));
            // вікно підлаштовує висоту під вміст, щоб не лишалося порожнього місця
            var stack = win.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 14;
            stack.padding = new RectOffset(32, 32, 32, 36);
            stack.childAlignment = TextAnchor.UpperCenter;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            win.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UIKit.Label(win.transform, title, 44, color, TextAnchor.MiddleCenter, FontStyle.Bold).Size(-1, 70);
            return win.transform;
        }

        void CloseOverlay()
        {
            if (_overlay != null) Destroy(_overlay);
            _overlay = null;
        }
    }
}
