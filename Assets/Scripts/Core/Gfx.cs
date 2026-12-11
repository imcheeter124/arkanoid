using System.Collections.Generic;
using UnityEngine;

namespace BrickGame.Core
{
    /// <summary>
    /// Процедурна графіка: уся графіка гри будується в коді, без сторонніх зображень.
    /// Стиль — піксельний: текстури малої роздільності з точковою фільтрацією (без згладжування),
    /// один «ігровий піксель» на полі = <see cref="P"/> світових одиниць.
    /// Згладженими лишаються тільки «сучасні» ефекти: м'яке світіння та ореоли.
    /// </summary>
    public static class Gfx
    {
        /// <summary>Розмір одного ігрового пікселя у світових одиницях (4 пікселі екрана при 1080p).</summary>
        public const float P = 0.04f;
        const float PixelPpu = 1f / P;

        static Sprite _square, _circle, _glow, _ball, _badge, _sparkle, _uiPixel, _uiCell, _fieldTile,
            _pipeV, _pipeH;
        static readonly Sprite[] _bonusIcons = new Sprite[6];
        static readonly Sprite[] _enemy = new Sprite[2];
        static readonly Dictionary<long, Sprite> _bricks = new Dictionary<long, Sprite>();
        static readonly Dictionary<int, Sprite> _stars = new Dictionary<int, Sprite>();

        // Увага: для об'єктів Unity не можна використовувати ??= — він не бачить, що спрайт уже
        // знищено (наприклад, після виходу з Play Mode без перезавантаження домену).
        // Тому кеш перевіряється через перевантажений оператор == Unity.
        static Sprite Cached(ref Sprite cache, System.Func<Sprite> create)
        {
            if (cache == null) cache = create();
            return cache;
        }

        // ---------- базові ----------

        /// <summary>Білий квадрат 1×1 одиницю (частинки, лазер, заливки).</summary>
        public static Sprite Square => Cached(ref _square, () => Make(4, 4, 4, (x, y) => 1f));

        /// <summary>Згладжене коло діаметром 1 одиниця.</summary>
        public static Sprite Circle => Cached(ref _circle, () => Make(64, 64, 64, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
            return Mathf.Clamp01(32f - d);
        }, smooth: true));

