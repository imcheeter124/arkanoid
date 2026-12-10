using System;
using System.Collections.Generic;

namespace BrickGame.Data
{
    /// <summary>Тип блоку на ігровій сітці.</summary>
    public enum BrickType
    {
        Normal = 0,      // звичайний, руйнується з одного удару
        Strong = 1,      // міцний, потребує кількох ударів
        Bonus = 2,       // з бонусом, після руйнування випадає бонус
        Unbreakable = 3  // незнищуваний, не враховується в умові перемоги
    }

    public enum BonusType
    {
        ExpandPaddle = 0, // тимчасовий: ширша платформа
        SlowBall = 1,     // тимчасовий: повільніша куля
        ExtraLife = 2,    // миттєвий: додаткове життя
        MultiBall = 3,    // миттєвий: дві додаткові кулі
        Laser = 4,        // тимчасовий: платформа стріляє лазерами
        Catch = 5         // тимчасовий: куля прилипає до платформи
    }

    public enum ControlDevice { Mouse = 0, Keyboard = 1 }

    [Serializable]
    public class CellData
    {
        public int x;
        public int y;
        public BrickType type;
        public int color;
        public int hp = 1;

        public CellData Clone() => (CellData)MemberwiseClone();
    }

    [Serializable]
    public class LevelData
    {
        public const int FormatVersion = 1;
        public const int MinCols = 6, MaxCols = 20, MinRows = 4, MaxRows = 16;

        public int version = FormatVersion;
        public string name = "Новий рівень";
        public int cols = 14;
        public int rows = 10;
        public float ballSpeed = 9f;
        public int lives = 3;
        public List<CellData> cells = new List<CellData>();

        public LevelData Clone()
        {
            var copy = (LevelData)MemberwiseClone();
            copy.cells = new List<CellData>(cells.Count);
            foreach (var c in cells) copy.cells.Add(c.Clone());
            return copy;
        }

        public CellData Get(int x, int y)
        {
            for (int i = 0; i < cells.Count; i++)
                if (cells[i].x == x && cells[i].y == y) return cells[i];
            return null;
        }

        /// <summary>Перевіряє структуру після читання з файлу; повертає текст помилки або null.</summary>
        public string CheckStructure()
        {
            if (cells == null) return "у файлі відсутній список блоків";
            if (cols < MinCols || cols > MaxCols || rows < MinRows || rows > MaxRows)
                return $"некоректний розмір сітки {cols}×{rows}";
            if (ballSpeed < 2f || ballSpeed > 20f) return "некоректна швидкість кулі";
            if (lives < 1 || lives > 9) return "некоректна кількість життів";
            var used = new HashSet<int>();
            foreach (var c in cells)
            {
                if (c == null) return "порожній запис блоку";
                if (c.x < 0 || c.x >= cols || c.y < 0 || c.y >= rows) return "блок за межами сітки";
                if (!Enum.IsDefined(typeof(BrickType), c.type)) return "невідомий тип блоку";
                if (!used.Add(c.y * 100 + c.x)) return "два блоки в одній клітинці";
                if (c.hp < 1) c.hp = 1;
                if (c.color < 0 || c.color >= Palette.BrickColors.Length) c.color = 0;
            }
            if (string.IsNullOrWhiteSpace(name)) name = "Без назви";
            return null;
        }
    }

    [Serializable]
    public class GameConfig
    {
        public int screenMode = 1;          // 0 Fullscreen, 1 Borderless (повноекранне вікно без рамки), 2 Windowed
        public int width = 1920;
        public int height = 1080;
        public float masterVolume = 0.8f;
        public float musicVolume = 0.5f;
        public float sfxVolume = 0.8f;
        public ControlDevice input = ControlDevice.Mouse;
        public float mouseSensitivity = 1f;
    }

    [Serializable]
    public class RecordEntry
    {
        public string level;
        public int score;
        public float time;
        public string date;
    }

    [Serializable]
    public class RecordTable
    {
        public List<RecordEntry> entries = new List<RecordEntry>();

        public int Best(string level)
        {
            int best = 0;
            foreach (var e in entries) if (e.level == level && e.score > best) best = e.score;
            return best;
        }
    }

    /// <summary>Збережений ігровий прогрес (Save/Load).</summary>
    [Serializable]
    public class SaveGame
    {
        public LevelData level;      // стан сітки на момент збереження
        public LevelData original;   // початковий стан користувацького рівня (для «Почати рівень заново»)
        public string levelName;
        public int score;
        public int lives;
        public float time;
        public bool custom;
        public int defaultIndex = -1;
        public string savedAt;       // дата й час збереження, для списку збережень

        /// <summary>Назва файлу, з якого завантажено збереження (у JSON не записується).</summary>
        [Newtonsoft.Json.JsonIgnore] public string fileName;
    }
}
