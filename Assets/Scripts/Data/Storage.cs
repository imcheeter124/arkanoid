using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace BrickGame.Data
{
    /// <summary>Результат файлової операції: або значення, або текст помилки для користувача.</summary>
    public readonly struct Result<T>
    {
        public readonly T Value;
        public readonly string Error;
        public bool Ok => Error == null;
        Result(T value, string error) { Value = value; Error = error; }
        public static Result<T> Success(T value) => new Result<T>(value, null);
        public static Result<T> Fail(string error) => new Result<T>(default, error);
    }

    /// <summary>
    /// Робота з файловою системою: рівні, налаштування, рекорди та збережена гра у форматі JSON.
    /// Усі операції перехоплюють виключення і повертають повідомлення замість аварійного завершення.
    /// </summary>
    public static class Storage
    {
        public static string Root => Application.persistentDataPath;
        public static string LevelsDir => Path.Combine(Root, "Levels");
        static string ConfigPath => Path.Combine(Root, "config.json");
        static string RecordsPath => Path.Combine(Root, "records.json");

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        // ---------- загальні операції ----------

        static Result<T> Read<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return Result<T>.Fail("файл не знайдено");
                string text = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(text)) return Result<T>.Fail("файл порожній");
                var obj = JsonConvert.DeserializeObject<T>(text, Settings);
                if (obj == null) return Result<T>.Fail("файл не містить даних");
                return Result<T>.Success(obj);
            }
            catch (JsonReaderException e)
            {
                // синтаксична помилка: показуємо місце українською замість технічного тексту бібліотеки
                return Result<T>.Fail($"файл пошкоджено: некоректний формат JSON (рядок {e.LineNumber}, позиція {e.LinePosition})");
            }
            catch (JsonSerializationException e)
            {
                return Result<T>.Fail(e.LineNumber > 0
                    ? $"файл пошкоджено: дані мають неправильну структуру (рядок {e.LineNumber}, позиція {e.LinePosition})"
                    : "файл пошкоджено: дані мають неправильну структуру");
            }
            catch (JsonException)
            {
                return Result<T>.Fail("файл пошкоджено або він має некоректний формат JSON");
            }
            catch (Exception e)
            {
                return Result<T>.Fail("не вдалося прочитати файл (" + Short(e.Message) + ")");
            }
        }

        static string Write(string path, object obj)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(obj, Settings));
                // заміна однією операцією файлової системи: на диску завжди лишається повна стара або нова версія
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return null;
            }
            catch (Exception e)
            {
                return "не вдалося записати файл (" + Short(e.Message) + ")";
            }
        }

        static string Short(string s) => s.Length > 90 ? s.Substring(0, 90) + "…" : s;

        // ---------- рівні ----------

        public const int MaxNameLength = 40;
        const string ForbiddenShown = "\\ / : * ? \" < > |";
        static readonly string[] ReservedNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>
        /// Перевірка назви файлу, введеної користувачем. Повертає null, якщо назва допустима,
        /// інакше — зрозуміле пояснення, що не так (символи не видаляються мовчки).
        /// </summary>
        public static string NameProblem(string input)
        {
            string name = (input ?? "").Trim();
            if (name.Length == 0) return "Назва не може бути порожньою.";
            foreach (char c in Path.GetInvalidFileNameChars())
                if (name.IndexOf(c) >= 0)
                    return "Назва містить заборонені символи.\nНе можна використовувати: " + ForbiddenShown;
            if (name.EndsWith('.')) return "Назва не може закінчуватися крапкою.";
            if (name.Length > MaxNameLength) return $"Назва задовга (символів: {name.Length}, максимум — {MaxNameLength}).";
            string baseName = name.Split('.')[0].Trim();
            foreach (var r in ReservedNames)
                if (string.Equals(baseName, r, StringComparison.OrdinalIgnoreCase))
                    return $"Назва «{baseName}» зарезервована системою Windows.\nОберіть іншу назву.";
            return null;
        }

        public static string SanitizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            return name.Trim().TrimEnd('.').Trim();
        }

        public static string LevelPath(string name) => Path.Combine(LevelsDir, SanitizeName(name) + ".json");

        public static bool LevelExists(string name) => File.Exists(LevelPath(name));

        public static string SaveLevel(LevelData level) => Write(LevelPath(level.name), level);

        public static Result<LevelData> LoadLevel(string name) => LoadLevelFile(LevelPath(name));

        public static Result<LevelData> LoadLevelFile(string path)
        {
            var r = Read<LevelData>(path);
            if (!r.Ok) return r;
            string problem = r.Value.CheckStructure();
            return problem == null ? r : Result<LevelData>.Fail("некоректна структура рівня: " + problem);
        }

        public static string DeleteLevel(string name)
        {
            try { File.Delete(LevelPath(name)); return null; }
            catch (Exception e) { return "не вдалося видалити файл (" + Short(e.Message) + ")"; }
        }

        /// <summary>Назви користувацьких рівнів (за іменами файлів), без читання вмісту.</summary>
        public static List<string> ListCustomLevels()
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(LevelsDir))
                    foreach (var f in Directory.GetFiles(LevelsDir, "*.json"))
                        list.Add(Path.GetFileNameWithoutExtension(f));
                list.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
            catch (Exception e) { Debug.LogWarning("Не вдалося прочитати теку рівнів: " + e.Message); }
            return list;
        }

        // ---------- налаштування ----------

        /// <summary>Повертає налаштування; якщо файл пошкоджено — типові значення і текст попередження.</summary>
        public static GameConfig LoadConfig(out string warning)
        {
            warning = null;
            if (!File.Exists(ConfigPath)) return new GameConfig();
            var r = Read<GameConfig>(ConfigPath);
            if (r.Ok)
            {
                var c = r.Value;
                c.masterVolume = Mathf.Clamp01(c.masterVolume);
                c.musicVolume = Mathf.Clamp01(c.musicVolume);
                c.sfxVolume = Mathf.Clamp01(c.sfxVolume);
                c.mouseSensitivity = Mathf.Clamp(c.mouseSensitivity, 0.2f, 3f);
                c.screenMode = Mathf.Clamp(c.screenMode, 0, 2);
                if (c.width < 640 || c.height < 360) { c.width = 1920; c.height = 1080; }
                return c;
            }
            warning = "Файл налаштувань не прочитано: " + r.Error + ". Застосовано типові налаштування.";
            return new GameConfig();
        }

        public static string SaveConfig(GameConfig config) => Write(ConfigPath, config);

        // ---------- рекорди ----------

        /// <summary>Повертає таблицю рекордів; якщо файл пошкоджено — порожню таблицю, текст попередження
        /// і копію пошкодженого файлу поруч (records.json.bak).</summary>
        public static RecordTable LoadRecords(out string warning)
        {
            warning = null;
            if (!File.Exists(RecordsPath)) return new RecordTable();
            var r = Read<RecordTable>(RecordsPath);
            if (r.Ok && r.Value.entries != null) return r.Value;
            warning = "Таблицю рекордів не прочитано: " + (r.Error ?? "у файлі немає записів") + ".";
            try
            {
                File.Copy(RecordsPath, RecordsPath + ".bak", true);
                warning += " Копію файлу збережено як records.json.bak.";
            }
            catch (Exception e) { Debug.LogWarning("Не вдалося скопіювати файл рекордів: " + e.Message); }
            return new RecordTable();
        }

        public static string SaveRecords(RecordTable table) => Write(RecordsPath, table);

        // ---------- збереження гри (кожне — окремий JSON-файл у теці Saves) ----------

        public static string SavesDir => Path.Combine(Root, "Saves");

        public static string SavePath(string name) => Path.Combine(SavesDir, SanitizeName(name) + ".json");

        public static bool SaveExists(string name) => File.Exists(SavePath(name));

        public static bool HasSaveGame => ListSaves().Count > 0;

        /// <summary>Назви файлів збережень, від найновішого до найстарішого.</summary>
        public static List<string> ListSaves()
        {
            var list = new List<string>();
            try
            {
                MigrateLegacySave();
                if (!Directory.Exists(SavesDir)) return list;
                var files = new List<FileInfo>(new DirectoryInfo(SavesDir).GetFiles("*.json"));
                files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                foreach (var f in files) list.Add(Path.GetFileNameWithoutExtension(f.Name));
            }
            catch (Exception e) { Debug.LogWarning("Не вдалося прочитати теку збережень: " + e.Message); }
            return list;
        }

        /// <summary>Переносить єдиний файл збереження зі старої версії гри (savegame.json) у теку Saves.</summary>
        static void MigrateLegacySave()
        {
            string legacy = Path.Combine(Root, "savegame.json");
            if (!File.Exists(legacy)) return;
            Directory.CreateDirectory(SavesDir);
            string target = SavePath("Збереження");
            if (!File.Exists(target)) File.Move(legacy, target);
        }

        public static string SaveProgress(string name, SaveGame save)
        {
            save.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return Write(SavePath(name), save);
        }

        public static Result<SaveGame> LoadProgress(string name)
        {
            var r = Read<SaveGame>(SavePath(name));
            if (!r.Ok) return r;
            if (r.Value.level == null) return Result<SaveGame>.Fail("у збереженні відсутній рівень");
            string problem = r.Value.level.CheckStructure();
            if (problem != null) return Result<SaveGame>.Fail("некоректна структура збереження: " + problem);
            // початковий стан рівня потрібен лише для «Почати рівень заново»; у старих збереженнях його немає
            if (r.Value.original != null && r.Value.original.CheckStructure() != null) r.Value.original = null;
            if (r.Value.lives < 1) r.Value.lives = 1;
            if (r.Value.score < 0) r.Value.score = 0;
            if (r.Value.time < 0f) r.Value.time = 0f;
            r.Value.fileName = name;
            return r;
        }
    }
}
