using System.Collections.Generic;

namespace BrickGame.Data
{
    /// <summary>
    /// Перевірка коректності рівня перед збереженням:
    /// 1) є хоча б один блок, який можна зруйнувати;
    /// 2) траєкторія кулі не заблокована — кожен такий блок досяжний знизу, від платформи.
    /// </summary>
    public static class LevelValidator
    {
        /// <summary>Повертає null, якщо рівень коректний, інакше текст помилки.</summary>
        public static string Validate(LevelData level)
        {
            int destructible = 0;
            var grid = new CellData[level.cols, level.rows];
            foreach (var c in level.cells)
            {
                grid[c.x, c.y] = c;
                if (c.type != BrickType.Unbreakable) destructible++;
            }
            if (destructible == 0)
                return "Рівень не містить жодного блоку, який можна зруйнувати.";

            // Пошук у ширину від нижнього краю сітки. Куля проходить крізь порожні клітинки,
            // а зруйновані блоки звільняють шлях далі; незнищувані блоки — стіни.
            var seen = new bool[level.cols, level.rows];
            var queue = new Queue<(int x, int y)>();
            int bottom = level.rows - 1; // рядок 0 — верхній
            for (int x = 0; x < level.cols; x++) Visit(x, bottom);

            int reached = 0;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                if (grid[cx, cy] != null) reached++;
                for (int i = 0; i < 4; i++) Visit(cx + dx[i], cy + dy[i]);
            }

            if (reached == 0)
                return "Траєкторія кулі повністю заблокована незнищуваними блоками.";
            if (reached < destructible)
                return $"Куля не може дістатися до {destructible - reached} бл. — їх повністю закрито незнищуваними блоками.";
            return null;

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= level.cols || y >= level.rows || seen[x, y]) return;
                var cell = grid[x, y];
                if (cell != null && cell.type == BrickType.Unbreakable) return;
                seen[x, y] = true;
                queue.Enqueue((x, y));
            }
        }
    }
}
