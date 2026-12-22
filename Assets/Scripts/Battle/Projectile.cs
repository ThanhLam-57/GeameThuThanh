using System;
using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Battle
{
    /// <summary>Đạn bay theo mục tiêu (mũi tên / phép / cầu lửa), có vòng cung, vệt bay và nổ lan.</summary>
    public class Projectile : MonoBehaviour
    {
        private static Material _trailMaterial;
        private SpriteRenderer _renderer;
        private ProjectileFx _fx;
        private Unit _target;
        private int _team;
        private Vector3 _lastTargetPos;
        private Vector3 _start;
        private int _damage;
        private float _travelled;
        private float _time;
        private Action<Unit, Vector3> _onImpact;

        public static Projectile Spawn(Vector3 from, Unit target, int team, int damage, ProjectileFx fx,
            Action<Unit, Vector3> onImpact = null)
        {
            var go = new GameObject("Projectile");
            go.transform.position = from;
            var p = go.AddComponent<Projectile>();
            p._renderer = go.AddComponent<SpriteRenderer>();
            p._renderer.sortingOrder = 30000;
            p._renderer.sprite = fx.frames[0];
            var b = fx.frames[0].bounds.size;
            go.transform.localScale = Vector3.one * (fx.size / Mathf.Max(0.0001f, Mathf.Max(b.x, b.y)));

            p._fx = fx;
            p._target = target;
            p._team = team;
            p._damage = damage;
            p._start = from;
            p._onImpact = onImpact;
            p._lastTargetPos = AimPoint(target);

            if (fx.trailColor.a > 0.01f)
            {
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = fx.trailTime;
                trail.startWidth = fx.trailWidth;
                trail.endWidth = 0f;
                trail.minVertexDistance = 0.05f;
                if (_trailMaterial == null) _trailMaterial = new Material(Shader.Find("Sprites/Default"));
                trail.material = _trailMaterial;
                trail.startColor = fx.trailColor;
                trail.endColor = new Color(fx.trailColor.r, fx.trailColor.g, fx.trailColor.b, 0f);
                trail.sortingOrder = 29999;
            }
            return p;
        }

        private static Vector3 AimPoint(Unit u) => u.transform.position + new Vector3(0f, 0.6f, 0f);

        private void Update()
        {
            if (_target != null && !_target.IsDead) _lastTargetPos = AimPoint(_target);

            float total = Vector3.Distance(_start, _lastTargetPos);
            _travelled += _fx.speed * Time.deltaTime;
            float k = total < 0.01f ? 1f : Mathf.Clamp01(_travelled / total);

            Vector3 prev = transform.position;
            Vector3 pos = Vector3.Lerp(_start, _lastTargetPos, k);
            pos.y += Mathf.Sin(k * Mathf.PI) * _fx.arc * Mathf.Min(1f, total / 6f);
            transform.position = pos;

            Vector3 dir = pos - prev;
            if (_fx.rotateToVelocity && dir.sqrMagnitude > 1e-6f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle + _fx.rotationOffset);
            }

            if (_fx.frames.Length > 1)
            {
                _time += Time.deltaTime;
                _renderer.sprite = _fx.frames[Mathf.FloorToInt(_time * _fx.fps) % _fx.frames.Length];
            }

            if (k >= 1f) Impact();
        }

        private void Impact()
        {
            var hit = _target != null && !_target.IsDead ? _target : null;
            if (hit != null) hit.TakeDamage(_damage);

            if (_fx.splashRadius > 0f)
            {
                int splash = Mathf.Max(1, Mathf.RoundToInt(_damage * _fx.splashDamage));
                var center = _lastTargetPos - new Vector3(0f, 0.6f, 0f);
                // Sao chép danh sách vì unit có thể chết (bị gỡ khỏi AllAlive) trong lúc lặp
                foreach (var u in Unit.AllAlive.ToArray())
                {
                    if (u == hit || u.team == _team || u.IsDead) continue;
                    if ((u.transform.position - center).sqrMagnitude <= _fx.splashRadius * _fx.splashRadius)
                        u.TakeDamage(splash);
                }
            }

            _onImpact?.Invoke(hit, transform.position);
            Destroy(gameObject);
        }
    }
}
