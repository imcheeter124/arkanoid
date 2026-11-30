using BrickGame.Data;
using UnityEngine;

namespace BrickGame.Game
{
    /// <summary>Блок на ігровому полі.</summary>
    public class Brick : MonoBehaviour
    {
        public CellData Cell { get; private set; }
        public bool Destructible => Cell.type != BrickType.Unbreakable;

        GameSession _session;
        SpriteRenderer _renderer;
        Color _base;
        float _flash;

        public void Init(GameSession session, CellData cell, SpriteRenderer renderer)
        {
            _session = session;
            Cell = cell;
            MaxHp = Mathf.Max(1, cell.hp);
            _renderer = renderer;
            Refresh();
        }

        /// <summary>Міцність блоку на початку сеансу (для нарахування очок і затемнення).</summary>
        public int MaxHp { get; private set; }

        SpriteRenderer _cracks;

        void Refresh()
        {
            _base = Palette.CellColor(Cell);
            // пошкоджений міцний блок поступово темнішає з кожним ударом
            if (Cell.type == BrickType.Strong && MaxHp > 1 && Cell.hp < MaxHp)
                _base = Palette.Dim(_base, Mathf.Lerp(0.55f, 0.85f, (Cell.hp - 1f) / Mathf.Max(1, MaxHp - 2)));
            else if (Cell.type == BrickType.Strong && Cell.hp <= 1) _base = Palette.Dim(_base, 0.55f);
            _renderer.color = _base;

            // і вкривається тріщинами (стадія = кількість отриманих ударів, не більше 3)
            int damage = Cell.type == BrickType.Strong ? Mathf.Min(MaxHp, 4) - Cell.hp : 0;
            if (damage <= 0) return;
            if (_cracks == null)
            {
                var go = new GameObject("Cracks");
                go.transform.SetParent(transform, false);
                _cracks = go.AddComponent<SpriteRenderer>();
                _cracks.sortingOrder = _renderer.sortingOrder + 1;
                _cracks.color = new Color(1f, 1f, 1f, 0.85f);
            }
            var size = _renderer.sprite.rect.size;
            _cracks.sprite = Core.Gfx.Cracks(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y), damage);
        }

        /// <summary>Удар кулі. Повертає true, якщо блок зруйновано.</summary>
        public bool Hit()
        {
            // Блок знищується лише в кінці кадру, тож за один кадр у нього можуть влучити кілька куль.
            // Без цієї перевірки один блок рахувався б зруйнованим двічі й перемога наставала б завчасно.
            if (_destroyed) return false;
            _flash = 1f;
            if (!Destructible) return false;
            Cell.hp--;
            if (Cell.hp > 0) { Refresh(); return false; }
            _destroyed = true;
            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false; // інші кулі більше не відбиваються від цього блоку
            _session.OnBrickDestroyed(this);
            return true;
        }

        bool _destroyed;

        void Update()
        {
            if (_flash <= 0f) return;
            _flash = Mathf.Max(0f, _flash - Time.deltaTime * 6f);
            _renderer.color = Color.Lerp(_base, Color.white, _flash * 0.8f);
        }
    }
}
