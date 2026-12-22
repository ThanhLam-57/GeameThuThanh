using System;
using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>
    /// Tường thành: một dải đá thẳng đứng ở mép trái chiến trường. Địch tới đây thì đứng lại đánh tường.
    /// Hình tường được vẽ bằng texture tự sinh (không cần tài nguyên).
    /// </summary>
    public class CastleWall : MonoBehaviour
    {
        public float maxHealth = 600f;
        public float thickness = 1.3f;
        public float bottomY = -6f;
        public float topY = 9f;

        public float Health { get; private set; }
        public bool Destroyed => Health <= 0f;
        /// <summary>Mặt trước của tường (phía địch).</summary>
        public float FrontX => transform.position.x + thickness * 0.5f;

        public event Action<float> Damaged;
        public event Action Collapsed;

        private SpriteRenderer _body;
        private SpriteRenderer _top;
        private float _flash;
        private static Sprite _stone, _crenel;

        public void Init(float hp)
        {
            maxHealth = hp;
            Health = hp;
            BuildVisual();
        }

        public void TakeDamage(float amount)
        {
            if (Destroyed || amount <= 0f) return;
            Health = Mathf.Max(0f, Health - amount);
            _flash = 0.12f;
            Damaged?.Invoke(amount);
            if (Destroyed) Collapsed?.Invoke();
        }

        public void Repair(float amount)
        {
            if (Destroyed) return;
            Health = Mathf.Min(maxHealth, Health + amount);
        }

        /// <summary>Điểm trúng ngẫu nhiên trên mặt tường gần độ cao y.</summary>
        public Vector3 HitPoint(float y) =>
            new Vector3(FrontX - 0.1f, Mathf.Clamp(y + 0.6f, bottomY + 0.5f, topY - 0.5f), 0f);

        private void Update()
        {
            if (_body == null) return;
            float pct = maxHealth > 0f ? Health / maxHealth : 0f;
            // Tường tối dần và nứt (đỏ) khi mất máu, nháy trắng khi bị đánh
            Color c = Color.Lerp(new Color(0.55f, 0.35f, 0.32f), Color.white, pct);
            if (_flash > 0f)
            {
                _flash -= Time.deltaTime;
                c = Color.Lerp(c, new Color(1f, 0.7f, 0.6f), 0.6f);
            }
            if (Destroyed) c = new Color(0.35f, 0.3f, 0.3f, 0.6f);
            _body.color = c;
            _top.color = c;
        }

        private void BuildVisual()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            if (_stone == null) _stone = MakeStoneSprite();
            if (_crenel == null) _crenel = MakeCrenelSprite();

            float h = topY - bottomY;
            _body = CreatePart("Wall", _stone, new Vector2(thickness, h), new Vector3(0f, (topY + bottomY) * 0.5f, 0f), -9000);
            _top = CreatePart("Crenels", _crenel, new Vector2(0.25f, h), new Vector3(thickness * 0.5f + 0.1f, (topY + bottomY) * 0.5f, 0f), -8999);
        }

        private SpriteRenderer CreatePart(string name, Sprite sprite, Vector2 size, Vector3 localPos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.sortingOrder = order;
            return sr;
        }

        // ---------------------------------------------------------------- texture tự sinh

        private static Sprite MakeStoneSprite()
        {
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            var rnd = new System.Random(7);
            for (int y = 0; y < h; y++)
            {
                int row = y / 16;
                int offset = row % 2 == 0 ? 0 : 16;
                for (int x = 0; x < w; x++)
                {
                    int bx = (x + offset) % 32, by = y % 16;
                    bool mortar = bx < 2 || by < 2;
                    float n = (float)rnd.NextDouble() * 0.06f;
                    int brick = ((x + offset) / 32) * 7 + row * 3;
                    float tone = 0.62f + (brick % 5) * 0.03f + n;
                    // viền tối bên trái (bóng) để tường có khối
                    float edge = x < 6 ? 0.75f + x * 0.04f : 1f;
                    px[y * w + x] = mortar
                        ? new Color(0.32f, 0.3f, 0.3f)
                        : new Color(tone * edge, (tone - 0.02f) * edge, (tone - 0.04f) * edge);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite MakeCrenelSprite()
        {
            // Răng cưa (lỗ châu mai) dọc mép phải của tường
            const int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool merlon = (y % 32) < 20;
                px[y * w + x] = merlon
                    ? (x == w - 1 || y % 32 == 0 || y % 32 == 19 ? new Color(0.25f, 0.24f, 0.24f) : new Color(0.72f, 0.7f, 0.68f))
                    : Color.clear;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
        }
    }
}
