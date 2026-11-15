using System.Collections.Generic;

namespace BrickGame.Data
{
    /// <summary>Вбудовані (стандартні) рівні, описані текстовими шаблонами.</summary>
    public static class DefaultLevels
    {
        // Позначення: цифра 1–8 — звичайний блок кольору N; літера a–h — міцний блок кольору;
        // '*' — блок із бонусом; '#' — незнищуваний; '.' — порожньо.
        static readonly (string name, float speed, int lives, string[] map)[] Source =
        {
            ("1. Розминка", 8.5f, 3, new[]
            {
                "..............",
                ".111111111111.",
                ".22222*222222.",
                ".333333333333.",
                ".4444444*4444.",
                ".555555555555.",
                "..............",
                "..............",
            }),
            ("2. Піраміда", 9f, 3, new[]
            {
                "......66......",
                ".....6**6.....",
                "....655556....",
                "...65444456...",
                "..6543*34556..",
                ".654322223456.",
                "aaaaaaaaaaaaaa",
                "..............",
            }),
            ("3. Фортеця", 9.5f, 3, new[]
            {
                "..............",
                ".#.77777777.#.",
                ".#.7*7777*7.#.",
                ".#.77bbbb77.#.",
                ".#.77b**b77.#.",
                ".#.77bbbb77.#.",
                ".#..........#.",
                ".####....####.",
                "..............",
            }),
            ("4. Шахівниця", 10f, 3, new[]
            {
                "1.2.3.4.5.6.7.",
                ".1.2.3.4.5.6.7",
                "c.c.c.*.c.c.c.",
                ".8.8.8.8.8.8.8",
                "*.5.5.5.5.5.*.",
                ".3.3.3.3.3.3.3",
                "#..#..##..#..#",
                "..............",
                "..............",
            }),
            ("5. Лабіринт", 10.5f, 4, new[]
            {
                "dddddddddddddd",
                "d*....##....*d",
                "d.4444..4444.d",
                "d.4**4..4**4.d",
                "d.4444..4444.d",
                "d....#..#....d",
                "##.22222222.##",
                "...2*2222*2...",
                "...22222222...",
                "..............",
            }),
            ("6. Серце", 10.5f, 3, new[]
            {
                "..............",
                "..1111..1111..",
                ".188881188881.",
                ".18*888888*81.",
                ".188888888881.",
                "..1888hh8881..",
                "...18888881...",
                "....188881....",
                ".....1**1.....",
                "......11......",
            }),
            ("7. Тунелі", 11f, 4, new[]
            {
                "eeeeeeeeeeeeee",
                "66666*66*66666",
                "##..##..##..##",
                "33333333333333",
                "3*3333333333*3",
                "..##..##..##..",
                "77777777777777",
                "..............",
            }),
            ("8. Буря", 11.5f, 4, new[]
            {
                "ffffffffffffff",
                "f*7777##7777*f",
                "f77..7##7..77f",
                "f7.**.77.**.7f",
                "f77..7..7..77f",
                "f.7777..7777.f",
                "#.....**.....#",
                "..1234567812..",
                "..............",
            }),
        };

        public static int Count => Source.Length;

        public static List<LevelData> All()
        {
            var list = new List<LevelData>();
            for (int i = 0; i < Source.Length; i++) list.Add(Build(i));
            return list;
        }

        /// <summary>Як у класичній грі, міцні блоки стандартних рівнів витримують дедалі більше ударів:
        /// 2 удари на перших рівнях, далі +1 кожні два рівні, але не більше 4.</summary>
        public static int StrongHp(int index) => System.Math.Min(4, 2 + index / 2);

        public static LevelData Build(int index)
        {
            var (name, speed, lives, map) = Source[index];
            var level = new LevelData
            {
                name = name, ballSpeed = speed, lives = lives,
                cols = map[0].Length, rows = map.Length
            };
            for (int y = 0; y < map.Length; y++)
            {
                for (int x = 0; x < map[y].Length; x++)
                {
                    char ch = map[y][x];
                    if (ch == '.') continue;
                    var cell = new CellData { x = x, y = y };
                    if (ch >= '1' && ch <= '8') { cell.type = BrickType.Normal; cell.color = ch - '1'; }
                    else if (ch >= 'a' && ch <= 'h') { cell.type = BrickType.Strong; cell.color = ch - 'a'; cell.hp = StrongHp(index); }
                    else if (ch == '*') { cell.type = BrickType.Bonus; cell.color = 2; }
                    else { cell.type = BrickType.Unbreakable; }
                    level.cells.Add(cell);
                }
            }
            return level;
        }
    }
}
