using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>Chạy một flipbook một lần rồi tự huỷ.</summary>
    public class FxFlipbook : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Sprite[] _frames;
        private float _fps;
        private float _time;
        private Transform _follow;
        private Vector3 _followOffset;

        public void Init(Sprite[] frames, float fps, Transform follow = null)
        {
            _sr = GetComponent<SpriteRenderer>();
            _frames = frames;
            _fps = Mathf.Max(1f, fps);
            _follow = follow;
            if (follow != null) _followOffset = transform.position - follow.position;
            _sr.sprite = frames[0];
        }

        private void Update()
        {
            _time += Time.deltaTime;
            int i = Mathf.FloorToInt(_time * _fps);
            if (i >= _frames.Length)
            {
                Destroy(gameObject);
                return;
            }
            _sr.sprite = _frames[i];
            if (_follow != null) transform.position = _follow.position + _followOffset;
        }
    }

    /// <summary>Sprite tĩnh: phóng to/thu nhỏ và mờ dần theo thời gian (tia lửa, vết máu, xác).</summary>
    public class FxFade : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _life;
        private float _fadeStart;
        private float _time;
        private Vector3 _scaleStart;
        private Vector3 _scaleEnd;
        private Color _color;

        /// <param name="life">Tổng thời gian sống</param>
        /// <param name="fadePortion">Phần cuối (0..1) bắt đầu mờ dần</param>
        public void Init(float life, float fadePortion, float scaleEndMultiplier = 1f)
        {
            _sr = GetComponent<SpriteRenderer>();
            _life = Mathf.Max(0.01f, life);
            _fadeStart = _life * (1f - Mathf.Clamp01(fadePortion));
            _scaleStart = transform.localScale;
            _scaleEnd = _scaleStart * scaleEndMultiplier;
            _color = _sr.color;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            float k = _time / _life;
            transform.localScale = Vector3.Lerp(_scaleStart, _scaleEnd, k);
            if (_time > _fadeStart)
            {
                float f = 1f - Mathf.InverseLerp(_fadeStart, _life, _time);
                _sr.color = new Color(_color.r, _color.g, _color.b, _color.a * f);
            }
            if (_time >= _life) Destroy(gameObject);
        }
    }

    /// <summary>Mảnh văng: bay theo vận tốc, có trọng lực giả (rơi về mặt đất ban đầu), xoay và mờ dần.</summary>
    public class FxDebris : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Vector2 _velocity;
        private float _height;
        private float _vz;
        private float _spin;
        private float _life;
        private float _time;
        private Vector3 _ground;
        private Color _color;

        public void Init(Vector2 velocity, float upSpeed, float spin, float life)
        {
            _sr = GetComponent<SpriteRenderer>();
            _velocity = velocity;
            _vz = upSpeed;
            _spin = spin;
            _life = life;
            _ground = transform.position;
            _color = _sr.color;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            _vz -= 14f * dt;
            _height = Mathf.Max(0f, _height + _vz * dt);
            if (_height <= 0f && _vz < 0f)
            {
                _vz = 0f;
                _velocity *= 0.85f;
                _spin *= 0.8f;
            }
            _ground += (Vector3)(_velocity * dt);
            transform.position = _ground + new Vector3(0f, _height, 0f);
            transform.Rotate(0f, 0f, _spin * dt);

            float k = _time / _life;
            if (k > 0.6f) _sr.color = new Color(_color.r, _color.g, _color.b, _color.a * (1f - (k - 0.6f) / 0.4f));
            if (_time >= _life) Destroy(gameObject);
        }
    }

    /// <summary>Nháy màu khi unit bị đánh trúng.</summary>
    public class FxHitFlash : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _time = 1f;
        private float _duration = 0.15f;
        private Color _flash = new Color(1f, 0.45f, 0.45f);

        public void Flash(SpriteRenderer sr, Color color, float duration)
        {
            _sr = sr;
            _flash = color;
            _duration = duration;
            _time = 0f;
        }

        private void LateUpdate()
        {
            if (_sr == null || _time >= _duration) return;
            _time += Time.deltaTime;
            float k = Mathf.Clamp01(_time / _duration);
            var c = Color.Lerp(_flash, Color.white, k);
            c.a = _sr.color.a;
            _sr.color = c;
        }
    }
}
