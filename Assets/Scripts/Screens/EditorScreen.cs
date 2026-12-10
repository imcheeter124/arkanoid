using System;
using System.Collections.Generic;
using BrickGame.Core;
using BrickGame.Data;
using BrickGame.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BrickGame.Screens
{
    /// <summary>
    /// Редактор рівнів: сітка, палітра типів і кольорів блоків, історія дій (Undo/Redo),
    /// перевірка коректності, збереження та завантаження JSON-файлів, Play Test.
    /// </summary>
    public class EditorScreen : MonoBehaviour
    {
        const float GridMaxWidth = 1290f, GridMaxHeight = 860f;
        const int HistoryLimit = 100;

        static readonly string[] TypeNames = { "Звичайний", "Міцний", "З бонусом", "Незнищуваний" };
        static readonly string[] TypeMarks = { "", "II", "+", "X" };

        App _app;
        LevelData _level;
        string _savedName;          // назва файлу, з яким пов'язано рівень (null — ще не збережено)
        bool _dirty;
        BrickType _tool = BrickType.Normal;
        int _color;
        readonly List<LevelData> _undo = new List<LevelData>();
        readonly List<LevelData> _redo = new List<LevelData>();

        // стан редактора на час Play Test: після повернення відновлюються позначка змін, назва файлу та історія дій
        static EditorScreen _tested;

        RectTransform _gridRoot;
        Image[,] _cells;
        Text[,] _marks;
        Text _nameText, _statusText, _speedText, _livesText;
        Button _undoButton, _redoButton;
        readonly List<Image> _typeButtons = new List<Image>();
        readonly List<RectTransform> _colorButtons = new List<RectTransform>();

        public static EditorScreen Build(App app, LevelData level)
        {
            var root = app.NewScreen("Editor");
            var screen = root.gameObject.AddComponent<EditorScreen>();
            screen._app = app;
            screen._level = level ?? new LevelData();
            screen._savedName = level != null && Storage.LevelExists(level.name) ? level.name : null;
            screen._dirty = level != null && screen._savedName == null && level.cells.Count > 0;
            // поля C#-об'єкта лишаються доступними й після знищення самого екрана
            if (!ReferenceEquals(_tested, null) && ReferenceEquals(_tested._level, level))
            {
                screen._savedName = _tested._savedName;
                screen._dirty = _tested._dirty;
                screen._undo.AddRange(_tested._undo);
                screen._redo.AddRange(_tested._redo);
            }
            _tested = null;
            screen.BuildUi(root);
            return screen;
        }

        // ---------- побудова інтерфейсу ----------

        void BuildUi(RectTransform root)
        {
            var area = UIKit.Panel(root, Palette.Panel, "GridArea");
            area.rectTransform.Stretch(24, 24, 568, 24);
            _gridRoot = UIKit.Node("Grid", area.transform);
            _statusText = UIKit.Label(area.transform, "", 22, Palette.TextDim, TextAnchor.MiddleCenter);
            _statusText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(1300, 34));

            var side = UIKit.Panel(root, Palette.Panel, "Side");
            side.rectTransform.anchorMin = new Vector2(1, 0);
            side.rectTransform.anchorMax = new Vector2(1, 1);
            side.rectTransform.pivot = new Vector2(1, 0.5f);
            side.rectTransform.offsetMin = new Vector2(-544, 24);
            side.rectTransform.offsetMax = new Vector2(-24, -24);
            var stack = UIKit.VStack(side.transform, 8, 22);
            ((RectTransform)stack.transform).Stretch();
            Transform s = stack.transform;

            UIKit.Label(s, "Редактор рівнів", 34, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold).Size(-1, 44);
            _nameText = UIKit.Label(s, "", 24, Palette.Text, TextAnchor.MiddleCenter);
            _nameText.Size(-1, 34);
            _nameText.horizontalOverflow = HorizontalWrapMode.Overflow;

            Header(s, "Параметри рівня");
            UIKit.Stepper(s, "Стовпці", () => _level.cols.ToString(), () => Resize(-1, 0), () => Resize(1, 0), 200);
            UIKit.Stepper(s, "Рядки", () => _level.rows.ToString(), () => Resize(0, -1), () => Resize(0, 1), 200);
            _speedText = UIKit.Stepper(s, "Швидкість кулі", () => _level.ballSpeed.ToString("0.0"),
                () => SetParam(() => _level.ballSpeed = Mathf.Max(4f, _level.ballSpeed - 0.5f)),
                () => SetParam(() => _level.ballSpeed = Mathf.Min(12f, _level.ballSpeed + 0.5f)), 200);
            _livesText = UIKit.Stepper(s, "Життя", () => _level.lives.ToString(),
                () => SetParam(() => _level.lives = Mathf.Max(1, _level.lives - 1)),
                () => SetParam(() => _level.lives = Mathf.Min(9, _level.lives + 1)), 200);

            Header(s, "Тип блоку");
            for (int row = 0; row < 2; row++)
            {
                var r = UIKit.HStack(s, 8);
                r.Size(-1, 50);
                r.childForceExpandWidth = true;
                for (int i = row * 2; i < row * 2 + 2; i++)
                {
                    var type = (BrickType)i;
                    var b = UIKit.Button(r.transform, TypeNames[i], () => { _tool = type; RefreshPalette(); }, 22);
                    b.Size(-1, 50);
                    _typeButtons.Add(b.GetComponent<Image>());
                }
            }

            Header(s, "Колір блоку");
            var colors = UIKit.HStack(s, 6);
            colors.Size(-1, 52);
            colors.childForceExpandWidth = true;
            for (int i = 0; i < Palette.BrickColors.Length; i++)
            {
                int index = i;
                var b = UIKit.Button(colors.transform, "", () => { _color = index; RefreshPalette(); }, 20, Palette.BrickColors[i]);
                b.Size(-1, 52);
                _colorButtons.Add((RectTransform)b.transform);
            }

            Header(s, "Історія дій");
            var history = Row(s);
            _undoButton = UIKit.Button(history, "Undo", Undo, 22);
            _redoButton = UIKit.Button(history, "Redo", Redo, 22);
            UIKit.Button(history, "Очистити", ClearAll, 22);

            Header(s, "Файл");
            var file1 = Row(s);
            UIKit.Button(file1, "Новий", () => GuardUnsaved(NewLevel), 22);
            UIKit.Button(file1, "Завантажити", () => GuardUnsaved(LoadDialog), 22);
            var file2 = Row(s);
            UIKit.Button(file2, "Зберегти", Save, 22, Palette.Primary);
            UIKit.Button(file2, "Play Test", PlayTest, 22, Palette.Dim(Palette.Good, 0.45f));

            var spacer = UIKit.Node("Spacer", s);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            UIKit.Button(s, "‹ Меню", () => GuardUnsaved(_app.ShowMainMenu), 24).Size(-1, 54);

            RebuildGrid();
            RefreshPalette();
            RefreshState();
        }

        // порожня клітинка трохи світліша за фон поля: у темній палітрі інакше сітку ледь видно
        static readonly Color EmptyCell = Color.Lerp(Palette.Field, Palette.Wall, 0.3f);

        static void Header(Transform parent, string text)
            => UIKit.Label(parent, text, 22, Palette.TextDim, TextAnchor.LowerLeft, FontStyle.Bold).Size(-1, 32);

        static Transform Row(Transform parent)
        {
            var r = UIKit.HStack(parent, 8);
            r.Size(-1, 52);
            r.childForceExpandWidth = true;
            r.childControlHeight = true;
            r.childForceExpandHeight = true;
            return r.transform;
        }

        void RebuildGrid()
        {
            for (int i = _gridRoot.childCount - 1; i >= 0; i--) Destroy(_gridRoot.GetChild(i).gameObject);
            float cw = Mathf.Min(GridMaxWidth / _level.cols, 2f * GridMaxHeight / _level.rows);
            float ch = cw * 0.5f;
            _gridRoot.Center(new Vector2(0, 16), new Vector2(cw * _level.cols, ch * _level.rows));
            _cells = new Image[_level.cols, _level.rows];
            _marks = new Text[_level.cols, _level.rows];
            for (int y = 0; y < _level.rows; y++)
            {
                for (int x = 0; x < _level.cols; x++)
                {
                    var img = UIKit.Panel(_gridRoot, EmptyCell, "Cell");
                    img.sprite = Gfx.UiCell; // дрібна піксельна рамка з бортиком у 2 пікселі
                    img.pixelsPerUnitMultiplier = 0.5f;
                    img.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1),
                        new Vector2(x * cw + 2, -y * ch - 2), new Vector2(cw - 4, ch - 4));
                    var cell = img.gameObject.AddComponent<EditorCell>();
                    cell.X = x; cell.Y = y; cell.Owner = this;
                    var mark = UIKit.Label(img.transform, "", Mathf.RoundToInt(ch * 0.5f), new Color(0, 0, 0, 0.75f),
                        TextAnchor.MiddleCenter, FontStyle.Bold);
                    mark.rectTransform.Stretch();
                    _cells[x, y] = img;
                    _marks[x, y] = mark;
                }
            }
            RefreshGrid();
        }

        void RefreshGrid()
        {
            for (int y = 0; y < _level.rows; y++)
                for (int x = 0; x < _level.cols; x++)
                {
                    _cells[x, y].color = EmptyCell;
                    _marks[x, y].text = "";
                }
            foreach (var c in _level.cells)
            {
                _cells[c.x, c.y].color = Palette.CellColor(c);
                _marks[c.x, c.y].text = TypeMarks[(int)c.type];
            }
        }

        void RefreshPalette()
        {
            for (int i = 0; i < _typeButtons.Count; i++)
                _typeButtons[i].color = (int)_tool == i ? Palette.Primary : Palette.PanelLight;
            // масштаб задається через UiHover.BaseScale: анімація наведення сама керує localScale кнопки
            for (int i = 0; i < _colorButtons.Count; i++)
                _colorButtons[i].GetComponent<UiHover>().BaseScale =
                    _color == i && _tool != BrickType.Unbreakable ? new Vector3(1f, 1.25f, 1f) : Vector3.one * 0.85f;
        }

        void RefreshState()
        {
            _nameText.text = (_savedName ?? "Новий рівень (не збережено)") + (_dirty && _savedName != null ? " *" : "");
            _speedText.text = _level.ballSpeed.ToString("0.0"); // значення могли змінитися через Undo/Redo
            _livesText.text = _level.lives.ToString();
            _undoButton.interactable = _undo.Count > 0;
            _redoButton.interactable = _redo.Count > 0;
            int destructible = 0;
            foreach (var c in _level.cells) if (c.type != BrickType.Unbreakable) destructible++;
            _statusText.text = $"ЛКМ — блок · ПКМ — стерти · Ctrl+Z/Ctrl+Y · блоків: {_level.cells.Count}, руйнівних: {destructible}";
        }

        // ---------- редагування ----------

        void PushUndo()
        {
            _undo.Add(_level.Clone());
            if (_undo.Count > HistoryLimit) _undo.RemoveAt(0);
            _redo.Clear();
        }

        bool _strokeChanged;

        int _lastX = -1, _lastY = -1; // остання клітинка поточного мазка (-1 — мазка немає)

        /// <summary>Початок мазка: знімок стану додається в історію лише за першої фактичної зміни.</summary>
        public void BeginStroke()
        {
            _strokeChanged = false;
            _lastX = _lastY = -1;
        }

        /// <summary>
        /// Продовження мазка до клітинки (x, y). Якщо миша рухалась швидко і «перестрибнула» кілька клітинок,
        /// зафарбовуються всі клітинки на прямій між попередньою та поточною (алгоритм Брезенхема),
        /// тож у лінії не лишається пропусків.
        /// </summary>
        public void StrokeTo(int x, int y, bool erase)
        {
            if (_lastX < 0) { Paint(x, y, erase); _lastX = x; _lastY = y; return; }
            int dx = Mathf.Abs(x - _lastX), dy = -Mathf.Abs(y - _lastY);
            int sx = _lastX < x ? 1 : -1, sy = _lastY < y ? 1 : -1, err = dx + dy;
            int cx = _lastX, cy = _lastY;
            while (true)
            {
                Paint(cx, cy, erase);
                if (cx == x && cy == y) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; cx += sx; }
                if (e2 <= dx) { err += dx; cy += sy; }
            }
            _lastX = x;
            _lastY = y;
        }

        void LateUpdate()
        {
            // кнопки миші відпущено — мазок завершено; новий мазок не продовжує старий
            var mouse = Mouse.current;
            if (mouse == null || (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed)) _lastX = _lastY = -1;
        }

        public void Paint(int x, int y, bool erase)
        {
            if (_app.Dialogs.AnyOpen) return;
            var existing = _level.Get(x, y);
            if (erase)
            {
                if (existing == null) return;
                Touch();
                _level.cells.Remove(existing);
            }
            else
            {
                int hp = _tool == BrickType.Strong ? 2 : 1;
                if (existing != null && existing.type == _tool && (existing.color == _color || _tool == BrickType.Unbreakable)) return;
                Touch();
                if (existing != null) _level.cells.Remove(existing);
                _level.cells.Add(new CellData { x = x, y = y, type = _tool, color = _color, hp = hp });
            }
            RefreshGrid();
            RefreshState();

            void Touch()
            {
                if (!_strokeChanged) { PushUndo(); _strokeChanged = true; }
                _dirty = true;
            }
        }

        void Resize(int dCols, int dRows)
        {
            int cols = Mathf.Clamp(_level.cols + dCols, LevelData.MinCols, LevelData.MaxCols);
            int rows = Mathf.Clamp(_level.rows + dRows, LevelData.MinRows, LevelData.MaxRows);
            if (cols == _level.cols && rows == _level.rows) return;
            PushUndo();
            _level.cols = cols;
            _level.rows = rows;
            _level.cells.RemoveAll(c => c.x >= cols || c.y >= rows);
            _dirty = true;
            RebuildGrid();
            RefreshState();
        }

        void SetParam(Action change)
        {
            PushUndo();
            change();
            _dirty = true;
            RefreshState();
        }

        void Restore(LevelData state)
        {
            bool sameSize = state.cols == _level.cols && state.rows == _level.rows;
            _level = state;
            _dirty = true;
            if (sameSize) RefreshGrid();
            else
            {
                // параметри в панелі могли змінитися — найпростіше перебудувати екран
                var keepUndo = new List<LevelData>(_undo);
                var keepRedo = new List<LevelData>(_redo);
                string saved = _savedName;
                var fresh = _app.ShowEditor(_level);
                {
                    fresh._undo.AddRange(keepUndo);
                    fresh._redo.AddRange(keepRedo);
                    fresh._savedName = saved;
                    fresh._dirty = true;
                    fresh.RefreshState();
                }
                return;
            }
            RefreshState();
        }

        void Undo()
        {
            if (_undo.Count == 0) return;
            _redo.Add(_level.Clone());
            var state = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            Restore(state);
        }

        void Redo()
        {
            if (_redo.Count == 0) return;
            _undo.Add(_level.Clone());
            var state = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            Restore(state);
        }

        void ClearAll()
        {
            if (_level.cells.Count == 0) return;
            PushUndo();
            _level.cells.Clear();
            _dirty = true;
            RefreshGrid();
            RefreshState();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || _app.Dialogs.AnyOpen || !kb.ctrlKey.isPressed) return;
            if (kb.zKey.wasPressedThisFrame) { if (kb.shiftKey.isPressed) Redo(); else Undo(); }
            else if (kb.yKey.wasPressedThisFrame) Redo();
            else if (kb.sKey.wasPressedThisFrame) Save();
        }

        // ---------- файли ----------

        void GuardUnsaved(Action action)
        {
            if (!_dirty) { action(); return; }
            _app.Dialogs.Confirm("Незбережені зміни", "У рівні є незбережені зміни.\nПродовжити без збереження?", "Не зберігати", action);
        }

        void NewLevel() { _app.ShowEditor(); }

        void LoadDialog()
        {
            _app.Dialogs.Pick("Завантаження рівня", Storage.ListCustomLevels(),
                "Збережених рівнів ще немає.", name =>
                {
                    var r = Storage.LoadLevel(name);
                    if (!r.Ok)
                    {
                        _app.Dialogs.Message("Помилка читання файлу", $"Рівень «{name}» не завантажено: {r.Error}", true);
                        return;
                    }
                    r.Value.name = name;
                    _app.ShowEditor(r.Value);
                });
        }

        bool Validate()
        {
            string problem = LevelValidator.Validate(_level);
            if (problem == null) return true;
            _app.Dialogs.Message("Помилка валідації", problem + "\n\nВиправте рівень і спробуйте ще раз.", true);
            return false;
        }

        void Save()
        {
            if (!Validate()) return;
            _app.Dialogs.Prompt("Збереження рівня", "Введіть назву файлу рівня (без розширення)", _savedName ?? "", name =>
            {
                string problem = Storage.NameProblem(name);
                if (problem != null)
                {
                    _app.Dialogs.Message("Некоректна назва", problem, true);
                    return;
                }
                name = Storage.SanitizeName(name);
                // файл з такою назвою вже є — завжди питаємо, навіть якщо це той самий рівень
                if (Storage.LevelExists(name))
                    _app.Dialogs.Confirm("Перезапис файлу", $"Рівень із назвою «{name}» уже існує.\nПерезаписати його?", "Перезаписати", () => Write(name));
                else Write(name);
            }, "Назва рівня");
        }

        void Write(string name)
        {
            _level.name = name;
            string error = Storage.SaveLevel(_level);
            if (error != null)
            {
                _app.Dialogs.Message("Помилка запису", "Рівень не збережено: " + error, true);
                return;
            }
            _savedName = name;
            _dirty = false;
            RefreshState();
            _app.Dialogs.Toast("Рівень успішно збережено");
        }

        void PlayTest()
        {
            if (!Validate()) return;
            var source = _level;
            if (string.IsNullOrWhiteSpace(source.name) || _savedName == null) source.name = _savedName ?? "Новий рівень";
            _tested = this;
            _app.StartLevel(source.Clone(), true, -1, source);
        }
    }
}
