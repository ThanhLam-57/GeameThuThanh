using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>Thanh máu nhỏ trên đầu unit (tự tạo bằng sprite trắng).</summary>
    public class HealthBar : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 1.75f, 0f);
        public Vector2 size = new Vector2(0.8f, 0.09f);
        public bool hideWhenFull = true;

        private static Sprite _white;
        private Unit _unit;
        private Transform _root;
        private SpriteRenderer _bg;
        private SpriteRenderer _fill;

        private static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
                    var px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    tex.SetPixels(px);
                    tex.Apply();
                    _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
                }
                return _white;
            }
        }

        public void Init(Unit unit, Color teamColor)
        {
            _unit = unit;
            _root = new GameObject("HealthBar").transform;
            _root.SetParent(transform, false);
            _root.localPosition = offset + new Vector3(-size.x * 0.5f, 0f, 0f);

            _bg = CreateBar("Bg", new Color(0f, 0f, 0f, 0.65f), new Vector2(size.x + 0.04f, size.y + 0.04f), new Vector3(-0.02f, 0f, 0f));
            _fill = CreateBar("Fill", Color.Lerp(teamColor, Color.white, 0.15f), size, Vector3.zero);
            _fill.color = new Color(_fill.color.r, _fill.color.g, _fill.color.b, 1f);
            Refresh();
        }

        private SpriteRenderer CreateBar(string name, Color color, Vector2 s, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(s.x, s.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = White;
            sr.color = color;
            return sr;
        }

        private void LateUpdate()
        {
            if (_unit == null || _fill == null) return;
            Refresh();
        }

        private void Refresh()
        {
            float pct = _unit.MaxHealth > 0 ? (float)_unit.CurrentHealth / _unit.MaxHealth : 0f;
            _fill.transform.localScale = new Vector3(size.x * pct, size.y, 1f);
            bool visible = !_unit.IsDead && !(hideWhenFull && pct >= 0.999f);
            _bg.enabled = _fill.enabled = visible;

            int order = (_unit.Animator != null && _unit.Animator.body != null ? _unit.Animator.body.sortingOrder : 0) + 2;
            _bg.sortingOrder = order;
            _fill.sortingOrder = order + 1;
        }
    }
}