        /// <summary>М'яке радіальне світіння (сучасний шар поверх піксельної графіки).</summary>
        public static Sprite Glow => Cached(ref _glow, () => Make(64, 64, 64, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
            float k = Mathf.Clamp01(1f - d);
            return k * k;
        }, smooth: true));

        // ---------- ігрові об'єкти ----------

        /// <summary>
        /// Піксельний блок заданого розміру в ігрових пікселях: темний контур, світла верхня грань,
        /// тінь знизу, відблиск. Міцний блок має вкладену «броньовану» рамку, незнищуваний — заклепки.
        /// </summary>
        public static Sprite Brick(int w, int h, Data.BrickType kind)
        {
            w = Mathf.Clamp(w, 8, 64);
            h = Mathf.Clamp(h, 5, 32);
            long key = ((long)kind << 32) | ((long)w << 16) | (uint)h;
            if (_bricks.TryGetValue(key, out var cached) && cached != null) return cached;
            var normal = NormalMap(w, h, (x, y) => BrickHeight(x, y, w, h, kind), 3.5f);
            var sprite = Make(w, h, PixelPpu, (x, y) => BrickPixel(x, y, w, h, kind), normal: normal);
            _bricks[key] = sprite;
            return sprite;
        }

        /// <summary>Рельєф блоку для освітлення: скошені краї, у міцного — випукла рамка, у незнищуваного —
        /// заклепки-горбики та врізаний паз.</summary>
        static float BrickHeight(int x, int y, int w, int h, Data.BrickType kind)
        {
            float v = BevelHeight(x, y, w, h, 3f);
            if (kind == Data.BrickType.Strong)
            {
                bool frameX = (x == 3 || x == w - 4) && y >= 3 && y <= h - 4;
                bool frameY = (y == 3 || y == h - 4) && x >= 3 && x <= w - 4;
                if (frameX || frameY) v += 0.45f;
            }
            if (kind == Data.BrickType.Unbreakable)
            {
                bool rivet = (x == 2 || x == w - 3) && (y == 2 || y == h - 3);
                if (rivet) v += 0.6f;
                if (y == h / 2 && x > 3 && x < w - 4) v -= 0.45f;
            }
            return v;
        }

        static float BrickPixel(int x, int y, int w, int h, Data.BrickType kind)
        {
            bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
            if (corner) return -1f; // прозорий «зрізаний» кут
            if (x == 0 || x == w - 1 || y == 0 || y == h - 1) return 0.22f;  // контур
            float n = Noise(x, y, w * 31 + h * 7 + (int)kind);
            if (kind == Data.BrickType.Unbreakable)
            {
                bool rivet = (x == 2 || x == w - 3) && (y == 2 || y == h - 3);
                if (rivet) return 1f;
                if (y == h / 2 && x > 3 && x < w - 4) return 0.5f; // паз посередині
            }
            if (kind == Data.BrickType.Strong)
            {
                bool frameX = (x == 3 || x == w - 4) && y >= 3 && y <= h - 4;
                bool frameY = (y == 3 || y == h - 4) && x >= 3 && x <= w - 4;
                if (frameX || frameY) return n < 0.2f ? 0.5f : 0.6f;
            }
            if (y == h - 2) return n < 0.18f ? 0.8f : 0.96f;          // верхня грань, місцями стерта
            if (y == 1) return 0.5f;                                  // нижня тінь
            if (y == 2) return (x + y) % 2 == 0 ? 0.5f : 0.76f;       // дизеринг: перехід у тінь
            if (x == 1) return 0.9f;
            if (x == w - 2) return 0.6f;
            // поверхня з «брудом»: окремі темніші й світліші пікселі
            if (n < 0.1f) return 0.66f;
            if (n > 0.95f) return 0.88f;
            return 0.78f;
        }

        /// <summary>Детермінований «шум» 0…1 для піксельних текстур (бруд, потертості).</summary>
        static float Noise(int x, int y, int seed)
        {
            unchecked
            {
                uint hsh = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
                hsh ^= hsh >> 16;
                return (hsh & 0xFFFF) / 65535f;
            }
        }

        static readonly Dictionary<long, Sprite> _cracks = new Dictionary<long, Sprite>();

        /// <summary>
        /// Тріщини пошкодженого блоку (накладаються поверх блоку того самого розміру).
        /// Стадія 1…3 — чим більше ударів, тим довші й розгалуженіші тріщини.
        /// </summary>
        public static Sprite Cracks(int w, int h, int stage)
        {
            w = Mathf.Clamp(w, 8, 64);
            h = Mathf.Clamp(h, 5, 32);
            stage = Mathf.Clamp(stage, 1, 3);
            long key = ((long)stage << 32) | ((long)w << 16) | (uint)h;
            if (_cracks.TryGetValue(key, out var cached) && cached != null) return cached;
            var px = new float[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = -1f;
            var rnd = new System.Random(w * 97 + h);
            // кожна стадія додає нову тріщину до попередніх (генератор той самий, тож старі не змінюються)
            for (int s = 0; s < stage; s++)
            {
                int x = rnd.Next(2, w - 2), y = rnd.Next(1, h - 1);
                int dir = rnd.Next(2) == 0 ? -1 : 1;
                int len = w / 2 + rnd.Next(w / 3);
                for (int i = 0; i < len; i++)
                {
                    if (x <= 0 || x >= w - 1 || y <= 0 || y >= h - 1) break;
                    px[y * w + x] = 0f;
                    x += dir;
                    int r = rnd.Next(4);
                    if (r == 0) y++; else if (r == 1) y--;
                }
            }
            var sprite = Make(w, h, PixelPpu, (x, y) => px[y * w + x]);
            _cracks[key] = sprite;
            return sprite;
        }

        /// <summary>Звичайна платформа (див. <see cref="PaddleSkin"/>).</summary>
        public static Sprite Paddle => PaddleSkin(0);

        static readonly Sprite[] _paddleSkins = new Sprite[4];

        /// <summary>
        /// Платформа 16×7 пікселів (9-slice: торці не розтягуються). Кольори вже «запечені».
        /// Вигляд залежить від активного бонусу: 0 — звичайна (іржаві торці), 1 — широка (зелена світна смуга),
        /// 2 — лазерна (розпечені помаранчеві торці з дулами), 3 — липка (зверху фіолетовий слиз).
        /// </summary>
        public static Sprite PaddleSkin(int skin)
        {
            skin = Mathf.Clamp(skin, 0, _paddleSkins.Length - 1);
            return Cached(ref _paddleSkins[skin], () =>
            {
                const int w = 16, h = 7;
                Color outline = Hex("12100E"), metalLight = Hex("C9C1AE"), metal = Hex("857D6C"), metalDark = Hex("47413A");
                Color cap, capLight, capDark, core;
                switch (skin)
                {
                    case 1: cap = Hex("4E7A2A"); capLight = Hex("8BC24E"); capDark = Hex("26401A"); core = Hex("C8F08A"); break;
                    case 2: cap = Hex("C2601E"); capLight = Hex("F59A38"); capDark = Hex("5E2A0C"); core = Hex("FFD080"); break;
                    case 3: cap = Hex("6E3A9A"); capLight = Hex("B57AF0"); capDark = Hex("361A50"); core = Hex("D6A8FF"); break;
                    default: cap = Hex("A8402C"); capLight = Hex("D0684A"); capDark = Hex("5E1E16"); core = Hex("E8DC9A"); break;
                }
                Color slime = Hex("9A5ED8"), slimeLight = Hex("D2A6FF");
                // рельєф: корпус — заокруглений «циліндр» (висота спадає до верхнього й нижнього країв),
                // торці трохи нижчі за корпус і відділені пазом-швом
                var normal = NormalMap(w, h, (x, y) =>
                {
                    float body = Mathf.Sin(Mathf.PI * (y + 0.5f) / h);
                    if (x == 4 || x == w - 5) return body * 0.4f;
                    bool isCap = x < 4 || x > w - 5;
                    return isCap ? body * 0.8f * Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / 1.5f) : body;
                }, 1.8f);
                return MakeColor(w, h, PixelPpu, (x, y) =>
                {
                    bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (corner) return Color.clear;
                    // липка платформа: два верхні ряди вкриті нерівним шаром слизу
                    if (skin == 3 && y >= h - 2 && x > 0 && x < w - 1)
                    {
                        bool light = y == h - 1 ? x % 3 == 1 : x % 4 == 2;
                        return light ? slimeLight : slime;
                    }
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) return outline;
                    if (x == 4 || x == w - 5) return outline;                         // шов між торцем і корпусом
                    bool isCap = x < 4 || x > w - 5;
                    if (isCap)
                    {
                        // лазерна платформа: темні «дула» на торцях
                        if (skin == 2 && (x == 2 || x == w - 3) && y >= 3) return outline;
                        if (y == h - 2) return capLight;
                        return y == 1 ? capDark : cap;
                    }
                    if (y == 3) return core;                                          // світна смуга
                    if (y == 2) return (x % 2 == 0) ? metalDark : metal;              // дизеринг під смугою
                    if (y == h - 2) return metalLight;
                    return y == 1 ? metalDark : metal;
                }, new Vector4(5, 0, 5, 0), normal);
            });
        }

        static Sprite _heart;

        /// <summary>Аркадне піксельне сердечко 9×8 для лічильника життів.</summary>
        public static Sprite Heart => Cached(ref _heart, () => FromArtColor(PixelPpu, new[]
        {
            ".rr...rr.",
            "rwrr.rrrr",
            "rwrrrrrrr",
            "rrrrrrrrd",
            ".rrrrrrd.",
            "..rrrrd..",
            "...rrd...",
            "....d....",
        }, HeartColor));

        static Color HeartColor(char c)
        {
            if (c == 'w') return Hex("FFC8B8");
            return c == 'r' ? Hex("E8433F") : Hex("8E1E18");
        }

        static readonly Dictionary<int, Sprite> _rings = new Dictionary<int, Sprite>();

        /// <summary>Піксельне кільце радіусом r ігрових пікселів (хвиля від підібраного бонусу).
        /// Анімація — зміною радіуса, а не масштабуванням, тож пікселі лишаються однакового розміру.</summary>
        public static Sprite Ring(int r)
        {
            r = Mathf.Clamp(r, 1, 48);
            if (_rings.TryGetValue(r, out var cached) && cached != null) return cached;
            int size = 2 * r + 3;
            float c = size / 2f;
            var sprite = Make(size, size, PixelPpu, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                return d > r - 1.1f && d <= r + 0.45f ? 1f : -1f;
            });
            _rings[r] = sprite;
            return sprite;
        }

        /// <summary>Куля 7×7 пікселів з відблиском.</summary>
        public static Sprite Ball => Cached(ref _ball, () => FromArt(PixelPpu,
            NormalMap(7, 7, (x, y) => DomeHeight(x, y, 3f, 3f, 3.6f), 2.5f), new[]
        {
            "..fff..",
            ".fhhff.",
            "fhhfffs",
            "fhfffss",
            "ffffsss",
            ".fssss.",
            "..sss..",
        }));

        /// <summary>Капсула бонусу: піксельне коло 15×15 з обідком (тонується кольором бонусу).</summary>
        public static Sprite Badge => Cached(ref _badge, () => Make(15, 15, PixelPpu, (x, y) =>
        {
            float dx = x - 7f, dy = y - 7f, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d > 7.3f) return -1f;
            if (d > 6.2f) return 0.4f;
            if (d > 4.4f && dx < 0 && dy > 0) return 1f;    // світлий край зверху ліворуч
            if (d > 4.4f && dx > 0 && dy < 0) return 0.68f; // тінь знизу праворуч
            return 0.88f;
        }, normal: NormalMap(15, 15, (x, y) => DomeHeight(x, y, 7f, 7f, 7.6f), 3f)));

        /// <summary>Позначка блоку з бонусом — піксельний «хрестик-іскра» 5×5.</summary>
        public static Sprite Sparkle => Cached(ref _sparkle, () => FromArt(PixelPpu, new[]
        {
            "..h..",
            "..h..",
            "hhhhh",
            "..h..",
            "..h..",
        }));

        /// <summary>Піктограма бонусу 9×9, намальована попіксельно: ↔ — широка платформа,
        /// годинник — повільна куля, серце — життя, три кульки — три кулі, постріли — лазер, магніт — липка платформа.</summary>
        public static Sprite BonusIcon(Data.BonusType t)
        {
            int i = Mathf.Clamp((int)t, 0, _bonusIcons.Length - 1);
            return Cached(ref _bonusIcons[i], () => FromArt(PixelPpu, IconArt(t)));
        }

        static string[] IconArt(Data.BonusType t)
        {
            switch (t)
            {
                case Data.BonusType.ExpandPaddle: return new[]
                {
                    ".........",
                    ".........",
                    ".h.....h.",
                    "hh.....hh",
                    "hhhhhhhhh",
                    "hh.....hh",
                    ".h.....h.",
                    ".........",
                    ".........",
                };
                case Data.BonusType.SlowBall: return new[]
                {
                    "..hhhhh..",
                    ".h.....h.",
                    "h...h...h",
                    "h...h...h",
                    "h...hhh.h",
                    "h.......h",
                    "h.......h",
                    ".h.....h.",
                    "..hhhhh..",
                };
                case Data.BonusType.ExtraLife: return new[]
                {
                    ".........",
                    ".hh...hh.",
                    "hhhh.hhhh",
                    "hhhhhhhhh",
                    "hhhhhhhhh",
                    ".hhhhhhh.",
                    "..hhhhh..",
                    "...hhh...",
                    "....h....",
                };
                case Data.BonusType.Laser: return new[]
                {
                    ".h.....h.",
                    "hhh...hhh",
                    ".h.....h.",
                    ".h.....h.",
                    ".h.....h.",
                    ".h.....h.",
                    ".h.....h.",
                    "hhh...hhh",
                    ".........",
                };
                case Data.BonusType.Catch: return new[]
                {
                    "hh.....hh",
                    ".........",
                    "hh.....hh",
                    "hh.....hh",
                    "hh.....hh",
                    "hh.....hh",
                    "hhh...hhh",
                    ".hhhhhhh.",
                    "..hhhhh..",
                };
                default: return new[] // три кулі
                {
                    ".........",
                    "...hhh...",
                    "...hhh...",
                    "...hhh...",
                    ".........",
                    ".hhh.hhh.",
                    ".hhh.hhh.",
                    ".hhh.hhh.",
                    ".........",
                };
            }
        }

        /// <summary>Ворог 13×13 пікселів, два кадри анімації (кільце «перемикає» прорізи).</summary>
        public static Sprite Enemy(int frame)
        {
            int f = frame & 1;
            return Cached(ref _enemy[f], () => Make(13, 13, PixelPpu, (x, y) =>
            {
                float dx = x - 6f, dy = y - 6f, r = Mathf.Sqrt(dx * dx + dy * dy);
                bool gap = f == 0 ? (Mathf.Abs(dx) < 1.5f || Mathf.Abs(dy) < 1.5f) : Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) < 1.5f;
                if (r > 6.4f) return -1f;
                if (r > 4.6f)                                            // кільце з прорізами
                {
                    if (gap) return -1f;
                    return dy > 0 ? 1f : 0.7f;
                }
                if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 2.5f) return (dx < 0 && dy >= 0) ? 1f : 0.8f; // ядро-ромб
                return -1f;
            }, normal: NormalMap(13, 13, (x, y) => DomeHeight(x, y, 6f, 6f, 6.6f), 3f)));
        }

        // ---------- поле ----------

        /// <summary>Плитка фону поля 32×32: темна поверхня з плямами бруду й подряпинами (тайлиться).</summary>
        public static Sprite FieldTile => Cached(ref _fieldTile, () =>
            Make(32, 32, PixelPpu, (x, y) =>
            {
                // великі плями: шум на грубій сітці 8×8, розмитий дизерингом
                float blot = Noise(x / 8, y / 8, 5);
                bool dark = blot < 0.35f && (x + y) % 2 == 0;
                float n = Noise(x, y, 11);
                if (n < 0.04f) return 0.6f;   // дрібні темні цятки
                if (n > 0.985f) return 1f;    // рідкісні світлі подряпини
                if (x % 16 == 0 && y % 16 == 0) return 0.95f; // ледь помітна сітка
                return dark ? 0.72f : 0.84f;
            }, wrap: true, normal: NormalMap(32, 32, (x, y) =>
                Noise(x / 2, y / 2, 23) * 0.5f + (Noise(x / 8, y / 8, 5) < 0.35f ? -0.4f : 0f), 1.2f, wrap: true)));

        /// <summary>Металева труба рамки: вертикальна (5 пікселів завширшки).</summary>
        public static Sprite PipeV => Cached(ref _pipeV, () =>
        {
            float[] v = { 0.38f, 0.8f, 1f, 0.72f, 0.45f };
            return Make(5, 1, PixelPpu, (x, y) => v[x], normal: NormalMap(5, 1, (x, y) => Mathf.Sin(Mathf.PI * (x + 0.5f) / 5f), 2f));
        });

        /// <summary>Металева труба рамки: горизонтальна.</summary>
        public static Sprite PipeH => Cached(ref _pipeH, () =>
        {
            float[] v = { 0.45f, 0.72f, 1f, 0.8f, 0.38f };
            return Make(1, 5, PixelPpu, (x, y) => v[y], normal: NormalMap(1, 5, (x, y) => Mathf.Sin(Mathf.PI * (y + 0.5f) / 5f), 2f));
        });

        /// <summary>Шар зоряного неба 192×108 (1 піксель = 0,1 одиниці) для паралакс-фону.</summary>
        public static Sprite Stars(int seed, int count)
        {
            if (_stars.TryGetValue(seed, out var cached) && cached != null) return cached;
            const int w = 192, h = 108;
            var px = new float[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = -1f;
            var rnd = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                int x = rnd.Next(1, w - 1), y = rnd.Next(1, h - 1);
                float v = 0.35f + (float)rnd.NextDouble() * 0.65f;
                px[y * w + x] = v;
                if (rnd.Next(12) == 0) // зрідка — яскрава зірка-хрестик
                {
                    px[y * w + x] = 1f;
                    px[y * w + x - 1] = px[y * w + x + 1] = px[(y - 1) * w + x] = px[(y + 1) * w + x] = 0.5f;
                }
            }
            var sprite = Make(w, h, 10f, (x, y) => px[y * w + x], wrap: true);
            _stars[seed] = sprite;
            return sprite;
        }

        // ---------- інтерфейс ----------

        /// <summary>
        /// Піксельна рамка інтерфейсу 12×12 (9-slice): зрізані кути, темний контур, світла верхня грань.
        /// Для Image задається pixelsPerUnitMultiplier, щоб один піксель текстури займав 4 пікселі екрана.
        /// </summary>
        public static Sprite UiPixel => Cached(ref _uiPixel, () => Make(12, 12, 100f, (x, y) =>
        {
            bool corner = (x == 0 || x == 11) && (y == 0 || y == 11);
            if (corner) return -1f;
            if (x == 0 || x == 11 || y == 0 || y == 11) return 0.42f;
            if (y == 10) return 1f;
            if (y == 1) return 0.7f;
            if (x == 1) return 0.95f;
            if (x == 10) return 0.78f;
            return 0.86f;
        }, border: new Vector4(4, 4, 4, 4)));

        /// <summary>Дрібна клітинка (сітка редактора) 6×6 з бортиком 2 пікселі.</summary>
        public static Sprite UiCell => Cached(ref _uiCell, () => Make(6, 6, 100f, (x, y) =>
        {
            if (x == 0 || x == 5 || y == 0 || y == 5) return 0.45f;
            if (y == 4) return 1f;
            if (y == 1) return 0.72f;
            return 0.86f;
        }, border: new Vector4(2, 2, 2, 2)));

        static Texture2D _scanlines;

        /// <summary>Текстура сканлайнів старого екрана 1×4: темна смужка кожні 4 пікселі (тайлиться).</summary>
        public static Texture2D Scanlines
        {
            get
            {
                if (_scanlines != null) return _scanlines;
                _scanlines = NewTex(1, 4, false, true);
                _scanlines.SetPixels32(new Color32[]
                {
                    new Color32(0, 0, 0, 70), new Color32(0, 0, 0, 18), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0)
                });
                _scanlines.Apply();
                return _scanlines;
            }
        }

        // ---------- побудова текстур ----------

        delegate float Alpha(int x, int y);

        static Texture2D NewTex(int w, int h, bool smooth, bool wrap, bool linear = false) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false, linear)
            {
                filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point,
                wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

        /// <summary>Біла текстура з яскравістю value (0…1) на піксель; від'ємне значення — прозорий піксель.
        /// Для згладжених текстур (smooth) значення — це прозорість.
        /// <paramref name="normal"/> — карта нормалей спрайта (псевдо-3D освітлення від 2D-вогнів).</summary>
        static Sprite Make(int w, int h, float ppu, Alpha value, bool smooth = false, bool wrap = false, Vector4 border = default,
            Texture2D normal = null)
        {
            var tex = NewTex(w, h, smooth, wrap);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = value(x, y);
                    if (smooth) px[y * w + x] = new Color(1, 1, 1, v);
                    else if (v < 0f) px[y * w + x] = new Color(0, 0, 0, 0);
                    else px[y * w + x] = new Color(v, v, v, 1f);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return CreateSprite(tex, w, h, ppu, border, normal);
        }

        static Sprite MakeColor(int w, int h, float ppu, System.Func<int, int, Color> color, Vector4 border, Texture2D normal = null)
        {
            var tex = NewTex(w, h, false, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = color(x, y);
            tex.SetPixels32(px);
            tex.Apply();
            return CreateSprite(tex, w, h, ppu, border, normal);
        }

        static Sprite CreateSprite(Texture2D tex, int w, int h, float ppu, Vector4 border, Texture2D normal)
        {
            var rect = new Rect(0, 0, w, h);
            var pivot = new Vector2(0.5f, 0.5f);
            if (normal == null) return Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect, border);
            // карта нормалей підключається до спрайта як «вторинна текстура» _NormalMap — її читає 2D-освітлення URP
            return Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect, border, false,
                new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } });
        }

        // ---------- псевдо-3D: карти нормалей ----------

        /// <summary>
        /// Карта нормалей із «карти висот»: кожен піксель отримує нахил поверхні за різницею висот сусідів.
        /// 2D-вогні URP освітлюють такий спрайт так, ніби він об'ємний: грані, повернуті до кулі, світлішають,
        /// протилежні — темнішають. <paramref name="strength"/> — наскільки круті схили.
        /// </summary>
        static Texture2D NormalMap(int w, int h, System.Func<int, int, float> height, float strength, bool wrap = false)
        {
            var tex = NewTex(w, h, false, wrap, linear: true);
            var px = new Color32[w * h];
            float H(int x, int y)
            {
                if (wrap) { x = (x % w + w) % w; y = (y % h + h) % h; }
                else { x = Mathf.Clamp(x, 0, w - 1); y = Mathf.Clamp(y, 0, h - 1); }
                return height(x, y);
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (H(x + 1, y) - H(x - 1, y)) * 0.5f, dy = (H(x, y + 1) - H(x, y - 1)) * 0.5f;
                    var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    // формат, який розпаковує шейдер на ПК: R — нахил по x, G — по y, A = 1
                    px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Висота «плитки зі скошеними краями»: 0 на контурі, плавно зростає до 1 за <paramref name="bevel"/> пікселів.</summary>
        static float BevelHeight(int x, int y, int w, int h, float bevel)
        {
            int d = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
            return Mathf.Clamp01(d / bevel);
        }

        /// <summary>Висота «купола» (куля, капсула бонусу, ворог) радіусом r від центру (cx, cy).</summary>
        static float DomeHeight(int x, int y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
            return d2 >= r * r ? 0f : Mathf.Sqrt(r * r - d2) / r;
        }

        /// <summary>Спрайт із «піксель-арту» в рядках (верхній рядок — верх зображення):
        /// '.' прозоро, 'h' — 1,0, 'f' — 0,9, 's' — 0,65.</summary>
        static Sprite FromArt(float ppu, string[] rows) => FromArt(ppu, null, rows);

        static Sprite FromArt(float ppu, Texture2D normal, string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            return Make(w, h, ppu, (x, y) =>
            {
                char c = rows[h - 1 - y][x];
                switch (c)
                {
                    case 'h': return 1f;
                    case 'f': return 0.9f;
                    case 's': return 0.65f;
                    default: return -1f;
                }
            }, normal: normal);
        }

        /// <summary>Кольоровий спрайт із «піксель-арту»: '.' — прозоро, решта символів — колір з <paramref name="color"/>.</summary>
        static Sprite FromArtColor(float ppu, string[] rows, System.Func<char, Color> color)
        {
            int h = rows.Length, w = rows[0].Length;
            return MakeColor(w, h, ppu, (x, y) =>
            {
                char c = rows[h - 1 - y][x];
                return c == '.' ? Color.clear : color(c);
            }, Vector4.zero);
        }

        static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        // ---------- допоміжне ----------

        /// <summary>Створює об'єкт зі SpriteRenderer і масштабує його до заданого розміру у світових одиницях.</summary>
        public static SpriteRenderer Sprite2D(string name, Transform parent, Sprite sprite, Color color, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            var s = sprite.bounds.size;
            go.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, 1f);
            return sr;
        }

        /// <summary>Мініатюра рівня: один піксель на клітинку.</summary>
        public static Texture2D Thumbnail(Data.LevelData level)
        {
            var tex = new Texture2D(level.cols, level.rows, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[level.cols * level.rows];
            Color32 empty = Data.Palette.Field;
            for (int i = 0; i < px.Length; i++) px[i] = empty;
            foreach (var c in level.cells)
                px[(level.rows - 1 - c.y) * level.cols + c.x] = Data.Palette.CellColor(c);
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
